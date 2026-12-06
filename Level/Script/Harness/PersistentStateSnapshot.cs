using System.Collections;
using System.Collections.Generic;
using FrameSyncBattle;
using P10Battle.Harness.Mechanisms;

namespace P10Battle.Harness
{
    internal static class PersistentStateSnapshot
    {
        // Scope is the BBUF target scope from Core: 0 none, 1 ally, 2 enemy, 3 all.
        // Keep the integer in ChoiceEffect.Scope (the wire contract the four-event path
        // already validates) and expose the word form only where the frozen category needs it.
        internal static readonly string[] ScopeDomain = { "all", "ally", "enemy", "none" };

        internal static string ScopeName(int scope) => scope switch
        {
            0 => "none",
            1 => "ally",
            2 => "enemy",
            3 => "all",
            _ => throw new MechanismException("UnknownEnum", "BuffCache.Entry.Scope", scope.ToString()),
        };

        public static List<ChoiceEffect> Read(FsBattleLogic battle)
        {
            var result = new List<ChoiceEffect>();
            // Read live cache entries (not GetCastSnapshot, which excludes already-cast active entries).
            var entries = Mechanisms.CoreReadAdapter.BuffCache(battle.BuffCacheService);
            foreach (var entry in entries)
                result.Add(new ChoiceEffect { Kind = "DeferredBuff", Timing = "NextFight",
                    Reference = entry.BuffKey,
                    // Scope resolves to a frozen category and the buff key resolves to a real
                    // BuffDefinition, so this effect is fully convertible: it is not Unsupported.
                    Scope = entry.Scope.ToString(),
                    Duration = entry.RemainingBattles, Status = "Valid" });
            // EnemyAdd stays Unsupported: there is no registered enemy mechanism yet, and a bare
            // MonsterId is an identity, not a mechanism. Reporting it as Valid would turn an
            // unknown effect into an apparently encodable one.
            foreach (var entry in battle.EnemyAddService.GetSnapshot())
                result.Add(new ChoiceEffect { Kind = "EnemyAdd", Timing = "FutureFights", Duration = -1,
                    Reference = entry.MonsterId.ToString(), Scope = "Enemy", Status = "Unsupported",
                    Parameters = new SortedDictionary<string, double> { ["position"] = entry.Slot } });
            return result;
        }
    }
}
