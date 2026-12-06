using System;
using System.Collections.Generic;
using System.Linq;
using FrameSyncBattle;

namespace P10Battle.Harness.Mechanisms
{
    // Audited against BOTH P10Ext.GetUnitParamDmg and GetUnitParamDefault.
    // This represents a future contextual read; it never samples battle state.
    public static class MechanismParameterBuilder
    {
        private static readonly Dictionary<FsBattleUnityParamType, (string unit, bool damageOnly)> General = CreateGeneral();
        private static Dictionary<FsBattleUnityParamType, (string unit, bool damageOnly)> CreateGeneral()
        {
        var result = new Dictionary<FsBattleUnityParamType, (string unit, bool damageOnly)>()
        {
            [FsBattleUnityParamType.Zero] = ("integer", false),
            [FsBattleUnityParamType.IfDmgCriticalAttack] = ("boolean", true),
            [FsBattleUnityParamType.DmgCriticalAttackCnt] = ("count", true),
            [FsBattleUnityParamType.TargetHealthGreater50] = ("boolean", false),
            [FsBattleUnityParamType.AtkSpdDifferenceBetweenSourceAndTarget] = ("per_mille", true),
            [FsBattleUnityParamType.BadEffectCount] = ("count", true),
            [FsBattleUnityParamType.GoodEffectCount] = ("count", true),
            // Misleading Core enum name: actual value is max HP divided by DuelHpScale.
            [FsBattleUnityParamType.TargetHealthPercent] = ("HP", true),
            [FsBattleUnityParamType.AffectCritRate] = ("per_mille", true),
            [FsBattleUnityParamType.IsFriend01] = ("boolean", true),
            [FsBattleUnityParamType.IsFriendPN] = ("signed_indicator", true),
            [FsBattleUnityParamType.IsEnemy01] = ("boolean", true),
            [FsBattleUnityParamType.IsEnemyPN] = ("signed_indicator", true),
            [FsBattleUnityParamType.CurrentDmgSegmentCount] = ("count", true),
            [FsBattleUnityParamType.SourceMagicIncPctGreaterThan40] = ("boolean", false),
            [FsBattleUnityParamType.SourceMagicIncPctGreaterThan80] = ("boolean", false),
            [FsBattleUnityParamType.SourceSkillDamagePctLessThan50] = ("boolean", true),
            [FsBattleUnityParamType.SourcePhysicsIncPctPer30] = ("count", true),
            [FsBattleUnityParamType.SourceHasArmor] = ("boolean", false),
            [FsBattleUnityParamType.SourceArmorLevel] = ("count", false),
            [FsBattleUnityParamType.SourceArmorCurrent] = ("armor", false),
            [FsBattleUnityParamType.TargetHasArmor] = ("boolean", false),
            [FsBattleUnityParamType.LogicDistanceBetweenSourceAndTarget] = ("grid_columns", true),
            [FsBattleUnityParamType.TeamMagicAttack] = ("attack", false),
            [FsBattleUnityParamType.TargetBadEffectCountGE3] = ("boolean", false),
            [FsBattleUnityParamType.SourceGroupAliveEnemyCountEQ1] = ("boolean", false),
            [FsBattleUnityParamType.BadEffectKindCount] = ("count", false),

            [FsBattleUnityParamType.SourceAttackSpeed] = ("per_mille", true),
            [FsBattleUnityParamType.DamageIsDot] = ("boolean", true),
            [FsBattleUnityParamType.ParentDamageTargetBadEffectLayerCount] = ("count", false),
            [FsBattleUnityParamType.SourceBadEffectCount] = ("count", true),
        };
            // Older frozen Core versions predate this parameter; never invent its numeric ID.
            if (Enum.TryParse<FsBattleUnityParamType>("TargetBadEffectKindCountGE2", out var optional))
                result[optional] = ("boolean", false);
            return result;
        }
        private static readonly string[] Reads = General.Keys.Select(x => x.ToString()).Concat(new[] {
            "BuffPresentFromSource", "BuffLayersFromSource", "BuffLayersFromSourceAtLeast", "ParentDamageTargetBuffLayersFromParentSource",
            "BuffUniqueLayersAnySource", "BuffUniqueLayersAnySourceAtLeast" }).OrderBy(x => x, StringComparer.Ordinal).ToArray();

        public static int Build(MechanismGraphBuilder b, FsBattleUnityParamType x, Func<string, string, string, int> resolve, string path)
        {
            if (!Enum.IsDefined(typeof(FsBattleUnityParamType), x)) throw new MechanismException("UnknownEnum", path, "Parameter " + x);
            int n = b.Node("ParameterRef", path);
            string op, unit, buff = null; bool onlyDamage;
            if (General.TryGetValue(x, out var spec))
            { op = x.ToString(); unit = spec.unit; onlyDamage = spec.damageOnly; }
            else
            {
                buff = FsBuffSingleCasterInfo.BleedingBuffKey;
                unit = "count"; onlyDamage = false;
                switch (x)
                {
                    case FsBattleUnityParamType.IfTargetBleed: op = "BuffPresentFromSource"; unit = "boolean"; break;
                    case FsBattleUnityParamType.TargetBleedCount: op = "BuffLayersFromSource"; break;
                    case FsBattleUnityParamType.TargetTrojanCount: op = "BuffLayersFromSource"; buff = FsBuffSingleCasterInfo.TrojanBuffKey; break;
                    case FsBattleUnityParamType.TargetLightingCount: op = "BuffLayersFromSource"; buff = FsBuffSingleCasterInfo.LightingBuffKey; onlyDamage = true; break;
                    case FsBattleUnityParamType.TargetBleedCountGE5: op = "BuffLayersFromSourceAtLeast"; unit = "boolean"; break;
                    case FsBattleUnityParamType.ParentDamageTargetBleedCount: op = "ParentDamageTargetBuffLayersFromParentSource"; break;
                    case FsBattleUnityParamType.TargetBleedCountAnySource: op = "BuffUniqueLayersAnySource"; break;
                    case FsBattleUnityParamType.TargetBleedCountAnySourceGE5: op = "BuffUniqueLayersAnySourceAtLeast"; unit = "boolean"; onlyDamage = true; break;
                    default: throw new MechanismException("ParameterSemanticsPending", path, "Unregistered context read " + x);
                }
                if (resolve == null) throw new MechanismException("DanglingReference", path, "Parameter requires Buff resolver");
                b.Edge(n, resolve("buff", buff, path), "parameterBuff");
            }
            b.Category(n, "parameterRead", op, Reads, "P10Ext.GetUnitParamDmg/GetUnitParamDefault");
            b.Category(n, "parameterOutputUnit", unit, new[] { "integer", "boolean", "count", "per_mille", "HP", "signed_indicator", "armor", "grid_columns", "attack" }, "P10Ext.GetUnitParam return units");
            b.Number(n, "zeroOutsideDamage", onlyDamage ? 1 : 0, "P10Ext.GetUnitParamDefault", "boolean", "identity");
            if (x == FsBattleUnityParamType.TargetHealthGreater50) Bound("threshold", .5, "ratio");
            if (x == FsBattleUnityParamType.SourceMagicIncPctGreaterThan40 || x == FsBattleUnityParamType.SourceMagicIncPctGreaterThan80)
            {
                Bound("threshold", x == FsBattleUnityParamType.SourceMagicIncPctGreaterThan40 ? 400 : 800, "per_mille");
                Bound("includeDamageExtras", 1, "boolean");
            }
            if (x == FsBattleUnityParamType.SourceSkillDamagePctLessThan50) { Bound("exclusiveLower", 0, "per_mille"); Bound("exclusiveUpper", 500, "per_mille"); }
            if (x == FsBattleUnityParamType.SourcePhysicsIncPctPer30) Bound("positiveIntegerDivisor", 300, "per_mille");
            if (x == FsBattleUnityParamType.SourceArmorLevel) { Bound("armorHpMultiplier", 10, "integer"); Bound("clampMaximum", 10, "count"); }
            if (x == FsBattleUnityParamType.BadEffectKindCount) Bound("clampMaximum", 6, "count");
            if (x == FsBattleUnityParamType.AtkSpdDifferenceBetweenSourceAndTarget) Bound("speedClampMaximum", 2000, "per_mille");
            if (x == FsBattleUnityParamType.TargetBadEffectCountGE3) Bound("threshold", 3, "count");
            if (x.ToString() == "TargetBadEffectKindCountGE2") Bound("threshold", 2, "count");
            if (x == FsBattleUnityParamType.TargetBleedCountGE5 || x == FsBattleUnityParamType.TargetBleedCountAnySourceGE5) Bound("threshold", 5, "count");
            if (x == FsBattleUnityParamType.IsEnemy01) Bound("valueWhenEnemy", 0, "boolean"); // Core's actual inverted 0/1 branch.
            return n;
            void Bound(string name, double value, string valueUnit)
            {
                // Unit-qualified names prevent registry collisions (count vs per-mille thresholds).
                b.Number(n, "parameter." + name + "." + valueUnit, value, "P10Ext.GetUnitParam/" + x, valueUnit, "identity");
            }
        }
    }
}
