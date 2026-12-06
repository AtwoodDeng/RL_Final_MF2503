namespace FrameSyncBattle
{
    /// <summary>
    /// 交互选择策略（Unity 自动托管 / BattleLab 无头跑测 / 未来 RL 共用同一份实现）。
    ///
    /// 契约：
    /// - 只表态"选哪一个"，**不感知 UI、不感知时间、不读随机战斗流**；
    /// - 返回 <paramref name="returnCode"/> 已按 <see cref="FsSelectionKind"/> 编码（走 <see cref="FsSelectionCodec"/>）；
    /// - 返回 false 表示"本策略不表态"，由宿主回退到兜底策略（通常是 <see cref="FsFixedPolicy"/>）；
    /// - **实现不得抛异常**（Core 侧不包 try/catch；一次异常会让整局跑测 exit 3 且不写 summary）。
    ///
    /// 典型实现：<see cref="FsSeededRandomPolicy"/> / <see cref="FsRarityFirstPolicy"/> /
    /// <see cref="FsHeroFirstPolicy"/> / <see cref="FsFixedPolicy"/>。
    /// </summary>
    public interface ISelectionPolicy
    {
        /// <summary>策略名（写进决策日志；同一份日志可能混合多种策略）。</summary>
        string Name { get; }

        /// <summary>
        /// 做出一次选择。
        /// </summary>
        /// <param name="ctx">本次决策的观测快照（候选 + 战斗态）。</param>
        /// <param name="returnCode">编码后的 BlockReturn（&gt;0；AllBegin 可为 0）。</param>
        /// <param name="reason">给日志用的简短理由（可为 null）。</param>
        /// <returns>true=已表态；false=不表态（空候选/全部不可选/非本策略负责的块），由宿主兜底。</returns>
        bool TryChoose(in FsSelectionContext ctx, out int returnCode, out string reason);
    }
}
