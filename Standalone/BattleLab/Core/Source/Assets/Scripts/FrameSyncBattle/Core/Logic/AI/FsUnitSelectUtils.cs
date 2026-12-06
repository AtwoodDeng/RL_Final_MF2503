using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Game.Hotfix;



namespace FrameSyncBattle
{
    
    /**选择关系类型*/
    public enum SelectTargetRx
    {
        /**无 代表不会进行任何选择*/
        None,
        Friend,
        Enemy,
    }
    
    /**选择排序类型*/
    public enum SelectTargetSort
    {
        None,
        Near,
        Far,
        HpLow,
        HpHigh,
        AttackLow,
        AttackHigh
    }

    public static class FsUnitSelectUtils
    {
        #region Sort
        private static Vector3 SourcePosition { get; set; }
        private static int DistanceComparison(FsUnitLogic x, FsUnitLogic y)
        {
            var d1 = DistanceUtils.DistanceBetween2D( x,SourcePosition, true);
            var d2 = DistanceUtils.DistanceBetween2D( y,SourcePosition, true);
            var dd = d1 - d2;
            if (dd > 0)
                return 1;
            if (dd < 0)
                return -1;
            return 0;
        }
        private static int HpComparison(FsUnitLogic x, FsUnitLogic y)
        {
            var dd = x.HpCurrent - y.HpCurrent;
            if (dd > 0)
                return 1;
            if (dd < 0)
                return -1;
            return 0;
        }
        private static int AtkComparison(FsUnitLogic x, FsUnitLogic y)
        {
            var dd = x.Property.Get(FsUnitPropertyType.Attack) - y.Property.Get(FsUnitPropertyType.Attack);
            if (dd > 0)
                return 1;
            if (dd < 0)
                return -1;
            return 0;
        }
        public static void SortList(FsBattleLogic battle, Vector3 source,List<FsUnitLogic> filteredUnits,SelectTargetSort sort)
        {
            SourcePosition = source;
            //reverse简洁一点 或者sort就再整一个对应的反向比较函数
            switch (sort)
            {
                case SelectTargetSort.None:
                case SelectTargetSort.Near:
                    filteredUnits.Sort(DistanceComparison);
                    break;
                case SelectTargetSort.Far:
                    filteredUnits.Sort(DistanceComparison);
                    filteredUnits.Reverse();
                    break;
                case SelectTargetSort.HpLow:
                    filteredUnits.Sort(HpComparison);
                    break;
                case SelectTargetSort.HpHigh:
                    filteredUnits.Sort(HpComparison);
                    filteredUnits.Reverse();
                    break;
                case SelectTargetSort.AttackLow:
                    filteredUnits.Sort(AtkComparison);
                    break;
                case SelectTargetSort.AttackHigh:
                    filteredUnits.Sort(AtkComparison);
                    filteredUnits.Reverse();
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
            SourcePosition = Vector3.zero;
        }


        #endregion

        #region Select
        public static void FillTargetsInRange2D(List<FsUnitLogic> filteredUnits,FsBattleLogic battle, FsUnitLogic source,
            UnitSelectFilter filter, Vector3 position, float range)
        {
            var units = battle.EntityService.Units;
            foreach (var target in units)
            {
                if (FsUnitCheckUtils.Check(battle, source, target, filter) == false)
                    continue;
                if (range > 0 && DistanceUtils.DistanceBetween2D(position, target.Position) > range)
                    continue;
                filteredUnits.Add(target);
            }
        }

        public static List<FsUnitLogic> SelectTargetsInRange2D(FsBattleLogic battle, FsUnitLogic source,
            UnitSelectFilter filter, Vector3 position, float range)
        {
            var filteredUnits = new List<FsUnitLogic>();
            FillTargetsInRange2D(filteredUnits, battle, source, filter, position, range);
            return filteredUnits;
        }

        public static List<FsUnitLogic> SelectTargets(FsBattleLogic battle, FsUnitLogic source, UnitSelectFilter filter)
        {
            var filteredUnits = new List<FsUnitLogic>();
            FillTargetsInRange2D(filteredUnits, battle, source, filter, source.Position, 0);
            return filteredUnits;
        }
        
        public static FsUnitLogic AiSelectTarget(FsBattleLogic battle, FsUnitLogic source, SelectTargetRx rx,
            SelectTargetSort sort)
        {
            if (rx == SelectTargetRx.None)
                return null;

            UnitSelectFilter warpFilter = 0;
            switch (rx)
            {
                case SelectTargetRx.Friend:
                    warpFilter = UnitSelectFilter.OtherFriend | UnitSelectFilter.IsAlive;
                    break;
                case SelectTargetRx.Enemy:
                    warpFilter = UnitSelectFilter.Enemy | UnitSelectFilter.IsAlive;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(rx), rx, null);
            }
            var filteredUnits = SelectTargets(battle, source, warpFilter);
            if (filteredUnits.Count <= 0) return null;
            SortList(battle, source.Position, filteredUnits, sort);
            return filteredUnits[0];
        }
        #endregion
        
    }
}