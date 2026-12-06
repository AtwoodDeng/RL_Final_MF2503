using Game.Hotfix;
using System;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10战斗事件基类
    /// </summary>
    public class FsP10BattleEventData
    {
        public long Id;
        public string Key;
        public int EventLayerId;
        public int EventWeight;
        /// <summary>事件作用域（源表 EventScope）：0=不控制 1=主线 2=大世界地图。</summary>
        public P10EventScope EventScope;
        public string Info;
        public long EventTitleId;
        public BattleRarity Rarity;
        public string EventTitle;
        public string EventIcon;

        /// <summary>
        /// 事件刚被遇到时，在 BattleCommonUI / ChatView 中显示的遭遇提示。
        /// 目前由 Adventure 表的 EncounterDesc 填充。
        /// 为空时会自动回退 EventDesc，兼容旧配置。
        /// </summary>
        public string EncounterDesc;

        /// <summary>
        /// 正式事件界面中的说明文本。
        /// </summary>
        public string EventDesc;

        public string ButtonDesc;
        public string ButtonRunning;
        public string Model;

        public bool HasModel => !string.IsNullOrEmpty(Model);
    }

    /// <summary>
    /// 战斗事件类型（EventFightType 的语义）：1 普通 / 2 精英 / 3 BOSS
    /// </summary>
    public enum P10BattleEventFightType
    {
        Normal = 1,
        Elite = 2,
        Boss = 3,
    }

    /// <summary>
    /// P10战斗事件_Fight（战斗）
    /// </summary>
    [Serializable]
    public class FsP10BattleEvent_FightData : FsP10BattleEventData
    {
        public int EventFightType;
        public int MonsterGroupId;
        /// <summary>
        /// 怪物等级（源 `P10BattleEventFight.MonsterLevel`）。
        /// ≤0 或超出 HeroLvUp 配置范围时由 `P10Ext.CreateUnitFormMonsterList` 夹到合法区间，历史行为 = 1。
        /// </summary>
        public int MonsterLevel;
        /// <summary>
        /// 生命系数（源 `P10BattleEventFight.LifeCoef`）：怪物最大生命 × 该值。
        /// 默认 1；≤0 由应用侧按 1 处理。
        /// </summary>
        public float LifeCoef = 1f;
        /// <summary>
        /// 进攻系数（源 `P10BattleEventFight.AttackCoef`）：怪物物理攻击 / 魔法攻击 × 该值。
        /// 默认 1；≤0 由应用侧按 1 处理。
        /// </summary>
        public float AttackCoef = 1f;
        public string Desc;
        public string ResultDesc;
        public string Rewards;
        public string BossRewards;
        public int ExpId;
        /// <summary>狂暴 BUFF key 列表（'|' 分隔多个，按段号索引）</summary>
        public string BossMadBuff;
    }

    /// <summary>
    /// P10战斗事件_Loot（战利品）
    ///
    /// Config 字段可以承载两种语义（由 Parse 时按 Tag 前缀分派）：
    ///   1) [PMO]{...} → FsUnitPropertyModifyConfig（属性修改配置，写入 Config）
    ///   2) [ITM]{DropId} → 物品掉落 ID（写入 DropId，Config 留空）
    /// </summary>
    /// <summary>
    /// Loot 配置的 Tag 类型（与 P10ConfigUtils 中的 P10Config Tag 对应）
    /// </summary>
    public enum LootConfigType
    {
        None = 0,
        /// [PMO]{...} 属性修改配置，写入 Config
        Property = 1,
        /// [ITM]{DropId} 物品掉落 ID，写入 DropId
        ItemDrop = 2,
        /// [DMG]{...} 伤害/回血配置，写入 DmgConfig（对友方全队作用，VarPct<0 为回血）
        Damage = 3,
    }

    /// <summary>
    /// Scout Reward 配置的 Tag 类型（与 P10ConfigUtils 中的 P10Config Tag 对应）
    /// </summary>
    public enum ScoutRewardConfigType
    {
        None = 0,
        /// [PMO]{...} 属性修改配置，写入 RewardModifyConfig
        Property = 1,
        /// [ITM]{DropId} 物品掉落 ID，写入 RewardDropId
        ItemDrop = 2,
        /// [SSEL]{获得技能类型#类别} 随机体系/技能强化
        SkillSelection = 3,
    }

    /// <summary>
    /// Scout Risk 配置的 Tag 类型（与 P10ConfigUtils 中的 P10Config Tag 对应）
    /// </summary>
    public enum ScoutRiskConfigType
    {
        None = 0,
        /// [PMO]{...} 属性修改配置，写入 RiskModifyConfig
        Property = 1,
        /// [EMY]{MonsterGroupId} 旧兼容：直接插入怪物组
        Enemy = 2,
        /// [FIGHT]{EventLayerId} 从 P10BattleEventFight 中按 EventLayerId + EventWeight 随机战斗事件
        Fight = 3,
        /// [DMG]{...} 对友方全队造成伤害/治疗
        Damage = 4,
    }

    [Serializable]
    public class FsP10BattleEventLootData : FsP10BattleEventData
    {
        public string Icon;
        public string Desc;
        public string EffectDesc;
        public LootConfigType ConfigType;
        public FsUnitPropertyModifyConfig Config;

        /// <summary>
        /// 伤害/回血配置（仅当 Config 字符串为 [DMG]{...} 时填充；否则为 null）
        /// 对友方全队作用：每个存活友方单位各受一次；VarPct<0 为回血（IsHeal=true）
        /// </summary>
        public P10DamageProp DmgConfig;

        /// <summary>
        /// 物品掉落 ID（仅当 Config 字符串为 [ITM]{DropId} 时填充；否则为 0）
        /// 用于后续从 DataCfgDrop / DRDrop 解析出具体物品列表（实现侧暂未处理）
        /// </summary>
        public int DropId;

        /// <summary>
        /// 体验持续时间（秒），结束后应用 Config
        /// </summary>
        public float Duration;
    }

    /// <summary>
    /// P10战斗事件_Pact（契约/选择）
    /// </summary>
    [Serializable]
    public class FsP10BattleEventPactData : FsP10BattleEventData
    {
        public string Icon;
        public string Desc;
        public string Tips;
        public string LeftTitle;
        public string RightTitle;
        public string LeftDesc;
        public string RightDesc;
        public string RightNegDesc;
        public string RewardSkill;
        public FsUnitPropertyModifyConfig NegConfig;
    }

    /// <summary>
    /// P10战斗事件_Scout（侦察）
    /// </summary>
    [Serializable]
    public class FsP10BattleEventScoutData : FsP10BattleEventData
    {
        public string Icon;
        public string Desc;
        public string Tips;
        public string ContinueTips;
        public string CancleTitle;
        public string ConfirmTitle;
        public int Posibility;
        // 每轮惩罚概率增量，千分比；0 保持固定概率。
        public int RiskIncrease;

        public int GetRiskProbability(int roundIndex)
        {
            long risk = 1000L - Posibility + (long)System.Math.Max(0, roundIndex) * System.Math.Max(0, RiskIncrease);
            return (int)System.Math.Max(0L, System.Math.Min(600L, risk));
        }

        public int Count;

        /// <summary>Reward 配置类型（由 RewardConfig 字符串的 Tag 前缀决定）</summary>
        public ScoutRewardConfigType RewardConfigType;
        public string RewardConfig;
        public FsUnitPropertyModifyConfig RewardModifyConfig;
        public FsSkillObtainConfig RewardSkillObtainConfig;

        /// <summary>按轮奖励配置（RewardConfig 为 [PMOR]{...} 时填充；每成功一轮取下一项，超出取最后一项）。</summary>
        public FsUnitPropertyModifyConfig[] RewardRoundConfigs;

        /// <summary>取第 roundIndex 轮的奖励配置；未配置按轮时回退到单一 RewardModifyConfig。</summary>
        public FsUnitPropertyModifyConfig GetRoundRewardConfig(int roundIndex)
        {
            if (RewardRoundConfigs != null && RewardRoundConfigs.Length > 0)
            {
                int index = roundIndex < 0 ? 0 : (roundIndex >= RewardRoundConfigs.Length ? RewardRoundConfigs.Length - 1 : roundIndex);
                return RewardRoundConfigs[index];
            }
            return RewardModifyConfig;
        }

        /// <summary>物品掉落 ID（仅当 RewardConfig 为 [ITM]{DropId} 时填充，否则为 0）</summary>
        public int RewardDropId;

        /// <summary>Risk 配置类型（由 RiskConfig 字符串的 Tag 前缀决定）</summary>
        public ScoutRiskConfigType RiskConfigType;
        public string RiskConfig;
        public FsUnitPropertyModifyConfig RiskModifyConfig;
        public P10DamageProp RiskDmgConfig;

        /// <summary>敌人怪物组 ID（仅当 RiskConfig 为 [EMY]{MonsterGroupId} 时填充，否则为 0）</summary>
        public int RiskEnemyGroupId;

        /// <summary>战斗事件层级 ID（RiskConfig=[FIGHT]{EventLayerId}），从 P10BattleEventFight 按 EventWeight 加权随机</summary>
        public int RiskFightEventLayerId;

        public string RewardDesc;
        public string ResultDesc;
        public string RiskDesc;

        public int RandSeedOffset => 7919;

    }

    // 注：原 StatSelectType 已并入 FrameSyncBattle.P10UpgradeMode（Default / Exp / Stat 三条链路共用一个枚举），
    // 枚举值与语义见 P10BattleSetting.cs 的 P10UpgradeMode；本文件不再单独定义枚举。
    // 表 DRP10BattleEventStat.SelType 的取值：0=None(属性三选一，走 default 分支) 1=Property 2=Skill
    // 3=Class 4=SkillUnlock 5=CharacterUpgrade 6=AutoGenSkill 7=Mixed(升级链专有) 8=Job
    // 9=CharacterProperty(单角色随机属性三选一，AutoGen 路线，触发器 SinglePropertySelectionDone)
    // 11-15=单个阵营技能三选一（值 = HeroCamp Id，ClassType = 值-10） 21-23=单个职业技能三选一（→ JobType 1/5/6）
    //（11-15/21-23 见 Docs/specs/2026-11-25_StatProcess_SelType_单阵营单职业扩充_Plan.md）。

    /// <summary>
    /// Stat 事件的稀有度来源（对应 DRP10BattleEventStat.RarityUsage）——决定本次三选一使用哪一份稀有度
    /// </summary>
    public enum RarityUsageType
    {
        /// 0 = 使用事件的稀有度：直接取事件行配置的 Rarity（DRP10BattleEventStat.Rarity），与事件表现/UI 背景一致
        Event = 0,
        /// 1 = 使用系统的稀有度：走系统随机链（SelectUpgradeRarity 权重随机 + BaseRarity 下限保护），与 ExpUpgrade 事件侧同源
        System = 1,
    }

    /// <summary>
    /// P10战斗事件_Stat（属性）
    /// </summary>
    [Serializable]
    public class FsP10BattleEventStatData : FsP10BattleEventData
    {
        public string Icon;
        public string Desc;
        public string ResultDesc;
        /// <summary>三选一类型（统一枚举 P10UpgradeMode：0=None/属性 1=Property 2=Skill 3=Class 4=SkillUnlock 5=CharacterUpgrade 6=AutoGenSkill 8=Job 9=CharacterProperty 11-15=单阵营 21-23=单职业）</summary>
        public P10UpgradeMode SelType;
        /// <summary>三选一按层筛选：-1 = 不筛选，否则只出选项行 Layer 相等的候选</summary>
        public int Layer = -1;
        /// <summary>稀有度来源（0 = 事件稀有度 Rarity，1 = 系统计算稀有度）；默认 0，兼容旧配置</summary>
        public RarityUsageType RarityUsage = RarityUsageType.Event;
        /// <summary>
        /// 本事件内三选一的次数（DRP10BattleEventStat.Count / 表列「选择次数」）。
        /// 1 = 单次（既有行为，UI 不显示剩余次数）；&gt;1 = 同一波内连续弹 Count 次三选一。
        /// 表里没有这列或值非法时回落 1，兼容旧表。
        /// </summary>
        public int Count = 1;
    }

    /// <summary>
    /// P10战斗事件_Adventure（奇遇/冒险）
    /// </summary>
    [Serializable]
    public class FsP10BattleEventAdventureData : FsP10BattleEventData
    {
        public string Icon;
        public string Desc;
        public string LeftTitle;
        public string RightTitle;
        public string LeftDesc;
        public string LeftNegDesc;
        public string RightPosDesc;
        public string RightNegDesc;

        /// <summary>
        /// Adventure 选择完成后的事件级通用结算描述。
        /// </summary>
        public string ResultDesc;

        public string LeftConfig;
        public string LeftNegConfig;
        public string RightPosConfig;
        public string RightNegConfig;

        /// <summary>
        /// 是否在选择前显示左右选项的负面效果区域。
        /// 仅控制 UI 显隐，不决定负面效果是否执行。
        /// </summary>
        public bool LeftSH;
        public bool RightSH;
    }

    /// <summary>
    /// P10战斗事件_Mining（采矿）
    /// </summary>
    [Serializable]
    public class FsP10BattleEventMiningData : FsP10BattleEventData
    {
        public string Icon;
        public string Desc;
        public string ResultDesc;
        public string ResultDesc1;
        public string Tips;
        public int MiningReward;
        public int MiningCritReward;
    }
}
