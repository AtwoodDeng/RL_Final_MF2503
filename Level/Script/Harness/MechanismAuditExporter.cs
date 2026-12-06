using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using FrameSyncBattle;
using Game.Hotfix;

namespace P10Battle.Harness.Mechanisms
{
    public static class MechanismAuditExporter
    {
        public static object Export(FsBattleDataService service, string dataFingerprint, P10DataService p10 = null,
            IEnumerable<DRP10BattleSkillParameter> sourceRows = null)
        {
            var b = new MechanismGraphBuilder();
            var definitions = new MechanismDefinitionBuilder(b, service, p10);
            var roots = new List<object>();
            var failedKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var skill in service.GetAllSkillParameterData().OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                int start = b.Issues.Count, node = -1;
                b.Try("skill/" + skill.Key, () => node = definitions.Skill(skill, "skill/" + skill.Key));
                if (b.Issues.Count > start) failedKeys.Add(skill.Key);
                roots.Add(new { domain = "skill", key = skill.Key, heroId = skill.HeroId,
                    type = skill.GetType().FullName, node, newDiagnostics = b.Issues.Count - start,
                    sourceDefinition = b.Issues.Count > start ? JsonSerializer.SerializeToElement(skill, skill.GetType(), LevelWire.Json) : (JsonElement?)null });
            }
            foreach (var selection in service.GetAllSkillSelectionDatas().OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                int start = b.Issues.Count, node = -1;
                b.Try("selection/" + selection.Key, () => node = definitions.Selection(selection, "selection/" + selection.Key));
                roots.Add(new { domain = "selection", key = selection.Key, node, newDiagnostics = b.Issues.Count - start });
            }
            // This is a conservative catalog inventory, not scoped reachability or
            // proof of bounds on runtime instances. Never export it as a train schema.
            return new { version = "mechanism_inventory_v1", status = "Incomplete", dataFingerprint,
                scope = "all loaded skill parameters and selections; runtime/event/12-Hero closure not certified",
                roots, diagnostics = b.Issues, registry = b.Registry.Export(), sourceMap = b.Sources,
                rawFailureSources = sourceRows?.Where(x => failedKeys.Contains(x.Key)).Select(x => new {
                    x.Key, x.HeroId, x.Name, x.DamageCfg, x.DamageCfgSec, x.ActionEffectConfig,
                    x.ActionTargetSelector, x.TargetSelectorCfg, x.TargetSelectorCfgSec }),
                nodes = b.Graph.Nodes, edges = b.Graph.Edges,
                pending = new[] { "Scoped event/hero reachability", "Runtime visibility/history", "Capacity proof", "Core effect verification" } };
        }
    }
}
