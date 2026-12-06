namespace FrameSyncBattle
{
    /// <summary>
    /// 交互选择的"决策种类"。决定 <see cref="FsSelectionCodec"/> 如何把策略返回值编码成 BlockReturn。
    ///
    /// 事实依据（见 Docs/specs/2026-11-05_交互自动化_总体方案.md §1.2）：
    /// - Core 的交互回码是"100 + payload"单通道，payload 语义按状态机分族；
    /// - 0 不是合法 payload：FsGameBlockCallbackResult.GetBlockReturnValue() 会把 stopBlock 的 0 夹成 1，
    ///   所以"0 号选项"必须用 100 表达。
    ///
    /// 分工：
    /// - AllBegin：开场仪式，回 0（最终被夹成 1），逻辑不读；
    /// - Confirm ：纯确认块（NextWave / WaitNext / DisplayRarity / Loot / Default …），回 100；
    /// - Select  ：变长候选列表（三选一、Adventure/Pact/Scout 的左右二选一），回 100 + slot；
    /// - EnumChoice：候选是枚举分支（如升级类型二选一 BattleUpgradeType），回 100 + 枚举值。
    /// </summary>
    public enum FsSelectionKind
    {
        /// <summary>开场仪式块：无候选，回 0。</summary>
        AllBegin = 0,

        /// <summary>纯确认块：无真实决策，回 100。</summary>
        Confirm = 1,

        /// <summary>候选列表选择（含 k=2 的左右二选一）。</summary>
        Select = 2,

        /// <summary>枚举分支选择：值不是候选下标，而是枚举值。</summary>
        EnumChoice = 3,
    }
}
