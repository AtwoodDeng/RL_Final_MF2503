
using System.Collections.Generic;

namespace FrameSyncBattle
{

    public struct TriggerResult
    {
        public bool IsPass=> IsUnitFilterPass & IsSkillFilterPass & IsUnitConditionPass & IsSpecialPass & IsParentLinkPass;
        public bool IsUnitFilterPass;
        public bool IsSkillFilterPass;
        public bool IsUnitConditionPass;
        public bool IsSpecialPass;
        public bool IsParentLinkPass;
        public FsUnitLogic ReportOwner;

        static public TriggerResult GetResult(  bool isUnitFilterPass, bool isSkillFilterPass, bool isUnitConditionPass , bool isSpecialPass , bool isParentLinkPass )
        {
            TriggerResult result = new TriggerResult{
                IsUnitFilterPass = isUnitFilterPass,
                IsSkillFilterPass = isSkillFilterPass,
                IsUnitConditionPass = isUnitConditionPass,
                IsSpecialPass = isSpecialPass,
                IsParentLinkPass = isParentLinkPass,
            };
            return result;
        }

        static public TriggerResult GetPass( )
        {
            TriggerResult result = new TriggerResult{
                IsUnitFilterPass = true,
                IsSkillFilterPass = true,
                IsUnitConditionPass = true,
                IsSpecialPass = true,
                IsParentLinkPass = true,
            };
            return result;
        }

        static public TriggerResult GetFail(  )
        {
            TriggerResult result = new TriggerResult{
                IsUnitFilterPass = false,
                IsSkillFilterPass = false,
                IsUnitConditionPass = false,
                IsSpecialPass = false,
                IsParentLinkPass = false,
            };
            return result;
        }

        override public string ToString()
        {
            return $"TriggerResult [UnitFilter{IsUnitFilterPass},SkillFilter{IsSkillFilterPass},UnitCondition{IsUnitConditionPass},Special{IsSpecialPass},ParentLink{IsParentLinkPass}]";
        }
    }

    public abstract class Trigger
    {
        public abstract TriggerResult DealTrigger(FsBattleLogic battle, FsCmd cmd , FsLinkableInfo info );
        public abstract void OnInit(FsBattleLogic battle, P10TriggerData data);
        public abstract void OnRemove(FsBattleLogic battle);

        
        public abstract bool IsUnitTrigger();
        public abstract TriggerUnitFilter GetUnitFilter();
        public abstract TriggerEntry GetTriggerEntry();
    }

    public class P10Trigger : Trigger
    {
        private bool removed;


        public P10TriggerData Data;
        public string Id => Data.TriggerKey;
        public TriggerEntry Type => Data.TriggerEntry;

        public TriggerConditionor Conditionor;

        public TriggerActionRule Rule;

        public TriggerActionor Actionor;

        /// <summary>归属技能（创建触发器时记录，单位/全局/计数器触发器统一）。系统级全局触发器为 null。</summary>
        public SkillBase Skill;

        public override void OnInit(FsBattleLogic battle, P10TriggerData data)
        {
            Data = data;
        }

        public void OnInit(FsBattleLogic battle, P10TriggerData data , TriggerConditionor conditionor , TriggerActionor actionor , TriggerActionRule rule )
        {
            OnInit(battle, data);
            Conditionor = conditionor;
            Rule = rule;
            Actionor = actionor;
        }
        public override void OnRemove(FsBattleLogic battle)
        {
            if (removed) return;
            removed = true;
            Conditionor.OnRemove(battle);
            Actionor.OnRemove(battle);
        }

        public override bool IsUnitTrigger()
        {
            // 全局事件入口（流派/技能/冒险选择、战斗开始/结束）不挂单位，必须注册为全局触发器；
            // 否则 TriggerGlobalEvent 只遍历全局字典(triggerDict)，单元触发器永远到不了。
            if (P10GlobalEventTrigger.IsGlobalEventEntry(Data.TriggerEntry)) return false;
            return Data.TriggerUnitFilter == TriggerUnitFilter.SelfAsSource || Data.TriggerUnitFilter == TriggerUnitFilter.SelfAsTarget;
        }

        public override TriggerUnitFilter GetUnitFilter()
        {
            return Data.TriggerUnitFilter;
        }

        public override TriggerEntry GetTriggerEntry()
        {
            return Data.TriggerEntry;
        }

        public override TriggerResult DealTrigger(FsBattleLogic battle, FsCmd cmd, FsLinkableInfo info)
        {
            if (removed) return TriggerResult.GetFail();
            if (battle == null) return TriggerResult.GetFail();

            if (!battle.TriggerGuard.TryEnterTriggerDeal(battle, this)) return TriggerResult.GetFail();
            try
            {
                return DealTriggerInternal(battle, cmd, info);
            }
            finally
            {
                battle.TriggerGuard.ExitTriggerDeal();
            }
        }

        private TriggerResult DealTriggerInternal(FsBattleLogic battle, FsCmd cmd, FsLinkableInfo info)
        {
            // Break 检查：如果关联的 Unit 被破坏（禁止被动触发），则不执行
            if (Conditionor is TriggerConditionorSkill skillCond && skillCond.Unit != null)
            {
                if (!skillCond.Unit.CanPassive())
                {
                    return TriggerResult.GetFail();
                }
            }

            if ( Conditionor != null )
            {
                var result = Conditionor.Check(battle, info);
                // UnityEngine.Debug.Log($"[TriggerCheck] {Conditionor} {result}");
                if (result.IsPass )
                {
                    if ( Data != null && Rule.CheckRule(battle) )
                    {
                        // 特效分发：触发成功即通知技能（是否播由 Skill.ShouldPlayTriggerFx 决定，不依赖触发类型）
                        Skill?.OnTriggerFx(battle, info, Data);

                        // PCC 消费：仅主 Action 触发消费计数器；计数器触发(PCA/PCS)自身不消费
                        if (Data.actionData?.GetActionType() != ActionType.PassiveCounter
                            && Skill != null && Skill.PCCConsumeAmount > 0)
                        {
                            int consumed = Skill.ConsumePassiveCounter(Skill.PCCConsumeAmount);
                            int cur = Skill.GetPassiveCounter();
#if UNITY_EDITOR
                            FsBattleLogUnity.Log(battle, $"PCC 消费 技能{Skill.Key} 消费{consumed} 残值{cur}");
#endif
                        }
                        result.ReportOwner = ResolveReportOwner(battle, info);
                        Actionor.Deal(battle, cmd, result, info);
                    }
                }
                return result;
            }

            return TriggerResult.GetFail();
        }

        // A shared passive is cast by the team host. Only the triggering participant receives
        // report credit; the caster, combat targets and trigger chain keep their gameplay identities.
        private FsUnitLogic ResolveReportOwner(FsBattleLogic battle, FsLinkableInfo info)
        {
            var caster = Skill?.Handler?.Owner;
            if (caster == null || caster.TeamID != BattleUnitTeam.Player) return null;
            var statistics = battle.DamageStatistics;
            if (!caster.IsTeamHost) return statistics.ResolveReportHero(caster);
            if (info == null || P10GlobalEventTrigger.IsGlobalEventEntry(Data.TriggerEntry)) return null;

            var source = info.GetSource();
            var target = info.GetTarget();
            switch (Data.TriggerUnitFilter)
            {
                case TriggerUnitFilter.FriendAsTarget:
                case TriggerUnitFilter.OtherFriendAsTarget:
                case TriggerUnitFilter.SelfAsTarget:
                case TriggerUnitFilter.EnermyAsSource:
                    return statistics.ResolveReportHero(target);
                case TriggerUnitFilter.FriendAsSource:
                case TriggerUnitFilter.OtherFriendAsSource:
                case TriggerUnitFilter.SelfAsSource:
                case TriggerUnitFilter.SelfAsSourceAndFriendAsTarget:
                case TriggerUnitFilter.EnermyAsTarget:
                case TriggerUnitFilter.All:
                    // A previous friendly team cast can already identify its triggering hero.
                    return statistics.ResolveReportHero(info.ReportOwner) ?? statistics.ResolveReportHero(source);
                default:
                    return null;
            }
        }

        public static TriggerActionor GetActionor(FsBattleLogic battle, P10TriggerData data, FsUnitLogic unit , SkillBase skill )
        {
            switch (data.actionData.GetActionType() )
            {
                case ActionType.ModifyDamage:
                    return new TriggerActionor_DamageModifier(battle, data.actionData as TriggerDamageModifyData , skill);
                case ActionType.CastBuff:
                    return new TriggerActionor_CastBuff(battle, data.actionData as TriggerActionCastBuffData , unit, skill);
                case ActionType.CastSkill:
                    return new TriggerActionor_CastSkill(battle, data.actionData as TriggerActionCastSkillData, unit , skill);
                case ActionType.CastSkillYellow:
                    return new TriggerActionor_CastSkillYellow(battle, data.actionData as TriggerActionCastSkillYellowData, unit , skill);
                case ActionType.CastSkillByDamage:
                    return new TriggerActionor_CastSkillByDamage(battle, data.actionData as TriggerActionCastSkillByDamageData, unit , skill);
                case ActionType.CastBuffByDamage:
                    return new TriggerActionor_CastBuffByDamage(battle, data.actionData as TriggerActionCastBuffByDamageData, unit, skill);
                case ActionType.UseMp:
                    return new TriggerActionor_UseMp(battle, data.actionData as TriggerActionUseMpData , unit , skill );
                case ActionType.Armor:
                    return new TriggerActionor_Armor(battle, data.actionData as TriggerActionArmorData, unit, skill );
                case ActionType.ModifyBuff:
                    return new TriggerActionor_BuffModifier(battle, data.actionData as TriggerBuffModData , skill);
                case ActionType.ModifySingleBuff:
                    return new TriggerActionor_SingleBuffModifier(battle, data.actionData as TriggerSingleBuffModData , skill);
                case ActionType.PassiveCounter:
                    return new TriggerActionor_PassiveCounter(battle, data.actionData as TriggerPassiveCounterData, skill);
                case ActionType.ApplyPropertyConfig:
                    return new TriggerActionor_Property(battle, data.actionData as TriggerActionPropertyConfigData, unit, skill);
                case ActionType.ApplyTeamProperty:
                    return new TriggerActionor_TeamProperty(battle, data.actionData as TriggerActionTeamPropertyData, unit, skill);
                default:
                    FsDebug.LogError($"P10Trigger GetActionor Error: ActionType {data.actionData.GetActionType()} not support");
                    return null;
            }
        }

        public static P10Trigger CreateSkillTrigger(FsBattleLogic battle, P10TriggerData data , SkillBase skill , FsUnitLogic unit)
        {
            var trigger = new P10Trigger();
            // 全局事件入口（流派/技能/冒险选择、战斗开始/结束）→ 全局事件条件器：不挂单位，只判特殊条件；
            // 单元入口 → TriggerConditionorSkill（判单位筛选/技能筛选/状态/特殊条件）。动作器不变（已持有 skill/unit）。
            TriggerConditionor Conditionor;
            if (P10GlobalEventTrigger.IsGlobalEventEntry(data.TriggerEntry))
                Conditionor = new TriggerConditionorGlobalEvent(data.conditionData);
            else
                Conditionor = new TriggerConditionorSkill(unit, skill, data.conditionData);
            var Actionor = GetActionor(battle, data, unit, skill);
            var Rule = new TriggerActionRule(data.actionRule);
            trigger.OnInit(battle, data , Conditionor , Actionor , Rule);
            trigger.Skill = skill;
            return trigger;
        }

        /// <summary>
        /// 全局事件动作器工厂：仅支持 ApplyProperty（act_property）。
        /// </summary>
        public static TriggerActionor GetGlobalEventActionor(FsBattleLogic battle, P10TriggerData data)
        {
            switch (data.actionData.GetActionType())
            {
                case ActionType.ApplyProperty:
                    return new TriggerActionor_ApplyProperty(battle, data.actionData as TriggerActionPropertyData);
                default:
                    FsDebug.LogError($"P10Trigger GetGlobalEventActionor Error: ActionType {data.actionData.GetActionType()} not support");
                    return null;
            }
        }

        /// <summary>
        /// 全局事件触发器工厂（与 CreateSkillTrigger 并列）：条件器=GlobalEvent，动作器=ApplyProperty。
        /// </summary>
        public static P10Trigger CreateGlobalEventTrigger(FsBattleLogic battle, P10TriggerData data)
        {
            var trigger = new P10Trigger();
            var Conditionor = new TriggerConditionorGlobalEvent(data.conditionData);
            var Actionor = GetGlobalEventActionor(battle, data);
            var Rule = new TriggerActionRule(data.actionRule);
            trigger.OnInit(battle, data, Conditionor, Actionor, Rule);
            return trigger;
        }


    }



    public partial class FsBattleLogic 
    {
        private Dictionary<TriggerEntry,List<Trigger>> triggerDict = new Dictionary<TriggerEntry, List<Trigger>>();

        /// <summary>
        /// 空触发器列表。只读语义：任何修改都走 copy-on-write，不会原地写它；
        /// 调用方只允许遍历，不得 Add/Clear。
        /// </summary>
        private static readonly List<Trigger> EmptyTriggerList = new List<Trigger>();

        /// <summary>
        /// 注册全局触发器。
        ///
        /// **copy-on-write**：已发布到 <see cref="triggerDict"/> 的 List 实例永不原地修改，
        /// 每次增删都整体替换为新实例。由此得到两个性质：
        /// 1. <see cref="GetGlobalTriggers"/> 可直接返回底层 List —— 热路径零分配（此前每次 new List 拷贝）；
        /// 2. 派发过程中发生的注册/注销只替换字典里的引用，不影响正在 foreach 的旧快照，
        ///    天然满足"触发派发期间安装/移除技能"的安全要求。
        /// </summary>
        public void AddGlobalTrigger( Trigger trigger , TriggerEntry type )
        {
            triggerDict.TryGetValue(type, out var existing);
            var next = existing == null ? new List<Trigger>(4) : new List<Trigger>(existing.Count + 1);
            if (existing != null) next.AddRange(existing);
            next.Add(trigger);
            triggerDict[type] = next;
        }

        public void AddSkillTrigger( string triggerId , SkillBase skill , FsUnitLogic unit )
        {
            var data = DataService.GetTriggerData(triggerId);
            var triggerType = data.TriggerEntry;
            // var trigger = new SkillTrigger{Data = data, Skill = skill, Unit = skill.Owner};
            var trigger = P10Trigger.CreateSkillTrigger(this, data, skill, unit);

            // if ( data.TriggerUnitFilter == TriggerUnitFilter.SelfAsSource || data.TriggerUnitFilter == TriggerUnitFilter.SelfAsTarget)
            if ( trigger.IsUnitTrigger() )
            {
                unit.AddSkillTrigger(this, skill , trigger );
            }else {
                AddGlobalTrigger(trigger,triggerType);
            }

        }

        public void AddSkillTrigger(FsBattleSkillParameterData_DefaultSkill.PassiveInfo passiveInfo, SkillBase skill, FsUnitLogic unit)
        {
            if (passiveInfo == null) return;

            var data = new P10TriggerData();
            data.SetupConditionData(passiveInfo);
            data.SetupActionData(passiveInfo);
            data.SetupActionRule(passiveInfo);

            var trigger = P10Trigger.CreateSkillTrigger(this, data, skill, unit);
            var triggerType = data.TriggerEntry;

            if (trigger.IsUnitTrigger())
            {
                unit.AddSkillTrigger(this, skill, trigger);

            }
            else
            {
                AddGlobalTrigger(trigger, triggerType);
            }

            // ─── 被动计数器（PCA/PCS/PCC）初始化与独立触发器注册 ───
            bool hasCounter = passiveInfo.PCAEnabled || passiveInfo.PCSEnabled || passiveInfo.PCCConsumeAmount > 0;
            if (hasCounter)
            {
                // 避免 PCS 先触发竞态：先登记计数器配置（仅生效一次）
                skill.RegisterCounterConfig(passiveInfo.PCAInitialValue, passiveInfo.PCAMaxValue, passiveInfo.PCSMinValue);
                skill.SetPCCConsumeAmount(passiveInfo.PCCConsumeAmount);

#if UNITY_EDITOR
                // 叠层测试（仅编辑器）：BattleSetting 自动满层打开时，有上限的计数器技能在「添加」瞬间置满。
                // 时序：本方法在 P10PassiveSkill*.OnInit 中调用，早于 OnAdd 的属性施加，
                //       因此首次 ApplyPropertySkillToTargets / aura RefreshMembers 都会读到满层值，无需再刷新。
                if (P10DataService != null
                    && P10DataService.GetBattleSetting().IsAutoFullPassiveCounter
                    && skill.SetPassiveCounterToMax())
                {
                    FsBattleLogUnity.Log(this, $"【叠层测试】计数器技能 {skill.Key} 添加即满层：{skill.GetPassiveCounter()}/{skill.GetPassiveCounterMax()}");
                }
#endif

                if (passiveInfo.PCAEnabled)
                    AddPassiveCounterTrigger(passiveInfo, skill, unit, true);
                if (passiveInfo.PCSEnabled)
                    AddPassiveCounterTrigger(passiveInfo, skill, unit, false);
            }
        }

        /// <summary>
        /// 为 PCA(递增)/PCS(递减) 内嵌 [TRI] 注册独立 P10Trigger，复用现有 Trigger 机制与条件检查。
        /// </summary>
        private void AddPassiveCounterTrigger(FsBattleSkillParameterData_DefaultSkill.PassiveInfo passiveInfo, SkillBase skill, FsUnitLogic unit, bool isAdd)
        {
            string triConfig = isAdd ? passiveInfo.PCATriConfig : passiveInfo.PCSTriConfig;
            int amount = isAdd ? passiveInfo.PCAAddAmount : passiveInfo.PCSSubAmount;
            if (string.IsNullOrEmpty(triConfig)) return;

            var cdata = new P10TriggerData();
            cdata.conditionData = new TriggerConditionData();
            cdata.conditionData.Parse(triConfig);
            cdata.actionData = new TriggerPassiveCounterData(amount, isAdd);
            // 计数器触发器规则：优先使用内嵌 [TRU]；缺省则必然触发
            string truConfig = isAdd ? passiveInfo.PCATruConfig : passiveInfo.PCSTruConfig;
            cdata.actionRule = !string.IsNullOrEmpty(truConfig)
                ? TriggerActionRuleConfig.Parse(truConfig)
                : TriggerActionRuleConfig.Always;

            var ctrigger = P10Trigger.CreateSkillTrigger(this, cdata, skill, unit);
            if (ctrigger.IsUnitTrigger())
                unit.AddSkillTrigger(this, skill, ctrigger);
            else
                AddGlobalTrigger(ctrigger, cdata.TriggerEntry);
        }

        

        /// <summary>
        /// 取某入口的全局触发器列表。
        ///
        /// 返回的是**底层实例**（不拷贝、零分配），不是快照副本 —— 调用方只可遍历，不得修改。
        /// 因为增删都走 copy-on-write（见 <see cref="AddGlobalTrigger"/>），派发期间发生的注册/注销
        /// 会替换字典引用而不会改动当前正在遍历的实例，行为等价于"安全的旧快照"。
        /// </summary>
        public List<Trigger> GetGlobalTriggers(TriggerEntry type)
        {
            return triggerDict.TryGetValue(type, out var list) ? list : EmptyTriggerList;
        }

        /// <summary>
        /// 注销某技能名下的全部触发器（全局 + 该技能 Owner 名下的单位触发器）。
        /// 全局部分按 copy-on-write 整体替换列表实例，避免派发过程中原地 Remove 破坏遍历。
        /// </summary>
        public void RemoveSkillTriggers(SkillBase skill)
        {
            if (triggerDict.Count > 0)
            {
                // 先收集受影响入口（遍历字典期间不能改字典），再逐个替换
                List<TriggerEntry> touched = null;
                foreach (var pair in triggerDict)
                {
                    var list = pair.Value;
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (list[i] is P10Trigger trigger && trigger.Skill == skill)
                        {
                            (touched ??= new List<TriggerEntry>()).Add(pair.Key);
                            break;
                        }
                    }
                }

                if (touched != null)
                {
                    foreach (var entry in touched)
                    {
                        var old = triggerDict[entry];
                        var next = new List<Trigger>(old.Count);
                        for (int i = 0; i < old.Count; i++)
                        {
                            var trigger = old[i];
                            if (trigger is P10Trigger owned && owned.Skill == skill) trigger.OnRemove(this);
                            else next.Add(trigger);
                        }
                        triggerDict[entry] = next;
                    }
                }
            }

            skill.Owner?.RemoveSkillTriggers(this, skill);
        }

        /// <summary>
        /// 全局事件触发入口：按 entry 取出全局触发器并逐一 Deal。
        /// </summary>
        public void TriggerGlobalEvent(TriggerEntry entry, FsLinkableInfo info)
        {
            var triggers = GetGlobalTriggers(entry);
            var cmd = GetCurrentCmd();
            foreach (var t in triggers)
            {
                t.DealTrigger(this, cmd, info);
            }
        }

        /// <summary>
        /// 三选一聚合触发：先发具体入口（ClassSkillSelected=70 / SkillSelectionDone=71 / PropertySelectionDone=72），
        /// 再发聚合入口 ThreeSelectDone=73（包含了所有三选一）。
        /// </summary>
        public void TriggerThreeSelectDone(TriggerEntry specificEntry, FsLinkableInfo info)
        {
            TriggerGlobalEvent(specificEntry, info);
            if (specificEntry != TriggerEntry.ThreeSelectDone)
            {
                TriggerGlobalEvent(TriggerEntry.ThreeSelectDone, info);
            }
        }

        /// <summary>
        /// 注册全局事件触发器（战斗 setup 时调用）：从已记录的触发器配置中筛出全局入口，
        /// 校验动作白名单后实例化并 AddGlobalTrigger。
        /// </summary>
        public void RegisterGlobalEventTriggers()
        {
            foreach (var data in DataService.GetAllTriggerData())
            {
                if (!P10GlobalEventTrigger.IsGlobalEventEntry(data.TriggerEntry)) continue;
                if (P10GlobalEventTrigger.IsRestrictedAction(data.ActionTemplate))
                {
                    FsDebug.LogError($"全局事件触发器不支持动作 {data.ActionTemplate} (TriggerEntry={data.TriggerEntry})");
                    continue;
                }
                var trigger = P10Trigger.CreateGlobalEventTrigger(this, data);
                AddGlobalTrigger(trigger, data.TriggerEntry);
            }
        }

        public TriggerExecutionGuard TriggerGuard { get; } = new TriggerExecutionGuard();

        public void ResetTriggerFrameGuards() => TriggerGuard.ResetTriggerFrameGuards();
        public void ResetTriggerGuards() => TriggerGuard.ResetTriggerGuards();
    }

}
