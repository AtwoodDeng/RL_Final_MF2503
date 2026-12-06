namespace FrameSyncBattle
{
    /// <summary>
    /// 带种子的均匀随机策略（团队目标"先随机"的默认实现）。
    ///
    /// 设计要点：
    /// - **不消耗战斗随机流**（不用 <c>battle.RandomGen</c>）：策略随机与战斗随机必须分离，
    ///   否则"换策略"和"换随机"会混在一起，无法做 A/B 对拍；
    /// - 种子由 (battleSeed, waveSeed, waveIndex, roundIndex, eventId, mapLevelId, kind, 候选指纹) 的
    ///   FNV-1a 链式混合得到：同 seed + 同上下文 → 同选择，跨进程/跨平台稳定；
    /// - 只在"可选"候选里均匀采样；**全部不可选返回 false**，由宿主兜底（通常是 <see cref="FsFixedPolicy"/>）。
    /// </summary>
    public sealed class FsSeededRandomPolicy : ISelectionPolicy
    {
        private readonly int _battleSeed;
        private readonly int _waveSeed;
        private readonly int _seedOverride;

        /// <param name="battleSeed">战斗种子（一般传 battle.RandomSeed）。</param>
        /// <param name="waveSeed">波次种子（harness 配置的 waveSeed / EditorJD 的 waveSeed）。</param>
        /// <param name="seedOverride">非 0 时额外混入（用于"同局多策略"实验）。</param>
        public FsSeededRandomPolicy(int battleSeed = 0, int waveSeed = 0, int seedOverride = 0)
        {
            _battleSeed = battleSeed;
            _waveSeed = waveSeed;
            _seedOverride = seedOverride;
        }

        public string Name
        {
            get { return "random"; }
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

            int eligible = 0;
            for (int i = 0; i < ctx.Options.Count; i++)
            {
                var opt = ctx.Options[i];
                if (opt != null && opt.Selectable) eligible++;
            }
            if (eligible == 0)
            {
                reason = "noSelectable";
                return false;
            }

            int seed = DeriveSeed(ctx);
            var rng = new System.Random(seed);
            int draw = rng.Next(eligible);

            int slot = -1;
            for (int i = 0; i < ctx.Options.Count; i++)
            {
                var opt = ctx.Options[i];
                if (opt == null || !opt.Selectable) continue;
                if (draw-- == 0)
                {
                    slot = i;
                    break;
                }
            }
            if (slot < 0)
            {
                reason = "noSelectable";
                return false;
            }

            returnCode = FsSelectionCodec.EncodeOption(ctx.Kind, ctx.Options[slot]);
            reason = "random(slot=" + slot + ",payload=" + ctx.Options[slot].Slot + ",seed=" + seed + ")";
            return true;
        }

        /// <summary>由稳定字段派生决策种子（非负，供 System.Random 使用）。</summary>
        public int DeriveSeed(in FsSelectionContext ctx)
        {
            unchecked
            {
                int h = (int)0x811C9DC5; // FNV offset basis
                h = FsPolicyDecisionRecord.Mix(h, _battleSeed);
                h = FsPolicyDecisionRecord.Mix(h, _waveSeed);
                h = FsPolicyDecisionRecord.Mix(h, ctx.WaveIndex);
                h = FsPolicyDecisionRecord.Mix(h, ctx.RoundIndex);
                h = FsPolicyDecisionRecord.Mix(h, (int)ctx.EventId);
                h = FsPolicyDecisionRecord.Mix(h, (int)ctx.MapLevelId);
                h = FsPolicyDecisionRecord.Mix(h, (int)ctx.Kind);
                h = FsPolicyDecisionRecord.Mix(h, FsPolicyDecisionRecord.ComputeCandidateHash(ctx.Options));
                h = FsPolicyDecisionRecord.Mix(h, _seedOverride);
                return h & 0x7FFFFFFF;
            }
        }
    }
}
