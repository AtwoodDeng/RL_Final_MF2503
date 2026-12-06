namespace FrameSyncBattle
{
    /// <summary>
    /// BattleLog 分类，用于按类型过滤日志输出。
    /// 在 FsBattleLogUnity 中通过独立 bool 开关控制每种类型的输出。
    /// </summary>
    public enum BattleLogType
    {
        /// <summary>技能：施放、伤害、Buff、护甲、法力、Trigger、属性修改</summary>
        Skill = 0,

        /// <summary>BattlePhase：波次、AI策略、状态切换</summary>
        BattlePhase = 1,

        /// <summary>
        /// TargetSelect：目标选择链路（[SelTgt] 候选收集、敌我阵营筛选、嘲讽优先、filterType 过滤、随机与排序、最终结果）。
        /// 只覆盖 P10Ext.SelectTarget 的目标选择过程，不含 Trigger 的条件检查。
        /// </summary>
        TargetSelect = 2,

        /// <summary>
        /// Timing：流程耗时（战斗总时长 / 每个 Wave 时长 / 每次等待玩家交互的用时）。
        /// 统一由 FsBattleFlowTimer 输出，行前缀 [FlowTime]。时间源为墙钟（UI 阻塞期间逻辑帧不推进）。
        /// </summary>
        Timing = 3,

        /// <summary>
        /// EventSettle：P10 事件结算摘要（一行一次结算，字段顺序固定）。
        /// 统一由 P10EventSettleLog 输出，行前缀 ★★★【事件结算】。
        /// 覆盖 Stat / Loot / Adventure / Pact / Scout / Mining / Fight 七类事件机制；
        /// 既有 ★★★【P10属性修改】/【掉落物品】等明细日志仍属 Skill 类型，不受本类型开关影响。
        /// </summary>
        EventSettle = 4,
    }
}
