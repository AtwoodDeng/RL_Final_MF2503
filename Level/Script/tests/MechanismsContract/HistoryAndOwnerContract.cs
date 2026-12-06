using System;
using System.Collections.Generic;
using System.Linq;
using FrameSyncBattle;
using P10Battle.Harness.Mechanisms;

static partial class Program
{
    static void RunHistoryAndOwnerContract()
    {
        var data = new FsBattleDataService();
        data.RecordRuntimeSkillSelectionData(new SkillSelectionData { Key = "picked" });
        var g = new MechanismGraphBuilder(); var defs = new MechanismDefinitionBuilder(g, data);
        var host = new FsUnitLogic();
        // Test fixture only: production code reads the existing Core ledger.
        var handler = new SkillHandler(host);
        typeof(FsUnitLogic).GetProperty("SkillHandler").SetValue(host, handler);
        handler.SkillSelectionKeys.Add("picked"); handler.SkillSelectionKeys.Add("picked");
        int history = MechanismPublicState.History(g, defs, data, MechanismPublicState.OwnerSelections(host), "host", "TeamHostOrdered");
        Check(g.Graph.Nodes[history].Categories["historyScope"] == "TeamHostOrdered", "Team host history is separate from global membership");
        Check(g.Graph.Edges.Where(x => x.Source == history && x.Kind == "acquiredSelection").Select(x => x.Values["ordinal"]).SequenceEqual(new double[] { 0, 1 }),
            "Host repeated acquisitions preserve order");
        Check(g.Graph.Nodes.Where(x => x.Kind == "AcquiredSelection").All(x => x.Values.ContainsKey("recordedAcquisition") && !x.Values.ContainsKey("alreadyApplied")),
            "Ledger is not mislabeled as successful effect settlement");
        Check(handler.SkillSelectionKeys.Count == 2 && handler.GetSkills().Count == 0, "History export does not grant skills or alter the ledger");

        data.AddSkillParameterData(new FsSkillParameterData_Property { Key = "heroA", GroupKey = "shared" });
        data.AddSkillParameterData(new FsSkillParameterData_Property { Key = "heroB", GroupKey = "shared" });
        data.RecordGroupKeyFirstSkill("shared", "heroA");
        data.RecordHeroStarGroupSkill("shared", 1011001, 1, "heroA");
        data.RecordHeroStarGroupSkill("shared", 1011002, 2, "heroB");
        var owners = new Dictionary<int, (int hero, int star)> { [0] = (1011001, 1), [3] = (1011002, 2) };
        var a = MechanismOwnerBinding.ForSingleTarget(defs, new[] { 0 }, owners, "rewardA");
        var b = MechanismOwnerBinding.ForSingleTarget(defs, new[] { 3 }, owners, "rewardB");
        int ga = a.Resolve("skillGroup", "shared", "rewardA"), gb = b.Resolve("skillGroup", "shared", "rewardB");
        int Child(int id) => g.Graph.Edges.Single(x => x.Source == id && x.Kind == "resolvedGroupSkill").Target;
        Check(ga != gb && Child(ga) != Child(gb), "Same group binds different hero/star variants independently");
        Check(Child(ga) == a.Resolve("skill", data.ResolveSkillKeyByGroup("shared", 1011001, 1), "oracleA") &&
              Child(gb) == b.Resolve("skill", data.ResolveSkillKeyByGroup("shared", 1011002, 2), "oracleB"), "Group binding agrees with real Core resolver");
        Check(ReferenceEquals(a, MechanismOwnerBinding.ForSingleTarget(defs, new[] { 0, 0 }, owners, "repeat")), "Duplicate same-target labels do not create a second owner");
        Reject(() => MechanismOwnerBinding.ForSingleTarget(defs, new[] { 5 }, owners, "absent"), "MissingRuntimeState");
        Reject(() => MechanismOwnerBinding.ForSingleTarget(defs, new[] { 6 }, owners, "bad"), "InvalidTarget");
        var unbound = MechanismOwnerBinding.ForSingleTarget(defs, new[] { 0, 3 }, owners, "multi");
        unbound.Resolve("skillGroup", "shared", "multi");
        Check(g.Issues.Any(x => x.Code == "GroupBindingPending"), "Multiple recipients cannot silently become the first recipient");

        foreach (string config in new[] { "", " § | ", "A|B", " SS_A | B ", "SS_A", "SS_" })
        foreach (var picked in new[] { Array.Empty<string>(), new[] { "A" }, new[] { "SS_A" }, new[] { "A", "B" }, new[] { "SS_A", "B" } })
        {
            var graph = new MechanismGraphBuilder();
            var identities = new Dictionary<(string, string), int>();
            var def = new MechanismDefinitionBuilder(graph, data, identityNodes: identities);
            int root = graph.Node("SelectionDefinition", "prerequisites");
            MechanismSelectionPrerequisites.Export(graph, def, root, config, true, "parentSkill");
            var pickedNodes = identities.Where(x => picked.Contains(x.Key.Item2)).Select(x => x.Value).ToHashSet();
            bool Matched(int node) => pickedNodes.Contains(node) ||
                (graph.Graph.Nodes[node].Kind == "SelectionMembershipRule" && graph.Graph.Edges
                    .Where(e => e.Source == node && e.Kind == "matchesPickedSelection").Any(e => pickedNodes.Contains(e.Target)));
            bool graphResult = graph.Graph.Edges.Where(e => e.Source == root && e.Kind == "requiresAllPickedSelection").All(e => Matched(e.Target));
            bool coreResult = P10Ext.HasClassSelectionParentSsPicked(new ClassSelectionData { parentSkill = config }, picked);
            Check(graphResult == coreResult, "Class prerequisite graph agrees with Core: " + config + "/" + string.Join(",", picked));
        }
        var exact = new MechanismGraphBuilder(); var exactDefs = new MechanismDefinitionBuilder(exact, data);
        int selection = exactDefs.Selection(new SkillSelectionData { Key = "child", parentSelection = " SS_A | § | B " }, "child");
        Check(exact.Graph.Nodes.Count(x => x.Kind == "SelectionDefinition") == 1 && !exact.Graph.Nodes.Any(x => x.Kind == "SelectionMembershipRule"),
            "parentSelection is exact global membership, not recursive effect expansion or SS alias matching");
        Check(exact.Graph.Edges.Count(x => x.Source == selection && x.Kind == "requiresAllPickedSelection") == 2 && exact.Issues.Count == 0,
            "parentSelection trims whitespace and ignores placeholders");
    }
}
