using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using FrameSyncBattle;
using Game.Hotfix;

namespace P10Battle.Harness.Mechanisms
{
    public static class MechanismSnapshotBuilder
    {
        public static MechanismGraph Build(FsBattleLogic battle, SemanticDecision semantic, object team,
            IEnumerable<BattleSkillSelectionItem> displayed, object previousAudit)
        {
            var b = new MechanismGraphBuilder();
            var definitions = new MechanismDefinitionBuilder(b, battle.DataService, battle.P10DataService);
            var roots = new List<(int node, int group)>();
            var unitsBySlot = new Dictionary<int, FsUnitLogic>();
            var visibleCounters = MechanismPublicState.HeroHudCounters(battle, battle.EntityService.Units);
            using var roster = JsonDocument.Parse(JsonSerializer.Serialize(team, LevelWire.Json));
            foreach (var row in roster.RootElement.EnumerateArray())
            {
                int slot = row.GetProperty("slot").GetInt32();
                var entity = row.GetProperty("entityId");
                var unit = entity.ValueKind == JsonValueKind.Number
                    ? battle.EntityService.Units.FirstOrDefault(u => u.Id == entity.GetInt32()) : null;
                if (unit == null)
                {
                    b.Issue("MissingRuntimeState", "team[" + slot + "]", "Retained/removed roster instance requires stable snapshot");
                    continue;
                }
                unitsBySlot[slot] = unit;
                b.Try("team[" + slot + "].history", () => roots.Add((MechanismPublicState.History(b,
                    definitions.ForOwner(unit.HeroId, unit.Property.Get(FsUnitPropertyType.Star)), battle.DataService,
                    MechanismPublicState.OwnerSelections(unit), "team[" + slot + "].history", "OwnerOrdered"), slot)));
                foreach (var skill in unit.SkillHandler.GetSkills())
                {
                    string path = "team[" + slot + "].skills/" + skill.Key;
                    b.Try(path, () => {
                        int n = b.Node("SkillInstance", path); roots.Add((n, slot));
                        b.Edge(n, definitions.ForOwner(unit.HeroId, unit.Property.Get(FsUnitPropertyType.Star)).Skill(skill.SkillParamData, path), "definition");
                        MechanismPublicState.Counter(b, n, skill, visibleCounters, path);
                    });
                }
            }
            foreach (var host in battle.EntityService.Units.Where(u => u.IsTeamHost && u.TeamID == BattleUnitTeam.Player))
            {
                b.Try("teamHost.history", () => roots.Add((MechanismPublicState.History(b,
                    definitions.ForOwner(host.HeroId, host.Property.Get(FsUnitPropertyType.Star)), battle.DataService,
                    MechanismPublicState.OwnerSelections(host), "teamHost.history", "TeamHostOrdered"), 6)));
                foreach (var skill in host.SkillHandler.GetSkills())
                    b.Try("teamHost/" + skill.Key, () => {
                        int n = b.Node("SkillInstance", "teamHost/" + skill.Key); roots.Add((n, 6));
                        b.Edge(n, definitions.ForOwner(host.HeroId, host.Property.Get(FsUnitPropertyType.Star)).Skill(skill.SkillParamData, "teamHost/" + skill.Key), "definition");
                        MechanismPublicState.Counter(b, n, skill, visibleCounters, "teamHost/" + skill.Key);
                    });
            }

            var ownerContexts = unitsBySlot.ToDictionary(x => x.Key,
                x => (hero: x.Value.HeroId, star: x.Value.Property.Get(FsUnitPropertyType.Star)));

            var items = displayed?.ToArray();
            int? comboContext = null;
            if (semantic.EventPhase == "ComboCard")
                b.Try("Combo.Phase1", () => {
                    comboContext = MechanismComboBuilder.Direction(b, semantic.DirectionType, semantic.TargetType,
                        semantic.DirectionTargets, semantic.DirectionRarity, "Combo.Phase1");
                    roots.Add((comboContext.Value, 6));
                    b.Number(comboContext.Value, "comboRoundIndex", semantic.RoundIndex, "SemanticDecision.RoundIndex", "rounds");
                    b.Number(comboContext.Value, "comboRoundLimit", semantic.RoundLimit, "SemanticDecision.RoundLimit", "rounds");
                });
            for (int i = 0; i < semantic.Candidates.Count; i++)
            {
                int index = i;
                b.Try("candidate[" + i + "]", () => {
                    int root = b.Node("CandidateEffects", "candidate[" + index + "]"); roots.Add((root, 7 + index));
                    if (comboContext.HasValue) b.Edge(root, comboContext.Value, "conditionedOnComboDirection");
                    if (semantic.EventPhase == "ComboDirection")
                    {
                        var choice = semantic.Candidates[index];
                        b.Edge(root, MechanismComboBuilder.Direction(b, choice.DirectionType, choice.TargetType,
                            choice.Targets, choice.Rarity, "candidate[" + index + "].direction"), "offersComboDirection");
                    }
                    if (items != null && index < items.Length)
                    {
                        var data = battle.DataService.GetSkillSelectionData(items[index]);
                        if (data == null) throw new MechanismException("DanglingReference", "candidate", "Missing displayed card");
                        var targets = semantic.Candidates[index].Targets.Distinct().ToArray();
                        if (data.affectRange == SkillSelectionAffectRange.Self && targets.Length == 1 && unitsBySlot.TryGetValue(targets[0], out var owner))
                        {
                            b.Edge(root, definitions.ForOwner(owner.HeroId, owner.Property.Get(FsUnitPropertyType.Star)).Selection(data, "candidate[" + index + "]"), "selection");
                            int target = b.Node("RosterTarget", "candidate[" + index + "].owner");
                            b.Category(target, "rosterSlot", targets[0].ToString(), new[] { "0", "1", "2", "3", "4", "5" }, "SemanticCandidate.Targets");
                            b.Edge(root, target, "selectionOwner");
                        }
                        else b.Edge(root, definitions.Selection(data, "candidate[" + index + "]"), "selection");
                    }
                    foreach (var effect in semantic.Candidates[index].Effects)
                    {
                        // The displayed SelectionDefinition already includes these.
                        if (items != null && (effect.Kind == "SkillTemplate" || effect.Kind == "PropertyModify")) continue;
                        Effect(b, definitions, root, effect, "candidate[" + index + "]", ownerContexts);
                    }
                });
            }
            foreach (var pair in new[] { (10, semantic.Banked), (11, semantic.Persistent) })
                foreach (var effect in pair.Item2)
                    b.Try("group[" + pair.Item1 + "]", () => {
                        int n = b.Node(pair.Item1 == 10 ? "BankedEffect" : "PersistentInstance", "group[" + pair.Item1 + "]");
                        roots.Add((n, pair.Item1)); Effect(b, definitions, n, effect, "group[" + pair.Item1 + "]", ownerContexts);
                    });
            if (battle.GetSelectedSkillKeys().Count > 0)
            {
                b.Try("globalHistory", () => roots.Add((MechanismPublicState.History(b, definitions, battle.DataService,
                    battle.GetSelectedSkillKeys().OrderBy(x => x, StringComparer.Ordinal), "globalHistory", "GlobalMembership"), 6)));
                // Readiness for team-host history and the eligibility alias set is asserted once,
                // in configs/mechanism_pending.json#historyAndEligibility, instead of by a hardcoded
                // Issue here. One register, countable, or the count means nothing.
            }
            foreach (var item in semantic.Unsupported) b.Issue("UnsupportedDecision", "semantic", item);
            foreach (var root in roots)
            {
                var pending = new Stack<int>(); var seen = new HashSet<int>(); pending.Push(root.node);
                while (pending.Count > 0)
                {
                    int node = pending.Pop(); if (!seen.Add(node)) continue;
                    b.Group(node, root.group, node == root.node);
                    foreach (var edge in b.Graph.Edges.Where(e => e.Source == node && !e.Kind.EndsWith("Inverse", StringComparison.Ordinal)))
                        pending.Push(edge.Target);
                }
            }
            // Readiness is a decision recorded in the frozen contract, not a constant. A nonempty
            // graph is still not evidence of complete semantics: Finish() only reports Complete
            // when the field vocabulary fits the frozen contract, occupancy fits its capacities
            // and every blocker in mechanism_pending.json is marked verified.
            b.Finish(MechanismGate.Resolve());
            b.Graph.Audit = new { sourceInventory = previousAudit, diagnostics = b.Issues, sourceMap = b.Sources,
                registry = b.Registry.Export(), gate = b.Gate?.Describe() ?? "unfrozen",
                previewOnly = b.Graph.Status != "Complete",
                occupancy = new { nodes = b.Graph.Nodes.Count, edges = b.Graph.Edges.Count, groups = b.Graph.Groups.Count } };
            return b.Graph;
        }
        private static void Effect(MechanismGraphBuilder b, MechanismDefinitionBuilder definitions, int root, ChoiceEffect effect, string path,
            IReadOnlyDictionary<int, (int hero, int star)> ownerContexts)
        {
            int n = b.Node("EventEffect", path + "/" + effect.Kind); b.Edge(root, n, "eventEffect");
            b.Category(n, "eventEffectKind", effect.Kind,
                new[] { "PropertyModify", "Damage", "DeferredBuff", "EnemyAdd", "SkillTemplate", "SkillGrant", "TicketGain", "Hidden", "SkillOffer", "FightInsert", "ItemDrop" }, "ChoiceEffect.Kind");
            b.Category(n, "effectSlot", effect.Slot, new[] { "Main", "Secondary", "Positive", "Negative", "Reward", "Risk" }, "ChoiceEffect.Slot");
            b.Category(n, "effectCondition", effect.Condition, new[] { "Always", "Success", "Failure" }, "ChoiceEffect.Condition");
            b.Category(n, "effectTiming", effect.Timing, new[] { "Immediate", "NextFight", "FutureFights", "Settlement" }, "ChoiceEffect.Timing");
            foreach (int target in effect.Targets)
            {
                if (target < 0 || target >= 6) throw new MechanismException("InvalidTarget", path, "Roster target out of bounds");
                int t = b.Node("RosterTarget", path + ".targets");
                b.Category(t, "rosterSlot", target.ToString(), new[] { "0", "1", "2", "3", "4", "5" }, "ChoiceEffect.Targets");
                b.Edge(n, t, "target");
            }
            switch (effect.Kind)
            {
                case "PropertyModify":
                    var property = Enum.Parse<FsUnitPropertyType>(effect.Property);
                    var cfg = new FsUnitPropertyModifyConfig { modifiers = new[] { new FsUnitPropertyModify {
                        Property = property, OpType = (NumericOperation)(effect.Operation ?? throw new MechanismException("MalformedConfig", path, "Missing operation")),
                        Lv = (FsPropertyLevel)(int)effect.Level, Value = checked((int)effect.Value) } } };
                    b.Edge(n, definitions.Config.Property(cfg, path), "effect"); break;
                case "Damage":
                    b.Edge(n, definitions.Config.Damage(new P10DamageProp { VarPct = checked((int)effect.Value),
                        PropType = (P10PropType)(int)effect.Parameters["damageBasis"], DmgCnt = (int)effect.Parameters["damageCount"],
                        DamageType = (FsDamageType)(int)effect.Parameters["damageType"], Tags = (FsDamageInfoTag)(int)effect.Parameters["damageTags"] }, path), "effect"); break;
                case "TicketGain": b.Number(n, "ticketGain", effect.Value, "ChoiceEffect.Value", "tickets"); break;
                case "SkillOffer": case "FightInsert": MechanismScoutRules.Export(b, n, effect, path); break;
                case "DeferredBuff":
                    b.Number(n, "remainingBattles", effect.Duration, "ChoiceEffect.Duration", "battles");
                    if (!int.TryParse(effect.Scope, NumberStyles.Integer, CultureInfo.InvariantCulture, out int scope))
                        throw new MechanismException("UnknownEnum", path, "Unparseable persistent scope " + effect.Scope);
                    b.Category(n, "persistentScope", PersistentStateSnapshot.ScopeName(scope),
                        PersistentStateSnapshot.ScopeDomain, "BuffCache.Entry.Scope (0 none/1 ally/2 enemy/3 all)");
                    b.Edge(n, definitions.Resolve("buff", effect.Reference, path), "deferredBuff"); break;
                case "SkillTemplate":
                    if (!effect.MechanismSource.HasValue) throw new MechanismException("MissingRuntimeState", path, "Only hash reference; original selection effect missing");
                    MechanismOwnerBinding.ForSingleTarget(definitions, effect.Targets, ownerContexts, path)
                        .Template(n, effect.MechanismSource.Value, "effect", path); break;
                case "Hidden": break;
                default: b.Issue("EventEffectPending", path, effect.Kind); break;
            }
        }
    }
}
