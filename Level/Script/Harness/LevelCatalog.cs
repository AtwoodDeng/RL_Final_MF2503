using System;
using System.Collections.Generic;
using System.Linq;
using Game.Hotfix;
using FrameSyncBattle;

namespace P10Battle.Harness
{
    internal static class LevelCatalog
    {
        // Runtime event handles are signed 32-bit aliases; table IDs may be long.
        // Export the original ID so static reachability doesn't lose 61xxxxxxxx rows.
        private static long FullEventId(int mechanism, int handle)
        {
            IEnumerable<long> ids;
            switch (mechanism)
            {
                case 1: ids = StandaloneDataTables.Get<DRP10BattleEventFight>().Select(x => x.Id); break;
                case 2: ids = StandaloneDataTables.Get<DRP10BattleEventAdventure>().Select(x => x.Id); break;
                case 3: ids = StandaloneDataTables.Get<DRP10BattleEventStat>().Select(x => x.Id); break;
                case 4: ids = StandaloneDataTables.Get<DRP10BattleEventLoot>().Select(x => x.Id); break;
                case 5: ids = StandaloneDataTables.Get<DRP10BattleEventScout>().Select(x => x.Id); break;
                case 6: ids = StandaloneDataTables.Get<DRP10BattleEventPact>().Select(x => x.Id); break;
                case 8: ids = StandaloneDataTables.Get<DRP10BattleEventCombo>().Select(x => x.Id); break;
                default: return handle;
            }
            var matches = ids.Where(id => unchecked((int)id) == handle).ToArray();
            if (matches.Length != 1) throw new InvalidOperationException($"Event alias missing or ambiguous: {mechanism}/{handle}");
            return matches[0];
        }

        public static object Export(string fingerprint, FsBattleDataService service, P10BattleSetting setting)
        {
            var maps = StandaloneDataTables.Get<DRMapLevel>();
            var events = StandaloneDataTables.Get<DRP10BattleEvent>().ToDictionary(x => x.Id);
            var fights = StandaloneDataTables.Get<DRP10BattleEventFight>();
            var testStages = new[] {
                662111, 663111, 664111, 662210, 663210, 664210,
                // 66 + series + wave count + version: five pure-event stages and two regional suites.
                661301, 662301, 663301, 664301, 665301,
                667401, 667501, 667601, 668401, 668501, 668601
            };
            var stages = StandaloneDataTables.Get<DRBigMapLevel>().Where(x => (x.Stage >= 120101 && x.Stage <= 120114) || testStages.Contains(x.Stage)).Select(stage => {
                var warnings = new List<string>();
                var levels = maps.Where(x => x.Stage == stage.Stage).ToArray(); // Preserve runtime table order.
                var byId = levels.ToDictionary(x => x.Id);
                var visited = new HashSet<long>();
                long next = stage.HeadLevel;
                while (next > 0)
                {
                    if (!visited.Add(next)) { warnings.Add("HeadLevel/NextId cycle at " + next); break; }
                    if (!byId.TryGetValue(next, out var row)) { warnings.Add("Chain points outside this stage: " + next); break; }
                    next = row.NextId;
                }
                if (levels.Any(x => !visited.Contains(x.Id))) warnings.Add("Table-order levels and HeadLevel/NextId reachability differ");
                var reachable = new Dictionary<long, DRP10BattleEventFight>();
                var waves = levels.Select(level => {
                    var choices = new List<object>();
                    foreach (var group in (level.EventGroupId ?? "").Split('|').Where(x => !string.IsNullOrWhiteSpace(x)))
                    {
                        if (!long.TryParse(group, out var id) || !events.TryGetValue(id, out var data))
                        { warnings.Add("Unknown EventGroup: " + group); continue; }
                        var mechanisms = BattleEventUtility.ParseEventGroupInfo(data.EventGroupInfo);
                        if (mechanisms.Count == 0) { warnings.Add("No valid mechanisms: " + id); continue; }
                        if (mechanisms.Any(x => x.Weight < 0)) warnings.Add("Negative mechanism weight: " + id);
                        var available = mechanisms.Count == 1 || mechanisms.Sum(x => x.Weight) <= 0
                            ? mechanisms.Take(1) : mechanisms.Where(x => x.Weight > 0);
                        foreach (var mechanismRow in available)
                        {
                            var mechanism = (int)mechanismRow.MechanismType;
                            var layer = mechanismRow.EventLayerId;
                            var candidates = mechanism == 1 ? fights.Where(x => mechanismRow.SelectionType == 1 ? x.Id == mechanismRow.EventId : x.EventLayerId == layer && x.EventWeight > 0).ToArray() : Array.Empty<DRP10BattleEventFight>();
                            foreach (var candidate in candidates) reachable[candidate.Id] = candidate;
                            if (mechanism == 1 && candidates.Length == 0) warnings.Add("No enabled Fight in layer " + layer);
                            choices.Add(new { eventGroupId = id, mechanism, layer, selectionType = mechanismRow.SelectionType,
                                eventId = mechanismRow.SelectionType == 1 ? FullEventId(mechanism, mechanismRow.EventId) : 0L,
                                fights = candidates.Select(f => new { f.Id, f.Key, f.MonsterGroupId, f.MonsterLevel, f.EventWeight, f.LifeCoef, f.AttackCoef }).ToArray() });
                        }
                    }
                    return new { level.Id, level.Wellen, level.NextId, choices };
                }).ToArray();
                return new { stageId = stage.Stage, bigMapId = stage.Id, stage.HeadLevel, stage.HeroLimit,
                    recommendedTestLevel = reachable.Count > 0 ? (int?)reachable.Values.Max(x => x.MonsterLevel) : null,
                    officialPower = (int?)null, mainSceneEntryStatus = "NotVerified", waves, warnings };
            }).ToArray();
            return new { schemaVersion = 1, dataFingerprint = fingerprint, stages,
                skillCatalog = SkillSemanticCatalog.Export(service),
                minimalEventsAudit = new {
                    autoGenTemplates = setting.AutoGenSkillEffectTemplates,
                    autoGenRarityTemplateIndices = setting.AutoGenSkillRarityTemplateIndex,
                    note = "AutoGen operation/value sources are a subset of allStaticSkillDefinitions; coefficients change values, not operations"
                },
                // Public-rule projection for every scoped Scout row/round, independent of sampled seeds.
                // Null previous rewards model an exhausted skill pool, never an unseen current reward.
                scoutRules = StandaloneDataTables.Get<DRP10BattleEventScout>()
                    .Where(row => testStages.Contains((int)(row.Id / 1000))).SelectMany(row => {
                        var data = service.GetBattleEventScoutData(new BattleWaveEventID((int)row.Id));
                        return Enumerable.Range(0, data.Count).Select(round => {
                            var d = new SemanticDecision { RoundIndex = round, RoundLimit = data.Count };
                            EventDecisionAdapters.FillScout(d, null, data, new[] { 0, 1, 2, 3, 4, 5 }, _ => null, _ => Array.Empty<int>());
                            return new { eventId = row.Id, round, semantic = d };
                        }).ToArray();
                    }).ToArray(),
                eventTables = new { stat = StandaloneDataTables.Get<DRP10BattleEventStat>(),
                    combo = StandaloneDataTables.Get<DRP10BattleEventCombo>(), adventure = StandaloneDataTables.Get<DRP10BattleEventAdventure>(),
                    scout = StandaloneDataTables.Get<DRP10BattleEventScout>(), pact = StandaloneDataTables.Get<DRP10BattleEventPact>(),
                    loot = StandaloneDataTables.Get<DRP10BattleEventLoot>() },
                heroes = StandaloneDataTables.Get<DRP10BattleUnit>().Select(x => new { x.Key, x.ChaseType }).ToArray() };
        }
    }
}
