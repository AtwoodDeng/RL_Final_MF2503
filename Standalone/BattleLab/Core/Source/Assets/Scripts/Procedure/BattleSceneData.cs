using GameFramework;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Hotfix
{
    //战斗场景相关数据
    public class BattleSceneData : Variable<BattleSceneData>
    {
        /// <summary>
        /// 战斗地图信息
        /// 核心数据是List<int> mapLevelIDList;
        /// </summary>
        public BattleMapInfo battleMapInfo;

        /// <summary>
        /// 参战玩家战斗队伍信息
        /// 核心数据是 Dictionary<int,HeroInfo> heroInfos;
        /// </summary>
        public BattleTeamInfo lTeamInfo;

        // public List<BattleRoleInfo> LHeros= new List<BattleRoleInfo>();//己方英雄列表
        // public List<List<BattleRoleInfo>> RHeros = new List<List<BattleRoleInfo>>();//敌方英雄列表

        /// <summary>
        /// 战斗类型
        /// </summary>
        public MapLevelBattleType BattleType;

        /// <summary>
        /// 挑战副本专用：副本ID
        /// </summary>
        public int BigLevelId;

        /// <summary>
        /// 挑战副本专用：难度
        /// </summary>
        public int Difficulty;

        // 矩阵网络战斗结算已确认（胜利/失败都算），返回主场景后需要重新打开世界地图。
        public bool ReturnToWorldMapAfterBattle;
        // 胜利解锁下一关时用于播放解锁演出；失败/未解锁为 0（只聚焦当前关卡，便于重试）。
        public int NextWorldMapCopyId;

        /// <summary>
        /// 主线战斗专用：地块ID
        /// </summary>
        public int GridId;

        /// <summary>
        /// 关卡阶段
        /// </summary>
        public int Stage;

        // 仅 TowerBattle 使用，保存服务端生成的本次挑战身份。
        public int TowerFloorId;
        public string TowerBattleId;
        public bool ChapterFiveTowerTutorial;
        public int TalentTowerCategoryId;
        public int TalentTowerLevelId;
        public int TalentTowerBattleTime;
        public string TalentTowerBattleId;
        public bool ChapterSixTutorial;
        public string LegacyBattleId;
        public bool LegacySettlementAbandoned;
        // 竞技场身份、时限与敌方英雄来自服务器开始战斗响应。
        public string ArenaBattleId;
        public int ArenaBattleTimeSec; // 客户端Constants.xlsx读取的逻辑战斗时限（秒），不从服务端响应读取。
        public long ArenaBattleStartTimeMs;
        // 暂停菜单已成功发送ArenaAbandon：结算阶段跳过ArenaFinish，避免中途退出被记成Finished（误算“参与竞技场”任务）。
        public bool ArenaAbandoned;
        public List<ArenaHeroView> ArenaEnemyHeroes;
        public string RadarRaidBattleId;
        public string RadarRaidRequestId;
        public int RadarRaidBattleTimeSec;
        public List<RadarHeroView> RadarRaidEnemyHeroes;


        public BattleSceneData()
        {
            battleMapInfo = new BattleMapInfo();
            lTeamInfo = new BattleTeamInfo();
            BattleType = MapLevelBattleType.None;
            BigLevelId = 0;
            Difficulty = 0;
            GridId = 0;
            Stage = 0;
            TowerFloorId = 0;
            TowerBattleId = null;
        }
    }

    /// <summary>
    /// Record the map level id list for the battle scene.
    /// 战斗地图信息，核心数据是 List<long> mapLevelIDList;
    /// </summary>
    public class BattleMapInfo
    {
        public long BigMapId;
        public int stageId;
        public BigMapLevelID BigMapLevelID => new BigMapLevelID(BigMapId);
        private List<long> mapLevelIDList;

        public BattleMapInfo(List<long> mapLevelIDList)
        {
            this.mapLevelIDList = new List<long>(mapLevelIDList);
        }

        public BattleMapInfo()
        {
            mapLevelIDList = new List<long>();
        }

        public MapLevelID GetMapLevelID(int index)
        {
            if (index < 0 || index >= mapLevelIDList.Count)
            {
                UnityEngine.Debug.LogError($"Invalid index {index} for mapLevelIDList");
                return new MapLevelID(-1);
            }
            return new MapLevelID(mapLevelIDList[index]);
        }

        public int GetMapLevelCount()
        {
            return mapLevelIDList.Count;
        }

        public void InitSetupBigMapId( long id , int stage )
        {
            BigMapId = id;
            stageId = stage;
        }

        public void AddMapLevelID( MapLevelID mapLevelID)
        {
            mapLevelIDList.Add(mapLevelID.Value);
        }

        
        public void AddMapLevelID( long mapLevelID)
        {
            mapLevelIDList.Add(mapLevelID);
        }

        public void ForEachLevel(Action<int, MapLevelID> action)
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));

            for (int i = 0; i < mapLevelIDList.Count; i++)
            {
                action(i, new MapLevelID(mapLevelIDList[i]));
            }
        }
    }

    /// <summary>
    /// 记录了单边队伍战斗信息数据的数据结构，主要用来记录英雄的站位
    /// 核心数据是 Dictionary<int,HeroInfo> heroInfos;
    /// </summary>
    public class BattleTeamInfo
    {
        private Dictionary<int, HeroInfo> heroInfos;
        private Dictionary<BattlePositionID, HeroInfo> heroInfoConverted;

        public BattleTeamInfo( Dictionary<int,HeroInfo> infos)
        {
            heroInfos = new Dictionary<int, HeroInfo>(infos);
            Convert();
        }

        public BattleTeamInfo()
        {
            heroInfos = new Dictionary<int, HeroInfo>();
            Convert();
        }

        public Dictionary<int, HeroInfo> GetHeroInfos()
        {
            return heroInfos;
        }

        /// <summary>
        /// 尽量不要使用这个接口，十分消耗资源
        /// </summary>
        /// <param name="slotID"></param>
        /// <param name="info"></param>
        /// <returns></returns>
        // public HeroInfo AddInfos(int slotID , HeroInfo info)
        // {
        //     if ( heroInfos.ContainsKey(slotID))
        //     {
        //         UnityEngine.Debug.LogWarning("Unable to insert Hero Info because the slot is occupied...");
        //     }

        //     heroInfos.Add(slotID, info);
        //     Convert();
        //     return info;
        // }

        public HeroInfo GetInfos(int slotID)
        {
            if (heroInfos.ContainsKey(slotID))
            {
                return heroInfos[slotID];
            }
            UnityEngine.Debug.LogWarning($"Unable to find hero in slot {slotID}");
            return null;
        }

        /// <summary>
        /// 尽量不要使用这个接口，十分消耗资源
        /// </summary>
        /// <param name="slotID"></param>
        // public void RemoveInfos(int slotID)
        // {
        //     if (heroInfos.ContainsKey(slotID))
        //     {
        //         heroInfos.Remove(slotID);
        //         Convert(true);
        //     }
        // }

        public void ForEachHeroBySlotID(Action<int, HeroInfo> action)
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));

            foreach (var kvp in heroInfos)
            {
                action(kvp.Key, kvp.Value);
            }
        }
        public void ForEachHeroByPositionID(Action<BattlePositionID, HeroInfo> action)
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));

            foreach (var kvp in heroInfoConverted)
            {
                action(kvp.Key, kvp.Value);
            }
        }



        // 把由SlotID 存储的英雄信息 转换为 由 BattlePositionID 存储的英雄信息。
        // 对应关系为固定映射 BattlePositionID.FromSlotID：
        // SlotID 1-6 = Front1-3 / Mid1-3，列号即槽位本身序号，
        // 不因同排存在空位而压缩 —— 保证与战斗准备界面的站位一致。
        public void Convert( bool froceRefresh = false )
        {
            if ( heroInfoConverted == null || froceRefresh)
                heroInfoConverted = new Dictionary<BattlePositionID, HeroInfo>();

            var slotIDList = new List<int>(heroInfos.Keys);
            slotIDList.Sort();
            foreach (var slotID in slotIDList)
            {
                if ( !heroInfos.TryGetValue(slotID, out var heroInfo) )
                    continue;
                if ( slotID < 1 || slotID > 12 )
                {
                    UnityEngine.Debug.LogWarning($"BattleTeamInfo.Convert: invalid slotID {slotID} is ignored");
                    continue;
                }

                var posID = BattlePositionID.FromSlotID(slotID);
                heroInfoConverted[posID] = heroInfo;
            }

        }

    }

    //战斗角色信息 单个
    public class BattleRoleInfo
    {
        public int UId;//唯一Id PVP用到
        public int EntityId;//HeroInfo 唯一id NPC无效
        public int Slot;//站位
        public int PositionID; // 战斗中位置ID ( 11, 12, 13 , 21 , .. etc )
        public HeroIdentity Identity;
        public List<int> EquipEntityId;//装备实体Id
        public int Quality;//品质

        // public List<int> CurSkills { private set; get; } = new List<int>(); //当前技能列表

        // //设置当前生效的技能
        // public void SetCurSkill(int heroId,int lv)
        // {
        //     CurSkills.Clear();
        //     var tmpList =ListPool<Params>.Get();
        //     Cfg.Ins.HeroData.GetSkillView4(heroId, lv, tmpList);
        //     foreach (var data in tmpList)
        //     {
        //         CurSkills.Add(data.Param2);
        //     }
        //     ListPool<Params>.Release(tmpList);
        // }

        public void SetEquipEntityId(int[] equipEntityId)
        {
            EquipEntityId = new List<int>(equipEntityId);
        }
    }
}

