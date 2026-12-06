using System.Collections.Generic;

namespace FrameSyncBattle
{
    /// <summary>Non-pooled identity of one actual cast. Safe to retain after its order is recycled.</summary>
    public sealed class EquipmentSetActionContext
    {
        public long ActionId { get; }
        public FsUnitLogic Source { get; }
        public bool IsBasic { get; }
        public bool IsUltimate { get; }
        public bool IsCounter { get; }
        public bool IsGroup { get; }
        public bool ContainsDefenseScaling { get; }
        public int BasicDirectDamageBonus { get; private set; }
        public int CounterDirectDamageBonus { get; private set; }
        internal bool EquipmentBonusesCaptured { get; private set; }

        internal void CaptureEquipmentBonuses(int basicBonus, int counterBonus)
        {
            if (EquipmentBonusesCaptured) return;
            BasicDirectDamageBonus = basicBonus;
            CounterDirectDamageBonus = counterBonus;
            EquipmentBonusesCaptured = true;
        }

        public EquipmentSetActionContext(long actionId, FsUnitLogic source, bool isBasic,
            bool isUltimate, bool isCounter, bool isGroup, bool containsDefenseScaling)
        {
            ActionId = actionId;
            Source = source;
            IsBasic = isBasic;
            IsUltimate = isUltimate;
            IsCounter = isCounter;
            IsGroup = isGroup;
            ContainsDefenseScaling = containsDefenseScaling;
        }

        public static bool IsCounterCast(FsBattleSkillParameterData data, FsLinkableInfo chain)
        {
            if (data == null) return false;
            // P10BattleSkillParameter rows 157-161: received front-row attack/final hits -> bear retaliation.
            if (data.GroupKey == "SKIG_bear_pasv_I") return true;
            // Row 460: this trigger casts baseball's shared passive; other casts of that passive are not counters.
            if (data.GroupKey != "SKIG_baseball_pasv_I") return false;
            var visited = new HashSet<FsLinkableInfo>();
            for (var link = chain; link != null && visited.Add(link); link = link.parentInfo)
                if (link.GetSourceSkillId() == "SKI_baseball_pasv_I_hit4") return true;
            return false;
        }

        public static bool IsGroupSelector(FsTargetSelector selector)
        {
            return selector.mainType != FsTargetSelectorMainType.Self
                && selector.targetType != FsTargetSelecorTeamType.None
                && (selector.SelectCount == 0 || selector.SelectCount > 1);
        }
    }

    public partial class FsBattleLogic
    {
        private long equipmentSetActionSequence;
        public long NextEquipmentSetActionId() => ++equipmentSetActionSequence;
    }
}
