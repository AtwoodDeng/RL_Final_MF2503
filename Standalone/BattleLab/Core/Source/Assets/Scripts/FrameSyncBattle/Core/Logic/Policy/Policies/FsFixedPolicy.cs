namespace FrameSyncBattle
{
    /// <summary>
    /// 固定槽位策略（回归/定向验证用，也是所有策略"不表态"时的宿主兜底）。
    ///
    /// 历史兼容：BattleLab 旧 <c>AutoResponder</c> 的 firstOption 恒回 <c>1</c>，
    /// 在 <c>%100</c> 解码下等价于 **slot 1（三选一的中间卡）**，而不是 slot 0。
    /// 所以默认 <c>slot = 1</c> 才能逐字节复现历史跑测；要"选第一张"显式传 0（编码为 100）。
    ///
    /// 行为：
    /// - 空候选 → false；
    /// - slot 越界 → 夹到 [0, count-1]；
    /// - 目标 slot 不可选 → 先向下（更小 slot）再向上（更大 slot）找最近的可选；
    /// - 全部不可选 → false。
    /// </summary>
    public sealed class FsFixedPolicy : ISelectionPolicy
    {
        private readonly int _slot;

        /// <param name="slot">目标槽位（0 基；默认 1 = 复刻历史 firstOption 的中间卡行为）。</param>
        public FsFixedPolicy(int slot = 1)
        {
            _slot = slot < 0 ? 0 : slot;
        }

        public string Name
        {
            get { return "fixed"; }
        }

        /// <summary>配置的固定槽位（未夹取前的值）。</summary>
        public int Slot
        {
            get { return _slot; }
        }

        public bool TryChoose(in FsSelectionContext ctx, out int returnCode, out string reason)
        {
            returnCode = 0;
            reason = null;

            if (ctx == null || ctx.Options == null || ctx.Options.Count == 0)
            {
                reason = "empty";
                return false;
            }

            int count = ctx.Options.Count;
            int target = FsSelectionCodec.ClampSlot(_slot, count);

            int slot = -1;
            if (IsSelectable(ctx, target))
            {
                slot = target;
            }
            else
            {
                for (int i = target - 1; i >= 0; i--)
                {
                    if (!IsSelectable(ctx, i)) continue;
                    slot = i;
                    break;
                }
                if (slot < 0)
                {
                    for (int i = target + 1; i < count; i++)
                    {
                        if (!IsSelectable(ctx, i)) continue;
                        slot = i;
                        break;
                    }
                }
            }

            if (slot < 0)
            {
                reason = "noSelectable";
                return false;
            }

            returnCode = FsSelectionCodec.EncodeOption(ctx.Kind, ctx.Options[slot]);
            reason = "fixed(slot=" + slot + (_slot != slot ? ",clampedFrom=" + _slot : string.Empty)
                     + ",payload=" + ctx.Options[slot].Slot + ")";
            return true;
        }

        private static bool IsSelectable(in FsSelectionContext ctx, int slot)
        {
            var opt = ctx.GetOption(slot);
            return opt != null && opt.Selectable;
        }
    }
}
