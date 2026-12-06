using System;
using System.Collections.Generic;
using System.Linq;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>Per-unit deterministic equipment state. Seconds advance only with battle ticks.</summary>
    public sealed class EquipmentSetRuntime
    {
        public static bool TraceEnabled;
        private readonly FsBattleLogic battle;
        private readonly FsUnitLogic owner;
        private readonly EquipmentSetEffectDefinition[] nodes;
        private readonly List<State> states = new List<State>();
        private readonly List<State> borrowed = new List<State>();
        private readonly HashSet<string> once = new HashSet<string>();
        private readonly HashSet<long> completed = new HashSet<long>();
        private double time;
        private bool disabled;
        private readonly List<State> propertyStates = new List<State>();
        private readonly Dictionary<string, int> propertyTotals = new Dictionary<string, int>();
        private sealed class State
        {
            public EquipmentSetEffectDefinition Node;
            public FsUnitLogic Target;
            public int Stacks;
            public double Expiry, Cooldown;
            public FsUnitPropertyType Property;
            public NumericOperation Op;
            public int Applied;
            public long ActionId;
        }

        public EquipmentSetRuntime(FsBattleLogic battle, FsUnitLogic owner, IEnumerable<EquipmentSetEffectDefinition> definitions)
        {
            this.battle = battle;
            this.owner = owner;
            nodes = (definitions ?? Enumerable.Empty<EquipmentSetEffectDefinition>()).OrderBy(n => n.SetID, StringComparer.Ordinal).ThenBy(n => n.PieceCount).ThenBy(n => n.NodeIndex).ToArray();
            bool full = owner.HpCurrent == owner.HpMax;
            foreach (var n in nodes)
                if (n.TriggerType == EquipmentSetTriggerType.Always)
                    Activate(n, owner);
            if (full)
                owner.HpCurrent = owner.HpMax;
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        private void Log(string type, string message)
        {
            if (TraceEnabled)
                UnityEngine.Debug.Log($"[EQSET][{type}] HeroID={owner.HeroId} UnitID={owner.Id} BattleFrame={battle.FrameIndex} {message}");
        }

        public void Tick(float delta)
        {
            if (disabled)
                return;
            time += delta;
            foreach (var s in states)
                if (s.Stacks > 0 && ((s.Expiry > 0 && time >= s.Expiry) || s.Target.IsDead))
                {
                    Log("EXPIRE", s.Node.EffectKey);
                    Remove(s);
                }
        }

        private void Remove(State s)
        {
            s.Applied = 0;
            PropertyHost(s)?.Reconcile(s);
            s.Applied = 0;
            s.Stacks = 0;
            s.ActionId = 0;
            Log("REMOVE", s.Node.EffectKey);
            Log("STACK", s.Node.EffectKey + " stacks=0");
        }

        public void Clear()
        {
            disabled = true;
            foreach (var s in states)
                Remove(s);
            foreach (var s in propertyStates)
                s.Applied = 0;
            if (propertyStates.Count > 0)
                Reconcile(propertyStates[0]);
            borrowed.Clear();
            // The once ledger survives death; immutable in-flight action snapshots live on the action.
            if (owner.HpCurrent > owner.HpMax) owner.HpCurrent = owner.HpMax;
        }

        /// <summary>
        /// 波次胜利复活时重新启用套装效果：与 Clear() 互为逆操作。
        /// 重新激活 Always 常驻节点并恢复属性节点（Reconcile 按 propertyTotals 差量回写）；
        /// once 台账（BattleScope 一次性效果）按死亡即消耗的设计保留，不重置；
        /// 非常驻触发型节点由后续战斗事件自然 Dispatch 重挂。
        /// 必须在复活血量计算之前调用，保证 15% 基数包含套装 MaxHp% 加成。
        /// </summary>
        public void ReEnable()
        {
            if (!disabled) return;
            disabled = false;
            foreach (var s in states)
                s.Stacks = 0;
            foreach (var n in nodes)
                if (n.TriggerType == EquipmentSetTriggerType.Always)
                    Activate(n, owner);
        }

        public string GetDebugSummary()
        {
            return string.Join("\n", states.Select(s => $"{s.Node.EffectKey} Target={s.Target.Id} Stacks={s.Stacks} Remaining={Math.Max(0, s.Expiry - time)} CD={Math.Max(0, s.Cooldown - time)} Once={once.Contains(s.Node.EffectKey)} Consumed={s.Stacks == 0} ActionId={s.ActionId}"));
        }

        private static int P(float points)
        {
            return (int)Math.Round(points * 10f, MidpointRounding.AwayFromZero);
        }

        private static bool IsProperty(EquipmentSetEffectDefinition n)
        {
            switch (n.EffectType.ToString())
            {
                case "AdaptiveAttackPercent":
                case "AttackSpeedPercent":
                case "CriticalRatePercent":
                case "RageRecoveryRatePercent":
                case "CriticalDamagePercent":
                case "AllDamagePercent":
                case "EffectHitPercent":
                case "MagicDamagePercent":
                case "PhysicalDefensePercent":
                case "MagicDefensePercent":
                case "MaxHpPercent":
                case "HealingBonusPercent":
                case "AdaptiveDamagePercent":
                case "AttackPercent":
                case "OtherAllyAttackPercent":
                case "OtherAllyCriticalDamagePercent":
                    return true;
                default:
                    return false;
            }
        }

        private EquipmentSetRuntime PropertyHost(State s)
        {
            return s.Target == owner ? this : s.Target.EquipmentSets;
        }

        private void Reconcile(State changed)
        {
            if (!propertyStates.Contains(changed))
                propertyStates.Add(changed);
            foreach (var group in propertyStates.GroupBy(s => s.Property + "/" + s.Op))
            {
                var sample = group.First();
                int total = group.GroupBy(s => s.Node.EffectKey).Sum(g => g.Max(s => s.Applied));
                propertyTotals.TryGetValue(group.Key, out int previous);
                if (total != previous)
                {
                    int before = owner.Property.Get(sample.Property);
                    owner.Property.Modify(sample.Property, sample.Op, FsPropertyLevel.Lv1, total - previous);
                    Log("PROPERTY", $"Property={sample.Property} Before={before} After={owner.Property.Get(sample.Property)}");
                }

                propertyTotals[group.Key] = total;
            }
        }

        private State Find(EquipmentSetEffectDefinition n, FsUnitLogic target)
        {
            return states.Find(s => s.Node == n && s.Target == target);
        }

        private static bool UsesPhysicalAttack(FsUnitLogic unit)
        {
            if (unit.Data?.EquipmentAttackTypeCaptured == true)
                return unit.Data.EquipmentIsPhysicalAttack;
            // Override/editor units have no player inventory snapshot.
            return unit.Property.Get(FsUnitPropertyType.Attack) >= unit.Property.Get(FsUnitPropertyType.MagicAttack);
        }

        private void Activate(EquipmentSetEffectDefinition n, FsUnitLogic target)
        {
            if (disabled || target == null || target.IsDead)
                return;
            var s = Find(n, target);
            if (s == null)
            {
                s = new State
                {
                    Node = n,
                    Target = target
                };
                states.Add(s);
                if (n.EffectType == EquipmentSetEffectType.OtherAllyDirectDamagePercent && target.EquipmentSets != null)
                    target.EquipmentSets.borrowed.Add(s);
            }

            if (time < s.Cooldown)
                return;
            int count = n.RefreshRule == EquipmentSetRefreshRule.RefreshAllStacks ? Math.Min(Math.Max(1, n.MaxStack), s.Stacks + 1) : 1;
            s.Stacks = count;
            // A grant triggered during an in-flight action belongs to the following action.
            // The current action already owns its immutable captured bonus.
            if (n.ConsumeRule != EquipmentSetConsumeRule.None) s.ActionId = 0;
            s.Expiry = n.Duration > 0 ? time + n.Duration : 0;
            s.Cooldown = time + n.Cooldown;
            s.Applied = 0;
            if (IsProperty(n))
            {
                bool pct = false;
                var prop = FsUnitPropertyType.None;
                switch (n.EffectType.ToString())
                {
                    case "AdaptiveAttackPercent":
                        prop = UsesPhysicalAttack(owner) ? FsUnitPropertyType.Attack : FsUnitPropertyType.MagicAttack;
                        pct = true;
                        break;
                    case "AttackPercent":
                    case "OtherAllyAttackPercent":
                        prop = UsesPhysicalAttack(target) ? FsUnitPropertyType.Attack : FsUnitPropertyType.MagicAttack;
                        pct = true;
                        break;
                    case "PhysicalDefensePercent":
                        prop = FsUnitPropertyType.Defend;
                        pct = true;
                        break;
                    case "MagicDefensePercent":
                        prop = FsUnitPropertyType.MagicDefend;
                        pct = true;
                        break;
                    case "MaxHpPercent":
                        prop = FsUnitPropertyType.HpMax;
                        pct = true;
                        break;
                    case "AttackSpeedPercent":
                        prop = FsUnitPropertyType.AttackSpdPct;
                        break;
                    case "CriticalRatePercent":
                        prop = FsUnitPropertyType.CriticalPct;
                        break;
                    case "CriticalDamagePercent":
                    case "OtherAllyCriticalDamagePercent":
                        prop = FsUnitPropertyType.CriticalBonusPct;
                        break;
                    case "RageRecoveryRatePercent":
                        prop = FsUnitPropertyType.MpRecoverRate;
                        break;
                    case "AllDamagePercent":
                        prop = FsUnitPropertyType.AllDmgPct;
                        break;
                    case "EffectHitPercent":
                        prop = FsUnitPropertyType.EffectAccuratePct;
                        break;
                    case "MagicDamagePercent":
                        prop = FsUnitPropertyType.MagicDmgPct;
                        break;
                    case "HealingBonusPercent":
                        prop = FsUnitPropertyType.CauseHealPct;
                        break;
                    case "AdaptiveDamagePercent":
                        prop = UsesPhysicalAttack(owner) ? FsUnitPropertyType.PhysicsDmgPct : FsUnitPropertyType.MagicDmgPct;
                        break;
                }

                s.Property = prop;
                s.Op = pct ? NumericOperation.Pct : NumericOperation.Add;
                s.Applied = P(n.Value) * count;

                int eqsetPropertyBefore = target.Property.Get(prop);
                PropertyHost(s)?.Reconcile(s);
                int eqsetPropertyAfter = target.Property.Get(prop);

                #if UNITY_EDITOR
                if (n.SetID == "S01" && n.PieceCount == 2 && n.EffectType == EquipmentSetEffectType.AdaptiveAttackPercent)
                {
                    UnityEngine.Debug.Log($"[EQSET][PROPERTY_AUDIT] HeroID={owner.HeroId} UnitID={target.Id} EffectKey={n.EffectKey} Property={prop} Operation={s.Op} ConfigPct={n.Value} AppliedRawPct={s.Applied} Before={eqsetPropertyBefore} After={eqsetPropertyAfter} ActualDelta={eqsetPropertyAfter - eqsetPropertyBefore} ExpectedRawPct={P(n.Value) * count} AuditStatus=OBSERVED");
                }
                #endif
            }

            Log(IsProperty(n) ? "EFFECT_APPLY" : "STACK", $"{n.EffectKey} {n.EffectType} Value={n.Value} AppliedProperty={s.Applied} Target={target.Id} Stacks={s.Stacks}");
        }

        public void BeginAction(EquipmentSetActionContext action)
        {
            if (disabled || action == null || action.Source != owner || action.EquipmentBonusesCaptured) return;
            var basicBonus = 0;
            var counterBonus = 0;
            foreach (var state in states)
            {
                if (state.Stacks <= 0 || state.ActionId != 0) continue;
                if (state.Node.ConsumeRule == EquipmentSetConsumeRule.NextBasicAttackAction && action.IsBasic)
                {
                    state.ActionId = action.ActionId;
                    basicBonus += P(state.Node.Value) * state.Stacks;
                }
                if (state.Node.ConsumeRule == EquipmentSetConsumeRule.NextCounterAction && action.IsCounter)
                {
                    state.ActionId = action.ActionId;
                    counterBonus += P(state.Node.Value) * state.Stacks;
                }
            }
            action.CaptureEquipmentBonuses(basicBonus, counterBonus);
        }
        public void EndAction(EquipmentSetActionContext action)
        {
            if (disabled || !completed.Add(action.ActionId))
                return;
            foreach (var s in states)
                if (s.ActionId == action.ActionId)
                    Remove(s);
            if (action.IsBasic)
                Dispatch("BasicAttackActionEnd", null, owner, action);
            if (action.IsUltimate)
                Dispatch("UltimateActionEnd", null, owner, action);
            if (action.IsGroup)
                Dispatch("GroupSkillActionEnd", null, owner, action);
            if (action.ContainsDefenseScaling)
                Dispatch("DefenseScalingSkillActionEnd", null, owner, action);
        }

        private bool Direct(FsDamageInfo i)
        {
            return !i.IsHeal() && !i.HasTags(FsDamageInfoTag.IsDotDamage);
        }

        private bool Other(FsUnitLogic t)
        {
            return t != null && t != owner && t.TeamID == owner.TeamID;
        }

        private int StatusStacks(FsUnitLogic target, string key)
        {
            int count = 0;
            if (target?.BuffHandler == null || string.IsNullOrEmpty(key))
                return 0;
            var data = battle.DataService.GetBuffData(key);
            if (data == null)
            {
                FsDebug.LogError("[EQSET][ERROR] Table=EquipmentSetEffect StatusKey=" + key + " missing buff");
                return 0;
            }

            target.BuffHandler.ForEachBuff(b =>
            {
                var bd = battle.DataService.GetBuffData(b.Id);
                if (b.Count > 0 && (b.Id == key || (!string.IsNullOrEmpty(data.UniqueId) && bd?.UniqueId == data.UniqueId)))
                    count += b.Count;
            });
            return count;
        }

        private int DotKinds(FsUnitLogic target)
        {
            var kinds = new HashSet<string>();
            target?.BuffHandler?.ForEachBuff(b =>
            {
                var d = battle.DataService.GetBuffData(b.Id) as P10BuffData;
                if (d != null && b.Count > 0 && (d.TemplateKey == "tmpl_buff_dot" || (d is P10BuffDataDMG dmg && (dmg.P10DamageProp.Tags & FsDamageInfoTag.IsDotDamage) != 0)))
                    kinds.Add(FsBuffEffectKind.GetKind(b.Id));
            });
            return kinds.Count;
        }

        private int ReadStatus(FsUnitLogic target, string key, Dictionary<string, int> snapshot)
        {
            if (snapshot == null)
                return StatusStacks(target, key);
            if (!snapshot.TryGetValue(key, out var count))
            {
                count = StatusStacks(target, key);
                snapshot.Add(key, count);
            }

            return count;
        }

        private bool Condition(EquipmentSetEffectDefinition n, FsDamageInfo i, FsUnitLogic t, EquipmentSetActionContext a = null, int hpBefore = -1, Dictionary<string, int> statusSnapshot = null)
        {
            switch (n.ConditionType.ToString())
            {
                case "None":
                case "CooldownReady":
                case "EffectiveArmorGreaterThanZero":
                case "EffectiveHealGreaterThanZero":
                    return true;
                case "CurrentSkillIsGroupAttack":
                    return a != null && a.IsGroup;
                case "IsCounterAttack":
                    return a != null && a.IsCounter;
                case "TargetHpBelowOrEqual":
                    return t != null && (long)t.HpCurrent * 100 <= t.HpMax * n.ConditionValue;
                case "OwnerHpBelowOrEqual":
                    return (long)owner.HpCurrent * 100 <= owner.HpMax * n.ConditionValue;
                case "OwnerHpAboveOrEqual":
                    return (long)owner.HpCurrent * 100 >= owner.HpMax * n.ConditionValue;
                case "OwnerHpCrossedFromAboveToBelowOrEqualAndAlive":
                    return owner.HpCurrent > 0 && hpBefore * 100L > owner.HpMax * n.ConditionValue && owner.HpCurrent * 100L <= owner.HpMax * n.ConditionValue;
                case "SourceIsOwnerAppliedDot":
                    return i?.Source == owner && i.HasTags(FsDamageInfoTag.IsDotDamage);
                case "TargetHasDistinctDotTypesAtLeast":
                    return DotKinds(t) >= n.ConditionCount;
                case "TargetHasAnyNegativeStatus":
                    return t != null && t.GetBadEffectKindCount(battle) > 0;
                case "TargetHasDistinctNegativeStatusesAtLeast":
                    return t != null && t.GetBadEffectKindCount(battle) >= n.ConditionCount;
                case "TargetHasStatus":
                    return ReadStatus(t, n.StatusKey, statusSnapshot) > 0;
                case "TargetStatusStackAtLeast":
                    return ReadStatus(t, n.StatusKey, statusSnapshot) >= n.ConditionCount;
                case "SourceUsesOwnerMaxHpScaling":
                    return i?.Source == owner && i.DamageBasePropType == P10PropType.SelfHpMax;
                case "SourceUsesOwnerDefenseScaling":
                    return i?.Source == owner && (i.DamageBasePropType == P10PropType.SelfDef || i.DamageBasePropType == P10PropType.SelfMagicDef);
                case "SkillContainsOwnerDefenseScaling":
                    return a != null && a.ContainsDefenseScaling;
                case "SourceIsOwnerSkill":
                    return (i?.Source == owner && i.Skill != null) || (i == null && t != null && Other(t));
                default:
                    FsDebug.LogError($"[EQSET][ERROR] Table=EquipmentSetEffect Id={n.Id} EffectKey={n.EffectKey} Field=ConditionType Unsupported");
                    return false;
            }
        }

        private bool Source(EquipmentSetEffectDefinition n, FsDamageInfo i, EquipmentSetActionContext a)
        {
            switch (n.SourceFilter.ToString())
            {
                case "Any":
                    return true;
                case "AnyIncomingDamage":
                    return i?.Target == owner;
                case "AnyEnemyDamage":
                    return i?.Target == owner && i.Source != null && i.Source.TeamID != owner.TeamID;
                case "OwnerBasicAttack":
                    return i?.Source == owner && a != null && a.IsBasic;
                case "OwnerUltimate":
                    return i?.Source == owner && a != null && a.IsUltimate;
                case "OwnerCounterAttack":
                    return i?.Source == owner && a != null && a.IsCounter;
                case "OwnerAppliedDot":
                    return i?.Source == owner && i.HasTags(FsDamageInfoTag.IsDotDamage);
                case "OwnerMagicDirectDamage":
                    return i?.Source == owner && Direct(i) && i.DamageType == FsDamageType.Magic;
                case "OwnerDirectDamage":
                    return i?.Source == owner && Direct(i);
                case "OwnerSkill":
                case "OwnerSkillMaxHpComponent":
                case "OwnerSkillDefenseComponent":
                    return i?.Source == owner && i.Skill != null;
                default:
                    return false;
            }
        }

        public void ModifyDamage(FsDamageInfo i)
        {
            var action = i.EquipmentAction;
            if (action?.Source == owner && i.Source == owner && Direct(i) && !owner.IsRemoved
                && battle.PlayState != FsBattlePlayState.End && (!disabled || owner.IsDead))
            {
                if (action.IsBasic) i.ExtraAllDmgPct += action.BasicDirectDamageBonus;
                if (action.IsCounter) i.ExtraAllDmgPct += action.CounterDirectDamageBonus;
            }
            if (disabled)
                return;
            var statusSnapshot = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var n in nodes)
            {
                if (n.TriggerType != EquipmentSetTriggerType.DamageBeforeCalculate && n.TriggerType != EquipmentSetTriggerType.DotDamageBeforeCalculate && n.TriggerType != EquipmentSetTriggerType.DamageOrHealBeforeCalculate)
                    continue;
                if (n.TriggerType == EquipmentSetTriggerType.DotDamageBeforeCalculate && !i.HasTags(FsDamageInfoTag.IsDotDamage))
                    continue;
                if (Source(n, i, i.EquipmentAction) && Condition(n, i, i.Target, i.EquipmentAction, statusSnapshot: statusSnapshot))
                    Modify(n, i, 1);
            }
            if (Direct(i))
                foreach (var group in borrowed.Where(s => s.Stacks > 0).GroupBy(s => s.Node.EffectKey))
                    i.ExtraAllDmgPct += group.Max(s => P(s.Node.Value) * s.Stacks);
            foreach (var s in states)
                if (s.Stacks > 0 && !IsProperty(s.Node) && s.Node.ConsumeRule == EquipmentSetConsumeRule.None && s.Node.EffectType != EquipmentSetEffectType.OtherAllyDirectDamagePercent)
                    Modify(s.Node, i, s.Stacks);
        }

        private void Modify(EquipmentSetEffectDefinition n, FsDamageInfo i, int stacks)
        {
            Log("DAMAGE", $"EffectKey={n.EffectKey} EffectType={n.EffectType} Value={n.Value} Stacks={stacks} ActionID={i.EquipmentAction?.ActionId} TargetID={i.Target?.Id}");
            int v = P(n.Value) * stacks;
            int eqsetDamageBonusBefore = i.ExtraAllDmgPct;
            var a = i.EquipmentAction;
            bool direct = Direct(i);
            switch (n.EffectType.ToString())
            {
                case "BasicDirectDamagePercent":
                case "NextBasicAttackDirectDamagePercent":
                    if (direct && a != null && a.IsBasic)
                        i.ExtraAllDmgPct += v;
                    break;
                case "UltimateDirectDamagePercent":
                    if (direct && a != null && a.IsUltimate)
                        i.ExtraAllDmgPct += v;
                    break;
                case "GroupSkillDirectDamagePercent":
                    if (direct && a != null && a.IsGroup)
                        i.ExtraAllDmgPct += v;
                    break;
                case "DirectDamagePercent":
                    if (direct)
                        i.ExtraAllDmgPct += v;
                    break;
                case "MagicDamagePercent":
                    if (direct && i.DamageType == FsDamageType.Magic)
                        i.ExtraMagicDmgPct += v;
                    break;
                case "DotDamagePercent":
                    if (i.HasTags(FsDamageInfoTag.IsDotDamage))
                        i.ExtraAllDmgPct += v;
                    break;
                case "CounterDirectDamagePercent":
                case "NextCounterDirectDamagePercent":
                    if (direct && a != null && a.IsCounter)
                        i.ExtraAllDmgPct += v;
                    break;
                case "CriticalRatePercent":
                    if (direct)
                        i.ExtraCriticalPct += v;
                    break;
                case "CriticalDamagePercent":
                    if (direct)
                        i.ExtraCriticalBonus += v;
                    break;
                case "OwnerMaxHpScalingDamageAndHealPercent":
                    if (i.DamageBasePropType == P10PropType.SelfHpMax)
                        i.ExtraDamageBase += v;
                    break;
                case "OwnerDefenseScalingDirectDamagePercent":
                    if (direct && (i.DamageBasePropType == P10PropType.SelfDef || i.DamageBasePropType == P10PropType.SelfMagicDef))
                        i.ExtraDamageBase += v;
                    break;
            }
            if (n.SetID == "S01" && n.PieceCount == 4 && n.NodeIndex == 1 && direct && a != null && a.IsBasic)
            {
                int actualDelta = i.ExtraAllDmgPct - eqsetDamageBonusBefore;
                int expectedDelta = P(n.Value) * stacks;
                Log("DAMAGE_AUDIT", $"Phase=ModifierApplied EffectKey={n.EffectKey} ActionID={a.ActionId} TargetID={i.Target?.Id} DamageBonusBefore={eqsetDamageBonusBefore} DamageBonusAfter={i.ExtraAllDmgPct} ActualRawPct={actualDelta} ExpectedRawPct={expectedDelta} ConfigPct={n.Value} Result={(actualDelta == expectedDelta ? "PASS" : "FAIL")}");
            }
        }

        public void ModifyIncomingDamage(FsDamageInfo i)
        {
            if (disabled || i.IsHeal())
                return;
            foreach (var n in nodes)
                if (n.TriggerType == EquipmentSetTriggerType.DamageBeforeCalculate && n.EffectType == EquipmentSetEffectType.DamageTakenReductionPercent && Source(n, i, i.EquipmentAction) && Condition(n, i, owner, i.EquipmentAction))
                    i.ExtraAllDefPct += P(n.Value);
            foreach (var s in states)
                if (s.Stacks > 0 && s.Node.EffectType == EquipmentSetEffectType.DamageTakenReductionPercent)
                    i.ExtraAllDefPct += P(s.Node.Value) * s.Stacks; 
        }

        private void Dispatch(string trigger, FsDamageInfo i, FsUnitLogic target, EquipmentSetActionContext action = null, int hpBefore = -1)
        {
            if (disabled)
                return;
            foreach (var n in nodes)
            {
                if (n.SourceFilter == EquipmentSetSourceFilter.AnyEnemyDamage && (i?.Source == null || i.Source.TeamID == owner.TeamID))
                    continue;
                if (n.TriggerType.ToString() != trigger || !Condition(n, i, target, action, hpBefore))
                    continue;
                if (n.StateScope == EquipmentSetStateScope.Battle && once.Contains(n.EffectKey))
                    continue;
                var t = n.TargetType == EquipmentSetTargetType.Owner ? owner : target;
                var s = Find(n, t);
                if (s != null && time < s.Cooldown)
                    continue;
                Log("TRIGGER", $"EffectKey={n.EffectKey} TriggerType={trigger} ActionID={action?.ActionId} TargetID={t?.Id}");
                if (n.EffectType == EquipmentSetEffectType.RageFlat)
                {
                    var before = owner.MpCurrent;
                    owner.MpCurrent = Math.Min(owner.MpMax, owner.MpCurrent + (int)n.Value);
                    Activate(n, owner);
                    Log("EFFECT_APPLY", $"EffectKey={n.EffectKey} TargetID={owner.Id} RageBefore={before} RageAfter={owner.MpCurrent}");
                }
                else if (n.EffectType == EquipmentSetEffectType.RestoreMaxHpPercent)
                {
                    var before = owner.HpCurrent;
                    owner.HpCurrent += (int)(owner.HpMax * n.Value / 100f);
                    battle.DamageStatistics.RecordHealing(owner, owner, before);
                    Activate(n, owner);
                    Log("EFFECT_APPLY", $"EffectKey={n.EffectKey} TargetID={owner.Id} HpBefore={before} HpAfter={owner.HpCurrent}");
                }
                else
                    Activate(n, t);
                if (n.StateScope == EquipmentSetStateScope.Battle)
                    once.Add(n.EffectKey);
            }
        }

        public void AfterDamage(FsDamageInfo i, int hpBefore, int armorBefore)
        {
            if (i.Source != owner || !Direct(i) || i.Target == null || hpBefore + armorBefore <= i.Target.HpCurrent + i.Target.ArmorCurrent)
                return;
            Log("DAMAGE", $"TargetID={i.Target.Id} ActionID={i.EquipmentAction?.ActionId} HpBefore={hpBefore} HpAfter={i.Target.HpCurrent} ArmorBefore={armorBefore} ArmorAfter={i.Target.ArmorCurrent}");
            
            if (i.EquipmentAction != null && i.EquipmentAction.IsBasic && nodes.Any(n => n.SetID == "S01" && n.PieceCount == 4))
            {
                float finalDamageTotal = i.FinalDamageList?.Sum() ?? 0f;
                int actualHpLoss = hpBefore - i.Target.HpCurrent;
                int actualArmorLoss = armorBefore - i.Target.ArmorCurrent;
                Log("DAMAGE_AUDIT", $"Phase=FinalSettlement SetID=S01 ActionID={i.EquipmentAction.ActionId} TargetID={i.Target.Id} FinalDamageTotal={finalDamageTotal} HpBefore={hpBefore} HpAfter={i.Target.HpCurrent} ActualHpLoss={actualHpLoss} ArmorBefore={armorBefore} ArmorAfter={i.Target.ArmorCurrent} ActualArmorLoss={actualArmorLoss} Result=OBSERVED");
            }

            if (i.EquipmentAction != null && i.EquipmentAction.IsBasic)
            {
                int count = i.FinalDamageList?.Count(v => v > 0) ?? 0;
                for (int x = 0; x < count; x++)
                    Dispatch("BasicAttackDamageSegmentAfter", i, i.Target, i.EquipmentAction);
            }
        }

        /// <summary>
        /// A packet resolves all segments before ReceiveDamage applies them atomically.
        /// Preview only the earlier resolved positive segments for this packet's critical
        /// multiplier; commit actual property stacks in AfterDamage, never during calculation.
        /// </summary>
        public int GetSegmentCriticalBonus(FsDamageInfo info, int segmentIndex)
        {
            if (disabled || info.Source != owner || !Direct(info) || info.EquipmentAction?.IsBasic != true)
                return 0;
            var previousHits = 0;
            for (var index = 0; index < segmentIndex; index++)
                if (info.FinalDamageList[index] > 0 && !info.HasProcessTags(index, FsDamageInfoProcessTag.IsMiss))
                    previousHits++;
            var extra = 0;
            foreach (var node in nodes)
            {
                if (node.TriggerType != EquipmentSetTriggerType.BasicAttackDamageSegmentAfter || node.EffectType != EquipmentSetEffectType.CriticalDamagePercent || !Source(node, info, info.EquipmentAction) || !Condition(node, info, info.Target, info.EquipmentAction))
                    continue;
                var current = Find(node, owner)?.Stacks ?? 0;
                extra += P(node.Value) * (Math.Min(node.MaxStack, current + previousHits) - current);
            }

            return extra;
        }

        public void AfterDamageTaken(FsDamageInfo i, int hpBefore, int armorBefore)
        {
            if (i.IsHeal() || hpBefore + armorBefore <= owner.HpCurrent + owner.ArmorCurrent)
                return;
            Dispatch("EffectiveDamageTaken", i, owner, i.EquipmentAction, hpBefore);
            Dispatch("DamageAfterApply", i, owner, i.EquipmentAction, hpBefore);
        }

        public void OnKill(FsDamageInfo i)
        {
            if (i.Source == owner && i.Target != null && i.Target.TeamID != owner.TeamID)
                Dispatch("OnKill", i, owner, i.EquipmentAction);
        }

        public void ModifyArmor(FsArmorInfo i)
        {
            if (disabled || i.Source != owner || !Other(i.Target))
                return;
            foreach (var n in nodes)
                if (n.TriggerType == EquipmentSetTriggerType.ArmorGenerateBeforeApply && n.EffectType == EquipmentSetEffectType.ArmorGeneratedPercent)
                    i.ValueAdd += P(n.Value);
        }

        public void AfterArmor(FsArmorInfo i, int before)
        {
            if (i.Source == owner && Other(i.Target) && i.Target.ArmorCurrent > before)
                Dispatch("ArmorAppliedToOtherAlly", null, i.Target);
        }

        public void AfterHeal(FsDamageInfo i, int before)
        {
            if (i.Source == owner && i.Skill != null && Other(i.Target) && i.Target.HpCurrent > before)
                Dispatch("EffectiveHealToOtherAlly", i, i.Target);
        }

        public void AfterBuff(SkillBase skill, FsUnitLogic target, BuffData data)
        {
            if (skill != null && skill.Owner == owner && Other(target) && data.HasFlagTag(BuffFlagTags.IsGood))
                Dispatch("BeneficialBuffAppliedToOtherAlly", null, target);
        }
    }
}
