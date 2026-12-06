using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Hotfix
{
    //战斗相关配置
    public class DataCfgBattle
    {
        private Dictionary<long, DRMapLevel> _mapLevels = new Dictionary<long, DRMapLevel>();
        private Dictionary<long, DRBigMapLevel> _bigMapLevels = new Dictionary<long, DRBigMapLevel>();
        private Dictionary<long, long> _stageBigMapID = new Dictionary<long, long>();
        //key:stage value:key:Wellen value:DRMapLevels
        private Dictionary<long, List<DRMapLevel>> _stageLevels = new Dictionary<long, List<DRMapLevel>>();
        private Dictionary<long, DRLevelMonster> _levelMonsters = new Dictionary<long, DRLevelMonster>();
        //事件相关表
        private Dictionary<long, DREventCollision> _dataEventCollision = new Dictionary<long, DREventCollision>();
        //事件技能组表
        private Dictionary<long, DRSkillGroup> _dataSkillGroup = new Dictionary<long, DRSkillGroup>();
        //事件组表
        private Dictionary<long, DREventGroup> _dataEventGroup = new Dictionary<long, DREventGroup>();
        //宝箱组表
        private Dictionary<long, DRBoxGroup> _dataBoxGroup = new Dictionary<long, DRBoxGroup>();
        private Dictionary<long, DRBoxEvent> _dataBoxEvent = new Dictionary<long, DRBoxEvent>();
        //属性组表
        private Dictionary<long, DRAttrGroup> _dataAttrGroup = new Dictionary<long, DRAttrGroup>();
        //怪物属性组表
        private Dictionary<long, DRMonsterAttrGroup> _dataMonsterAttrGroup = new Dictionary<long, DRMonsterAttrGroup>();
        //新的战斗组表
        private Dictionary<long, DRBattleGroup> _dataBattleGroup = new Dictionary<long, DRBattleGroup>();
        private Dictionary<long, DRBattleEvent> _dataBattleEvent = new Dictionary<long, DRBattleEvent>();
        //老虎机资源组表
        private Dictionary<long, DRTigerResGroup> _dataTigerResGroup = new Dictionary<long, DRTigerResGroup>();
        //伤害组表
        private Dictionary<long, DRDamageGroup> _dataDamageGroup = new Dictionary<long, DRDamageGroup>();

        //P10战斗事件选择表
        private Dictionary<long, DRP10BattleEvent> _dataP10BattleEvent = new();
        // //P10战斗事件战斗子表
        // private Dictionary<long, DRP10BattleEvent_Fight> _dataP10BattleEvent_Fight = new();

        private Dictionary<string,string> _dataBattleSetting = new Dictionary<string,string>();

        public BattleText BattleText = new BattleText();

        public void Init()
        {
            _dataEventCollision.Clear();
            var dataTable = GameEntry.DataTable.GetDataTable<DREventCollision>();
            var rows = dataTable.GetAllDataRows();
            foreach (var row in rows)
            {
                _dataEventCollision.Add(row.Id, row);
            }

            _dataSkillGroup.Clear();
            var dataTableSkillGroup = GameEntry.DataTable.GetDataTable<DRSkillGroup>();
            var rowsSkillGroup = dataTableSkillGroup.GetAllDataRows();
            foreach (var row in rowsSkillGroup)
            {
                _dataSkillGroup.Add(row.Id, row);
            }

            _dataEventGroup.Clear();
            var dataTableEventGroup = GameEntry.DataTable.GetDataTable<DREventGroup>();
            var rowsEventGroup = dataTableEventGroup.GetAllDataRows();
            foreach (var row in rowsEventGroup)
            {
                _dataEventGroup.Add(row.Id, row);
            }

            _levelMonsters.Clear();
            var levelMonsterTable = GameEntry.DataTable.GetDataTable<DRLevelMonster>();
            var levelMonsterRows = levelMonsterTable.GetAllDataRows();
            foreach (var row in levelMonsterRows)
            {
                _levelMonsters.Add(row.Id, row);
            }
            _mapLevels.Clear();
            _stageLevels.Clear();
            var mapLevelTable = GameEntry.DataTable.GetDataTable<DRMapLevel>();
            var mapLevelRows = mapLevelTable.GetAllDataRows();
            foreach (var row in mapLevelRows)
            {
                _mapLevels.Add(row.Id, row);
            }
            _bigMapLevels.Clear();
            var bigMapLevelTable = GameEntry.DataTable.GetDataTable<DRBigMapLevel>();
            var bigMapLevelRows = bigMapLevelTable.GetAllDataRows();
            foreach (var row in bigMapLevelRows)
            {
                _bigMapLevels.Add(row.Id, row);
            }

            _stageBigMapID.Clear();
            foreach (var row in bigMapLevelRows)
            {
                _stageBigMapID.Add(row.Stage, row.Id);
            }

            _dataBoxGroup.Clear();
            var boxGroupTable = GameEntry.DataTable.GetDataTable<DRBoxGroup>();
            var boxGroupRows = boxGroupTable.GetAllDataRows();
            foreach (var row in boxGroupRows)
            {
                _dataBoxGroup.Add(row.Id, row);
            }
            _dataBoxEvent.Clear();
            var boxEventTable = GameEntry.DataTable.GetDataTable<DRBoxEvent>();
            var boxEventRows = boxEventTable.GetAllDataRows();
            foreach (var row in boxEventRows)
            {
                _dataBoxEvent.Add(row.Id, row);
            }
            _dataAttrGroup.Clear();
            var attrGroupTable = GameEntry.DataTable.GetDataTable<DRAttrGroup>();
            var attrGroupRows = attrGroupTable.GetAllDataRows();
            foreach (var row in attrGroupRows)
            {
                _dataAttrGroup.Add(row.Id, row);
            }
            _dataMonsterAttrGroup.Clear();
            var monsterAttrGroupTable = GameEntry.DataTable.GetDataTable<DRMonsterAttrGroup>();
            var monsterAttrGroupRows = monsterAttrGroupTable.GetAllDataRows();
            foreach (var row in monsterAttrGroupRows)
            {
                _dataMonsterAttrGroup.Add(row.Id, row);
            }
            _dataBattleGroup.Clear();
            var battleGroupTable = GameEntry.DataTable.GetDataTable<DRBattleGroup>();
            var battleGroupRows = battleGroupTable.GetAllDataRows();
            foreach (var row in battleGroupRows)
            {
                _dataBattleGroup.Add(row.Id, row);
            }
            _dataBattleEvent.Clear();
            var battleEventTable = GameEntry.DataTable.GetDataTable<DRBattleEvent>();
            var battleEventRows = battleEventTable.GetAllDataRows();
            foreach (var row in battleEventRows)
            {
                _dataBattleEvent.Add(row.Id, row);
            }
            _dataTigerResGroup.Clear();
            var tigerResGroupTable = GameEntry.DataTable.GetDataTable<DRTigerResGroup>();
            var tigerResGroupRows = tigerResGroupTable.GetAllDataRows();
            foreach (var row in tigerResGroupRows)
            {
                _dataTigerResGroup.Add(row.Id, row);
            }
            _dataDamageGroup.Clear();
            var damageGroupTable = GameEntry.DataTable.GetDataTable<DRDamageGroup>();
            var damageGroupRows = damageGroupTable.GetAllDataRows();
            foreach (var row in damageGroupRows)
            {
                _dataDamageGroup.Add(row.Id, row);
            }

            _dataP10BattleEvent.Clear();
            var p10BattleEventTable = GameEntry.DataTable.GetDataTable<DRP10BattleEvent>();
            var p10BattleEventRows = p10BattleEventTable.GetAllDataRows();
            foreach (var row in p10BattleEventRows)
            {
                _dataP10BattleEvent.Add(row.Id, row);
            }

            // _dataP10BattleEvent_Fight.Clear();
            // var p10BattleEventFightTable = GameEntry.DataTable.GetDataTable<DRP10BattleEvent_Fight>();
            // var p10BattleEventFightRows = p10BattleEventFightTable.GetAllDataRows();
            // foreach (var row in p10BattleEventFightRows)
            // {
            //     _dataP10BattleEvent_Fight.Add(row.Id, row);
            // }

            _dataBattleSetting.Clear();
            var battleSettingTable = GameEntry.DataTable.GetDataTable<DRP10BattleSetting>();
            var battleSettingRows = battleSettingTable.GetAllDataRows();
            foreach (var row in battleSettingRows)
            {
                _dataBattleSetting.Add(row.Key, row.Value);
            }

            // 战斗文本
            var battleTextTable = GameEntry.DataTable.GetDataTable<DRP10BattleText>();
            var battleTextRows = battleTextTable.GetAllDataRows();
            BattleText.UpdateText(battleTextRows);
        }

        

        /// <summary>
        /// 读取 P10BattleSetting.xlsx（Key → Value）里的常量，供**局外**（UI / 面板 / 显示基线）使用。
        /// 战斗内的权威值仍是 `P10BattleSetting.cs`（P10DataService 在开局时装载）；这里只做局外读取与兜底。
        /// </summary>
        public int GetBattleSettingInt(string key, int fallback)
        {
            if (!string.IsNullOrEmpty(key) && _dataBattleSetting.TryGetValue(key, out var value) && int.TryParse(value, out var parsed))
                return parsed;
            return fallback;
        }

        #region 战斗主表

        /// <summary>
        /// 获取事件组 ID 列表（从 string 解析，用 | 分隔的多个 ID）
        /// </summary>
        public List<int> GetEventGroupId(long mapID)
        {
            var data = GetMapLevel(mapID);
            var result = new List<int>();
            if (!string.IsNullOrEmpty(data.EventGroupId))
            {
                var idArray = data.EventGroupId.Split('|');
                foreach (var idStr in idArray)
                {
                    if (int.TryParse(idStr.Trim(), out int id))
                    {
                        result.Add(id);
                    }
                }
            }
            return result;
        }

        public MapLevelBattleType GetBattleType( MapLevelID mapID )
        {
            var data = GetMapLevel(mapID);
            return (MapLevelBattleType)data.BattleType;

        }

        // 【已删除】GetExpId(MapLevelID) / GetExpIdByStage(int)：均读废弃列 MapLevel.ExpId。
        // stage 级经验回退改由 AfterFightService_Default 取末波 Fight 行的 ExpId（StageFightResolver）。

        public List<int>  GetEventGroupId( MapLevelID mapLevelID )
        {
            return GetEventGroupId(mapLevelID.Value);
        }


        public DRMapLevel GetMapLevel(long mapID)
        {
            if (_mapLevels.TryGetValue(mapID, out var data))
                return data;
            UnityEngine.Debug.LogError($"find not Map Level ID :{mapID} In Data Table");
            return null;
        }

        /// <summary>
        /// 按 MapLevel Id 查行；查不到返回 false，不打印错误（用于策划手填/动态插波的容错路径）。
        /// </summary>
        public bool TryGetMapLevel(long mapID, out DRMapLevel data)
        {
            return _mapLevels.TryGetValue(mapID, out data);
        }
        public DRMapLevel GetMapLevel(MapLevelID id)
        {
            return GetMapLevel(id.Value);
        }
        public DRMapLevel GetFirstMapLevelByStage( int StageId )
        {
            var Levels = GetMapLevelWellenList(StageId);
            if ( Levels.Count == 0 )
            {
                UnityEngine.Debug.LogError($"find not Stage Level ID :{StageId} In Data Table");
                return null;
            }

            int minLevelIndex = 0;
            for( int i = 0 ; i < Levels.Count; ++ i )
            {
                if ( Levels[i].Id < Levels[minLevelIndex].Id)
                {
                    minLevelIndex = i;
                }
            }
            return Levels[minLevelIndex];
        }

        public DRBigMapLevel GetBigMapLevel(long bigMapID)
        {
            if (_bigMapLevels.TryGetValue(bigMapID, out var data))
                return data;
            throw new Exception($"find not Big Map Level ID :{bigMapID} In Data Table");
        }
        public DRBigMapLevel GetBigMapLevel(BigMapLevelID id)
        {
            return GetBigMapLevel(id.Value);
        }
        public DRBigMapLevel GetBigMapLevelByStage( int stage )
        {
            if ( _stageBigMapID.TryGetValue(stage,out var bigMapID))
            {
                return GetBigMapLevel(bigMapID);
            }
            throw new Exception($"find not Map Level Stage :{stage} In Stage List ");

        }

        /// <summary>按 Stage 查 BigMapLevel，查不到返回 false（展示层用，不抛异常）。</summary>
        public bool TryGetBigMapLevelByStage(int stage, out DRBigMapLevel row)
        {
            row = null;
            return _stageBigMapID.TryGetValue(stage, out var bigMapID)
                && _bigMapLevels.TryGetValue(bigMapID, out row);
        }

        /// <summary>关卡推荐战力：取 BigMapLevel.CombatPower；查不到给 0（0=不显示）。</summary>
        public int GetRecommendedCombatPower(int stage)
        {
            return TryGetBigMapLevelByStage(stage, out var row) ? row.CombatPower : 0;
        }

        public List<DRMapLevel> GetMapLevelWellenList( BattleStageID stage )
        {
            return GetMapLevelWellenList( stage.Value );
        }

        //获得波次列表
        public List<DRMapLevel> GetMapLevelWellenList(int stage)
        {
            if (!_stageLevels.TryGetValue(stage, out var dataList))
            {
                dataList = new List<DRMapLevel>();
                foreach (var item in _mapLevels.Values)
                {
                    if (item.Stage == stage)
                    {
                        dataList.Add(item);
                    }
                }
                _stageLevels.Add(stage, dataList);
            }
            return dataList;
        }

        public string GetSceneName( BattleStageID stage  )
        {
            var mapLevel = GetMapLevelWellenList( stage );
            if (mapLevel.Count > 0)
            {
                return mapLevel[0].SceneName;
            }
            throw new Exception($"find not Map Level Stage :{stage} In Stage List ");
        }

        // 【已删除】以下访问器均读取 MapLevel 的废弃列（MonsterGroupId / Rewards / BossRewards /
        // ExpId / MiningReward / MiningCritReward），随删列一并移除：
        //   GetMonsterGroupId(int)            —— 无调用者
        //   GetRewards(long)                  —— 唯一调用者 AfterBattleDrop 已改为只读 P10BattleEventFight
        //   GetBossRewards(long)              —— 同上
        //   GetExpId(MapLevelID)              —— 无调用者（GetExpIdByStage 也已移除）
        //   GetExpIdByStage(int)              —— AfterFightService_Default 改为取末波 Fight 行的 ExpId
        //   GetMapLevelMiningRewardGroupId()  —— 挖矿改为读 Mining 表 + P10Ext 默认组（1001/1002）
        // 替代入口：StageFightResolver（Assets/Scripts/BattleEvent/StageFightResolver.cs）
        // 详见 Docs/leveldesign/MapLevel删列改造清单.md

        #endregion

        #region 事件组

        public DREventGroup GetEventGroup(int id)
        {
            if (_dataEventGroup.TryGetValue(id, out var data))
                return data;
            throw new Exception($"find not id:{id}");
        }
        public List<BattleEventItem> GetEventItems(int eventGroupId)
        {
            var eventGroup = GetEventGroup(eventGroupId);
            var eventItems = new List<BattleEventItem>();
            var eventParamsList = eventGroup.EventCollisionIds.Split('|');
            foreach (var eventParams in eventParamsList)
            {
                var tmp = eventParams.Split('#');
                var eventItem = new BattleEventItem();
                eventItem.Id = int.Parse(tmp[0]);
                eventItem.Weight = int.Parse(tmp[1]);
                eventItems.Add(eventItem);
            }
            return eventItems;
        }

        #endregion

        #region 怪物表

        public const int FightMonsterLevelMin = 1;
        public const int FightMonsterLevelMax = 80;

        public static int ClampFightMonsterLevel(int level)
        {
            return Mathf.Clamp(level, FightMonsterLevelMin, FightMonsterLevelMax);
        }

        public static int ScaleFightLife(int value, float coefficient)
        {
            return ScaleFightAttribute(value, coefficient, 1);
        }

        public static int ScaleFightAttack(int value, float coefficient)
        {
            return ScaleFightAttribute(value, coefficient, 0);
        }

        private static int ScaleFightAttribute(int value, float coefficient, int minimum)
        {
            if (!(coefficient > 0f) || Mathf.Approximately(coefficient, 1f))
                return value;

            return Mathf.Max(minimum, Mathf.RoundToInt(value * coefficient));
        }

        public DRLevelMonster GetLevelMonster(int monsterGroupId)
        {
            if (_levelMonsters.TryGetValue(monsterGroupId, out var data))
                return data;
            throw new Exception($"find not monsterGroupId:{monsterGroupId}");
        }

        public List<Params> GetLevelMonsters(int monsterGroupId)
        {
            var data = GetLevelMonster(monsterGroupId);
            return data.Monster.GetParamsList();
        }

        /// <summary>
        /// 非抛异常的怪物组查表。查不到返回 false（不抛异常）。
        /// 与 <see cref="GetLevelMonster"/> 的区别仅在于失败语义：局外预览/UI 不允许因为一条脏配置整段中断。
        /// </summary>
        public bool TryGetLevelMonster(int monsterGroupId, out DRLevelMonster row)
        {
            row = null;
            if (monsterGroupId <= 0)
                return false;

            return _levelMonsters.TryGetValue(monsterGroupId, out row) && row != null;
        }

        /// <summary>
        /// 非抛异常的怪物组 → 怪物列表。查不到返回 false（<paramref name="monsters"/> 为 null）。
        /// </summary>
        public bool TryGetLevelMonsters(int monsterGroupId, out List<Params> monsters)
        {
            monsters = null;
            if (!TryGetLevelMonster(monsterGroupId, out var row))
                return false;

            monsters = row.Monster.GetParamsList();
            return monsters != null && monsters.Count > 0;
        }

        #endregion

        #region 事件明细表

        public DREventCollision GetEventCollision(int id)
        {
            if (_dataEventCollision.TryGetValue(id, out var data))
                return data;
            throw new Exception($"find not Event Collision id:{id}");
        }


        //获取事件类型
        public int GetMechanismType(int id)
        {
            var data = GetEventCollision(id);
            return data.MechanismType;
        }
        public string GetDropId(int id)
        {
            var data = GetEventCollision(id);
            return data.Drop;
        }
        public string GetSkillGroupId(int id)
        {
            var data = GetEventCollision(id);
            return data.SkillGroup;
        }
        public string GetBoxGroupId(int id)
        {
            var data = GetEventCollision(id);
            return data.BoxGroup;
        }
        public string GetAttrGroupId(int id)
        {
            var data = GetEventCollision(id);
            return data.AttrGroup;
        }
        public string GetMonsterAttrGroupId(int id)
        {
            var data = GetEventCollision(id);
            return data.MonsterAttrGroup;
        }
        public string GetBattleGroupId(int id)
        {
            var data = GetEventCollision(id);
            return data.NewBattleGroup;
        }
        public string GetTigerResGroupId(int id)
        {
            var data = GetEventCollision(id);
            return data.TigerResGroup;
        }
        public string GetDamageGroupId(int id)
        {
            var data = GetEventCollision(id);
            return data.DamageGroup;
        }
        #endregion

        #region 关卡事件技能组

        public DRSkillGroup GetSkillGroup(int id)
        {
            if (_dataSkillGroup.TryGetValue(id, out var data))
                return data;
            throw new Exception($"find not id:{id}");
        }
        public List<BattleSkillItem> GetSkillGroupItems(int skillGroupId)
        {
            var skillGroup = GetSkillGroup(skillGroupId);
            var skillItems = new List<BattleSkillItem>();
            var skillParamsList = skillGroup.Group.Split('|');
            foreach (var skillParams in skillParamsList)
            {
                var tmp = skillParams.Split('#');
                var skillItem = new BattleSkillItem();
                skillItem.Id = int.Parse(tmp[0]);
                skillItem.Weight = int.Parse(tmp[1]);
                skillItems.Add(skillItem);
            }
            return skillItems;
        }

        public List<BattleSkillSelectionLevelItem> GetSkillSelectionLevelItems(int skillGroupId)
        {
            var skillGroup = GetSkillGroup(skillGroupId);
            var skillParamsList = skillGroup.Group.Split('|');
            var skillSelectionItems = new List<BattleSkillSelectionLevelItem>();
            foreach (var skillParams in skillParamsList)
            {
                var skillSelectionItem = new BattleSkillSelectionLevelItem();
                skillSelectionItem.Id = int.Parse(skillParams.Split('#')[0]);
                skillSelectionItem.Level = int.Parse(skillParams.Split('#')[0]);
                skillSelectionItem.Weight = int.Parse(skillParams.Split('#')[1]);
                skillSelectionItems.Add(skillSelectionItem);
            }
            return skillSelectionItems;
        }


        public int GetSkillSelectionCount()
        {
            return 3;
        }
        public int GetSkillSelectionCount(int skillGroupId)
        {
            return 3;
        }

        
        public List<BattleSkillSelectionLevelItem> GetBuffSelectionLevelItems(int skillGroupId)
        {
            var buffGroup = GetAttrGroup(skillGroupId);
            var buffParamsList = buffGroup.Group.Split('|');
            var buffSelectionItems = new List<BattleSkillSelectionLevelItem>();
            foreach (var buffParams in buffParamsList)
            {
                var buffSelectionItem = new BattleSkillSelectionLevelItem();
                buffSelectionItem.Id = int.Parse(buffParams.Split('#')[0]);
                buffSelectionItem.Level = int.Parse(buffParams.Split('#')[0]);
                buffSelectionItem.Weight = int.Parse(buffParams.Split('#')[1]);
                buffSelectionItems.Add(buffSelectionItem);
            }
            return buffSelectionItems;
        }

        public int GetBuffSelectionCount(int skillGroupId)
        {
            return 3;
        }
        #endregion

        #region 宝箱事件组

        public DRBoxGroup GetBoxGroup(int id)
        {
            if (_dataBoxGroup.TryGetValue(id, out var data))
                return data;
            throw new Exception($"find not id:{id}");
        }
        public List<BattleChestItem> GetBoxItems(int boxGroupId)
        {
            var boxGroup = GetBoxGroup(boxGroupId);
            var boxItems = new List<BattleChestItem>();
            var boxParamsList = boxGroup.Group.Split('|');
            foreach (var boxParams in boxParamsList)
            {
                var tmp = boxParams.Split('#');
                var boxItem = new BattleChestItem();
                boxItem.Id = int.Parse(tmp[0]);
                boxItem.Weight = int.Parse(tmp[1]);
                boxItems.Add(boxItem);
            }
            return boxItems;
        }
        public DRBoxEvent GetBoxEvent(int boxId)
        {
            if (_dataBoxEvent.TryGetValue(boxId, out var data))
                return data;
            throw new Exception($"find not id:{boxId}");
        }
        public int GetBoxType(int boxId)
        {
            var data = GetBoxEvent(boxId);
            return data.BoxType;
        }
        public int GetBoxLevel(int boxId)
        {
            var data = GetBoxEvent(boxId);
            return data.BoxLevel;
        }
        public List<Params> GetBoxRewards(int boxId)
        {
            var data = GetBoxEvent(boxId);
            return data.BoxRewards.GetParamsList();
        }
        
        public List<Params> GetBoxMonster( int boxId )
        {
            var data = GetBoxEvent(boxId);
            var monsterGroupId = data.MonsterGroupId;

            if ( string.IsNullOrEmpty(monsterGroupId))
                return new List<Params>();
            else
                return GetLevelMonsters( int.Parse(monsterGroupId));
        }
        #endregion

        #region 属性组表
        public DRAttrGroup GetAttrGroup(int id)
        {
            if (_dataAttrGroup.TryGetValue(id, out var data))
                return data;
            throw new Exception($"find not id:{id}");
        }
        public List<BattleAttrItem> GetAttrItems(int attrGroupId)
        {
            var attrGroup = GetAttrGroup(attrGroupId);
            var attrItems = new List<BattleAttrItem>();
            var attrParamsList = attrGroup.Group.Split('|');
            foreach (var attrParams in attrParamsList)
            {
                var tmp = attrParams.Split('#');
                var attrItem = new BattleAttrItem();
                attrItem.Id = int.Parse(tmp[0]);
                attrItem.NumValue = int.Parse(tmp[1]);
                attrItem.Weight = int.Parse(tmp[3]);
                attrItem.PerValue = int.Parse(tmp[2]);
                attrItems.Add(attrItem);
            }
            return attrItems;
        }
        public int GetAttrCount(int attrGroupId)
        {
            return 3;
        }
        #endregion

        #region 怪物属性组表

        public DRMonsterAttrGroup GetMonsterAttrGroup(int id)
        {
            if (_dataMonsterAttrGroup.TryGetValue(id, out var data))
                return data;
            throw new Exception($"find not id:{id}");
        }
        public List<BattleAttrItem> GetMonsterAttrItems(int attrGroupId)
        {
            var attrGroup = GetMonsterAttrGroup(attrGroupId);
            var attrItems = new List<BattleAttrItem>();
            var attrParamsList = attrGroup.Group.Split('|');
            foreach (var attrParams in attrParamsList)
            {
                var tmp = attrParams.Split('#');
                var attrItem = new BattleAttrItem();
                attrItem.Id = int.Parse(tmp[0]);
                attrItem.NumValue = int.Parse(tmp[1]);
                attrItem.PerValue= int.Parse(tmp[2]);
                attrItem.Weight = int.Parse(tmp[3]);
                attrItems.Add(attrItem);
            }
            return attrItems;
        }
        public int GetMonsterAttrCount(int attrGroupId)
        {
            var attrGroup = GetMonsterAttrGroup(attrGroupId);
            return attrGroup.Count;
        }
        #endregion

        #region 新的战斗组表

        // public DRBattleGroup GetBattleGroup(int id)
        // {
        //     if (_dataBattleGroup.TryGetValue(id, out var data))
        //         return data;
        //     throw new Exception($"find not id:{id}");
        // }
        // public List<BattleEventItem> GetBattleEventItems(int battleGroupId)
        // {
        //     var battleGroup = GetBattleGroup(battleGroupId);
        //     var battleEventItems = new List<BattleEventItem>();
        //     var battleEventParamsList = battleGroup.Group.Split('|');
        //     foreach (var battleEventParams in battleEventParamsList)
        //     {
        //         var tmp = battleEventParams.Split('#');
        //         var battleEventItem = new BattleEventItem();
        //         battleEventItem.Id = int.Parse(tmp[0]);
        //         battleEventItem.Weight = int.Parse(tmp[1]);
        //         battleEventItems.Add(battleEventItem);
        //     }
        //     return battleEventItems;
        // }
        // public DRBattleEvent GetBattleEvent(int battleEventId)
        // {
        //     if (_dataBattleEvent.TryGetValue(battleEventId, out var data))
        //         return data;
        //     throw new Exception($"find not id:{battleEventId}");
        // }
        // public bool IsBattleEventHasMonster(int battleEventId)
        // {
        //     var battleEvent = GetBattleEvent(battleEventId);
        //     return !string.IsNullOrEmpty(battleEvent.MonsterTeams);
        // }
        // public List<Params> GetBattleEventMonsters(int battleEventId)
        // {
        //     if(IsBattleEventHasMonster(battleEventId))
        //         return new List<Params>();
        //     var battleEvent = GetBattleEvent(battleEventId);
        //     return battleEvent.MonsterTeams.GetParamsList();
        // }
        // public List<Params> GetBattleEventRewards(int battleEventId)
        // {
        //     var battleEvent = GetBattleEvent(battleEventId);
        //     return battleEvent.Rewards.GetParamsList();
        // }
        #endregion

        #region 老虎机资源组表

        public DRTigerResGroup GetTigerResGroup(int id)
        {
            if (_dataTigerResGroup.TryGetValue(id, out var data))
                return data;
            throw new Exception($"find not id:{id}");
        }
        public int GetTigerResRepeatCount(int tigerResGroupId)
        {
            var tigerResGroup = GetTigerResGroup(tigerResGroupId);
            return tigerResGroup.RepeatCount;
        }
        public List<TigerResItem> GetTigerResItems(int tigerResGroupId)
        {
            var tigerResGroup = GetTigerResGroup(tigerResGroupId);
            var resItems = new List<TigerResItem>();
            var resParamsList = tigerResGroup.Group.Split('|');
            foreach (var resParams in resParamsList)
            {
                var tmp = resParams.Split('#');
                var resItem = new TigerResItem();
                resItem.Id = int.Parse(tmp[0]);
                resItem.Count = int.Parse(tmp[1]);
                resItem.Min = int.Parse(tmp[2]);
                resItem.Max = int.Parse(tmp[3]);
                resItem.Weight = int.Parse(tmp[4]);
                resItems.Add(resItem);
            }
            return resItems;
        }
        #endregion

        #region 伤害组表
        public DRDamageGroup GetDamageGroup(int id)
        {
            if (_dataDamageGroup.TryGetValue(id, out var data))
                return data;
            throw new Exception($"find not id:{id}");
        }
        public List<BattleAttrItem> GetDamageItems(int damageGroupId)
        {
            var damageGroup = GetDamageGroup(damageGroupId);
            var damageItems = new List<BattleAttrItem>();
            var damageParamsList = damageGroup.Group.Split('|');
            foreach (var damageParams in damageParamsList)
            {
                var tmp = damageParams.Split('#');
                var damageItem = new BattleAttrItem();
                damageItem.Id = int.Parse(tmp[0]);
                damageItem.NumValue= int.Parse(tmp[1]);
                damageItem.PerValue= int.Parse(tmp[2]);
                damageItem.Weight = int.Parse(tmp[3]);
                damageItems.Add(damageItem);
            }
            return damageItems;
        }
        #endregion


        /// <summary>
        /// 加载 P10 战斗事件子表并按 LayerId 分组缓存
        /// </summary>
        #region P10战斗事件选择表

        public DRP10BattleEvent GetP10BattleEvent(int id)
        {
            if (_dataP10BattleEvent.TryGetValue(id, out var data))
                return data;
            return null;
        }


        private class WeightedItem
        {
            public int Id;
            public int Weight;
        }

        public string GetP10BattleEventKey(P10BattleEventMechanismType mechanismType, BattleWaveEventID eventId)
        {
            switch (mechanismType)
            {
                case P10BattleEventMechanismType.Battle:
                    return GameEntry.DataTable.GetDataTable<DRP10BattleEventFight>().GetDataRow(eventId.Value)?.Key ?? "";
                case P10BattleEventMechanismType.Adventure:
                    return GameEntry.DataTable.GetDataTable<DRP10BattleEventAdventure>().GetDataRow(eventId.Value)?.Key ?? "";
                case P10BattleEventMechanismType.Stat:
                    return GameEntry.DataTable.GetDataTable<DRP10BattleEventStat>().GetDataRow(eventId.Value)?.Key ?? "";
                case P10BattleEventMechanismType.Loot:
                    return GameEntry.DataTable.GetDataTable<DRP10BattleEventLoot>().GetDataRow(eventId.Value)?.Key ?? "";
                case P10BattleEventMechanismType.Scout:
                    return GameEntry.DataTable.GetDataTable<DRP10BattleEventScout>().GetDataRow(eventId.Value)?.Key ?? "";
                case P10BattleEventMechanismType.Pact:
                    return GameEntry.DataTable.GetDataTable<DRP10BattleEventPact>().GetDataRow(eventId.Value)?.Key ?? "";
                case P10BattleEventMechanismType.None:
                    return "None";  // None 类型暂无独立配置表
                default:
                    return "";
            }
        }

        #endregion
    }

    public interface IWeightIdItem
    {
        int Id { get; set; }
        int Weight { get; set; }
    } 
    public class BattleEventItem: IWeightIdItem
    {
        public int Id { get; set; }//事件Id
        public int Weight { get; set; }
    }

    /// <summary>
    /// P10战斗事件机制类型
    /// </summary>
    public enum P10BattleEventMechanismType
    {
        None = 0,
        Battle = 1,        // DRP10BattleEvent_Fight
        Adventure = 2,     // DRP10BattleEvent_Adventure
        Stat = 3,          // DRP10BattleEvent_Stat
        Loot = 4,          // DRP10BattleEvent_Loot
        Scout = 5,         // DRP10BattleEvent_Scout
        Pact = 6,          // DRP10BattleEvent_Pact
        Mining = 7,        // DRP10BattleEvent_Mining
        Combo = 8,         // DRP10BattleEvent_Combo（二选一融合事件；纯追加，0-7 原值不变）
    }

    public class P10BattleEventItem : IWeightIdItem
    {
        public int Id { get; set; }
        public P10BattleEventMechanismType MechanismType { get; set; }
        public int EventLayerId { get; set; }
        public int Weight { get; set; }
    }

    public class P10BattleEventFightWeightItem : IWeightIdItem
    {
        public int Id { get; set; }
        public int Weight { get; set; }
    }

    public class BattleSkillItem : IWeightIdItem
    {
        public int Id { get; set; }//选项Id
        public int Weight { get; set; }
    }

    public class BattleSkillSelectionList
    {
        public List<List<BattleSkillSelectionLevelItem>> SkillSelectionLevelItems { get; set; } 
    }

    public class BattleSkillSelectionLevelItem : IWeightIdItem
    {
        public int Id { get; set; }//选项Id
        public int Level { get; set; }  // 等级 
        public int Weight { get; set; }
        override public string ToString() => $"SkillSelectionLevelItem({Id},{Level},{Weight})";

    }

    public class BattleSkillSelectionItem : IWeightIdItem
    {
        public int Id { get; set; }//技能选择Id
        public string SkillSelectionKey { get; set; }//技能选择Key
        public string characterId { get; set; } // 选择人物 id

        /// <summary>技能逻辑类型（对应 SkillSelectionData.LogicType / 表列 SkillLogicType；0=默认 1=基础技能 2=核心技能）。</summary>
        public int SkillLogicType { get; set; }

        // 注意：本文件属于 Game.Hotfix 程序集，而 P10SkillLogicType 枚举在 FrameSyncBattle 程序集（单向引用，此处不可见），
        // 故用常量镜像其取值；两处必须保持一致。
        public const int SkillLogicDefault = 0;
        public const int SkillLogicBaseSkill = 1;
        public const int SkillLogicCoreSkill = 2;

        /// <summary>是否"基础技能解锁卡"（LogicType == 1）。派生只读，供 UI / 调试判断"新技能"角标。</summary>
        public bool IsBaseSkill => SkillLogicType == SkillLogicBaseSkill;

        /// <summary>是否"核心技能卡"（LogicType == 2）。当前仅作展示标签。</summary>
        public bool IsCoreSkill => SkillLogicType == SkillLogicCoreSkill;

        public int Weight { get; set; }
        override public string ToString() => $"SkillSelectionItem({Id},{SkillSelectionKey},{characterId},{Weight})";
    }

    public class BattleChestItem : IWeightIdItem
    {
        public int Id { get; set; }//宝箱Id
        public int Weight { get; set; }
    }
    public class BattleAttrItem : IWeightIdItem
    {
        public int Id { get; set; }//属性Id
        public int NumValue { get; set; }//数值
        public int PerValue { get; set; }//百分比
        public int Weight { get; set; }//权重
    }
    public class TigerResItem : IWeightIdItem
    {
        public int Id { get; set; }//资源Id
        public int Weight { get; set; }
        public int Count { get; set; }//数量
        public int Min { get; set; }//下限
        public int Max { get; set; }//上限
    }

    public struct DefaultItemInfo
    {
        public int Id { get; set; }//物品的Id
        public int Num { get; set; }//物品的数量

        public bool IsEmpty => Id <= 0;

        override public string ToString() => $"Item({Id},{Num})";
    }

    public class ChestReward
    {
        public List<DefaultItemInfo> Rewards { get; set; } = new List<DefaultItemInfo>();
        public ChestReward( List<DefaultItemInfo> rewards)
        {
            Rewards = new List<DefaultItemInfo>();
            for( int i = 0; i < rewards.Count; i++ )
            {
                Rewards.Add(new DefaultItemInfo(){ Id = rewards[i].Id, Num = rewards[i].Num});
            }
        }

        public ChestReward( ChestReward other )
        {
            Rewards = new List<DefaultItemInfo>();
            for( int i = 0; i < other.Rewards.Count; i++ )
            {
                Rewards.Add(new DefaultItemInfo(){ Id = other.Rewards[i].Id, Num = other.Rewards[i].Num});
            }
        }

        public void Reset()
        {
            Rewards.Clear();
            Rewards = null;
        }

        public int Count => Rewards.Count;
    }

    public struct DefaultEnermyInfo
    {
        public int Id { get; set; }//角色的id
        public int Slot { get; set; }// 角色的站位Id

        public bool IsEmpty => Id <= 0;

        override public string ToString() => $"Unit({Id},{Slot})";
    }
    public class ChestEnermy
    {
        public List<DefaultEnermyInfo> Enermies { get; set; } = new List<DefaultEnermyInfo>();

        public ChestEnermy( List<DefaultEnermyInfo> enermies)
        {
            Enermies = new List<DefaultEnermyInfo>();
            for( int i = 0; i < enermies.Count; i++ )
            {
                Enermies.Add(new DefaultEnermyInfo(){ Id = enermies[i].Id, Slot = enermies[i].Slot});
            }
        }

        public ChestEnermy( ChestEnermy other )
        {
            Enermies = new List<DefaultEnermyInfo>();
            for( int i = 0; i < other.Enermies.Count; i++ )
            {
                Enermies.Add(new DefaultEnermyInfo(){ Id = other.Enermies[i].Id, Slot = other.Enermies[i].Slot});
            }
        }

        public void Reset()
        {
            Enermies.Clear();
            Enermies = null;
        }

        public int Count => Enermies.Count;

    }
    
    public enum MapLevelBattleType {
        None = 0 ,
        NormalBattle = 1, // 普通的开格子战斗
        ChallengeBattle = 2 , // 挑战副本
        RetiredCrisisBattle = 5, // 已停用的旧危机挑战；保留编号，不再创建或结算，不得复用
        WorldMapBattle = 4, // Electronic world: independent first clears and rewards
        TowerBattle = 3, // 爬塔：直接进入怪物战，英雄大招与被动初始生效
        TalentTowerBattle = 6, // 危机逃脱：复用爬塔战斗机制，但独立进度、结算和返回入口
        ArenaBattle = 7, // 竞技场：单场英雄对英雄战斗
        RadarRaidBattle = 8, // 雷达掠夺：单场PVP，无局内奖励/升级波次
    }

    /// <summary>
    /// 波次事件作用域：事件行可被哪些关卡模式抽取。
    /// 0 = 不控制（主线/大世界都可用）；1 = 仅主线；2 = 仅大世界地图。
    /// </summary>
    public enum P10EventScope
    {
        Any = 0,
        MainStory = 1,
        WorldMap = 2,
    }

    /// <summary>
    /// 事件作用域的解析与判定：BattleType → 当前作用域；事件行 → 是否可进入当前池。
    /// </summary>
    public static class P10EventScopeUtil
    {
        /// <summary>关卡类型 → 当前事件作用域；其它模式暂不控制（返回 Any）。</summary>
        public static P10EventScope FromBattleType(MapLevelBattleType type)
        {
            switch (type)
            {
                case MapLevelBattleType.NormalBattle:
                    return P10EventScope.MainStory;
                case MapLevelBattleType.WorldMapBattle:
                    return P10EventScope.WorldMap;
                default:
                    return P10EventScope.Any;
            }
        }

        /// <summary>MapLevel Id → 当前事件作用域；查不到行时回退 Any（手填/动态插波容错）。</summary>
        public static P10EventScope ResolveFromMapLevel(MapLevelID id)
        {
            return Cfg.Ins.Battle.TryGetMapLevel(id.Value, out var row)
                ? FromBattleType((MapLevelBattleType)row.BattleType)
                : P10EventScope.Any;
        }

        /// <summary>事件行作用域是否可进入当前池。</summary>
        public static bool IsEligible(P10EventScope rowScope, P10EventScope current)
        {
            return rowScope == P10EventScope.Any
                || current == P10EventScope.Any
                || rowScope == current;
        }
    }

    public readonly struct MapLevelID : IEquatable<MapLevelID>
    {
        public long Value { get; }

        public MapLevelID(long value)
        {
            Value = value;
        }

        public bool Equals(MapLevelID other) => Value == other.Value;
        public override bool Equals(object obj) => obj is MapLevelID other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => $"MapLevelID({Value})";
    }


    public readonly struct BigMapLevelID : IEquatable<BigMapLevelID>
    {
        public long Value { get; }

        public BigMapLevelID(long value)
        {
            Value = value;
        }

        public bool Equals(BigMapLevelID other) => Value == other.Value;
        public override bool Equals(object obj) => obj is BigMapLevelID other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => $"BigMapLevelID({Value})";
    }
    public readonly struct BattleWaveEventID : IEquatable<BattleWaveEventID>
    {
        public int Value { get; }

        public BattleWaveEventID(int value)
        {
            if (value < 0)
                UnityEngine.Debug.LogWarning($"eventID:{value} less than zero");
            Value = value;
        }

        public bool Equals(BattleWaveEventID other) => Value == other.Value;
        public override bool Equals(object obj) => obj is BattleWaveEventID other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => $"EventID({Value})";
        public bool IsValid => Value >= 0;

    }

    public readonly struct BattleStageID : IEquatable<BattleStageID>
    {
        public int Value { get; }

        public BattleStageID(int value)
        {
            Value = value;
        }

        public bool Equals(BattleStageID other) => Value == other.Value;
        public override bool Equals(object obj) => obj is BattleStageID other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => $"BattleStageID({Value})";
    }

    [Obsolete("BattleWaveEventType 已废弃，建议使用 P10BattleEvent 替代")]
    public enum BattleWaveEventType
    {
        None = 0,

        // 掉落事件
        Drop = 1,
        // 选技能
        SkillSelect = 2,

        // 宝箱事件
        Chest = 3,

        // 选择增益
        BuffSelect = 4,

        // 怪物属性变化？
        MonsterAttrChange = 5,
        
        // 新的战斗
        NewBattle = 6,
        // 老虎机
        RandomMech = 7,
        // 伤害
        DealDamage = 8,
    }

    /// <summary>
    /// 升级类型
    /// </summary>
    public enum BattleWaveUpgradeType
    {
        None = 0,

        // 基础升级
        DefaultUpgrade = 1,
        // 经验升级
        ExpUpgrade = 2,
        // 奖券升级
        TicketBoxUpgrade = 3,
        // Debug升级
        DebugUpgrade = 4,
    }

    /// <summary>
    /// 枚举战斗中可以排列的站位位置
    /// </summary>
    /// <summary>
    /// 单位追击类型: 决定攻击时是否移动及如何选择站位。
    /// </summary>
    public enum ChaseType
    {
        None  = 0,  // 无 / 未设置
        Melee = 1,  // 近战: 前压至衍生位置
        Range = 2,  // 远程: 原地不动
    }

    /// <summary>
    /// P10BattleUnit.Tag：单位身份。
    /// 玩家侧 1~99，怪物侧 101+；Boss 身份不要再用 ChaseType 表达。
    /// </summary>
    public enum P10UnitTag
    {
        None       = 0,    // 未指定
        PlayerHero = 1,    // 玩家英雄
        YellowMan  = 2,    // 小黄人/原住民
        // 3~99 玩家侧预留

        Normal     = 101,  // 普通怪
        Elite      = 102,  // 精英怪
        Boss       = 103,  // BOSS 怪
        // 104+ 怪物侧预留
    }

    public enum BattlePositionRow
    {
        None = 0,
        // 战斗的前排
        Front=1,
        // 战斗的后排
        Mid=2,
        // 备用，留作后续拓展
        Back=3,
        // 备用，留作后续拓展
        Append=4,
    }

    public enum P10BattleSkillType
    {
        None = 0,
        /**普通攻击*/
        Attack=1,
        /**大招*/
        Final=2,
        /**被动*/
        Passive=3,
        /**会触发技能的被动*/
        PassiveSkill=4,
        /**经营技能*/
        WorkSkill=5,
        TeamPassive=6,
        TeamPassiveSkill=7,
    }

    /// <summary>
    /// 表示战斗单位在阵型中的唯一位置标识。
    /// 该结构体将行（Row）和索引（Index）编码为一个整数值（Value = Row * 10 + Index），
    /// 支持高效存储、比较和序列化，适用于 Unity 的 Inspector 显示与网络同步等场景。
    /// </summary>
    /// <remarks>
    /// - 编码规则：十位表示 <see cref="BattlePositionRow"/>（1-4），个位表示位置索引（1-9）。
    /// - 例如：前排第2位 → Row=BattlePositionRow.Front(1), Index=2 → Value=12；
    ///        中排第3位 → Row=BattlePositionRow.Mid(2), Index=3 → Value=23。
    /// - 当前设计允许最多 5 行（Row 1-4）和每行最多 9 个位置（Index 1-9）。
    /// - 所有构造函数均包含范围检查，越界时会输出 Unity 警告，但不会抛出异常。
    /// </remarks>
    [System.Serializable]
    public readonly struct BattlePositionID : IEquatable<BattlePositionID>
    {
        public readonly int Value;

        public BattlePositionRow Row => (BattlePositionRow)(Value / 10);
        public int Index => Value % 10;

        public override string ToString()
        {
            return $"PositionID_{Row}_{Index}({Value})";
        }

        public string Display => $"{Row},{Index}";


        public BattlePositionID( BattlePositionRow Row , int Index )
        {
            var nRow = (int)Row;
            if ( nRow < 1 || nRow > 4 )
                UnityEngine.Debug.LogWarning($"PositionID : Row {Row}({nRow}) is illegal");
            if ( Index < 1 || Index > 9 )
                UnityEngine.Debug.LogWarning($"PositionID: Index {Index} is illegal");
            Value = nRow * 10 + Index;
        }

        public BattlePositionID( int Row , int Index )
        {
            if ( Row < 1 || Row > 4 )
                UnityEngine.Debug.LogWarning($"PositionID : Row {Row} is illegal");
            if ( Index < 1 || Index > 9 )
                UnityEngine.Debug.LogWarning($"PositionID: Index {Index} is illegal");
            Value = Row * 10 + Index;

        }

        public BattlePositionID(int value )
        {
            if ( value < 11 || value > 49 )
                UnityEngine.Debug.LogWarning($"PositionID:{value} is illegal");
            Value = value;
        }

        
        public bool Equals(BattlePositionID other) => Value == other.Value;

        /// <summary>
        /// 槽位ID(SlotID) → 固定站位(PositionID) 的规范映射。
        /// 规则：1-3 → Front1-3；4-6 → Mid1-3；7-9 → Back1-3；10-12 → Append1-3。
        /// 列号 = 槽位在该排内的序号，不随同排实际占用数量压缩，
        /// 保证战斗准备界面显示的站位与战斗出生站位一致。
        /// </summary>
        public static BattlePositionID FromSlotID( int slotID )
        {
            if ( slotID < 1 || slotID > 12 )
            {
                UnityEngine.Debug.LogWarning($"PositionID.FromSlotID: slotID {slotID} is illegal, fallback to Front1");
                return new BattlePositionID(BattlePositionRow.Front, 1);
            }

            int row = (slotID - 1) / 3 + 1;   // 1-3→1(Front) 4-6→2(Mid) 7-9→3(Back) 10-12→4(Append)
            int index = (slotID - 1) % 3 + 1; // 排内固定列号
            return new BattlePositionID((BattlePositionRow)row, index);
        }


    }

    public enum BattleRarity
    {
        Common = 1,
        Good = 2,
        Rare = 3,
        Epic = 4,
        Legendary = 5,
        Mythic = 6,
    }

    public enum BattleUpgradeType
    {
        None = 0,
        SkillSelection = 1,
        StatusUpgrade = 2,
        Mining = 3,
        Adventure = 4,
        DropItem = 5,
        TicketBox = 6,
    
        Chest = 7,
    }

    /// <summary>
    /// 英雄身份标识（轻量 struct），包含查表/构造属性所需的最小信息集
    /// </summary>
    public struct HeroIdentity
    {
        public int HeroId;
        public int Level;
        public int Star;

        public HeroIdentity(int heroId, int level, int star)
        {
            HeroId = heroId;
            Level = level;
            Star = star;
        }

        public static HeroIdentity FromHeroInfo(HeroInfo hero)
        {
            return new HeroIdentity(hero.HeroId, hero.Lv, hero.StarLv);
        }
    }


    public struct HeroPropertyModify
    {
        public int propertyId;
        public int IsPercentAdd;
        public int modifyValue;
    }

    public enum P10BuffDisableType
    {
        Root      = 1, // 禁足（禁止移动）
        // Immobilize = 2, // 禁锢（禁止额外位移）
        Disarm    = 3, // 缴械（禁止攻击）
        Silence   = 4, // 沉默（禁止施法）
        Break     = 5, // 破坏（禁止被动技能触发）
        HealBlock = 6, // 禁疗（禁止被治疗）
        ArmorBlock = 7, // 禁甲（禁止获得护甲）
        Taunt     = 8, // 嘲讽（目标选择优先级标记）

        Stun = 20 , // 复合状态，眩晕 
    }
}
