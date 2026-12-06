using System;
using System.Collections.Generic;
using System.Linq;
using Game.Hotfix;
using UnityEngine;
using Object = System.Object;

namespace FrameSyncBattle
{
    
    public class FsBattleDataService
    {
        #region Data Process
        protected Dictionary<string, UnitAttackData> AttackDataMap = new();

        protected Dictionary<string, BuffData> BuffDataMap = new();

        protected Dictionary<string, SkillAnimationData> SkillDataMap = new();
        protected Dictionary<string, SkillAnimationData> SkillDataByGroupMap = new();
        protected Dictionary<string, SkillSelectionData> SkillSelectionDataMap = new();
        protected Dictionary<string, List<SkillSelectionData> > SkillSelectionParentMap = new();

        /// <summary>
        /// 运行时（战斗中动态生成）的 SkillSelection 覆盖层（PMO 自动生成技能专用）。
        /// **不写 SkillSelectionDataMap**：避免污染 GetAvailable* / GetAllTeamPropertySkillSelectionDatas /
        /// GetAllClassSelectionDatas 等随机池与「战斗开始」缓存；只提供 GetSkillSelectionData 的查询回退。
        /// </summary>
        protected Dictionary<string, SkillSelectionData> RuntimeSkillSelectionDataMap = new();

        protected Dictionary<string, P10TriggerData> TriggerDataMap = new();

        protected Dictionary<string, P10PropertyAdventureData> AdventureDataMap = new();

        protected Dictionary<long, BattleExpData> BattleExpDataMap = new();

        protected Dictionary<string, FsBattleHeroPropertyFilterData> BattleHeroPropertyFilterDataMap = new();

        protected Dictionary<string, FsBattleSkillParameterData> SkillParameterDataMap = new();

        /// <summary>
        /// HeroStar Group 技能映射: key = "{groupKey}|{heroId}|{starLevel}" → skillKey
        /// 由 DRHeroStarSkill + DRP10BattleSkillParameter 在初始化时预构建
        /// </summary>
        protected Dictionary<string, string> HeroStarGroupSkillMap = new();

        /// <summary>
        /// GroupKey → 第一个 SkillKey，用于 HeroStarGroupSkillMap 找不到时的回退
        /// </summary>
        protected Dictionary<string, string> GroupKeyToFirstSkillMap = new();

        /// <summary>
        /// AttachToKey → 附着于该 Key 的技能列表（反向索引）
        /// 例: 技能 A.AttachToKey = "SkillB" → AttachToSkillMap["SkillB"] = ["A"]
        /// </summary>
        protected Dictionary<string, List<string>> AttachToSkillMap = new();

        public Dictionary<long, FsBattleMiningRewardData> MiningRewardDataMap = new();

        // P10战斗事件子表数据
        public Dictionary<long, FsP10BattleEvent_FightData> BattleEventFightDataMap = new();
        public Dictionary<long, FsP10BattleEventLootData> BattleEventLootDataMap = new();
        public Dictionary<long, FsP10BattleEventPactData> BattleEventPactDataMap = new();
        public Dictionary<long, FsP10BattleEventScoutData> BattleEventScoutDataMap = new();
        public Dictionary<long, FsP10BattleEventStatData> BattleEventStatDataMap = new();
        public Dictionary<long, FsP10BattleEventAdventureData> BattleEventAdventureDataMap = new();
        public Dictionary<long, FsP10BattleEventMiningData> BattleEventMiningDataMap = new();
        public Dictionary<long, FsP10BattleEventComboData> BattleEventComboDataMap = new();

        // P10战斗事件子表缓存（按LayerId分组）
        private Dictionary<long, List<FsP10BattleEvent_FightData>> _battleEventFightCache = new();
        private Dictionary<long, List<FsP10BattleEventLootData>> _battleEventLootCache = new();
        private Dictionary<long, List<FsP10BattleEventPactData>> _battleEventPactCache = new();
        private Dictionary<long, List<FsP10BattleEventScoutData>> _battleEventScoutCache = new();
        private Dictionary<long, List<FsP10BattleEventStatData>> _battleEventStatCache = new();
        private Dictionary<long, List<FsP10BattleEventAdventureData>> _battleEventAdventureCache = new();
        private Dictionary<long, List<FsP10BattleEventMiningData>> _battleEventMiningCache = new();
        private Dictionary<long, List<FsP10BattleEventComboData>> _battleEventComboCache = new();

        public void RecordAttackData(UnitAttackData data,bool cover = false)
        {
            var map = AttackDataMap;
            var key = data.Id;
            if (map.ContainsKey(key))
            {
                if(cover)
                    map[key] = data;
            }
            else
            {
                map.Add(key,data);
            }
        }
        public void RecordBuffData(BuffData data,bool cover = false)
        {
            var map = BuffDataMap;
            var key = data.Id;
            if (map.ContainsKey(key))
            {
                if(cover)
                    map[key] = data;
            }
            else
            {
                map.Add(key,data);
            }
        }
        public void RecordSkillData(SkillAnimationData data,bool cover = false,string prefix = "")
        {
            var map = SkillDataMap;
            var key = prefix + data.Key;
            if (map.ContainsKey(key))
            {
                if(cover)
                    map[key] = data;
            }
            else
            {
                map.Add(key,data);
            }
        }

        /// <summary>
        /// 通过 GroupKey 记录 SkillData 映射，用于通过 GroupKey 查找技能
        /// 应在 RecordSkillData 之后调用，使用 FsBattleSkillParameterData.GroupKey 作为权威来源
        /// </summary>
        public void RecordSkillDataByGroup(string groupKey, SkillAnimationData data, bool cover = false, string prefix = "")
        {
            if (string.IsNullOrEmpty(groupKey))
                return;

            var key = prefix + groupKey;
            if (SkillDataByGroupMap.ContainsKey(key))
            {
                if (cover)
                    SkillDataByGroupMap[key] = data;
            }
            else
            {
                SkillDataByGroupMap.Add(key, data);
            }
        }

        public void RecordSkillSelectionData(SkillSelectionData data,bool cover = false)
        {
            {
                var map = SkillSelectionDataMap;
                var key = data.Key;

                if ( map.ContainsKey(key) )
                {
                    if ( cover )
                        map[key] = data;
                }
                else
                {
                    map.Add(key, data);
                }
            }

            {
                string key = null;
                if (data.affectRange == SkillSelectionAffectRange.Self)
                {
                    key = data.parentSkill;
                }
                else if (data.affectRange == SkillSelectionAffectRange.AllFriendUnit)
                {
                    key = SkillSelectionData.AllParent;
                }

                if (!string.IsNullOrEmpty(key))
                {
                    var map = SkillSelectionParentMap;
                    if (map.ContainsKey(key))
                    {
                        if (cover && map[key].Contains(data))
                        {
                            return;
                        }
                        map[key].Add(data);
                    }
                    else
                    {
                        map.Add(key, new List<SkillSelectionData>() { data });
                    }
                }
            }
        }
        public void RecordTriggerData(P10TriggerData data,bool cover = false)
        {
            var map = TriggerDataMap;
            var key = data.TriggerKey;
            if (map.ContainsKey(key))
            {
                if(cover)
                    map[key] = data;
            }
            else
            {
                map.Add(key,data);
            }
        }

        public UnitAttackData GetAttackData(string key)
        {
            if (!AttackDataMap.TryGetValue(key, out var data))
            {
                FsDebug.LogError($"NotFind UnitAttackData {key}");
            }
            return data;
        }
        public BuffData GetBuffData(string key)
        {
            if (!BuffDataMap.TryGetValue(key, out var data))
            {
                FsDebug.LogError($"NotFind BuffData {key}");
            }
            return data;
        }
        public SkillAnimationData GetSkillData(string key , bool ignoreError = false)
        {
            if (!SkillDataMap.TryGetValue(key, out var data))
            {
                if (ignoreError)
                    return null;
                FsDebug.LogError($"NotFind SkillData {key}");
                return null;
            }
            return data;
        }

        public SkillAnimationData GetSkillDataByGroup(string groupKey, bool ignoreError = false)
        {
            if (!SkillDataByGroupMap.TryGetValue(groupKey, out var data))
            {
                if (ignoreError)
                    return null;
                FsDebug.LogError($"NotFind SkillData By GroupKey {groupKey}");
                return null;
            }
            return data;
        }
        

        public SkillSelectionData GetSkillSelectionData(BattleSkillSelectionItem item)
        {
            return GetSkillSelectionData(item.SkillSelectionKey);
        }
        public SkillSelectionData GetSkillSelectionData(string key)
        {
            if (SkillSelectionDataMap.TryGetValue(key, out var data))
            {
                return data;
            }
            // 表内没有 → 回退运行时（PMO 自动生成技能）覆盖层
            if (RuntimeSkillSelectionDataMap.TryGetValue(key, out var runtimeData))
            {
                return runtimeData;
            }
            return null;
        }

        /// <summary>
        /// 记录一张「战斗中动态生成」的 SkillSelection（PMO 自动生成技能）。
        /// 不进 SkillSelectionDataMap，因此不会出现在任何随机池 / 战斗开始缓存里。
        /// </summary>
        public void RecordRuntimeSkillSelectionData(SkillSelectionData data)
        {
            if (data == null || string.IsNullOrEmpty(data.Key))
                return;
            RuntimeSkillSelectionDataMap[data.Key] = data;
        }

        /// <summary>查询某个技能 Key 是否已注册工厂类型（避免 RecordFactoryType 重复 key 触发 LogError）</summary>
        public bool HasFactoryType(string key)
        {
            return !string.IsNullOrEmpty(key) && FactoryTypeMaps.ContainsKey(key);
        }
        public List<SkillSelectionData> GetSkillSelectionDataByParent(string parent)
        {
            var key = parent;
            if (!SkillSelectionParentMap.TryGetValue(key, out var datas))
            {
                return null;
            }
            return datas;
        }

        public P10TriggerData GetTriggerData(string key)
        {
            if (!TriggerDataMap.TryGetValue(key, out var data))
            {
                return null;
            }
            return data;
        }

        /// <summary>获取所有已记录的触发器配置（供全局事件注册遍历）</summary>
        public List<P10TriggerData> GetAllTriggerData()
        {
            return new List<P10TriggerData>(TriggerDataMap.Values);
        }

        public void RecordAdventureData(P10PropertyAdventureData data, bool cover = false)
        {
            var map = AdventureDataMap;
            var key = data.Id;
            if (map.ContainsKey(key))
            {
                if (cover)
                    map[key] = data;
            }
            else
            {
                map.Add(key, data);
            }
        }

        public void RecordBattleExpData(BattleExpData data, bool cover = false)
        {
            var map = BattleExpDataMap;
            var key = data.Id;
            if (map.ContainsKey(key))
            {
                if (cover)
                    map[key] = data;
            }
            else
            {
                map.Add(key, data);
            }
        }

        public void RecordMiningRewardData(FsBattleMiningRewardData data, bool cover = false)
        {
            var map = MiningRewardDataMap;
            var key = data.Id;
            
            if (map.ContainsKey(key))
            {
                if (cover)
                    map[key] = data;
            }
            else
            {
                map.Add(key, data);
            }
        }

        public FsBattleMiningRewardData GetMiningRewardData(int id)
        {
            if (!MiningRewardDataMap.TryGetValue(id, out var data))
            {
                return null;
            }
            return data;
        }

        public void AddMiningRewardData(FsBattleMiningRewardData data)
        {
            MiningRewardDataMap[data.Id] = data;
        }

        public void RemoveMiningRewardData(int id)
        {
            if (MiningRewardDataMap.ContainsKey(id))
            {
                MiningRewardDataMap.Remove(id);
            }
        }

        public void ClearMiningRewardDataMap()
        {
            MiningRewardDataMap.Clear();
        }

        #region P10战斗事件子表数据管理

        public void RecordBattleEventFightData(FsP10BattleEvent_FightData data, bool cover = false)
        {
            var map = BattleEventFightDataMap;
            if (map.ContainsKey(data.Id)) { if (cover) map[data.Id] = data; }
            else { map.Add(data.Id, data); }
        }
        public FsP10BattleEvent_FightData GetBattleEventFightData(BattleWaveEventID id)
        {
            return BattleEventFightDataMap.TryGetValue(ResolveEventIdLong(id.Value), out var data) ? data : null;
        }
        public void AddBattleEventFightData(FsP10BattleEvent_FightData data)
        {
            BattleEventFightDataMap[data.Id] = data;
        }
        public void ClearBattleEventFightDataMap()
        {
            BattleEventFightDataMap.Clear();
        }

        public void RecordBattleEventLootData(FsP10BattleEventLootData data, bool cover = false)
        {
            var map = BattleEventLootDataMap;
            if (map.ContainsKey(data.Id)) { if (cover) map[data.Id] = data; }
            else { map.Add(data.Id, data); }
        }
        public FsP10BattleEventLootData GetBattleEventLootData(BattleWaveEventID id)
        {
            return BattleEventLootDataMap.TryGetValue(ResolveEventIdLong(id.Value), out var data) ? data : null;
        }
        public void AddBattleEventLootData(FsP10BattleEventLootData data)
        {
            BattleEventLootDataMap[data.Id] = data;
        }
        public void ClearBattleEventLootDataMap()
        {
            BattleEventLootDataMap.Clear();
        }

        public void RecordBattleEventPactData(FsP10BattleEventPactData data, bool cover = false)
        {
            var map = BattleEventPactDataMap;
            if (map.ContainsKey(data.Id)) { if (cover) map[data.Id] = data; }
            else { map.Add(data.Id, data); }
        }
        public FsP10BattleEventPactData GetBattleEventPactData(BattleWaveEventID id)
        {
            return BattleEventPactDataMap.TryGetValue(ResolveEventIdLong(id.Value), out var data) ? data : null;
        }
        public void AddBattleEventPactData(FsP10BattleEventPactData data)
        {
            BattleEventPactDataMap[data.Id] = data;
        }
        public void ClearBattleEventPactDataMap()
        {
            BattleEventPactDataMap.Clear();
        }

        public void RecordBattleEventScoutData(FsP10BattleEventScoutData data, bool cover = false)
        {
            var map = BattleEventScoutDataMap;
            if (map.ContainsKey(data.Id)) { if (cover) map[data.Id] = data; }
            else { map.Add(data.Id, data); }
        }
        public FsP10BattleEventScoutData GetBattleEventScoutData(BattleWaveEventID id)
        {
            return BattleEventScoutDataMap.TryGetValue(ResolveEventIdLong(id.Value), out var data) ? data : null;
        }
        public void AddBattleEventScoutData(FsP10BattleEventScoutData data)
        {
            BattleEventScoutDataMap[data.Id] = data;
        }
        public void ClearBattleEventScoutDataMap()
        {
            BattleEventScoutDataMap.Clear();
        }

        public void RecordBattleEventStatData(FsP10BattleEventStatData data, bool cover = false)
        {
            var map = BattleEventStatDataMap;
            if (map.ContainsKey(data.Id)) { if (cover) map[data.Id] = data; }
            else { map.Add(data.Id, data); }
        }
        public FsP10BattleEventStatData GetBattleEventStatData(BattleWaveEventID id)
        {
            return BattleEventStatDataMap.TryGetValue(ResolveEventIdLong(id.Value), out var data) ? data : null;
        }
        public void AddBattleEventStatData(FsP10BattleEventStatData data)
        {
            BattleEventStatDataMap[data.Id] = data;
        }
        public void ClearBattleEventStatDataMap()
        {
            BattleEventStatDataMap.Clear();
        }

        public void RecordBattleEventComboData(FsP10BattleEventComboData data, bool cover = false)
        {
            var map = BattleEventComboDataMap;
            if (map.ContainsKey(data.Id)) { if (cover) map[data.Id] = data; }
            else { map.Add(data.Id, data); }
        }
        public FsP10BattleEventComboData GetBattleEventComboData(BattleWaveEventID id)
        {
            return BattleEventComboDataMap.TryGetValue(ResolveEventIdLong(id.Value), out var data) ? data : null;
        }
        public void AddBattleEventComboData(FsP10BattleEventComboData data)
        {
            BattleEventComboDataMap[data.Id] = data;
        }
        public void ClearBattleEventComboDataMap()
        {
            BattleEventComboDataMap.Clear();
        }

        public void RecordBattleEventMiningData(FsP10BattleEventMiningData data, bool cover = false)
        {
            var map = BattleEventMiningDataMap;
            if (map.ContainsKey(data.Id)) { if (cover) map[data.Id] = data; }
            else { map.Add(data.Id, data); }
        }
        public FsP10BattleEventMiningData GetBattleEventMiningData(BattleWaveEventID id)
        {
            return BattleEventMiningDataMap.TryGetValue(ResolveEventIdLong(id.Value), out var data) ? data : null;
        }
        public void AddBattleEventMiningData(FsP10BattleEventMiningData data)
        {
            BattleEventMiningDataMap[data.Id] = data;
        }
        public void ClearBattleEventMiningDataMap()
        {
            BattleEventMiningDataMap.Clear();
        }

        #endregion

        #region P10战斗事件Adventure

        public void RecordBattleEventAdventureData(FsP10BattleEventAdventureData data, bool cover = false)
        {
            var map = BattleEventAdventureDataMap;
            if (map.ContainsKey(data.Id)) { if (cover) map[data.Id] = data; }
            else { map.Add(data.Id, data); }
        }
        public FsP10BattleEventAdventureData GetBattleEventAdventureData(BattleWaveEventID eventID)
        {
            return BattleEventAdventureDataMap.TryGetValue(ResolveEventIdLong(eventID.Value), out var data) ? data : null;
        }
        public void AddBattleEventAdventureData(FsP10BattleEventAdventureData data)
        {
            BattleEventAdventureDataMap[data.Id] = data;
        }
        public void ClearBattleEventAdventureDataMap()
        {
            BattleEventAdventureDataMap.Clear();
        }

        #endregion

        #region P10战斗事件子表缓存加载与选择

        /// <summary>
        /// P10 事件行 Id 在数据表里是 long，新批次（6001/6101 开头的 10 位 Id）会超过 int 上限；
        /// 但波次数据沿用的 BattleWaveEventID 仍是 int，个别事件 Id 会被 (int) 截断
        /// （例如 6001003001 → 1706035705）。这里维护「截断值 → 原始 long Id」反查表，
        /// 让事件查表仍然命中真实行，同时不改变既有 int 口径的波次/UI 数据。
        /// </summary>
        private readonly Dictionary<int, long> _eventIdLongById = new();

        private void RegisterEventIdLong(long id)
        {
            if (id <= int.MaxValue) return;
            int key = unchecked((int)id);
            if (_eventIdLongById.TryGetValue(key, out var exist))
            {
                if (exist != id)
                {
                    UnityEngine.Debug.LogError(
                        $"[P10BattleEvent] 事件 Id 截断冲突：{exist} 与 {id} 截断后同为 {key}，查表可能命中错误行");
                }
                return;
            }
            _eventIdLongById.Add(key, id);
        }

        private long ResolveEventIdLong(int value)
        {
            return _eventIdLongById.TryGetValue(value, out var id) ? id : value;
        }

        private void RegisterEventIdLongFromMap<T>(Dictionary<long, T> map)
        {
            foreach (var id in map.Keys)
                RegisterEventIdLong(id);
        }

        private void RebuildEventIdLongMap()
        {
            _eventIdLongById.Clear();
            RegisterEventIdLongFromMap(BattleEventFightDataMap);
            RegisterEventIdLongFromMap(BattleEventLootDataMap);
            RegisterEventIdLongFromMap(BattleEventPactDataMap);
            RegisterEventIdLongFromMap(BattleEventScoutDataMap);
            RegisterEventIdLongFromMap(BattleEventStatDataMap);
            RegisterEventIdLongFromMap(BattleEventAdventureDataMap);
            RegisterEventIdLongFromMap(BattleEventMiningDataMap);
            RegisterEventIdLongFromMap(BattleEventComboDataMap);
        }

        /// <summary>
        /// 从已有的DataMap构建LayerId缓存
        /// </summary>
        public void LoadP10BattleEventSubTableCache()
        {
            RebuildEventIdLongMap();
            BuildCacheFromDataMap(_battleEventFightCache, BattleEventFightDataMap);
            BuildCacheFromDataMap(_battleEventLootCache, BattleEventLootDataMap);
            BuildCacheFromDataMap(_battleEventPactCache, BattleEventPactDataMap);
            BuildCacheFromDataMap(_battleEventScoutCache, BattleEventScoutDataMap);
            BuildCacheFromDataMap(_battleEventStatCache, BattleEventStatDataMap);
            BuildCacheFromDataMap(_battleEventAdventureCache, BattleEventAdventureDataMap);
            BuildCacheFromDataMap(_battleEventMiningCache, BattleEventMiningDataMap);
            BuildCacheFromDataMap(_battleEventComboCache, BattleEventComboDataMap);
        }

        private void BuildCacheFromDataMap<T>(Dictionary<long, List<T>> targetDict, Dictionary<long, T> sourceMap) where T : FsP10BattleEventData
        {
            targetDict.Clear();
            foreach (var kvp in sourceMap)
            {
                var data = kvp.Value;
                if (!targetDict.TryGetValue(data.EventLayerId, out var list))
                {
                    list = new List<T>();
                    targetDict.Add(data.EventLayerId, list);
                }
                list.Add(data);
            }
        }

        /// <summary>
        /// 根据机制类型和LayerId加权随机选择事件
        /// </summary>
        public BattleWaveEventID SelectP10BattleEventSubItem(Game.Hotfix.P10BattleEventMechanismType mechanismType, int eventLayerId, int randSeed, P10EventScope scope)
        {
            var allItems = new List<WeightedItem>();
            int totalWeight = 0;

            // 权重有一个扩展，保证随机数能够更随机
            int weightExtend = 10;

            switch (mechanismType)
            {
                case Game.Hotfix.P10BattleEventMechanismType.Battle:
                    if (_battleEventFightCache.TryGetValue(eventLayerId, out var fightList))
                    {
                        foreach (var row in fightList)
                        {
                            if (row.EventWeight > 0 && P10EventScopeUtil.IsEligible(row.EventScope, scope))
                            {
                                allItems.Add(new WeightedItem { Id = row.Id, Weight = row.EventWeight * weightExtend });
                                totalWeight += row.EventWeight  * weightExtend;
                            }
                        }
                    }
                    break;

                case Game.Hotfix.P10BattleEventMechanismType.Adventure:
                    if (_battleEventAdventureCache.TryGetValue(eventLayerId, out var adventureList))
                    {
                        foreach (var row in adventureList)
                        {
                            if (row.EventWeight > 0 && P10EventScopeUtil.IsEligible(row.EventScope, scope))
                            {
                                allItems.Add(new WeightedItem { Id = row.Id, Weight = row.EventWeight * weightExtend });
                                totalWeight += row.EventWeight  * weightExtend;
                            }
                        }
                    }
                    break;

                case Game.Hotfix.P10BattleEventMechanismType.Stat:
                    if (_battleEventStatCache.TryGetValue(eventLayerId, out var statList))
                    {
                        foreach (var row in statList)
                        {
                            if (row.EventWeight > 0 && P10EventScopeUtil.IsEligible(row.EventScope, scope))
                            {
                                allItems.Add(new WeightedItem { Id = row.Id, Weight = row.EventWeight * weightExtend });
                                totalWeight += row.EventWeight  * weightExtend;
                            }
                        }
                    }
                    break;

                case Game.Hotfix.P10BattleEventMechanismType.Combo:
                    if (_battleEventComboCache.TryGetValue(eventLayerId, out var comboList))
                    {
                        foreach (var row in comboList)
                        {
                            if (row.EventWeight > 0 && P10EventScopeUtil.IsEligible(row.EventScope, scope))
                            {
                                allItems.Add(new WeightedItem { Id = row.Id, Weight = row.EventWeight * weightExtend });
                                totalWeight += row.EventWeight * weightExtend;
                            }
                        }
                    }
                    break;

                case Game.Hotfix.P10BattleEventMechanismType.Loot:
                    if (_battleEventLootCache.TryGetValue(eventLayerId, out var lootList))
                    {
                        foreach (var row in lootList)
                        {
                            if (row.EventWeight > 0 && P10EventScopeUtil.IsEligible(row.EventScope, scope))
                            {
                                allItems.Add(new WeightedItem { Id = row.Id, Weight = row.EventWeight * weightExtend });
                                totalWeight += row.EventWeight * weightExtend;
                            }
                        }
                    }
                    break;

                case Game.Hotfix.P10BattleEventMechanismType.Scout:
                    if (_battleEventScoutCache.TryGetValue(eventLayerId, out var scoutList))
                    {
                        foreach (var row in scoutList)
                        {
                            if (row.EventWeight > 0 && P10EventScopeUtil.IsEligible(row.EventScope, scope))
                            {
                                allItems.Add(new WeightedItem { Id = row.Id, Weight = row.EventWeight * weightExtend });
                                totalWeight += row.EventWeight * weightExtend;
                            }
                        }
                    }
                    break;

                case Game.Hotfix.P10BattleEventMechanismType.Pact:
                    if (_battleEventPactCache.TryGetValue(eventLayerId, out var pactList))
                    {
                        foreach (var row in pactList)
                        {
                            if (row.EventWeight > 0 && P10EventScopeUtil.IsEligible(row.EventScope, scope))
                            {
                                allItems.Add(new WeightedItem { Id = row.Id, Weight = row.EventWeight * weightExtend });
                                totalWeight += row.EventWeight  * weightExtend;
                            }
                        }
                    }
                    break;

                case Game.Hotfix.P10BattleEventMechanismType.Mining:
                    if (_battleEventMiningCache.TryGetValue(eventLayerId, out var miningList))
                    {
                        foreach (var row in miningList)
                        {
                            if (row.EventWeight > 0 && P10EventScopeUtil.IsEligible(row.EventScope, scope))
                            {
                                allItems.Add(new WeightedItem { Id = row.Id, Weight = row.EventWeight * weightExtend });
                                totalWeight += row.EventWeight * weightExtend;
                            }
                        }
                    }
                    break;

                case Game.Hotfix.P10BattleEventMechanismType.None:
                    // allItems.Add(new WeightedItem { Id = 0, Weight = 1 });
                    // totalWeight += 1;
                    break;

                default:
                    UnityEngine.Debug.LogError($"[P10BattleEvent] 未知的机制类型: {mechanismType}");
                    return default;
            }

            if (allItems.Count == 0)
            {
                UnityEngine.Debug.LogError($"[P10BattleEvent] 子表机制 {mechanismType} 中没有找到 EventLayerId={eventLayerId}、作用域={scope} 的可用数据（EventWeight>0 且 EventScope 合格）");
                return default;
            }

            if (totalWeight <= 0)
                return new BattleWaveEventID((int)allItems[0].Id);

            var random = new System.Random(randSeed % 894 );
            var roll = random.Next(1, totalWeight + 1);
            long cumulative = 0;
            foreach (var item in allItems)
            {
                cumulative += item.Weight;
                if (roll <= cumulative)
                {
                    return new BattleWaveEventID((int)item.Id);
                }
            }
            return new BattleWaveEventID((int)allItems[0].Id);
        }

        /// <summary>
        /// 按机制 + Layer 枚举事件行（包含 EventWeight=0 的停用行，由调用方自行过滤）。
        /// 用于品质仪式转盘的候选事件名收集。
        /// </summary>
        public List<FsP10BattleEventData> GetP10BattleEventLayerItems(
            P10BattleEventMechanismType mechanismType, int eventLayerId)
        {
            var result = new List<FsP10BattleEventData>();
            switch (mechanismType)
            {
                case P10BattleEventMechanismType.Battle:
                    if (_battleEventFightCache.TryGetValue(eventLayerId, out var fightList)) result.AddRange(fightList);
                    break;
                case P10BattleEventMechanismType.Adventure:
                    if (_battleEventAdventureCache.TryGetValue(eventLayerId, out var adventureList)) result.AddRange(adventureList);
                    break;
                case P10BattleEventMechanismType.Stat:
                    if (_battleEventStatCache.TryGetValue(eventLayerId, out var statList)) result.AddRange(statList);
                    break;
                case P10BattleEventMechanismType.Loot:
                    if (_battleEventLootCache.TryGetValue(eventLayerId, out var lootList)) result.AddRange(lootList);
                    break;
                case P10BattleEventMechanismType.Scout:
                    if (_battleEventScoutCache.TryGetValue(eventLayerId, out var scoutList)) result.AddRange(scoutList);
                    break;
                case P10BattleEventMechanismType.Pact:
                    if (_battleEventPactCache.TryGetValue(eventLayerId, out var pactList)) result.AddRange(pactList);
                    break;
                case P10BattleEventMechanismType.Mining:
                    if (_battleEventMiningCache.TryGetValue(eventLayerId, out var miningList)) result.AddRange(miningList);
                    break;
                case P10BattleEventMechanismType.Combo:
                    if (_battleEventComboCache.TryGetValue(eventLayerId, out var comboList)) result.AddRange(comboList);
                    break;
            }
            return result;
        }

        /// <summary>
        /// 事件组 + 目标稀有度 → 该组里所有同稀有度事件的标题（去重、保序）。
        /// 只用于 DisplayRarity 转盘的滚动条文案，不参与事件选择。
        /// </summary>
        public List<string> CollectEventTitlesByRarity(int eventGroupId, BattleRarity rarity, P10EventScope scope = P10EventScope.Any)
        {
            var titles = new List<string>();
            if (eventGroupId <= 0)
                return titles;

            var eventConfig = Cfg.Ins.Battle.GetP10BattleEvent(eventGroupId);
            if (eventConfig == null)
                return titles;

            var mechanismItems = BattleEventUtility.ParseEventGroupInfo(eventConfig.EventGroupInfo, eventGroupId);
            var seenTitles = new HashSet<string>();

            void AddIfMatch(FsP10BattleEventData data)
            {
                if (data == null)
                    return;
                if (data.Rarity != rarity)
                    return;

                string title = !string.IsNullOrEmpty(data.EventTitle) ? data.EventTitle : data.Key;
                if (string.IsNullOrEmpty(title))
                    return;
                if (!seenTitles.Add(title))
                    return;
                titles.Add(title);
            }

            foreach (var item in mechanismItems)
            {
                if (item.SelectionType == 1)
                {
                    AddIfMatch(GetP10BattleEventData(item.MechanismType, new BattleWaveEventID(item.EventId)));
                    continue;
                }

                foreach (var data in GetP10BattleEventLayerItems(item.MechanismType, item.EventLayerId))
                {
                    if (data.EventWeight <= 0)
                        continue;
                    if (!P10EventScopeUtil.IsEligible(data.EventScope, scope))
                        continue;
                    AddIfMatch(data);
                }
            }

            return titles;
        }


        public FsP10BattleEventData GetP10BattleEventData(P10BattleEventMechanismType mechanismType, BattleWaveEventID eventId)
        {
            switch(mechanismType )
            {
                case P10BattleEventMechanismType.Battle:
                    return GetBattleEventFightData(eventId);
                case P10BattleEventMechanismType.Adventure:
                    return GetBattleEventAdventureData(eventId);
                case P10BattleEventMechanismType.Stat:
                    return GetBattleEventStatData(eventId);
                case P10BattleEventMechanismType.Loot:
                    return GetBattleEventLootData(eventId);
                case P10BattleEventMechanismType.Scout:
                    return GetBattleEventScoutData(eventId);
                case P10BattleEventMechanismType.Pact:
                    return GetBattleEventPactData(eventId);
                case P10BattleEventMechanismType.Mining:
                    return GetBattleEventMiningData(eventId);
                case P10BattleEventMechanismType.Combo:
                    return GetBattleEventComboData(eventId);
                default:
                    return null;
            }
        }

        /// <summary>
        /// 根据 EventId 反查 MechanismType 和 EventData。
        /// 遍历所有机制类型的 Map，返回第一个匹配项。
        /// 若 EventId 在多个 Map 中存在，会记录 Warning。
        /// </summary>
        public bool TryGetP10BattleEventDataByEventId(int eventId,
            out P10BattleEventMechanismType mechanismType, out FsP10BattleEventData data)
        {
            mechanismType = P10BattleEventMechanismType.None;
            data = null;

            // 按顺序遍历所有类型
            var types = new[]
            {
                P10BattleEventMechanismType.Battle,
                P10BattleEventMechanismType.Adventure,
                P10BattleEventMechanismType.Stat,
                P10BattleEventMechanismType.Loot,
                P10BattleEventMechanismType.Scout,
                P10BattleEventMechanismType.Pact,
                P10BattleEventMechanismType.Mining,
                // Combo 追加到**末尾**：comments 见规划 §4.2 —— 数组按顺序取第一个命中，
                // 插前面会改变既有事件的归属判定。
                P10BattleEventMechanismType.Combo,
            };

            foreach (var type in types)
            {
                var candidate = GetP10BattleEventData(type, new BattleWaveEventID(eventId));
                if (candidate != null)
                {
                    if (data != null)
                    {
                        // 已找到一条，现在又找到一条 → 重复
                        continue;
                    }
                    mechanismType = type;
                    data = candidate;
                }
            }

            return data != null;
        }

        /// <summary>
        /// 根据机制类型和事件Id获取Key
        /// </summary>
        public string GetP10BattleEventKey(Game.Hotfix.P10BattleEventMechanismType mechanismType, BattleWaveEventID eventId)
        {
            var data = GetP10BattleEventData(mechanismType, eventId);
            return data?.Key ?? "";
        }

        private class WeightedItem
        {
            public long Id;
            public long Weight;
        }

        #endregion

        public void RecordBattleHeroPropertyFilterData(FsBattleHeroPropertyFilterData data, bool cover = false)
        {
            var map = BattleHeroPropertyFilterDataMap;
            var key = data.Id;
            if (map.ContainsKey(key)) { if (cover) map[key] = data; }
            else { map.Add(key, data); }
        }

        public FsBattleHeroPropertyFilterData GetBattleHeroPropertyFilterData(string key)
        {
            if (!BattleHeroPropertyFilterDataMap.TryGetValue(key, out var data)) return null;
            return data;
        }

        /// <summary>
        /// 默认（基础）英雄属性过滤行（Key = <see cref="FsBattleHeroPropertyFilterData.DefaultId"/>）。
        /// **英雄属性过滤的唯一默认行入口**：需要基础权重的地方都取这一行，不要硬编码 "0"。
        /// 取不到返回 null。
        /// </summary>
        public FsBattleHeroPropertyFilterData GetDefaultBattleHeroPropertyFilterData()
        {
            return GetBattleHeroPropertyFilterData(FsBattleHeroPropertyFilterData.DefaultId);
        }

        /// <summary>
        /// 该单位是否有可用的英雄属性过滤数据（英雄行或默认行任一非空）。
        /// 与 <see cref="TryBuildEffectiveHeroPropertyWeights"/> 同源，避免各处重复判定「哪一行算有效」。
        /// </summary>
        public bool HasBattleHeroPropertyFilter(string unitId)
        {
            if (!string.IsNullOrEmpty(unitId) && unitId != FsBattleHeroPropertyFilterData.DefaultId)
            {
                var heroRow = GetBattleHeroPropertyFilterData(unitId);
                if (heroRow != null && heroRow.AllWeights.Count > 0) return true;
            }

            var defaultRow = GetDefaultBattleHeroPropertyFilterData();
            return defaultRow != null && defaultRow.AllWeights.Count > 0;
        }

        /// <summary>
        /// 英雄属性过滤的**统一取数入口**：有效权重 = 英雄行 + 默认（基础）行，逐列相加，缺失行按 0。
        /// 两行都不存在/都为空时返回 false（out 为 null）；否则 out 为新建字典（`AllWeights` 口径，含 0 列）。
        /// 物理/法术等上层筛选规则不在这里做，调用方自行处理。
        /// </summary>
        public bool TryBuildEffectiveHeroPropertyWeights(string unitId,
            out Dictionary<FsUnitPropertyType, int> weights)
        {
            weights = null;

            var defaultRow = GetDefaultBattleHeroPropertyFilterData();
            bool hasDefault = defaultRow != null && defaultRow.AllWeights.Count > 0;

            // unitId == DefaultId 时英雄行与默认行是同一行，不能重复相加
            FsBattleHeroPropertyFilterData heroRow = null;
            if (!string.IsNullOrEmpty(unitId) && unitId != FsBattleHeroPropertyFilterData.DefaultId)
                heroRow = GetBattleHeroPropertyFilterData(unitId);
            bool hasHero = heroRow != null && heroRow.AllWeights.Count > 0;

            if (!hasHero && !hasDefault) return false;

            var result = new Dictionary<FsUnitPropertyType, int>();
            if (hasDefault)
            {
                foreach (var kvp in defaultRow.AllWeights)
                    result[kvp.Key] = kvp.Value;
            }

            if (hasHero)
            {
                foreach (var kvp in heroRow.AllWeights)
                {
                    result.TryGetValue(kvp.Key, out int exist);
                    result[kvp.Key] = exist + kvp.Value;
                }
            }

            weights = result;
            return true;
        }

        public void AddBattleHeroPropertyFilterData(FsBattleHeroPropertyFilterData data)
        {
            BattleHeroPropertyFilterDataMap[data.Id] = data;
        }

        public void RemoveBattleHeroPropertyFilterData(string key)
        {
            if (BattleHeroPropertyFilterDataMap.ContainsKey(key))
                BattleHeroPropertyFilterDataMap.Remove(key);
        }

        public void ClearBattleHeroPropertyFilterDataMap()
        {
            BattleHeroPropertyFilterDataMap.Clear();
        }

        public void RecordSkillParameterData(FsBattleSkillParameterData data, bool cover = false)
        {
            var map = SkillParameterDataMap;
            var key = data.Key;
            if (map.ContainsKey(key)) { if (cover) map[key] = data; }
            else { map.Add(key, data); }
        }

        public FsBattleSkillParameterData GetSkillParameterData(string key)
        {
            if (!SkillParameterDataMap.TryGetValue(key, out var data)) return null;
            return data;
        }

        public void AddSkillParameterData(FsBattleSkillParameterData data)
        {
            SkillParameterDataMap[data.Key] = data;
        }

        public void RemoveSkillParameterData(string key)
        {
            if (SkillParameterDataMap.ContainsKey(key))
                SkillParameterDataMap.Remove(key);
        }

        public void ClearSkillParameterDataMap()
        {
            SkillParameterDataMap.Clear();
            AttachToSkillMap.Clear();
        }

        public IEnumerable<FsBattleSkillParameterData> GetAllSkillParameterData()
        {
            return SkillParameterDataMap.Values;
        }

        #region AttachToKey 反向索引

        /// <summary>
        /// 构建 AttachToKey 反向索引（在所有技能参数加载完成后调用）
        /// 遍历所有 SkillParameterData，根据每条记录的 AttachToKey 填表。
        /// </summary>
        public void BuildAttachToSkillMap()
        {
            AttachToSkillMap.Clear();
            foreach (var kv in SkillParameterDataMap)
            {
                var data = kv.Value;
                if (string.IsNullOrEmpty(data.AttachToKey)) continue;

                // 验证目标技能 Key 是否存在
                if (!SkillParameterDataMap.ContainsKey(data.AttachToKey))
                {
                    FsDebug.LogError($"AttachToKey 配置错误: 技能 [{data.Key}] 的 AttachToKey=[{data.AttachToKey}] 指向了不存在的技能Key，请检查配表");
                    continue;
                }

                if (!AttachToSkillMap.ContainsKey(data.AttachToKey))
                    AttachToSkillMap[data.AttachToKey] = new List<string>();

                AttachToSkillMap[data.AttachToKey].Add(data.Key);
            }
        }

        /// <summary>
        /// 获取附着于指定 SkillKey 的技能 Key 列表
        /// </summary>
        public List<string> GetAttachedSkillKeys(string skillKey)
        {
            if (AttachToSkillMap.TryGetValue(skillKey, out var list))
                return list;
            return null;
        }

        #endregion

        #region SKI（技能施放）引用校验

        /// <summary>
        /// 校验所有 act_skill / act_skill_yellow 行的 [SKI] 引用（开局一次，仅日志、不改行为）：
        /// 引用值必须是「已存在的具体技能 Key」或「可解析的技能组 Key」。
        /// 运行期 [SKI] 找不到技能是静默跳过（见 SkillCaster.CastPasvSkill），这里把配表错误提前到开局暴露。
        /// 只校验主 Action 段（PassiveInfo.ActionEffectConfig）以 [SKI] 开头的行 —— 与配表约定一致。
        /// </summary>
        public void ValidateSkillCastRefs()
        {
            if (SkillParameterDataMap.Count == 0) return;

            List<string> errors = null;
            foreach (var kv in SkillParameterDataMap)
            {
                var data = kv.Value as FsBattleSkillParameterData_DefaultSkill;
                var actionCfg = data?.PassiveData?.ActionEffectConfig;
                if (string.IsNullOrEmpty(actionCfg)) continue;
                if (!actionCfg.StartsWith("[" + P10ConfigUtils.P10SkillCastConfigTag + "]")) continue;

                var refs = P10ConfigUtils.P10ParseConfig(actionCfg, P10ConfigUtils.P10SkillCastConfigTag);
                if (refs == null || refs.Length == 0) continue;

                if (refs.Length != 1)
                {
                    // [SKI]{a|b}：解析侧要求恰好 1 段，多段会在 Actionor 构造时 NRE，这里提前报出来
                    (errors ??= new List<string>()).Add($"{data.Key} → [SKI] 段数应为 1，实际 {refs.Length}（{actionCfg}）");
                    continue;
                }

                var skillRef = refs[0]?.Trim();
                if (string.IsNullOrEmpty(skillRef)) continue;

                // 具体技能 Key 或 可解析的技能组 Key（组 Key 只要有登记即可，具体档位在运行期按 HeroId+星级解析）
                if (SkillParameterDataMap.ContainsKey(skillRef)) continue;
                if (GroupKeyToFirstSkillMap.ContainsKey(skillRef)) continue;

                (errors ??= new List<string>()).Add($"{data.Key} → [{skillRef}]");
            }

            if (errors != null && errors.Count > 0)
            {
                FsDebug.LogError($"[SKI] 技能施放引用校验失败（{errors.Count} 处）：引用既不是已存在的技能 Key，也不是可解析的技能组 Key，运行期会被静默跳过：\n  "
                    + string.Join("\n  ", errors));
            }
        }

        #endregion

        #region HeroStar GroupKey → SkillKey 解析

        private static string MakeHeroStarGroupKey(string groupKey, int heroId, int starLevel)
        {
            return $"{groupKey}|{heroId}|{starLevel}";
        }

        /// <summary>
        /// 构建 HeroStarGroupSkillMap 映射条目（仅首次写入）
        /// </summary>
        public void RecordHeroStarGroupSkill(string groupKey, int heroId, int starLevel, string skillKey)
        {
            var compositeKey = MakeHeroStarGroupKey(groupKey, heroId, starLevel);
            if (!HeroStarGroupSkillMap.ContainsKey(compositeKey))
                HeroStarGroupSkillMap[compositeKey] = skillKey;
        }

        /// <summary>
        /// 记录 GroupKey 对应的第一个 SkillKey（回退用，仅首次写入）
        /// </summary>
        public void RecordGroupKeyFirstSkill(string groupKey, string skillKey)
        {
            if (!GroupKeyToFirstSkillMap.ContainsKey(groupKey))
                GroupKeyToFirstSkillMap[groupKey] = skillKey;
        }

        /// <summary>
        /// 根据 GroupKey + HeroId + StarLevel 解析出对应的技能 Key
        /// 优先查 HeroStarGroupSkillMap，找不到则回退到 GroupKeyToFirstSkillMap
        /// </summary>
        public string ResolveSkillKeyByGroup(string groupKey, int heroId, int starLevel)
        {
            if (string.IsNullOrEmpty(groupKey))
                return null;

            // 1. 优先：HeroStar Group 映射
            var compositeKey = MakeHeroStarGroupKey(groupKey, heroId, starLevel);
            if (HeroStarGroupSkillMap.TryGetValue(compositeKey, out var skillKey))
                return skillKey;

            // 2. 回退：GroupKey 第一个技能
            if (GroupKeyToFirstSkillMap.TryGetValue(groupKey, out skillKey))
                return skillKey;

            return null;
        }

        /// <summary>
        /// 检查 HeroStarGroupSkillMap 中是否存在指定的 groupKey + heroId + starLevel 映射
        /// </summary>
        public bool HasHeroStarGroupMapping(string groupKey, int heroId, int starLevel)
        {
            var compositeKey = MakeHeroStarGroupKey(groupKey, heroId, starLevel);
            return HeroStarGroupSkillMap.ContainsKey(compositeKey);
        }

        #endregion

        public P10PropertyAdventureData GetAdventureData(string key)
        {
            if (!AdventureDataMap.TryGetValue(key, out var data))
            {
                return null;
            }
            return data;
        }

        public BattleExpData GetBattleExpData(int id)
        {
            if (!BattleExpDataMap.TryGetValue(id, out var data))
            {
                FsDebug.LogError($"NotFind BattleExpData {id}");
                return null;
            }
            return data;
        }

        public List<P10PropertyAdventureData> GetAllAdventureDatas()
        {
            return AdventureDataMap.Values.ToList();
        }

        public List<P10PropertyAdventureData> GetAllAdventureDatasByRarity(int rarityLevel)
        {
            return AdventureDataMap.Values.Where(x=>x.level == rarityLevel).ToList();
        }

        /// <summary>
        /// 获取所有技能选择数据
        /// </summary>
        public List<SkillSelectionData> GetAllSkillSelectionDatas()
        {
            return SkillSelectionDataMap.Values.ToList();
        }

        /// <summary>
        /// 获取所有 TeamProperty 类型的技能选择数据
        /// </summary>
        public List<SkillSelectionData> GetAllTeamPropertySkillSelectionDatas()
        {
            return SkillSelectionDataMap.Values
                .Where(x => x.SSType == SkillSelectionType.TeamPropertySkill || x.SSType == SkillSelectionType.TeamPropertyUpgrade)
                .ToList();
        }

        /// <summary>
        /// 获取所有职业选择（ClassSelection）类型的技能选择数据
        /// </summary>
        public List<SkillSelectionData> GetAllClassSelectionDatas()
        {
            return SkillSelectionDataMap.Values
                .Where(x => x.SSType == SkillSelectionType.ClassSelection)
                .ToList();
        }

        /// <summary>
        /// 获取所有职业技能选择（JobSelection）类型的技能选择数据
        /// </summary>
        public List<SkillSelectionData> GetAllJobSelectionDatas()
        {
            return SkillSelectionDataMap.Values
                .Where(x => x.SSType == SkillSelectionType.JobSelection)
                .ToList();
        }

        // 原 GetClassSelectionDatasByRarity(BattleRarity) 已删除：ClassSelection 抽取不再按稀有度筛选
        //（主池只按 ParentSkill=SS 前置 + 未拥有 + Layer 阶梯 + 可选的 ClassType 去重
        //  —— 去重由 BattleSetting.ClassSelectionTypeDedupe 控制，1 = 同流派最多 1 张，0/缺省 = 不去重；
        //  本层卡不够时 P10Ext 会回退到"全部派系技能（不限层）"补位，前置 SS 仍必须满足），该接口无任何调用者。

        // TODO  把筛选工作前置到战斗开始
        public List<SkillSelectionDataWithUnit> GetAvailableSkillSelectionDatas( FsBattleLogic battle )
        {
            var datas = new List<SkillSelectionDataWithUnit>();

            // 第一步，找出所有友方存活的角色，并通过角色找角色相关的技能
            var allAliveUnits = new List<FsUnitLogic>();
            battle.EntityService.CollectAlivePlayerUnits(allAliveUnits);

            foreach (var unit in allAliveUnits)
            {
                if ( unit.TeamID == BattleUnitTeam.Player && unit.IsLive() ) // 确认unit是我方并且存活
                {
                    foreach (var skillId in unit.SkillHandler.GetAllSkillIds())  // 遍历所有技能
                    {
                        var selectData = GetSkillSelectionDataByParent(skillId);
                        if (selectData == null) continue;
                        datas.AddRange(selectData.Select(x=>new SkillSelectionDataWithUnit(){
                            SSData = x,
                            unitId = unit.Data.Id,
                        }));               // 父技能索引
                    }

                    foreach( var skillSelectionId in unit.SkillHandler.GetAllSkillSelectionId())  // 遍历所有 skill selection Id
                    {
                        var selectData = GetSkillSelectionDataByParent(skillSelectionId);
                        if (selectData == null) continue;
                        datas.AddRange(selectData.Select(x=>new SkillSelectionDataWithUnit(){
                            SSData = x,
                            unitId = unit.Data.Id,
                        }));               // 子技能索引
                    }

                    // 把已经拥有的技能排除掉
                    var hasSkills = unit.SkillHandler.GetAllSkillIds();
                    
                    datas.RemoveAll(x=>unit.SkillHandler.HasSkillSelection(x.SSData.Key));
                }
            }

            // 同时加入所有无Parent要求的技能
            // datas.AddRange(GetSkillSelectionDataByParent(SkillSelectionData.AllParent).Select(x=>new SkillSelectionDataWithUnit(){
            //     SSData = x,
            //     unitId = SkillSelectionData.AllPlayer,
            // }));

            // UnityEngine.Debug.Log($"GetAvailableSkillSelectionDatas {string.Join(",",datas.Select(x=>x.SSData.Key))}");


            return datas;
        }

        
        public List<SkillSelectionDataWithUnit> GetAvailableSkillSelectionBuffDatas( FsBattleLogic battle )
        {
            var datas = new List<SkillSelectionDataWithUnit>();

            // 同时加入所有无Parent要求的技能
            datas.AddRange(GetSkillSelectionDataByParent(SkillSelectionData.AllParent).Select(x=>new SkillSelectionDataWithUnit(){
                SSData = x,
                unitId = SkillSelectionData.AllPlayer,
            }));

            // UnityEngine.Debug.Log($"GetAvailableSkillSelectionDatas {string.Join(",",datas.Select(x=>x.SSData.Key))}");


            return datas;
        }

        public List<SkillSelectionDataWithUnit> GetGlobalSkillSelectionDatas( FsBattleLogic battle )
        {
            var datas = new List<SkillSelectionDataWithUnit>();
            // 同时加入所有无Parent要求的技能
            datas.AddRange(GetSkillSelectionDataByParent(SkillSelectionData.AllParent).Select(x=>new SkillSelectionDataWithUnit(){
                SSData = x,
                unitId = SkillSelectionData.AllPlayer,
            }));

            // UnityEngine.Debug.Log($"GetAvailableSkillSelectionDatas {string.Join(",",datas.Select(x=>x.SSData.Key))}");


            return datas;
        }

        #endregion

        #region Factory Create

        protected Dictionary<string, Type> FactoryTypeMaps = new();

        protected Object Create(string key)
        {
            if (FactoryTypeMaps.TryGetValue(key, out var type))
            {
                return Activator.CreateInstance(type);
            }
            return null;
        }

        public void RecordFactoryType(string key, Type type)
        {
            if (FactoryTypeMaps.ContainsKey(key))
            {
                FsDebug.LogError($"Repeat Key Type {key} {type.Name}");
                return;
            }
            FactoryTypeMaps.Add(key,type);
        }
        
        
        public SkillBase CreateSkill(SkillAnimationData data)
        {
            return Create(data.Key) as SkillBase;
        }

        public SkillBase CreateSkill(FsBattleSkillParameterData data)
        {
            return Create(data.Key) as SkillBase;
        }

        public BuffBase CreateBuff(BuffData data)
        {
            return Create(data.TemplateKey) as BuffBase;
        }

        public SkillBase CreateSkill(string key)
        {
            return Create(key) as SkillBase;
        }

        public BuffBase CreateBuff(string key)
        {
            return Create(key) as BuffBase;
        }

        public SkillBase CreateSkill<T>() where T : SkillBase
        {
            return Activator.CreateInstance<T>() as SkillBase;
        }

        #endregion

        #region 单位类型基础数据配置
        protected Dictionary<string, FsUnitTypeData> UnitTypeDataMap = new();
        public void RecordUnitTypeData(FsUnitTypeData data,bool cover = false)
        {
            var map = UnitTypeDataMap;
            var key = data.Id;
            if (map.ContainsKey(key))
            {
                if(cover)
                    map[key] = data;
            }
            else
            {
                map.Add(key,data);
            }
        }
        public FsUnitTypeData GeUnitTypeData(string key)
        {
            if (!UnitTypeDataMap.TryGetValue(key, out var data))
            {
                FsDebug.LogError($"NotFind UnitTypeData {key}");
            }
            return data;
        }

        #endregion
        
        #region 点位配置
        
        public void RecordTeamIndexPoint(BattleUnitTeam team, BattlePositionID index, Vector3 worldPosition, Vector3 euler,bool cover = false)
        {
            string key = team + "_" + index;
            var map = _datas;
            if (map.ContainsKey(key))
            {
                if(cover)
                    map[key] = new FsAnglePoint(worldPosition,euler);
            }
            else
            {
                map.Add(key,new FsAnglePoint(worldPosition,euler));
            }
        }
        private readonly Dictionary<string, FsAnglePoint> _datas = new();

        public FsAnglePoint GetTeamIndexPoint(BattleUnitTeam team, BattlePositionID index)
        {
            string key = team + "_" + index;
            if (!_datas.TryGetValue(key, out var data))
            {
                FsDebug.LogError($"Not Find Match AnglePoint Data {key}");
            }
            return data;
        }

        public void RecordItemIndexPoint( BattlePositionID index, Vector3 worldPosition, Vector3 euler, bool cover = false)
        {
            string key =  "Item_" + index;
            var map = _datas;
            if (map.ContainsKey(key))
            {
                if(cover)
                    map[key] = new FsAnglePoint(worldPosition,euler);
            }
            else
            {
                map.Add(key,new FsAnglePoint(worldPosition,euler));
            }

        }

        
        public FsAnglePoint GetItemIndexPoint(BattlePositionID index)
        {
            string key = "Item_" + index;
            if (!_datas.TryGetValue(key, out var data))
            {
                FsDebug.LogError($"Not Find Match AnglePoint Data {key}");
            }
            return data;
        }

        
        public void RecordEventObjIndexPoint( BattlePositionID index, Vector3 worldPosition, Vector3 euler, bool cover = false)
        {
            string key =  "EventObj_" + index;
            var map = _datas;
            if (map.ContainsKey(key))
            {
                if(cover)
                    map[key] = new FsAnglePoint(worldPosition,euler);
            }
            else
            {
                map.Add(key,new FsAnglePoint(worldPosition,euler));
            }

        }

        public FsAnglePoint GetEventObjPoint()
        {
            var index = new BattlePositionID(BattlePositionRow.Front, 1);
            string key = "EventObj_" + index;
            if (!_datas.TryGetValue(key, out var data))
            {
                FsDebug.LogError($"Not Find Match AnglePoint Data {key}");
            }
            return data;
        }
        
        public FsAnglePoint GetEventObjIndexPoint(BattlePositionID index)
        {
            string key = "EventObj_" + index;
            if (!_datas.TryGetValue(key, out var data))
            {
                FsDebug.LogError($"Not Find Match AnglePoint Data {key}");
            }
            return data;
        }

        /// <summary>
        /// 策划在 FsBattleLocationUnity 中配置的物品掉落点（Transform 引用烘焙而来），按索引获取。
        /// 索引超界自动取模；未配置任何掉落点时回退到 EventObj 点（保持旧行为），避免空引用。
        /// </summary>
        private List<FsAnglePoint> _itemDropPoints = new List<FsAnglePoint>();

        /// <summary>对决组 Base 侧队形（烘焙自 FsBattleLocationUnity，以 0,0,0 为中心配置，品红）。
        /// 嵌套列表按单位个数选队形：[0]=1 个、[1]=2 个、[2]=3 个。</summary>
        private List<List<Vector3>> _confrontationBaseFormations = new List<List<Vector3>>();
        /// <summary>对决组 Derived 侧队形（烘焙自 FsBattleLocationUnity，以 0,0,0 为中心配置，紫色）。
        /// 嵌套列表按单位个数选队形：[0]=1 个、[1]=2 个、[2]=3 个。</summary>
        private List<List<Vector3>> _confrontationDerivedFormations = new List<List<Vector3>>();

        public IReadOnlyList<IReadOnlyList<Vector3>> ConfrontationBaseFormations => _confrontationBaseFormations;
        public IReadOnlyList<IReadOnlyList<Vector3>> ConfrontationDerivedFormations => _confrontationDerivedFormations;

        public FsAnglePoint GetItemDropPoint(int index)
        {
            if (_itemDropPoints.Count == 0)
            {
                var ev = GetEventObjPoint();
                return ev ?? new FsAnglePoint(Vector3.zero, Vector3.zero);
            }
            index = ((index % _itemDropPoints.Count) + _itemDropPoints.Count) % _itemDropPoints.Count;
            return _itemDropPoints[index];
        }


        [Obsolete("请使用InitTeamIndexPoints(List<BattleRowData> battleRowData)")]
        private void InitTeamIndexPoints()
        {
            Vector3 team1Euler = new Vector3(0, 90, 0);
            Vector3 team2Euler = new Vector3(0, -90, 0);
            //两边都是9个格子可放置初始单位
            // for (int i = -1; i <= 1; i++)
            // {
            //     for (int j = -1; j <= 1; j++)
            //     {
            //         index++;
            //         //都保证index369是前排 147是后排
                    
            //         Vector3 local1Pos = new Vector3(j * 1, 0, i * 1);
            //         Vector3 world1Pos = local1Pos + Vector3.left * 2;
            //         RecordTeamIndexPoint(FsBattleLogic.PlayerTeam,index,world1Pos,team1Euler);
                    
            //         Vector3 local2Pos = new Vector3(-j * 1, 0, i * 1);
            //         Vector3 world2Pos = local2Pos + Vector3.right * 2;
            //         RecordTeamIndexPoint(FsBattleLogic.EnemyTeam,index,world2Pos,team2Euler);
            //     }
            // }
        }

        #endregion
        
        public FsBattleDataService()
        {
            Init();
        }

        private void Init()
        {
        }
        public void InitTeamIndexPoints( FsBattleLogic battle, BattleLayoutData battleFieldData , FsBattleStartData startData  )
        {
            Vector3 playerEuler = P10BattleSetting.PlayerEular;
            Vector3 enermyEuler = P10BattleSetting.EnermyEular;

            var unitData = startData.PlayerTeamUnits;
            List<BattlePositionRow> rowPositions = new List<BattlePositionRow>(){
                BattlePositionRow.Front,
                BattlePositionRow.Mid,
                BattlePositionRow.Back,
                BattlePositionRow.Append,
            };
            Dictionary<BattlePositionRow, int> unitCountInRow = new Dictionary<BattlePositionRow, int>();

            // calculate how many unit in each row
            foreach ( var rowPosition in rowPositions )
            {
                int count = 0;
                foreach ( var unit in unitData )
                {
                    if ( unit.positionID.Row == rowPosition )
                    {
                        count++;
                    }
                }
                unitCountInRow.Add(rowPosition, count);
            }

            // 先初始化玩家的位置
            foreach ( var row in battleFieldData.battleLayoutRowData )
            {
                var rowPosition = row.RowPosition;
                // TODO : 目前固定enermy每排最多3个，之后根据具体场景来调整
                var count = row.UnitCount;
                if ( row.Team == BattleUnitTeam.Player )
                {
                    count = unitCountInRow[rowPosition];
                }
                // count = Mathf.Max(1, count);
                // 现在不根据人数缩小配置了，直接用最大人数
                count = P10BattleSetting.UnitPerColumn;

                for ( int i = 1; i <= count; ++i )
                {
                    var locPos = row.GetWorldPositionByIndex(i, count);
                    var positionID = new BattlePositionID(rowPosition, i);
                    RecordTeamIndexPoint(row.Team, positionID, locPos, row.Team == BattleUnitTeam.Player ? playerEuler : enermyEuler);
                }
            }

            // 初始化物品位置
            {
                int itemCount = P10BattleSetting.MaxItemCount; // 20
                foreach ( var row in battleFieldData.battleLayoutRowData )
                {
                    if ( row.Team == BattleUnitTeam.Enermy )
                    {
                        for ( int i = 1; i <= itemCount; ++i )
                        {
                            var pos = row.GetRandPositionByIndex(i);
                            var eular = enermyEuler;
                            var rowPosition = row.RowPosition;
                            var positionID = new BattlePositionID(rowPosition, i);
                            RecordItemIndexPoint(positionID, pos, eular);
                        }
                    }
                }
            }

            // 初始化策划配置的物品掉落点（Transform 引用，烘焙自 FsBattleLocationUnity）
            _itemDropPoints.Clear();
            if (battleFieldData.ItemDropPoints != null)
            {
                foreach (var dp in battleFieldData.ItemDropPoints)
                {
                    if (dp != null) _itemDropPoints.Add(dp);
                }
            }

            // 初始化对决组队形（Base 品红 / Derived 紫，相对 0,0,0 中心配置；按单位个数选队形）
            _confrontationBaseFormations.Clear();
            _confrontationDerivedFormations.Clear();
            if (battleFieldData.ConfrontationBaseFormations != null)
            {
                foreach (var formation in battleFieldData.ConfrontationBaseFormations)
                {
                    if (formation == null || formation.Count == 0) continue;
                    _confrontationBaseFormations.Add(new List<Vector3>(formation));
                }
            }
            if (battleFieldData.ConfrontationDerivedFormations != null)
            {
                foreach (var formation in battleFieldData.ConfrontationDerivedFormations)
                {
                    if (formation == null || formation.Count == 0) continue;
                    _confrontationDerivedFormations.Add(new List<Vector3>(formation));
                }
            }

            // 初始化事件对象位置
            {
                if ( battleFieldData.EventObjPoint != null )
                {
                    // 使用 BattleLocation 中配置的 EventObj Location（记录在 GetEventObjPoint 读取的 Front_1 键上）
                    RecordEventObjIndexPoint(
                        new BattlePositionID(BattlePositionRow.Front, 1),
                        battleFieldData.EventObjPoint.Position,
                        enermyEuler,
                        true);
                }
                else
                {
                    // 兼容：未配置 EventObj Location 时回退到敌方各排中心
                    foreach ( var row in battleFieldData.battleLayoutRowData )
                    {
                        if ( row.Team == BattleUnitTeam.Enermy )
                        {
                            var pos = row.GetCenterPosition();
                            var eular = enermyEuler;
                            var rowPosition = row.RowPosition;
                            var positionID = new BattlePositionID(rowPosition, 1);
                            RecordEventObjIndexPoint(positionID, pos, eular);
                        }
                    }
                }
            }

        }


        #region 手工代码测试

        // private AttackData[] TestAttack = new[]
        // {
        //     new AttackData()
        //     {
        //         Anim = AnimationConstant.Attack,
        //         AnimSuffix = null,
        //         AnimTime = 1f,
        //         NoFade = false,
        //         HitDatas = new[]
        //         {
        //             new AttackHitData()
        //             {
        //                 HitTime = 0.1f,
        //                 AttackFireOffset = Vector3.up,
        //                 AttackFlyArc = 0.5f,
        //                 AttackFlySideSpin = 0,
        //                 AttackFlySpeed = 10,
        //                 AttackModel = "test_missile",
        //                 AttackModelScale = 1f,
        //                 DamagePct = 1f,
        //                 DamageRange = 0f,
        //                 IsMelee = false,
        //                 LockTarget = true,
        //                 HitFx = null,
        //             }
        //         },
        //     }
        // };
        
        // private AttackData[] IdolAttack = new[]
        // {
        //     new AttackData()
        //     {
        //         Anim = AnimationConstant.Attack,
        //         AnimSuffix = null,
        //         AnimTime = 1.8f,
        //         NoFade = false,
        //         HitDatas = new[]
        //         {
        //             new AttackHitData()
        //             {
        //                 HitTime = 0.7f,
        //                 AttackFireOffset = Vector3.up,
        //                 AttackFlyArc = 0.1f,
        //                 AttackFlySideSpin = 0,
        //                 AttackFlySpeed = 10,
        //                 AttackModel = "fx_idol_music_missile",
        //                 AttackModelScale = 1f,
        //                 DamagePct = 1f,
        //                 DamageRange = 0f,
        //                 IsMelee = false,
        //                 LockTarget = true,
        //                 HitFx = null,
        //             }
        //         },
        //     }
        // };
        
        /**手写一些单位 技能 数据注册 用于测试*/
        // private void ManualDataInit()
        // {
        //     ManualUnitTypeDataInit();
        //     RecordSkillData(TestSkill.TestData());
        //     RecordSkillData(AttackBashSkill.TestData());
        //     RecordBuffData(Buff_Stun.CommonData());
        //     RecordAttackData(new UnitAttackData(){Id = "test_attack",AttackDatas = TestAttack});
        //     RecordAttackData(new UnitAttackData(){Id = "idol_attack",AttackDatas = IdolAttack});
        //     //注册模板ID-模板类
        //     RecordFactoryType("test1",typeof(TestSkill));
        //     RecordFactoryType("attack_bash",typeof(AttackBashSkill));
        //     RecordFactoryType(Buff_Stun.TemplateId,typeof(Buff_Stun));
        // }
        

        // private static FsUnitPropertyData TrainingData = new ()
        // {
        //     HpMax = 10000,
        //     MpMax = 1000,
        //     Attack = 1,
        //     CriticalPct = 150,
        //     CriticalBonus = 1500,
        //     CriticalPctDef = 0,
        //     Accurate = 0,
        //     Dodge = 0,
        //     AttackRange = 10,
        //     AttackInterval = 2f,
        //     Defend = 0,
        //     MoveSpeed = 5,
        // };

        
        // private static FsUnitPropertyData TesterData = new ()
        // {
        //     HpMax = 100,
        //     MpMax = 1000,
        //     Attack = 1,
        //     CriticalPct = 150,
        //     CriticalBonus = 1500,
        //     CriticalPctDef = 0,
        //     Accurate = 0,
        //     Dodge = 0,
        //     AttackRange = 10,
        //     AttackInterval = 2f,
        //     Defend = 0,
        //     MoveSpeed = 5,
        // };

        
        // private void ManualUnitTypeDataInit()
        // {
        //     FsUnitTypeData idol = new FsUnitTypeData();
        //     idol.Id = "_idol";
        //     idol.Model = "Idol";
        //     // idol.AttackDataId = "idol_attack";
        //     idol.InitSkills = new[] {"test1","attack_bash"};
        //     idol.PropertyData = TesterData;
        //     this.RecordUnitTypeData(idol);
            
            
        //     FsUnitTypeData training = new FsUnitTypeData();
        //     training.Id = "_training";
        //     training.Model = "Bear";
        //     // training.AttackDataId = "";
        //     training.InitSkills = new string[]{"Test1000"};
        //     training.PropertyData = TrainingData;
        //     this.RecordUnitTypeData(training);
        // }

        #endregion
        
        
    }
}