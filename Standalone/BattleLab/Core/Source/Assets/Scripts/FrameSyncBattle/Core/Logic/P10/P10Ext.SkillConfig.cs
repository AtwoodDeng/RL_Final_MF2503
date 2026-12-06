using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using System.Text.RegularExpressions;
using System;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10Ext 分块（partial）：技能相关数据：技能 / 技能选择 / 职业选择的表到数据转换，以及技能选择属性 Buff 的增删与等级缩放。文件末尾补了一个 #endregion，用于配对原 #region 技能相关数据(693)（其配对标记原本落在 P10Ext.cs 内，现跨文件已被拆开）。
    /// 由 P10Ext.cs 按功能区拆分而来（原行 691 - 1185），代码内容未做改动。
    /// </summary>
    public static partial class P10Ext
    {

        
        #region 技能相关数据 
        public static SkillAnimationData Parse2SkillData(this DRP10BattleSkill skillConfig)
        {
            var data = new P10SkillAnimatonData();
            data.Key = skillConfig.Key;
            data.GroupKey = skillConfig.GroupKey;
            // data.Desc = null;
            // data.Icon = null;

            // data.TargetType = SkillTargetType.Unit;
            data.Name = skillConfig.Name;
            // data.SkillType = (SkillType)skillConfig.SkillType;
            // data.UniqueKey = skillConfig.UniqueKey;
            // data.CostMp = skillConfig.CostMp;
            // data.AddMp = skillConfig.AddMp;
            // data.CastRange = skillConfig.CastRange;
            // data.CoolDown = skillConfig.CoolDown;
            // data.TriggerCfg = skillConfig.TriggerCfg;
            // data.TargetSelectorCfg = skillConfig.TargetSelectorCfg;
            // data.AITargetRx = (SelectTargetRx)skillConfig.AITargetRx;
            // data.AITargetSort = (SelectTargetSort)skillConfig.AITargetSort;

            data.CastSourceFxAtEffect = skillConfig.CastSourceFxAtEffect;
            data.CastSourceFxBoneRef = skillConfig.CastSourceFxBoneRef;
            data.CastSourceOffsetX = skillConfig.CastSourceOffsetX;
            data.CastSourceOffsetY = skillConfig.CastSourceOffsetY;
            data.CastType = (P10SkillEffectCastType)skillConfig.CastType;
            data.CastFxAtWorld = skillConfig.CastFxAtWorld;
            data.CastWorldOffsetX = skillConfig.CastWorldOffsetX;
            data.CastWorldOffsetY = skillConfig.CastWorldOffsetY;

            data.StartTime = skillConfig.EffectDelayTime;
            data.StartAnimation = skillConfig.StartAnimation;
            // data.EffectRangeType = skillConfig.EffectRangeType;
            // data.EffectRangeConfig = skillConfig.EffectRangeConfig;
            data.StartEffectNodeConfigs = skillConfig.StartEffectNodes;
            data.AffectNodeConfigs = skillConfig.AffectingNodes;
            data.EndEffectNodeConfigs = skillConfig.EndEffectNodes;
            return data;
        }


        public static SkillSelectionData Parse2SkillSelectionData(this DRP10BattleSkillSelection skillSelectionConfig)
        {
            var data = new SkillSelectionData();
            data.Key = skillSelectionConfig.Key;
            data.Enable = skillSelectionConfig.Enable == 1;
            
            data.affectRange = (SkillSelectionAffectRange)skillSelectionConfig.AffectType;
            switch( data.affectRange)
            {
                case SkillSelectionAffectRange.Self:
                    data.SSType = SkillSelectionType.SingleUnitSkill;
                    break;
                case SkillSelectionAffectRange.AllFriendUnit:
                    data.SSType = SkillSelectionType.AllUnitSkill;
                    break;
                default:
                    data.SSType = SkillSelectionType.None;
                    break;
            }
            data.icon = skillSelectionConfig.Icon;
            data.name = skillSelectionConfig.Name;
            data.desc = skillSelectionConfig.Desc;
            data.briefDesc = skillSelectionConfig.BriefDesc;
            data.Rarity = (BattleRarity)skillSelectionConfig.Level;
            data.UnitRef = skillSelectionConfig.UnitRef;
            data.PropertyRef = FsUnitPropertyType.None;
            data.parentSkill = skillSelectionConfig.ParentSkill;
            data.parentSelection = skillSelectionConfig.ParentSelection;

            // 技能逻辑类型：优先读新列 SkillLogicType；为 0（未填）时回退旧列 BaseSkill 做迁移兜底。
            // 待 xlsx 删除 BaseSkill 列后，去掉这里的兜底分支即可。
            var logicTypeRaw = skillSelectionConfig.SkillLogicType;
            data.LogicType = logicTypeRaw != 0
                ? (P10SkillLogicType)logicTypeRaw
                : (skillSelectionConfig.BaseSkill == 1 ? P10SkillLogicType.BaseSkill : P10SkillLogicType.Default);

            // 冲突技能（'|' 分隔，可混填表 Key 与技能 Key；留空 = 无冲突，判定恒不成立）
            data.conflitSkill = skillSelectionConfig.ConflitSkill;

            data.Layer = skillSelectionConfig.Layer;

            data.skillData = SS_SkillData.Create( data.Key , false , skillSelectionConfig.TemplateType , skillSelectionConfig.SkillRef , skillSelectionConfig.EffectConfig );
            data.skillDataSec = SS_SkillData.Create( data.Key , true , skillSelectionConfig.TemplateTypeSec , skillSelectionConfig.SkillRefSec , skillSelectionConfig.EffectConfigSec );
         
            return data;
        }

        public static SkillSelectionData Parse2PropertySelectionData(this DRP10BattlePropertySelection propertySelectionConfig)
        {
            var data = new SkillSelectionData();
            data.Key = propertySelectionConfig.Key;
            data.Enable = propertySelectionConfig.Enable == 1;
            data.affectRange = (SkillSelectionAffectRange)propertySelectionConfig.AffectType;
            
            switch( data.affectRange)
            {
                case SkillSelectionAffectRange.AllFriendUnit:
                    data.SSType = SkillSelectionType.TeamPropertySkill;
                    break;
                case SkillSelectionAffectRange.TeamUpgrade:
                    data.SSType = SkillSelectionType.TeamPropertyUpgrade;
                    break;
                default:
                    data.SSType = SkillSelectionType.None;
                    break;
            }
            
            data.icon = propertySelectionConfig.Icon;
            data.name = propertySelectionConfig.Name;
            data.desc = propertySelectionConfig.Desc;
            data.UnitRef = SkillSelectionData.AllPlayer;
            FsUnitPropertyType propertyRef;
            Enum.TryParse<FsUnitPropertyType>( propertySelectionConfig.PropertyRef , out propertyRef);
            data.PropertyRef = propertyRef;
            data.Rarity = (BattleRarity)propertySelectionConfig.Level;
            data.Layer = propertySelectionConfig.Layer;
            data.parentSkill = propertySelectionConfig.ParentSkill;

            data.skillData = SS_SkillData.Create( data.Key , false , propertySelectionConfig.TemplateType , propertySelectionConfig.SkillRef , propertySelectionConfig.EffectConfig );
            data.skillDataSec = SS_SkillData.Create( data.Key , true , propertySelectionConfig.TemplateTypeSec , propertySelectionConfig.SkillRefSec , propertySelectionConfig.EffectConfigSec );
      

            return data;
        }

        public static ClassSelectionData Parse2ClassSelectionData(this DRP10BattleClassSelection classSelectionConfig)
        {            var data = new ClassSelectionData();
            data.Key = classSelectionConfig.Key;
            data.Enable = classSelectionConfig.Enable == 1;
            data.affectRange = SkillSelectionAffectRange.AllFriendUnit;
            data.SSType = SkillSelectionType.ClassSelection;

            data.icon = classSelectionConfig.Icon;
            data.name = classSelectionConfig.Name;
            data.desc = classSelectionConfig.Desc;
            data.briefDesc = classSelectionConfig.BriefDesc;

            data.UnitRef = SkillSelectionData.AllPlayer;
            data.PropertyRef = FsUnitPropertyType.None;
            data.Rarity = (BattleRarity)classSelectionConfig.Level;
            // 前置 SS：直接取表列 ParentSkill。ClassSelection 的 ParentSkill 语义 = **SS 的 id**
            //（SkillSelection 表 Key，如 CSL_Crit_Claw），'|' 分隔多个时为 AND，
            // 判定走全局 SS 缓存（见 P10Ext.HasClassSelectionParentSsPicked），不支持 SKI_*/SKIG_*（不做技能组解析）。
            // 留空 / '§' = 无前置约束（根卡）。
            data.parentSkill = classSelectionConfig.ParentSkill;
            data.ClassType = (ClassSelectionClassType)classSelectionConfig.ClassType;
            data.Layer = classSelectionConfig.Layer;
            // 阵营人口门槛（2026-11-09）：ClassType n ↔ HeroCamp 10+n；0 = 无门槛。
            data.RequireClassCount = classSelectionConfig.RequireClassCount;
            // 卡面抽卡权重（2026-11-20）：按稀有度填 25/100/200/400/800/1200；0 = 未配置走旧门槛档兜底。
            data.SelectWeight = classSelectionConfig.SelectWeight;

            data.skillData = SS_SkillData.Create( data.Key , false , classSelectionConfig.TemplateType , classSelectionConfig.SkillRef , classSelectionConfig.EffectConfig );
            data.skillDataSec = SS_SkillData.Create( data.Key , true , classSelectionConfig.TemplateTypeSec , classSelectionConfig.SkillRefSec , classSelectionConfig.EffectConfigSec );

            return data;
        }

        /// <summary>
        /// 职业技能选择（P10BattleJobSelection）→ 运行期静态数据。
        /// 与 <see cref="Parse2ClassSelectionData"/> 同构：AffectType 固定全队、UnitRef=ALL_PLAYER、
        /// ParentSkill 语义 = 前置 SS 的 Key（'|' 分隔 AND，空/'§' = 根卡）。
        /// 额外字段：JobType（1 守望 / 5 赋能 / 6 利刃，与 Hero.BattleCareerId 对齐）、
        /// RequireJobCount（门槛档：0/1 = 0/1 人档、2 = 2 人档、≥3 = 3 人档，见 P10Ext.ResolveJobTierByRequireJobCount）。
        /// </summary>
        public static JobSelectionData Parse2JobSelectionData(this DRP10BattleJobSelection jobSelectionConfig)
        {
            var data = new JobSelectionData();
            data.Key = jobSelectionConfig.Key;
            data.Enable = jobSelectionConfig.Enable == 1;
            data.affectRange = SkillSelectionAffectRange.AllFriendUnit;
            data.SSType = SkillSelectionType.JobSelection;

            data.icon = jobSelectionConfig.Icon;
            data.name = jobSelectionConfig.Name;
            data.desc = jobSelectionConfig.Desc;
            data.briefDesc = jobSelectionConfig.BriefDesc;

            data.UnitRef = SkillSelectionData.AllPlayer;
            data.PropertyRef = FsUnitPropertyType.None;
            data.Rarity = (BattleRarity)jobSelectionConfig.Level;
            data.parentSkill = jobSelectionConfig.ParentSkill;
            data.JobType = (JobSelectionJobType)jobSelectionConfig.JobType;
            data.RequireJobCount = jobSelectionConfig.RequireJobCount;
            data.Layer = jobSelectionConfig.Layer;

            data.skillData = SS_SkillData.Create( data.Key , false , jobSelectionConfig.TemplateType , jobSelectionConfig.SkillRef , jobSelectionConfig.EffectConfig );
            data.skillDataSec = SS_SkillData.Create( data.Key , true , jobSelectionConfig.TemplateTypeSec , jobSelectionConfig.SkillRefSec , jobSelectionConfig.EffectConfigSec );

            return data;
        }

        public static FsBattleSkillParameterData CreateSkillForSkillSelection(  SkillSelectionData skillSelectionData , int index = 0 )
        {
            if ( index == 0 )
            {
                if ( skillSelectionData.skillData.TemplateType == SkillSelectionTemplate.ModifyDmgSkill )
                {
                    return Parse2SkillParameterData_ModifyDamage( skillSelectionData.skillData , skillSelectionData );
                }
                else if ( skillSelectionData.skillData.TemplateType == SkillSelectionTemplate.ModifyBuffSkill )
                {
                    return Parse2SkillParameterData_ModifyBuff( skillSelectionData.skillData , skillSelectionData );
                }
                else if ( skillSelectionData.skillData.TemplateType == SkillSelectionTemplate.ModifySingleBuffSkill )
                {
                    return Parse2SkillParameterData_ModifySingleBuff( skillSelectionData.skillData , skillSelectionData );
                }
                 else if ( skillSelectionData.skillData.TemplateType == SkillSelectionTemplate.CastBuffSkill )
                {
                    return Parse2SkillParameterData_CastBuff( skillSelectionData.skillData , skillSelectionData );
                }
                else if ( skillSelectionData.skillData.TemplateType == SkillSelectionTemplate.PropertySkill )
                {
                    return Parse2SkillParameterData_Property( skillSelectionData.skillData , skillSelectionData );
                }
                else if ( skillSelectionData.skillData.TemplateType == SkillSelectionTemplate.TeamPropertySkill )
                {
                    return Parse2SkillParameterData_TeamProperty( skillSelectionData.skillData , skillSelectionData );
                }
            }else if ( index == 1 )
            {
                if ( skillSelectionData.skillDataSec.TemplateType == SkillSelectionTemplate.ModifyDmgSkill )
                {
                    return Parse2SkillParameterData_ModifyDamage( skillSelectionData.skillDataSec , skillSelectionData );
                }
                else if ( skillSelectionData.skillDataSec.TemplateType == SkillSelectionTemplate.ModifyBuffSkill )
                {
                    return Parse2SkillParameterData_ModifyBuff( skillSelectionData.skillDataSec , skillSelectionData );
                }
                else if ( skillSelectionData.skillDataSec.TemplateType == SkillSelectionTemplate.ModifySingleBuffSkill )
                {
                    return Parse2SkillParameterData_ModifySingleBuff( skillSelectionData.skillDataSec , skillSelectionData );
                }
                else if ( skillSelectionData.skillDataSec.TemplateType == SkillSelectionTemplate.CastBuffSkill )
                {
                    return Parse2SkillParameterData_CastBuff( skillSelectionData.skillDataSec , skillSelectionData );
                }
                else if ( skillSelectionData.skillDataSec.TemplateType == SkillSelectionTemplate.PropertySkill )
                {
                    return Parse2SkillParameterData_Property( skillSelectionData.skillDataSec , skillSelectionData );
                }
                else if ( skillSelectionData.skillDataSec.TemplateType == SkillSelectionTemplate.TeamPropertySkill )
                {
                    return Parse2SkillParameterData_TeamProperty( skillSelectionData.skillDataSec , skillSelectionData );
                }
            }
            return null;
        }


        public static FsSkillParameterData_ModifyDamage Parse2SkillParameterData_ModifyDamage( SS_SkillData skillData , SkillSelectionData skillSelectionData )
        {
            var data = new FsSkillParameterData_ModifyDamage();
            data.Key = skillData.SkillKey;
            data.SkillType = P10BattleSkillType.Passive;
            data.Cooldown = 0;
            // data.CastRange = 0;
            data.CostMp = 0;
            data.Name = skillSelectionData.name;
            data.Desc = skillSelectionData.desc;
            data.Icon = skillSelectionData.icon;

            data.targetSkill = skillData.skillRef;
            data.targetSkillList = string.IsNullOrEmpty(skillData.skillRef)
                ? System.Array.Empty<string>()
                : skillData.skillRef.Split('|');

            var effect = skillData.effectConfig;
            data.damageModifierConfig = FsDamageModifierConfig.ParseToDamageModifierConfig(effect);

            return data;
        }

        public static FsSkillParameterData_BuffModify Parse2SkillParameterData_ModifyBuff(SS_SkillData skillData, SkillSelectionData skillSelectionData)
        {
            var data = new FsSkillParameterData_BuffModify();
            data.Key = skillData.SkillKey;
            data.SkillType = P10BattleSkillType.Passive;
            data.Cooldown = 0;
            data.CostMp = 0;
            data.Name = skillSelectionData.name;
            data.Desc = skillSelectionData.desc;
            data.Icon = skillSelectionData.icon;

            data.targetSkill = skillData.skillRef;
            data.targetSkillList = string.IsNullOrEmpty(skillData.skillRef)
                ? System.Array.Empty<string>()
                : skillData.skillRef.Split('|');

            var effect = skillData.effectConfig;
            data.BuffModifierConfig = FsBuffModifierConfig.ParseToBuffModifierConfig(effect);

            return data;
        }

        public static FsSkillParameterData_SingleBuffModify Parse2SkillParameterData_ModifySingleBuff(SS_SkillData skillData, SkillSelectionData skillSelectionData)
        {
            var data = new FsSkillParameterData_SingleBuffModify();
            data.Key = skillData.SkillKey;
            data.SkillType = P10BattleSkillType.Passive;
            data.Cooldown = 0;
            data.CostMp = 0;
            data.Name = skillSelectionData.name;
            data.Desc = skillSelectionData.desc;
            data.Icon = skillSelectionData.icon;

            data.targetSkill = skillData.skillRef;
            data.targetSkillList = string.IsNullOrEmpty(skillData.skillRef)
                ? System.Array.Empty<string>()
                : skillData.skillRef.Split('|');

            var effect = skillData.effectConfig;
            data.SingleBuffModifierConfig = FsSingleBuffModifierConfig.Parse(effect);

            return data;
        }

        public static FsSkillParameterData_CastBuff Parse2SkillParameterData_CastBuff(SS_SkillData skillData, SkillSelectionData skillSelectionData)
        {
            var data = new FsSkillParameterData_CastBuff();
            data.Key = skillData.SkillKey;
            data.SkillType = P10BattleSkillType.Passive;
            data.Cooldown = 0;
            // data.CastRange = 0;
            data.CostMp = 0;
            data.Name = skillSelectionData.name;
            data.Desc = skillSelectionData.desc;
            data.Icon = skillSelectionData.icon;

            data.targetSkill = skillData.skillRef;
            data.targetSkillList = string.IsNullOrEmpty(skillData.skillRef)
                ? System.Array.Empty<string>()
                : skillData.skillRef.Split('|');

            var effect = skillData.effectConfig;
            data.BuffCasterConfig = FsBuffCasterConfig.Parse(effect);

            return data;
        }

        public static FsSkillParameterData_Property Parse2SkillParameterData_Property(SS_SkillData skillData, SkillSelectionData skillSelectionData)
        {
            var data = new FsSkillParameterData_Property();
            data.Key = skillData.SkillKey;
            data.SkillType = P10BattleSkillType.Passive;
            data.Cooldown = 0;
            data.CostMp = 0;
            data.Name = skillSelectionData.name;
            data.Desc = skillSelectionData.desc;
            data.Icon = skillSelectionData.icon;

            // 解析属性修改配置
            var effect = skillData.effectConfig;
            data.propertyModifyConfig = FsUnitPropertyModifyConfig.Parse(effect);
          
            return data;
        }

        public static FsSkillParameterData_TeamProperty Parse2SkillParameterData_TeamProperty(SS_SkillData skillData, SkillSelectionData skillSelectionData)
        {
            var data = new FsSkillParameterData_TeamProperty();
            data.Key = skillData.SkillKey;
            data.SkillType = P10BattleSkillType.TeamPassive;
            data.Cooldown = 0;
            data.CostMp = 0;
            data.Name = skillSelectionData.name;
            data.Desc = skillSelectionData.desc;
            data.Icon = skillSelectionData.icon;

            // 解析属性修改配置
            var effect = skillData.effectConfig;
            data.propertyModifyConfig = FsUnitPropertyModifyConfig.Parse(effect);
          
            return data;
        }

        public static FsSkillParameterData_TeamProperty Parse2SkillParameterData_TeamProperty( string key , FsUnitPropertyModifyConfig config , string name = "" , string desc = "" , string icon = "" )
        {
            var data = new FsSkillParameterData_TeamProperty();
            data.Key = key;
            data.SkillType = P10BattleSkillType.Passive;
            data.Cooldown = 0;
            data.CostMp = 0;
            data.Name = name;
            data.Desc = desc;
            data.Icon = icon;
            data.propertyModifyConfig = config;
          
            return data;
        }
        
        public static void AddSkillSelectionBuff( FsBattleLogic battle , FsUnitLogic Ownner, IBuffSource other ,  FsUnitPropertyModifyConfig config , int counter = 1 )
        {
            // 直接应用属性修改（类似于 P10Buff_Property.OnAttach）。CounterAdd/CounterPct 按计数器换算后走 Add/Pct；
            // LevelScale（PMO 修改类型 5）按持有者单位等级换算后走 Add。
            foreach (var modify in config.modifiers)
            {
                NumericOperation op = modify.OpType;
                int value = modify.Value;
                if (op == NumericOperation.CounterAdd) { op = NumericOperation.Add; value = modify.Value * counter; }
                else if (op == NumericOperation.CounterPct) { op = NumericOperation.Pct; value = modify.Value * counter; }
                else if (op == NumericOperation.LevelScale) { op = NumericOperation.Add; value = ScaleByLevel(battle, modify, Ownner); }

                // 团队资源走团队路由（ApplyTeamPropertyModify → GlobalDynamicService），单位属性走单位属性槽。
                // 单位槽对团队属性是死槽位（无人读取），不路由则静默无效。
                if (modify.IsTeamProperty)
                {
                    battle.ApplyTeamPropertyModify(new FsUnitPropertyModify
                    {
                        Property = modify.Property,
                        OpType = op,
                        Lv = modify.Lv,
                        Value = value,
                    });
                    continue;
                }
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $"【技能选择属性修改】属性 {modify.Property} 操作类型 {op} 值：{value} (counter={counter})");
                FsBattleLogUnity.Log(battle, $" 角色 {Ownner.Id} {Ownner.ViewModel} 修改前属性 {modify.Property} 值：{Ownner.Property.Get(modify.Property)}");
#endif
                Ownner.Property.Modify(modify.Property, op, modify.Lv, value);
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $" 角色 {Ownner.Id} {Ownner.ViewModel} 修改后属性 {modify.Property} 值：{Ownner.Property.Get(modify.Property)}");
#endif
            }
        }


        public static void RemoveSkillSelectionBuff( FsBattleLogic battle , FsUnitLogic Ownner, IBuffSource other ,  FsUnitPropertyModifyConfig config , int counter = 1 )
        {
            // 直接应用属性修改（类似于 P10Buff_Property.OnAttach）。按 counter 换算后的实际值取负回退；
            // LevelScale（PMO 修改类型 5）按持有者单位等级换算后取负回退。
            foreach (var modify in config.modifiers)
            {
                NumericOperation op = modify.OpType;
                int value = -modify.Value;
                if (op == NumericOperation.CounterAdd) { op = NumericOperation.Add; value = -modify.Value * counter; }
                else if (op == NumericOperation.CounterPct) { op = NumericOperation.Pct; value = -modify.Value * counter; }
                else if (op == NumericOperation.LevelScale) { op = NumericOperation.Add; value = -ScaleByLevel(battle, modify, Ownner); }

                // 团队资源回退：77(幸运)/82(效率)/83(刷新次数) 可安全取负回退；
                // 80(经验)/81(等级) 保持原状（负经验/负等级会破坏 GlobalDynamicService 状态，
                // 沿用 2026-08-21 约束），落回单位槽对它们是死槽位，等于不回退。
                if (modify.IsTeamProperty && IsTeamPropertyRevertible(modify.Property))
                {
                    battle.ApplyTeamPropertyModify(new FsUnitPropertyModify
                    {
                        Property = modify.Property,
                        OpType = op,
                        Lv = modify.Lv,
                        Value = value,
                    });
                    continue;
                }
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $"【技能选择属性修改】属性 {modify.Property} 操作类型 {op} 值：{value} (counter={counter})");
                FsBattleLogUnity.Log(battle, $" 角色 {Ownner.Id} {Ownner.ViewModel} 修改前属性 {modify.Property} 值：{Ownner.Property.Get(modify.Property)}");
#endif
                Ownner.Property.Modify(modify.Property, op, modify.Lv, value);
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $" 角色 {Ownner.Id} {Ownner.ViewModel} 修改后属性 {modify.Property} 值：{Ownner.Property.Get(modify.Property)}");
#endif
            }
        }


        /// <summary>
        /// 团队资源是否可以在回退时安全取负：77(幸运) / 82(效率) / 83(刷新次数) /
        /// 84(幸运升选项数) / 85(幸运升等级上限)。
        ///
        /// 80(经验)/81(等级) 回退会把 GlobalDynamicService 打成负值（2026-08-21 约束），因此
        /// `RemoveSkillSelectionBuff` 不回退它们，飘字汇报也必须按同一口径跳过，
        /// 否则会飘出一条引擎并未执行的负向。
        ///
        /// 83 可以安全取负：<see cref="FsBattleGlobalDynamicService.AddRefreshCount"/>
        /// 内部已对结果做 `&lt; 0 → 0` 夹取，回退只会消耗掉剩余次数，不会把池打成负数。
        /// 若这里漏掉 83，授予刷新次数的技能被移除时，回退会落到「单位属性槽」分支
        /// （写进 Ownner.Property），既扣不回全局池、又污染角色属性面板。
        ///
        /// 84/85 同理：<see cref="FsBattleGlobalDynamicService.AddLuckyUpOptionCount"/> /
        /// <see cref="FsBattleGlobalDynamicService.AddLuckyUpMaxLevel"/> 内部均做 `&lt; 0 → 0`
        /// 夹取（对齐 83），回退安全。
        /// </summary>
        private static bool IsTeamPropertyRevertible(FsUnitPropertyType property)
            => property == FsUnitPropertyType.TeamLucky
            || property == FsUnitPropertyType.ExpGainPct
            || property == FsUnitPropertyType.TeamRefreshCount
            || property == FsUnitPropertyType.LuckyUpOptionCount
            || property == FsUnitPropertyType.LuckyUpMaxLevel;


        /// <summary>
        /// PMO 修改类型 5（等级缩放）支持的属性白名单：
        /// 物理攻击力 / 法术攻击力 / 生命值 / 物理防御 / 法术防御。
        /// 白名单外不生效（打错误日志），避免「值被放大但属性语义不支持」的静默错值。
        /// </summary>
        private static bool IsLevelScaleSupported(FsUnitPropertyType property)
            => property == FsUnitPropertyType.Attack
            || property == FsUnitPropertyType.MagicAttack
            || property == FsUnitPropertyType.HpMax
            || property == FsUnitPropertyType.Defend
            || property == FsUnitPropertyType.MagicDefend;

        /// <summary>
        /// 等级缩放（PMO 修改类型 5）的等级来源：持有本次修改的单位的 Level 属性（配表属性 id 26）。
        /// 等级只在单位出场 `FsUnitStatus.InitProperty` 赋值一次、战斗中不变，故施加时读取即最终值，
        /// 与类型 3/4 取「持有技能的被动计数器」同一获取口径（技能持有者 = 调用方传入的 unit）。
        /// 未登记 / 等级 0 → 0（加成按 0 处理）。
        /// </summary>
        private static int GetUnitLevel(FsUnitLogic unit)
            => unit?.Property.Get(FsUnitPropertyType.Level) ?? 0;

        /// <summary>
        /// PMO 修改类型 5 的换算：值 = 「每级点数 × 1000」的定点写法，
        /// 实际加算值 = 四舍五入(值 × 单位等级 ÷ 1000)，归一化为 NumericOperation.Add（纯加算，不做千分比换算）。
        /// 取整口径为「四舍五入」(远离 0)：2.5 → 3、-2.5 → -3
        /// （不能用 Mathf.RoundToInt —— 那是银行家舍入，2.5 → 2）。
        /// 等级 0 / 未登记 → 0；属性不在白名单 → 错误日志 + 0（不生效）。
        /// </summary>
        private static int ScaleByLevel(FsBattleLogic battle, FsUnitPropertyModify modify, FsUnitLogic unit)
        {
            if (!IsLevelScaleSupported(modify.Property))
            {
                FsDebug.LogError($"[PMO 等级缩放] 属性 {modify.Property} 不在支持白名单内" +
                                 $"（仅 物理攻击力/法术攻击力/生命值/物理防御/法术防御），本次按 0 处理：{modify}", battle);
                return 0;
            }

            int level = GetUnitLevel(unit);
            if (level == 0 || modify.Value == 0) return 0;

            long total = (long) modify.Value * level;       // 定点总和 = 每级点数 ×1000 × 等级
            int scaled = total >= 0
                ? (int) ((total + 500) / 1000)              // 正数：floor(x + 0.5)
                : -(int) ((-total + 500) / 1000);           // 负数：远离 0 取整

#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle, $"【PMO 等级缩放】属性 {modify.Property} 每级 {modify.Value / 1000f} × 等级 {level} → {scaled}");
#endif
            return scaled;
        }


        #endregion
    }
}
