using System;

namespace MyEcFanCtrl
{
    /// <summary>
    /// 1.8.1 风扇占空比平滑器：纯逻辑，无 WinForms / EC 依赖，可脱离程序独立模拟测试。
    /// 每路风扇一个实例，每个控制周期（500ms）调用一次 Step：
    ///   温度 EMA 低通(α=0.30) → 查曲线得目标 → 迟滞死区(2 个百分点) → 变化限速(升 +6、降 -2 点/秒，按实际 dt 计)。
    /// 安全不弱化：原始温度（未经 EMA）≥90℃ 立即输出 100%，跳过死区与限速；
    ///             原始温度 ≥85℃ 取消上升限速直接升到曲线目标（下限 30、上限 100 保留）。
    /// 输出写入 EC 为整数 %；内部保留小数累积（否则小 dt 时 6 点/秒 的步长会被取整吃掉，长期漂移）。
    /// </summary>
    internal sealed class FanSmoother
    {
        public const double Alpha = 0.30;       // 温度低通系数（每控制周期）
        public const double Deadband = 2.0;     // 占空比死区（百分点）
        public const double RisePerSec = 6.0;   // 上升限速（百分点/秒）
        public const double FallPerSec = 2.0;   // 下降限速（百分点/秒）
        public const int CriticalTemp = 90;     // ≥ 立即 100%
        public const int HighTemp = 85;         // ≥ 取消上升限速
        public const int MinDuty = 30;          // 与 PresetCurves.MinDuty 一致
        public const int MaxDuty = 100;         // 与 PresetCurves.MaxDuty 一致

        private readonly Func<int, int> _curveDuty;
        private double _filtered;            // 滤波后温度（℃）
        private double _out;                 // 当前输出（内部小数累积）
        private bool _snapPending = true;    // 还没拿到有效温度：下一个有效读数直接对齐

        public FanSmoother(Func<int, int> curveDuty)
        {
            if (curveDuty == null) throw new ArgumentNullException("curveDuty");
            _curveDuty = curveDuty;
            _out = MinDuty;
        }

        /// <summary>滤波后温度（℃），诊断/测试用。</summary>
        public double FilteredTemp { get { return _filtered; } }

        /// <summary>当前输出占空比（整数 %，即写入 EC 的值）。</summary>
        public int Output { get { return RoundDuty(_out); } }

        /// <summary>瞬时对齐：滤波温度 = 当前真实温度，输出 = 该温度下的曲线 Duty（切换模式/改曲线后不慢爬）。
        /// currentTemp &lt; 0（无有效读数）时只挂起对齐标记，等下一个有效读数再对齐。</summary>
        public void Reset(int currentTemp)
        {
            if (currentTemp < 0) { _snapPending = true; return; }
            Snap(currentTemp);
        }

        /// <summary>没有有效温度可用时的重置：输出先不动，等下一个有效读数瞬时对齐。</summary>
        public void ResetPending()
        {
            _snapPending = true;
        }

        /// <summary>推进一个控制周期。rawTemp 为未经 EMA 的原始温度（℃），dtSec 为距上次调用的实际秒数。</summary>
        public int Step(int rawTemp, double dtSec)
        {
            if (rawTemp < 0) return Output;              // 无有效读数：输出保持不变
            if (dtSec < 0) dtSec = 0;

            if (_snapPending) { Snap(rawTemp); return Output; }

            _filtered += Alpha * (rawTemp - _filtered);
            int eval = (int)Math.Round(_filtered, MidpointRounding.AwayFromZero);

            if (rawTemp >= CriticalTemp) { _out = MaxDuty; return Output; }   // 安全：立即 100%

            double desired = Clamp(_curveDuty(eval));
            double diff = desired - _out;
            if (Math.Abs(diff) < Deadband) return Output;                     // 死区：输出不变

            double maxRise = (rawTemp >= HighTemp) ? double.MaxValue : RisePerSec * dtSec;
            double maxFall = FallPerSec * dtSec;

            double move = diff;
            if (move > maxRise) move = maxRise;
            if (move < -maxFall) move = -maxFall;

            _out = Clamp(_out + move);
            return Output;
        }

        private void Snap(int rawTemp)
        {
            _filtered = rawTemp;
            _out = Clamp(_curveDuty(rawTemp));
            _snapPending = false;
        }

        private static double Clamp(double v)
        {
            if (v < MinDuty) return MinDuty;
            if (v > MaxDuty) return MaxDuty;
            return v;
        }

        private static int RoundDuty(double v)
        {
            return (int)Clamp(Math.Round(v, MidpointRounding.AwayFromZero));
        }
    }
}
