using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.ServiceProcess;
using System.Text;
using Microsoft.Win32;

namespace BrzClevoFanControlSetup
{
    internal sealed class InstallContext
    {
        public string Dir = SetupOptions.DefaultInstallDir;
        public bool DesktopShortcut = true;
        public bool StartMenuShortcut = true;
        public bool Launch = false;
        public bool Driver = true;
        public Action<int, string> Progress;   // 百分比 0-100 + 状态文字（可为 null）
    }

    internal sealed class InstallOutcome
    {
        public int ExitCode;                   // 0=成功 2=程序正在运行 3=其他失败
        public string Message = "";
        public bool DriverOk = true;
        public string DriverNote = "";
        public bool Launched;
        public string DesktopShortcut = "";
        public string StartMenuShortcut = "";
        public List<string> Warnings = new List<string>();
    }

    /// <summary>安装核心逻辑：GUI 与 /S 静默模式共用同一份实现。</summary>
    internal static class InstallEngine
    {
        public const string MainExe = "BrzClevoFanControl.exe";
        public const string MainConfig = "BrzClevoFanControl.exe.config";
        public const string WatchdogExe = "EcWatchDog.exe";
        public const string DriverFolderName = "驱动";

        private static readonly string[] DriverFiles =
        {
            "NTPortDrvSetup.exe", "ZNTPORT.SYS", "Ntport.dll", "NTPORT2.REG", "NTPORTVB6.REG", "Install.cmd", "驱动说明.txt"
        };

        // ================= 进程检测（只读，绝不结束主程序） =================

        public static bool IsMainRunning()
        {
            try { return Process.GetProcessesByName("BrzClevoFanControl").Length > 0; }
            catch { return false; }
        }

        public static bool IsWatchdogRunning()
        {
            try { return Process.GetProcessesByName("EcWatchDog").Length > 0; }
            catch { return false; }
        }

        // ================= 主流程 =================

        public static InstallOutcome Install(InstallContext ctx)
        {
            InstallOutcome o = new InstallOutcome();
            string dir = ctx.Dir;
            SetupLog.Info("开始安装: dir=" + dir + " 桌面快捷方式=" + ctx.DesktopShortcut + " 开始菜单=" + ctx.StartMenuShortcut + " 启动=" + ctx.Launch + " 驱动=" + ctx.Driver);

            // ---- 1. 运行状态检测（安装器绝不强杀主程序：强杀会跳过退出交回 EC，风扇可能钉死） ----
            Report(ctx, 3, "正在检查运行状态…");
            if (IsMainRunning())
            {
                SetupLog.Warn("检测到 BrzClevoFanControl 正在运行，中止安装");
                return Fail(o, 2, "检测到 BrzClevoFanControl 正在运行，请先从系统托盘右键退出程序后再安装。");
            }
            if (IsWatchdogRunning())
            {
                // 主程序没在跑但看门狗还在：看门狗只是监督进程，可安全结束（不会碰 EC）
                SetupLog.Info("检测到 EcWatchDog 仍在运行，尝试结束看门狗进程");
                try
                {
                    foreach (Process p in Process.GetProcessesByName("EcWatchDog"))
                    {
                        try { p.Kill(); p.WaitForExit(3000); } catch { }
                        try { p.Dispose(); } catch { }
                    }
                }
                catch (Exception ex) { SetupLog.Warn("结束 EcWatchDog 异常: " + ex.Message); }

                // 看门狗可能已把主程序拉起，等 1 秒复查
                System.Threading.Thread.Sleep(1000);
                if (IsMainRunning())
                {
                    SetupLog.Warn("看门狗结束后发现主程序已被拉起，中止安装");
                    return Fail(o, 2, "检测到 BrzClevoFanControl 正在运行，请先从系统托盘右键退出程序后再安装。");
                }
                if (IsWatchdogRunning())
                {
                    SetupLog.Warn("EcWatchDog 未能结束，中止安装");
                    return Fail(o, 2, "检测到 EcWatchDog 正在运行，请先退出 BrzClevoFanControl 后再安装。");
                }
            }

            // ---- 2. 安装目录 ----
            Report(ctx, 10, "创建安装目录…");
            try
            {
                Directory.CreateDirectory(dir);
                SetupLog.Info("安装目录就绪: " + dir);
            }
            catch (Exception ex)
            {
                return Fail(o, 3, "无法创建安装目录 " + dir + "：" + ex.Message);
            }

            // ---- 3. 主程序 + 配置 + 看门狗（覆盖） ----
            Report(ctx, 20, "正在复制程序文件…");
            try
            {
                Deploy(dir, MainExe, MainExe, true);
                Deploy(dir, MainConfig, MainConfig, true);
                Deploy(dir, WatchdogExe, WatchdogExe, true);
            }
            catch (Exception ex)
            {
                SetupLog.Error("复制程序文件失败: " + ex);
                return Fail(o, 3, "无法写入程序文件（可能目标文件被占用或目录不可写）：" + ex.Message);
            }

            // ---- 4. 用户配置：存在则保留，不存在才写默认 ----
            Report(ctx, 40, "写入默认配置…");
            try
            {
                Deploy(dir, "AppSettings.ini", "AppSettings.ini", false);
                Deploy(dir, "EcCurves.ini", "EcCurves.ini", false);
                Deploy(dir, "说明.txt", "说明.txt", true);
                string pdb = Path.Combine(dir, "EcWatchDog.pdb");
                if (File.Exists(pdb))
                {
                    try { File.Delete(pdb); SetupLog.Info("清理旧文件: " + pdb); }
                    catch (Exception ex) { SetupLog.Warn("清理 EcWatchDog.pdb 失败: " + ex.Message); }
                }
            }
            catch (Exception ex)
            {
                SetupLog.Error("写入默认配置失败: " + ex);
                return Fail(o, 3, "无法写入配置/说明文件：" + ex.Message);
            }

            // ---- 5. 释放驱动包 7 件到 <安装目录>\驱动\（供手动兜底与原厂安装器使用） ----
            Report(ctx, 52, "释放驱动包…");
            string drvDir = Path.Combine(dir, DriverFolderName);
            try
            {
                Directory.CreateDirectory(drvDir);
                foreach (string f in DriverFiles) Deploy(drvDir, f, "drv." + f, true);
            }
            catch (Exception ex)
            {
                SetupLog.Error("释放驱动包失败: " + ex);
                o.Warnings.Add("驱动包释放到 " + drvDir + " 失败：" + ex.Message);
            }

            // ---- 6. 目录权限：授予 Users 修改权限，保证非管理员运行时也能保存设置 ----
            Report(ctx, 62, "设置目录权限…");
            GrantUsersModify(dir);

            // ---- 7. 快捷方式 ----
            Report(ctx, 70, "创建快捷方式…");
            string target = Path.Combine(dir, MainExe);
            if (ctx.DesktopShortcut || ctx.StartMenuShortcut)
            {
                try
                {
                    if (ctx.DesktopShortcut)
                    {
                        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                        string lnk = Path.Combine(desktop, "BrzClevoFanControl.lnk");
                        string err = CreateShortcut(lnk, target, dir, "BrzClevoFanControl");
                        if (err == null) { o.DesktopShortcut = lnk; SetupLog.Info("桌面快捷方式已创建: " + lnk); }
                        else { SetupLog.Warn("桌面快捷方式创建失败: " + err); o.Warnings.Add("桌面快捷方式创建失败：" + err); }
                    }
                    if (ctx.StartMenuShortcut)
                    {
                        string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                        string sm = Path.Combine(programs, "BrzClevoFanControl.lnk");
                        string err = CreateShortcut(sm, target, dir, "BrzClevoFanControl");
                        if (err == null) { o.StartMenuShortcut = sm; SetupLog.Info("开始菜单快捷方式已创建: " + sm); }
                        else { SetupLog.Warn("开始菜单快捷方式创建失败: " + err); o.Warnings.Add("开始菜单快捷方式创建失败：" + err); }
                    }
                }
                catch (Exception ex)
                {
                    SetupLog.Warn("创建快捷方式异常: " + ex.Message);
                    o.Warnings.Add("创建快捷方式异常：" + ex.Message);
                }
            }
            else
            {
                SetupLog.Info("按参数跳过快捷方式创建");
            }

            // ---- 8. 驱动服务检测 / 引导安装 ----
            Report(ctx, 80, "检测 EC 驱动服务…");
            try
            {
                bool running = IsDriverServiceRunning();
                SetupLog.Info("zntport 驱动服务: installed=" + IsDriverServiceInstalled() + " running=" + running);
                if (!running && ctx.Driver)
                {
                    string installer = Path.Combine(drvDir, "NTPortDrvSetup.exe");
                    if (!File.Exists(installer))
                    {
                        o.DriverOk = false;
                        o.DriverNote = "未找到驱动安装程序：" + installer;
                        SetupLog.Warn(o.DriverNote);
                    }
                    else
                    {
                        SetupLog.Info("驱动服务未运行，启动原厂安装器: " + installer);
                        try
                        {
                            ProcessStartInfo psi = new ProcessStartInfo(installer);
                            psi.UseShellExecute = true;
                            psi.WorkingDirectory = drvDir;
                            using (Process p = Process.Start(psi))
                            {
                                if (p != null && !p.WaitForExit(180000))
                                {
                                    SetupLog.Warn("驱动安装器 180 秒内未退出（继续安装流程）");
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            SetupLog.Warn("启动驱动安装器失败: " + ex.Message);
                        }

                        for (int i = 0; i < 10 && !IsDriverServiceRunning(); i++) System.Threading.Thread.Sleep(1000);
                        running = IsDriverServiceRunning();
                        SetupLog.Info("驱动安装器退出后 zntport running=" + running);
                    }
                }
                if (!running)
                {
                    o.DriverOk = false;
                    o.DriverNote = "驱动服务 zntport 未运行：请手动运行 " + Path.Combine(drvDir, "NTPortDrvSetup.exe") + " 后重启电脑。";
                }
                else if (ctx.Driver)
                {
                    SetupLog.Info("zntport 驱动服务运行中，未启动驱动安装器");
                }
            }
            catch (Exception ex)
            {
                SetupLog.Warn("驱动服务检测异常: " + ex.Message);
                o.DriverOk = false;
                o.DriverNote = "驱动服务检测异常：" + ex.Message;
            }

            // ---- 9. 启动主程序 ----
            Report(ctx, 92, "安装完成…");
            if (ctx.Launch)
            {
                // 安装器（交付版）是提权运行的，直接 Process.Start 会让主程序继承管理员令牌；
                // 改由 explorer.exe 代启，让主程序以普通用户（中完整性）权限运行。
                if (LaunchViaExplorer(target, dir))
                {
                    o.Launched = true;
                    SetupLog.Info("已通过 explorer 代启主程序（普通权限）: " + target);
                }
                else
                {
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo(target);
                        psi.UseShellExecute = true;
                        psi.WorkingDirectory = dir;
                        Process.Start(psi);
                        o.Launched = true;
                        SetupLog.Info("已启动主程序（直接启动，可能继承安装器令牌）: " + target);
                    }
                    catch (Exception ex)
                    {
                        SetupLog.Warn("启动主程序失败: " + ex.Message);
                        o.Warnings.Add("启动 BrzClevoFanControl 失败：" + ex.Message);
                    }
                }
            }

            Report(ctx, 100, "安装完成");
            o.ExitCode = 0;
            o.Message = "安装完成：" + dir;
            SetupLog.Info("安装流程结束: exit=0 dir=" + dir);
            return o;
        }

        /// <summary>用 explorer.exe 代启目标程序：由当前桌面 shell（普通用户令牌）拉起，避免继承提权后的管理员令牌。</summary>
        private static bool LaunchViaExplorer(string target, string workDir)
        {
            try
            {
                ProcessStartInfo ei = new ProcessStartInfo("explorer.exe", "\"" + target + "\"");
                ei.UseShellExecute = false;
                ei.WorkingDirectory = workDir;
                using (Process p = Process.Start(ei)) { }
                // explorer 只负责转发启动请求，立即返回；稍等确认主进程确实起来了
                for (int i = 0; i < 15; i++)
                {
                    System.Threading.Thread.Sleep(300);
                    if (IsMainRunning()) return true;
                }
                SetupLog.Warn("explorer 代启后未在 4.5 秒内看到 BrzClevoFanControl 进程");
                return false;
            }
            catch (Exception ex)
            {
                SetupLog.Warn("explorer 代启失败: " + ex.Message);
                return false;
            }
        }

        // ================= 文件部署 =================

        private static void Deploy(string destDir, string fileName, string resourceName, bool overwrite)
        {
            string dest = Path.Combine(destDir, fileName);
            if (!overwrite && File.Exists(dest))
            {
                SetupLog.Info("保留已有文件（不覆盖）: " + dest);
                return;
            }
            byte[] data = ReadResource(resourceName);
            string tmp = dest + ".setup.tmp";
            try
            {
                File.WriteAllBytes(tmp, data);
                File.Copy(tmp, dest, true);
                SetupLog.Info("写入: " + dest + " (" + data.Length + " B, sha256 " + Sha256Hex(data) + ")");
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }

        private static byte[] ReadResource(string name)
        {
            Assembly asm = typeof(InstallEngine).Assembly;
            using (Stream s = asm.GetManifestResourceStream("payload." + name))
            {
                if (s == null) throw new InvalidOperationException("安装包缺少内置资源: payload." + name);
                using (MemoryStream ms = new MemoryStream())
                {
                    s.CopyTo(ms);
                    return ms.ToArray();
                }
            }
        }

        public static string Sha256Hex(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return ToHex(sha.ComputeHash(data));
            }
        }

        private static string ToHex(byte[] bytes)
        {
            StringBuilder sb = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++) sb.Append(bytes[i].ToString("x2"));
            return sb.ToString();
        }

        // ================= 权限 =================

        private static void GrantUsersModify(string dir)
        {
            try
            {
                // SID S-1-5-32-545 = BUILTIN\Users（不受系统语言影响）
                ProcessStartInfo psi = new ProcessStartInfo("icacls.exe",
                    "\"" + dir + "\" /grant *S-1-5-32-545:(OI)(CI)M /C /Q");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    string so = p.StandardOutput.ReadToEnd();
                    string se = p.StandardError.ReadToEnd();
                    if (!p.WaitForExit(20000))
                    {
                        SetupLog.Warn("icacls 超时未退出");
                        return;
                    }
                    if (p.ExitCode == 0) SetupLog.Info("目录权限已授予 Users 修改: " + dir);
                    else SetupLog.Warn("icacls 退出码 " + p.ExitCode + " out=" + so.Trim() + " err=" + se.Trim());
                }
            }
            catch (Exception ex)
            {
                // 失败不阻断安装
                SetupLog.Warn("授予目录权限失败（不阻断安装）: " + ex.Message);
            }
        }

        // ================= 快捷方式（WScript.Shell COM，免外部依赖） =================

        private static string CreateShortcut(string lnkPath, string target, string workDir, string description)
        {
            try
            {
                string parent = Path.GetDirectoryName(lnkPath);
                if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);

                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return "系统缺少 WScript.Shell";
                object shell = Activator.CreateInstance(shellType);
                object lnk = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell,
                    new object[] { lnkPath });
                Type lt = lnk.GetType();
                lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { target });
                lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { workDir });
                lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { target + ",0" });
                lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { description });
                lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        // ================= 驱动服务检测（只读） =================

        public static bool IsDriverServiceInstalled()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\zntport"))
                {
                    if (k != null) return true;
                }
            }
            catch { }
            return false;
        }

        public static bool IsDriverServiceRunning()
        {
            try
            {
                using (ServiceController sc = new ServiceController("zntport"))
                {
                    return sc.Status == ServiceControllerStatus.Running;
                }
            }
            catch { return false; }
        }

        // ================= 工具 =================

        private static void Report(InstallContext ctx, int percent, string text)
        {
            if (percent < 0) percent = 0;
            if (percent > 100) percent = 100;
            if (ctx.Progress != null)
            {
                try { ctx.Progress(percent, text); } catch { }
            }
        }

        private static InstallOutcome Fail(InstallOutcome o, int code, string message)
        {
            o.ExitCode = code;
            o.Message = message;
            SetupLog.Error("安装失败 exit=" + code + ": " + message);
            return o;
        }
    }
}
