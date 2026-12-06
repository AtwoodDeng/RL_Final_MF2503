using Game.Hotfix;
using System;
using System.Collections.Generic;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10战斗事件_Combo（二选一融合事件）数据。
    ///
    /// 与 Stat 的差异：
    ///   · 无 SelType（改用 <see cref="EventFilter"/>，值域 {11,12,21,22,31,32}）；
    ///   · RarityUsage 默认 System（Stat 默认 Event）—— 因为需求要求品质跟团队等级走。
    /// </summary>
    [Serializable]
    public class FsP10BattleEventComboData : FsP10BattleEventData
    {
        public string Icon;
        public string Desc;
        public string ResultDesc;

        /// <summary>
        /// 事件筛选器（DRP10BattleEventCombo.EventFilter，如 "11#12"）。
        /// 空 / null = 全部 6 类都进池；否则只允许其中列出的 Type。
        /// 合法值域 {11,12,21,22,31,32}，解析见 P10Ext.ParseComboEventFilter。
        /// </summary>
        public int[] EventFilter = Array.Empty<int>();

        /// <summary>属性卡层级覆盖：-1 = 不筛选（MVP 恒 -1，属性卡由 AutoGen 生成不再按 Layer 查行）</summary>
        public int Layer = -1;

        /// <summary>
        /// 稀有度来源：0 = 事件行 Rarity，1 = 系统（挑战关权重 + 人数下限）。
        /// ⚠ Combo 默认 System（与 Stat 的默认 Event 相反，见规划 §6 R13）。
        /// </summary>
        public RarityUsageType RarityUsage = RarityUsageType.System;

        /// <summary>同波内重复次数（默认 1；MVP 恒 1，预留）</summary>
        public int Count = 1;
    }

    /// <summary>
    /// Combo 混池条目：一条候选 = 「类型 + 目标」。
    ///   Type     : 11 角色技能 / 12 角色属性 / 21 阵营技能 / 22 阵营属性 / 31 职业技技 / 32 职业属性
    ///   TargetId : 角色 characterId(int) / 阵营 campId(11-14) / 职业 JobType(1/5/6)
    ///   Weight   : 混池抽取权重（角色 50，阵营/职业 100）
    /// </summary>
    public sealed class FsComboPoolEntry
    {
        public int Type;

        /// <summary>
        /// 目标 Id（int）：
        ///   21/22 → campId(11-14)；31/32 → JobType(1/5/6)；
        ///   11/12 角色类**不使用本字段**（角色 Id 是字符串，见 <see cref="TargetCharacterId"/>）。
        /// </summary>
        public int TargetId;

        /// <summary>
        /// 角色类（11/12）的目标 characterId（string，与 Unit.Data.Id 同型）。
        /// 非角色类为空。
        /// </summary>
        public string TargetCharacterId;

        public int Weight;

        /// <summary>该条目的最终品质（= max(基础品质, 人数下限)，阶段 1 抽取后回填）</summary>
        public BattleRarity Rarity = BattleRarity.Common;

        /// <summary>该目标的人数（角色类为 -1 = 不参与下限）</summary>
        public int TargetCount = -1;

        public override string ToString()
        {
            var target = !string.IsNullOrEmpty(TargetCharacterId)
                ? TargetCharacterId
                : TargetId.ToString();
            return $"T{Type}/target={target}/w={Weight}/rarity={Rarity}/count={TargetCount}";
        }
    }
}