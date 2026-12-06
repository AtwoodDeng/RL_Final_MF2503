using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using FrameSyncBattle;
using Game.Hotfix;

namespace P10Battle.Harness
{
    // V4-only augmentation. Reads displayed/past rewards, never the hidden Scout queue.
    public static class MinimalEventsSnapshot
    {
        private static int[] Rarities(FsBattleLogic b, IEnumerable<BattleSkillSelectionItem> items)
        {
            var counts = new int[6];
            foreach (var item in items ?? Enumerable.Empty<BattleSkillSelectionItem>())
            {
                if (item == null) continue;
                var data = b.DataService.GetSkillSelectionData(item) ?? throw new InvalidOperationException("Missing displayed reward");
                int rarity = (int)data.Rarity;
                if (rarity < 1 || rarity > 6) throw new InvalidOperationException("Invalid displayed reward rarity");
                counts[rarity - 1]++;
            }
            return counts;
        }

        public static object Augment(object snapshot, FsBattleLogic b, IFsBattleWaveProcessor processor,
            BattleJsonConfig config, SemanticDecision semantic, List<BattleSkillSelectionItem> displayed)
        {
            semantic.Version = "level_minimal_events_v4";
            semantic.VisibilityVersion = "public_minimal_events_v4";
            var state = DecisionSnapshot.State(processor);
            var counts = semantic.Candidates.Select(_ => new int[6]).ToArray();
            var banked = new int[6];
            if (semantic.EventPhase == "AdventureChoice")
            {
                var data = (P10PropertyAdventureData)DecisionSnapshot.Member(state, "_cachedAdventureData");
                counts[0] = Rarities(b, data.leftSkillObtainResults ??
                    (data.leftSkillObtainResult == null ? new List<BattleSkillSelectionItem>() : new List<BattleSkillSelectionItem> { data.leftSkillObtainResult }));
                counts[1] = Rarities(b, data.rightPositiveSkillObtainResults ??
                    (data.rightPositiveSkillObtainResult == null ? new List<BattleSkillSelectionItem>() : new List<BattleSkillSelectionItem> { data.rightPositiveSkillObtainResult }));
            }
            else if (semantic.EventPhase == "ScoutDecision")
            {
                var rewards = DecisionSnapshot.Member(state, "_skillRewards") as IDictionary;
                var past = new List<BattleSkillSelectionItem>();
                for (int i = 0; i < semantic.RoundIndex; i++)
                    if (rewards != null && rewards.Contains(i) && rewards[i] is BattleSkillSelectionItem item) past.Add(item);
                banked = Rarities(b, past);
            }
            else if (semantic.EventPhase != "ComboDirection" && displayed != null)
                for (int i = 0; i < counts.Length; i++) counts[i] = Rarities(b, new[] { displayed[i] });

            if (semantic.EventPhase == "ComboDirection")
            {
                foreach (var candidate in semantic.Candidates)
                {
                    var units = new List<FsUnitLogic>();
                    if (candidate.TargetKind == "Camp") P10Ext.CollectAlivePlayerUnitsOfCamp(b, candidate.TargetType, units);
                    // Core direction32 is mixed-job/all-alive, not a guessed per-job filter.
                    else if (candidate.TargetKind == "Job") b.EntityService.CollectAlivePlayerUnits(units);
                    else continue; // Hero target is already tied to its stable roster slot.
                    candidate.Targets = config.PlayerUnits.Where(x => x.IsEnabled).Select((u,i) => new {u,i})
                        .Where(x => units.Any(u => u.Data.Id == x.u.UnitId && u.PositionID.Index == x.u.PosIndex &&
                            u.PositionID.Row.ToString() == x.u.PosRow)).Select(x => x.i).ToArray();
                }
            }
            // Serialize after V4-only semantic edits; no extra fields on V1/V2/V3.
            var result = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(snapshot, LevelWire.Json));
            result["minimalEvents"] = JsonSerializer.SerializeToElement(new {
                version = "minimal_typed_effects_v4", candidateRewardRarities = counts,
                bankedRewardRarities = banked, scoutFailureKeepsBanked = true
            }, LevelWire.Json);
            return result;
        }
    }
}
