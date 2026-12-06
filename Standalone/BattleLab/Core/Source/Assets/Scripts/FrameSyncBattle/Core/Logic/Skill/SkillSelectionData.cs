using System.Collections.Generic;
using Game.Hotfix;

namespace FrameSyncBattle
{
    
    public enum SkillSelectionTemplate
    {
        None,
        ModifyDmgSkill,
        ModifyBuffSkill,
        ModifySingleBuffSkill,
        NewSkill,
        ReplaceSkill,
        CastBuffSkill,
        PropertySkill,
        TeamPropertySkill,
        TeamPropertyUpgrade,
        NewSkillGroup,
        SkillObtain,
    }

    /// <summary>
    /// 技能逻辑类型（对应表列 SkillLogicType，逐步替代 BaseSkill 列）。
    /// Default   = 普通强化卡（原 BaseSkill = 0）
    /// BaseSkill = 基础技能解锁卡（原 BaseSkill = 1，"解锁 / NEW"语义的唯一来源）
    /// CoreSkill = 核心技能卡（当前仅作展示标签，筛选与抽卡上等同 Default）
    /// </summary>
    public enum P10SkillLogicType
    {
        Default = 0,
        BaseSkill = 1,
        CoreSkill = 2,
    }

    public enum SkillSelectionRarity
    {
        None = 0,
        Common = 1,
        Rare = 2,
        Epic = 3,
        Legendary = 4,
        Unique = 5,
    }
    public enum SkillSelectionAffectRange
    {
        None = 0,
        Self = 1,   // 自己获得技能
        AllFriendUnit = 2,  // 团队所有人获得技能
        TeamUpgrade = 5,   // 升级一项团队属性

        
    }

    public struct SS_SkillData
    {
        public string SkillKey;        
        public SkillSelectionTemplate TemplateType;
        public string skillRef;
        public string[] skillList;
        public string effectConfig;

        public bool IsTargetSkill( string skillKey )
        {
            if ( skillList == null || skillList.Length == 0 )
                return false;
            if ( SkillKey == FsBattleSkillParameterData.ALL_SKILL_TARGET )
                return true;
            if ( SkillKey == skillKey )
                return true;
            for (int i = 0; i < skillList.Length; i++)
            {
                if ( skillList[i] == skillKey )
                    return true;
            }
            return false;
        }

        public static string ParseToSkillSelectionKey( string skillKey )
        {
            if ( string.IsNullOrEmpty(skillKey))
                return skillKey;
            if ( skillKey.StartsWith("SS_") )
                return skillKey;
            return "SS_"+skillKey;
        }

        public static SS_SkillData Create( string Key , bool isSec, string templateStr , string skillRef , string effectConfig )
        {
            var skillKey = isSec ? ParseToSkillSelectionKey( Key+"Sec") : ParseToSkillSelectionKey( Key);
            var template = SkillSelectionTemplate.None;

            if ( templateStr == "tmpl_mod_dmg")
            {
                template = SkillSelectionTemplate.ModifyDmgSkill;
            }else if ( templateStr == "tmpl_new_skill")
            {
                template = SkillSelectionTemplate.NewSkill;
            }else if ( templateStr == "tmpl_cast_buff")
            {
                template = SkillSelectionTemplate.CastBuffSkill;
            }else if ( templateStr == "tmpl_replace_skill") 
            {
                template = SkillSelectionTemplate.ReplaceSkill;
            }else if ( templateStr == "tmpl_prop") 
            {
                template = SkillSelectionTemplate.PropertySkill;
            }else if ( templateStr == "tmpl_team_prop_skill") 
            {
                template = SkillSelectionTemplate.TeamPropertySkill;
            }else if ( templateStr == "templ_team_prop_upgrade")
            {
                template = SkillSelectionTemplate.TeamPropertyUpgrade;
            }else if ( templateStr == "tmpl_mod_buff")
            {
                template = SkillSelectionTemplate.ModifyBuffSkill;
            }else if ( templateStr == "tmpl_mod_single_buff")
            {
                template = SkillSelectionTemplate.ModifySingleBuffSkill;
            }else if ( templateStr == "tmpl_new_skill_group")
            {
                template = SkillSelectionTemplate.NewSkillGroup;
            }else if ( templateStr == "tmpl_skill_obtain")
            {
                template = SkillSelectionTemplate.SkillObtain;
            }
            else{
                template = SkillSelectionTemplate.None;
            }

            string[] skillList = null;
            if ( !string.IsNullOrEmpty(skillRef) )
            {
                skillList = skillRef.Split("|");
            }

            return new SS_SkillData
            {
                SkillKey = skillKey,
                TemplateType = template,
                skillRef = skillRef,
                skillList = skillList,

                effectConfig = effectConfig,
            };
        }

    }

    public class SkillSelectionDataWithUnit
    {
        public SkillSelectionData SSData;
        public string unitId;
    }

    /// <summary>
    /// 三选一卡面描述模式 —— 影响三类取值：
    /// 0) 卡面文案模板取 Selection 行的哪一列：
    ///    Full  = SkillSelectionData.desc（完整文案，默认）；
    ///    Brief = SkillSelectionData.briefDesc（简化文案，StatPage 开关默认值），为空时回退 desc。
    /// 1) "引用技能描述"的占位符取值来源：
    ///    Full  = P10BattleSkillParameter.Desc（完整描述，默认）；
    ///    Brief = P10BattleSkillParameter.BriefDesc（简化描述，StatPage 开关默认值）。
    /// 2) 技能名称占位符 {atk}/{fin}/{pasv}/{pasvI}/{pasvII} 的形态（均不加【】）：
    ///    Full  = 技能名；Brief = 攻击/大招/被动I/被动II。
    /// </summary>
    public enum P10SkillDescMode
    {
        Full = 0,
        Brief = 1,
        EventReward = 2,
    }

    public enum SkillSelectionType
    {
        None,
        SingleUnitSkill,  // 单个玩家获得技能
        AllUnitSkill,     // 所有玩家获得技能
        TeamPropertySkill, // 所有玩家进行属性升级
        TeamPropertyUpgrade, // 玩家队伍的属性升级（幸运，经验）
        ClassSelection,     // 职业选择
        JobSelection,       // 职业技能选择（守望/利刃/赋能）
    }

    public enum ClassSelectionClassType
    {
        None = 0,
        RedCrit = 1,      // 红暴击
        BlueUltimate = 2, // 蓝大招
        GreenRecovery = 3,// 绿恢复
        YellowPassive = 4 // 黄被动
    }

    /// <summary>
    /// 职业技能类型（对应 P10BattleJobSelection.JobType）。
    /// 值与 Hero.BattleCareerId 对齐：1 守望（坦克）/ 5 赋能（辅助）/ 6 利刃（输出）。
    /// </summary>
    public enum JobSelectionJobType
    {
        None = 0,
        Watch = 1,     // 守望（坦克）
        Support = 5,   // 赋能（辅助）
        Blade = 6,     // 利刃（输出）
    }

    /// <summary>
    /// 技能静态数据 来自配置
    /// </summary>
    public class SkillSelectionData
    {
        public string Key;
        public bool Enable;
        public string icon;
        public string name;
        public string desc;

        /// <summary>
        /// 简化卡面文案模板（表列 BriefDesc，来自 P10BattleSkillSelection / P10BattleClassSelection）。
        /// 只在 <see cref="P10SkillDescMode.Brief"/>（"简化描述"开关打开）时作为卡面模板；
        /// 为空时回退 <see cref="desc"/>，完整模式(Full)始终用 <see cref="desc"/>。
        /// </summary>
        public string briefDesc;
        // public SkillSelectionRarity Rarity => (SkillSelectionRarity)Level;
        // public BattleRarity Rarity => (BattleRarity)Level;
        // public int Level;

        public int Level => (int)Rarity;
        public BattleRarity Rarity;
        public SkillSelectionAffectRange affectRange;
        public SkillSelectionType SSType;
        public string parentSkill;
        public string parentSelection;
        public string UnitRef;
        public FsUnitPropertyType PropertyRef;

        /// <summary>技能逻辑类型（表列 SkillLogicType）。</summary>
        public P10SkillLogicType LogicType;

        /// <summary>是否"基础技能解锁卡"（原 BaseSkill == 1）。派生自 <see cref="LogicType"/>。</summary>
        public bool IsBaseSkill => LogicType == P10SkillLogicType.BaseSkill;

        /// <summary>是否"核心技能卡"（SkillLogicType == 2）。当前仅作展示标签，不参与筛选 / 抽卡。</summary>
        public bool IsCoreSkill => LogicType == P10SkillLogicType.CoreSkill;

        /// <summary>冲突技能原始串（表列 ConflitSkill，'|' 分隔，可混填表 Key 与技能 Key）。</summary>
        public string conflitSkill;

        private static readonly string[] EmptyConflitRefs = new string[0];
        private string[] m_ConflitSkillRefs;
        private bool m_ConflitSkillRefsParsed;

        /// <summary>冲突项（拆分 / Trim / 去空 / 去 § 占位）；未配置时返回空数组（此时冲突判定恒不成立）。</summary>
        public string[] ConflitSkillRefs
        {
            get
            {
                if (!m_ConflitSkillRefsParsed)
                {
                    m_ConflitSkillRefsParsed = true;
                    m_ConflitSkillRefs = ParseConflitRefs(conflitSkill);
                }
                return m_ConflitSkillRefs;
            }
        }

        private static string[] ParseConflitRefs(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return EmptyConflitRefs;

            var parts = raw.Split('|');
            var list = new List<string>(parts.Length);
            for (int i = 0; i < parts.Length; i++)
            {
                var key = parts[i]?.Trim();
                if (string.IsNullOrEmpty(key) || key == "§") continue;
                list.Add(key);
            }
            return list.Count == 0 ? EmptyConflitRefs : list.ToArray();
        }

        /// <summary>选项行所属筛选层级（来自表"筛选用的层级"列；-1/0 表示不限制）</summary>
        public int Layer;

        public bool IsDefaultSkill => Key.Contains("Default_Skill");
        public bool IsDefaultBuff => Key.Contains("Default_Buff");
        public bool IsDefault => Key.Contains("Default");
        // 以 Default 开头的 Key 视为默认配置，不进随机池（前缀匹配，比 Contains 更精确）
        public bool IsDefaultKey => Key.StartsWith("Default");
        public static string AllParent = "ALL";
        public static string AllPlayer = "ALL_PLAYER";
        public static string Team = "TEAM";
        public static string None = "NONE";

        public SS_SkillData skillData;
        public SS_SkillData skillDataSec;

        public bool IsTargetSkill( string skillKey )
        {
            return skillData.IsTargetSkill( skillKey );
        }

        public bool IsTargetSkillSec( string skillKey )
        {
            return skillDataSec.IsTargetSkill( skillKey );
        }

        public string RefKey {
            get{
                if ( skillData.TemplateType == SkillSelectionTemplate.ModifyDmgSkill)
                {
                    return skillData.SkillKey;
                }else if ( skillData.TemplateType == SkillSelectionTemplate.CastBuffSkill)
                {
                    return skillData.SkillKey;
                }else if ( skillData.TemplateType == SkillSelectionTemplate.NewSkill)
                {
                    return skillData.skillRef;
                }else if ( skillData.TemplateType == SkillSelectionTemplate.ReplaceSkill)
                {
                    // 约定 SkillRef = 旧技能Key|新技能Key；对外展示/解析取新技能
                    var parts = skillData.skillRef.Split('|');
                    return parts.Length > 1 && !string.IsNullOrEmpty(parts[1]) ? parts[1] : parts[0];
                }
                return "";
            }
        }
    }

    /// <summary>
    /// 职业选择静态数据 来自配置
    /// </summary>
    public class ClassSelectionData : SkillSelectionData
    {
        public ClassSelectionClassType ClassType;

        /// <summary>
        /// 阵营人口门槛（2026-11-09 起生效）：本局**编队**中该卡阵营（ClassType n ↔ HeroCamp 10+n）的
        /// 不同 HeroId 人数 ≥ 本值，卡才进候选池；0 = 无门槛（根卡恒可出）。
        /// 与职业卡的 RequireJobCount 不同：这里是「最低进池门槛」，不做档位互斥、不排斥低档卡。
        /// 人数来源同职业卡：StartData.PlayerTeamUnits（含阵亡），兜底场上玩家单位。
        /// 见 P10Ext.BuildClassCountMap / MeetsClassRequirement。
        /// </summary>
        public int RequireClassCount;

        /// <summary>
        /// 卡面抽卡权重（表列 P10BattleClassSelection.SelectWeight，2026-11-20 起生效）：
        /// 当前按稀有度 1..6 填 25 / 100 / 200 / 400 / 800 / 1200；
        /// &gt;0 时优先使用；0 = 未配置，回退旧的「阵营人口门槛档位权重」（25/75/150/300）。
        /// 见 P10Ext.GetClassCardWeight。
        /// </summary>
        public int SelectWeight;
    }

    /// <summary>
    /// 职业技能选择静态数据 来自 P10BattleJobSelection
    /// </summary>
    public class JobSelectionData : SkillSelectionData
    {
        public JobSelectionJobType JobType;

        /// <summary>
        /// 职业门槛档（2026-10-31 起为「定档」而非「人数 ≥ 门槛」）：
        /// 0/1 = 0/1 人门槛档（r1 + 中期 Buff）；2 = 2 人门槛档（r3）；≥3 = 3 人及以上门槛档（r4）。
        /// 判定口径 = 本局**编队**（StartData.PlayerTeamUnits，含阵亡）中该卡 JobType 的不同 HeroId 人数；
        /// 只有与当前人数命中同一档的卡才进候选池（低档不参与）。见 `P10Ext.ResolveJobTierByRequireJobCount`。
        /// </summary>
        public int RequireJobCount;
    }
}
