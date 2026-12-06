using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using FrameSyncBattle;
using Game.Hotfix;

namespace P10Battle.Harness
{
    public static class EventDecisionAdapters
    {
        internal static int Int(object state, string name, int fallback = 0) =>
            DecisionSnapshot.Member(state, name) is object v ? Convert.ToInt32(v) : fallback;
        internal static int[] Slots(FsBattleLogic battle, BattleJsonConfig cfg, string hero = null)
        {
            return cfg.PlayerUnits.Where(u => u.IsEnabled).Select((u, i) => new { u, i }).Where(x =>
                (string.IsNullOrEmpty(hero) || hero == "ALL_PLAYER" || hero == "TEAM" || x.u.UnitId == hero) &&
                battle.EntityService.Units.Any(u => !u.IsTeamHost && u.TeamID == BattleUnitTeam.Player && u.IsLive() &&
                    u.Data.Id == x.u.UnitId && u.PositionID.Index == x.u.PosIndex && u.PositionID.Row.ToString() == x.u.PosRow))
                .Select(x => x.i).ToArray();
        }
        public static FsSelectionContext Binary(FsBattleLogic b, IFsBattleWaveProcessor processor, out object candidates)
        {
            candidates = null;
            var state = DecisionSnapshot.State(processor);
            bool adventure = state?.GetType().Name == "FsBattleWave_P10BattleEvent_Adventure_State";
            bool scout = state?.GetType().Name == "FsBattleWave_BattleEventUIScoutPage_State";
            if (!adventure && !scout) return null;
            var ctx = FsSelectionContextBuilder.FromBinary(b, processor.GetType().Name, state.GetType().Name,
                b.CurrentWaveData is WaveData_P10BattleEvent wave ? wave.EventIndex.Value : 0);
            if (adventure)
            {
                var data = DecisionSnapshot.Member(state, "_cachedAdventureData") as P10PropertyAdventureData;
                if (data == null) throw new InvalidOperationException("Missing active Adventure cache");
                // Return to the existing responder's protected 102 leave path. No fabricated PPO step.
                if (!ApplyAdventureAvailability(ctx, data)) return null;
            }
            candidates = ctx.Options.Select((o, i) => new { candidateIndex = i, payload = o.Slot,
                key = o.Key, selectable = o.Selectable, present = true, rarity = 0, status = "Valid",
                category = adventure ? "Adventure" : "Scout", main = (object)null, secondary = (object)null }).ToArray();
            return ctx;
        }
        public static bool ApplyAdventureAvailability(FsSelectionContext ctx, P10PropertyAdventureData data)
        {
            if (ctx.Options.Count != 2 || data == null) throw new InvalidOperationException("Invalid Adventure choice cache");
            ctx.Options[0].Selectable = P10Ext.IsAdventureSkillObtainOptionAvailable(data, true);
            ctx.Options[1].Selectable = P10Ext.IsAdventureSkillObtainOptionAvailable(data, false);
            return ctx.Options.Any(x => x.Selectable);
        }
        public static SemanticDecision Build(FsBattleLogic b, IFsBattleWaveProcessor processor,
            BattleJsonConfig cfg, object rawCandidates, List<BattleSkillSelectionItem> items)
        {
            var state = DecisionSnapshot.State(processor);
            string name = state.GetType().Name;
            var d = new SemanticDecision { RoundIndex = Int(state, "index"), RoundLimit = Int(state, "MaxRepeatCount", 1),
                TotalWaveVisible = true }; // BattleCommonUI displays DisplayTotalWave == TotalWave.
            var all = Slots(b, cfg);
            if (name == "FsBattleWave_P10BattleEvent_Adventure_State")
            {
                d.EventPhase = "AdventureChoice";
                var data = (P10PropertyAdventureData)DecisionSnapshot.Member(state, "_cachedAdventureData");
                for (int i = 0; i < 2; i++)
                    d.Candidates.Add(new SemanticCandidate { ActionKind = "ChooseAdventure", Category = "Adventure",
                        Targets = all, Effects = Adventure(b, cfg, data, i == 0) });
            }
            else if (name == "FsBattleWave_BattleEventUIScoutPage_State")
            {
                var data = (FsP10BattleEventScoutData)DecisionSnapshot.Member(state, "_cachedScoutData");
                // Only previously resolved successful rounds. Never read successQueue or current reward.
                var rewards = DecisionSnapshot.Member(state, "_skillRewards") as IDictionary;
                FillScout(d, b, data, all,
                    i => rewards != null && rewards.Contains(i) ? rewards[i] as BattleSkillSelectionItem : null,
                    reward => Slots(b, cfg, reward.characterId));
            }
            else
            {
                bool direction = name == "FsBattleWave_P10BattleEvent_Combo_State";
                var combo = processor as FsBattleWave_P10BattleEvent_Combo_Processor;
                d.EventPhase = direction ? "ComboDirection" : combo != null ? "ComboCard" : "StatChoice";
                if (combo != null)
                {
                    var wave = b.CurrentWaveData as WaveData_P10BattleEvent;
                    d.RoundLimit = Math.Max(1, b.DataService.GetBattleEventComboData(wave.EventIndex)?.Count ?? 1);
                    if (!direction && combo.Phase1Entry != null)
                    {
                        d.DirectionType = combo.Phase1Entry.Type; d.TargetType = combo.Phase1Entry.TargetId;
                        d.TargetKind = TargetKind(d.DirectionType); d.DirectionRarity = (int)combo.Phase1Rarity;
                        if (d.DirectionType == 11 || d.DirectionType == 12)
                            d.DirectionTargets = Slots(b, cfg, combo.Phase1Entry.TargetCharacterId);
                    }
                }
                using var json = JsonDocument.Parse(JsonSerializer.Serialize(rawCandidates, LevelWire.Json));
                int index = 0;
                foreach (var raw in json.RootElement.EnumerateArray())
                {
                    var c = new SemanticCandidate { Rarity = raw.GetProperty("rarity").GetDouble(),
                        Category = raw.GetProperty("category").GetString(), ActionKind = direction ? "ChooseDirection" : "ChooseCard" };
                    if (direction)
                    {
                        var entry = (FsComboPoolEntry)DecisionSnapshot.Member(state, index == 0 ? "m_LeftEntry" : "m_RightEntry");
                        c.DirectionType = entry.Type; c.TargetType = entry.TargetId; c.TargetKind = TargetKind(entry.Type);
                        c.Targets = entry.Type == 11 || entry.Type == 12 ? Slots(b, cfg, entry.TargetCharacterId) : Array.Empty<int>();
                    }
                    else
                    {
                        if (raw.TryGetProperty("targetSlots", out var targets)) c.Targets = targets.EnumerateArray().Select(x => x.GetInt32()).ToArray();
                        if (items == null || index >= items.Count)
                            d.Unsupported.Add("Missing displayed candidate cache: " + name);
                        else c.Effects = EffectSnapshotBuilder.Skill(b, items[index], c.Targets);
                        if (name == "FsBattleWave_P10BattleEvent_Stat_State")
                        {
                            if (!BattleEventUtility.TryGetTicketsFromCache(index, out int tickets))
                                throw new InvalidOperationException("Missing displayed Stat ticket reward");
                            c.Effects.Add(new ChoiceEffect { Kind = "TicketGain", Scope = "TeamResource", Value = tickets });
                        }
                    }
                    d.Candidates.Add(c); index++;
                }
            }
            d.Persistent = PersistentStateSnapshot.Read(b);
            d.Selected = b.GetSelectedSkillKeys().Where(k => !k.Contains("AutoGen")).OrderBy(k => k, StringComparer.Ordinal).ToList();
            d.TeamSkills = b.EntityService.Units.Where(u => u.IsTeamHost && u.TeamID == BattleUnitTeam.Player)
                .SelectMany(u => DecisionSnapshot.ModelSkillKeys(b, u))
                .OrderBy(k => k, StringComparer.Ordinal).ToList();
            return d;
        }
        public static string TargetKind(int type) => type / 10 == 1 ? "Hero" : type / 10 == 2 ? "Camp" : type / 10 == 3 ? "Job" : "None";
        public static void FillScout(SemanticDecision d, FsBattleLogic battle, FsP10BattleEventScoutData data,
            int[] targets, Func<int, BattleSkillSelectionItem> previousReward, Func<BattleSkillSelectionItem, int[]> rewardTargets)
        {
            if (d.RoundIndex < 0 || d.RoundIndex >= d.RoundLimit) throw new InvalidOperationException("Invalid Scout round");
            d.EventPhase = "ScoutDecision";
            d.RiskProbability = data.GetRiskProbability(d.RoundIndex) / 1000.0;
            var stop = new SemanticCandidate { ActionKind = "StopScout", Category = "Scout" };
            var go = new SemanticCandidate { ActionKind = "ContinueScout", Category = "Scout", Targets = targets };
            go.Effects.AddRange(ScoutReward(battle, data, d.RoundIndex, targets, null, false));
            go.Effects.AddRange(ScoutRisk(data, targets));
            for (int i = 0; i < d.RoundIndex; i++)
            {
                var reward = previousReward(i);
                d.Banked.AddRange(ScoutReward(battle, data, i,
                    reward == null ? targets : rewardTargets(reward), reward, true));
            }
            d.Candidates.Add(stop); d.Candidates.Add(go);
        }
        static List<ChoiceEffect> Adventure(FsBattleLogic b, BattleJsonConfig cfg, P10PropertyAdventureData d, bool left)
        {
            var targets = Slots(b, cfg); var effects = new List<ChoiceEffect>();
            effects.AddRange(EffectSnapshotBuilder.Property(left ? d.leftEffectConfig : d.rightPositiveEffectConfig, targets, "Positive"));
            effects.AddRange(EffectSnapshotBuilder.Property(left ? d.leftNegativeEffectConfig : d.rightNegativeEffectConfig, targets, "Negative"));
            effects.AddRange(EffectSnapshotBuilder.Damage(left ? d.leftEffectDmgConfig : d.rightPositiveEffectDmgConfig, targets, "Positive"));
            effects.AddRange(EffectSnapshotBuilder.Damage(left ? d.leftNegativeEffectDmgConfig : d.rightNegativeEffectDmgConfig, targets, "Negative"));
            effects.AddRange(EffectSnapshotBuilder.Buff(left ? d.leftEffectBBufConfig : d.rightPositiveEffectBBufConfig, "Positive"));
            effects.AddRange(EffectSnapshotBuilder.Buff(left ? d.leftNegativeEffectBBufConfig : d.rightNegativeEffectBBufConfig, "Negative"));
            effects.AddRange(EffectSnapshotBuilder.Enemies(left ? d.leftEffectEnemyAddConfig : d.rightPositiveEffectEnemyAddConfig, "Positive"));
            effects.AddRange(EffectSnapshotBuilder.Enemies(left ? d.leftNegativeEffectEnemyAddConfig : d.rightNegativeEffectEnemyAddConfig, "Negative"));
            var batch = left ? d.leftSkillObtainResults : d.rightPositiveSkillObtainResults;
            var single = left ? d.leftSkillObtainResult : d.rightPositiveSkillObtainResult;
            foreach (var item in batch ?? (single == null ? new List<BattleSkillSelectionItem>() : new List<BattleSkillSelectionItem> { single }))
                effects.AddRange(EffectSnapshotBuilder.Skill(b, item, Slots(b, cfg, item.characterId), "Positive"));
            return effects;
        }
        public static List<ChoiceEffect> ScoutReward(FsBattleLogic b, FsP10BattleEventScoutData data, int round,
            int[] targets, BattleSkillSelectionItem pastReward, bool banked)
        {
            var condition = banked ? "Always" : "Success";
            if (data.RewardConfigType == ScoutRewardConfigType.Property)
                return EffectSnapshotBuilder.Property(data.GetRoundRewardConfig(round), targets, "Reward", condition, "Settlement");
            if (data.RewardConfigType == ScoutRewardConfigType.SkillSelection)
            {
                if (banked && pastReward != null)
                    return EffectSnapshotBuilder.Skill(b, pastReward, targets, "Reward", condition, "Settlement");
                // Successful rounds with an exhausted reward pool grant nothing; never invent a banked card.
                if (banked) return new List<ChoiceEffect>();
                var c = data.RewardSkillObtainConfig;
                if (c == null) throw new InvalidOperationException("Missing public Scout reward rule");
                return new List<ChoiceEffect> { new ChoiceEffect { Kind = "SkillOffer", Slot = "Reward", Timing = "Settlement",
                    Condition = condition, DetailsVisible = false,
                    Parameters = new SortedDictionary<string, double> { ["obtainType"] = (int)c.ObtainType,
                        ["obtainCategory"] = c.Category, ["count"] = c.Count, ["skillFilter"] = (int)c.SkillFilter,
                        ["rarity"] = (int)data.Rarity, ["grantCount"] = 1 } } };
            }
            return new List<ChoiceEffect> { new ChoiceEffect { Kind = "ItemDrop", Slot = "Reward", Condition = condition,
                Timing = "Settlement", DetailsVisible = false, Status = "Unsupported" } };
        }
        public static List<ChoiceEffect> ScoutRisk(FsP10BattleEventScoutData data, int[] targets)
        {
            if (data.RiskConfigType == ScoutRiskConfigType.Property)
                return EffectSnapshotBuilder.Property(data.RiskModifyConfig, targets, "Risk", "Failure");
            if (data.RiskConfigType == ScoutRiskConfigType.Damage)
                return EffectSnapshotBuilder.Damage(data.RiskDmgConfig, targets, "Risk", "Failure");
            if (data.RiskConfigType == ScoutRiskConfigType.Fight || data.RiskConfigType == ScoutRiskConfigType.Enemy)
                return new List<ChoiceEffect> { new ChoiceEffect { Kind = "FightInsert", Slot = "Risk", Condition = "Failure",
                    Timing = "NextFight", Scope = "Enemy", DetailsVisible = false,
                    Parameters = new SortedDictionary<string, double> { ["count"] = 1 } } };
            throw new InvalidOperationException("Unknown Scout risk rule");
        }
    }
}
