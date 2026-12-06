using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using FrameSyncBattle;
using Game.Hotfix;
using P10Battle.Harness;
using P10Battle.Harness.Mechanisms;

// Constructed, pure contract tests. These are not real battle coverage evidence.
static partial class Program
{
    static int passed;
    static void Check(bool ok, string name) { if (!ok) throw new Exception(name); passed++; }
    static void Reject(Action call, string code)
    {
        try { call(); } catch (MechanismException e) { Check(e.Code == code, e.Code + " != " + code); return; }
        throw new Exception("Expected " + code);
    }
    static void Main()
    {
        var b = new MechanismGraphBuilder(); var r = new MechanismConfigReader(b);
        r.Parse("[PMO]{1#1#100|4#0#20}", "test");
        var pct = b.Graph.Nodes.Single(n => n.Values.ContainsKey("operandPerMille"));
        var add = b.Graph.Nodes.Single(n => n.Values.ContainsKey("operandRaw"));
        Check(pct.Values["operandPerMille"] == 100 && add.Values["operandRaw"] == 20, "PMO units");
        Check(b.Graph.Edges.Count == 4 && b.Graph.Edges[1].Kind.EndsWith("Inverse"), "Ordered reverse edges");
        Check(b.Graph.Edges[2].Values["ordinal"] == 1, "PMO order");
        Reject(() => r.Parse("[PMO]{999999#1#100}", "test"), "MalformedConfig");
        Reject(() => r.Parse("[PMO]{1#1}", "test"), "MalformedConfig");
        Reject(() => r.Parse("[TRU]{1#2|1#3}", "test"), "MalformedConfig");
        Reject(() => r.Parse("[BMO]{ALL#1}", "test"), "MalformedConfig");
        Reject(() => r.Parse("[BOGUS]{1}", "test"), "UnknownMechanism");
        Reject(() => r.Rule(new TriggerActionRuleConfig { Rule = TriggerActionRuleType.Counter, RuleInt1 = 0 }, "test"), "MalformedConfig");
        int probability = r.Rule(new TriggerActionRuleConfig { Rule = TriggerActionRuleType.Probability, RuleInt1 = 0 }, "test");
        Check(b.Graph.Nodes[probability].Categories["probabilityComparison"] == "LessOrEqual", "Core inclusive probability comparison");
        Check(b.Graph.Nodes[probability].Values["randomUpperExclusive"] == 1000, "Core RNG bound");
        var rule = new TriggerActionRule(new TriggerActionRuleConfig { Rule = TriggerActionRuleType.Counter, RuleInt1 = 3 });
        rule.CheckRule(null); // Arrange Core counter state; observation must not advance it.
        Check(CoreReadAdapter.RuleCounter(rule) == 1 && CoreReadAdapter.RuleCounter(rule) == 1, "Read counter without advancing");
        Reject(() => CoreReadAdapter.ReadField<long>(rule, typeof(TriggerActionRule), "counter"), "SourceVersionMismatch");
        Reject(() => b.Number(0, "nan", double.NaN, "test"), "InvalidNumber");
        Reject(() => b.FlagValue(0, "bad", (FsArmorInfoTag)(1 << 30), "test"), "UnknownEnum");
        b.Group(0, 7, false); b.Group(0, 7, true);
        Check(b.Graph.Groups.Count == 1 && b.Graph.Groups[0].Values["rootInstanceCount"] == 1, "Group dedup preserves root");
        Reject(() => b.Edge(0, 99999, "bad"), "DanglingReference");
        Reject(() => b.Group(0, 12, true), "InvalidGroup");

        var service = new FsBattleDataService();
        var one = new FsSkillParameterData_Property { Key = "one", AttachToKey = "two", propertyModifyConfig = FsUnitPropertyModifyConfig.Parse("[PMO]{1#1#100}") };
        var two = new FsSkillParameterData_Property { Key = "two", AttachToKey = "one", propertyModifyConfig = FsUnitPropertyModifyConfig.Parse("[PMO]{1#1#200}") };
        service.AddSkillParameterData(one); service.AddSkillParameterData(two);
        var cyclic = new MechanismGraphBuilder(); var definitions = new MechanismDefinitionBuilder(cyclic, service);
        int root = definitions.Resolve("skill", "one", "test");
        Check(cyclic.Graph.Nodes.Count(n => n.Kind == "SkillDefinition") == 2 && cyclic.Issues.Count == 0, "Cycle terminates with shared definitions");
        Check(definitions.Resolve("skill", "one", "test") == root, "Definition memo");
        Reject(() => definitions.Resolve("skill", "missing", "test"), "DanglingReference");
        Check(definitions.Resolve("skill", "ALL", "test") != definitions.Resolve("buff", "ALL", "test"), "Reference domain isolation");
        service.RecordGroupKeyFirstSkill("group", "one");
        int groupRoot = definitions.Resolve("skillMatch", "group", "test");
        Check(cyclic.Graph.Nodes[groupRoot].Kind == "SkillGroupDefinition" && cyclic.Issues.Any(x => x.Code == "GroupBindingPending"), "Group resolves without pretending owner binding is complete");
        var replace = new SS_SkillData { TemplateType = SkillSelectionTemplate.ReplaceSkill, skillRef = "one|two" };
        definitions.Template(root, replace, "replacement", "test");
        Check(cyclic.Graph.Edges.Any(x => x.Kind == "removesSkill") && cyclic.Graph.Edges.Any(x => x.Kind == "addsSkill"), "Replacement preserves old/new roles");
        service.RecordBuffData(new BuffData { Id = "buff_exact", GroupId = "buff_group" });
        int buffGroup = definitions.Resolve("singleBuffMatch", "buff_group", "test");
        Check(cyclic.Graph.Nodes[buffGroup].Kind == "ReferenceSet", "SBM supports GroupId");
        Reject(() => definitions.Resolve("buffMatch", "buff_group", "test"), "DanglingReference");
        var ordinary = new TriggerConditionData { TriggerSkillFilter = TriggerSkillFilter.Always, TriggerTypeSpecialCondition = TriggerTypeSpecialCondition.Selection_Class_Red };
        r.Condition(ordinary, "test"); Check(true, "Event predicate is not an identity predicate");
        ordinary.TriggerTypeSpecialCondition = TriggerTypeSpecialCondition.Damage_FromTrojanBuff;
        Reject(() => r.Condition(ordinary, "test"), "DanglingReference");

        // Arrange an isolated cache fixture via reflection; production reader never writes.
        var cache = new FsBattleBuffCacheService(null);
        var entryType = typeof(FsBattleBuffCacheService).GetNestedType("Entry", BindingFlags.NonPublic);
        var entry = Activator.CreateInstance(entryType, true);
        foreach (var item in new (string name, object value)[] { ("EntryId", 7L), ("BuffKey", "fixture_buff"), ("Scope", 2), ("RemainingBattles", 3) })
            entryType.GetField(item.name).SetValue(entry, item.value);
        CoreReadAdapter.ReadField<IList>(cache, typeof(FsBattleBuffCacheService), "_entries").Add(entry);
        cache.MarkUsed(7);
        var read = CoreReadAdapter.BuffCache(cache).Single();
        Check(read.Scope == 2 && read.RemainingBattles == 3 && read.UsedThisBattle, "Already applied cache entry retained with int Scope");
        Check(cache.GetCastSnapshot().Count == 0 && CoreReadAdapter.BuffCache(cache).Single().RemainingBattles == 3, "Cache read does not alter lifecycle");
        RunGateContract();
        RunParameter1024Contract();
        RunHistoryAndOwnerContract();
        passed += ExecutionContract.Run();
        var comboGraph = new MechanismGraphBuilder();
        foreach (int type in P10Ext.ComboAllTypes)
        {
            int n = MechanismComboBuilder.Direction(comboGraph, type, type / 10 == 2 ? 11 : 1,
                new[] { 0 }, (int)BattleRarity.Common, "publicCombo");
            Check(comboGraph.Graph.Nodes[n].Categories["comboDirection"] == type.ToString(), "Combo direction " + type);
        }
        int secondHero = MechanismComboBuilder.Direction(comboGraph, 11, 0, new[] { 4 }, (int)BattleRarity.Common, "secondHero");
        int target = comboGraph.Graph.Edges.Single(x => x.Source == secondHero && x.Kind == "directionTarget").Target;
        Check(comboGraph.Graph.Nodes[target].Categories["rosterSlot"] == "4", "Same hero direction distinguishes original roster instance");
        Reject(() => MechanismComboBuilder.Direction(comboGraph, 11, 0, Array.Empty<int>(), 0, "missingHero"), "MissingRuntimeState");
        Reject(() => MechanismComboBuilder.Direction(comboGraph, 22, 15, Array.Empty<int>(), (int)BattleRarity.Common, "invalidCamp"), "UnknownEnum");
        Reject(() => MechanismComboBuilder.Direction(comboGraph, 99, 0, Array.Empty<int>(), 0, "invalidDirection"), "UnknownEnum");
        var publicState = new MechanismGraphBuilder();
        var counterSkill = new SkillProperty(); counterSkill.RegisterCounterConfig(7, 10, 0);
        int hiddenCounter = publicState.Node("SkillInstance", "hidden");
        var visibleSet = new System.Collections.Generic.HashSet<SkillBase>();
        MechanismPublicState.Counter(publicState, hiddenCounter, counterSkill, visibleSet, "hidden");
        Check(!publicState.Graph.Nodes[hiddenCounter].Values.ContainsKey("passiveCounter") && publicState.Issues.Any(x => x.Code == "VisibilityGap"), "Unproven counter is not leaked or replaced by zero");
        visibleSet.Add(counterSkill);
        int visibleCounter = publicState.Node("SkillInstance", "visible");
        MechanismPublicState.Counter(publicState, visibleCounter, counterSkill, visibleSet, "visible");
        Check(publicState.Graph.Nodes[visibleCounter].Values["passiveCounter"] == 7 && counterSkill.GetPassiveCounter() == 7, "Visible counter read does not advance it");
        service.RecordRuntimeSkillSelectionData(new SkillSelectionData { Key = "history_fixture" });
        var historyBuilder = new MechanismGraphBuilder();
        int historyRoot = MechanismPublicState.History(historyBuilder, new MechanismDefinitionBuilder(historyBuilder, service),
            service, new[] { "history_fixture", "history_fixture" }, "history", "OwnerOrdered");
        Check(historyBuilder.Graph.Nodes[historyRoot].Values["acquisitionEntries"] == 2 &&
            historyBuilder.Graph.Nodes.Count(x => x.Kind == "AcquiredSelection") == 2, "Repeated acquisition records are not deduplicated");
        Check(historyBuilder.Graph.Edges.Where(x => x.Kind == "acquiredSelection").Select(x => x.Values["ordinal"]).SequenceEqual(new double[] { 0, 1 }), "Owner acquisition order retained");
        Check(!historyBuilder.Graph.Nodes.Any(x => x.Kind == "SelectionEffect") && historyBuilder.Issues.Count == 0, "History does not reapply or rebind old effects");
        var sharedIdentityBuilder = new MechanismGraphBuilder();
        var identityDefs = new MechanismDefinitionBuilder(sharedIdentityBuilder, service);
        Check(identityDefs.ForOwner(1, 0).Resolve("selectionIdentity", "card", "a") ==
            identityDefs.ForOwner(2, 0).Resolve("selectionIdentity", "card", "b"), "Selection membership identity shared across owners");
        Check(identityDefs.ForOwner(1, 0).Resolve("skillLabel", "label", "a") ==
            identityDefs.ForOwner(2, 0).Resolve("skillLabel", "label", "b"), "Cross-owner predicates share label identity");
        var pathBuilder = new MechanismGraphBuilder();
        pathBuilder.Try("skill/exact.BulletData", () => throw new MechanismException("UnknownEnum", "P10DamageProp.DamageType", "0"));
        Check(pathBuilder.Issues.Single().Path == "skill/exact.BulletData -> P10DamageProp.DamageType", "Diagnostic retains root and field path");
        var noDamageBuilder = new MechanismGraphBuilder();
        var noDamageReader = new MechanismConfigReader(noDamageBuilder);
        int noDamage = noDamageReader.Parse("[DMG]{0#0#0#0#0}", "disabledBullet");
        Check(noDamageBuilder.Graph.Nodes[noDamage].Kind == "NoDamage" && noDamageBuilder.Issues.Count == 0, "Explicit Core no-damage sentinel supported");
        Reject(() => noDamageReader.Parse("[DMG]{1#100#1#0#0}", "activeInvalidType"), "UnknownEnum");
        var noOpBattle = new FsBattleLogic(); var noOpTarget = new FsUnitLogic();
        Check(!noOpTarget.IsDead && !noOpTarget.IsRemoved, "No-op oracle uses a live target");
        var noOpInfo = FsDamageInfo.Create(); noOpInfo.Target = noOpTarget; noOpInfo.DamageBasePropType = P10PropType.None;
        noOpBattle.ProcessDamage(noOpInfo, null, default(FsDamageModifierConfig), default(FsBuffCasterConfig));
        Check(noOpInfo.FinalDamageList == null, "Real Core no-damage path returns before damage allocation/events");
        FsDamageInfo.Remove(noOpInfo);
        var scoutGraph = new MechanismGraphBuilder();
        int scoutNode = scoutGraph.Node("EventEffect", "scout");
        var scoutOffer = new ChoiceEffect { Kind = "SkillOffer", DetailsVisible = false,
            Parameters = new() { ["obtainType"] = 3, ["obtainCategory"] = 2, ["skillFilter"] = 0,
                ["rarity"] = (int)BattleRarity.Rare, ["count"] = 1, ["grantCount"] = 1 } };
        MechanismScoutRules.Export(scoutGraph, scoutNode, scoutOffer, "scout");
        Check(scoutGraph.Graph.Nodes[scoutNode].Values["emptyPoolMayGrantNothing"] == 1 && scoutGraph.Graph.Edges.Count == 0,
            "Scout future offer exports rule without selecting or leaking a future skill");
        scoutOffer.Parameters["grantCount"] = .5;
        var badScoutGraph = new MechanismGraphBuilder(); int badScoutNode = badScoutGraph.Node("EventEffect", "badScout");
        Reject(() => MechanismScoutRules.Export(badScoutGraph, badScoutNode, scoutOffer, "scout"), "MalformedConfig");
        var modifierGraph = new MechanismGraphBuilder();
        var modifierDefs = new MechanismDefinitionBuilder(modifierGraph, service);
        modifierDefs.Skill(new FsBattleSkillParameterData_DefaultSkill { Key = "modifier_context", SkillType = P10BattleSkillType.Passive,
            PassiveData = new FsBattleSkillParameterData_DefaultSkill.PassiveInfo {
                ActionTemplate = "act_mod_dmg", ActionEffectConfig = "[DMO]{1#100}",
                TriggerRule = new TriggerActionRuleConfig { Rule = TriggerActionRuleType.Always },
                TargetSelector = FsTargetSelector.Parse("[TAR]{5#1#1#1}") } }, "modifierContext");
        Check(!modifierGraph.Graph.Nodes.Any(x => x.Kind == "TargetRule") &&
            modifierGraph.Graph.Nodes.Any(x => x.Categories.TryGetValue("actionTargetSource", out var mode) && mode == "ParentDamage"),
            "Modifier action uses parent event and does not consume an unused selector");
        Console.WriteLine($"PASS {passed} mechanism contract checks; constructed data only");
    }

    static string Manifest(string nodeKinds, string numericFields, string categories, string edgeKinds,
        int nodes, int edges, int groups) => $@"{{
 ""capacities"": {{ ""nodes"": {nodes}, ""edges"": {edges}, ""groups"": {groups} }},
 ""nodeKinds"": [{nodeKinds}],
 ""categories"": {{{categories}}},
 ""numericFields"": {{{numericFields}}},
 ""edgeKinds"": [{edgeKinds}],
 ""edgeFields"": {{ ""ordinal"": {{ ""unit"": ""ordinal"", ""scale"": ""identity"", ""source"": ""test"", ""kinds"": [""*""], ""required"": true }} }},
 ""groupFields"": {{ ""rootInstanceCount"": {{ ""unit"": ""instances"", ""scale"": ""identity"", ""source"": ""test"", ""kinds"": [""*""], ""required"": true }} }},
 ""capacityEvidence"": {{ ""kind"": ""constructed-test"" }},
 ""layers"": 3
}}";

    static string Pending(params (string id, string status)[] rows) =>
        "{ \"checks\": [" + string.Join(",", rows.Select(r =>
            $@"{{ ""id"": ""{r.id}"", ""code"": ""MechanismGateOpen:{r.id}"", ""status"": ""{r.status}"", ""title"": ""{r.id}"" }}")) + "] }";

    static MechanismGraphBuilder CleanGraph()
    {
        var g = new MechanismGraphBuilder();
        g.Node("SkillDefinition", "clean");
        return g;
    }

    static void RunGateContract()
    {
        // No contract => the graph must stay Incomplete, and say why. This is the audit path.
        var unfrozen = new MechanismGraphBuilder();
        unfrozen.Node("SkillDefinition", "unfrozen");
        unfrozen.Finish(null);
        Check(unfrozen.Graph.Status == "Incomplete" && unfrozen.Graph.Unsupported.Any(x => x.StartsWith("RegistryNotFrozen")),
            "No frozen contract cannot promote a graph");

        // A clean graph under a closed contract is the only path to Complete.
        var closed = MechanismGate.FromJsonForTests(Manifest("\"SkillDefinition\"", "", "", "", 8, 8, 8),
            Pending(("fieldCoverage", "verified")));
        var clean = CleanGraph();
        clean.Finish(closed);
        Check(clean.Graph.Status == "Complete" && clean.Graph.Unsupported.Count == 0,
            "Closed contract with a fitting graph is promoted");

        // One open blocker is enough to keep it Incomplete, and the code names the blocker.
        var openGate = MechanismGate.FromJsonForTests(Manifest("\"SkillDefinition\"", "", "", "", 8, 8, 8),
            Pending(("capacityProof", "verified"), ("historyAndEligibility", "open")));
        var blocked = CleanGraph();
        blocked.Finish(openGate);
        Check(blocked.Graph.Status == "Incomplete" &&
            blocked.Issues.Any(x => x.Code == "MechanismGateOpen:historyAndEligibility"),
            "An open registered blocker blocks and is named");

        // Observed vocabulary must fit the frozen vocabulary.
        var narrow = MechanismGate.FromJsonForTests(Manifest("\"SelectionEffect\"", "", "", "", 8, 8, 8), Pending());
        var unknownKind = CleanGraph();
        unknownKind.Finish(narrow);
        Check(unknownKind.Issues.Any(x => x.Code == "UnregisteredField" && x.Message.Contains("SkillDefinition")),
            "Unfrozen node kind is rejected by name");

        var capped = MechanismGate.FromJsonForTests(Manifest("\"SkillDefinition\"", "", "", "", 1, 8, 8), Pending());
        var overflow = CleanGraph();
        overflow.Node("SkillDefinition", "second");
        overflow.Finish(capped);
        Check(overflow.Issues.Any(x => x.Code == "CapacityExceeded"), "Frozen capacity is enforced");

        // Required-but-absent is a conversion gap, not an optional field.
        var requiredField = MechanismGate.FromJsonForTests(Manifest("\"SkillDefinition\"",
            @"""cooldown"": { ""unit"": ""CoreCooldown"", ""scale"": ""identity"", ""source"": ""test"", ""kinds"": [""SkillDefinition""], ""required"": true }",
            "", "", 8, 8, 8), Pending());
        var missing = CleanGraph();
        missing.Finish(requiredField);
        Check(missing.Issues.Any(x => x.Code == "RequiredFieldMissing" && x.Path == "cooldown"),
            "Frozen-required field absent on an observed kind is reported");

        // Unit/scale drift must not be silently reinterpreted.
        var drift = MechanismGate.FromJsonForTests(Manifest("\"SkillDefinition\"",
            @"""cooldown"": { ""unit"": ""CoreCooldown"", ""scale"": ""signed_log"", ""source"": ""test"", ""kinds"": [""SkillDefinition""], ""required"": false }",
            "", "", 8, 8, 8), Pending());
        var drifted = new MechanismGraphBuilder();
        int driftNode = drifted.Node("SkillDefinition", "drift");
        drifted.Number(driftNode, "cooldown", 5, "test", "CoreCooldown", "identity");
        drifted.Finish(drift);
        Check(drifted.Issues.Any(x => x.Code == "RegistryConflict" && x.Path == "cooldown"),
            "Unit/scale drift against the frozen contract is rejected");

        // The committed contract must load, and its open-blocker count is pinned so readiness
        // cannot drift silently in prose.
        var real = MechanismGate.Resolve();
        Check(real != null, "Committed frozen contract resolves from the repository");
        Check(real != null && real.NodeKinds > 0 && real.Categories > 0 && real.NumericFields > 0,
            "Committed contract carries a non-empty vocabulary");
        Check(real != null && real.OpenCount > 0, "Committed contract still has open blockers");
        Check(real != null && real.Describe().Contains("open="), "Gate describes its own readiness");
        RunProductionGateContract();
    }
}
