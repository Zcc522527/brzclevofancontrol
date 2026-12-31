using System;

namespace MyEcFanCtrl
{
    /// <summary>
    /// 1.8.2 温度跳变确认器：纯逻辑，无 WinForms / EC 依赖，可脱离程序独立模拟测试。
    /// 每路风扇一个实例，每个控制周期（500ms）调用一次 Filter。
    ///
    /// 目的：挡掉 EC 偶发的单次异常读数（稳态 55℃ 突然读到 92℃ / 0℃），不让它当步把风扇拉到 100%
    ///       并按降速限速长拖尾；同时保证真实高温不延迟：
    ///         · 原始读数 ≥95℃      → 当步接受（≥90℃ 立即 100% 由 FanSmoother 执行，不经过本类）
    ///         · 单步跳变 >25℃       → 视为可疑，首次沿用可信参考，连续第 2 次仍可疑即接受（约 1s 放行）
    ///         · 极低读数 <15℃       → 沿用 1.8.1 行为：最多连续 3 次即放行，但永不写入可信参考
    /// 可信参考（TrustedTemp）只由合理读数（≥25℃）更新：EC 整包垃圾读数不会把它写坏，
    /// 因此低侧保护不会像 1.8.1 那样"确认一次 0℃ 后永久失效"。
    /// </summary>
    internal sealed class TempSpikeGuard
    {
        public const int JumpDelta = 25;         // 单步跳变判定阈值（℃）
        public const int ConfirmJump = 2;        // 跳变连续出现 2 次即为真并接受
        public const int VeryLowTemp = 15;       // 极低读数阈值（℃）
        public const int TrustedLowTemp = 25;    // 可信参考的下限：低于此值的读数不得写入参考
        public const int ConfirmVeryLow = 3;     // 极低读数连续 3 次判定为真（沿用 1.8.1）
        public const int HardAcceptTemp = 95;    // ≥ 立即接受（安全：不能延迟真高温满转）
        public const int AbnormalTemp = 140;     // IgnoreAbnormalHigh 开关下的异常高温阈值
        public const int AbnormalDelta = 40;
        public const int ConfirmAbnormal = 4;    // 异常高温最多忽略 3 次，第 4 次接受（沿用 1.8.1）

        private const int KindNone = 0, KindUp = 1, KindDown = 2, KindVeryLow = 3, KindAbnormal = 4;

        private int _trusted = -1;              // 可信参考温度（-1 = 还没有可信读数）
        private int _pendingKind = KindNone;    // 正在确认的可疑类型
        private int _pendingCount;              // 连续出现次数

        /// <summary>当前可信参考温度（℃），-1 表示尚无。</summary>
        public int TrustedTemp { get { return _trusted; } }

        /// <summary>当前可疑计数（诊断/测试用）。</summary>
        public int PendingCount { get { return _pendingCount; } }

        /// <summary>只清挂起计数，不动可信参考（切模式、读失败重试时用）。</summary>
        public void ResetPending()
        {
            _pendingKind = KindNone;
            _pendingCount = 0;
        }

        /// <summary>过滤一次原始读数，返回本步应使用的温度（℃）。</summary>
        public int Filter(int temp, bool ignoreAbnormalHigh)
        {
            if (temp < 0) return _trusted >= 0 ? _trusted : temp;   // 无效读数：沿用可信参考

            // 冷启动：还没有可信参考，任何一次 ≥0 的读数都先接受（与 1.8.1 一致：启动时 EC 首次读数直通）
            if (_trusted < 0) { Accept(temp); return temp; }

            // 安全优先：≥95℃ 当步接受（也覆盖 >140℃ 的真高温，不能被高侧忽略规则吃掉）
            if (temp >= HardAcceptTemp) { Accept(temp); return temp; }

            int kind, limit;
            if (ignoreAbnormalHigh && temp > AbnormalTemp && temp - _trusted > AbnormalDelta)
            {
                // 注：>140 与 ≥95 有交集，上面那条规则已先返回，本分支实际不可达；
                //     保留以兼容 IgnoreAbnormalHigh 配置项的既有语义，日后若上调门槛仍然生效。
                kind = KindAbnormal; limit = ConfirmAbnormal;
            }
            else if (temp < VeryLowTemp) { kind = KindVeryLow; limit = ConfirmVeryLow; }
            else if (temp - _trusted > JumpDelta) { kind = KindUp; limit = ConfirmJump; }
            else if (_trusted - temp > JumpDelta) { kind = KindDown; limit = ConfirmJump; }
            else { Accept(temp); return temp; }

            if (_pendingKind == kind) _pendingCount++;
            else { _pendingKind = kind; _pendingCount = 1; }

            if (_pendingCount >= limit)
            {
                if (kind == KindVeryLow)
                {
                    // 放行（不无限压），但绝不写入可信参考：EC 垃圾整包结束后保护仍然有效
                    ResetPending();
                    return temp;
                }
                Accept(temp);
                return temp;
            }
            return _trusted;
        }

        private void Accept(int temp)
        {
            _pendingKind = KindNone;
            _pendingCount = 0;
            // 可信参考只由合理读数更新：低于 25℃ 的读数（0℃/1℃ 垃圾包）永远不能成为参考
            if (temp >= TrustedLowTemp) _trusted = temp;
        }
    }
}
