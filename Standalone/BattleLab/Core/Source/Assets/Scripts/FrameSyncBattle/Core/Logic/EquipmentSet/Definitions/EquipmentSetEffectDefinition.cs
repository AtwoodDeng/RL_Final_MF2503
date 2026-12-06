using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Hotfix
{
    public enum EquipmentSetTriggerType
    {
        Always,
        BasicAttackActionEnd,
        UltimateActionEnd,
        BasicAttackDamageSegmentAfter,
        DamageBeforeCalculate,
        GroupSkillActionEnd,
        OnKill,
        DotDamageBeforeCalculate,
        EffectiveDamageTaken,
        DamageAfterApply,
        ArmorGenerateBeforeApply,
        ArmorAppliedToOtherAlly,
        EffectiveHealToOtherAlly,
        DamageOrHealBeforeCalculate,
        DefenseScalingSkillActionEnd,
        BeneficialBuffAppliedToOtherAlly
    }

    public enum EquipmentSetConditionType
    {
        None,
        CurrentSkillIsGroupAttack,
        TargetHpBelowOrEqual,
        CooldownReady,
        SourceIsOwnerAppliedDot,
        TargetHasDistinctDotTypesAtLeast,
        TargetHasAnyNegativeStatus,
        TargetHasDistinctNegativeStatusesAtLeast,
        TargetHasStatus,
        TargetStatusStackAtLeast,
        IsCounterAttack,
        OwnerHpBelowOrEqual,
        OwnerHpCrossedFromAboveToBelowOrEqualAndAlive,
        EffectiveArmorGreaterThanZero,
        EffectiveHealGreaterThanZero,
        SourceUsesOwnerMaxHpScaling,
        OwnerHpAboveOrEqual,
        SourceUsesOwnerDefenseScaling,
        SkillContainsOwnerDefenseScaling,
        SourceIsOwnerSkill
    }

    public enum EquipmentSetTargetType
    {
        Owner,
        CurrentTarget,
        OtherAlly,
        AffectedAlly,
        HealedAlly
    }

    public enum EquipmentSetEffectType
    {
        AdaptiveAttackPercent,
        AttackSpeedPercent,
        CriticalRatePercent,
        RageRecoveryRatePercent,
        CriticalDamagePercent,
        AllDamagePercent,
        EffectHitPercent,
        MagicDamagePercent,
        PhysicalDefensePercent,
        MaxHpPercent,
        MagicDefensePercent,
        HealingBonusPercent,
        AdaptiveDamagePercent,
        BasicDirectDamagePercent,
        UltimateDirectDamagePercent,
        RageFlat,
        GroupSkillDirectDamagePercent,
        AttackPercent,
        DirectDamagePercent,
        DotDamagePercent,
        CounterDirectDamagePercent,
        NextCounterDirectDamagePercent,
        DamageTakenReductionPercent,
        RestoreMaxHpPercent,
        ArmorGeneratedPercent,
        OtherAllyDirectDamagePercent,
        OtherAllyAttackPercent,
        OwnerMaxHpScalingDamageAndHealPercent,
        OwnerDefenseScalingDirectDamagePercent,
        OtherAllyCriticalDamagePercent,
        NextBasicAttackDirectDamagePercent
    }

    public enum EquipmentSetRefreshRule
    {
        None,
        RefreshDuration,
        RefreshAllStacks
    }

    public enum EquipmentSetConsumeRule
    {
        None,
        NextCounterAction,
        NextBasicAttackAction
    }

    public enum EquipmentSetSourceFilter
    {
        Any,
        OwnerBasicAttack,
        OwnerUltimate,
        OwnerSkill,
        OwnerDirectDamage,
        OwnerKill,
        OwnerAppliedDot,
        OwnerMagicDirectDamage,
        OwnerCounterAttack,
        AnyEnemyDamage,
        AnyIncomingDamage,
        OwnerGeneratedArmor,
        OwnerSkillHeal,
        OwnerSkillMaxHpComponent,
        OwnerSkillDefenseComponent,
        OwnerSkillAppliedBeneficialBuff
    }

    public enum EquipmentSetStateScope
    {
        Owner,
        Action,
        Target,
        Battle,
        AffectedAlly
    }

    [Serializable]
    public sealed class EquipmentSetEffectDefinition
    {
        public long Id;
        public string EffectKey;
        public string SetID;
        public int PieceCount;
        public int NodeIndex;
        public EquipmentSetTriggerType TriggerType;
        public EquipmentSetConditionType ConditionType;
        public EquipmentSetTargetType TargetType;
        public EquipmentSetEffectType EffectType;
        public int PropertyID;
        public float Value;
        public float Value2;
        public float ConditionValue;
        public float ConditionValue2;
        public int ConditionCount;
        public float Duration;
        public int MaxStack;
        public float Cooldown;
        public EquipmentSetRefreshRule RefreshRule;
        public EquipmentSetConsumeRule ConsumeRule;
        public EquipmentSetSourceFilter SourceFilter;
        public EquipmentSetStateScope StateScope;
        public string StatusKey;
        public string EffectDesc;
        public static EquipmentSetEffectDefinition FromRow(DREquipmentSetEffect row)
        {
            if (row == null)
                throw new ArgumentNullException(nameof(row));
            return new EquipmentSetEffectDefinition
            {
                Id = row.Id,
                EffectKey = row.EffectKey,
                SetID = row.SetID,
                PieceCount = row.PieceCount,
                NodeIndex = row.NodeIndex,
                TriggerType = Parse<EquipmentSetTriggerType>(row.TriggerType, row, "TriggerType"),
                ConditionType = Parse<EquipmentSetConditionType>(row.ConditionType, row, "ConditionType"),
                TargetType = Parse<EquipmentSetTargetType>(row.TargetType, row, "TargetType"),
                EffectType = Parse<EquipmentSetEffectType>(row.EffectType, row, "EffectType"),
                PropertyID = row.PropertyID,
                Value = row.Value,
                Value2 = row.Value2,
                ConditionValue = row.ConditionValue,
                ConditionValue2 = row.ConditionValue2,
                ConditionCount = row.ConditionCount,
                Duration = row.Duration,
                MaxStack = row.MaxStack,
                Cooldown = row.Cooldown,
                RefreshRule = Parse<EquipmentSetRefreshRule>(row.RefreshRule, row, "RefreshRule"),
                ConsumeRule = Parse<EquipmentSetConsumeRule>(row.ConsumeRule, row, "ConsumeRule"),
                SourceFilter = Parse<EquipmentSetSourceFilter>(row.SourceFilter, row, "SourceFilter"),
                StateScope = Parse<EquipmentSetStateScope>(row.StateScope, row, "StateScope"),
                StatusKey = row.StatusKey,
                EffectDesc = row.EffectDesc,
            };
        }

        private static T Parse<T>(string value, DREquipmentSetEffect row, string field)
            where T : struct
        {
            if (string.IsNullOrEmpty(value) || !Enum.IsDefined(typeof(T), value))
                throw new ArgumentException($"[EQSET][ERROR] Table=EquipmentSetEffect Id={row.Id} EffectKey={row.EffectKey} Field={field} UnknownValue={value}");
            return (T)Enum.Parse(typeof(T), value, false);
        }

        // Supported V3.1 handler contracts. Reject legal enum combinations without a defined consumer.
        private static readonly HashSet<string> SupportedProtocols = new HashSet<string>(StringComparer.Ordinal)
        {
            "Always|None|Owner|AdaptiveAttackPercent|None|None|Any|Owner",
            "Always|None|Owner|AttackSpeedPercent|None|None|Any|Owner",
            "Always|None|Owner|CriticalRatePercent|None|None|Any|Owner",
            "Always|None|Owner|RageRecoveryRatePercent|None|None|Any|Owner",
            "Always|None|Owner|CriticalDamagePercent|None|None|Any|Owner",
            "Always|None|Owner|AllDamagePercent|None|None|Any|Owner",
            "Always|None|Owner|EffectHitPercent|None|None|Any|Owner",
            "Always|None|Owner|MagicDamagePercent|None|None|Any|Owner",
            "Always|None|Owner|PhysicalDefensePercent|None|None|Any|Owner",
            "Always|None|Owner|MaxHpPercent|None|None|Any|Owner",
            "Always|None|Owner|MagicDefensePercent|None|None|Any|Owner",
            "Always|None|Owner|HealingBonusPercent|None|None|Any|Owner",
            "Always|None|Owner|AdaptiveDamagePercent|None|None|Any|Owner",
            "Always|None|Owner|BasicDirectDamagePercent|None|None|Any|Owner",
            "BasicAttackActionEnd|None|Owner|AttackSpeedPercent|RefreshDuration|None|OwnerBasicAttack|Owner",
            "BasicAttackActionEnd|None|Owner|BasicDirectDamagePercent|RefreshAllStacks|None|OwnerBasicAttack|Owner",
            "UltimateActionEnd|None|Owner|CriticalDamagePercent|RefreshDuration|None|OwnerUltimate|Owner",
            "Always|None|Owner|UltimateDirectDamagePercent|None|None|Any|Owner",
            "UltimateActionEnd|None|Owner|RageFlat|None|None|OwnerUltimate|Owner",
            "BasicAttackDamageSegmentAfter|None|Owner|CriticalDamagePercent|RefreshAllStacks|None|OwnerBasicAttack|Owner",
            "DamageBeforeCalculate|CurrentSkillIsGroupAttack|CurrentTarget|GroupSkillDirectDamagePercent|None|None|OwnerSkill|Action",
            "GroupSkillActionEnd|None|Owner|AttackPercent|RefreshDuration|None|OwnerSkill|Owner",
            "DamageBeforeCalculate|TargetHpBelowOrEqual|CurrentTarget|DirectDamagePercent|None|None|OwnerDirectDamage|Target",
            "OnKill|CooldownReady|Owner|RageFlat|None|None|OwnerKill|Owner",
            "DotDamageBeforeCalculate|SourceIsOwnerAppliedDot|CurrentTarget|DotDamagePercent|None|None|OwnerAppliedDot|Target",
            "DotDamageBeforeCalculate|TargetHasDistinctDotTypesAtLeast|CurrentTarget|DotDamagePercent|None|None|OwnerAppliedDot|Target",
            "DamageBeforeCalculate|TargetHasAnyNegativeStatus|CurrentTarget|CriticalRatePercent|None|None|OwnerDirectDamage|Action",
            "DamageBeforeCalculate|TargetHasDistinctNegativeStatusesAtLeast|CurrentTarget|CriticalDamagePercent|None|None|OwnerDirectDamage|Action",
            "DamageBeforeCalculate|TargetHasStatus|CurrentTarget|MagicDamagePercent|None|None|OwnerMagicDirectDamage|Action",
            "DamageBeforeCalculate|TargetStatusStackAtLeast|CurrentTarget|MagicDamagePercent|None|None|OwnerMagicDirectDamage|Action",
            "DamageBeforeCalculate|IsCounterAttack|CurrentTarget|CounterDirectDamagePercent|None|None|OwnerCounterAttack|Action",
            "EffectiveDamageTaken|None|Owner|NextCounterDirectDamagePercent|RefreshDuration|NextCounterAction|AnyEnemyDamage|Owner",
            "DamageBeforeCalculate|OwnerHpBelowOrEqual|Owner|DamageTakenReductionPercent|None|None|AnyIncomingDamage|Owner",
            "DamageAfterApply|OwnerHpCrossedFromAboveToBelowOrEqualAndAlive|Owner|RestoreMaxHpPercent|None|None|AnyIncomingDamage|Battle",
            "ArmorGenerateBeforeApply|None|OtherAlly|ArmorGeneratedPercent|None|None|OwnerGeneratedArmor|AffectedAlly",
            "ArmorAppliedToOtherAlly|EffectiveArmorGreaterThanZero|AffectedAlly|OtherAllyDirectDamagePercent|RefreshDuration|None|OwnerGeneratedArmor|AffectedAlly",
            "EffectiveHealToOtherAlly|EffectiveHealGreaterThanZero|HealedAlly|OtherAllyAttackPercent|RefreshDuration|None|OwnerSkillHeal|AffectedAlly",
            "DamageOrHealBeforeCalculate|SourceUsesOwnerMaxHpScaling|Owner|OwnerMaxHpScalingDamageAndHealPercent|None|None|OwnerSkillMaxHpComponent|Action",
            "DamageOrHealBeforeCalculate|OwnerHpAboveOrEqual|Owner|OwnerMaxHpScalingDamageAndHealPercent|None|None|OwnerSkillMaxHpComponent|Action",
            "DamageBeforeCalculate|SourceUsesOwnerDefenseScaling|CurrentTarget|OwnerDefenseScalingDirectDamagePercent|None|None|OwnerSkillDefenseComponent|Action",
            "DefenseScalingSkillActionEnd|SkillContainsOwnerDefenseScaling|Owner|DamageTakenReductionPercent|RefreshDuration|None|OwnerSkill|Owner",
            "BeneficialBuffAppliedToOtherAlly|SourceIsOwnerSkill|AffectedAlly|OtherAllyCriticalDamagePercent|RefreshDuration|None|OwnerSkillAppliedBeneficialBuff|AffectedAlly",
            "UltimateActionEnd|None|Owner|NextBasicAttackDirectDamagePercent|RefreshDuration|NextBasicAttackAction|OwnerUltimate|Owner",
        };
        private static string Protocol(EquipmentSetEffectDefinition n)
        {
            return string.Join("|", new[] { n.TriggerType.ToString(), n.ConditionType.ToString(), n.TargetType.ToString(), n.EffectType.ToString(), n.RefreshRule.ToString(), n.ConsumeRule.ToString(), n.SourceFilter.ToString(), n.StateScope.ToString() });
        }

        public static EquipmentSetEffectDefinition[] ValidateAll(IEnumerable<DREquipmentSetEffect> rows, IEnumerable<string> setIds)
        {
            if (rows == null || setIds == null)
                throw new ArgumentNullException();
            var errors = new List<string>();
            var result = new List<EquipmentSetEffectDefinition>();
            var sets = new HashSet<string>(setIds, StringComparer.Ordinal);
            var ids = new HashSet<long>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var identities = new HashSet<string>();
            foreach (var row in rows)
            {
                try
                {
                    var n = FromRow(row);
                    Action<string, string> error = (field, reason) => errors.Add($"[EQSET][ERROR] Table=EquipmentSetEffect Id={n.Id} EffectKey={n.EffectKey} Field={field} {reason}");
                    if (!SupportedProtocols.Contains(Protocol(n)))
                        error("Protocol", "UnsupportedCombination=" + Protocol(n));
                    if (n.Id <= 0 || !ids.Add(n.Id))
                        error("Id", "DuplicateOrNonpositive");
                    if (string.IsNullOrWhiteSpace(n.EffectKey) || !keys.Add(n.EffectKey))
                        error("EffectKey", "EmptyOrDuplicate");
                    if (string.IsNullOrEmpty(n.SetID) || !sets.Contains(n.SetID))
                        error("SetID", "MissingEquipmentSet");
                    if (n.PieceCount != 2 && n.PieceCount != 4)
                        error("PieceCount", "Expected2Or4");
                    if (n.NodeIndex <= 0 || !identities.Add(n.SetID + "/" + n.PieceCount + "/" + n.NodeIndex))
                        error("NodeIndex", "DuplicateOrNonpositive");
                    if (n.PropertyID != 0 && !new[]
                    {
                        1,
                        2,
                        3,
                        4,
                        6,
                        7,
                        8,
                        9,
                        10,
                        11,
                        12,
                        13,
                        14,
                        15,
                        16,
                        17,
                        19,
                        20,
                        21,
                        22,
                        23,
                        24,
                        25,
                        27
                    }.Contains(n.PropertyID))
                        error("PropertyID", "UnknownProperty");
                    if (n.ConditionCount < 0 || n.MaxStack < 0)
                        error("MaxStack/ConditionCount", "Negative");
                    var numeric = new Dictionary<string, float>
                    {
                        {
                            "Value",
                            n.Value
                        },
                        {
                            "Value2",
                            n.Value2
                        },
                        {
                            "ConditionValue",
                            n.ConditionValue
                        },
                        {
                            "ConditionValue2",
                            n.ConditionValue2
                        },
                        {
                            "Duration",
                            n.Duration
                        },
                        {
                            "Cooldown",
                            n.Cooldown
                        }
                    };
                    foreach (var v in numeric)
                        if (float.IsNaN(v.Value) || float.IsInfinity(v.Value) || v.Value < 0)
                            error(v.Key, "NonfiniteOrNegative");
                    if ((n.ConditionType == EquipmentSetConditionType.TargetHasStatus || n.ConditionType == EquipmentSetConditionType.TargetStatusStackAtLeast) && string.IsNullOrWhiteSpace(n.StatusKey))
                        error("StatusKey", "Required");
                    if ((n.ConditionType == EquipmentSetConditionType.TargetStatusStackAtLeast || n.ConditionType == EquipmentSetConditionType.TargetHasDistinctDotTypesAtLeast || n.ConditionType == EquipmentSetConditionType.TargetHasDistinctNegativeStatusesAtLeast) && n.ConditionCount <= 0)
                        error("ConditionCount", "MustBePositive");
                    if (n.RefreshRule == EquipmentSetRefreshRule.RefreshAllStacks && (n.MaxStack <= 0 || n.Duration <= 0))
                        error("MaxStack/Duration", "StackingRequiresPositiveValues");
                    if (n.ConsumeRule != EquipmentSetConsumeRule.None && n.Duration <= 0)
                        error("Duration", "ConsumableRequiresExpiry");
                    if ((n.ConditionType.ToString().Contains("HpBelow") || n.ConditionType.ToString().Contains("HpAbove") || n.ConditionType == EquipmentSetConditionType.OwnerHpCrossedFromAboveToBelowOrEqualAndAlive) && n.ConditionValue > 100)
                        error("ConditionValue", "HpPercentageAbove100");
                    result.Add(n);
                }
                catch (ArgumentException e)
                {
                    errors.Add(e.Message);
                }
            }

            foreach (var set in sets)
                foreach (var tier in new[]
                {
                    2,
                    4
                }

                )
                    if (!result.Any(n => n.SetID == set && n.PieceCount == tier))
                        errors.Add($"[EQSET][ERROR] Table=EquipmentSetEffect Id=0 EffectKey= Field=PieceCount SetID={set} MissingTier={tier}");
            if (errors.Count != 0)
                throw new ArgumentException(string.Join("\n", errors));
            return result.OrderBy(n => n.SetID, StringComparer.Ordinal).ThenBy(n => n.PieceCount).ThenBy(n => n.NodeIndex).ToArray();
        }
    }
}
