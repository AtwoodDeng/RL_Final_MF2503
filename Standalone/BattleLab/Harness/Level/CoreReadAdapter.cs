using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FrameSyncBattle;

namespace P10Battle.Harness.Mechanisms
{
    // No setters, dynamic method invocation or fallback member guessing.
    public static class CoreReadAdapter
    {
        public static T ReadField<T>(object instance, Type declaringType, string name)
        {
            if (instance == null || !declaringType.IsInstanceOfType(instance))
                throw new MechanismException("SourceVersionMismatch", declaringType.FullName + "." + name, "Unexpected instance type");
            var field = declaringType.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (field == null || !typeof(T).IsAssignableFrom(field.FieldType))
                throw new MechanismException("SourceVersionMismatch", declaringType.FullName + "." + name, "Field missing or type changed");
            return (T)field.GetValue(instance);
        }
        public sealed class CachedBuff
        {
            public long EntryId;
            public string BuffKey;
            public int Scope, RemainingBattles;
            public bool UsedThisBattle;
        }
        public static IReadOnlyList<CachedBuff> BuffCache(FsBattleBuffCacheService service)
        {
            var values = ReadField<IEnumerable>(service, typeof(FsBattleBuffCacheService), "_entries");
            var used = ReadField<HashSet<long>>(service, typeof(FsBattleBuffCacheService), "_usedThisBattle");
            var rows = new List<CachedBuff>();
            foreach (var value in values)
            {
                var type = value.GetType();
                if (type.DeclaringType != typeof(FsBattleBuffCacheService) || type.Name != "Entry")
                    throw new MechanismException("SourceVersionMismatch", "BuffCache._entries", "Entry type changed");
                rows.Add(new CachedBuff {
                    EntryId = ReadField<long>(value, type, "EntryId"),
                    BuffKey = ReadField<string>(value, type, "BuffKey"),
                    RemainingBattles = ReadField<int>(value, type, "RemainingBattles"),
                    Scope = ReadField<int>(value, type, "Scope"),
                    UsedThisBattle = used.Contains(ReadField<long>(value, type, "EntryId"))
                });
            }
            return rows;
        }
        // Caller must establish public visibility before exposing this value.
        public static int RuleCounter(TriggerActionRule rule) => ReadField<int>(rule, typeof(TriggerActionRule), "counter");
    }
}
