using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace MyEcFanCtrl;

/// <summary>
/// 内置 EC 驱动引导：exe 自带 ClevoEcInfo.dll / Ntport.dll / 原厂安装器（EmbeddedResource，前缀 ec.）。
/// 启动时把 DLL 释放到程序目录（目录不可写、或现有文件哈希不一致又覆盖不了时，退到 %LOCALAPPDATA%\BrzClevoFanControl\ec），
/// 并把释放目录加进 DLL 搜索路径，让 ClevoEcInfo.dll 内部 LoadLibrary("ntport.dll") 能命中；
/// 另外提供只读的服务状态检测与“一键拉起内置原厂安装器”。
/// </summary>
internal static class EcDriverBootstrap
{
    private const string ResourcePrefix = "ec.";
    private const string ServiceName = "zntport";
    private const string DllName = "ClevoEcInfo.dll";
    private const string NtportName = "Ntport.dll";
    private const string DriverTempFolder = "BrzClevoFanControl_Driver";

    /// <summary>EC 运行必需、Prepare() 要释放的文件。</summary>
    private static readonly string[] CoreFiles = { DllName, NtportName };

    /// <summary>一键安装时整套释放的原厂安装包文件。</summary>
    private static readonly string[] PackageFiles =
    {
        "NTPortDrvSetup.exe", "ZNTPORT.SYS", NtportName,
        "NTPORT2.REG", "NTPORTVB6.REG", "Install.cmd", "驱动说明.txt"
    };

    /// <summary>所有内嵌资源名（ec.xxx），给诊断与自检用。</summary>
    private static readonly string[] AllFiles =
    {
        DllName, NtportName, "ZNTPORT.SYS",
        "NTPORT2.REG", "NTPORTVB6.REG", "NTPortDrvSetup.exe", "Install.cmd", "驱动说明.txt"
    };

    /// <summary>最近一次成功释放的目录（工作目录或备用目录）。</summary>
    public static string ReleaseDirectory { get; private set; }

    /// <summary>Prepare() 返回的 ClevoEcInfo.dll 完整路径。</summary>
    public static string PreparedDllPath { get; private set; }

    /// <summary>本次是否真的从内嵌资源写了文件（false = 复用磁盘上哈希一致的既有文件）。</summary>
    public static bool UsedEmbeddedFiles { get; private set; }

    /// <summary>当前释放目录是否落在备用目录（%LOCALAPPDATA%）。</summary>
    public static bool UsingFallbackDirectory
    {
        get { return ReleaseDirectory != null && !SamePath(ReleaseDirectory, AppDomain.CurrentDomain.BaseDirectory); }
    }

    /// <summary>zntport 服务是否已注册。</summary>
    public static bool DriverServiceInstalled { get { return IsDriverServiceInstalled(); } }

    /// <summary>zntport 服务是否正在运行。</summary>
    public static bool DriverRunning { get { return IsDriverRunning(); } }

    // ============================================================ 释放与加载准备

    /// <summary>
    /// 在 new ClevoEcInfo() 之前调用。返回可加载的 ClevoEcInfo.dll 完整路径。
    /// 失败（目录不可写且无既有可用文件等）抛 InvalidOperationException，消息含原因与目录。
    /// </summary>
    public static string Prepare()
    {
        if (PreparedDllPath != null && File.Exists(PreparedDllPath))
        {
            EnsureDllSearchDir(Path.GetDirectoryName(PreparedDllPath));
            return PreparedDllPath;
        }

        List<string> failures = new List<string>();
        foreach (string dir in CandidateDirectories())
        {
            try
            {
                string path = PrepareIn(dir);
                PreparedDllPath = path;
                return path;
            }
            catch (Exception ex)
            {
                failures.Add(dir + " → " + ex.GetType().Name + ": " + ex.Message);
                Log("[EcDriver] 释放到 " + dir + " 失败: " + ex.GetType().Name + ": " + ex.Message);
            }
        }
        throw new InvalidOperationException("内置 EC 驱动释放失败（已尝试：" + string.Join(" | ", failures.ToArray()) + "）");
    }

    private static IEnumerable<string> CandidateDirectories()
    {
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        if (!string.IsNullOrEmpty(baseDir))
        {
            yield return baseDir.TrimEnd('\\');
        }
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrEmpty(local))
        {
            string fallback = Path.Combine(Path.Combine(local, "BrzClevoFanControl"), "ec");
            if (string.IsNullOrEmpty(baseDir) || !SamePath(fallback, baseDir))
            {
                yield return fallback;
            }
        }
    }

    private static string PrepareIn(string dir)
    {
        Directory.CreateDirectory(dir);

        bool wrote = false;
        List<string> notes = new List<string>();
        foreach (string name in CoreFiles)
        {
            string target = Path.Combine(dir, name);
            byte[] data = ReadResource(name);
            if (data == null)
            {
                if (!File.Exists(target))
                {
                    throw new FileNotFoundException("内嵌资源缺失且本地也没有该文件: " + name, target);
                }
                notes.Add(name + ": 无内嵌资源，沿用本地文件");
                continue;
            }
            string want = Sha256Hex(data);
            bool exists = File.Exists(target);
            if (exists && string.Equals(Sha256File(target), want, StringComparison.OrdinalIgnoreCase))
            {
                notes.Add(name + ": 已存在且哈希一致，跳过写入");
                continue;
            }
            try
            {
                WriteAtomic(target, data);
                wrote = true;
                notes.Add(name + ": 已从内嵌资源释放 " + data.Length + " B / sha256 " + want.Substring(0, 16));
            }
            catch (Exception ex) when (exists)
            {
                // 1.7.1：目标在但哈希不一致又覆盖不了（被占用/只读），不能沿用旧文件（可能是错误版本）→
                // 抛出去让 Prepare() 的候选目录循环自动回退到下一个目录（%LOCALAPPDATA%\BrzClevoFanControl\ec）。
                // 哈希一致的情况在上面已 continue，正常路径不会被误伤。
                throw new IOException("覆盖失败且现有文件哈希不一致: " + name, ex);
            }
        }

        string dllPath = Path.Combine(dir, DllName);
        if (!File.Exists(dllPath))
        {
            throw new FileNotFoundException("释放后仍找不到 " + DllName, dllPath);
        }

        EnsureDllSearchDir(dir);

        ReleaseDirectory = dir;
        UsedEmbeddedFiles = wrote;
        Log("[EcDriver] 释放目录=" + dir + " | 本次写入内嵌资源=" + wrote + " | " + string.Join(" ; ", notes.ToArray()));
        return dllPath;
    }

    /// <summary>把释放目录加进 DLL 搜索路径；释放目录就是程序目录时（搜索顺序首位）即使失败也可继续。</summary>
    private static void EnsureDllSearchDir(string dir)
    {
        if (string.IsNullOrEmpty(dir)) return;
        if (NativeMethods.SetDllDirectory(dir)) return;
        int err = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
        if (SamePath(dir, AppDomain.CurrentDomain.BaseDirectory))
        {
            Log("[EcDriver] SetDllDirectory 返回失败(win32=" + err + ")，但 " + dir + " 即程序目录，仍在搜索顺序首位");
            return;
        }
        throw new InvalidOperationException("SetDllDirectory 失败(win32=" + err + ")，目录: " + dir);
    }

    private static void WriteAtomic(string target, byte[] data)
    {
        string tmp = target + ".tmp" + Process.GetCurrentProcess().Id;
        try
        {
            File.WriteAllBytes(tmp, data);
            File.Copy(tmp, target, true);
        }
        finally
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
        }
    }

    // ============================================================ 驱动服务状态（只读）

    /// <summary>zntport 服务是否已注册（注册表项存在，或 OpenService 成功）。不弹权限框。</summary>
    public static bool IsDriverServiceInstalled()
    {
        try
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + ServiceName))
            {
                if (k != null) return true;
            }
        }
        catch { }
        return QueryServiceState() >= 0;
    }

    /// <summary>zntport 服务是否正在运行（QueryServiceStatus == SERVICE_RUNNING）。</summary>
    public static bool IsDriverRunning()
    {
        return QueryServiceState() == (int)NativeMethods.SERVICE_RUNNING;
    }

    /// <summary>返回 dwCurrentState；-1 = 查询失败（无权限/服务不存在）。</summary>
    private static int QueryServiceState()
    {
        IntPtr scm = IntPtr.Zero;
        IntPtr svc = IntPtr.Zero;
        try
        {
            scm = NativeMethods.OpenSCManager(null, null, NativeMethods.SC_MANAGER_CONNECT);
            if (scm == IntPtr.Zero) return -1;
            svc = NativeMethods.OpenService(scm, ServiceName, NativeMethods.SERVICE_QUERY_STATUS);
            if (svc == IntPtr.Zero) return -1;
            NativeMethods.SERVICE_STATUS st;
            if (!NativeMethods.QueryServiceStatus(svc, out st)) return -1;
            return (int)st.dwCurrentState;
        }
        catch { return -1; }
        finally
        {
            if (svc != IntPtr.Zero) NativeMethods.CloseServiceHandle(svc);
            if (scm != IntPtr.Zero) NativeMethods.CloseServiceHandle(scm);
        }
    }

    // ============================================================ 一键安装内置驱动

    /// <summary>
    /// 把内嵌的原厂安装包整套释放到 %TEMP%\BrzClevoFanControl_Driver\ 后提权启动 NTPortDrvSetup.exe。
    /// 不改系统目录、不自己 sc create。返回是否成功拉起；message 可直接给状态条/toast。
    /// </summary>
    public static bool InstallEmbeddedDriver(out string message)
    {
        string dir = Path.Combine(Path.GetTempPath(), DriverTempFolder);
        try
        {
            Directory.CreateDirectory(dir);
            int written = 0;
            foreach (string name in PackageFiles)
            {
                byte[] data = ReadResource(name);
                if (data == null) continue;
                string target = Path.Combine(dir, name);
                if (File.Exists(target) && string.Equals(Sha256File(target), Sha256Hex(data), StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                WriteAtomic(target, data);
                written++;
            }
            // 1.7.1：拉起安装器前逐个复核已释放文件的哈希，任一不符就不启动安装器
            foreach (string name in PackageFiles)
            {
                byte[] data = ReadResource(name);
                if (data == null) continue;
                string target = Path.Combine(dir, name);
                if (!File.Exists(target) ||
                    !string.Equals(Sha256File(target), Sha256Hex(data), StringComparison.OrdinalIgnoreCase))
                {
                    message = "内置驱动释放校验失败：" + name;
                    Log("[EcDriver] " + message + " | 目录=" + dir);
                    return false;
                }
            }
            string setup = Path.Combine(dir, "NTPortDrvSetup.exe");
            if (!File.Exists(setup))
            {
                message = "内置驱动安装器释放失败（目录：" + dir + "）";
                Log("[EcDriver] " + message);
                return false;
            }
            Process.Start(new ProcessStartInfo
            {
                FileName = setup,
                WorkingDirectory = dir,
                UseShellExecute = true,
                Verb = "runas"
            });
            message = "已拉起内置驱动安装器，安装完成后点「重试」";
            Log("[EcDriver] " + message + " | 释放目录=" + dir + " 本次写入=" + written + " 个文件");
            return true;
        }
        catch (Win32Exception wex)
        {
            // 1223 = ERROR_CANCELLED（用户在 UAC 弹窗点了“否”）
            message = wex.NativeErrorCode == 1223
                ? "已取消安装（UAC 未确认）"
                : "无法启动内置驱动安装器：" + ShortErr(wex.Message);
            Log("[EcDriver] " + message + " | win32=" + wex.NativeErrorCode);
            return false;
        }
        catch (Exception ex)
        {
            message = "释放内置驱动失败：" + ShortErr(ex.Message);
            Log("[EcDriver] " + message + " | 目录=" + dir + " | " + ex.GetType().Name);
            return false;
        }
    }

    // ============================================================ 诊断

    public static string Diagnostics()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("time=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("version=" + typeof(EcDriverBootstrap).Assembly.GetName().Version);
        sb.AppendLine("baseDir=" + AppDomain.CurrentDomain.BaseDirectory);
        sb.AppendLine("localAppData=" + Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

        List<string> res = new List<string>();
        foreach (string name in AllFiles)
        {
            byte[] data = ReadResource(name);
            res.Add(name + "(resource=" + (data == null ? "缺失" : data.Length + "B") + ")");
        }
        sb.AppendLine("embedded=" + string.Join(", ", res.ToArray()));

        string prepareError = "";
        try { Prepare(); }
        catch (Exception ex) { prepareError = ex.GetType().Name + ": " + ex.Message; }

        sb.AppendLine("releaseDir=" + (ReleaseDirectory ?? "(null)"));
        sb.AppendLine("usingFallbackDir=" + UsingFallbackDirectory);
        sb.AppendLine("preparedDll=" + (PreparedDllPath ?? "(null)"));
        sb.AppendLine("usedEmbeddedFiles=" + UsedEmbeddedFiles);
        sb.AppendLine("prepareError=" + prepareError);

        foreach (string name in CoreFiles)
        {
            string p = ReleaseDirectory == null ? null : Path.Combine(ReleaseDirectory, name);
            bool exists = p != null && File.Exists(p);
            sb.AppendLine("released[" + name + "]=" + (exists ? Sha256File(p) + " " + new FileInfo(p).Length + "B" : "不存在"));
        }
        string sysWow = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.SystemX86), "ntport.dll");
        sb.AppendLine("sysWow64[" + sysWow + "]=" + (File.Exists(sysWow) ? Sha256File(sysWow) : "不存在"));

        sb.AppendLine("serviceInstalled=" + IsDriverServiceInstalled());
        sb.AppendLine("serviceState=" + QueryServiceState() + " (4=Running, -1=查询失败)");
        sb.AppendLine("serviceRunning=" + IsDriverRunning());
        return sb.ToString();
    }

    // ============================================================ 资源与哈希

    private static byte[] ReadResource(string fileName)
    {
        try
        {
            using (Stream s = typeof(EcDriverBootstrap).Assembly.GetManifestResourceStream(ResourcePrefix + fileName))
            {
                if (s == null) return null;
                using (MemoryStream ms = new MemoryStream())
                {
                    s.CopyTo(ms);
                    return ms.ToArray();
                }
            }
        }
        catch { return null; }
    }

    internal static string Sha256Hex(byte[] data)
    {
        using (SHA256 sha = SHA256.Create())
        {
            return ToHex(sha.ComputeHash(data));
        }
    }

    private static string Sha256File(string path)
    {
        try
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (SHA256 sha = SHA256.Create())
            {
                return ToHex(sha.ComputeHash(fs));
            }
        }
        catch { return ""; }
    }

    private static string ToHex(byte[] hash)
    {
        StringBuilder sb = new StringBuilder(hash.Length * 2);
        for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
        return sb.ToString();
    }

    private static bool SamePath(string a, string b)
    {
        try
        {
            string fa = Path.GetFullPath(a).TrimEnd('\\');
            string fb = Path.GetFullPath(b).TrimEnd('\\');
            return string.Equals(fa, fb, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    private static string ShortErr(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = s.Replace("\r", " ").Replace("\n", " ").Trim();
        return s.Length <= 60 ? s : s.Substring(0, 60) + "…";
    }

    private static void Log(string line)
    {
        try { frmMain.WriteLog(line); } catch { }
    }
}
