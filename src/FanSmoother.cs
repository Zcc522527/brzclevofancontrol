using System;

namespace MyEcFanCtrl
{
    /// <summary>
    /// 1.8.2 风扇占空比平滑器：纯逻辑，无 WinForms / EC 依赖，可脱离程序独立模拟测试。
    /// 每路风扇一个实例，每个控制周期（500ms）调用一次 Step：
    ///   温度非对称 EMA（升温 α_up=0.55 跟得上负载突增，降温 α_down=0.25 降得慢更稳）
    ///   → 查曲线得目标 → 迟滞死区(2 个百分点) → 变化限速(升 +8、降 -2 点/秒，按实际 dt 计)。
    /// 安全不弱化：原始温度（未经 EMA）≥90℃ 立即输出 100%，跳过死区与限速，并进入临界保持：
    ///            保持期间（除非原始温度 ≤87℃）恒为 100%，避免 89↔90℃ 抖动反复改写 EC；
    ///            原始温度 ≥85℃ 取消上升限速直接升到曲线目标（下限 30、上限 100 保留）。
    /// 输出写入 EC 为整数 %；内部保留小数累积（否则小 dt 时步长会被取整吃掉，长期漂移）。
    /// 阈值常量统一来自 PresetCurves（唯一真值）。
    /// </summary>
    internal sealed class FanSmoother
    {
        public const double AlphaUp = 0.55;     // 温度低通系数：升温时（更快跟上负载）
        public const double AlphaDown = 0.25;   // 温度低通系数：降温时（更稳、少忽快忽慢）
        public const double Deadband = 2.0;     // 占空比死区（百分点）
        public const double RisePerSec = 8.0;   // 上升限速（百分点/秒）
        public const double FallPerSec = 2.0;   // 下降限速（百分点/秒）
        public const int CriticalTemp = PresetCurves.HardMaxTemp;        // 90：≥ 立即 100%
        public const int CritReleaseTemp = PresetCurves.CritReleaseTemp; // 87：临界保持的释放阈值
        public const int HighTemp = PresetCurves.HighTemp;               // 85：≥ 取消上升限速
        public const int MinDuty = PresetCurves.MinDuty;                 // 30
        public const int MaxDuty = PresetCurves.MaxDuty;                 // 100

        private readonly Func<int, int> _curveDuty;
        private double _filtered;            // 滤波后温度（℃）
        private double _out;                 // 当前输出（内部小数累积）
        private bool _snapPending = true;    // 还没拿到有效温度：下一个有效读数直接对齐
        private bool _critHold;              // 临界保持：进过 ≥90℃，除非 ≤87℃ 否则一直 100%

        public FanSmoother(Func<int, int> curveDuty)
        {
            if (curveDuty == null) throw new ArgumentNullException("curveDuty");
            _curveDuty = curveDuty;
            _out = MinDuty;
        }

        /// <summary>滤波后温度（℃），诊断/测试用。</summary>
        public double FilteredTemp { get { return _filtered; } }

        /// <summary>是否处于临界保持状态，诊断/测试用。</summary>
        public bool CritHold { get { return _critHold; } }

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

            double alpha = (rawTemp > _filtered) ? AlphaUp : AlphaDown;   // 1.8.2 非对称 EMA
            _filtered += alpha * (rawTemp - _filtered);
            int eval = (int)Math.Round(_filtered, MidpointRounding.AwayFromZero);

            if (rawTemp >= CriticalTemp) { _critHold = true; _out = MaxDuty; return Output; }   // 安全：立即 100%
            if (_critHold)
            {
                if (rawTemp > CritReleaseTemp) { _out = MaxDuty; return Output; }               // 90→87 迟滞保持
                _critHold = false;                                                             // ≤87℃ 解除，回正常路径
            }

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
            _critHold = rawTemp >= CriticalTemp;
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
