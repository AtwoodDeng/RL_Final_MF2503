using System;
using UnityEngine;

namespace FrameSyncBattle
{
    public enum FsTargetSelectorMainType
    {
        None = 0 , 
        Default = 1 , 
        Self = 4 ,
        SkillSource = 7,
        ParentInfoTarget = 5 ,
        ParentInfoSource = 6,
    }

    public enum FsTargetSelecorTeamType
    {
        None = 0,
        Enermy = 1,
        Friend = 2,
        All = 3,
        // Self = 4,
        // ParentInfoTarget = 5,
        // ParentInfoSource = 6,
        // SkillSource = 7,

        // ParentInfoTargetAndAdjacent = 10,
        // ParentInfoTargetAndAdjacentNotSelf = 11,
        // ParentInfoTargetAndNeighbour = 12,
        // ParentInfoTargetAndNeighbourNotSelf = 13,

        // ParentInfoSourceAndAdjacent = 20,
        // ParentInfoSourceAndAdjacentNotSelf = 21,
        // ParentInfoSourceAndNeighbour = 22,
        // ParentInfoSourceAndNeighbourNotSelf = 23,
    }

    public enum FsTargetSelectorFilterType
    {
        None = 0,
        All = 1,
        Front = 2,
        Back = 3,
        Adjacent=4,
        AdjacentNotSelf=5,
        Neighbour=6,
        NeighbourNotSelf=7,
        ConfrontationGroup=8,
        RangeInAngle=9,
    }

    public enum FsTargetSelectorSortType
    {
        None = 0,
        Random = 1,
        LowestHp = 2,
        HighestHp = 3,
        HighestAtk = 4,
        LowestAtk = 5,
        HighestMagicAtk = 6,

        LowestMagicAtk = 7,
        MinLogicDistance = 8,

        HighestBleedCount = 101,

        Eject = 120,

        HighestLightingCount = 130,
    }

    public struct FsTargetSelector
    {
        public FsTargetSelectorMainType mainType;
        public FsTargetSelecorTeamType targetType;
        public FsTargetSelectorFilterType filterType;
        public FsTargetSelectorSortType sortType;
        public int SelectCount;


        public void Reset()
        {
            mainType = FsTargetSelectorMainType.Default;
            targetType = FsTargetSelecorTeamType.None;
            filterType = FsTargetSelectorFilterType.None;
            sortType = FsTargetSelectorSortType.None;
            SelectCount = 0;
        }

        public static FsTargetSelector Self = new FsTargetSelector()
        {
            mainType = FsTargetSelectorMainType.Self,
            targetType = FsTargetSelecorTeamType.None,
            filterType = FsTargetSelectorFilterType.All,
            sortType = FsTargetSelectorSortType.None,
            SelectCount = 1,
        };

        public static FsTargetSelector Default = new FsTargetSelector()
        {
            mainType = FsTargetSelectorMainType.Default,
            targetType = FsTargetSelecorTeamType.None,
            filterType = FsTargetSelectorFilterType.None,
            sortType = FsTargetSelectorSortType.None,
            SelectCount = 0,
        };

        public static FsTargetSelector Parse(string config)
        {
            FsTargetSelector selector = new FsTargetSelector();
            selector.Reset();

            var parsedCfg = P10ConfigUtils.P10ParseConfig(config,P10ConfigUtils.P10TargetSelectorConfigTag);

            if ( parsedCfg == null || !(parsedCfg.Length == 1) )
            {
                FsDebug.LogError($"FsTargetSelector Parse Error: {config}");
                return selector;
            }

            {
                var pars = P10ConfigUtils.Split2ConfigProperty(parsedCfg[0]);
                if ( pars.Length == 1 )
                {
                    // 1 参数 → mainType（须为 Self=4 或 SkillSource=7）
                    selector.mainType = (FsTargetSelectorMainType)int.Parse(pars[0]);
                }
                else if (pars.Length == 4 )
                {
                    // 4 参数 → targetType, filterType, sortType, SelectCount（向后兼容，mainType 默认 Default）
                    selector.mainType = FsTargetSelectorMainType.Default;
                    selector.targetType = (FsTargetSelecorTeamType)int.Parse(pars[0]);
                    selector.filterType = (FsTargetSelectorFilterType)int.Parse(pars[1]);
                    selector.sortType = (FsTargetSelectorSortType)int.Parse(pars[2]);
                    selector.SelectCount = int.Parse(pars[3]);
                }
                else if (pars.Length == 5 )
                {
                    // 5 参数 → mainType, targetType, filterType, sortType, SelectCount
                    selector.mainType = (FsTargetSelectorMainType)int.Parse(pars[0]);
                    selector.targetType = (FsTargetSelecorTeamType)int.Parse(pars[1]);
                    selector.filterType = (FsTargetSelectorFilterType)int.Parse(pars[2]);
                    selector.sortType = (FsTargetSelectorSortType)int.Parse(pars[3]);
                    selector.SelectCount = int.Parse(pars[4]);
                }
            }

            return selector;
        }

    }


}