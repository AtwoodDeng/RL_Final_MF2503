using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using FrameSyncBattle;
using Game.Hotfix;
using P10Battle.Harness;

// Calls the production Scout exporter, with the real Core hidden-result cache varied.
// No combat frames or settlement are executed; this is a visibility contract test.
static class Program
{
    static void Main(string[] args)
    {
        if (args.Length == 1)
        {
            // Configuration-only branch targeting, not a rollout or a held-out performance test.
            StandaloneTableLoader.LoadAll(args[0]); StandaloneTableLoader.InitCfg();
            Uinfo.Ins.Hero = new HarnessHeroAttr();
            var service = new FsBattleDataService();
            var p10 = new P10DataService(service, StandaloneTableLoader.BuildProvide());
            var rows = StandaloneDataTables.Get<DRMapLevel>().Where(r => r.Stage == 662210).ToArray();
            for (int seed = 1; seed <= 1000; seed++)
            {
                P10WaveSeedProvider.UseDeterministic(seed, seed);
                for (int i = 0; i < rows.Length; i++)
                {
                    var mapId = new MapLevelID((int)rows[i].Id);
                    foreach (var group in Cfg.Ins.Battle.GetEventGroupId(mapId))
                    {
                        var wave = P10Ext.GetP10BattleEventWave(p10, mapId, rows[i].Wellen - 1, group, P10StageWaveBuilder.ComputeRandSeed(mapId, i));
                        if (wave?.MechanismType == P10BattleEventMechanismType.Scout)
                        {
                            Console.WriteLine($"SCOUT_BRANCH seed={seed} map={rows[i].Id} event={wave.EventIndex.Value}");
                            P10WaveSeedProvider.Reset();return;
                        }
                    }
                }
            }
            throw new Exception("No Scout seed in bounded configuration search");
        }
        int passed = 0;
        foreach (var risk in new[] { ScoutRiskConfigType.Property, ScoutRiskConfigType.Damage, ScoutRiskConfigType.Fight, ScoutRiskConfigType.Enemy })
        foreach (int round in new[] { 0, 1, 2 })
        {
            var data = new FsP10BattleEventScoutData {
                Count = 3, Posibility = 900, RiskIncrease = 100,
                RewardConfigType = ScoutRewardConfigType.Property,
                RewardModifyConfig = new FsUnitPropertyModifyConfig { modifiers = new[] {
                    new FsUnitPropertyModify { Property = FsUnitPropertyType.Attack, OpType = NumericOperation.Pct, Value = 100, Lv = FsPropertyLevel.Lv1 } } },
                RiskConfigType = risk,
                RiskModifyConfig = new FsUnitPropertyModifyConfig { modifiers = new[] {
                    new FsUnitPropertyModify { Property = FsUnitPropertyType.HpMax, OpType = NumericOperation.Pct, Value = -100, Lv = FsPropertyLevel.Lv1 } } },
                RiskDmgConfig = new P10DamageProp { PropType = P10PropType.TargetHpMax, VarPct = 100,
                    DmgCnt = 1, DamageType = FsDamageType.Holy }
            };
            string Render(bool hiddenSuccess)
            {
                BattleEventUtility.UpdateScoutSequenceCache(new List<bool> { hiddenSuccess, hiddenSuccess, hiddenSuccess });
                var d = new SemanticDecision { RoundIndex = round, RoundLimit = 3 };
                EventDecisionAdapters.FillScout(d, null, data, new[] { 0, 2 },
                    i => i < round ? null : throw new Exception("Read current/future reward"),
                    item => throw new Exception("Unexpected skill reward"));
                if (d.Candidates[0].ActionKind != "StopScout" || d.Candidates[1].ActionKind != "ContinueScout")
                    throw new Exception("Scout action order drift");
                if (d.Banked.Count != round || d.Candidates[1].Effects.Count != 2 ||
                    d.Candidates[1].Effects.Last().Condition != "Failure") throw new Exception("Missing public reward/risk");
                return JsonSerializer.Serialize(d, new JsonSerializerOptions { IncludeFields = true });
            }
            if (Render(true) != Render(false)) throw new Exception("Hidden Scout success leaked");
            Console.WriteLine($"PASS public Scout exporter risk={risk}, round={round}, hidden pair invariant");
            passed++;
        }
        BattleEventUtility.OnBattleClear();
        for (int round = 0; round < 3; round++)
        {
            var scout = new FsP10BattleEventScoutData { Count = 3, Posibility = 800, RiskIncrease = 100,
                Rarity = BattleRarity.Rare, RewardConfigType = ScoutRewardConfigType.SkillSelection,
                RewardSkillObtainConfig = FsSkillObtainConfig.Parse("[SSEL]{3#2}"), RiskConfigType = ScoutRiskConfigType.Fight,
                RiskFightEventLayerId = 12345 };
            string Render(bool success)
            {
                BattleEventUtility.UpdateScoutSequenceCache(new List<bool> { success, success, success });
                var d = new SemanticDecision { RoundIndex = round, RoundLimit = 3 };
                EventDecisionAdapters.FillScout(d, null, scout, new[] {0},
                    i => i < round ? null : throw new Exception("Read unrevealed skill"), _ => throw new Exception("Empty pool has no reward"));
                if (d.Banked.Count != 0) throw new Exception("Invented reward for exhausted pool");
                var offer = d.Candidates[1].Effects[0];
                if (offer.Kind != "SkillOffer" || offer.DetailsVisible || offer.Status != "Valid" || offer.Parameters["grantCount"] != 1)
                    throw new Exception("Wrong public skill reward rule");
                return JsonSerializer.Serialize(d, new JsonSerializerOptions { IncludeFields = true });
            }
            var before = Render(true); scout.RiskFightEventLayerId = 99999;
            if (before != Render(false)) throw new Exception("Hidden fight layer or current skill reward leaked");
            passed++;
        }
        var a = SS_SkillData.Create("source-a", false, "tmpl_mod_dmg", "attack", "[DMO]{1#100}");
        var same = SS_SkillData.Create("source-b", true, "tmpl_mod_dmg", "attack", "[DMO]{1#100}");
        var different = SS_SkillData.Create("source-a", false, "tmpl_mod_dmg", "attack", "[DMO]{1#200}");
        if (SkillSemanticCatalog.Reference(a) != SkillSemanticCatalog.Reference(same) ||
            SkillSemanticCatalog.Reference(a) == SkillSemanticCatalog.Reference(different)) throw new Exception("Semantic definition deduplication failed");
        passed++;
        V3PropertyValidation.ValidateDirectPmo("[PMO]{1#1#100|4#1#200}");
        bool rejected = false;
        try { V3PropertyValidation.ValidateDirectPmo("[PMO]{999999#1#100}"); }
        catch (InvalidOperationException) { rejected = true; }
        if (!rejected) throw new Exception("Unknown PMO property must not fall back to Defend");
        passed++;
        Console.WriteLine($"PASS {passed} production-exporter hidden-cache pairs; full event settlement NOT tested");
        var property = new FsUnitProperty(null);
        property.SetPropertyBase(FsUnitPropertyType.Attack, 1000);
        property.Modify(FsUnitPropertyType.Attack, NumericOperation.Add, FsPropertyLevel.Lv1, 100);
        property.Modify(FsUnitPropertyType.Attack, NumericOperation.Pct, FsPropertyLevel.Lv1, 200);
        if (property.Get(FsUnitPropertyType.Attack) != 1300) throw new Exception("Lv1 Add/Pct ordering changed");
        property.Modify(FsUnitPropertyType.Attack, NumericOperation.Add, FsPropertyLevel.Lv2, -100);
        property.Modify(FsUnitPropertyType.Attack, NumericOperation.Pct, FsPropertyLevel.Lv2, 100);
        if (property.Get(FsUnitPropertyType.Attack) != 1330) throw new Exception("Cross-level signed property operation changed");
        var percent = new FsUnitProperty(null);
        percent.SetPropertyBase(FsUnitPropertyType.CriticalPct, 100);
        percent.Modify(FsUnitPropertyType.CriticalPct, NumericOperation.Add, FsPropertyLevel.Lv1, 50);
        if (percent.Get(FsUnitPropertyType.CriticalPct) != 150) throw new Exception("Percentage point Add changed");
        var relative = new FsUnitProperty(null);
        relative.SetPropertyBase(FsUnitPropertyType.CriticalPct, 100);
        relative.Modify(FsUnitPropertyType.CriticalPct, NumericOperation.Pct, FsPropertyLevel.Lv1, 50);
        if (relative.Get(FsUnitPropertyType.CriticalPct) != 105) throw new Exception("Relative Pct changed");
        Console.WriteLine("PASS 4 real-Core numeric checks: Add/Pct, signed cross-level, percentage points versus relative percentage");
    }
}
