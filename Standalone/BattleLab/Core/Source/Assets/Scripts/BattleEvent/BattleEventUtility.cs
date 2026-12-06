
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.Hotfix
{
    /// <summary>
    /// 战斗中小玩法事件工具类
    /// </summary>
    public static class BattleEventUtility
    {
        // private static readonly List<IBattleEventStrategy> _eventStrategies = new List<IBattleEventStrategy>()
        // {
        //     new BattleEventDropStrategy(),        //1 掉落事件
        //     new BattleEventSelectSkillStrategy(), //2 选项技能事件
        //     new BattleEventBoxStrategy(),         //3 宝箱事件
        //     new BattleEventRoleAttrStrategy(),    //4 角色属性事件
        //     new BattleEventMonsterAttrStrategy(), //5 怪物属性事件
        //     new BattleEventNewBattleStrategy(),   //6 新的战斗事件
        //     new BattleEventTigerStrategy(),       //7 老虎机事件
        //     new BattleEventDamageStrategy(),      //8 伤害事件
        // };
        private static readonly DicCache<List<IWeightIdItem>> _eventResultCache = new DicCache<List<IWeightIdItem>>();

        /// <summary>
        /// 升级选择缓存
        /// </summary>
        private static UpgradeSelectionCache _upgradeSelectionCache = new UpgradeSelectionCache();

        /// <summary>
        /// 冒险选择缓存（ID和是否positive）
        /// </summary>
        private static AdventureSelectionCache _adventureSelectionCache = new AdventureSelectionCache();

        /// <summary>
        /// 挖掘序列缓存（成功列表和暴击列表）
        /// </summary>
        private static MiningSequenceCache _miningSequenceCache = new MiningSequenceCache();

        /// <summary>
        /// 更新升级选择缓存
        /// </summary>
        /// <param name="rarity">稀有度 (1=Common, 2=Good, 3=Rare, 4=Epic, 5=Legendary, 6=Mythic)</param>
        /// <param name="upgradeType">升级类型 (1=SkillSelection, 2=BuffSelection, 3=Mining, 4=Adventure, 5=DropItem)</param>
        public static void UpdateUpgradeSelectionCache(int rarity = 0, int upgradeType = 0)
        {
            if (rarity > 0)
            {
                _upgradeSelectionCache.Rarity = rarity;
            }
            if (upgradeType > 0)
            {
                _upgradeSelectionCache.UpgradeType = upgradeType;
            }
        }

        /// <summary>
        /// 更新升级类型选项缓存
        /// </summary>
        /// <param name="leftUpgradeType">左边选项的升级类型</param>
        /// <param name="rightUpgradeType">右边选项的升级类型</param>
        public static void UpdateUpgradeTypeOptions(int leftUpgradeType, int rightUpgradeType)
        {
            _upgradeSelectionCache.LeftUpgradeType = leftUpgradeType;
            _upgradeSelectionCache.RightUpgradeType = rightUpgradeType;
        }

        /// <summary>
        /// 获取升级类型选项缓存
        /// </summary>
        /// <returns>左右两个升级类型选项</returns>
        public static UpgradeTypeOptions GetUpgradeTypeOptions()
        {
            return new UpgradeTypeOptions()
            {
                LeftUpgradeType = _upgradeSelectionCache.LeftUpgradeType,
                RightUpgradeType = _upgradeSelectionCache.RightUpgradeType
            };
        }

        /// <summary>
        /// 获取升级选择缓存
        /// </summary>
        public static UpgradeSelectionCache GetUpgradeSelectionCache()
        {
            return _upgradeSelectionCache;
        }

        /// <summary>
        /// 清除升级选择缓存
        /// </summary>
        public static void ClearUpgradeSelectionCache()
        {
            _upgradeSelectionCache = new UpgradeSelectionCache();
        }

        /// <summary>
        /// 更新冒险选择缓存
        /// </summary>
        /// <param name="adventureId">冒险数据ID</param>
        /// <param name="isRightPositive">右侧选项是否为正面效果</param>
        public static void UpdateAdventureSelectionCache(string adventureId, bool isRightPositive)
        {
            _adventureSelectionCache.AdventureId = adventureId;
            _adventureSelectionCache.IsRightPositive = isRightPositive;
        }

        /// <summary>
        /// 获取冒险选择缓存
        /// </summary>
        public static AdventureSelectionCache GetAdventureSelectionCache()
        {
            return _adventureSelectionCache;
        }

        /// <summary>
        /// 冒险选择缓存结构
        /// </summary>
        public struct AdventureSelectionCache
        {
            public string AdventureId { get; set; }
            public bool IsRightPositive { get; set; }
        }

        /// <summary>
        /// 升级选择缓存结构
        /// </summary>
        public struct UpgradeSelectionCache
        {
            public int Rarity { get; set; }
            public int UpgradeType { get; set; }
            public int LeftUpgradeType { get; set; }
            public int RightUpgradeType { get; set; }
        }


        /// <summary>
        /// 挖掘序列缓存结构
        /// </summary>
        public struct MiningSequenceCache
        {
            public List<bool> SuccessList { get; set; }
            public List<bool> CritList { get; set; }
        }

        /// <summary>
        /// 侦察序列缓存结构
        /// </summary>
        public struct ScoutSequenceCache
        {
            public List<bool> SuccessQueue { get; set; }
        }

        /// <summary>
        /// 挖掘物品缓存结构
        /// </summary>
        public struct MiningItemCache
        {
            public List<int> ItemIdList { get; set; }
            public List<int> ItemCountList { get; set; }
        }

        /// <summary>
        /// 经验升级缓存结构
        /// </summary>
        [Serializable]
        public struct ExpLevelUpCache
        {
            public int FromLevel;
            public int ToLevel;
            public int FromExp;
            public int ToExp;
            public bool HasShown; // 是否已展示过

            public bool HasLevelUp => ToLevel > FromLevel;
        }

        /// <summary>
        /// 侦察序列缓存
        /// </summary>
        private static ScoutSequenceCache _scoutSequenceCache = new ScoutSequenceCache();

        /// <summary>
        /// 挖掘物品缓存
        /// </summary>
        private static MiningItemCache _miningItemCache = new MiningItemCache();

        /// <summary>
        /// 经验升级缓存
        /// </summary>
        private static ExpLevelUpCache _expLevelUpCache = new ExpLevelUpCache();

        /// <summary>
        /// 更新挖掘序列缓存
        /// </summary>
        public static void UpdateMiningSequenceCache(List<bool> successList, List<bool> critList)
        {
            _miningSequenceCache.SuccessList = successList;
            _miningSequenceCache.CritList = critList;
        }

        /// <summary>
        /// 获取挖掘序列缓存
        /// </summary>
        public static void TryGetMiningSequenceFromCache(out List<bool> successList, out List<bool> critList)
        {
            successList = _miningSequenceCache.SuccessList;
            critList = _miningSequenceCache.CritList;
        }

        /// <summary>
        /// 更新挖掘物品缓存
        /// </summary>
        public static void UpdateMiningItemCache(List<int> itemIdList, List<int> itemCountList)
        {
            _miningItemCache.ItemIdList = itemIdList;
            _miningItemCache.ItemCountList = itemCountList;
        }

        /// <summary>
        /// 获取挖掘物品缓存
        /// </summary>
        public static void TryGetMiningItemFromCache(out List<int> itemIdList, out List<int> itemCountList)
        {
            itemIdList = _miningItemCache.ItemIdList;
            itemCountList = _miningItemCache.ItemCountList;
        }

        /// <summary>
        /// 更新侦察序列缓存
        /// </summary>
        /// <param name="successQueue">成功队列（长度=Count，true=成功）</param>
        public static void UpdateScoutSequenceCache(List<bool> successQueue)
        {
            _scoutSequenceCache.SuccessQueue = successQueue;
        }

        /// <summary>
        /// 获取侦察序列缓存
        /// </summary>
        /// <returns>成功队列，未设置时返回 null</returns>
        public static List<bool> GetScoutSequenceCache()
        {
            return _scoutSequenceCache.SuccessQueue;
        }

        /// <summary>
        /// 更新经验升级缓存
        /// </summary>
        public static void UpdateExpLevelUpCache(int fromLevel, int toLevel, int fromExp, int toExp)
        {
            _expLevelUpCache = new ExpLevelUpCache
            {
                FromLevel = fromLevel,
                ToLevel = toLevel,
                FromExp = fromExp,
                ToExp = toExp,
                HasShown = false
            };

        }

        /// <summary>
        /// 获取经验升级缓存
        /// </summary>
        public static ExpLevelUpCache GetExpLevelUpCache()
        {
            return _expLevelUpCache;
        }

        /// <summary>
        /// 标记经验升级已展示
        /// </summary>
        public static void MarkExpLevelUpAsShown()
        {
            _expLevelUpCache.HasShown = true;
        }

        /// <summary>
        /// 清除经验升级缓存
        /// </summary>
        public static void ClearExpLevelUpCache()
        {
            _expLevelUpCache = default;
        }

        /// <summary>
        /// 奖券缓存
        /// </summary>
        private static int[] _ticketsCache = new int[0];

        /// <summary>
        /// TicketBox 计数（用于 CreateByIndex 的 index）
        /// </summary>
        private static int _ticketBoxCount = 0;

        /// <summary>
        /// 更新奖券缓存
        /// </summary>
        /// <param name="tickets">每个选项对应的奖券数量数组</param>
        public static void UpdateTicketsCache(int[] tickets)
        {
            _ticketsCache = tickets ?? new int[0];
        }

        /// <summary>
        /// 获取奖券缓存
        /// </summary>
        /// <param name="index">选项索引</param>
        /// <param name="ticket">输出的奖券数量</param>
        /// <returns>true 表示获取成功</returns>
        public static bool TryGetTicketsFromCache(int index, out int ticket)
        {
            ticket = 0;
            if (_ticketsCache == null || index < 0 || index >= _ticketsCache.Length)
            {
                return false;
            }
            ticket = _ticketsCache[index];
            return true;
        }

        /// <summary>
        /// 清除奖券缓存
        /// </summary>
        public static void ClearTicketsCache()
        {
            _ticketsCache = new int[0];
        }

        /// <summary>
        /// 幸运升级缓存（每个选项对应的幸运升级等级，与选项索引对应）
        /// </summary>
        private static int[] _luckUpgradeCache = new int[0];

        /// <summary>
        /// 更新幸运升级缓存
        /// </summary>
        /// <param name="luckUpgrade">每个选项对应的幸运升级等级数组</param>
        public static void UpdateLuckUpgradeCache(int[] luckUpgrade)
        {
            _luckUpgradeCache = luckUpgrade ?? new int[0];
        }

        /// <summary>
        /// 获取幸运升级缓存
        /// </summary>
        /// <param name="index">选项索引</param>
        /// <param name="level">输出的幸运升级等级</param>
        /// <returns>true 表示获取成功</returns>
        public static bool TryGetLuckUpgradeFromCache(int index, out int level)
        {
            level = 0;
            if (_luckUpgradeCache == null || index < 0 || index >= _luckUpgradeCache.Length)
            {
                return false;
            }
            level = _luckUpgradeCache[index];
            return true;
        }

        /// <summary>
        /// 清除幸运升级缓存
        /// </summary>
        public static void ClearLuckUpgradeCache()
        {
            _luckUpgradeCache = new int[0];
        }

        /// <summary>
        /// 获取并增加 TicketBox 计数（用于 CreateByIndex 的 index）
        /// </summary>
        public static int GetAndIncrementTicketBoxCount()
        {
            return _ticketBoxCount++;
        }

        /// <summary>
        /// 重置 TicketBox 计数（战斗开始时调用）
        /// </summary>
        public static void ResetTicketBoxCount()
        {
            _ticketBoxCount = 0;
        }


        /// <summary>
        /// 升级类型选项结构
        /// </summary>
        public struct UpgradeTypeOptions
        {
            public int LeftUpgradeType { get; set; }
            public int RightUpgradeType { get; set; }
        }
        /// <summary>
        /// 更新事件结果缓存
        /// </summary>
        /// <param name="mapLevelId">关卡id</param>
        /// <param name="eventId">真正触发的事件</param>
        /// <param name="resultItems">结果</param>
        public static void UpdateEventResultCache(int mapLevelId,int eventId, List<IWeightIdItem> resultItems)
        {
            _eventResultCache.Set(mapLevelId, eventId, resultItems);
        }
        //每次进入一局（包含多波次）战斗清空结果缓存
        public static void OnWaveClear()
        {
            _eventResultCache.Clear();
            ClearUpgradeSelectionCache();
            ClearTicketsCache();
            ClearLuckUpgradeCache();
            _scoutSequenceCache = new ScoutSequenceCache();
        }

        public static void OnBattleClear()
        {
            _eventResultCache.Clear();
            ClearUpgradeSelectionCache();
            ClearTicketsCache();
            ClearLuckUpgradeCache();
            ResetTicketBoxCount();
            ClearExpLevelUpCache();
            _scoutSequenceCache = new ScoutSequenceCache();

        }
        //获取结果缓存
        public static bool TryGetEventResultFromCache(int mapLevelId,int eventId,out List<IWeightIdItem> resultItems)
        {
            return _eventResultCache.TryGetValue(mapLevelId, eventId, out resultItems);
        }


        // public static BattleWaveEventType GetWaveEventType( BattleWaveEventID id )
        // {
        //     var mechanismType= Cfg.Ins.Battle.GetMechanismType(id.Value);
        //     return (BattleWaveEventType)mechanismType;
        // }

        //public static List<IWeightIdItem> TryGetEventResultFromCache(int mapLevelId, int eventId)
        //{
        //    foreach (var strategy in _eventStrategies)
        //    {
        //        var mechanismType = Cfg.Ins.Battle.GetMechanismType(eventId);
        //        if (strategy.IsMatcher(mechanismType))
        //        {
        //            if (strategy is IBattleEventResult<IWeightIdItem> dataResult)
        //            {
        //               return dataResult.GetBattleEventResult(mapLevelId, eventId);
        //            }
        //        }
        //    }
        //    Debug.LogError($"没有匹配到事件处理策略，事件ID：{eventId}");
        //    return new List<IWeightIdItem>();
        //}
        /// <summary>
        /// 触发事件处理策略
        /// </summary>
        /// <param name="mapLevelId"></param>
        /// <returns></returns>
        // public static bool TriggerEventStrategy(int mapLevelId,int eventId)
        // {
        //     //var eventId= GetEventId(mapLevelId);
        //     foreach (var strategy in _eventStrategies)
        //     {
        //         var mechanismType= Cfg.Ins.Battle.GetMechanismType(eventId);
        //         if (strategy.IsMatcher(mechanismType))
        //         {
        //             return strategy.TriggerBattleEvent(eventId);
        //         }
        //     }
        //     Debug.LogError($"没有匹配到事件处理策略，事件ID：{eventId}");
        //     return false;
        // }


        /// <summary>
        /// 通过当前进行的关卡ID获取一个事件ID
        /// </summary>
        /// <param name="mapLevelId"></param>
        /// <returns></returns>
        /// <summary>
        /// 通过当前进行的关卡 ID 获取所有事件组的事件 ID（每个 eventGroupId 都执行一次）
        /// </summary>
        /// <param name="mapLevelId">关卡 ID</param>
        /// <returns>所有事件 ID 列表</returns>
        public static List<int> GetAllEventIds(long mapLevelId)
        {
            var eventGroupIds = Cfg.Ins.Battle.GetEventGroupId(mapLevelId);
            var result = new List<int>();
            if (eventGroupIds.Count == 0)
            {
                Debug.LogError($"关卡没有配置事件组：{mapLevelId}");
                return result;
            }
            // 遍历每个事件组 ID，获取对应的事件
            foreach (var eventGroupId in eventGroupIds)
            {
                var eventGroup = Cfg.Ins.Battle.GetEventItems(eventGroupId);
                if(eventGroup.Count==0)
                {
                    Debug.LogError($"事件组没有配置事件：{eventGroupId}");
                    continue;
                }
                if(eventGroup.Count==1)
                {
                    result.Add(eventGroup[0].Id);
                }
                else
                {
                    // 权重随机选择一个事件
                    result.Add(WeightedRandomSelect<BattleEventItem>(eventGroup).Id);
                }
            }
            return result;
        }

        /// <summary>
        /// 通过当前进行的关卡 ID 获取一个事件 ID（从多个事件组中随机选一个）
        /// </summary>
        /// <param name="mapLevelId"></param>
        /// <returns></returns>
        // public static int GetEventId(int mapLevelId)
        // {
        //     var eventGroupIds = Cfg.Ins.Battle.GetEventGroupId(mapLevelId);
        //     if (eventGroupIds.Count == 0)
        //     {
        //         Debug.LogError($"关卡没有配置事件组：{mapLevelId}");
        //         return -1;
        //     }
        //     // 从多个事件组 ID 中随机选择一个
        //     var eventGroupId = eventGroupIds[UnityEngine.Random.Range(0, eventGroupIds.Count)];
        //     var eventGroup = Cfg.Ins.Battle.GetEventItems(eventGroupId);
        //     if(eventGroup.Count==0)
        //     {
        //         Debug.LogError($"事件组没有配置事件：{eventGroupId}");
        //         return -1;
        //     }
        //     if(eventGroup.Count==1)
        //     {
        //         return eventGroup[0].Id;
        //     }
        //     else
        //     {
        //         //权重随机选择
        //         return WeightedRandomSelect<BattleEventItem>(eventGroup).Id;
        //     }
        // }

        // public static BattleWaveEventID GetEventId( MapLevelID mapLevelID)
        // {
        //     var eventId= GetEventId(mapLevelID.Value);
        //     return new BattleWaveEventID(eventId);
        // }
        //根据权重随机选择物品
        private static T WeightedRandomSelect<T>(List<T> dataList , int randSeed = 0 ) where T : IWeightIdItem
        {
            if (dataList == null || dataList.Count == 0)
                return default(T);
            if(dataList.Count==1)
                return dataList[0];
            var totalWeight = dataList.Sum(item => item.Weight);
            System.Random random = new System.Random(randSeed);
            var roll = random.Next(1, totalWeight + 1);
            var cumulativeWeight = 0;
            foreach (var item in dataList)
            {
                cumulativeWeight += item.Weight;
                if (roll <= cumulativeWeight)
                {
                    return item;
                }
            }
            return default(T);
        }

        
        // #region 事件类型1：掉落事件
        // //获取掉落物品列表
        // public static List<DropRuleItem> GetDropResultItems(int eventId)
        // {
        //     return GetDropResultItems(new BattleWaveEventID(eventId));
        // }
        // public static List<DropRuleItem> GetDropResultItems(BattleWaveEventID eventId)
        // {
        //     var eventType = GetWaveEventType(eventId);
        //     if(eventType != BattleWaveEventType.Drop)
        //     {
        //         Debug.LogError($"事件类型不是掉落事件，无法获取掉落物品，事件ID：{eventId}");
        //         return new List<DropRuleItem>();
        //     }

        //     var drop=Cfg.Ins.Battle.GetDropId(eventId.Value);
        //     var strArray= drop.Split('#');
        //     return Uinfo.Ins.Drop.GetDropResult(int.Parse(strArray[0]),int.Parse(strArray[1]));
        // }


        // #endregion

        // #region 事件类型2：选项技能事件
        // //获取选项技能列表
        // public static List<BattleSkillItem> GetSelectSkillItems(int eventId , int randSeed = 0 )
        // {
        //     return GetSelectSkillItems(new BattleWaveEventID(eventId),randSeed);
        // }
        // public static List<BattleSkillItem> GetSelectSkillItems(BattleWaveEventID eventId , int randSeed = 0 )
        // {
        
        //     var eventType = GetWaveEventType(eventId);
        //     if(eventType != BattleWaveEventType.SkillSelect)
        //     {
        //         Debug.LogError($"事件类型不是选项技能事件，无法获取技能列表，事件ID：{eventId}");
        //         return new List<BattleSkillItem>();
        //     }
        //     var skillId= Cfg.Ins.Battle.GetSkillGroupId(eventId.Value);
        //     var skillItems= Cfg.Ins.Battle.GetSkillGroupItems(int.Parse(skillId));
        //     var count=Cfg.Ins.Battle.GetSkillSelectionCount(eventId.Value);
        //     return NoRepeatBattleSkill(skillItems,count,randSeed);
        // }
        

        // // 随机选取几个不同的技能等级,然后通过技能等级选取符合规定的技能
        // public static BattleSkillSelectionList GetSkillSelectionLevelItems( BattleWaveEventID eventId , int randSeed )
        // {
        //     var eventType = GetWaveEventType(eventId);
        //     if(eventType != BattleWaveEventType.SkillSelect)
        //     {
        //         Debug.LogError($"事件类型不是选项技能事件，无法获取技能列表，事件ID：{eventId}");
        //         return null;
        //     }
            
        //     var skillIdList= Cfg.Ins.Battle.GetSkillGroupId(eventId.Value);
        //     var skillIdArray= skillIdList.Split('|');
        //     var count=Cfg.Ins.Battle.GetSkillSelectionCount(eventId.Value);
        //     var result = new BattleSkillSelectionList();
        //     result.SkillSelectionLevelItems= new List<List<BattleSkillSelectionLevelItem>>();

        //     for(int i=0;i<skillIdArray.Length;i++)
        //     {
        //         var skillDesc = skillIdArray[i].Split("#");
        //         var skillGroupId = int.Parse(skillDesc[0]);
        //         for ( int k = 0; k < int.Parse(skillDesc[1]); k++ )
        //         {
        //             result.SkillSelectionLevelItems.Add(Cfg.Ins.Battle.GetSkillSelectionLevelItems(skillGroupId));

        //         }
        //     }
        //     return result;

        // }

        // // 随机选取几个不同的技能等级,然后通过技能等级选取符合规定的技能
        // public static BattleSkillSelectionList GetBuffLevelItems( BattleWaveEventID eventId , int randSeed )
        // {
        //     var eventType = GetWaveEventType(eventId);
        //     if(eventType != BattleWaveEventType.BuffSelect)
        //     {
        //         Debug.LogError($"事件类型不是buff事件，无法buff技能列表，事件ID：{eventId}");
        //         return null;
        //     }
            
        //     var buffIdList= Cfg.Ins.Battle.GetAttrGroupId(eventId.Value);
        //     var buffIdArray= buffIdList.Split('|');
        //     var count=Cfg.Ins.Battle.GetBuffSelectionCount(eventId.Value);
        //     var result = new BattleSkillSelectionList();
        //     result.SkillSelectionLevelItems= new List<List<BattleSkillSelectionLevelItem>>();

        //     for(int i=0;i<buffIdArray.Length;i++)
        //     {
        //         var buffDesc = buffIdArray[i].Split("#");
        //         var buffGroupId = int.Parse(buffDesc[0]);
        //         for ( int k = 0; k < int.Parse(buffDesc[1]); k++ )
        //         {
        //             result.SkillSelectionLevelItems.Add(Cfg.Ins.Battle.GetBuffSelectionLevelItems(buffGroupId));
        //         }
        //     }
        //     return result;

        // }
        // private static List<BattleSkillSelectionLevelItem> RepeatSelectSkillLevel(List<BattleSkillSelectionLevelItem> dataList, int count , int randSeed = 0)
        // {
        //     var tmpResult = new List<BattleSkillSelectionLevelItem>();
        //     List<BattleSkillSelectionLevelItem> availableList = new List<BattleSkillSelectionLevelItem>(dataList);
        //     for (int i = 0; i < count; i++)
        //     {
        //         if (availableList.Count == 0)
        //             break;
        //         var selected = WeightedRandomSelect<BattleSkillSelectionLevelItem>(availableList,randSeed + i*79);
        //         if (selected != null)
        //         {
        //             tmpResult.Add(selected);
        //         }
        //     }
        //     return tmpResult;
        // }

        // private static List<BattleSkillItem> NoRepeatBattleSkill(List<BattleSkillItem> dataList, int count , int randSeed = 0)
        // {
        //     var tmpResult = new List<BattleSkillItem>();
        //     List<BattleSkillItem> availableList = new List<BattleSkillItem>(dataList);
        //     int actualCount = Math.Min(count, availableList.Count);
        //     for (int i = 0; i < actualCount; i++)
        //     {
        //         if (availableList.Count == 0)
        //             break;
        //         var selected = WeightedRandomSelect<BattleSkillItem>(availableList,randSeed + i*81);
        //         if (selected != null)
        //         {
        //             tmpResult.Add(selected);
        //             availableList.Remove(selected);
        //         }
        //     }
        //     return tmpResult;
        // }
        // #endregion

        // #region 事件类型3：宝箱事件

        // //获取宝箱列表
        // public static BattleChestItem GetSelectChest(int eventId)
        // {
        //     return GetSelectChest(new BattleWaveEventID(eventId));
        // }

        // public static BattleChestItem GetSelectChest(BattleWaveEventID eventId)
        // {
        //     // var eventType = Cfg.Ins.Battle.GetMechanismType(eventId);
        //     // if (eventType != 3)
        //     // {
        //     //     Debug.LogError($"事件类型不是宝箱事件，无法获取技能列表，事件ID：{eventId}");
        //     //     return null;
        //     // }

        //     var eventType = GetWaveEventType(eventId);
        //     if(eventType != BattleWaveEventType.Chest)
        //     {
        //         Debug.LogError($"事件类型不是宝箱事件，无法获取宝箱列表，事件ID：{eventId}");
        //         return null;
        //     }

        //     var boxGroupId = Cfg.Ins.Battle.GetBoxGroupId(eventId.Value);
        //     var boxItems = Cfg.Ins.Battle.GetBoxItems(Int32.Parse(boxGroupId));
        //     return WeightedRandomSelect<BattleChestItem>(boxItems);
        // }

        // //获取宝箱类型
        // public static int GetBoxType(BattleChestItem box)
        // {
        //     return Cfg.Ins.Battle.GetBoxType(box.Id);
        // }

        // // 获取宝箱等级
        // // 1 绿色  2 蓝色 3 紫色
        // public static int GetChestLevel(BattleChestItem box )
        // {
        //     return Cfg.Ins.Battle.GetBoxLevel(box.Id);
        // }

        // public static List<Params> GetChestMonsters(BattleChestItem box)
        // {
        //     return  Cfg.Ins.Battle.GetBoxMonster(box.Id);
        // }


        // // 临时的方法，根据宝箱等级获取宝箱模型
        // public static string GetChestModel( BattleChestItem box )
        // {
        //     var level = GetChestLevel(box);
        //     switch (level)
        //     {
        //         case 1:
        //             return "ChestLv1";
        //         case 2:
        //             return "ChestLv2";
        //         case 3:
        //             return "ChestLv3";
        //         default:
        //             return "";
        //     }
        // }
        // //获取宝箱奖励内容
        // public static ChestReward GetChestRewards(BattleChestItem box)
        // {
        //     var items = Cfg.Ins.Battle.GetBoxRewards(box.Id);

        //     var rewardList = new List<DefaultItemInfo>();
        //     foreach ( var item in items )
        //     {
        //         rewardList.Add(new DefaultItemInfo(){ Id = item.Param1, Num = item.Param2});
        //     }

        //     return new ChestReward(rewardList);
        // }

        // // 获取宝箱敌人内容
        // public static ChestEnermy GetChestEnermies(BattleChestItem box)
        // {
        //     var enermies = GetChestMonsters(box);

        //     var enermyList = new List<DefaultEnermyInfo>();
        //     foreach ( var enermy in enermies )
        //     {
        //         enermyList.Add(new DefaultEnermyInfo(){ Id = enermy.Param1, Slot = enermy.Param2});
        //     }

        //     return new ChestEnermy(enermyList);
        // }


        // #endregion

        // #region 事件类型4：角色属性事件

        // public static List<BattleAttrItem> GetAttrItems( int eventId)
        // {
        //     return GetAttrItems(new BattleWaveEventID(eventId));
        // }

        // [Obsolete("请使用P10Ext.GetSkillSelectionItemByLevel")]
        // public static List<BattleAttrItem> GetAttrItems(BattleWaveEventID eventId)
        // {
        //     // var eventType = Cfg.Ins.Battle.GetMechanismType(eventId);
        //     // if (eventType != 4)
        //     // {
        //     //     Debug.LogError($"事件类型不是属性事件，无法获取属性列表，事件ID：{eventId}");
        //     //     return new List<BattleAttrItem>();
        //     // }

        //     var eventType = GetWaveEventType(eventId);
        //     if (eventType != BattleWaveEventType.BuffSelect)
        //     {
        //         Debug.LogError($"事件类型不是属性事件，无法获取属性列表，事件ID：{eventId}");
        //         return new List<BattleAttrItem>();
        //     }

        //     var attrGroupId = Int32.Parse(Cfg.Ins.Battle.GetAttrGroupId(eventId.Value));
        //     var attrItems = Cfg.Ins.Battle.GetAttrItems(attrGroupId);
        //     var count = Cfg.Ins.Battle.GetAttrCount(attrGroupId);
        //     return NoRepeatAttrItems(attrItems, count);
        // }

        // private static List<BattleAttrItem> NoRepeatAttrItems(List<BattleAttrItem> dataList, int count)
        // {
        //     var tmpResult = new List<BattleAttrItem>();
        //     List <BattleAttrItem> availableList = new List<BattleAttrItem>(dataList);
        //     int actualCount = Math.Min(count, availableList.Count);
        //     for (int i = 0; i < actualCount; i++)
        //     {
        //         if (availableList.Count == 0)
        //             break;
        //         var selected = WeightedRandomSelect<BattleAttrItem>(availableList);
        //         if (selected != null)
        //         {
        //             tmpResult.Add(selected);
        //             availableList.Remove(selected);
        //         }
        //     }
        //     return tmpResult;
        // }

        // #endregion

        // #region 事件类型5：怪物属性事件

        // public static List<BattleAttrItem> GetMonsterAttrItems(int eventId)
        // {
        //     var eventType = Cfg.Ins.Battle.GetMechanismType(eventId);
        //     if (eventType != 5)
        //     {
        //         Debug.LogError($"事件类型不是怪物属性事件，无法获取属性列表，事件ID：{eventId}");
        //         return new List<BattleAttrItem>();
        //     }
        //     var attrGroupId = Cfg.Ins.Battle.GetMonsterAttrGroupId(eventId);
        //     var attrItems = Cfg.Ins.Battle.GetMonsterAttrItems(Int32.Parse(attrGroupId));
        //     var count = Cfg.Ins.Battle.GetMonsterAttrCount(eventId);
        //     return NoRepeatAttrItems(attrItems, count);
        // }

        // #endregion

        // /// <summary>
        // /// P10战斗事件机制类型
        // /// </summary>
        // public enum P10BattleEventMechanismType
        // {
        //     None = 0,
        //     Battle = 1,        // DRP10BattleEvent_Fight
        //     Adventure = 2,     // DRP10BattleEvent_Adventure
        //     Stat = 3,          // DRP10BattleEvent_Stat
        //     Loot = 4,          // DRP10BattleEvent_Loot
        //     Scout = 5,         // DRP10BattleEvent_Scout
        //     Pact = 6,          // DRP10BattleEvent_Pact
        // }

        /// <summary>
        /// Stage 1: 机制选择条目
        /// </summary>
        public struct P10BattleEventMechanismItem
        {
            public P10BattleEventMechanismType MechanismType;
            public int SelectionType; // 0 = 按事件层，1 = 按事件 ID
            public int EventLayerId;
            public int EventId;
            public int Weight;
        }

        // #region 事件类型6：新的战斗事件
        // //获取新的战斗事件ID
        // public static BattleEventItem GetNewBattleEventItem(int eventId)
        // {
        //     var eventType = Cfg.Ins.Battle.GetMechanismType(eventId);
        //     if (eventType != 6)
        //     {
        //         Debug.LogError($"事件类型不是新的战斗事件，无法获取新的战斗ID，事件ID：{eventId}");
        //         return null;
        //     }
        //     var battleGroupId = Cfg.Ins.Battle.GetBattleGroupId(eventId);
        //     var battleEventItems = Cfg.Ins.Battle.GetBattleEventItems(int.Parse(battleGroupId));
        //     return WeightedRandomSelect(battleEventItems);
        // }

        // #endregion

        // #region 事件类型7：老虎机事件
        // //获取老虎机规则
        // public static TigerResItem GetTigerResult(int eventId)
        // {
        //     var eventType = Cfg.Ins.Battle.GetMechanismType(eventId);
        //     if (eventType != 7)
        //     {
        //         Debug.LogError($"事件类型不是老虎机事件，无法获取老虎机结果，事件ID：{eventId}");
        //         return null;
        //     }
        //     var tigerGroupId = Cfg.Ins.Battle.GetTigerResGroupId(eventId);
        //     var tigerItems = Cfg.Ins.Battle.GetTigerResItems(Int32.Parse(tigerGroupId));
        //     return WeightedRandomSelect<TigerResItem>(tigerItems);
        // }

        // #endregion

        // #region 事件类型8：伤害事件

        // public static BattleAttrItem GetDamageItem(int eventId)
        // {
        //     var eventType = Cfg.Ins.Battle.GetMechanismType(eventId);
        //     if (eventType != 8)
        //     {
        //         Debug.LogError($"事件类型不是伤害事件，无法获取伤害数据，事件ID：{eventId}");
        //         return null;
        //     }
        //     var damageGroupId = Cfg.Ins.Battle.GetDamageGroupId(eventId);
        //     var damageItems = Cfg.Ins.Battle.GetDamageItems(Int32.Parse(damageGroupId));
        //     return WeightedRandomSelect<BattleAttrItem>(damageItems);
        // }

        // #endregion

        /// <summary>
        /// 解析 EventGroupInfo 字符串为机制选择列表
        /// 三段：机制#事件层#权重；四段：机制#类型#事件层或事件ID#权重（类型 0=层，1=ID）。
        /// </summary>
        public static List<P10BattleEventMechanismItem> ParseEventGroupInfo(string eventGroupInfo, int eventGroupId = 0)
        {
            var result = new List<P10BattleEventMechanismItem>();
            if (string.IsNullOrEmpty(eventGroupInfo))
                return result;

            var parts = eventGroupInfo.Split('|');
            foreach (var part in parts)
            {
                var fields = part.Split('#');
                if (fields.Length != 3 && fields.Length != 4)
                {
                    Debug.LogWarning($"[P10BattleEvent] EventGroupId={eventGroupId} EventGroupInfo 格式错误: {part}");
                    continue;
                }

                int selectionType = 0;
                int targetIndex = fields.Length == 4 ? 2 : 1;
                if (int.TryParse(fields[0], out int mechanismType) &&
                    (fields.Length == 3 || int.TryParse(fields[1], out selectionType)) &&
                    (selectionType == 0 || selectionType == 1) &&
                    long.TryParse(fields[targetIndex], out long targetId) &&
                    (selectionType == 1 || (targetId >= int.MinValue && targetId <= int.MaxValue)) &&
                    int.TryParse(fields[targetIndex + 1], out int weight))
                {
                    result.Add(new P10BattleEventMechanismItem
                    {
                        MechanismType = (P10BattleEventMechanismType)mechanismType,
                        SelectionType = selectionType,
                        EventLayerId = selectionType == 0 ? (int)targetId : 0,
                        // 与 FsBattleDataService 的 long ID 反查映射保持一致。
                        EventId = selectionType == 1 ? unchecked((int)targetId) : 0,
                        Weight = weight
                    });
                }
                else
                {
                    Debug.LogWarning($"[P10BattleEvent] EventGroupId={eventGroupId} EventGroupInfo 数值或类型错误（类型仅支持0/1）: {part}");
                }
            }
            return result;
        }

        /// <summary>
        /// P10 专用加权随机选择
        /// </summary>
        public static P10BattleEventMechanismItem? WeightedRandomSelectP10(
            List<P10BattleEventMechanismItem> items,
            int randSeed)
        {
            if (items == null || items.Count == 0)
                return null;
            if (items.Count == 1)
                return items[0];

            var totalWeight = items.Sum(i => i.Weight);
            if (totalWeight <= 0)
                return items[0];

            var random = new System.Random(randSeed % 789);
            var roll = random.Next(1, totalWeight + 1);
            var cumulative = 0;
            foreach (var item in items)
            {
                cumulative += item.Weight;
                if (roll <= cumulative)
                {
                    return item;

                }
            }
            return items[0];
        }
    }


}
