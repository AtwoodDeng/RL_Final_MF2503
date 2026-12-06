using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using FrameSyncBattle;
using Game.Hotfix;

namespace P10Battle.Harness
{
    // Source inventory is audit-only. Incomplete mechanism sources MUST NOT become
    // an empty, apparently valid 128-vector. Python requires status=Complete.
    public static class V3DecisionSnapshot
    {
        public static object MechanismSources(FsBattleLogic battle, SemanticDecision semantic, object team,
            IEnumerable<BattleSkillSelectionItem> displayed = null)
        {
            var required = new SortedSet<string>(StringComparer.Ordinal);
            using var roster = JsonDocument.Parse(JsonSerializer.Serialize(team, LevelWire.Json));
            foreach (var unit in roster.RootElement.EnumerateArray())
                foreach (var key in unit.GetProperty("installedSkills").EnumerateArray()) required.Add(key.GetString());
            foreach (var key in semantic.TeamSkills) required.Add(key);
            var sources = new List<object>();
            foreach (var key in required)
            {
                var data = battle.DataService.GetSkillParameterData(key);
                sources.Add(new { key, found = data != null, parameterType = data?.GetType().FullName,
                    data = data == null ? (object)null : JsonSerializer.SerializeToElement(data, data.GetType(), LevelWire.Json) });
            }
            var graph = Mechanisms.MechanismSnapshotBuilder.Build(battle, semantic, team, displayed, null);
            return new {
                status = graph.Status, unsupported = graph.Unsupported,
                nodes = graph.Nodes, edges = graph.Edges, groups = graph.Groups,
                audit = new { installedSources = sources, selected = semantic.Selected,
                    candidateEffects = semantic.Candidates.Select(c => c.Effects).ToArray(),
                    banked = semantic.Banked, persistent = semantic.Persistent,
                    sourceOnly = true, conversion = graph.Audit,
                    notice = "Partial graph is diagnostic only until static/runtime coverage and capacities pass" }
            };
        }
    }
}
