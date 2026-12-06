namespace FrameSyncBattle
{
    /// <summary>
    /// 品阶优先策略：在可选候选里选 <see cref="FsSelectionOption.Rarity"/> 最高者；
    /// 同 rarity 时按 <see cref="FsSelectionOption.Key"/> 字典序（Ordinal）稳定收敛，
    /// key 也相同时取更小 slot —— 保证"同输入必同输出"，可双跑对拍。
    ///
    /// 用途：作为"非平凡基线"（比随机强、比启发式弱），也用于快速验证策略链路是否真的在改变选择。
    /// </summary>
    public sealed class FsRarityFirstPolicy : ISelectionPolicy
    {
        public string Name
        {
            get { return "rarityFirst"; }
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

            int bestSlot = -1;
            int bestRarity = int.MinValue;
            string bestKey = null;

            for (int i = 0; i < ctx.Options.Count; i++)
            {
                var opt = ctx.Options[i];
                if (opt == null || !opt.Selectable) continue;

                bool better;
                if (bestSlot < 0)
                {
                    better = true;
                }
                else if (opt.Rarity != bestRarity)
                {
                    better = opt.Rarity > bestRarity;
                }
                else
                {
                    int cmp = string.CompareOrdinal(opt.Key ?? string.Empty, bestKey ?? string.Empty);
                    better = cmp < 0 || (cmp == 0 && i < bestSlot);
                }

                if (!better) continue;
                bestSlot = i;
                bestRarity = opt.Rarity;
                bestKey = opt.Key;
            }

            if (bestSlot < 0)
            {
                reason = "noSelectable";
                return false;
            }

            returnCode = FsSelectionCodec.EncodeOption(ctx.Kind, ctx.Options[bestSlot]);
            reason = "rarityFirst(rarity=" + bestRarity + ",slot=" + bestSlot + ",payload=" + ctx.Options[bestSlot].Slot + ")";
            return true;
        }
    }
}
