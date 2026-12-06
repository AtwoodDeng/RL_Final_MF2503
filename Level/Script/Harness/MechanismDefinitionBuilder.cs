using System;
using System.Collections.Generic;
using System.Linq;
using FrameSyncBattle;

namespace P10Battle.Harness.Mechanisms
{
    public sealed class MechanismDefinitionBuilder
    {
        private readonly MechanismGraphBuilder b;
        private readonly FsBattleDataService service;
        private readonly P10DataService p10;
        private readonly (int hero, int star)? owner;
        private readonly Dictionary<(int hero, int star), MechanismDefinitionBuilder> owners = new();
        private readonly Dictionary<(string, string), int> memo = new();
        private readonly Dictionary<(string, string), int> identities;
        private static readonly string[] ReferenceDomains = { "skill", "buff", "buffMatch", "singleBuffMatch", "selection", "selectionIdentity", "buffGroup", "buffUnique", "skillGroup", "skillMatch", "skillCast", "skillLabel", "buffSourceTag" };
        public readonly MechanismConfigReader Config;
        public MechanismDefinitionBuilder(MechanismGraphBuilder builder, FsBattleDataService data, P10DataService p10Data = null,
            (int hero, int star)? ownerContext = null, Dictionary<(string, string), int> identityNodes = null)
        { b = builder; service = data; p10 = p10Data; owner = ownerContext; identities = identityNodes ?? new(); Config = new MechanismConfigReader(b, Resolve); }
        public MechanismDefinitionBuilder ForOwner(int hero, int star)
        {
            if (!owners.TryGetValue((hero, star), out var result))
                owners[(hero, star)] = result = new MechanismDefinitionBuilder(b, service, p10, (hero, star), identities);
            return result;
        }

        public int Resolve(string domain, string key, string path)
        {
            if (string.IsNullOrWhiteSpace(key)) throw new MechanismException("DanglingReference", path, "Empty " + domain);
            if (memo.TryGetValue((domain, key), out int previous)) return previous;
            if (domain == "skillMatch" || domain == "skillCast")
            {
                // Matchers resolve group first; SKI accepts an exact key first.
                if (domain == "skillCast" && service.GetSkillParameterData(key) != null)
                    return Resolve("skill", key, path);
                if (service.ResolveSkillKeyByGroup(key, 0, 0) != null)
                    return Resolve("skillGroup", key, path);
                return Resolve("skill", key, path);
            }
            if (key == "ALL" || key == "NONE")
            {
                int sentinel = b.Node("ReferenceSet", path);
                memo[(domain, key)] = sentinel;
                b.Category(sentinel, "matchMode", key, new[] { "ALL", "NONE" }, "Core reference sentinel");
                b.Category(sentinel, "referenceDomain", domain, ReferenceDomains, "ReferenceResolver");
                return sentinel;
            }
            if (domain == "skillGroup")
            {
                if (owner.HasValue)
                {
                    string selected = service.ResolveSkillKeyByGroup(key, owner.Value.hero, owner.Value.star);
                    if (selected == null) throw new MechanismException("DanglingReference", path, "Unresolved owner skill group " + key);
                    int bound = b.Node("BoundSkillGroup", path); memo[(domain, key)] = bound;
                    b.Edge(bound, Resolve("skill", selected, path), "resolvedGroupSkill");
                    return bound;
                }
                string fallback = service.ResolveSkillKeyByGroup(key, 0, 0);
                if (fallback == null) throw new MechanismException("DanglingReference", path, "Missing skill group " + key);
                int group = b.Node("SkillGroupDefinition", path); memo[(domain, key)] = group;
                b.Edge(group, Resolve("skill", fallback, path), "groupFallback");
                foreach (var variant in service.GetAllSkillParameterData().Where(x => x.GroupKey == key).OrderBy(x => x.Key, StringComparer.Ordinal))
                    b.Try(path, () => b.Edge(group, Skill(variant, path + ".variant/" + variant.Key), "groupVariant"));
                b.Issue("GroupBindingPending", path, "Requires owner HeroId/Star mapping; variants are audit closure only");
                return group;
            }
            if (domain == "buffGroup" || domain == "buffUnique" || domain == "skillLabel" || domain == "buffSourceTag" || domain == "selectionIdentity")
            {
                if (identities.TryGetValue((domain, key), out int shared)) return shared;
                int set = b.Node("ReferenceSet", path); memo[(domain, key)] = set;
                identities[(domain, key)] = set;
                b.Category(set, "referenceDomain", domain, ReferenceDomains, "Core named identity; key retained only in audit");
                return set;
            }
            if (domain == "singleBuffMatch")
            {
                // SBM accepts GroupId; BMO only compares exact key/ALL. Keep the
                // resolver domains distinct even when their current keys overlap.
                var buffMap = CoreReadAdapter.ReadField<Dictionary<string, BuffData>>(service, typeof(FsBattleDataService), "BuffDataMap");
                if (buffMap.ContainsKey(key)) return Resolve("buff", key, path);
                if (buffMap.Values.Any(x => x.GroupId == key)) return Resolve("buffGroup", key, path);
                throw new MechanismException("DanglingReference", path, "Missing SBM Buff/GroupId " + key);
            }
            if (domain == "skill")
            {
                var data = service.GetSkillParameterData(key);
                if (data == null) throw new MechanismException("DanglingReference", path, "Missing skill " + key);
                return Skill(data, path);
            }
            if (domain == "selection")
            {
                var data = service.GetSkillSelectionData(key);
                if (data == null) throw new MechanismException("DanglingReference", path, "Missing selection " + key);
                return Selection(data, path);
            }
            if (domain == "buff" || domain == "buffMatch")
            {
                var data = service.GetBuffData(key);
                if (data == null)
                    throw new MechanismException("DanglingReference", path, "Unresolved Buff/group " + key);
                int buff = Buff(data, path); memo[(domain, key)] = buff; return buff;
            }
            throw new MechanismException("UnknownMechanism", path, "Reference domain " + domain);
        }
        public int Skill(FsBattleSkillParameterData data, string path)
        {
            if (data == null) throw new MechanismException("DanglingReference", path, "Null skill");
            if (memo.TryGetValue(("skill", data.Key), out int found)) return found;
            int n = b.Node("SkillDefinition", path);
            memo[("skill", data.Key)] = n;
            b.EnumValue(n, "skillType", data.SkillType, "FsBattleSkillParameterData.SkillType");
            b.EnumValue(n, "effectType", data.EffectType, "FsBattleSkillParameterData.EffectType");
            b.Number(n, "cooldown", data.Cooldown, "FsBattleSkillParameterData.Cooldown", "CoreCooldown");
            b.Number(n, "addMp", data.AddMp, "FsBattleSkillParameterData.AddMp", "MP");
            b.Number(n, "costMp", data.CostMp, "FsBattleSkillParameterData.CostMp", "MP");
            if (!string.IsNullOrEmpty(data.AttachToKey)) b.Try(path + ".AttachToKey", () => b.Edge(n, Resolve("skill", data.AttachToKey, path), "attachesTo"));
            if (!string.IsNullOrEmpty(data.SkillSubKey))
                b.Edge(n, Resolve("skillLabel", data.SkillSubKey, path + ".SkillSubKey"), "hasSkillLabel");
            if (data is FsSkillParameterData_SingleUnit single)
            {
                foreach (string key in single.targetSkillList ?? (string.IsNullOrEmpty(single.targetSkill) ? Array.Empty<string>() : new[] { single.targetSkill }))
                    b.Try(path + ".targetSkill", () => b.Edge(n, Resolve("skillMatch", key, path), "targetsSkill"));
            }
            switch (data)
            {
                case FsBattleSkillParameterData_DefaultSkill d:
                    int? main = null, secondary = null;
                    if (d.BulletData != null) b.Try(path + ".BulletData", () => { main = Bullet(d.BulletData, d.MissileKey, path + ".BulletData"); b.Edge(n, main.Value, "mainEffect"); });
                    if (d.BulletDataSec != null) b.Try(path + ".BulletDataSec", () => { secondary = Bullet(d.BulletDataSec, d.MissileKeySec, path + ".BulletDataSec"); b.Edge(n, secondary.Value, "secondaryEffect"); });
                    if (d.BulletData != null || d.BulletDataSec != null)
                        b.Try(path + ".execution", () => b.Edge(n, new MechanismExecutionBuilder(b, service,
                            p10 == null ? null : p10.GetMissileCfg, p10 == null ? null : p10.GetMoverCfg).Build(d, main, secondary, path + ".execution"), "execution"));
                    if (d.PassiveData != null) b.Try(path + ".PassiveData", () => b.Edge(n, Passive(d.PassiveData, path + ".PassiveData"), "passive"));
                    break;
                case FsSkillParameterData_Property d: b.Edge(n, Config.Property(d.propertyModifyConfig, path), "property"); break;
                case FsSkillParameterData_TeamProperty d: b.Edge(n, Config.Property(d.propertyModifyConfig, path), "property"); break;
                case FsSkillParameterData_ModifyDamage d: b.Edge(n, Config.DamageModifiers(d.damageModifierConfig, path), "modifier"); break;
                case FsSkillParameterData_CastBuff d: b.Edge(n, Config.BuffCast(d.BuffCasterConfig, path), "buff"); break;
                case FsSkillParameterData_BuffModify d: b.Edge(n, Config.BuffModifiers(d.BuffModifierConfig, path), "modifier"); break;
                case FsSkillParameterData_SingleBuffModify d:
                    int i = 0;
                    foreach (var modifier in d.SingleBuffModifierConfig.singleBuffModifiers ?? Array.Empty<FsSingleBuffModifier>())
                    { int index = i++; b.Try(path, () => b.Edge(n, Config.SingleBuff(modifier, path), "modifier", index)); }
                    break;
                default: b.Issue("UnknownMechanism", path, data.GetType().FullName); break;
            }
            return n;
        }
        private int Bullet(FsBattleSkillParameterData_DefaultSkill.BulletInfo d, string missile, string path)
        {
            int n = b.Node("BulletEffect", path);
            b.EnumValue(n, "bulletEffect", d.EffectType, "BulletInfo.EffectType");
            b.Number(n, "missileCount", d.Count, "BulletInfo.Count", "count");
            b.Number(n, "targetConfigured", d.HasTargetSelector ? 1 : 0, "BulletInfo.HasTargetSelector", "boolean", "identity");
            if (d.HasTargetSelector) b.Edge(n, Config.Target(d.TargetSelectorCfg, path), "target");
            if (d.EffectType == BulletEffectType.DMG) b.Edge(n, Config.Damage(d.DamageCfg, path), "effect");
            else if (d.EffectType == BulletEffectType.ARM) b.Edge(n, Config.Parse(d.ArmorCfg, path), "effect");
            else if (d.EffectType == BulletEffectType.MPU) b.Edge(n, Config.Parse(d.MPUseCfg, path), "effect");
            bool damageDisabled = d.EffectType == BulletEffectType.DMG && d.DamageCfg?.PropType == P10PropType.None;
            if (!damageDisabled && !d.DamageModifierCfg.IsNull()) b.Edge(n, Config.DamageModifiers(d.DamageModifierCfg, path), "modifier");
            if (!damageDisabled && !d.BuffCfg.IsNull()) b.Edge(n, Config.BuffCast(d.BuffCfg, path), "buff");
            return n;
        }
        private int Passive(FsBattleSkillParameterData_DefaultSkill.PassiveInfo d, string path)
        {
            int n = b.Node("PassiveAction", path);
            b.Try(path + ".TriggerConditionConfig", () => b.Edge(n, Config.Condition(d.TriggerConditionConfig, path), "condition"));
            b.Edge(n, Config.Rule(d.TriggerRule, path), "rule");
            // Modifier actions operate on the parent event and never consume the
            // configured selector. Exporting it would invent an extra targeting rule.
            string parentContext = d.ActionTemplate == "act_mod_dmg" ? "ParentDamage" :
                d.ActionTemplate == "act_mod_buff" ? "ParentBuffCast" :
                d.ActionTemplate == "act_mod_single_buff" ? "ParentSingleBuff" : null;
            b.Category(n, "actionTargetSource", parentContext ?? "Selector",
                new[] { "Selector", "ParentDamage", "ParentBuffCast", "ParentSingleBuff" }, "TriggerActionor.Deal parentInfo consumption");
            if (parentContext == null) b.Edge(n, Config.Target(d.TargetSelector, path), "target");
            var templates = new[] { "act_mod_dmg", "act_mod_buff", "act_mod_single_buff", "act_buff", "act_buff_dmg", "act_skill", "act_skill_yellow", "act_mp", "act_armor", "act_property", "act_team_property" };
            if (!string.IsNullOrEmpty(d.ActionTemplate))
                b.Category(n, "actionTemplate", d.ActionTemplate, templates, "PassiveInfo.ActionTemplate");
            if (!string.IsNullOrEmpty(d.ActionEffectConfig)) b.Try(path, () => b.Edge(n, Config.Parse(d.ActionEffectConfig, path), "action"));
            if (d.PCAEnabled || d.PCSEnabled || d.PCCConsumeAmount != 0)
            {
                int counter = b.Node("CounterDefinition", path + ".Counter"); b.Edge(n, counter, "usesCounter");
                b.Number(counter, "pcaEnabled", d.PCAEnabled ? 1 : 0, "PassiveInfo.PCAEnabled", "boolean", "identity");
                b.Number(counter, "pcsEnabled", d.PCSEnabled ? 1 : 0, "PassiveInfo.PCSEnabled", "boolean", "identity");
                b.Number(counter, "initial", d.PCAInitialValue, "PassiveInfo.PCAInitialValue", "count");
                b.Number(counter, "maximum", d.PCAMaxValue, "PassiveInfo.PCAMaxValue", "count_zero_unbounded");
                b.Number(counter, "minimum", d.PCSMinValue, "PassiveInfo.PCSMinValue", "count");
                b.Number(counter, "add", d.PCAAddAmount, "PassiveInfo.PCAAddAmount", "count");
                b.Number(counter, "subtract", d.PCSSubAmount, "PassiveInfo.PCSSubAmount", "count");
                b.Number(counter, "consume", d.PCCConsumeAmount, "PassiveInfo.PCCConsumeAmount", "count");
                foreach (var pair in new[] { ("addCondition", d.PCATriConfig), ("addRule", d.PCATruConfig), ("subtractCondition", d.PCSTriConfig), ("subtractRule", d.PCSTruConfig) })
                    if (!string.IsNullOrEmpty(pair.Item2)) b.Try(path, () => b.Edge(counter, Config.Parse(pair.Item2, path), pair.Item1));
            }
            return n;
        }
        public int Selection(SkillSelectionData d, string path)
        {
            if (memo.TryGetValue(("selection", d.Key), out int existing)) return existing;
            int n = b.Node("SelectionDefinition", path); memo[("selection", d.Key)] = n;
            b.Edge(n, Resolve("selectionIdentity", d.Key, path), "selectionIdentity");
            b.EnumValue(n, "affectRange", d.affectRange, "SkillSelectionData.affectRange");
            b.EnumValue(n, "selectionType", d.SSType, "SkillSelectionData.SSType");
            b.EnumValue(n, "logicType", d.LogicType, "SkillSelectionData.LogicType");
            b.Number(n, "layer", d.Layer, "SkillSelectionData.Layer", "count");
            b.Try(path + ".main", () => Template(n, d.skillData, "mainEffect", path + ".main"));
            b.Try(path + ".secondary", () => Template(n, d.skillDataSec, "secondaryEffect", path + ".secondary"));
            if (!string.IsNullOrEmpty(d.parentSkill))
                foreach (var rawKey in d.parentSkill.Split('|').Where(x => !string.IsNullOrWhiteSpace(x) && x.Trim() != "§"))
                {
                    string key = rawKey;
                    if (d is ClassSelectionData || d is JobSelectionData)
                    {
                        MechanismSelectionPrerequisites.Export(b, this, n, key, true, path + ".parentSkill");
                    }
                    else
                    {
                        // HasSingleParentSkill also checks SS_ plus the team host.
                        string generated = "SS_" + key;
                        if (service.GetSkillParameterData(key) == null && service.GetSkillParameterData(generated) != null) key = generated;
                        b.Try(path, () => b.Edge(n, Resolve("skillCast", key, path), "requiresSkill"));
                        b.Issue("EligibilitySemanticsPending", path, "Unit/team host ownership and aliases require runtime binding");
                    }
                }
            if (!string.IsNullOrEmpty(d.parentSelection))
                MechanismSelectionPrerequisites.Export(b, this, n, d.parentSelection, false, path + ".parentSelection");
            if (!string.IsNullOrEmpty(d.conflitSkill))
            {
                b.Issue("EligibilitySemanticsPending", path, "Conflicts match picked selections, aliases and granted skills in owner scope");
                foreach (var key in d.conflitSkill.Split('|').Select(x => x.Trim()).Where(x => x.Length > 0 && x != "§"))
                    b.Try(path, () => b.Edge(n, Resolve(service.GetSkillSelectionData(key) != null ? "selection" : "skillCast", key, path), "conflictsWith"));
            }
            return n;
        }
        public void Template(int parent, SS_SkillData effect, string relation, string path)
        {
            if (effect.TemplateType == SkillSelectionTemplate.None)
            {
                if (!string.IsNullOrEmpty(effect.effectConfig)) b.Issue("UnknownMechanism", path, "Nonempty effect with None template");
                return;
            }
            int n = b.Node("SelectionEffect", path); b.Edge(parent, n, relation);
            b.EnumValue(n, "selectionTemplate", effect.TemplateType, "SS_SkillData.TemplateType");
            if (effect.TemplateType == SkillSelectionTemplate.NewSkillGroup)
            {
                b.Edge(n, Resolve("skillGroup", effect.skillRef, path), "acquiresGroup");
                return;
            }
            if (effect.TemplateType == SkillSelectionTemplate.ReplaceSkill)
            {
                var keys = (effect.skillRef ?? "").Split('|');
                if (keys[0].Length > 0) b.Try(path, () => b.Edge(n, Resolve("skill", keys[0], path), "removesSkill"));
                if (keys.Length > 1 && keys[1].Length > 0) b.Try(path, () => b.Edge(n, Resolve("skill", keys[1], path), "addsSkill"));
                // Runtime ownership and replacement multiplicity remain separate.
                return;
            }
            int index = 0;
            foreach (string key in effect.skillList ?? Array.Empty<string>())
            {
                int ordinal = index++;
                string domain = effect.TemplateType == SkillSelectionTemplate.NewSkill ? "skill" : "skillMatch";
                b.Try(path, () => b.Edge(n, Resolve(domain, key, path), "templateSkill", ordinal));
            }
            if (!string.IsNullOrEmpty(effect.effectConfig)) b.Try(path, () => b.Edge(n, Config.Parse(effect.effectConfig, path), "effect"));
            if (effect.TemplateType == SkillSelectionTemplate.ReplaceSkill || effect.TemplateType == SkillSelectionTemplate.NewSkillGroup || effect.TemplateType == SkillSelectionTemplate.SkillObtain)
                b.Issue("AcquisitionSemanticsPending", path, effect.TemplateType.ToString());
        }
        public int Buff(BuffData d, string path)
        {
            if (memo.TryGetValue(("buff", d.Id), out int existing)) return existing;
            int n = b.Node("BuffDefinition", path); memo[("buff", d.Id)] = n;
            b.EnumValue(n, "buffCover", d.BuffCoverType, "BuffData.BuffCoverType");
            b.EnumValue(n, "buffCountCover", d.CountCoverType, "BuffData.CountCoverType");
            b.EnumValue(n, "buffTimeCover", d.RemainTimeCoverType, "BuffData.RemainTimeCoverType");
            b.EnumValue(n, "buffCoverCheck", d.CoverCheckType, "BuffData.CoverCheckType");
            b.EnumValue(n, "buffDuration", d.durationType, "BuffData.durationType");
            b.EnumValue(n, "buffTrigger", d.triggerType, "BuffData.triggerType");
            b.Number(n, "maxLayers", d.MaxLayerCount, "BuffData.MaxLayerCount", "count");
            b.Number(n, "layerIncrease", d.LayerIncrease, "BuffData.LayerIncrease", "count");
            b.Number(n, "layerDecrease", d.LayerDecrease, "BuffData.LayerDecrease", "count");
            b.Number(n, "castPerMille", d.CastPct, "BuffData.CastPct", "per_mille", "per_mille");
            b.Number(n, "durationRaw", d.LastTime, "BuffData.LastTime", "duration_type_dependent");
            b.Number(n, "intervalMs", d.TriggerInterval, "BuffData.TriggerInterval", "milliseconds");
            b.Number(n, "triggerMaxCount", d.TriggerMaxCount, "BuffData.TriggerMaxCount", "count");
            b.FlagValue(n, "buffFlag", d.FlagTags, "BuffData.FlagTags");
            b.FlagValue(n, "buffCleanable", d.CleanableTag, "BuffData.CleanableTag");
            b.Edge(n, Config.Target(d.TargetSelector, path), "target");
            if (!string.IsNullOrEmpty(d.GroupId)) b.Edge(n, Resolve("buffGroup", d.GroupId, path), "memberOf");
            if (!string.IsNullOrEmpty(d.UniqueId)) b.Edge(n, Resolve("buffUnique", d.UniqueId, path), "exclusiveSet");
            string handler = null;
            if (d is P10BuffDataProperty property && d.TemplateKey == P10Buff_Property.TemplateId)
            {
                handler = "LayerProperty"; b.Edge(n, Config.Property(property.Config, path), "effect");
                b.Number(n, "propertyUsesAppliedLayerLedger", 1, "P10Buff_Property.OnLayerChanged/OnDeAttach", "boolean", "identity");
                b.Number(n, "extraValueAddedBeforeLayerMultiply", 1, "P10Buff_Property.OnAttach", "boolean", "identity");
            }
            else if (d is P10BuffDataDMG damage && d.TemplateKey == P10Buff_DMG.TemplateId)
            {
                handler = "TriggeredDamage"; b.Edge(n, Config.Damage(damage.P10DamageProp, path), "effect");
                b.Number(n, "damageLayerFloor", 1, "P10Buff_DMG.DealDmg ExtraDamageBase", "count", "identity");
                b.Number(n, "honorsTriggerCount", 1, "P10Buff_DMG.IsTriggerCountPass", "boolean", "identity");
            }
            else if (d is P10BuffDataDisable disable && d.TemplateKey == P10Buff_Disable.TemplateId)
            { handler = "StateFlags"; b.FlagValue(n, "disable", disable.DisableFlags, "P10BuffDataDisable.DisableFlags"); }
            else if (d.GetType() == typeof(P10BuffData) && (d.TemplateKey == P10Buff_Stun.TemplateId || d.TemplateKey == P10Buff_Taunt.TemplateId))
            {
                handler = "StateFlags";
                b.FlagValue(n, "disable", d.TemplateKey == P10Buff_Stun.TemplateId ? FsUnitStateFlag.Stun : FsUnitStateFlag.Taunt, "P10Buff_Stun/P10Buff_Taunt.OnAttach/OnDeAttach");
            }
            else if (d is P10BuffDataLighting && d.TemplateKey == P10Buff_Lighting.TemplateId)
            { handler = "Marker"; b.EnumValue(n, "markerBuffType", BuffType.Lighting, "P10Buff_Lighting.BuffType"); }
            else if (d is P10BuffDataDot dot && d.TemplateKey == P10Buff_Dot.TemplateId)
            {
                handler = "IntervalDot"; b.Edge(n, Config.Damage(dot.P10DamageProp, path), "effect");
                b.Number(n, "strictAfterInterval", 1, "P10Buff_Dot.OnFrame LogicTime > NextDotTime", "boolean", "identity");
                b.Number(n, "honorsTriggerCount", 0, "P10Buff_Dot.OnFrame", "boolean", "identity");
                b.Number(n, "damageLayerFloor", 0, "P10Buff_Dot.OnFrame ExtraDamageBase", "count", "identity");
            }
            else b.Issue("BuffExecutionPending", path, "Handler not audited: " + d.GetType().FullName + "/" + d.TemplateKey);
            if (handler != null) b.Category(n, "buffHandler", handler, new[] { "LayerProperty", "TriggeredDamage", "StateFlags", "Marker", "IntervalDot" }, "Core Buff handler dispatch");
            if (handler == "TriggeredDamage" || handler == "IntervalDot")
                b.Edge(n, Resolve("buffSourceTag", string.IsNullOrEmpty(d.UniqueId) ? d.Id : d.UniqueId, path), "damageSourceTag");
            return n;
        }
    }
}
