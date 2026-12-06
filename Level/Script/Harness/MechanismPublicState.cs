using System;
using System.Collections.Generic;
using System.Linq;
using FrameSyncBattle;

namespace P10Battle.Harness.Mechanisms
{
    public static class MechanismPublicState
    {
        // Same read-only selection-to-instance mapping as BattleHeroSkillHudModel.Collect.
        // Team UI counters require a separate GEV_TheaterGetBuff presentation ledger;
        // a globally picked key alone is not proof that an individual counter is shown.
        public static HashSet<SkillBase> HeroHudCounters(FsBattleLogic battle, IEnumerable<FsUnitLogic> units)
        {
            var visible = new HashSet<SkillBase>();
            var host = battle.FindExistingTeamHost(BattleUnitTeam.Player)?.SkillHandler;
            foreach (var unit in units)
            {
                if (unit == null || unit.TeamID != BattleUnitTeam.Player || unit.IsTeamHost) continue;
                var selections = unit.SkillHandler?.GetAllSkillSelectionId();
                if (selections == null) continue;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (var item = selections.First; item != null; item = item.Next)
                {
                    var data = battle.DataService.GetSkillSelectionData(item.Value);
                    if (data == null || data.SSType != SkillSelectionType.SingleUnitSkill) continue;
                    var keys = new List<string>();
                    P10Ext.CollectResolvedSkillKeys(battle, unit, data.skillData, keys);
                    P10Ext.CollectResolvedSkillKeys(battle, unit, data.skillDataSec, keys);
                    foreach (var key in keys)
                    {
                        if (string.IsNullOrEmpty(key) || !seen.Add(key)) continue;
                        var skill = unit.SkillHandler.FindById(key) ?? host?.FindById(key);
                        if (skill != null && skill.HasPassiveCounter()) visible.Add(skill);
                    }
                }
            }
            return visible;
        }

        public static void Counter(MechanismGraphBuilder b, int instance, SkillBase skill,
            ISet<SkillBase> visible, string path)
        {
            if (!skill.HasPassiveCounter()) return;
            bool shown = visible.Contains(skill);
            b.Category(instance, "counterVisibility", shown ? "HeroHud" : "Unproven",
                new[] { "HeroHud", "Unproven" }, "BattleHeroSkillHudModel.Collect/BattleCommonUI.TickHeroSkillHudCounters");
            if (shown)
                b.Number(instance, "passiveCounter", skill.GetPassiveCounter(), "SkillBase.GetPassiveCounter/Hero HUD", "count");
            else b.Issue("VisibilityGap", path, "Counter is not proven visible by hero HUD; no private value exported");
        }

        // The authoritative per-owner linked list preserves repeated choices and
        // replaced cards. It is an acquisition ledger, not a list of active effects.
        public static int History(MechanismGraphBuilder b, MechanismDefinitionBuilder definitions,
            FsBattleDataService data, IEnumerable<string> selections, string path, string scope)
        {
            int root = b.Node("AcquisitionHistory", path);
            b.Category(root, "historyScope", scope, new[] { "OwnerOrdered", "TeamHostOrdered", "GlobalMembership" }, "SkillHandler.GetAllSkillSelectionId/FsBattleLogic.GetSelectedSkillKeys");
            int ordinal = 0;
            foreach (string key in selections)
            {
                int order = ordinal++;
                b.Try(path + "[" + order + "]", () => {
                    var selection = data.GetSkillSelectionData(key);
                    if (selection == null) throw new MechanismException("MissingAcquisitionDefinition", path, "Picked selection definition unavailable: " + key);
                    int record = b.Node("AcquiredSelection", path + "[" + order + "]");
                    // Core records the key before applying both effect slots. A ledger
                    // entry is not proof that every effect succeeded or remains active.
                    b.Number(record, "recordedAcquisition", 1, "Core selection ledger", "boolean", "identity");
                    b.Edge(root, record, "acquiredSelection", scope != "GlobalMembership" ? order : (int?)null);
                    // Membership/count history must not replay every old effect or
                    // resolve a removed group's variant against today's owner.
                    b.EnumValue(record, "historySelectionType", selection.SSType, "SkillSelectionData.SSType");
                    b.Number(record, "historyLayer", selection.Layer, "SkillSelectionData.Layer", "count");
                    b.Edge(record, definitions.Resolve("selectionIdentity", key, path + "/" + key), "pickedSelection");
                });
            }
            b.Number(root, "acquisitionEntries", ordinal, "Core selection ledger length", "count");
            return root;
        }

        public static IEnumerable<string> OwnerSelections(FsUnitLogic unit)
        {
            var list = unit.SkillHandler?.GetAllSkillSelectionId();
            if (list == null) throw new MechanismException("MissingRuntimeState", "ownerHistory", "Owner acquisition list disposed or unavailable");
            for (var item = list.First; item != null; item = item.Next) yield return item.Value;
        }
    }
}
