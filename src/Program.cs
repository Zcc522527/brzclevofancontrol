using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MyEcFanCtrl
{
    internal static class Program
    {
        private const string MutexName = "Local\\BrzClevoFanControl_SingleInstance";

        [STAThread]
        private static void Main(string[] args)
        {
            // 1.7.0 诊断开关：BrzClevoFanControl.exe --ecdiag [输出文件] 只做驱动释放/服务检测并把结果写成文本后退出（不进 UI、不建单实例锁、不碰 EC 写入）
            if (args != null && args.Length > 0 && string.Equals(args[0], "--ecdiag", StringComparison.OrdinalIgnoreCase))
            {
                RunEcDiag(args.Length > 1 ? args[1] : null);
                return;
            }

            // 1.8.1 诊断开关（默认关闭）：--fanlog 把每次真实写 EC 的占空比打到 %TEMP%\BrzClevoFanControl_fanlog.txt
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--fanlog", StringComparison.OrdinalIgnoreCase)) { frmMain.FanLogEnabled = true; break; }
                }
            }

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += OnThreadException;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

            bool createdNew;
            using (Mutex single = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("程序已在运行。\r\n请在系统托盘的图标上双击打开，或右键选择「退出程序」。", "BrzClevoFanControl",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new frmMain());
            }
        }

        private static void RunEcDiag(string outPath)
        {
            string report;
            try { report = EcDriverBootstrap.Diagnostics(); }
            catch (Exception ex) { report = "diag error: " + ex.GetType().Name + ": " + ex.Message; }
            try
            {
                string path = string.IsNullOrEmpty(outPath)
                    ? Path.Combine(Path.GetTempPath(), "BrzClevoFanControl_ecdiag.txt")
                    : outPath;
                File.WriteAllText(path, report, new UTF8Encoding(false));
            }
            catch { }
        }

        private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            frmMain.EmergencyRecover();
            string msg = e.Exception == null ? "" : (e.Exception.GetType().Name + "\r\n" + e.Exception.Message);
            MessageBox.Show("程序遇到未处理的错误，已尝试把风扇交回 EC 自动控制。\r\n\r\n" + msg +
                            "\r\n\r\n如风扇状态异常，请重新启动本程序；必要时重启电脑可恢复硬件默认控制。",
                "BrzClevoFanControl", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            frmMain.EmergencyRecover();
        }

        [DllImport("user32.dll")]
        private static extern bool ShowWindowAsync(IntPtr hWnd, int cmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        internal static void BringToFront(Process p)
        {
            try
            {
                if (p != null && p.MainWindowHandle != IntPtr.Zero)
                {
                    ShowWindowAsync(p.MainWindowHandle, 9);
                    SetForegroundWindow(p.MainWindowHandle);
                }
            }
            catch { }
        }
    }
}
