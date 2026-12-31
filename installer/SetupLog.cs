using System;
using System.IO;
using System.Text;

namespace BrzClevoFanControlSetup
{
    /// <summary>安装日志：固定写 %TEMP%\BrzClevoFanControl_Setup.log（追加写，每步一行，失败不抛出）。</summary>
    internal static class SetupLog
    {
        private static readonly object Gate = new object();
        private static string _path;

        public static string FilePath
        {
            get
            {
                if (_path == null) _path = Path.Combine(Path.GetTempPath(), "BrzClevoFanControl_Setup.log");
                return _path;
            }
        }

        public static void Init(string mode)
        {
            lock (Gate)
            {
                try
                {
                    File.AppendAllText(FilePath,
                        "==== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  BrzClevoFanControl Setup 1.8.2 [" + mode + "] ====\r\n",
                        new UTF8Encoding(false));
                }
                catch { }
            }
        }

        public static void Info(string message) { Write("INFO", message); }
        public static void Warn(string message) { Write("WARN", message); }
        public static void Error(string message) { Write("ERROR", message); }

        private static void Write(string level, string message)
        {
            lock (Gate)
            {
                try
                {
                    File.AppendAllText(FilePath,
                        DateTime.Now.ToString("HH:mm:ss.fff") + " [" + level + "] " + message + "\r\n",
                        new UTF8Encoding(false));
                }
                catch { }
            }
        }
    }
}
