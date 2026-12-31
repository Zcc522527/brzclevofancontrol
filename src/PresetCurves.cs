using System;

namespace MyEcFanCtrl
{
    /// <summary>运行期风扇模式。0-4 可直接写入配置 startPreset；Max 仅运行期有效（应急满转）。</summary>
    internal enum FanMode
    {
        Quiet = 0,
        Balanced = 1,
        Performance = 2,
        Custom = 3,
        Auto = 4,
        Max = 5
    }

    internal enum LogoutAction
    {
        Auto = 0,
        Max = 1,
        Fix = 2
    }

    /// <summary>三套内置 7 点曲线预设 + 曲线求值/校验（唯一实现，写 EC 路径与界面显示共用）。</summary>
    internal static class PresetCurves
    {
        public const int PointCount = 7;
        public const int MinDuty = 30;      // 写 EC 路径统一地板（防低温停转锯齿）
        public const int MaxDuty = 100;
        public const int HardMaxTemp = 90;  // ≥90℃ 硬编码 100%
        public const int CritReleaseTemp = 87;  // 1.8.2 临界保持的释放阈值（90℃ 触发后 ≤87℃ 才退出，3℃ 迟滞）
        public const int HighTemp = 85;     // 1.8.2 ≥85℃ 取消上升限速（FanSmoother 用）
        public const int MinTemp = 35;
        public const int MaxTemp = 100;
        public const int MinPower = 30;

        public static readonly ushort[] QuietT = { 35, 45, 55, 65, 74, 82, 90 };
        public static readonly ushort[] QuietP = { 30, 32, 38, 46, 56, 70, 100 };
        public static readonly ushort[] BalancedT = { 35, 45, 50, 60, 70, 80, 90 };
        public static readonly ushort[] BalancedP = { 30, 45, 48, 55, 70, 85, 100 };
        public static readonly ushort[] PerfT = { 35, 42, 50, 60, 70, 78, 85 };
        public static readonly ushort[] PerfP = { 30, 45, 58, 70, 82, 92, 100 };

        public static ushort[] Clone(ushort[] src)
        {
            ushort[] d = new ushort[PointCount];
            for (int i = 0; i < PointCount; i++) d[i] = (i < src.Length) ? src[i] : (ushort)0;
            return d;
        }

        public static bool IsPreset(FanMode mode)
        {
            return mode == FanMode.Quiet || mode == FanMode.Balanced || mode == FanMode.Performance;
        }

        public static void Get(FanMode mode, out ushort[] t, out ushort[] p)
        {
            switch (mode)
            {
                case FanMode.Quiet: t = Clone(QuietT); p = Clone(QuietP); return;
                case FanMode.Performance: t = Clone(PerfT); p = Clone(PerfP); return;
                default: t = Clone(BalancedT); p = Clone(BalancedP); return;
            }
        }

        /// <summary>按曲线线性插值出原始功率%（未钳制）。</summary>
        public static int RawDuty(ushort[] t, ushort[] p, int temp)
        {
            if (temp >= HardMaxTemp) return MaxDuty;
            int idx = PointCount - 1;
            while (idx >= 0 && temp < t[idx]) idx--;
            if (idx < 0) return 0;
            if (idx >= PointCount - 1) return MaxDuty;
            int loT = t[idx], hiT = t[idx + 1], loP = p[idx], hiP = p[idx + 1];
            if (hiT <= loT) return hiP;
            return loP + (hiP - loP) * (temp - loT) / (hiT - loT);
        }

        /// <summary>写 EC 用的生效功率%（含 30% 地板与 100% 上限）。</summary>
        public static int Duty(ushort[] t, ushort[] p, int temp)
        {
            int raw = RawDuty(t, p, temp);
            if (raw < MinDuty) return MinDuty;
            if (raw > MaxDuty) return MaxDuty;
            return raw;
        }

        /// <summary>是否被 30% 地板钳制（界面角标用）。</summary>
        public static bool IsFloored(ushort[] t, ushort[] p, int temp)
        {
            return RawDuty(t, p, temp) < MinDuty;
        }

        /// <summary>校验 7 点曲线：温度 35–100 严格递增、功率 30–100、末点功率必须 100。</summary>
        public static bool Validate(ushort[] t, ushort[] p, out string err, out int badRow)
        {
            err = null;
            badRow = -1;
            for (int i = 0; i < PointCount; i++)
            {
                if (t[i] < MinTemp || t[i] > MaxTemp)
                {
                    err = "第 " + (i + 1) + " 点温度需在 " + MinTemp + "–" + MaxTemp + " ℃";
                    badRow = i;
                    return false;
                }
                if (i > 0 && t[i] <= t[i - 1])
                {
                    err = "第 " + (i + 1) + " 点温度必须大于前一点（严格递增）";
                    badRow = i;
                    return false;
                }
                if (p[i] < MinPower || p[i] > MaxDuty)
                {
                    err = "第 " + (i + 1) + " 点功率需在 " + MinPower + "–" + MaxDuty + " %";
                    badRow = i;
                    return false;
                }
            }
            if (p[PointCount - 1] != MaxDuty)
            {
                err = "第 7 点功率必须为 " + MaxDuty + " %";
                badRow = PointCount - 1;
                return false;
            }
            return true;
        }
    }
}
