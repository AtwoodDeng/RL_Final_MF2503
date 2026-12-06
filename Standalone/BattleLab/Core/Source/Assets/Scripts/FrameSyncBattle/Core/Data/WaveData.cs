using System;
using System.Collections.Generic;
using Game.Hotfix;

namespace FrameSyncBattle
{
    public enum FsBattleWaveType
    {
        Enemies,
        System,
        Events,
        Upgrade,
        AfterBattleDrop,
        ClickGambleBeforeBattle,
        P10Event,
        RollNext,
        WaitNext,
        DisplayRarity,
        Debug,
    }

    public interface IWaveData
    {
        public FsBattleWaveType WaveType { get; }
        public MapLevelID MapLevelId { get; }
        public int WaveIndex { get; }
        public int RandSeed { get; }
    }

    public static class IWaveDataExt
    {
        public static T Cast<T>(this IWaveData waveData) where T : class, IWaveData
        {
            return waveData as T;
        }
    }

    public class WaveData_Enemies : IWaveData
    {
        public MapLevelID _MapLevelId;
        public int EnermyIndex;
        /// <summary>P10 战斗事件 EventID（0 = 非 P10 事件战斗）</summary>
        public BattleWaveEventID EventIndex;
        public int MapLevelIdInt => (int)_MapLevelId.Value; //跟随战斗的事件组ID 对应MapLevel中的EventGroupId字段
        public List<FsBattleStartUnitData> Enemies;
        public MapLevelBattleType BattleType;
        public int _RandSeed;
        public FsBattleWaveType WaveType => FsBattleWaveType.Enemies;
        public int RandSeed => _RandSeed;
        public MapLevelID MapLevelId => _MapLevelId;
        public int _waveIndex;
        public int WaveIndex => _waveIndex; 

        /// <summary>
        /// 怪物波次 index —— 本局第 N 场怪物战（0 起）。
        /// 由 BattleStart 构建波次时按「Fight 类型事件波」顺序分配（见 P10StageWaveBuilder.AssignMonsterWaveIndex），
        /// 之后不再变动；一轮事件产多条怪物波（多 MonsterGroupId / Scout 风险插战）共用同一个值。
        /// 经验表 P10BattleExp 的 ValueN 即按该 index 取数；-1 = 未赋值。
        /// </summary>
        public int MonsterWaveIndex = -1;

        public static WaveData_Enemies Create(MapLevelID mapLevelID, List<FsBattleStartUnitData> enermy, MapLevelBattleType battleType, int eventIndex , int waveIndex)
        {
            return new WaveData_Enemies()
            {
                _MapLevelId = mapLevelID,
                EnermyIndex = eventIndex,
                _waveIndex = waveIndex,
                Enemies = enermy,
                BattleType = battleType,
                _RandSeed = P10WaveSeedProvider.Resolve(P10WaveSeedKind.Enemies, mapLevelID, waveIndex, eventIndex, () => System.DateTime.Now.Millisecond + System.DateTime.Now.Second * 1000 + (int)mapLevelID.Value * 23 + eventIndex * 87)
            };
        }

        /// <summary>
        /// 从父 WaveData 继承 MapLevelId、WaveIndex、RandSeed 创建敌人波次
        /// 用于游戏过程中动态插入（AfterFight、Scout Risk 等）
        /// </summary>
        static public WaveData_Enemies CreateByParent(IWaveData parentWave, List<FsBattleStartUnitData> enermy, MapLevelBattleType battleType, int eventIndex)
        {
            var e = new WaveData_Enemies()
            {
                _MapLevelId = parentWave.MapLevelId,
                EnermyIndex = eventIndex,
                _waveIndex = parentWave.WaveIndex,
                Enemies = enermy,
                BattleType = battleType,
                _RandSeed = parentWave.RandSeed
            };
            if (parentWave is WaveData_P10BattleEvent p10)
                e.EventIndex = p10.EventIndex;
            return e;
        }
    }

    public enum FsBattleWaveSystemType
    {
        AllBegin,
        AllFinishPlayerWin,
        AllFinishEnermyWin,
    }

    public class WaveData_System : IWaveData
    {
        public FsBattleWaveSystemType systemType;
        public FsBattleWaveType WaveType => FsBattleWaveType.System;
        public int RandSeed => 0;
        public MapLevelID _MapLevelID = new MapLevelID(-1);
        public MapLevelID MapLevelId => _MapLevelID;

        public int WaveIndex => -1;

        static public WaveData_System Create(FsBattleWaveSystemType systemType)
        {
            return new WaveData_System() { systemType = systemType };
        }
    }

    [Obsolete("现在已经不使用这个类了，请使用WaveData_P10BattleEvent")]
    public class WaveData_Events : IWaveData
    {
        public int MapLevelIdInt => (int)MapLevelId.Value; //跟随战斗的事件组ID 对应MapLevel中的EventGroupId字段
        public int EventIdInt => EventId.Value; //通过随机计算后具体的事件ID 对应表EventCollision中的主键Id

        public MapLevelID _MapLevelId;
        public BattleWaveEventID EventId;
        //public int[] OptionResultIds;
        public FsBattleWaveType WaveType => FsBattleWaveType.Events;
        public int _RandSeed;
        public int WaveIndex => -1;

        public int RandSeed => _RandSeed;

        public MapLevelID MapLevelId => _MapLevelId;
    }

    public class WaveData_Upgrade : IWaveData
    {
        public int MapLevelIdInt => (int)MapLevelId.Value; //跟随战斗的事件组ID 对应MapLevel中的EventGroupId字段
        public MapLevelID _MapLevelId;
        public MapLevelID MapLevelId => _MapLevelId;
        public FsBattleWaveType WaveType => FsBattleWaveType.Upgrade;
        virtual public BattleWaveUpgradeType upgradeType => BattleWaveUpgradeType.None;
        public int _RandSeed;
        public int RandSeed => _RandSeed;
        public int _waveIndex;
        public int WaveIndex => _waveIndex;

        static public WaveData_Upgrade Create(MapLevelID mapLevelId, int waveIndex , int randSeed)
        {
            return new WaveData_Upgrade() { _MapLevelId = mapLevelId, _waveIndex = waveIndex, _RandSeed = randSeed  };
        }
    }

    public class WaveData_DefaultUpgrade : WaveData_Upgrade
    {
        override public BattleWaveUpgradeType upgradeType => BattleWaveUpgradeType.DefaultUpgrade;

        public static int WaveIndexOffset = 1924;
        public static int InnerIndexOffset = 2493;

        static public WaveData_DefaultUpgrade CreateByIndex(MapLevelID mapLevelId , int waveIndex , int innerIndex)
        {
            return new WaveData_DefaultUpgrade()
            {
                _MapLevelId = mapLevelId,
                _waveIndex = waveIndex,
                _RandSeed = P10WaveSeedProvider.Resolve(P10WaveSeedKind.DefaultUpgrade, mapLevelId, waveIndex, innerIndex, () => ( System.DateTime.Now.Millisecond + System.DateTime.Now.Second * 1000 + (int)mapLevelId.Value * 11 + WaveIndexOffset + waveIndex * InnerIndexOffset + innerIndex ), 10000)
            };
        }

        /// <summary>
        /// 从父 WaveData 继承 MapLevelId、WaveIndex、RandSeed 创建默认升级波次
        /// 种子按 innerIndex 偏移（InnerIndexOffset），保证同一场战斗插入的多个升级波次种子不同
        /// </summary>
        static public WaveData_DefaultUpgrade CreateByParent(IWaveData parentWave, int innerIndex)
        {
            return new WaveData_DefaultUpgrade()
            {
                _MapLevelId = parentWave.MapLevelId,
                _waveIndex = parentWave.WaveIndex,
                _RandSeed = parentWave.RandSeed + innerIndex * InnerIndexOffset,
            };
        }
    }

    public class WaveData_UpgradeExp : WaveData_Upgrade
    {
        override public BattleWaveUpgradeType upgradeType => BattleWaveUpgradeType.ExpUpgrade;

        public static int WaveIndexOffset = 5312;
        public static int InnerIndexOffset = 1358;
        static public WaveData_UpgradeExp CreateByIndex(MapLevelID mapLevelId, int waveIndex , int index)
        {
            return new WaveData_UpgradeExp()
            {
                _MapLevelId = mapLevelId,
                _waveIndex = waveIndex,
                _RandSeed = P10WaveSeedProvider.Resolve(P10WaveSeedKind.UpgradeExp, mapLevelId, waveIndex, index, () => ( System.DateTime.Now.Millisecond + System.DateTime.Now.Second * 1000 + (int)mapLevelId.Value * 11 + WaveIndexOffset + waveIndex * InnerIndexOffset + index ), 10000)
            };
        }

        /// <summary>
        /// 从父 WaveData 继承 MapLevelId、WaveIndex、RandSeed 创建经验升级波次
        /// 种子按 index 偏移（InnerIndexOffset），保证同一场战斗升级多次时每个 ExpUpgrade 波次种子不同
        /// </summary>
        static public WaveData_UpgradeExp CreateByParent(IWaveData parentWave, int index)
        {
            return new WaveData_UpgradeExp()
            {
                _MapLevelId = parentWave.MapLevelId,
                _waveIndex = parentWave.WaveIndex,
                _RandSeed = parentWave.RandSeed + index * InnerIndexOffset,
            };
        }
    }

    public class WaveData_TicketBoxUpgrade : WaveData_Upgrade
    {
        override public BattleWaveUpgradeType upgradeType => BattleWaveUpgradeType.TicketBoxUpgrade;

        static public WaveData_TicketBoxUpgrade CreateByIndex(MapLevelID mapLevelId, int waveIndex , int index)
        {
            return new WaveData_TicketBoxUpgrade()
            {
                _MapLevelId = mapLevelId,
                _waveIndex = waveIndex,
                _RandSeed = P10WaveSeedProvider.Resolve(P10WaveSeedKind.TicketBoxUpgrade, mapLevelId, waveIndex, index, () => System.DateTime.Now.Millisecond + System.DateTime.Now.Second * 1000 + (int)mapLevelId.Value * 188 + index * 222)
            };
        }

        /// <summary>
        /// 从父 WaveData 继承 MapLevelId、WaveIndex、RandSeed 创建奖券箱升级波次
        /// </summary>
        static public WaveData_TicketBoxUpgrade CreateByParent(IWaveData parentWave, int index)
        {
            return new WaveData_TicketBoxUpgrade()
            {
                _MapLevelId = parentWave.MapLevelId,
                _waveIndex = parentWave.WaveIndex,
                _RandSeed = parentWave.RandSeed,
            };
        }
    }

    public class WaveData_DebugUpgrade : WaveData_Upgrade
    {
        override public BattleWaveUpgradeType upgradeType => BattleWaveUpgradeType.DebugUpgrade;

        static public WaveData_DebugUpgrade CreateByIndex(MapLevelID mapLevelId, int waveIndex, int index)
        {
            return new WaveData_DebugUpgrade()
            {
                _MapLevelId = mapLevelId,
                _waveIndex = waveIndex,
                _RandSeed = P10WaveSeedProvider.Resolve(P10WaveSeedKind.DebugUpgrade, mapLevelId, waveIndex, index, () => System.DateTime.Now.Millisecond + System.DateTime.Now.Second * 1000 + (int)mapLevelId.Value * 999 + index * 888)
            };
        }

        /// <summary>
        /// 从父 WaveData 继承 MapLevelId、WaveIndex、RandSeed 创建 Debug 升级波次
        /// </summary>
        static public WaveData_DebugUpgrade CreateByParent(IWaveData parentWave, int index)
        {
            return new WaveData_DebugUpgrade()
            {
                _MapLevelId = parentWave.MapLevelId,
                _waveIndex = parentWave.WaveIndex,
                _RandSeed = parentWave.RandSeed,
            };
        }
    }

    public class WaveData_AfterBattleDrop : IWaveData
    {
        public MapLevelID _MapLevelId;
        public MapLevelBattleType _BattleType;
        public FsBattleWaveType WaveType => FsBattleWaveType.AfterBattleDrop;
        public MapLevelBattleType BattleType => _BattleType;
        public float _Exp;
        public int _LevelUpCount;

        public int _RandSeed;
        public int RandSeed => _RandSeed;
        public MapLevelID MapLevelId => _MapLevelId;

        public int _waveIndex;
        public int WaveIndex => _waveIndex;

        /// <summary>P10 战斗事件 EventID（0 = 非 P10 事件战斗）</summary>
        public BattleWaveEventID EventIndex;

        public static int WaveIndexOffset = 8731;
        public static int InnerIndexOffset = 2314;

        public static WaveData_AfterBattleDrop Create(MapLevelID mapLevelId, MapLevelBattleType battleType, int waveIndex , int innerIndex, float exp, int levelUpCount)
        {
            return new WaveData_AfterBattleDrop()
            {
                _MapLevelId = mapLevelId,
                _BattleType = battleType,
                _RandSeed = P10WaveSeedProvider.Resolve(P10WaveSeedKind.AfterBattleDrop, mapLevelId, waveIndex, innerIndex, () => ( System.DateTime.Now.Millisecond + System.DateTime.Now.Second * 1000 + (int)mapLevelId.Value * 11 + WaveIndexOffset + waveIndex * InnerIndexOffset + innerIndex ), 10000),
                _Exp = exp,
                _LevelUpCount = levelUpCount,
            };
        }

        /// <summary>
        /// 从父 WaveData 继承 MapLevelId、WaveIndex、RandSeed 创建战后掉落波次
        /// </summary>
        static public WaveData_AfterBattleDrop CreateByParent(IWaveData parentWave, MapLevelBattleType battleType, int innerIndex, float exp, int levelUpCount)
        {
            var e = new WaveData_AfterBattleDrop()
            {
                _MapLevelId = parentWave.MapLevelId,
                _BattleType = battleType,
                _Exp = exp,
                _LevelUpCount = levelUpCount,
                _RandSeed = parentWave.RandSeed,
                _waveIndex = parentWave.WaveIndex,
            };
            if (parentWave is WaveData_Enemies enemy)
                e.EventIndex = enemy.EventIndex;
            return e;
        }
    }

    public class WaveData_ClickGambleBeforeBattle : IWaveData
    {
        public MapLevelID _MapLevelId;
        public int _EnermyIndex;
        public FsBattleWaveType WaveType => FsBattleWaveType.ClickGambleBeforeBattle;
        public int _RandSeed;
        public int RandSeed => _RandSeed;
        public MapLevelID MapLevelId => _MapLevelId;

        public int _waveIndex;
        public int WaveIndex => _waveIndex;

        
        public static int WaveIndexOffset = 5312;
        public static int InnerIndexOffset = 1358;

        static public WaveData_ClickGambleBeforeBattle Create(MapLevelID mapLevelId, int enermyIndex, int waveIndex)
        {
            return new WaveData_ClickGambleBeforeBattle()
            {
                _MapLevelId = mapLevelId,
                _EnermyIndex = enermyIndex,
                _waveIndex = waveIndex,
                _RandSeed = P10WaveSeedProvider.Resolve(P10WaveSeedKind.ClickGambleBeforeBattle, mapLevelId, waveIndex, enermyIndex, () => ( System.DateTime.Now.Millisecond + System.DateTime.Now.Second * 1000 + (int)mapLevelId.Value * 11 + WaveIndexOffset + waveIndex * InnerIndexOffset + enermyIndex ), 10000),
            };
        }

        /// <summary>
        /// 从父 WaveData 继承 MapLevelId、WaveIndex、RandSeed 创建战前赌博波次
        /// </summary>
        static public WaveData_ClickGambleBeforeBattle CreateByParent(IWaveData parentWave, int enermyIndex)
        {
            return new WaveData_ClickGambleBeforeBattle()
            {
                _MapLevelId = parentWave.MapLevelId,
                _EnermyIndex = enermyIndex,
                _waveIndex = parentWave.WaveIndex,
                _RandSeed = parentWave.RandSeed,
            };
        }
    }

    /// <summary>
    /// P10战斗事件波次数据
    /// </summary>
    public class WaveData_P10BattleEvent : IWaveData
    {
        private MapLevelID _MapLevelId;
        private BattleWaveEventID _EventIndex;
        private int _WaveIndex;
        public P10BattleEventMechanismType MechanismType;
        public int EventLayerId;
        public FsBattleWaveType WaveType => FsBattleWaveType.P10Event;
        private int _RandSeed;
        public int RandSeed => _RandSeed;
        public MapLevelID MapLevelId => _MapLevelId;
        public BattleWaveEventID EventIndex => _EventIndex;
        public int WaveIndex => _WaveIndex;

        /// <summary>
        /// 本事件是否经过“上锁文件”品质抽取。抽中的品质会同时用于开锁表现和最终三选一，
        /// 避免事件表的门槛品质与运行时奖励品质不一致。
        /// </summary>
        public bool HasLockedRarity;
        public BattleRarity LockedRarity = BattleRarity.Common;

        /// <summary>
        /// 怪物波次 index —— 本局第 N 场怪物战（0 起），仅 MechanismType == Battle 的事件波会被编号。
        /// 在 BattleStart 构建波次时一次性分配（P10StageWaveBuilder.AssignMonsterWaveIndex），
        /// 是该轮事件所产出的怪物波取经验的唯一索引（见 AfterFightService_Default）。
        /// -1 = 未赋值（例如不经 BattleStart 构建的运行期插入波，会从父波继承）。
        /// </summary>
        public int MonsterWaveIndex = -1;

        /// <summary>按钮描述文本（已本地化），用于 NextWaveButton Active 状态展示</summary>
        public string ButtonDesc;

        /// <summary>按钮进行中文本（已本地化），用于 NextWaveButton Inactive 状态展示</summary>
        public string ButtonRunning;

        /// <summary>事件组 Id（P10BattleEvent.Id）；0 = 手填/直插事件，没有事件组开关。</summary>
        public int EventGroupId;

        /// <summary>
        /// 事件组「显示稀有度升级按钮」：0=强制关 / 1=自动 / 2=强制开。
        /// 仅事件组路径会写入；手填事件保持 0（不播）。
        /// </summary>
        public int DisplayRarityMode;

        /// <summary>
        /// 本次事件抽取时的作用域（0=不控制 1=主线 2=大世界地图）。
        /// 仅事件组两阶段选择写入；手填/直插事件保持 Any。
        /// </summary>
        public P10EventScope EventScope;

        public static WaveData_P10BattleEvent Create(
            MapLevelID mapLevelId,
            int waveIndex,
            P10BattleEventMechanismType mechanismType,
            BattleWaveEventID eventIndex,
            int eventLayerId,
            int randSeed,
            string buttonDesc = null,
            string buttonRunning = null)
        {
            return new WaveData_P10BattleEvent
            {
                _MapLevelId = mapLevelId,
                _EventIndex = eventIndex,
                _WaveIndex = waveIndex,
                MechanismType = mechanismType,
                EventLayerId = eventLayerId,
                _RandSeed = randSeed,
                ButtonDesc = buttonDesc,
                ButtonRunning = buttonRunning,
            };
        }
    }

    /// <summary>
    /// RollNext 波次数据 —— 在每个 P10Event 前插入，预览即将发生的事件
    /// </summary>
    public class WaveData_RollNext : IWaveData
    {
        private MapLevelID _MapLevelId;
        private int _WaveIndex;
        /// <summary>包裹的 P10 事件波次数据</summary>
        public WaveData_P10BattleEvent P10EventData;

        public FsBattleWaveType WaveType => FsBattleWaveType.RollNext;
        public MapLevelID MapLevelId => _MapLevelId;
        public int WaveIndex => _WaveIndex;
        public int RandSeed => P10EventData?.RandSeed ?? 0;

        public static WaveData_RollNext Create(MapLevelID mapLevelId, int waveIndex, WaveData_P10BattleEvent p10EventData)
        {
            return new WaveData_RollNext
            {
                _MapLevelId = mapLevelId,
                _WaveIndex = waveIndex,
                P10EventData = p10EventData,
            };
        }
    }

    /// <summary>
    /// WaitNext 波次数据 —— 在每个 P10Event 前插入，通过 BattleCommonUIBotButton 等待玩家确认
    /// </summary>
    public class WaveData_P10Battle_WaitNext : IWaveData
    {
        private MapLevelID _MapLevelId;
        private int _WaveIndex;
        /// <summary>包裹的 P10 事件波次数据</summary>
        public WaveData_P10BattleEvent P10EventData;

        public FsBattleWaveType WaveType => FsBattleWaveType.WaitNext;
        public MapLevelID MapLevelId => _MapLevelId;
        public int WaveIndex => _WaveIndex;
        public int RandSeed => P10EventData?.RandSeed ?? 0;

        public static WaveData_P10Battle_WaitNext Create(MapLevelID mapLevelId, int waveIndex, WaveData_P10BattleEvent p10EventData)
        {
            return new WaveData_P10Battle_WaitNext
            {
                _MapLevelId = mapLevelId,
                _WaveIndex = waveIndex,
                P10EventData = p10EventData,
            };
        }
    }

    /// <summary>
        /// DisplayRarity 波次数据 —— 在 WaitNext 之后、P10Event 之前插入。
        /// 只用于能够把抽中品质传递给最终三选一的固定品质 Stat 事件。
    /// </summary>
    public class WaveData_DisplayRarity : IWaveData
    {
        private MapLevelID _MapLevelId;
        private int _WaveIndex;
        public WaveData_P10BattleEvent P10EventData;

        // 演出/转盘显示的稀有度 = 事件行自己的 Rarity（不再随机抽 4/5/6）。
        public BattleRarity Rarity;

        public FsBattleWaveType WaveType => FsBattleWaveType.DisplayRarity;
        public MapLevelID MapLevelId => _MapLevelId;
        public int WaveIndex => _WaveIndex;
        public int RandSeed => P10EventData?.RandSeed ?? 0;
        public int EventGroupId => P10EventData?.EventGroupId ?? 0;
        public P10EventScope EventScope => P10EventData?.EventScope ?? P10EventScope.Any;

        public P10BattleEventMechanismType MechanismType =>
            P10EventData?.MechanismType ?? P10BattleEventMechanismType.None;
        public BattleWaveEventID EventIndex =>
            P10EventData?.EventIndex ?? new BattleWaveEventID(0);

        public static WaveData_DisplayRarity Create(MapLevelID mapLevelId, int waveIndex,
            WaveData_P10BattleEvent p10EventData, BattleRarity rarity)
        {
            return new WaveData_DisplayRarity
            {
                _MapLevelId = mapLevelId,
                _WaveIndex = waveIndex,
                P10EventData = p10EventData,
                Rarity = rarity,
            };
        }

        /// <summary>
        /// 是否插入 DisplayRarity 波（事件组开关 + 事件稀有度）。
        /// - mode 0：强制关 → 永不插；
        /// - mode 2：强制开 → 事件行有效就插（允许 R1/R2，展示事件自身稀有度）；
        /// - mode 1：自动 → 事件行 Rarity >= Rare(3) 才插（R1/R2 不插）。
        /// 不再限定 MechanismType；不再抽 4/5/6、不再写 HasLockedRarity。
        /// </summary>
        public static bool ResolveInsert(int displayRarityMode, FsP10BattleEventData eventData)
        {
            if (eventData == null)
                return false;

            int rarity = (int)eventData.Rarity;
            if (rarity < (int)BattleRarity.Common || rarity > (int)BattleRarity.Mythic)
            {
                UnityEngine.Debug.LogWarning(
                    $"[DisplayRarity] 事件稀有度非法：EventId={eventData.Id}, Key={eventData.Key}, Rarity={rarity}，跳过品质演出");
                return false;
            }

            switch (displayRarityMode)
            {
                case 0:
                    return false;
                case 2:
                    return true;
                default:
                    return rarity >= (int)BattleRarity.Rare;
            }
        }
    }
}
