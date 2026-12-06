using System;

namespace FrameSyncBattle
{
    /// <summary>
    /// 真随机策略：每次决策都从进程熵源独立抽取，**不参与任何种子派生**。
    ///
    /// 与 <see cref="FsSeededRandomPolicy"/> 的分工（两者都是"在可选候选里等概率抽一个"，区别只在可复现性）：
    /// - <c>random</c>（seededRandom）：种子由 (battleSeed, waveSeed, waveIndex, roundIndex, eventId,
    ///   mapLevelId, kind, 候选指纹) 派生 —— 同输入必同输出，用于对拍、回归、可复现跑测；
    /// - <c>realRandom</c>（本类）：每次调用都重新取熵 —— **同 seed 跑两次结果不同**，
    ///   用于"我想看看策略真随机时的分布"或避免种子规律带来的采样偏置。
    ///
    /// 使用提醒：真随机意味着**跑出来的结果不可复现**，不要用它产出需要回溯的实验结论；
    /// 需要"同 seed 可重跑"时请回到 <c>random</c>。
    ///
    /// 契约与其它策略一致：只在 <see cref="FsSelectionOption.Selectable"/> 的候选里抽，
    /// payload 走 <see cref="FsSelectionCodec.EncodeOption"/>（EnumChoice 取枚举值，不是位置）。
    /// </summary>
    public sealed class FsRealRandomPolicy : ISelectionPolicy
    {
        /// <summary>
        /// 进程级熵源。用 Guid 派生初始种子，避免 <c>new Random()</c> 在 .NET Framework / Unity
        /// 老运行时上"同一毫秒内创建得到相同序列"的经典问题。
        /// 多处并发调用时用 <see cref="Gate"/> 串行化（System.Random 本身不是线程安全的）。
        /// </summary>
        private static readonly System.Random Entropy =
            new System.Random(Guid.NewGuid().GetHashCode());

        private static readonly object Gate = new object();

        public string Name
        {
            get { return "realRandom"; }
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

            int draw;
            lock (Gate)
            {
                draw = Entropy.Next(eligible);
            }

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
            reason = "realRandom(slot=" + slot + ",payload=" + ctx.Options[slot].Slot + ")";
            return true;
        }
    }
}
