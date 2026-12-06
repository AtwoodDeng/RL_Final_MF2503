
using System.Collections.Generic;
using System.Diagnostics;

namespace FrameSyncBattle
{
    public abstract class TriggerActionor
    {
        public abstract void Deal( FsBattleLogic battle, FsCmd cmd, TriggerResult result, FsLinkableInfo parentInfo );
        public abstract void OnRemove(FsBattleLogic battle);

    }


    public class TriggerActionor_DamageModifier : TriggerActionor
    {
        private TriggerDamageModifyData m_Data;
        private SkillBase parentSkill;

        public TriggerActionor_DamageModifier(FsBattleLogic battle, TriggerDamageModifyData data , SkillBase parentSkill)
        {
            m_Data = data;
            this.parentSkill = parentSkill;
        }

        public override void Deal(FsBattleLogic battle, FsCmd cmd, TriggerResult result, FsLinkableInfo parentInfo)
        {
            if ( parentInfo.GetInfoType() == LinkableInfoType.Damage )
            {
                DealDamage(battle, cmd, result, parentInfo as FsDamageInfo);
            }
        }

        public void DealDamage(FsBattleLogic battle, FsCmd cmd, TriggerResult result, FsDamageInfo dmgInfo)
        {
            if ( result.IsPass )
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle,$"@@@@@@@@@@@@@@@@@【Trigger进行[伤害修改]】 (来自技能{parentSkill?.Key??""}) @@@@@@@@@@@@@@@@@");
#endif
                P10Ext.ModifyDamageInfo(battle, dmgInfo, parentSkill, m_Data.DamageModifierConfig);
            }
        }
        /// <summary>
        /// 移除时清理数据
        /// </summary>
        public override void OnRemove(FsBattleLogic battle)
        {
            m_Data = null;
        }

    }

    public class TriggerActionor_CastBuff : TriggerActionor
    {
        private TriggerActionCastBuffData m_Data;
        private SkillBase parentSkill;

        private FsUnitLogic m_Unit;

        public TriggerActionor_CastBuff(FsBattleLogic battle, TriggerActionCastBuffData data , FsUnitLogic unit , SkillBase parentSkill)
        {
            m_Data = data;
            m_Unit = unit;
            this.parentSkill = parentSkill;
        }

        public override void Deal(FsBattleLogic battle, FsCmd cmd, TriggerResult result, FsLinkableInfo parentInfo)
        {
            if ( result.IsPass )
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle,$"@@@@@@@【Trigger进行[Buff施放]】 (来自技能{parentSkill?.Key??""}) @@@@@@@@@@@@@@@");
#endif

                
                P10Ext.CastBuff(battle, cmd, parentInfo, m_Unit, parentSkill, m_Data.BuffCasterConfig, m_Data.TargetSelector, result.ReportOwner);
            }
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            m_Data = null;
        }

    }

    public class TriggerActionor_CastSkill : TriggerActionor
    {
        protected TriggerActionCastSkillData m_Data;
        protected FsUnitLogic m_Unit;

        protected SkillCaster[] skillCaster;
        protected SkillBase parentSkill;
        public TriggerActionor_CastSkill(FsBattleLogic battle, TriggerActionCastSkillData data , FsUnitLogic unit , SkillBase parentSkill)
        {
            m_Data = data;
            m_Unit = unit;

            skillCaster = new SkillCaster[m_Data.SkillCastInfoConfig.skillCastInfo.Length];
            for (int i = 0; i < skillCaster.Length; i++)
            {
                skillCaster[i] = SkillCaster.CreateSkillCaster(battle, m_Data.SkillCastInfoConfig.skillCastInfo[i]);
            }
            this.parentSkill = parentSkill;
        }

        public override void Deal(FsBattleLogic battle, FsCmd cmd, TriggerResult result, FsLinkableInfo parentInfo)
        {
            // cast skill
            if ( result.IsPass )
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle,$"@@@@@@@@@@@@【Trigger进行[技能施放]】 (来自技能{parentSkill?.Key??""}) {string.Join(",",m_Data.SkillCastInfoConfig.skillCastInfo)}@@@@@@@@@@@@@");
#endif
                // 非池化链快照：触发 info 是池化对象，异步施放技能的伤害回调需经快照上溯识别触发技能（同技能不触发）
                var chain = FsChainSnapshot.Build(parentInfo, parentSkill, m_Unit, result.ReportOwner);
                for (int i = 0; i < skillCaster.Length; i++)
                {
                    skillCaster[i].CastPasvSkill(battle, cmd, m_Unit, chain);
                }
            }
        }
        public override void OnRemove(FsBattleLogic battle)
        {
            m_Data = null;
        }

    }

    public class TriggerActionor_CastSkillByDamage : TriggerActionor
    {
        private TriggerActionCastSkillByDamageData m_Data;
        private FsUnitLogic m_Unit;

        private SkillCaster[] skillCaster;
        private SkillBase parentSkill;
        public TriggerActionor_CastSkillByDamage(FsBattleLogic battle, TriggerActionCastSkillByDamageData data , FsUnitLogic unit , SkillBase parentSkill)
        {
            m_Data = data;
            m_Unit = unit;
            skillCaster = new SkillCaster[m_Data.SkillCastInfoConfig.skillCastInfo.Length];
            for (int i = 0; i < skillCaster.Length; i++)
            {
                skillCaster[i] = SkillCaster.CreateSkillCaster(battle, m_Data.SkillCastInfoConfig.skillCastInfo[i]);
            }
            this.parentSkill = parentSkill;
        }

        public override void Deal(FsBattleLogic battle, FsCmd cmd, TriggerResult result, FsLinkableInfo parentInfo)
        {
            // cast skill 
            if ( result.IsPass )
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle,$"@@@@@@@@@@@@【Trigger进行[技能施放（根据伤害）]】 (来自技能{parentSkill?.Key??""}) {string.Join(",",m_Data.SkillCastInfoConfig.skillCastInfo)}@@@@@@@@@@@@@");
#endif
                if ( parentInfo.GetInfoType() == LinkableInfoType.Damage )
                {
                    // 非池化链快照：damageInfo 是池化对象，异步施放技能的伤害回调需经快照上溯识别触发技能
                    var chain = FsChainSnapshot.Build(parentInfo, parentSkill, m_Unit, result.ReportOwner);
                    for (int i = 0; i < skillCaster.Length; i++)
                    {
                        skillCaster[i].CastPasvSkillByDamage(battle, cmd, m_Unit, parentInfo as FsDamageInfo, chain);
                    }
                }
            }
        }
        public override void OnRemove(FsBattleLogic battle)
        {
            m_Data = null;
        }

    }

    public class TriggerActionor_CastBuffByDamage : TriggerActionor
    {
        private TriggerActionCastBuffByDamageData m_Data;
        private FsUnitLogic m_Unit;

        private SkillBase parentSkill;

        public TriggerActionor_CastBuffByDamage(FsBattleLogic battle, TriggerActionCastBuffByDamageData data, FsUnitLogic unit, SkillBase parentSkill)
        {
            m_Data = data;
            m_Unit = unit;
            this.parentSkill = parentSkill;
        }

        public override void Deal(FsBattleLogic battle, FsCmd cmd, TriggerResult result, FsLinkableInfo parentInfo)
        {
            if (result.IsPass)
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $"@@@@@@@@@@@@【Trigger进行[Buff施放（根据伤害）]】(来自技能{parentSkill?.Key ?? ""}) {parentInfo.GetInfoType()} @@@@@@@@@@@@@@@");
#endif
                if (parentInfo.GetInfoType() == LinkableInfoType.Damage)
                {
                    P10Ext.CastBuffByDmg(battle, cmd, parentInfo as FsDamageInfo, m_Data.BuffCasterConfig, parentSkill, result.ReportOwner);
                }
            }
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            m_Data = null;
        }
    }

    public class TriggerActionor_UseMp : TriggerActionor
    {

        private string mpUseCfg;
        private FsUnitLogic m_Unit;
        private SkillBase parentSkill;
        private FsTargetSelector targetSelector;

        public TriggerActionor_UseMp(FsBattleLogic battle, TriggerActionUseMpData data , FsUnitLogic unit , SkillBase parentSkill)
        {
            this.mpUseCfg = data.MPUseConfig;
            this.m_Unit = unit;
            this.parentSkill = parentSkill;
            this.targetSelector = data.TargetSelector;
        }

        public override void Deal(FsBattleLogic battle, FsCmd cmd, TriggerResult result, FsLinkableInfo parentInfo)
        {
            if (result.IsPass)
            {
                var targetList =  P10Ext.SelectTarget(battle, targetSelector, m_Unit, parentSkill , parentInfo);
                // 解析MP使用配置并创建MP使用信息
                if ( targetList.Count == 0 ) return;

                for (int i = 0; i < targetList.Count; i++)
                {
                    var target = targetList[i];
                    var mpUseInfo = FsMpUseInfo.CreateSkillMPUse( parentSkill , m_Unit, target, mpUseCfg , parentInfo);
                    if (mpUseInfo != null)
                    {
                        mpUseInfo.ReportOwner = result.ReportOwner;
                        mpUseInfo.BindSkill(parentSkill);
                        battle.ProcessMpUse(mpUseInfo, cmd);
                    }
                }
            }
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            mpUseCfg = null;
            m_Unit = null;
            parentSkill = null;
        }

    }

    /// <summary>
    /// 护甲增加触发器
    /// 用于在触发条件满足时给目标增加护甲
    /// </summary>
    public class TriggerActionor_Armor : TriggerActionor
    {
        private string armorCfg;
        private FsUnitLogic m_Unit;
        private SkillBase parentSkill;
        private FsTargetSelector targetSelector;

        public TriggerActionor_Armor(FsBattleLogic battle, TriggerActionArmorData data , FsUnitLogic unit, SkillBase parentSkill)
        {
            this.armorCfg = data.ArmorConfig;
            this.m_Unit = unit;
            this.parentSkill = parentSkill;
            this.targetSelector = data.TargetSelector;
        }

        public override void Deal(FsBattleLogic battle, FsCmd cmd, TriggerResult result, FsLinkableInfo parentInfo)
        {
            if (result.IsPass)
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $"@@@@@@@@@@@@@@@@@【Trigger 进行 [护甲增加]】(来自技能{parentSkill?.Key ?? ""})  @@@@@@@@@@@@@@@@@");
#endif
                // 根据 TargetSelector 选择目标单位
                var targets = P10Ext.SelectTarget(battle, targetSelector, m_Unit, parentSkill , parentInfo );
                if (targets.Count == 0) return;

                foreach (var target in targets)
                {
                    // 解析护甲配置并创建护甲信息
                    var armorInfo = FsArmorInfo.CreateP10Armor(m_Unit, target, armorCfg, parentInfo);
                    if (armorInfo != null)
                    {
                        armorInfo.ReportOwner = result.ReportOwner;
                        armorInfo.BindSkill(parentSkill);
                        battle.ProcessArmor(armorInfo, cmd);
                    }
                }
            }
        }

//         /// <summary>
//         /// 处理伤害触发时的护甲增加
//         /// 当触发条件满足时，根据配置给目标增加护甲
//         /// </summary>
//         public void DealDamage(FsBattleLogic battle, FsCmd cmd, TriggerResult result, FsDamageInfo dmgInfo)
//         {
//             if (result.IsPass)
//             {
// #if UNITY_EDITOR
//                 FsBattleLogUnity.Log(battle, $"@@@@@@@@@@@@@@@@@【Trigger 进行 [护甲增加]】(来自技能{parentSkill?.Id ?? ""})  @@@@@@@@@@@@@@@@@");
// #endif
//                 // 解析护甲配置并创建护甲信息

//                 // TODO : 新增索敌
//                 var armorInfo = FsArmorInfo.CreateP10Armor(dmgInfo.Source, dmgInfo.Source, armorCfg);
//                 if (armorInfo != null)
//                 {
//                     armorInfo.BindSkill(parentSkill);
//                     battle.ProcessArmor(armorInfo, cmd);
//                 }
//             }
//         }

        public override void OnRemove(FsBattleLogic battle)
        {
            armorCfg = null;
            m_Unit = null;
            parentSkill = null;
        }
    }

    /// <summary>
    /// Buff层级修改触发器 — 作用于 FsBuffCastInfo
    /// 对应 ActionType.ModifyBuff / TriggerBuffModData
    /// </summary>
    public class TriggerActionor_BuffModifier : TriggerActionor
    {
        private TriggerBuffModData m_Data;
        private SkillBase m_ParentSkill;

        public TriggerActionor_BuffModifier(FsBattleLogic battle, TriggerBuffModData data, SkillBase parentSkill)
        {
            m_Data = data;
            m_ParentSkill = parentSkill;
        }

        public override void Deal(FsBattleLogic battle, FsCmd cmd, TriggerResult result, FsLinkableInfo parentInfo)
        {
            if (!result.IsPass) return;
            if (parentInfo is FsBuffCastInfo buffInfo)
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $"@@@@@@@@@@@@@@@@@【Trigger进行[Buff修改]】(来自技能{m_ParentSkill?.Key ?? ""}) @@@@@@@@@@@@@@@@@");
#endif
                P10Ext.ModifyBuffInfo(battle, buffInfo, m_ParentSkill, m_Data.BuffModifierConfig);
            }
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            m_Data = null;
            m_ParentSkill = null;
        }
    }

    /// <summary>
    /// SingleBuff层级修改触发器 — 作用于 FsBuffSingleCasterInfo
    /// 对应 ActionType.ModifySingleBuff / TriggerSingleBuffModData
    /// </summary>
    public class TriggerActionor_SingleBuffModifier : TriggerActionor
    {
        private TriggerSingleBuffModData m_Data;
        private SkillBase m_ParentSkill;

        public TriggerActionor_SingleBuffModifier(FsBattleLogic battle, TriggerSingleBuffModData data, SkillBase parentSkill)
        {
            m_Data = data;
            m_ParentSkill = parentSkill;
        }

        public override void Deal(FsBattleLogic battle, FsCmd cmd, TriggerResult result, FsLinkableInfo parentInfo)
        {
            if (!result.IsPass) return;
            if (parentInfo is FsBuffSingleCasterInfo singleBuffInfo)
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $"@@@@@@@@@@@@@@@@@【Trigger进行[SingleBuff修改]】(来自技能{m_ParentSkill?.Key ?? ""}) @@@@@@@@@@@@@@@@@");
#endif
                P10Ext.ModifySingleBuffInfo(battle, singleBuffInfo, m_ParentSkill, m_Data.SingleBuffModifierConfig);
            }
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            m_Data = null;
            m_ParentSkill = null;
        }
    }

    /// <summary>
    /// 被动计数器触发器 — 对持有技能计数器做 +amount(PCA) / -amount(PCS)
    /// 对应 ActionType.PassiveCounter / TriggerPassiveCounterData
    /// </summary>
    public class TriggerActionor_PassiveCounter : TriggerActionor
    {
        private TriggerPassiveCounterData m_Data;
        private SkillBase parentSkill;

        public TriggerActionor_PassiveCounter(FsBattleLogic battle, TriggerPassiveCounterData data, SkillBase parentSkill)
        {
            m_Data = data;
            this.parentSkill = parentSkill;
        }

        public override void Deal(FsBattleLogic battle, FsCmd cmd, TriggerResult result, FsLinkableInfo parentInfo)
        {
            if (!result.IsPass) return;
            if (parentSkill == null) return;

            if (m_Data.IsAdd)
            {
                parentSkill.AddPassiveCounter(m_Data.Amount);
                int cur = parentSkill.GetPassiveCounter();
                // 特效已统一到 Skill.OnTriggerFx（DealTrigger 触发成功即分发），此处不再播，避免双播。
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $"@@@@@@@@@@@@@@@@@【Trigger进行[被动计数器+]】(来自技能{parentSkill?.Key ?? ""}) +{m_Data.Amount} 当前{cur} @@@@@@@@@@@@@@@@@");
#endif
            }
            else
            {
                parentSkill.SubPassiveCounter(m_Data.Amount);
                int cur = parentSkill.GetPassiveCounter();
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $"@@@@@@@@@@@@@@@@@【Trigger进行[被动计数器-]】(来自技能{parentSkill?.Key ?? ""}) -{m_Data.Amount} 当前{cur} @@@@@@@@@@@@@@@@@");
#endif
            }
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            m_Data = null;
        }
    }

    /// <summary>
    /// 全局事件「属性修改」动作器 — 按技能 key 给所有存活角色附加 TeamProperty 技能。
    /// 效果在技能 OnAdd 内部实现（如 SkillTeamProperty.OnAdd → AddSkillSelectionBuff）。
    /// </summary>
    public class TriggerActionor_ApplyProperty : TriggerActionor
    {
        private TriggerActionPropertyData m_Data;

        public TriggerActionor_ApplyProperty(FsBattleLogic battle, TriggerActionPropertyData data)
        {
            m_Data = data;
        }

        public override void Deal(FsBattleLogic battle, FsCmd cmd, TriggerResult result, FsLinkableInfo parentInfo)
        {
            if (!result.IsPass) return;
            if (m_Data == null || string.IsNullOrEmpty(m_Data.SkillKey)) return;

            var skillData = battle.DataService.GetSkillParameterData(m_Data.SkillKey);
            if (skillData == null)
            {
                FsDebug.LogError($"ApplyProperty 找不到技能 {m_Data.SkillKey}");
                return;
            }

            var units = new List<FsUnitLogic>();
            battle.EntityService.CollectAlivePlayerUnits(units);
            foreach (var unit in units)
            {
                unit.SkillHandler.AddSkillByData(battle, skillData);
            }
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            m_Data = null;
        }
    }

    /// <summary>
    /// 被动技能「属性修改」动作器（act_property）— 按 TAR 选择目标后交给 P10PassiveSkill_Property
    /// 以当前计数器刷新属性修改（回退旧值 + 重施），实现属性随计数器增减而刷新。
    /// 与全局事件 TriggerActionor_ApplyProperty（按技能 key 附 TeamProperty 技能）语义不同、路径隔离。
    /// </summary>
    public class TriggerActionor_Property : TriggerActionor
    {
        private TriggerActionPropertyConfigData m_Data;
        private FsUnitLogic m_Unit;
        private SkillBase parentSkill;

        public TriggerActionor_Property(FsBattleLogic battle, TriggerActionPropertyConfigData data, FsUnitLogic unit, SkillBase parentSkill)
        {
            m_Data = data;
            m_Unit = unit;
            this.parentSkill = parentSkill;
        }

        public override void Deal(FsBattleLogic battle, FsCmd cmd, TriggerResult result, FsLinkableInfo parentInfo)
        {
            if (!result.IsPass) return;
            if (m_Data == null) return;

            var targets = P10Ext.SelectTarget(battle, m_Data.TargetSelector, m_Unit, parentSkill, parentInfo);
            if (targets == null) return;
            if (targets.Count == 0 && !(parentSkill is P10PassiveSkill_Aura)) return;

            var propSkill = parentSkill as P10PassiveSkill_Property;
            if (propSkill != null)
            {
                propSkill.ApplyToTargets(battle, targets);
            }
            else
            {
                // 防御性回退：非 P10PassiveSkill_Property 时直接按当前计数器施加（语义 = 全新施加，无回退）。
                // 走与主路径同一个成对入口，保证飘字口径一致（常量 +1、Counter* 按 counter 全量）。
                int counter = parentSkill?.GetPassiveCounter() ?? 1;
                for (int i = 0; i < targets.Count; i++)
                {
                    P10Ext.ApplyPropertySkillFirst(battle, targets[i], m_Data.PropertyModifyConfig, counter, parentSkill?.Key);
                }
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $"⚠ act_property 走了非 P10PassiveSkill_Property 的防御分支，parentSkill={parentSkill?.GetType().Name}");
#endif
            }
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            m_Data = null;
            m_Unit = null;
            parentSkill = null;
        }
    }

    /// <summary>
    /// 团队资源「属性修改」动作器（act_team_property）— 无需选目标，直调 ApplyTeamPropertyModify 一次性施加到 GlobalDynamicService。
    /// 与单位属性动作器（TriggerActionor_Property 走 AddSkillSelectionBuff）路径隔离、语义独立。
    /// </summary>
    public class TriggerActionor_TeamProperty : TriggerActionor
    {
        private TriggerActionTeamPropertyData m_Data;
        private SkillBase parentSkill;

        public TriggerActionor_TeamProperty(FsBattleLogic battle, TriggerActionTeamPropertyData data, FsUnitLogic unit, SkillBase parentSkill)
        {
            m_Data = data;
            this.parentSkill = parentSkill;
        }

        public override void Deal(FsBattleLogic battle, FsCmd cmd, TriggerResult result, FsLinkableInfo parentInfo)
        {
            if (!result.IsPass) return;
            if (m_Data?.PropertyModifyConfig == null) return;
            if (m_Data.PropertyModifyConfig.modifiers == null || m_Data.PropertyModifyConfig.modifiers.Length == 0) return;

#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle, $"@@@@@@@@@@@@@@@@@【Trigger进行[团队属性施放]】(来自技能{parentSkill?.Key ?? ""}) @@@@@@@@@@@@@@@@@");
#endif
            foreach (var modify in m_Data.PropertyModifyConfig.modifiers)
            {
                battle.ApplyTeamPropertyModify(modify);
            }
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            m_Data = null;
            parentSkill = null;
        }
    }
}
