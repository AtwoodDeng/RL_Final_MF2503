using System;

namespace FrameSyncBattle
{
    [Flags]
    public enum UnitSelectFilter : ulong
    {
        //Grx
        Me = 1 << 0,
        OtherFriend = 1 << 1,
        Enemy = 1 << 2,
        Grx = Me | OtherFriend | Enemy,
        //G1
        IsAlive = 1 << 3,
        IsDead = 1 << 4,
        G1 = IsAlive | IsDead,
        //G2
        IsNotInvincible = 1 << 5,
        IsInvincible = 1 << 6,
        G2 = IsNotInvincible | IsInvincible,
    }

    public static class UnitSelectFilterExt
    {
        public static bool HasAny(this UnitSelectFilter filter, UnitSelectFilter targets)
        {
            return (filter & targets) > 0;
        }
        public static bool HasAll(this UnitSelectFilter filter, UnitSelectFilter targets)
        {
            return (filter & targets) == targets;
        }
    }
    
    public class UnitSelectFiltersCommon
    {
        //4+8+32
        public const UnitSelectFilter ValidEnemy = UnitSelectFilter.Enemy | UnitSelectFilter.IsAlive |
                                        UnitSelectFilter.IsNotInvincible;
    }
    

    public class FsUnitCheckUtils
    {
        private static bool GrxCheck(FsBattleLogic battle, FsUnitLogic source, FsUnitLogic target, UnitSelectFilter filters)
        {
            if (filters.HasAny(UnitSelectFilter.Grx))
            {
                UnitSelectFilter value = 0;
                if (source == target) {
                    value = UnitSelectFilter.Me;
                } else {
                    if (battle.EntityService.IsFriend(source,target))
                        value = UnitSelectFilter.OtherFriend;
                    else
                        value = UnitSelectFilter.Enemy;
                }
                return filters.HasFlag(value);
            }            
            return true;
        }
        
        private static bool G1Check(FsBattleLogic battle, FsUnitLogic source, FsUnitLogic target,
            UnitSelectFilter filters)
        {
            if (filters.HasAny(UnitSelectFilter.G1)) {
                var v = target.IsDead;
                var value = v == true ? UnitSelectFilter.IsDead : UnitSelectFilter.IsAlive;
                return filters.HasFlag(value);
            }
            return true;
        }

        private static bool G2Check(FsBattleLogic battle, FsUnitLogic source, FsUnitLogic target,
            UnitSelectFilter filters)
        {
            if (filters.HasAny(UnitSelectFilter.G2)) {
                var v = target.IsInvincible;
                var value = v == true ? UnitSelectFilter.IsInvincible : UnitSelectFilter.IsNotInvincible;
                return filters.HasFlag(value);
            }
            return true;
        }

        private static Func<FsBattleLogic, FsUnitLogic, FsUnitLogic, UnitSelectFilter, bool>[] CheckGroups =
        {
            GrxCheck, G1Check, G2Check
        };

        public static bool Check(FsBattleLogic battle, FsUnitLogic source, FsUnitLogic target,
            UnitSelectFilter filters)
        {
            if (target == null || !target.IsTargetable) return false;
            if (filters == 0) return true;
            foreach (var func in CheckGroups)
            {
                if (func(battle, source, target, filters) == false) return false;
            }
            return true;
        }
    }
}
