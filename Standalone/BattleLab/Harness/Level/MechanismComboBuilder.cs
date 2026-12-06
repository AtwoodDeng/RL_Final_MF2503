using System;
using System.Linq;
using FrameSyncBattle;
using Game.Hotfix;

namespace P10Battle.Harness.Mechanisms
{
    // Phase 1 publicly displays this entry. Phase 2 uses that same cached entry;
    // never inspect the unshown pool or sample possible future cards.
    public static class MechanismComboBuilder
    {
        public static int Direction(MechanismGraphBuilder b, int type, int targetType,
            int[] rosterSlots, double? rarity, string path)
        {
            if (!P10Ext.ComboAllTypes.Contains(type))
                throw new MechanismException("UnknownEnum", path, "Unknown Combo direction " + type);
            if (!rarity.HasValue || rarity.Value != Math.Truncate(rarity.Value) ||
                !Enum.IsDefined(typeof(BattleRarity), (int)rarity.Value))
                throw new MechanismException("MissingRuntimeState", path, "Missing/invalid displayed Combo rarity");
            bool hero = type / 10 == 1;
            var slots = (rosterSlots ?? Array.Empty<int>()).Distinct().OrderBy(x => x).ToArray();
            if (hero && (slots.Length == 0 || slots.Any(x => x < 0 || x >= 6)))
                throw new MechanismException("MissingRuntimeState", path, "Combo hero entry has no valid original roster binding");
            int n = b.Node("ComboDirection", path);
            b.Category(n, "comboDirection", type.ToString(), P10Ext.ComboAllTypes.Select(x => x.ToString()), "FsComboPoolEntry.Type");
            b.EnumValue(n, "comboRarity", (BattleRarity)(int)rarity.Value, "Phase1Rarity/displayed rarity");
            if (hero)
            {
                foreach (int slot in slots)
                {
                    int t = b.Node("RosterTarget", path + ".target");
                    b.Category(t, "rosterSlot", slot.ToString(), new[] { "0", "1", "2", "3", "4", "5" }, "FsComboPoolEntry.TargetCharacterId to original roster");
                    b.Edge(n, t, "directionTarget");
                }
            }
            else if (type / 10 == 2)
                b.Category(n, "comboCamp", targetType.ToString(), P10Ext.ComboCampIds.Select(x => x.ToString()), "FsComboPoolEntry.TargetId/Camp");
            else
                b.Category(n, "comboJob", targetType.ToString(), P10Ext.ComboJobTypes.Select(x => ((int)x).ToString()), "FsComboPoolEntry.TargetId/Job");
            return n;
        }
    }
}
