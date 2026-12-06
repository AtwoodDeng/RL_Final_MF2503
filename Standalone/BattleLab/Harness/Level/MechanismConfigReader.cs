using System;
using System.Globalization;
using System.Linq;
using FrameSyncBattle;
using Game.Hotfix;

namespace P10Battle.Harness.Mechanisms
{
    // Pure adapters only. Never create cast/damage events or call CheckRule().
    public sealed class MechanismConfigReader
    {
        private readonly MechanismGraphBuilder b;
        private readonly Func<string, string, string, int> reference;
        public MechanismConfigReader(MechanismGraphBuilder builder, Func<string, string, string, int> resolver = null)
        { b = builder; reference = resolver; }
        private static MechanismException Bad(string path, string text) => new("MalformedConfig", path, text);
        public static string[] Parts(string config, string tag, string path)
        {
            if (string.IsNullOrWhiteSpace(config) || !config.StartsWith("[" + tag + "]{", StringComparison.Ordinal) || !config.EndsWith("}", StringComparison.Ordinal))
                throw Bad(path, "Expected a single " + tag + " configuration");
            string inner = config.Substring(tag.Length + 3, config.Length - tag.Length - 4);
            if (inner.Length == 0 || inner.IndexOfAny(new[] { '{', '}', '[', ']' }) >= 0)
                throw Bad(path, "Empty or nested primitive config");
            var rows = P10ConfigUtils.P10ParseConfig(config, tag);
            if (rows == null || rows.Any(string.IsNullOrWhiteSpace)) throw Bad(path, "Empty entry");
            return rows;
        }
        public static string[] Fields(string row, string path, params int[] counts)
        {
            var fields = P10ConfigUtils.Split2ConfigProperty(row);
            if (!counts.Contains(fields.Length) || fields.Any(string.IsNullOrWhiteSpace)) throw Bad(path, "Invalid field count/empty field");
            return fields;
        }
        public static int Int(string value, string path)
        {
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) throw Bad(path, "Expected Int32");
            return n;
        }
        public static T EnumInt<T>(string value, string path) where T : struct, Enum
        {
            var result = (T)Enum.ToObject(typeof(T), Int(value, path));
            if (!Enum.IsDefined(typeof(T), result)) throw new MechanismException("UnknownEnum", path, typeof(T).Name + ": " + value);
            return result;
        }
        private int Ref(string domain, string key, string path)
        {
            if (string.IsNullOrWhiteSpace(key)) throw new MechanismException("DanglingReference", path, "Empty reference");
            if (reference == null) throw new MechanismException("DanglingReference", path, "No resolver for " + domain);
            return reference(domain, key, path);
        }
        public int Parse(string config, string path)
        {
            if (config == null || !config.StartsWith("[", StringComparison.Ordinal) || config.IndexOf(']') < 2) throw Bad(path, "Missing tag");
            string tag = config.Substring(1, config.IndexOf(']') - 1);
            var rows = Parts(config, tag, path);
            switch (tag)
            {
                case "PMO": case "PMOR":
                    foreach (var row in rows) Fields(row, path, 3);
                    try { V3PropertyValidation.ValidateDirectPmo("[PMO]{" + string.Join("|", rows) + "}"); }
                    catch (InvalidOperationException e) { throw Bad(path, e.Message); }
                    var mods = FsUnitPropertyModifyConfig.Parse("[PMO]{" + string.Join("|", rows) + "}");
                    return Property(mods, path, tag == "PMOR");
                case "DMG":
                    if (rows.Length != 1) throw Bad(path, "DMG requires one entry");
                    Fields(rows[0], path, 5);
                    return Damage(P10DamageProp.Parse(config), path);
                case "TAR":
                    if (rows.Length != 1) throw Bad(path, "TAR requires one entry");
                    Fields(rows[0], path, 1, 4, 5);
                    return Target(FsTargetSelector.Parse(config), path);
                case "TRI":
                    if (rows.Length != 1) throw Bad(path, "TRI requires one entry");
                    Fields(rows[0], path, 5);
                    var condition = new TriggerConditionData(); condition.Parse(config);
                    return Condition(condition, path);
                case "TRU":
                    if (rows.Length != 1) throw Bad(path, "TRU requires one entry");
                    Fields(rows[0], path, 2);
                    return Rule(TriggerActionRuleConfig.Parse(config), path);
                case "DMO":
                    foreach (var row in rows) Fields(row, path, 2, 5);
                    return DamageModifiers(FsDamageModifierConfig.ParseToDamageModifierConfig(config), path);
                case "ARM": case "MPU":
                    if (rows.Length != 1) throw Bad(path, "Expected one entry");
                    var f = Fields(rows[0], path, 3);
                    int p = b.Node(tag == "ARM" ? "Armor" : "MpChange", path);
                    b.EnumValue(p, "basis", EnumInt<P10PropType>(f[0], path), path + ".BaseValuePropType");
                    b.Number(p, "multiplierPerMille", Int(f[1], path), path + ".ValuePct", "per_mille", "per_mille");
                    if (tag == "ARM") b.FlagValue(p, "armorTag", (FsArmorInfoTag)Int(f[2], path), path + ".Tags");
                    else b.FlagValue(p, "mpTag", (FsMPUseInfoTag)Int(f[2], path), path + ".Tags");
                    return p;
                case "BUF": case "BUFR":
                    foreach (var row in rows) ValidateSingleBuff(row, path, true);
                    return BuffCast(FsBuffCasterConfig.Parse(config), path);
                case "SBM":
                    int sb = b.Node("BuffModifierList", path);
                    for (int i = 0; i < rows.Length; i++)
                    { ValidateSingleBuff(rows[i], path, false); b.Edge(sb, SingleBuff(FsSingleBuffModifier.Parse(rows[i]), path + $"[{i}]"), "modifies", i); }
                    return sb;
                case "BMO":
                    // Core's short branch reads index 2 for a two-field input. Reject,
                    // rather than silently repairing game behavior in the observation.
                    foreach (var row in rows) Fields(row, path, 6);
                    return BuffModifiers(FsBuffModifierConfig.ParseToBuffModifierConfig(config), path);
                case "SKI":
                    // Current Core accepts exactly one skill cast entry.
                    if (rows.Length != 1) throw Bad(path, "Core SKI supports one entry");
                    Fields(rows[0], path, 1);
                    return SkillCast(FsSkillCastInfoConfig.Parse(config), path);
                default: throw new MechanismException("UnknownMechanism", path, "Unsupported config tag " + tag);
            }
        }
        private static void ValidateSingleBuff(string row, string path, bool bare)
        {
            var f = Fields(row, path, bare ? new[] { 1, 2, 3, 4, 6 } : new[] { 2, 3, 4, 6 });
            if (f.Length == 3 && Int(f[1], path) != (int)FsSingleBuffModifierType.DirectChangeBuffKey)
                throw Bad(path, "Three-field SBM only supports replacing a Buff key");
        }
        public int Property(FsUnitPropertyModifyConfig cfg, string path, bool rounds = false)
        {
            int root = b.Node(rounds ? "RoundEffects" : "PropertyEffects", path);
            var mods = cfg.modifiers ?? Array.Empty<FsUnitPropertyModify>();
            for (int i = 0; i < mods.Length; i++)
            {
                var m = mods[i]; int n = b.Node("PropertyOp", path + $"[{i}]");
                if (m.Property == FsUnitPropertyType.None) throw Bad(path, "Property None");
                b.EnumValue(n, "property", m.Property, "FsUnitPropertyModify.Property");
                b.EnumValue(n, "operation", m.OpType, "FsUnitPropertyModify.OpType");
                b.EnumValue(n, "propertyLevel", m.Lv, "FsUnitPropertyModify.Lv");
                b.Number(n, "teamProperty", m.IsTeamProperty ? 1 : 0, "FsUnitPropertyModify.IsTeamProperty", "boolean", "identity");
                bool pct = m.OpType == NumericOperation.Pct || m.OpType == NumericOperation.CounterPct;
                b.Number(n, pct ? "operandPerMille" : "operandRaw", m.Value, "FsUnitPropertyModify.Value",
                    pct ? "per_mille" : "property_operation_raw", pct ? "per_mille" : "signed_log");
                b.Edge(root, n, rounds ? "roundEffect" : "orderedEffect", i);
            }
            return root;
        }
        public int Damage(P10DamageProp cfg, string path)
        {
            if (cfg == null) throw Bad(path, "Missing damage config");
            // ProcessDamage returns before modifiers, damage events and BuffCfg
            // when the basis is None. [DMG]{0#0#0#0#0} is a real no-op sentinel,
            // not an unknown damage-type request. Do not inspect unreachable fields.
            if (cfg.PropType == P10PropType.None)
            {
                int none = b.Node("NoDamage", path);
                b.Number(none, "skipDamageModifiersAndBuff", 1, "FsBattleLogic.ProcessDamage/P10PropType.None early return", "boolean", "identity");
                return none;
            }
            int n = b.Node("Damage", path);
            b.EnumValue(n, "basis", cfg.PropType, "P10DamageProp.PropType");
            b.EnumValue(n, "damageType", cfg.DamageType, "P10DamageProp.DamageType");
            b.Number(n, "multiplierPerMille", cfg.VarPct, "P10DamageProp.VarPct", "per_mille", "per_mille");
            b.Number(n, "damageCount", cfg.DmgCnt, "P10DamageProp.DmgCnt", "count");
            b.FlagValue(n, "damageTag", cfg.Tags, "P10DamageProp.Tags");
            return n;
        }
        public int Target(FsTargetSelector cfg, string path)
        {
            int n = b.Node("TargetRule", path);
            b.EnumValue(n, "targetMain", cfg.mainType, "FsTargetSelector.mainType");
            b.EnumValue(n, "targetTeam", cfg.targetType, "FsTargetSelector.targetType");
            b.EnumValue(n, "targetFilter", cfg.filterType, "FsTargetSelector.filterType");
            b.EnumValue(n, "targetSort", cfg.sortType, "FsTargetSelector.sortType");
            b.Number(n, "selectCount", cfg.SelectCount, "FsTargetSelector.SelectCount", "count");
            return n;
        }
        public int Condition(TriggerConditionData cfg, string path)
        {
            int n = b.Node("TriggerCondition", path);
            b.EnumValue(n, "triggerEntry", cfg.TriggerEntry, "TriggerConditionData.TriggerEntry");
            b.EnumValue(n, "triggerUnit", cfg.UnitFilter, "TriggerConditionData.UnitFilter");
            var unitIdentity = new[] { TriggerUnitCondition.SourceHoldsMechaBuff, TriggerUnitCondition.SourceHoldsStar };
            string unitMode = unitIdentity.Contains(cfg.TriggerUnitCondition) ? "DamageSourceHoldsAnyBuff" : cfg.TriggerUnitCondition.ToString();
            Register("triggerUnitCondition", cfg.TriggerUnitCondition, unitIdentity, unitMode, "DamageSourceHoldsAnyBuff");
            if (cfg.TriggerUnitCondition == TriggerUnitCondition.SourceHoldsMechaBuff)
                PredicateRef("buff", FsBuffSingleCasterInfo.CritMechaBuffKey, "unitPredicateBuff");
            if (cfg.TriggerUnitCondition == TriggerUnitCondition.SourceHoldsStar)
                foreach (var key in new[] { "BUF_CSL_Ulta_Judgment", "BUF_CSL_Ulta_Judgment_Lv2" }) PredicateRef("buff", key, "unitPredicateBuff");
            var skillIdentity = new[] { TriggerSkillFilter.IsAutoRepairSkill, TriggerSkillFilter.IsPocketLightning, TriggerSkillFilter.IsGhostAttack };
            string skillMode = cfg.TriggerSkillFilter == TriggerSkillFilter.IsGhostAttack ? "SkillLabelEquals" :
                skillIdentity.Contains(cfg.TriggerSkillFilter) ? "SkillKeyEquals" : cfg.TriggerSkillFilter.ToString();
            Register("triggerSkill", cfg.TriggerSkillFilter, skillIdentity, skillMode, "SkillLabelEquals", "SkillKeyEquals");
            b.Number(n, "nullSkillPassesFilter", 1, "TriggerConditionorSkill.DoSkillCheck", "boolean", "identity");
            if (cfg.TriggerSkillFilter == TriggerSkillFilter.IsGhostAttack) PredicateRef("skillLabel", "ghost_atk", "skillPredicateRef");
            if (cfg.TriggerSkillFilter == TriggerSkillFilter.IsAutoRepairSkill) PredicateRef("skill", "SKI_CSL_Heal_Repair", "skillPredicateRef");
            if (cfg.TriggerSkillFilter == TriggerSkillFilter.IsPocketLightning) PredicateRef("skill", "SKI_CSL_Pass_PocketLightning", "skillPredicateRef");
            var identityConditions = new[] {
                TriggerTypeSpecialCondition.Damage_CastBleedingBuff,
                TriggerTypeSpecialCondition.Damage_FromTrojanBuff,
                TriggerTypeSpecialCondition.Damage_FromNurseInfection,
                TriggerTypeSpecialCondition.Buff_IsLighting,
                TriggerTypeSpecialCondition.Buff_IsBlueDefect,
                TriggerTypeSpecialCondition.Buff_IsTrojan,
                TriggerTypeSpecialCondition.Buff_IsCritMark,
                TriggerTypeSpecialCondition.Buff_IsWormVirusAtMaxLayer };
            string specialMode = cfg.TriggerTypeSpecialCondition.ToString();
            switch (cfg.TriggerTypeSpecialCondition)
            {
                case TriggerTypeSpecialCondition.Damage_CastBleedingBuff:
                    specialMode = "DamageAppliedBuffFamily"; PredicateRef("buff", FsBuffSingleCasterInfo.BleedingBuffKey, "specialPredicateRef"); break;
                case TriggerTypeSpecialCondition.Damage_FromTrojanBuff:
                    specialMode = "DamageSourceTagEquals"; PredicateRef("buffSourceTag", FsBuffSingleCasterInfo.TrojanBuffKey, "specialPredicateRef"); break;
                case TriggerTypeSpecialCondition.Damage_FromNurseInfection:
                    specialMode = "DamageSourceTagEquals"; PredicateRef("buffSourceTag", "BUF_nurse_poison", "specialPredicateRef"); break;
                case TriggerTypeSpecialCondition.Buff_IsLighting:
                    specialMode = "FinalBuffKeyAny"; PredicateRef("buff", FsBuffSingleCasterInfo.LightingBuffKey, "specialPredicateRef"); break;
                case TriggerTypeSpecialCondition.Buff_IsBlueDefect:
                    specialMode = "FinalBuffKeyAny"; foreach (var key in FsBuffSingleCasterInfo.BlueDefectBuffKeys) PredicateRef("buff", key, "specialPredicateRef"); break;
                case TriggerTypeSpecialCondition.Buff_IsTrojan:
                    specialMode = "FinalBuffKeyAny"; PredicateRef("buff", FsBuffSingleCasterInfo.TrojanBuffKey, "specialPredicateRef"); break;
                case TriggerTypeSpecialCondition.Buff_IsCritMark:
                    specialMode = "FinalBuffKeyAny"; PredicateRef("buff", FsBuffSingleCasterInfo.CritMarkBuffKey, "specialPredicateRef"); break;
                case TriggerTypeSpecialCondition.Buff_IsWormVirusAtMaxLayer:
                    specialMode = "FinalBuffKeyAndUniqueLayerAtMax"; PredicateRef("buff", FsBuffSingleCasterInfo.WormVirusBuffKey, "specialPredicateRef"); break;
            }
            Register("triggerSpecial", cfg.TriggerTypeSpecialCondition, identityConditions, specialMode,
                "DamageAppliedBuffFamily", "DamageSourceTagEquals", "FinalBuffKeyAny", "FinalBuffKeyAndUniqueLayerAtMax");
            return n;
            void PredicateRef(string domain, string key, string relation) => b.Edge(n, Ref(domain, key, path), relation);
            void Register<T>(string field, T value, T[] identities, string actual, params string[] generic) where T : struct, Enum
            {
                if (!Enum.IsDefined(typeof(T), value)) throw new MechanismException("UnknownEnum", path, field + ": " + value);
                var values = Enum.GetValues(typeof(T)).Cast<T>().Except(identities).Select(x => x.ToString()).Concat(generic);
                b.Category(n, field, actual, values, "TriggerConditionorSkill/" + field);
            }
        }
        public int Rule(TriggerActionRuleConfig cfg, string path)
        {
            int n = b.Node("TriggerRule", path);
            b.EnumValue(n, "rule", cfg.Rule, "TriggerActionRuleConfig.Rule");
            b.Number(n, "ruleArgument", cfg.RuleInt1, "TriggerActionRuleConfig.RuleInt1", "rule_dependent_integer");
            if (cfg.Rule == TriggerActionRuleType.Counter && cfg.RuleInt1 <= 0) throw Bad(path, "Counter period must be positive");
            if (cfg.Rule == TriggerActionRuleType.Probability)
            {
                b.Category(n, "probabilityComparison", "LessOrEqual", new[] { "LessOrEqual" }, "TriggerActionRule.CheckRule");
                b.Number(n, "randomLower", 0, "TriggerActionRule.CheckRule", "integer", "identity");
                b.Number(n, "randomUpperExclusive", 1000, "TriggerActionRule.CheckRule", "integer", "identity");
            }
            return n;
        }
        public int Formula(ParameterCalculationType type, FsBattleUnityParamType x, int a, int c, string path)
        {
            if (type == ParameterCalculationType.None || !Enum.IsDefined(typeof(ParameterCalculationType), type))
                throw new MechanismException("UnknownEnum", path, "Unsupported formula");
            int n = b.Node("Formula", path);
            b.EnumValue(n, "calculation", type, "P10Ext.GetParamCalculation");
            b.Number(n, "coefficientA", a, "P10Ext.GetParamCalculation.valueA", "formula_raw");
            b.Number(n, "coefficientB", c, "P10Ext.GetParamCalculation.valueB", "formula_raw");
            if (type != ParameterCalculationType.UseA && type != ParameterCalculationType.MultiplyAC)
            {
                b.Edge(n, MechanismParameterBuilder.Build(b, x, reference, path + ".X"), "formulaX");
            }
            if (type == ParameterCalculationType.MultiplyAC || type == ParameterCalculationType.MultiplyCounter)
            {
                int p = b.Node("CounterReference", path + ".C");
                b.Category(p, "counterScope", "OwningSkill", new[] { "OwningSkill" }, "P10Ext.GetCounterValueForCalculation");
                b.Edge(n, p, "formulaCounter");
            }
            b.Category(n, "formulaRounding", type == ParameterCalculationType.Exp ? "Float32RoundToInt" :
                type == ParameterCalculationType.MultiplyOT ? "Float32FloorThenAdd" : "Int32Arithmetic",
                new[] { "Float32RoundToInt", "Float32FloorThenAdd", "Int32Arithmetic" }, "P10Ext.GetParamCalculation");
            if (type == ParameterCalculationType.Exp || type == ParameterCalculationType.MultiplyOT)
                b.Number(n, "formulaInputScale", .001, "P10Ext.GetParamCalculation", "ratio", "identity");
            if (type == ParameterCalculationType.Exp)
                b.Number(n, "formulaPowerOutputScale", 1000, "P10Ext.GetParamCalculation", "multiplier", "identity");
            return n;
        }
        public int DamageModifiers(FsDamageModifierConfig cfg, string path)
        {
            int root = b.Node("DamageModifierList", path); int i = 0;
            foreach (var m in cfg.damageModifier ?? Array.Empty<FsDamageModifier>())
            {
                int n = b.Node("DamageModifier", path + $"[{i}]");
                b.EnumValue(n, "damageModifierTarget", m.modifierTarget, "FsDamageModifier.modifierTarget");
                b.Edge(n, Formula(m.modifierType, m.paramXType, m.valueA, m.valueB, path), "formula");
                b.Edge(root, n, "modifies", i++);
            }
            return root;
        }
        public int BuffCast(FsBuffCasterConfig cfg, string path)
        {
            int root = b.Node("BuffCast", path); int i = 0;
            b.EnumValue(root, "buffCastMode", cfg.casterType, "FsBuffCasterConfig.casterType");
            foreach (var m in cfg.buffCasters ?? Array.Empty<FsBuffCaster>())
            {
                int cast = b.Node("BuffCastEntry", path + $"[{i}]");
                b.Edge(cast, Ref("buff", m.buffKey, path), "castsBuff");
                if (m.Modifier.ModifierType != FsSingleBuffModifierType.None) b.Edge(cast, SingleBuff(m.Modifier, path), "modifier");
                b.Edge(root, cast, "castEntry", i++);
            }
            return root;
        }
        public int SingleBuff(FsSingleBuffModifier m, string path)
        {
            int n = b.Node("SingleBuffModifier", path);
            b.EnumValue(n, "singleBuffModifier", m.ModifierType, "FsSingleBuffModifier.ModifierType");
            b.Edge(n, Ref("singleBuffMatch", m.buffKey, path), "matchesBuff");
            if (m.ModifierType == FsSingleBuffModifierType.DirectChangeBuffKey)
                b.Edge(n, Ref("buff", m.ExtraBuffKey, path), "replacesWith");
            else b.Edge(n, Formula(m.CalculateType, m.ParamType, m.ValueA, m.ValueB, path), "formula");
            return n;
        }
        public int BuffModifiers(FsBuffModifierConfig cfg, string path)
        {
            int root = b.Node("BuffModifierList", path); int i = 0;
            foreach (var m in cfg.buffModifiers ?? Array.Empty<FsBuffModifier>())
            {
                int n = b.Node("BuffModifier", path + $"[{i}]");
                b.EnumValue(n, "buffModifier", m.modifierType, "FsBuffModifier.modifierType");
                b.Edge(n, Ref("buffMatch", m.buffKey, path), "matchesBuff");
                b.Edge(n, Formula(m.calculateType, m.paramType, m.valueA, m.valueB, path), "formula");
                b.Edge(root, n, "modifies", i++);
            }
            return root;
        }
        public int SkillCast(FsSkillCastInfoConfig cfg, string path)
        {
            int root = b.Node("SkillCast", path); int i = 0;
            foreach (var m in cfg.skillCastInfo ?? Array.Empty<FsSkillCastInfo>())
                b.Edge(root, Ref("skillCast", m.SkillId, path), "castsSkill", i++);
            return root;
        }
    }
}
