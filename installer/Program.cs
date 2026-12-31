using System;
using System.Windows.Forms;

namespace BrzClevoFanControlSetup
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            SetupOptions opt = SetupOptions.Parse(args);
            if (opt.Silent) return RunSilent(opt);

            SetupLog.Init("gui-start");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm(opt));
            return SetupForm.LastExitCode;
        }

        /// <summary>静默安装：无窗口，退出码 0=成功 / 2=程序正在运行 / 3=其他失败。</summary>
        private static int RunSilent(SetupOptions opt)
        {
            SetupLog.Init("silent");
            SetupLog.Info("命令行: " + string.Join(" ", Environment.GetCommandLineArgs()));
            InstallContext ctx = new InstallContext();
            ctx.Dir = opt.Dir;
            ctx.DesktopShortcut = !opt.NoShortcuts;
            ctx.StartMenuShortcut = !opt.NoShortcuts;
            ctx.Launch = opt.ForceLaunch && !opt.NoLaunch;
            ctx.Driver = !opt.NoDriver;
            try
            {
                InstallOutcome o = InstallEngine.Install(ctx);
                SetupLog.Info("静默安装结束: exit=" + o.ExitCode + " msg=" + o.Message
                    + " launched=" + o.Launched + " driverOk=" + o.DriverOk
                    + " desktopLnk=" + o.DesktopShortcut + " startMenuLnk=" + o.StartMenuShortcut);
                return o.ExitCode;
            }
            catch (Exception ex)
            {
                SetupLog.Error("未处理异常: " + ex);
                return 3;
            }
        }
    }
}
