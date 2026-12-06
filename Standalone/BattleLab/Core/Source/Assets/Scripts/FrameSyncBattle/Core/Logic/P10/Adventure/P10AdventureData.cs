using Game.Hotfix;
using System.Collections.Generic;

namespace FrameSyncBattle
{
    
    /// <summary>
    /// 冒险静态数据 来自配置
    /// </summary>
    public class P10AdventureData
    {
        public string Id;
        public string EventTitle;
        public string Title;
        public string Icon;

        public BattleRarity rarity => (BattleRarity)level;
        public int level;

        public string leftTitle;
        public string rightTitle;

        public string leftDesc;
        public string leftNegDesc;
        public string rightPosDesc;
        public string rightNegDesc;

        public string resultDesc;

        public string leftConfig;
        public string leftNegConfig;
        public string rightPosConfig;
        public string rightNegConfig;

        public bool leftSH;
        public bool rightSH;

    }

    public class P10PropertyAdventureData : P10AdventureData
    {

        public FsUnitPropertyModifyConfig leftEffectConfig;
        public FsUnitPropertyModifyConfig leftNegativeEffectConfig;
        public FsUnitPropertyModifyConfig rightPositiveEffectConfig;
        public FsUnitPropertyModifyConfig rightNegativeEffectConfig;

        public P10DamageProp leftEffectDmgConfig;
        public P10DamageProp leftNegativeEffectDmgConfig;
        public P10DamageProp rightPositiveEffectDmgConfig;
        public P10DamageProp rightNegativeEffectDmgConfig;

        public P10BBufConfig leftEffectBBufConfig;
        public P10BBufConfig leftNegativeEffectBBufConfig;
        public P10BBufConfig rightPositiveEffectBBufConfig;
        public P10BBufConfig rightNegativeEffectBBufConfig;

        // ── [EADD] 后续波次追加敌方单位（2026-11-25）──
        // 语义：选中后整局每场战斗都追加；无持续时间/场数。
        /// <summary>左侧正面 [EADD]{怪物id#站位|...}；未配置时 IsNull()==true。</summary>
        public P10EnemyAddConfig leftEffectEnemyAddConfig;
        /// <summary>左侧负面 [EADD]；未配置时 IsNull()==true。</summary>
        public P10EnemyAddConfig leftNegativeEffectEnemyAddConfig;
        /// <summary>右侧正面 [EADD]；未配置时 IsNull()==true。</summary>
        public P10EnemyAddConfig rightPositiveEffectEnemyAddConfig;
        /// <summary>右侧负面 [EADD]；未配置时 IsNull()==true。</summary>
        public P10EnemyAddConfig rightNegativeEffectEnemyAddConfig;

        // ── [SSEL] 技能获得（2026-09-23）──
        // 仅左右两侧的「正面槽」支持（D3 裁决：负面槽不做）。
        /// <summary>左侧 [SSEL]{类型#类别} 配置；未配置时 IsNull()==true。</summary>
        public FsSkillObtainConfig leftSkillObtainConfig;
        /// <summary>右侧正面 [SSEL]{类型#类别} 配置；未配置时 IsNull()==true。</summary>
        public FsSkillObtainConfig rightPositiveSkillObtainConfig;

        // UI 契约：预抽结果（BeforePopGameBlock 抽好，UI 展示与 AfterResponse 生效共用同一份）
        /// <summary>左侧预抽到的技能卡；null = 该侧没有可展示的技能获得结果。</summary>
        public BattleSkillSelectionItem leftSkillObtainResult;
        /// <summary>右侧正面预抽到的技能卡；null = 该侧没有可展示的技能获得结果。</summary>
        public BattleSkillSelectionItem rightPositiveSkillObtainResult;

        /// <summary>左侧批量奖励预抽结果；null 表示沿用旧单卡路径，空列表表示无合法候选。UI 只读。</summary>
        public List<BattleSkillSelectionItem> leftSkillObtainResults;
        /// <summary>右侧批量奖励预抽结果；也可承载团队卡内层奖励，展示与结算不得重新抽取。</summary>
        public List<BattleSkillSelectionItem> rightPositiveSkillObtainResults;
        /// <summary>所选一侧技能奖励已经消费，防止重复提交重复发放。</summary>
        public bool skillObtainApplied;
    }

}