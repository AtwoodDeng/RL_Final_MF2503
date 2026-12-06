using System;
using System.Collections.Generic;
using Game.Hotfix;
using UnityEngine;
using GameFramework.Event;
using System.Linq;

namespace FrameSyncBattle
{
    #region Battle Wave Result

    /// <summary>
    /// 波次结果队伍枚举
    /// </summary>
    public enum FsBattleWave_Team
    {
        None = 0,
        PlayerTeam = 1,
        EnermyTeam = 2,
    }

    /// <summary>
    /// 波次处理结果类型枚举
    /// </summary>
    public enum FsBattleWave_ResultType
    {
        None = 0,              // 继续处理，无结果
        BattleResult = 1,      // 战斗结果（胜负）
        FinishEventInteract = 3,// 事件交互完成
        NextWave = 4,          // 进入下一波次

        Error = 99,            // 错误
    }

    /// <summary>
    /// 波次处理结果
    ///
    /// Processor每帧返回此结果，由ProcessorHelper处理：
    /// - hasResult: 是否产生了有意义的结果
    /// - resultType: 结果类型（战斗胜利/失败/事件完成/进入下一波）
    /// - winTeam: 胜利队伍（用于BattleResult类型）
    ///
    /// 使用静态工厂方法创建：
    /// - NoResult(): 继续处理
    /// - BattlePlayerWinResult(): 玩家胜利
    /// - BattleEnemyWinResult(): 敌人胜利
    /// - FinishEventInteract(): 事件交互完成
    /// - NextWave(): 进入下一波
    /// - ErrorResult(): 错误
    /// </summary>
    public class FsBattleWaveProcessResult
    {
        /// <summary>
        /// 是否有结果（true=产生了需要处理的结果）
        /// </summary>
        public bool hasResult;

        /// <summary>
        /// 结果类型
        /// </summary>
        public FsBattleWave_ResultType resultType;

        /// <summary>
        /// 胜利队伍
        /// </summary>
        public FsBattleWave_Team winTeam;

        /// <summary>
        /// 创建错误结果
        /// </summary>
        public static FsBattleWaveProcessResult ErrorResult()
        {
            return new FsBattleWaveProcessResult()
            {
                hasResult = true,
                resultType = FsBattleWave_ResultType.Error,
                winTeam = FsBattleWave_Team.None
            };
        }

        /// <summary>
        /// 创建无结果（继续处理）
        /// </summary>
        public static FsBattleWaveProcessResult NoResult()
        {
            return new FsBattleWaveProcessResult()
            {
                hasResult = false,
                resultType = FsBattleWave_ResultType.None,
                winTeam = FsBattleWave_Team.None
            };
        }

        /// <summary>
        /// 创建战斗结果
        /// </summary>
        /// <param name="winTeam">胜利队伍</param>
        public static FsBattleWaveProcessResult GetWinResult(FsBattleWave_Team winTeam)
        {
            return new FsBattleWaveProcessResult()
            {
                hasResult = true,
                resultType = FsBattleWave_ResultType.BattleResult,
                winTeam = winTeam
            };
        }

        /// <summary>
        /// 创建玩家胜利结果
        /// </summary>
        public static FsBattleWaveProcessResult BattlePlayerWinResult()
        {
            return GetWinResult(FsBattleWave_Team.PlayerTeam);
        }

        /// <summary>
        /// 创建敌人胜利结果
        /// </summary>
        public static FsBattleWaveProcessResult BattleEnemyWinResult()
        {
            return GetWinResult(FsBattleWave_Team.EnermyTeam);
        }

        /// <summary>
        /// 创建事件交互完成结果
        /// </summary>
        public static FsBattleWaveProcessResult FinishEventInteract()
        {
            return new FsBattleWaveProcessResult()
            {
                hasResult = true,
                resultType = FsBattleWave_ResultType.FinishEventInteract,
                winTeam = FsBattleWave_Team.None
            };
        }

        /// <summary>
        /// 创建进入下一波次结果
        /// </summary>
        public static FsBattleWaveProcessResult NextWave()
        {
            return new FsBattleWaveProcessResult()
            {
                hasResult = true,
                resultType = FsBattleWave_ResultType.NextWave,
                winTeam = FsBattleWave_Team.None
            };
        }
    }

    #endregion

    #region Battle Wave Data List 
    /// <summary>
    /// 波次数据的处理类，维护一个波次数据列表 List<IWaveData> 和 当前波次索引currentWaveIndex
    /// 通过NextWave() 进行波次数据更新，current Index 指向 list 末尾下一个位置时停止更新
    /// NextWave() 会调用注册了OnWaveChange事件的函数
    /// TODO: 波次数据变成动态
    /// </summary>
    public class FsBattleWaveDataList
    {
        private List<IWaveData> waveDatas = new();

        private List<IWaveData> addWaveDatas = new();
        private int currentWaveIndex = 0;
        private int _totalWaveCount;
        public FsBattleWaveDataList( List<IWaveData> wavedata )
        {
            waveDatas = new List<IWaveData>(wavedata);
            currentWaveIndex = 0;
            _totalWaveCount = 0;
            foreach (var wave in waveDatas)
            {
                if (wave is WaveData_P10BattleEvent )
                {
                    _totalWaveCount++;
                }
            }
        }

        public int TotalWaveCount => _totalWaveCount;
        public int CurrentWaveIndex => GetCurrentWaveData()?.WaveIndex??0;
        public WaveData_Enemies FirstEnermyWave {
            get{
                if ( waveDatas == null ) 
                {
                    UnityEngine.Debug.LogError("waveDatas is null");
                    return null;
                }
                var wave = waveDatas.FirstOrDefault(x=>x.WaveType == FsBattleWaveType.Enemies);
                if ( wave != null )
                {
                    return wave as WaveData_Enemies;
                }
                return null;
            }
        }
        
        public MapLevelBattleType BattleType => FirstEnermyWave?.BattleType ?? MapLevelBattleType.None;

        public List<long> MapLevelIds()
        {
            var result = new List<long>();

            for ( int i = 0 ; i < waveDatas.Count; ++ i )
            {
                if ( waveDatas[i].WaveType == FsBattleWaveType.Enemies)
                {
                    result.Add( (waveDatas[i] as WaveData_Enemies)?._MapLevelId.Value ?? 0);
                }
            }

            return result;
        }
        public void Clear()
        {
            waveDatas.Clear();
            waveDatas = null;
            currentWaveIndex = 0;
            _totalWaveCount = 0;
        }

        public IWaveData GetCurrentWaveData()
        {
            return GetWaveData(currentWaveIndex);
        }

        public IWaveData GetWaveData(int index)
        {
            if (index < waveDatas.Count && index >= 0 )
            {
                return waveDatas[index];
            }
            return null;
        }

        /// <summary>
        /// 判断一个波次是否为敌人波次（WaveData_Enemies 或 P10BattleEvent Battle 类型）
        /// </summary>
        private bool IsEnemyWave(IWaveData wave)
        {
            if (wave is WaveData_Enemies) return true;
            if (wave is WaveData_P10BattleEvent p10 && p10.MechanismType == P10BattleEventMechanismType.Battle) return true;
            return false;
        }

        /// <summary>
        /// 获取波次列表中最后一个敌人波次数据
        /// 敌人波次 = WaveData_Enemies 或 WaveData_P10BattleEvent(MechanismType == Battle)
        /// </summary>
        /// <returns>最后一个敌人波次数据，如果没有敌人波次则返回null</returns>
        public IWaveData GetLastEnemyWave()
        {
            for (int i =  waveDatas.Count - 1 ; i >= 0 ; i--)
            {
                if (IsEnemyWave(waveDatas[i]))
                {
                    return waveDatas[i];
                }
            }
            return null;
        }

        /// <summary>
        /// 获取最后一个敌人波次的 WaveIndex
        /// </summary>
        public int GetLastEnemyWaveIndex()
        {
            var last = GetLastEnemyWave();
            if (last is WaveData_Enemies enemyWave)
                return enemyWave.WaveIndex;
            if (last is WaveData_P10BattleEvent p10Wave)
                return p10Wave.WaveIndex;
            return -1;
        }

        /// <summary>
        /// 判断是否为 P10BattleEvent 波次
        /// </summary>
        public bool IsP10BattleEventWave(IWaveData wave)
        {
            return wave is WaveData_P10BattleEvent;
        }

        /// <summary>
        /// 获取波次列表中最后一个 P10BattleEvent 波次
        /// </summary>
        public WaveData_P10BattleEvent GetLastBattleEventWave()
        {
            for (int i = waveDatas.Count - 1; i >= 0; i--)
            {
                if (IsP10BattleEventWave(waveDatas[i]))
                {
                    return waveDatas[i] as WaveData_P10BattleEvent;
                }
            }
            return null;
        }

        /// <summary>
        /// 获取最后一个 P10BattleEvent 波次的 WaveIndex
        /// </summary>
        public int GetLastBattleEventWaveIndex()
        {
            var last = GetLastBattleEventWave();
            return last != null ? last.WaveIndex : -1;
        }

        public void AddWave( IWaveData data )
        {
            addWaveDatas.Add(data);

        }

        public void ApplyAddWave( )
        {
            if ( addWaveDatas.Count == 0 )
            {
                return;
            }

            waveDatas.InsertRange(currentWaveIndex + 1 , addWaveDatas);
            addWaveDatas.Clear();
        }
        
        public bool HasNextWave()
        {
            return currentWaveIndex < waveDatas.Count - 1;
        }

        public bool IsFinalWave()
        {
            return currentWaveIndex == waveDatas.Count - 1;
        }

        public void ProcessNextWaveIndexOnly()
        {
            ApplyAddWave();
            currentWaveIndex++;
        }

        public void SetToFinalWave()
        {
            currentWaveIndex = waveDatas.Count - 1;
        }


        public void Init()
        {
            currentWaveIndex = 0;
        }

        public int GetTotalWaveCount()
        {
            return _totalWaveCount;
        }
        //排除事件后当前 正在进行的战斗波次
        public int GetBattleFightWaveCount()
        {
            var battleEnemyWave=0;
            // 统计已完成的战斗波次
            for (int i = 0; i < currentWaveIndex; i++)
            {
                if (waveDatas[i] is WaveData_Enemies)
                {
                    battleEnemyWave++;
                }
            }
            // 如果当前正在进行的波次也是战斗波次，也要统计进去
            if (currentWaveIndex < waveDatas.Count && waveDatas[currentWaveIndex] is WaveData_Enemies)
            {
                battleEnemyWave++;
            }
            return battleEnemyWave;
        }
        

        public int GetP10BattleEventWaveCount()
        {
            var p10EventWave=0;
            for (int i = 0; i < currentWaveIndex; i++)
            {
                if (waveDatas[i] is WaveData_P10BattleEvent)
                {
                    p10EventWave++;
                }
            }
            return p10EventWave;
        }


        public void InsertWaveAtFront( IWaveData data )
        {
            waveDatas.Insert(0, data);
        }
        public void InsertWaveAtEnd( IWaveData data )
        {
            waveDatas.Add(data);
        }

        public void PrintWaveList()
        {
            var waveTypes = waveDatas.Select(x=> $"{x.WaveType}").ToList();
            waveTypes[currentWaveIndex] = $"[{waveTypes[currentWaveIndex]}]";
        }

        public WaveData_Enemies GetNearestEnemyWave()
        {
            if (waveDatas == null) return null;

            var current = GetCurrentWaveData();

            // 1. 当前就是怪物波，直接显示当前怪物。
            if (current is WaveData_Enemies currentEnemy)
            {
                return currentEnemy;
            }

            // 2. 优先检查待插入波次。
            // addWaveDatas 会在下一次切换波次时插入到当前位置后面，所以它才是真正最近的“下一波”。
            if (addWaveDatas != null && addWaveDatas.Count > 0)
            {
                for (int i = 0; i < addWaveDatas.Count; i++)
                {
                    if (addWaveDatas[i] is WaveData_Enemies pendingEnemy)
                    {
                        return pendingEnemy;
                    }
                }
            }

            // 3. 再从已经正式进入波次列表的数据中向后找最近怪物。
            for (int i = currentWaveIndex + 1; i < waveDatas.Count; i++)
            {
                if (waveDatas[i] is WaveData_Enemies nextEnemy)
                {
                    return nextEnemy;
                }
            }

            // 4. 后面没有怪物，则显示上一波最近的怪物。
            for (int i = currentWaveIndex - 1; i >= 0; i--)
            {
                if (waveDatas[i] is WaveData_Enemies previousEnemy)
                {
                    return previousEnemy;
                }
            }

            return null;
        }
        public IWaveData GetNearestCombatWave()
        {
            if (waveDatas == null) return null;

            var current = GetCurrentWaveData();

            // 当前本身就是战斗波。
            if (IsEnemyWave(current))
            {
                return current;
            }

            // 动态待插入波次会插入到当前波后面，因此优先级最高。
            if (addWaveDatas != null && addWaveDatas.Count > 0)
            {
                for (int i = 0; i < addWaveDatas.Count; i++)
                {
                    if (IsEnemyWave(addWaveDatas[i]))
                    {
                        return addWaveDatas[i];
                    }
                }
            }

            // 优先寻找后面的下一场战斗。
            for (int i = currentWaveIndex + 1; i < waveDatas.Count; i++)
            {
                if (IsEnemyWave(waveDatas[i]))
                {
                    return waveDatas[i];
                }
            }

            // 后面已经没有战斗，则寻找上一场战斗。
            for (int i = currentWaveIndex - 1; i >= 0; i--)
            {
                if (IsEnemyWave(waveDatas[i]))
                {
                    return waveDatas[i];
                }
            }

            return null;
        }
    }

    #endregion

    #region Battle Wave Processor Helper

    /// <summary>
    /// 波次Processor管理器
    ///
    /// 核心职责：
    /// - 管理波次数据列表（FsBattleWaveDataList）
    /// - 根据WaveData类型创建对应的Processor
    /// - 驱动当前Processor执行
    /// - 处理波次切换和结束逻辑
    ///
    /// 架构：
    /// FsBattleLogic → FsBattleWaveProcessorHelper → IFsBattleWaveProcessor → FsBattleWave_StateManager → FsBattleWave_State
    ///
    /// 使用方式：
    /// - 构造函数中初始化波次数据
    /// - ProcessFrame()每帧调用驱动Processor
    /// - DealProcesserResult()处理Processor返回的结果
    /// </summary>
    public class FsBattleWaveProcessorHelper
    {
        /// <summary>
        /// 所属的战斗逻辑实例
        /// </summary>
        private FsBattleLogic Owner;

        /// <summary>
        /// 波次数据列表管理器
        /// </summary>
        private FsBattleWaveDataList fsBattleWaveDataList;

        /// <summary>
        /// 大地图数据
        /// </summary>
        private BigMapData bigMapData;

        /// <summary>
        /// 获取当前波次数据
        /// </summary>
        public IWaveData GetCurrentWaveData()=> fsBattleWaveDataList.GetCurrentWaveData();

        public IWaveData GetNearestCombatWave()
        {
            return fsBattleWaveDataList.GetNearestCombatWave();
        }

        /// <summary>
        /// 构造函数
        ///
        /// - 初始化波次数据列表
        /// - 在波次列表头部插入AllBegin系统波次
        /// - 触发第一个波次的Processor创建
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="bigMapData">大地图数据</param>
        /// <param name="waveDataList">波次数据列表</param>
        public FsBattleWaveProcessorHelper( FsBattleLogic battle , BigMapData bigMapData, List<IWaveData> waveDataList)
        {
            Owner = battle;
            this.bigMapData = new BigMapData(bigMapData);
            m_currentProcessor = null;
            fsBattleWaveDataList = new FsBattleWaveDataList(waveDataList);
            fsBattleWaveDataList.InsertWaveAtFront(WaveData_System.Create(FsBattleWaveSystemType.AllBegin));
            fsBattleWaveDataList.Init();

            OnWaveDataChange(null, fsBattleWaveDataList.GetCurrentWaveData());
            // GameEntry.Event.Fire(this, BattleWaveEventArgs.Create(fsBattleWaveDataList.GetP10BattleEventWaveCount(), 0));
        }

        /// <summary>
        /// 获取关卡ID列表
        /// </summary>
        public List<long> GetMapLevelIds() => fsBattleWaveDataList.MapLevelIds();

        /// <summary>
        /// 当前活跃的Processor
        /// </summary>
        private IFsBattleWaveProcessor m_currentProcessor;

        /// <summary>
        /// 当前Processor访问器
        /// </summary>
        public IFsBattleWaveProcessor CurrentProcessor => m_currentProcessor;

        /// <summary>
        /// 总波次数
        /// </summary>
        public int TotalWave => fsBattleWaveDataList.TotalWaveCount;

        /// <summary>
        /// 当前波次索引
        /// </summary>
        public int CurrentWaveIndex => fsBattleWaveDataList.CurrentWaveIndex;

        /// <summary>
        /// 显示用当前波次序号（1-based），仅用于 UI 文本 / 进度条展示。
        /// 由当前波次数据的 WaveIndex + 1 得到；System / Upgrade 等 WaveIndex &lt; 0 的
        /// 过渡波次返回 0，UI 约定 0 = 不更新显示（避免开局出现 -1）。
        /// 逻辑判断（isFirst / isBoss 等 0-based 比较）请继续使用 CurrentWaveIndex。
        /// </summary>
        public int DisplayWaveIndex => GetDisplayWaveIndex(GetCurrentWaveData());

        /// <summary>
        /// 显示用总波次数（1-based 语境下的总数）
        /// </summary>
        public int DisplayTotalWave => TotalWave;

        /// <summary>
        /// 由波次数据计算显示序号：WaveIndex &lt; 0 → 0，否则 WaveIndex + 1
        /// </summary>
        public static int GetDisplayWaveIndex(IWaveData wave) => wave?.WaveIndex >= 0 ? wave.WaveIndex + 1 : 0;

        /// <summary>
        /// 获取排除事件后的战斗波次计数
        /// </summary>
        public int GetBattleFightWaveCount() => fsBattleWaveDataList.GetBattleFightWaveCount();

        /// <summary>
        /// 获取P10战斗事件波次计数
        /// </summary>
        public int GetP10BattleEventWaveCount() => fsBattleWaveDataList.GetP10BattleEventWaveCount();

        /// <summary>
        /// 战斗类型
        /// </summary>
        public MapLevelBattleType BattleType => fsBattleWaveDataList.BattleType;

        /// <summary>
        /// 大地图ID
        /// </summary>
        public int BigMapId => bigMapData.BigMapId;

        /// <summary>
        /// 强制结束所有波次（玩家失败时调用）
        /// </summary>
        public void KillAllWaves()
        {
            fsBattleWaveDataList.SetToFinalWave();
            OnWaveDataChange(GetCurrentWaveData(), null);
        }

        /// <summary>
        /// 添加波次到待插入队列，会在下一波次切换时生效
        /// </summary>
        public void AddWave(IWaveData waveData)
        {
            fsBattleWaveDataList.AddWave(waveData);
        }

        /// <summary>
        /// 完成队列的插入
        /// </summary>
        public void ApplyAddWave()
        {
            fsBattleWaveDataList.ApplyAddWave();
            fsBattleWaveDataList.PrintWaveList();
        }

        /// <summary>
        /// 检查指定的敌人波次数据是否为波次列表中最后一个敌人波次
        /// </summary>
        /// <param name="enermyData">要检查的敌人波次数据</param>
        /// <returns>如果是列表中最后一个敌人波次返回true，否则返回false</returns>
        public bool IsFinalEnermy(WaveData_Enemies enermyData)
        {
            if (enermyData == null)
            {
                Debug.LogWarning("[IsFinalEnermy] enermyData is null, return false");
                return false;
            }

            var lastEnemy = fsBattleWaveDataList.GetLastEnemyWave();
            if (lastEnemy == null)
            {
                return false;
            }

            int lastEnemyWaveIndex = fsBattleWaveDataList.GetLastEnemyWaveIndex();
            bool isFinal = lastEnemyWaveIndex == enermyData.WaveIndex;
            return isFinal;
        }

        /// <summary>
        /// 检查当前敌人波次对应的 P10BattleEvent 是否为波次列表中最后一个 P10BattleEvent
        /// </summary>
        public bool IsLastP10BattleEvent(WaveData_Enemies enermyData)
        {
            if (enermyData == null)
            {
                Debug.LogWarning("[IsLastP10BattleEvent] enermyData is null, return false");
                return false;
            }

            var lastBattleEvent = fsBattleWaveDataList.GetLastBattleEventWave();
            if (lastBattleEvent == null)
            {
                return false;
            }

            int lastBattleEventWaveIndex = fsBattleWaveDataList.GetLastBattleEventWaveIndex();
            bool isLast = lastBattleEventWaveIndex == enermyData.WaveIndex;
            return isLast;
        }

        /// <summary>
        /// 处理进入下一波次
        ///
        /// - 如果还有下一波次，切换到下一波次数据并创建新的Processor
        /// - 如果是最后一波，标记最终波次并结束
        ///
        /// </summary>
        /// <returns>是否成功进入下一波次</returns>
        public bool ProcessNextWave()
        {
            var previousWaveData = fsBattleWaveDataList.GetCurrentWaveData();

            if ( fsBattleWaveDataList.HasNextWave() )
            {
                fsBattleWaveDataList.ProcessNextWaveIndexOnly();

                var nextWaveData = fsBattleWaveDataList.GetCurrentWaveData();
                OnWaveDataChange(previousWaveData, nextWaveData);
                return true;

            }else if ( fsBattleWaveDataList.IsFinalWave() && m_currentProcessor != null )
            {
                OnFinalWave(previousWaveData);
                return false;
            }

            return false;
        }


        /// <summary>
        /// 波次数据变化时的处理
        ///
        /// - 结束旧的Processor
        /// - 根据新的WaveData创建新的Processor
        /// - 初始化新的Processor
        /// </summary>
        /// <param name="oldWave">旧的波次数据</param>
        /// <param name="newWave">新的波次数据</param>
        public void OnWaveDataChange(IWaveData oldWave, IWaveData newWave)
        {
            // 流程耗时：收尾旧波 + 起算新波（纯旁路）
            FsBattleFlowTimer.OnWaveChange(Owner, oldWave, newWave);

            if ( m_currentProcessor != null )
            {
                m_currentProcessor.EndProcessor( Owner);
            }

            m_currentProcessor = GenerateProcessorByWaveData(newWave);

            if ( m_currentProcessor != null)
            {
                m_currentProcessor.InitProcessor( newWave , Owner );
            }
        }

        /// <summary>
        /// 最终波次结束处理
        ///
        /// 结束当前Processor并清空引用
        /// </summary>
        /// <param name="oldWave">旧的波次数据</param>
        public void OnFinalWave( IWaveData oldWave )
        {
            // 流程耗时：波次链结束，收尾最后一波（纯旁路）
            FsBattleFlowTimer.OnWaveChange(Owner, oldWave, null);

            if ( m_currentProcessor != null )
            {
                m_currentProcessor.EndProcessor(Owner);
            }

            m_currentProcessor = null;
        }

        /// <summary>
        /// 驱动当前Processor处理一帧
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="cmd">当前帧命令</param>
        /// <returns>Processor返回的处理结果</returns>
        public FsBattleWaveProcessResult ProcessFrame( FsBattleLogic battle, FsCmd cmd)
        {
            if ( m_currentProcessor == null )
            {
                return FsBattleWaveProcessResult.ErrorResult();
            }
            return m_currentProcessor.ProcessFrame(battle, cmd);
        }


        /// <summary>
        /// 清空并释放所有资源
        /// </summary>
        public void Clear()
        {
            // clean current processor
            OnFinalWave(null);
            fsBattleWaveDataList.Clear();
            fsBattleWaveDataList = null;

            Owner = null;
        }


        /// <summary>
        /// 根据WaveData类型创建对应的Processor
        ///
        /// 波次类型到Processor的映射：
        /// - FsBattleWaveType.Enemies → FsBattleWave_Fight_ProcessorV2（战斗）
        /// - FsBattleWaveType.Events:
        ///   - Drop → FsBattleWave_DropEvent_Processor（掉落）
        ///   - BuffSelect → FsBattleWave_BuffEvent_Processor（Buff选择）
        ///   - SkillSelect → FsBattleWave_SkillSelection_Processor（技能选择）
        ///   - Chest → FsBattleWave_Chest_Processor（宝箱）
        ///   - default → FsBattleWave_DefaultEvent_Processor
        /// - FsBattleWaveType.System:
        ///   - AllBegin → FsBattleWave_AllBegin_Processor
        ///   - AllFinishPlayerWin → FsBattleWave_Processor_AllFinish_PlayerWin
        ///   - AllFinishEnermyWin → FsBattleWave_Processor_AllFinish_EnermyWin
        ///   - default → FsBattleWave_AllFinish_Processor
        /// </summary>
        /// <param name="wave">波次数据</param>
        /// <returns>对应的Processor实例</returns>
        public static IFsBattleWaveProcessor GenerateProcessorByWaveData( IWaveData wave)
        {
            if ( wave == null ) // find an empty wave
            {
                return null;
            }

            if ( wave.WaveType == FsBattleWaveType.Enemies )
            {
                // return new FsBattleWave_FightProcessor();
                return new FsBattleWave_Fight_ProcessorV2();
            }
            // else if (wave.WaveType == FsBattleWaveType.Events)
            // {
            //     var eventID = ((WaveData_Events)wave).EventId;
            //     var eventType = BattleEventUtility.GetWaveEventType(eventID);

            //     switch( eventType )
            //     {
            //         case BattleWaveEventType.Drop:
            //             return new FsBattleWave_DropEvent_Processor();
            //         case BattleWaveEventType.BuffSelect:
            //             return new FsBattleWave_BuffEvent_Processor();
            //         case BattleWaveEventType.SkillSelect:
            //             return new FsBattleWave_SkillSelection_Processor();
            //         case BattleWaveEventType.Chest:
            //             return new FsBattleWave_Chest_Processor();
            //         default:
            //             return new FsBattleWave_DefaultEvent_Processor();
            //     }
            // }
            else if ( wave.WaveType == FsBattleWaveType.System)
            {
                var systemType = ((WaveData_System)wave).systemType;
                switch( systemType )
                {
                    case FsBattleWaveSystemType.AllBegin:
                        return new FsBattleWave_AllBegin_Processor();
                    case FsBattleWaveSystemType.AllFinishPlayerWin:
                        return new FsBattleWave_Processor_AllFinish_PlayerWin();
                    case FsBattleWaveSystemType.AllFinishEnermyWin:
                        return new FsBattleWave_Processor_AllFinish_EnermyWin();
                    default:
                        return new FsBattleWave_AllFinish_Processor();
                }
            }else if ( wave.WaveType == FsBattleWaveType.Upgrade)
            {
                var UpgradeData = (WaveData_Upgrade)wave;

                switch( UpgradeData.upgradeType )
                {
                    case BattleWaveUpgradeType.DefaultUpgrade:
                        return new FsBattleWave_DefaultUpgrade_Processor();
                    case BattleWaveUpgradeType.ExpUpgrade:
                        return new FsBattleWave_ExpUpgrade_Processor();
                    case BattleWaveUpgradeType.TicketBoxUpgrade:
                        return new FsBattleWave_TicketBoxUpgrade_Processor();
                    case BattleWaveUpgradeType.DebugUpgrade:
                        return new FsBattleWave_Debug_Processor();
                    default:
                        return new FsBattleWave_ExpUpgrade_Processor();
                }
            }else if ( wave.WaveType == FsBattleWaveType.AfterBattleDrop )
            {
                return new FsBattleWave_AfterBattleDrop_Processor();
            }else if ( wave.WaveType == FsBattleWaveType.ClickGambleBeforeBattle )
            {
                return new FsBattleWave_ClickGambleBeforeBattle_Processor();
            }else if (wave.WaveType == FsBattleWaveType.P10Event)
            {
                var p10Event = (WaveData_P10BattleEvent)wave;
                switch (p10Event.MechanismType)
                {
                    case P10BattleEventMechanismType.Battle:
                        return new FsBattleWave_P10BattleEvent_Fight_Processor();
                    case P10BattleEventMechanismType.Adventure:
                        return new FsBattleWave_P10BattleEvent_Adventure_Processor();
                    case P10BattleEventMechanismType.Stat:
                        return new FsBattleWave_P10BattleEvent_Stat_Processor();
                    case P10BattleEventMechanismType.Loot:
                        return new FsBattleWave_P10BattleEvent_Loot_Processor();
                    case P10BattleEventMechanismType.Scout:
                        return new FsBattleWave_P10BattleEvent_Scout_Processor();
                    case P10BattleEventMechanismType.Pact:
                        return new FsBattleWave_P10BattleEvent_Pact_Processor();
                    case P10BattleEventMechanismType.Mining:
                        return new FsBattleWave_P10BattleEvent_Mining_Processor();
                    case P10BattleEventMechanismType.Combo:
                        return new FsBattleWave_P10BattleEvent_Combo_Processor();
                    case P10BattleEventMechanismType.None:
                        return new FsBattleWave_DefaultEvent_Processor();
                    default:
                        Debug.LogError($"[P10BattleEvent] 未知的 MechanismType: {p10Event.MechanismType}");
                        return new FsBattleWave_DefaultEvent_Processor();
                }
            }else if ( wave.WaveType == FsBattleWaveType.RollNext )
            {
                return new FsBattleWave_RollNextEvent_Processor();
            }else if ( wave.WaveType == FsBattleWaveType.WaitNext )
            {
                return new FsBattleWave_P10Battle_WaitNext_Processor();
            }else if ( wave.WaveType == FsBattleWaveType.DisplayRarity )
            {
                return new FsBattleWave_DisplayRarity_Processor();
            }else if ( wave.WaveType == FsBattleWaveType.Debug )
            {
                return new FsBattleWave_Debug_Processor();
            }
            else
            {
                return new FsBattleWave_Fight_ProcessorV2();
            }
        }

        #if UNITY_EDITOR
        public void DebugGUI()
        {

            var style = new GUIStyle();
            style.alignment = TextAnchor.UpperCenter;
            style.fontSize = FsBattleUnity.Instance.debugGUIFontSize;
            style.fontStyle = FontStyle.Bold;
            style.normal.textColor = Color.white; // 设置文字颜色为白色
            var screenPos = new Vector3(Screen.width / 2, 150f , 0.5f);

            var msg = CurrentProcessor?.GetDebugInfo();
            // 计算文本宽度，使Rect以screenPos.x为中心
            var textContent = new GUIContent(msg);
            var textSize = style.CalcSize(textContent);
            var rectWidth = Mathf.Max(300, textSize.x + 20); // 最小宽度200，加上一些边距
            var rectHeight = textSize.y + 10; // 文本高度加上一些边距
            var rectX = screenPos.x - rectWidth / 2; // 使矩形中心对齐到screenPos.x
            var rectY = screenPos.y;

            
            // 绘制黑色背景
            GUI.color = Color.Lerp( Color.yellow , Color.black , 0.7f);
            GUI.DrawTexture(new Rect(rectX, rectY, rectWidth, rectHeight), Texture2D.whiteTexture);

            // 绘制白色文字
            GUI.color = Color.white;
            GUI.Label(new Rect(rectX, rectY, rectWidth, rectHeight), msg, style);

        }
        #endif

        public WaveData_Enemies GetNearestEnemyWave()
        {
            return fsBattleWaveDataList.GetNearestEnemyWave();
        }

    }

    #endregion


    #region  Battle Wave Processor

    /// <summary>
    /// 波次Processor接口
    ///
    /// Processor负责管理一个波次（WaveData）的完整生命周期
    /// 每个Processor内部包含一个FSM来管理状态转换
    ///
    /// 注意：一个Processor可以处理多个同类的WaveData
    ///
    /// 接口方法：
    /// - InitProcessor: 初始化Processor
    /// - ProcessFrame: 每帧调用，处理波次逻辑
    /// - EndProcessor: 波次结束时调用
    /// - GetCurrentPhase: 获取当前所属的阶段
    /// - GetDebugInfo: 获取调试信息
    ///
    /// 可选接口（GameBlock相关）：
    /// - ProcessBlockFrame: 处理阻塞帧
    /// - StartGameBlock: 开始游戏块
    /// - FinishGameBlock: 结束游戏块
    /// </summary>
    public interface IFsBattleWaveProcessor
    {
        /// <summary>
        /// 初始化Processor
        /// </summary>
        /// <param name="data">波次数据</param>
        /// <param name="battle">战斗逻辑实例</param>
        public void InitProcessor( IWaveData data , FsBattleLogic battle );

        /// <summary>
        /// 处理一帧逻辑
        /// 返回FsBattleWaveProcessResult指示处理结果
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="cmd">当前帧命令</param>
        /// <returns>处理结果</returns>
        public FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd);

        /// <summary>
        /// 结束Processor，释放资源
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        public void EndProcessor( FsBattleLogic battle );

        /// <summary>
        /// 处理阻塞帧（可选）
        /// </summary>
        public void ProcessBlockFrame(FsBattleLogic battle, float deltaTime) { }

        /// <summary>
        /// 开始游戏块（可选）
        /// </summary>
        public void StartGameBlock(FsBattleLogic battle , IFsBattleGameBlock block) { }

        /// <summary>
        /// 结束游戏块（可选）
        /// </summary>
        public void FinishGameBlock(FsBattleLogic battle , IFsBattleGameBlock block ) { }

        /// <summary>
        /// 获取当前所属的阶段
        /// </summary>
        /// <returns>当前阶段</returns>
        public FsWavePhase GetCurrentPhase();

        /// <summary>
        /// 获取调试信息
        /// </summary>
        public string GetDebugInfo() {

            return $"ProcessorState:{GetCurrentPhase()}";
        }

    }

    /// <summary>
    /// Processor状态枚举（旧版使用，新版使用FSM）
    /// </summary>
    public enum WaveProcessorState
    {
        None = 0,
        /**波次入场中*/
        Transition,
        /**波次逻辑*/
        Logic,
    }


    #region  Fight Processor

    public class FsBattleWave_FightProcessor : IFsBattleWaveProcessor
    {
        public WaveProcessorState ProcessState { get; protected set; }= WaveProcessorState.None;

        public string GetDebugInfo(){
            return $"Fight Pro State: {GetCurrentPhase()} - (Trans State:{WaveTransitionState})";
        }

        public  FsWavePhase GetCurrentPhase()
        {
            if ( ProcessState == WaveProcessorState.Transition)
            {
                return FsWavePhase.TransitionEnter;
            }
            else if ( ProcessState == WaveProcessorState.Logic)
            {
                return FsWavePhase.Fight;
            }
            return FsWavePhase.None;
        }
        
        public FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            if (ProcessState == WaveProcessorState.None)
            {
                //如果还没有转换入场 则先转换入场
                ProcessState = WaveProcessorState.Transition;
                WaveTransitionState = 1;
            }
            
            if (ProcessState == WaveProcessorState.Transition && WaveTransitionState > 0)
            {
                //入场转换处理
                var rt =TransitionEnterFrame(battle, cmd);
                if (rt > 0)
                    ProcessState = WaveProcessorState.Logic;
                return FsBattleWaveProcessResult.NoResult();
            }
            if (ProcessState == WaveProcessorState.Logic)
            {
                int winTeam = 0;
                int pcount = 0;
                int ecount = 0;
                foreach (var unit in battle.EntityService.Units)
                {
                    if (unit.TeamID == BattleUnitTeam.Player)
                        pcount++;
                    if (unit.TeamID == BattleUnitTeam.Enermy)
                        ecount++;
                }
                if (pcount == 0)
                {
                    winTeam = FsBattleLogic.EnemyTeam;
                }
                if (ecount == 0)
                {
                    winTeam = FsBattleLogic.PlayerTeam;
                }

                if (winTeam > 0)
                {
                    ProcessState = WaveProcessorState.None;
                    if ( winTeam == FsBattleLogic.PlayerTeam)
                    {
                        return FsBattleWaveProcessResult.BattlePlayerWinResult();
                    }else if ( winTeam == FsBattleLogic.EnemyTeam)
                    {
                        return FsBattleWaveProcessResult.BattleEnemyWinResult();
                    }
                }
            }
            return FsBattleWaveProcessResult.NoResult();
        }

        public void ResetTransition()
        {
            WaveTransitionPlayerUnits.Clear();
            WaveTransitionEnemyUnits.Clear();
            WaveTransitionStateTimer = 0;
            WaveTransitionState = 0;
        }

        public float WaveTransitionStateTimer { get; private set; }
        public int WaveTransitionState { get; private set; }
        public List<FsUnitLogic> WaveTransitionPlayerUnits { get; private set; } = new List<FsUnitLogic>();
        public List<FsUnitLogic> WaveTransitionEnemyUnits { get; private set; }= new List<FsUnitLogic>();

        private void NextTransitionState()
        {
            WaveTransitionStateTimer = 0;
            WaveTransitionState++;
        }
        
        // [Obsolete("暂时弃用的接口，换成发送GE(GE_BattlePhaseMoveTransit)消息")]
        // private void UnitTransitionMove(FsBattleLogic battle,FsUnitLogic unit,float time)
        // {
        //     // var id = unit.GetCustomData("InitPosId");
        //     var id = unit.PositionID;
        //     Debug.Log("Position ID " + id.ToString() );
        //     var ap = battle.DataService.GetTeamIndexPoint(unit.TeamID, (BattlePositionID)id );
        //     //切换位hold策略
        //     unit.UnitAI.RequestChangeMiddle(AIMiddleState.Hold);
        //     unit.SetEuler(ap.Euler);//调整朝向
            
        //     //这里可以让角色脚底加点特效显示在狂奔
        //     FsUnitMover2D move = new FsUnitMover2D();
        //     move.SetBase(int.MaxValue, 0).SetAnim(AnimationConstant.Move, AnimationConstant.Idle);
        //     move.SetTarget(ap.Position, 0).SetBySpeed(-1).SetByTime(time, 0, 0);
        //     unit.MoverHandler.AddMover(battle, unit, move);
        //     /*
        //     unit.UnitAI.PB_TargetPosition = ap.Position;
        //     unit.UnitAI.PB_MoveReachDistance = 0;
        //     unit.UnitAI.RequestChangeBase(AIBaseState.Move);
        //     */
        // }


        private void SpawnWaveEnemies(FsBattleLogic battle,List<FsBattleStartUnitData> enemies, bool transitionEnter)
        {
            battle.BeginUnitInitializationBatch();
            try
            {
            foreach (var startUnitData in enemies)
            {
                var ap = battle.DataService.GetTeamIndexPoint(BattleUnitTeam.Enermy, startUnitData.positionID);
                var position = ap.Position;
                if (transitionEnter)
                {
                    var transTime = battle.P10DataService.GetBattleSetting().Fight_TransitionTime;
                    var transSpeed = battle.P10DataService.GetBattleSetting().Fight_TransitionSceneMoveSpd;
                    position += Vector3.right * transTime * transSpeed;
                }

                var initData = startUnitData.GetInitData(battle.DataService, battle.DuelHpScale);
                var unit = battle.AddEntity<FsUnitLogic>(BattleUnitTeam.Enermy, FsEntityType.Unit, position, ap.Euler,initData);
                if (transitionEnter)
                {
                    WaveTransitionEnemyUnits.Add(unit);
                }
            }
            }
            finally { battle.EndUnitInitializationBatch(); }
        }

        /**转换结束返回1*/
        public int TransitionEnterFrame(FsBattleLogic battle, FsCmd cmd)
        {
            WaveTransitionStateTimer += battle.GetFrameDeltaTime(cmd);
            if (WaveTransitionState == 1)
            {
                WaveTransitionPlayerUnits.Clear();
                foreach (var unit in battle.EntityService.Units)
                {
                    if (unit.TeamID != BattleUnitTeam.Player) continue;
                    if (unit.IsTotalDead() || unit.IsRemoved) continue;
                    WaveTransitionPlayerUnits.Add(unit);
                }
                NextTransitionState();
            }
            else if (WaveTransitionState == 2)
            {
                bool isAllReady = true;
                //等所有单位施法等结束
                foreach (var unit in WaveTransitionPlayerUnits)
                {
                    if (unit.IsDead)
                    {
                        isAllReady = false;
                        break;
                    }
                    // if (unit.UnitAI.CurrentMiddleState != AIMiddleState.Hold)
                    if ( !unit.IsUnitHold())
                    {
                        isAllReady = false;
                        break;
                    }
                }

                if (isAllReady)
                {
                    // Create Enermy And Start New Battle Wave    
                    if (battle.CurrentWaveData != null && battle.CurrentWaveData is WaveData_Enemies currentWave)
                    {
                        SpawnWaveEnemies(battle, currentWave.Enemies, true);
                    }

                    // foreach (var unit in this.WaveTransitionPlayerUnits)
                    // {
                    //     unit.Pause();
                    //     UnitTransitionMove(battle,unit,FsBattleLogic.TransitionEnemyTime);
                    // }

                    // foreach (var unit in this.WaveTransitionEnemyUnits)
                    // {
                    //     unit.Pause();
                    //     UnitTransitionMove(battle,unit,FsBattleLogic.TransitionEnemyTime);
                    // }
                    var transTime = battle.P10DataService.GetBattleSetting().Fight_TransitionTime;
                    var transSpeed = battle.P10DataService.GetBattleSetting().Fight_TransitionSceneMoveSpd;

                    var evt = GameEvent.Create<GE_BattlePhase_MoveTransit>(cmd);
                    evt.phase = FsBattleTransitionPhase.TransitionEnterStart;
                    evt.duration = transTime;
                    evt.transitSpeed = transSpeed;
                    evt.RaiseToBattle(battle);
                    evt.Recycle();

                    // TODO : roll scene 
                    // battle.EntityService.Scene.RollingSpeed = FsBattleLogic.TransitionSceneMoveSpd;

                    NextTransitionState();
                }
            }
            else if (WaveTransitionState == 3)
            {
                var transTime = battle.P10DataService.GetBattleSetting().Fight_TransitionTime;
                if (WaveTransitionStateTimer >= transTime)
                {
                    // battle.EntityService.Scene.RollingSpeed = 0f;
                    NextTransitionState();
                }
            }
            else if (WaveTransitionState == 4)
            {
                //恢复单位的自动战斗AI
                // foreach (var unit in WaveTransitionPlayerUnits)
                // {
                //     unit.Unpause();
                // }
                // foreach (var unit in WaveTransitionEnemyUnits)
                // {
                //     unit.Unpause();
                // }
                

                {
                    var evt = GameEvent.Create<GE_BattlePhase_MoveTransit>(cmd);
                    evt.phase = FsBattleTransitionPhase.TransitionEnterEnd;
                    evt.duration = 0;
                    evt.transitSpeed = 0;
                    evt.RaiseToBattle(battle);
                    evt.Recycle();

                    ResetTransition();
                    return 1;
                }
            }
            return 0;
        }

        public void InitProcessor( IWaveData data , FsBattleLogic battle )
        {
            ResetTransition();
        }

        public void EndProcessor( FsBattleLogic battle )
        {
            ResetTransition();
        }



    }

    #endregion Fight Processor 

    #region  Event Processor 
    
    public class FsBattleWave_EventProcessor : IFsBattleWaveProcessor
    {
        public WaveProcessorState ProcessState { get; protected set; }= WaveProcessorState.None;

        public FsWavePhase GetCurrentPhase()
        {
            return FsWavePhase.Event;
        }
        private IWaveData m_data;
        public FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            if (ProcessState == WaveProcessorState.None)
            {
                //如果还没有转换入场 则先转换入场
                ProcessState = WaveProcessorState.Transition;
                WaveTransitionState = 1;
                
            }
            
            if (ProcessState == WaveProcessorState.Transition && WaveTransitionState > 0)
            {
                //入场转换处理
                var rt =TransitionEnterFrame(battle, cmd);
                if (rt > 0)
                {
                    ProcessState = WaveProcessorState.Logic;
                    battle.PopEventBlock(this);
                }
                return FsBattleWaveProcessResult.NoResult();
            }
            if (ProcessState == WaveProcessorState.Logic)
            {
                int winTeam = 0;
                //事件如果没有结束 应该直接暂停游戏逻辑？不然多余游戏帧录像 同时可以等技能冷却，计时Buff等等
                if (cmd.BlockReturn > 0)
                {
                    if (battle.CurrentWaveData != null)
                    {
#pragma warning disable CS0618 // 旧事件波次流程仍使用废弃类 WaveData_Events
                        var evt = battle.CurrentWaveData.Cast<WaveData_Events>();
#pragma warning restore CS0618
                        //var resultId = evt.OptionResultIds[cmd.BlockReturn];
                        //TODO 处理事件选项结果
                        if (!BattleEventUtility.TryGetEventResultFromCache((int)evt.MapLevelId.Value, evt.EventId.Value, out var resultDatas))
                        {
                            Debug.LogError("没有事件结果");
                        }
                    }

                    winTeam = FsBattleLogic.PlayerTeam;
                }
                //检查事件处理结果返回
                if (winTeam > 0)
                {
                    ProcessState = WaveProcessorState.None;
                    return FsBattleWaveProcessResult.FinishEventInteract();
                }
            }
            return FsBattleWaveProcessResult.NoResult();
        }

        public void ResetTransition()
        {
            WaveTransitionPlayerUnits.Clear();
            WaveTransitionStateTimer = 0;
            WaveTransitionState = 0;
        }

        public float WaveTransitionStateTimer { get; private set; }
        public int WaveTransitionState { get; private set; }
        public List<FsUnitLogic> WaveTransitionPlayerUnits { get; private set; } = new List<FsUnitLogic>();
        
        private void NextTransitionState()
        {
            WaveTransitionStateTimer = 0;
            WaveTransitionState++;
        }
        private void UnitTransitionMove(FsBattleLogic battle,FsUnitLogic unit,float time)
        {
            var id = unit.PositionID;
            var ap = battle.DataService.GetTeamIndexPoint(unit.TeamID, id );
            //切换位hold策略
            unit.UnitAI.RequestChangeMiddle(AIMiddleState.Hold);
            unit.SetEuler(ap.Euler);//调整朝向
            
            //这里可以让角色脚底加点特效显示在狂奔
            FsUnitMover2D move = new FsUnitMover2D();
            move.SetBase(int.MaxValue, 0);
            move.SetTarget(ap.Position, 0 , false).SetBySpeed(-1).SetByTime(time, 0, 0);
            unit.MoverHandler.AddMover(battle, unit, move);
            /*
            unit.UnitAI.PB_TargetPosition = ap.Position;
            unit.UnitAI.PB_MoveReachDistance = 0;
            unit.UnitAI.RequestChangeBase(AIBaseState.Move);
            */
        }
        public int TransitionEnterFrame(FsBattleLogic battle, FsCmd cmd)
        {
            WaveTransitionStateTimer += battle.GetFrameDeltaTime(cmd);
            if (WaveTransitionState == 1)
            {
                WaveTransitionPlayerUnits.Clear();
                foreach (var unit in battle.EntityService.Units)
                {
                    if(unit.TeamID != BattleUnitTeam.Player) continue;

                    if (unit.IsTotalDead() || unit.IsRemoved) continue;
                    WaveTransitionPlayerUnits.Add(unit);
                }
                NextTransitionState();
            }
            else if (WaveTransitionState == 2)
            {
                bool isAllReady = true;
                //等所有单位施法等结束
                foreach (var unit in WaveTransitionPlayerUnits)
                {
                    if (unit.IsDead)
                    {
                        isAllReady = false;
                        break;
                    }
                    if (unit.UnitAI.CurrentMiddleState != AIMiddleState.Hold)
                    {
                        isAllReady = false;
                        break;
                    }
                }

                if (isAllReady)
                {
                    foreach (var unit in this.WaveTransitionPlayerUnits)
                    {
                        unit.Pause();
                        var transitionTime = battle.P10DataService.GetBattleSetting().Fight_TransitionTime;
                        UnitTransitionMove(battle,unit,transitionTime);
                    }

                    
                    var transitionSpeed = battle.P10DataService.GetBattleSetting().Fight_TransitionSceneMoveSpd;
                    //TODO 创建一个事件模型飘过来
                    battle.EntityService.Scene.RollingSpeed = transitionSpeed;
                    NextTransitionState();
                }
            }
            else if (WaveTransitionState == 3)
            {
                var transitionTime = battle.P10DataService.GetBattleSetting().Fight_TransitionTime;
                if (WaveTransitionStateTimer >= transitionTime)
                {
                    battle.EntityService.Scene.RollingSpeed = 0f;
                    NextTransitionState();
                }
            }
            else if (WaveTransitionState == 4)
            {
                //恢复单位的自动战斗AI
                foreach (var unit in WaveTransitionPlayerUnits)
                {
                    unit.Unpause();
                }
                ResetTransition();
                return 1;
            }
            return 0;
        }

        public void InitProcessor( IWaveData data , FsBattleLogic battle )
        {
            ResetTransition();
            m_data = data;
        }

        public void EndProcessor(FsBattleLogic battle )
        {
            ResetTransition();
        }


        IFsBattleGameBlock m_block;
        public void StartGameBlock(FsBattleLogic battle , IFsBattleGameBlock block)
        {
            
            // Call UI 
            // var arg = new FsBattleWave_DropEventArgs(m_data, dropRuleItems);
            // GameEntry.Event.Fire(FsBattleWave_DropEventArgs.EventId, arg);

            // GameEntry.Event.Subscribe(FsBattleWave_FinishEventArgs.EventId, OnFinishEvent);
            m_block = block;
        }

        public void OnFinishEvent(object sender, GameEventArgs e)
        {
            var arg = (FsBattleWave_FinishEventArgs)e;

            var returnCode = arg.returnCode;
            var callbackResult = FsGameBlockCallbackResult.Create(returnCode, true);
            m_block?.BlockCallBack(callbackResult);
        }

        public void FinishGameBlock(FsBattleLogic battle , IFsBattleGameBlock block)
        {
            m_block = null;
            GameEntry.Event.Unsubscribe(FsBattleWave_FinishEventArgs.EventId, OnFinishEvent);

        }
    }

    #endregion Event Processor 

    #endregion Wave Processor 
}
