using System.Collections.Generic;
using System.Linq;

namespace P10Battle.Harness.Mechanisms
{
    public static class MechanismOwnerBinding
    {
        // The event adapter already supplies the displayed reward's original roster
        // target. Do not use the Adventure option's team-wide target, or choose a
        // first recipient for a multi-target reward. No game objects are created.
        public static MechanismDefinitionBuilder ForSingleTarget(MechanismDefinitionBuilder definitions,
            IEnumerable<int> targets, IReadOnlyDictionary<int, (int hero, int star)> owners, string path)
        {
            var slots = targets?.Distinct().ToArray() ?? new int[0];
            if (slots.Any(x => x < 0 || x >= 6))
                throw new MechanismException("InvalidTarget", path, "Owner roster slot out of range");
            if (slots.Length != 1) return definitions; // Unbound group still produces GroupBindingPending.
            if (!owners.TryGetValue(slots[0], out var owner))
                throw new MechanismException("MissingRuntimeState", path, "Reward owner is unavailable at roster slot " + slots[0]);
            return definitions.ForOwner(owner.hero, owner.star);
        }
    }
}
