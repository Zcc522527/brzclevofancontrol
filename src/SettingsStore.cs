using System;
using System.IO;
using System.Collections.Generic;

namespace MyEcFanCtrl
{
    /// <summary>AppSettings.ini / EcCurves.ini 读写。旧键名全部保留可读、可写回（便于回滚旧版）。</summary>
    internal sealed class SettingsStore
    {
        private const string Sec = "GeneralSettings";
        private const string SecCpuT = "CPU_Temp";
        private const string SecCpuP = "CPU_Fan_Power";
        private const string SecGpuT = "GPU_Temp";
        private const string SecGpuP = "GPU_Fan_Power";

        public string AppIniPath;
        public string CurveIniPath;

        // ---- 配置项（默认值即"空配置也能跑"的缺省） ----
        public bool ShowRpm = true;              // cbShowRPM
        public bool EnableWdt = true;            // cbEnaWDT
        public bool StartMin = false;            // cbStartMin
        public bool IgnoreAbnormalHigh = false;  // cbIgnAbnrHiTemp
        public bool PlotOnChange = false;        // cbPlotOnChange
        public bool OnlyWhenVisible = true;      // OnlyWhenVisible（新）
        public int RefreshMs = 500;              // RefreshMs（新）
        public FanMode StartPreset = FanMode.Balanced;  // startPreset（新）
        public LogoutAction LogoutMode = LogoutAction.Auto;
        public int LogoutFixVal = 80;
        public int WinX = int.MinValue, WinY = int.MinValue, WinW = 0, WinH = 0;

        // ---- 自定义曲线（EcCurves.ini 原值，不钳制、不改写） ----
        public ushort[] CpuT = PresetCurves.Clone(PresetCurves.BalancedT);
        public ushort[] CpuP = PresetCurves.Clone(PresetCurves.BalancedP);
        public ushort[] GpuT = PresetCurves.Clone(PresetCurves.BalancedT);
        public ushort[] GpuP = PresetCurves.Clone(PresetCurves.BalancedP);
        public bool CurvesFromFile;

        public SettingsStore(string baseDir)
        {
            AppIniPath = System.IO.Path.Combine(baseDir, "AppSettings.ini");
            CurveIniPath = System.IO.Path.Combine(baseDir, "EcCurves.ini");
        }

        // ------------------------------------------------------------------ load
        public void Load()
        {
            Ini_File ini = new Ini_File(AppIniPath);
            string v = "";
            bool hasIni = File.Exists(AppIniPath);

            ShowRpm = ReadBool(ini, hasIni, "cbShowRPM", true);
            EnableWdt = ReadBool(ini, hasIni, "cbEnaWDT", true);
            StartMin = ReadBool(ini, hasIni, "cbStartMin", false);
            IgnoreAbnormalHigh = ReadBool(ini, hasIni, "cbIgnAbnrHiTemp", false);
            PlotOnChange = ReadBool(ini, hasIni, "cbPlotOnChange", false);

            int refresh;
            v = ReadStr(ini, hasIni, "RefreshMs");
            RefreshMs = (int.TryParse(v, out refresh) && (refresh == 200 || refresh == 500 || refresh == 1000)) ? refresh : 500;

            OnlyWhenVisible = ReadBool(ini, hasIni, "OnlyWhenVisible", true);

            // 启动模式：新键 startPreset 优先；否则回退旧键 gbxStartMode（0=Auto 1=Max 2=自定义）
            int sp;
            v = ReadStr(ini, hasIni, "startPreset");
            if (int.TryParse(v, out sp) && sp >= 0 && sp <= 4)
            {
                StartPreset = (FanMode)sp;
            }
            else
            {
                int legacy;
                v = ReadStr(ini, hasIni, "gbxStartMode");
                if (int.TryParse(v, out legacy))
                {
                    if (legacy == 0) StartPreset = FanMode.Auto;
                    else if (legacy == 1) StartPreset = FanMode.Performance;  // 旧 Max → 性能档（Max 不再作为启动模式）
                    else StartPreset = FanMode.Custom;
                }
                else
                {
                    StartPreset = FanMode.Balanced;
                }
            }

            // 关机/注销行为：新键 LogoutMode 优先；旧键 gbxLogoutMode 是 GroupBox.Controls 下标
            // （旧代码 frmMain.cs:2898-2900 加入顺序 tbLogoutFixVal[0] / rbLogoutFixVal[1] / rbLogoutAuto[2]，
            //   读回走 SetRbtnCheckInGrbx(:992-999) 直接按该下标取控件）→ 1=固定值，2=自动，其它=自动（旧默认勾选 rbLogoutAuto）
            v = ReadStr(ini, hasIni, "LogoutMode");
            if (string.Equals(v, "auto", StringComparison.OrdinalIgnoreCase)) LogoutMode = LogoutAction.Auto;
            else if (string.Equals(v, "max", StringComparison.OrdinalIgnoreCase)) LogoutMode = LogoutAction.Max;
            else if (string.Equals(v, "fix", StringComparison.OrdinalIgnoreCase)) LogoutMode = LogoutAction.Fix;
            else
            {
                int legacyOut;
                v = ReadStr(ini, hasIni, "gbxLogoutMode");
                LogoutMode = (int.TryParse(v, out legacyOut) && legacyOut == 1) ? LogoutAction.Fix : LogoutAction.Auto;
            }

            int fixVal;
            v = ReadStr(ini, hasIni, "tbLogoutFixVal");
            LogoutFixVal = (int.TryParse(v, out fixVal) && fixVal >= 1 && fixVal <= 100) ? fixVal : 80;

            int x, y, w, h;
            if (int.TryParse(ReadStr(ini, hasIni, "WinW"), out w) && int.TryParse(ReadStr(ini, hasIni, "WinH"), out h)
                && w >= 480 && h >= 560)
            {
                WinW = w; WinH = h;
                WinX = int.TryParse(ReadStr(ini, hasIni, "WinX"), out x) ? x : int.MinValue;
                WinY = int.TryParse(ReadStr(ini, hasIni, "WinY"), out y) ? y : int.MinValue;
            }

            LoadCurves();
        }

        private static string ReadStr(Ini_File ini, bool fileExists, string key)
        {
            if (!fileExists) return "";
            string val = "";
            try { ini.IniReadValue(Sec, key, ref val); }
            catch { return ""; }
            return val ?? "";
        }

        private static bool ReadBool(Ini_File ini, bool fileExists, string key, bool def)
        {
            string s = ReadStr(ini, fileExists, key);
            bool b;
            return bool.TryParse(s, out b) ? b : def;
        }

        /// <summary>读 EcCurves.ini 的用户自定义曲线（原值，不钳制）。读不到/不合法则回退均衡默认并标记。</summary>
        public void LoadCurves()
        {
            CurvesFromFile = false;
            ushort[] ct = new ushort[PresetCurves.PointCount], cp = new ushort[PresetCurves.PointCount];
            ushort[] gt = new ushort[PresetCurves.PointCount], gp = new ushort[PresetCurves.PointCount];
            bool ok = File.Exists(CurveIniPath);
            if (ok)
            {
                Ini_File ini = new Ini_File(CurveIniPath);
                ok = ReadCurve(ini, SecCpuT, ct) && ReadCurve(ini, SecCpuP, cp)
                     && ReadCurve(ini, SecGpuT, gt) && ReadCurve(ini, SecGpuP, gp);
            }
            if (ok)
            {
                CpuT = ct; CpuP = cp; GpuT = gt; GpuP = gp;
                CurvesFromFile = true;
            }
            else
            {
                CpuT = PresetCurves.Clone(PresetCurves.BalancedT);
                CpuP = PresetCurves.Clone(PresetCurves.BalancedP);
                GpuT = PresetCurves.Clone(PresetCurves.BalancedT);
                GpuP = PresetCurves.Clone(PresetCurves.BalancedP);
            }
        }

        private static bool ReadCurve(Ini_File ini, string section, ushort[] dst)
        {
            string val = "";
            for (int i = 0; i < PresetCurves.PointCount; i++)
            {
                val = "";
                ini.IniReadValue(section, i.ToString(), ref val);
                ushort u;
                if (!ushort.TryParse(val, out u)) return false;
                dst[i] = u;
            }
            return true;
        }

        // ------------------------------------------------------------------ save
        /// <summary>写 AppSettings.ini（全部键；旧键一并写回，便于回滚旧版程序）。</summary>
        public bool Save(out string err)
        {
            err = null;
            try
            {
                Ini_File ini = new Ini_File(AppIniPath);
                List<string> exp = new List<string>();
                Action<string, string> w = delegate(string k, string v)
                {
                    ini.IniWriteValue(Sec, k, v);
                    exp.Add(k + "=" + v);
                };
                w("cbPlotOnChange", PlotOnChange.ToString());
                w("cbEnaWDT", EnableWdt.ToString());
                w("gbxStartMode", LegacyStartMode().ToString());
                w("cbShowRPM", ShowRpm.ToString());
                w("cbStartMin", StartMin.ToString());
                w("cbIgnAbnrHiTemp", IgnoreAbnormalHigh.ToString());
                w("gbxLogoutMode", LegacyLogoutMode().ToString());
                w("tbLogoutFixVal", LogoutFixVal.ToString());
                // 新增键
                w("startPreset", ((int)StartPreset).ToString());
                w("LogoutMode", LogoutMode.ToString().ToLowerInvariant());
                w("RefreshMs", RefreshMs.ToString());
                w("OnlyWhenVisible", OnlyWhenVisible.ToString());
                if (WinW >= 480 && WinH >= 560)
                {
                    w("WinX", WinX.ToString());
                    w("WinY", WinY.ToString());
                    w("WinW", WinW.ToString());
                    w("WinH", WinH.ToString());
                }
                // WritePrivateProfileString 失败不抛异常（只读/无权限时静默丢弃），回读文件确认真的写进去了
                if (!VerifyWritten(AppIniPath, exp))
                {
                    err = "文件只读或无写权限";
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                err = ex.Message;
                return false;
            }
        }

        /// <summary>写 EcCurves.ini（只在用户主动保存自定义曲线时调用）。</summary>
        public bool SaveCurves(out string err)
        {
            err = null;
            try
            {
                Ini_File ini = new Ini_File(CurveIniPath);
                List<string> exp = new List<string>();
                for (int i = 0; i < PresetCurves.PointCount; i++)
                {
                    ini.IniWriteValue(SecCpuT, i.ToString(), CpuT[i].ToString());
                    ini.IniWriteValue(SecCpuP, i.ToString(), CpuP[i].ToString());
                    ini.IniWriteValue(SecGpuT, i.ToString(), GpuT[i].ToString());
                    ini.IniWriteValue(SecGpuP, i.ToString(), GpuP[i].ToString());
                }
                // 回读校验：每段抽验首末两点（WritePrivateProfileString 在只读/无权限时不抛异常）
                int last = PresetCurves.PointCount - 1;
                int[] idx = new int[] { 0, last };
                for (int n = 0; n < idx.Length; n++)
                {
                    int i = idx[n];
                    exp.Add(i + "=" + CpuT[i]);
                    exp.Add(i + "=" + CpuP[i]);
                    exp.Add(i + "=" + GpuT[i]);
                    exp.Add(i + "=" + GpuP[i]);
                }
                if (!VerifyWritten(CurveIniPath, exp))
                {
                    err = "EcCurves.ini 未写入（文件只读或无写权限）";
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                err = ex.Message;
                return false;
            }
        }

        /// <summary>回读文件文本，确认期望的 key=value 行确实在位（Ini 写入 API 失败不抛异常）。</summary>
        private static bool VerifyWritten(string path, List<string> expectLines)
        {
            string text;
            try { text = File.ReadAllText(path); }
            catch { return false; }
            string[] lines = text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int k = 0; k < expectLines.Count; k++)
            {
                bool found = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Trim() == expectLines[k]) { found = true; break; }
                }
                if (!found) return false;
            }
            return true;
        }

        private int LegacyStartMode()
        {
            // 旧版 gbxStartMode 是 GroupBox.Controls 下标：0=Auto 1=Max 2=Customize。
            // 新版没有独立 Max 启动档：只有 Auto 写 0，其余（静音/均衡/性能/自定义）统一写 2（旧版按自定义曲线跑）。
            if (StartPreset == FanMode.Auto) return 0;
            return 2;
        }

        private int LegacyLogoutMode()
        {
            // 旧版 gbxLogoutMode 是 GroupBox.Controls 下标：1=固定值（rbLogoutFixVal） 2=自动（rbLogoutAuto）。
            // 新版"最大"旧版无对应值 → 写 2（自动），避免旧版误按固定值跑。
            return LogoutMode == LogoutAction.Fix ? 1 : 2;
        }
    }
}
