using System;
using System.IO;

namespace BrzClevoFanControlSetup
{
    /// <summary>命令行选项：/S 静默、/Dir=路径、/NoShortcuts、/NoLaunch、/NoDriver、/Launch（静默模式下显式要求启动）。</summary>
    internal sealed class SetupOptions
    {
        public const string DefaultInstallDir = @"C:\MyEcFanCtrl";

        public bool Silent;
        public string Dir = DefaultInstallDir;
        public bool NoShortcuts;
        public bool NoLaunch;
        public bool NoDriver;
        public bool ForceLaunch;   // 仅静默模式用：/Launch 显式要求装完启动

        public static SetupOptions Parse(string[] args)
        {
            SetupOptions o = new SetupOptions();
            if (args == null) return o;
            for (int i = 0; i < args.Length; i++)
            {
                string raw = args[i];
                if (string.IsNullOrEmpty(raw)) continue;
                string a = raw.Trim();
                if (!a.StartsWith("/") && !a.StartsWith("-")) continue;
                a = a.Substring(1);

                string key = a, value = null;
                int eq = a.IndexOf('=');
                if (eq >= 0) { key = a.Substring(0, eq); value = a.Substring(eq + 1); }

                switch (key.ToLowerInvariant())
                {
                    case "s":
                    case "silent":
                        o.Silent = true;
                        break;
                    case "dir":
                    case "d":
                        if (!string.IsNullOrEmpty(value)) o.Dir = value.Trim().Trim('"');
                        else if (i + 1 < args.Length) { o.Dir = args[++i].Trim().Trim('"'); }
                        break;
                    case "noshortcuts":
                        o.NoShortcuts = true;
                        break;
                    case "nolaunch":
                        o.NoLaunch = true;
                        break;
                    case "nodriver":
                        o.NoDriver = true;
                        break;
                    case "launch":
                        o.ForceLaunch = true;
                        break;
                }
            }
            if (string.IsNullOrEmpty(o.Dir)) o.Dir = DefaultInstallDir;
            try { o.Dir = Path.GetFullPath(o.Dir); } catch { o.Dir = DefaultInstallDir; }
            return o;
        }
    }
}
