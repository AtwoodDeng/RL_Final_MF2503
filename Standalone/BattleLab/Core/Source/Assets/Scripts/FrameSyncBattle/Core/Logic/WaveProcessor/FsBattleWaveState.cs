using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework;
using GameFramework.Fsm;
using GameFramework.Event;
using UnityEngine;
using System.Linq;


namespace FrameSyncBattle
{
    /// <summary>
    /// 波次状态基类，继承自GameFramework.Fsm.FsmState
    /// 每个波次Processor内部包含一个FSM，FSM中的每个状态都是FsBattleWave_State的子类
    ///
    /// 状态转换机制：
    /// - 通过AddCondition()添加条件映射
    /// - 每帧ProcessFrame()调用CheckAllCondition()检查条件
    /// - 满足条件时自动切换到目标状态
    ///
    /// 状态职责：
    /// - 管理innerTimer（状态内计时器）
    /// - 持有对Processor和Battle的引用
    /// - 定义Enter/Leave钩子用于资源初始化和清理
    /// </summary>
    public class FsBattleWave_State : FsmState<FsBattleWave_StateManager>, IReference
    {
        
        protected FsBattleWave_StateManager owner;
        public FsBattleWave_StateManager Owner => owner;

        protected IFsBattleWaveProcessor processor;
        public IFsBattleWaveProcessor Processor => processor;
        protected FsBattleLogic battle;
        public FsBattleLogic Battle => battle;

        /// <summary>
        /// 状态内计时器，每帧累加，用于定时器条件判断
        /// </summary>
        protected float innerTimer;

        /// <summary>
        /// 获取状态内已流逝的时间（秒）
        /// </summary>
        public float GetStateInnerTimer()
        {
            return innerTimer;
        }

        public float GetStateTime()
        {
            if ( owner.Fsm.CurrentState == this )
            {
                return owner.Fsm.CurrentStateTime;
            }

            return 0;
        }

        public FsBattleWave_State()
        {
            owner = null;
            processor = null;
            battle = null;
            _conditionMap = new Dictionary<IBattleFsmCondition, FsBattleWave_State>();
        }
        public FsBattleWave_State( IFsBattleWaveProcessor processor , FsBattleLogic battle )
        {
            owner = null;
            this.processor = processor;
            this.battle = battle;
            _conditionMap = new Dictionary<IBattleFsmCondition, FsBattleWave_State>();
        }
        protected override void OnInit(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnInit(fsm);
            owner = fsm.Owner;
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);
        }

        protected override void OnUpdate(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm, float elapseSeconds, float realElapseSeconds)
        {
            base.OnUpdate(fsm, elapseSeconds, realElapseSeconds);
        }

        /// <summary>
        /// 每帧调用，处理状态逻辑
        /// - 累加innerTimer
        /// - 检查所有条件，满足则切换状态
        /// - 子类可重写实现具体逻辑
        /// </summary>
        virtual public FsBattleWaveProcessResult ProcessFrame( FsBattleLogic battle, FsCmd cmd )
        {
            innerTimer += battle.GetFrameDeltaTime(cmd);
            CheckAllCondition(battle, cmd);
            return FsBattleWaveProcessResult.NoResult();
        }

        protected override void OnLeave(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm, bool isShutdown)
        {
            base.OnLeave(fsm, isShutdown);
            Clear();
        }

        protected override void OnDestroy(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnDestroy(fsm);
        }

        public static FsBattleWave_State CreateBase( IFsBattleWaveProcessor processor , FsBattleLogic battle )
        {
            FsBattleWave_State state = ReferencePool.Acquire<FsBattleWave_State>();
            state.processor = processor;
            state.battle = battle;
            return state;
        }
        public void Clear()
        {
            owner = null;
            processor = null;
            battle = null;
            ClearConditions();
            _conditionMap = null;
        }

        #region  Condition and Switch
        /// <summary>
        /// 条件映射表：条件满足时切换到对应的目标状态
        /// Key: 条件对象（实现IBattleFsmCondition接口）
        /// Value: 目标状态实例
        /// </summary>
        private Dictionary<IBattleFsmCondition, FsBattleWave_State> _conditionMap = new Dictionary<IBattleFsmCondition, FsBattleWave_State>();

        /// <summary>
        /// 移除一个条件映射
        /// </summary>
        /// <param name="condition">要移除的条件</param>
        /// <returns>是否成功移除</returns>
        public bool RemoveCondition(IBattleFsmCondition condition)
        {
            return _conditionMap.Remove(condition);
        }

        /// <summary>
        /// 清空所有条件映射
        /// </summary>
        public void ClearConditions()
        {
            if ( _conditionMap != null )
                _conditionMap.Clear();
        }


        /// <summary>
        /// 添加一个条件与目标状态的映射
        /// 当condition.Check()返回true时，状态机自动切换到targetState
        /// </summary>
        /// <param name="condition">条件接口实现（如FsBattleTimerCondition定时器条件）</param>
        /// <param name="targetState">满足条件后切换到的目标状态</param>
        public void AddCondition(IBattleFsmCondition condition, FsBattleWave_State targetState)
        {
            if ( condition == null )
            {
                Debug.LogWarning("Attempted to add null condition.");
                return;
            }

            if ( targetState == null )
            {
                Debug.LogError($"Invalid state: {targetState}. Must derive from FsBattleWave_State.");

                return;
            }

            // if ( targetStateType == null || !typeof(FsBattleWave_State).IsAssignableFrom(targetStateType) )
            // {
            //     Debug.LogError($"Invalid state type: {targetStateType}. Must derive from FsBattleWave_State.");

            //     return;
            // }

            if ( _conditionMap.ContainsKey(condition) )
            {
                Debug.LogWarning($"State Condition {condition} already exists and points to {_conditionMap[condition]}. Now it will be covered.");
            }

            _conditionMap[condition] = targetState;
        }

        /// <summary>
        /// 检查所有条件，如果有任意条件满足则切换到对应的目标状态
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="cmd">当前帧命令</param>
        /// <returns>是否有条件满足并切换了状态</returns>
        public bool CheckAllCondition(FsBattleLogic battle, FsCmd cmd )
        {
            if (_conditionMap == null )
                return false;

            foreach (var condition in _conditionMap.Keys)
            {
                if ( condition.Check(battle, cmd) )
                {
                    var targetState = _conditionMap[condition];
                    ChangeState(owner.Fsm,targetState.GetType());
                    return true;
                }
            }
            return false;
        }


        #endregion


    }

    /// <summary>
    /// FSM状态管理器，负责管理波次Processor内部的有限状态机
    ///
    /// 核心职责：
    /// - 持有GameFramework.Fsm实例
    /// - 管理状态列表的创建和销毁
    /// - 提供ProcessFrame驱动状态机运行
    ///
    /// 生命周期：
    /// - InitProcessor时CreateFsm创建
    /// - EndProcessor时DestroyFsm销毁
    /// </summary>
    public class FsBattleWave_StateManager
    {
        public GameFramework.Fsm.IFsm<FsBattleWave_StateManager> Fsm=> fsm;
        protected GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm;

        protected List<FsmState<FsBattleWave_StateManager>> stateList;

        public FsBattleLogic battle;

        public FsBattleWave_Processor_Base Processor{ get; private set; }

        public FsBattleWave_StateManager(FsBattleWave_Processor_Base processor , FsBattleLogic battle )
        {
            this.battle = battle;
            this.Processor = processor;
        }
        
        /// <summary>
        /// 创建FSM实例
        /// </summary>
        /// <param name="stateList">状态列表（由Processor子类在GetStateList中构建）</param>
        /// <param name="fsmName">FSM名称，用于调试标识</param>
        public void CreateFsm( List<FsmState<FsBattleWave_StateManager>> stateList , string fsmName = "FSM"  )
        {
            this.stateList = new List<FsmState<FsBattleWave_StateManager>>( stateList );
            fsm = GameEntry.Fsm.CreateFsm<FsBattleWave_StateManager>(fsmName, this, this.stateList );
        }

        /// <summary>
        /// 启动FSM，设置初始状态
        /// </summary>
        /// <param name="startState">起始状态类型</param>
        public void StartFsm( Type startState )
        {
            fsm.Start(startState);
        }

        /// <summary>
        /// 驱动FSM运行一帧
        /// - 调用当前状态的ProcessFrame
        /// - 当前状态内部检查条件并可能切换到其他状态
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="cmd">当前帧命令</param>
        /// <returns>处理结果（是否产生波次结束等事件）</returns>
        public FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            if ( fsm != null && fsm.CurrentState != null )
            {
                return ((FsBattleWave_State)fsm.CurrentState).ProcessFrame(battle, cmd);
            }
            return FsBattleWaveProcessResult.NoResult();
        }

        /// <summary>
        /// 销毁FSM并释放所有状态实例回对象池
        /// </summary>
        public void DestroyFsm()
        {
            GameEntry.Fsm.DestroyFsm(fsm);
            foreach (var state in stateList)
            {
                ReferencePool.Release((IReference)state);
            }
            stateList.Clear();
            fsm = null;
        }

    }

    
    /// <summary>
    /// P10Event Default机制自定义WaitUIReply状态
    ///
    /// BeforePopGameBlock: 获取MapLevel和EventID，发送 GE_BattlePhase_DefaultEvent 到 UI
    /// AfterResponse: 读取 cmd.BlockReturn 获取UI返回结果
    ///
    /// 数据流：WaveData → GE_BattlePhase_DefaultEvent(MapId, EventId) → UI（DlgDefaultEventUI）
    ///       → FsBattleWave_FinishEventArgs → GameBlock → AfterResponse
    /// </summary>
    public class FsBattleWave_DefaultEvent_State : FsBattleWave_WaitUIReply_State
    {
        public FsBattleWave_DefaultEvent_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
            SetEventBlockKey("P10DefaultEvent");
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var randomSeed = Owner.Processor.GetWaveRandomSeed();

            // 获取 MapLevel 和 EventID
            var mapId = Owner.Processor.GetMapLevelID().Value > 0
                ? Owner.Processor.GetMapLevelID()
                : new MapLevelID(0);
            var eventId = new BattleWaveEventID(0);

            // 发送 GE_BattlePhase_DefaultEvent 到 UI（仅携带 MapId 和 EventId）
            var arg = GameEvent.Create<GE_BattlePhase_DefaultEvent>(battle.GetCurrentCmd());
            arg.MapId = mapId;
            arg.EventId = eventId;
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            // UI 交互完成，BlockReturn = 最终稀有度索引 + 100
            int cmdReturn = cmd.BlockReturn % 100;
        }

    }


    /// <summary>
    /// TitleDisplay 标题展示定时器状态
    ///
    /// OnEnter: 根据 eventID + mechanismType 读取 Event 配置（Rarity、EventTitle、EventIcon），
    ///          发送 GE_BattlePhase_TitleDisplay 到 UI 进行展示
    /// 定时器: 等待 BattleSetting.TitleDisplayShowDuration 秒后自动切换下一状态
    ///
    /// 数据流：EventConfig → GE_BattlePhase_TitleDisplay(MapId, EventId, Rarity, EventTitle, EventIcon)
    ///       → UI（DlgTitleDisplayUI）→ 计时结束后自动推进
    /// </summary>
    public class FsBattleWave_TitleDisplay_State : FsBattleWave_State
    {
        // 直接数据设置（用于不需要 WaveData_P10BattleEvent 的处理器，如 DefaultUpgrade / ExpUpgrade）
        private BattleRarity? _directRarity;
        private string _directEventTitle;
        private string _directEventIcon;

        public FsBattleWave_TitleDisplay_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
        }

        /// <summary>
        /// 直接设置 TitleDisplay 数据（用于非 P10BattleEvent 处理器）
        /// 调用后 OnEnter 将使用此数据，而非从 WaveData_P10BattleEvent 读取
        /// </summary>
        public void SetData(BattleRarity rarity, string eventTitle, string eventIcon = "")
        {
            _directRarity = rarity;
            _directEventTitle = eventTitle;
            _directEventIcon = eventIcon;
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);

            // 获取 MapLevel
            var mapId = Owner.Processor.GetMapLevelID().Value > 0
                ? Owner.Processor.GetMapLevelID()
                : new MapLevelID(0);

            BattleRarity rarity;
            string eventTitle;
            string eventIcon;
            BattleWaveEventID eventId;

            if (_directRarity.HasValue)
            {
                // 新路径：使用直接设置的数据（DefaultUpgrade / ExpUpgrade 等处理器）
                rarity = _directRarity.Value;
                eventTitle = _directEventTitle ?? "";
                eventIcon = _directEventIcon ?? "";
                eventId = new BattleWaveEventID(0);
            }
            else
            {
                // 原有路径：从 WaveData_P10BattleEvent 读取（TitleDisplay_Processor 等）
                var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
                if (p10EventWave == null)
                {
                    Debug.LogWarning("[TitleDisplay] p10EventWave is null, skip TitleDisplay UI");
                    return;
                }

                eventId = p10EventWave.EventIndex;
                var mechanismType = p10EventWave.MechanismType;

                // 从事件配置读取 Rarity、EventTitle、EventIcon
                var eventData = battle.DataService.GetP10BattleEventData(mechanismType, eventId);
                rarity = eventData?.Rarity ?? BattleRarity.Common;
                eventTitle = eventData?.EventTitle ?? "";
                eventIcon = eventData?.EventIcon ?? "";
            }

            // 发送 GE_BattlePhase_TitleDisplay 到 UI
            var arg = GameEvent.Create<GE_BattlePhase_TitleDisplay>(battle.GetCurrentCmd());
            arg.MapId = mapId;
            arg.EventId = eventId;
            arg.Rarity = rarity;
            arg.EventTitle = eventTitle;
            arg.EventIcon = eventIcon;
            arg.RaiseToBattle(battle);
            arg.Recycle();
        }

        /// <summary>
        /// 设定下一个状态，等待 BattleSetting.TitleDisplayShowDuration 秒后过渡
        /// </summary>
        public void SetNext(FsBattleWave_State nextState)
        {
            var duration = Mathf.Max(0.05f, battle.P10DataService.GetBattleSetting().TitleDisplayShowDuration);
            AddCondition(new FsBattleTimerCondition<FsBattleWave_TitleDisplay_State>(this, duration), nextState);
        }
    }

    /// <summary>
    /// TitleDisplay 关闭信号定时器状态
    ///
    /// OnEnter: 发送 GE_BattlePhase_TitleDisplayClose → GEV → DlgTitleDisplayUI.CloseDisplay()
    /// 定时器: 等待 BattleSetting.TitleDisplayCloseDuration 秒（关闭动画时长）后自动切换下一状态
    /// </summary>
    public class FsBattleWave_TitleDisplayClose_State : FsBattleWave_State
    {

        public FsBattleWave_TitleDisplayClose_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);

            // 发送关闭信号 → DlgTitleDisplayUI 播放关闭动画
            var arg = GameEvent.Create<GE_BattlePhase_TitleDisplayClose>(battle.GetCurrentCmd());
            arg.RaiseToBattle(battle);
            arg.Recycle();
        }

        /// <summary>
        /// 设定下一个状态，等待 BattleSetting.TitleDisplayCloseDuration 秒后过渡
        /// </summary>
        public void SetNext(FsBattleWave_State nextState)
        {
            var duration = Mathf.Max(0.05f, battle.P10DataService.GetBattleSetting().TitleDisplayCloseDuration);
            AddCondition(new FsBattleTimerCondition<FsBattleWave_TitleDisplayClose_State>(this, duration), nextState);
        }
    }

    // ========== Region 2: 段落等待 ==========

    /// <summary>
    /// 等待所有玩家单位完成动作的状态
    ///
    /// 用途：在一个波次开始前，确保所有玩家单位都处于Hold状态（停止移动和施法）
    ///
    /// 状态转换：
    /// - 进入时收集所有存活玩家单位
    /// - 每帧检查是否所有单位都处于Hold状态
    /// - 全部就绪后通过SetNext()设置的next状态继续
    /// </summary>
    public class FsBattleWave_WaitAllPlayer_State : FsBattleWave_State
    {
        public FsBattleWave_WaitAllPlayer_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }

        private FsBattleWave_State next;

        /// <summary>
        /// 设置等待完成后的下一个状态
        /// </summary>
        /// <param name="nextState">所有单位就绪后切换到的状态</param>
        /// <returns>是否设置成功</returns>
        public bool SetNext( FsBattleWave_State nextState )
        {
            next = nextState;
            // AddCondition(new FsBattleWaitAllUnitCondition<FsBattleWave_WaitAllUnit_State>(this), nextState);
            return true;
        }

        /// <summary>
        /// 当前等待的玩家单位列表
        /// </summary>
        protected List<FsUnitLogic> WaveTransitionPlayerUnits{ get; private set; } = new List<FsUnitLogic>();

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);

            WaveTransitionPlayerUnits = new List<FsUnitLogic>();
            WaveTransitionPlayerUnits.Clear();
            foreach (var unit in fsm.Owner.battle.EntityService.Units)
            {
                if ( !unit.EntityType.Equals(FsEntityType.Unit) ) continue;
                if ( unit.TeamID != BattleUnitTeam.Player) continue;
                
                if (unit.IsTotalDead() || unit.IsRemoved) continue;
                WaveTransitionPlayerUnits.Add(unit);
            }

        }


        /// <summary>
        /// 检查所有玩家单位是否都处于Hold状态（停止移动和施法）
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <returns>所有单位都Hold返回true</returns>
        public bool IsAllUnitsHold(FsBattleLogic battle)
        {
            bool isAllReady = true;
            //等所有单位施法等结束
            foreach (var unit in WaveTransitionPlayerUnits)
            {
                if (unit == null || unit.IsRemoved) continue;
                // 挂起尸体只在后续战斗胜利时复活，不等待其永远不会发生的移除。
                if (unit.IsDead && unit.PendingRelive) continue;
                if (unit.IsDead)
                {
                    isAllReady = false;
                    break;
                }
                if ( !unit.IsUnitHold())
                {
                    isAllReady = false;
                    break;
                }
            }

            if (isAllReady)
            {

                return true;
            }

            return false;
        }

        public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            if ( IsAllUnitsHold(battle))
            {
                if (!battle.HasLivingPlayerUnits())
                    return FsBattleWaveProcessResult.BattleEnemyWinResult();
                ChangeState(owner.Fsm, next.GetType());
            }

            return FsBattleWaveProcessResult.NoResult();

        }

    }


    // ========== Region 1: 移动/过渡 ==========

    /// <summary>
    /// 场景移动过渡状态
    ///
    /// 用途：在波次之间进行场景滚动过渡（如敌人入场）
    ///
    /// 行为：
    /// - OnEnter: 发送GE_BattlePhase_MoveTransit(TransitionEnterStart)事件
    /// - 等待transDuration时间（通过定时器条件）
    /// - OnLeave: 发送GE_BattlePhase_MoveTransit(TransitionEnterEnd)事件
    ///
    /// 配置参数：
    /// - duration: 过渡持续时间
    /// - speed: 场景滚动速度
    /// </summary>
    public class FsBattleWave_MoveTransition_State : FsBattleWave_State
    {
        public FsBattleWave_MoveTransition_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }
        float transDuration = 0;
        float transSpeed = 0;
        public FsBattleWave_State next;

        public bool SetNext( FsBattleLogic battle, FsBattleWave_State nextState , float duration = -1.0f , float speed = -1.0f )
        {
            // if ( nextState == null )
            // {
            //     return false;
            // }
            // next = nextState;
            // return true;
            if(duration > 0.0f)
            {
                transDuration = duration;
            }
            else
            {
                var transTime = battle.P10DataService.GetBattleSetting().TransitionTime_Default;
                transDuration = transTime;
            }

            if(speed > 0.0f)
            {
                transSpeed = speed;
            }
            else
            {
                transSpeed = battle.P10DataService.GetBattleSetting().Fight_TransitionSceneMoveSpd;
            }

            AddCondition(new FsBattleTimerCondition<FsBattleWave_MoveTransition_State>(this, transDuration), nextState);
            return true;
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);

            var battle = fsm.Owner.battle;

            var evt = GameEvent.Create<GE_BattlePhase_MoveTransit>(battle.GetCurrentCmd());
            evt.phase = FsBattleTransitionPhase.TransitionEnterStart;
            evt.duration = transDuration;
            evt.transitSpeed = transSpeed;
            evt.RaiseToBattle(battle);
            evt.Recycle();
        }


        protected override void OnLeave(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm, bool isShutdown)
        {
            base.OnLeave(fsm, isShutdown);

            var battle = fsm.Owner.battle;

            var evt = GameEvent.Create<GE_BattlePhase_MoveTransit>(battle.GetCurrentCmd());
            evt.phase = FsBattleTransitionPhase.TransitionEnterEnd;
            evt.duration = transDuration;
            evt.transitSpeed = transSpeed;
            evt.RaiseToBattle(battle);
            evt.Recycle();

        }
    }

    /// <summary>
    /// 场景移动开始状态
    ///
    /// 用途：独立控制场景滚动和单位跑动的开始
    /// 与MoveTransition_State的区别：OnLeave不发送TransitionEnterEnd，移动持续进行直到MoveStop
    ///
    /// 使用方式：
    /// - SetNext(battle, nextState, duration, speed): 等待duration后过渡
    /// - SetNext(battle, nextState, duration: 0): 立即过渡（移动持续）
    ///
    /// OnEnter: 发送GE_BattlePhase_MoveTransit(TransitionEnterStart)
    /// OnLeave: 无操作（移动持续）
    /// </summary>
    public class FsBattleWave_MoveStart_State : FsBattleWave_State
    {
        public FsBattleWave_MoveStart_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }
        float transDuration = 0;
        float transSpeed = 0;

        /// <summary>
        /// 配置过渡参数并设置下一状态
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="nextState">下一状态</param>
        /// <param name="duration">&gt; 0: 等待此秒数后过渡; = 0: 立即过渡; &lt; 0: 使用默认TransitionTime_Default</param>
        /// <param name="speed">&gt; 0: 使用此速度; &lt;= 0: 使用默认Fight_TransitionSceneMoveSpd</param>
        public bool SetNext( FsBattleLogic battle, FsBattleWave_State nextState , float duration = -1.0f , float speed = -1.0f )
        {
            if(duration > 0)
            {
                transDuration = duration;
            }
            else
            {
            }

            if(speed > 0)
            {
                transSpeed = speed;
            }
            else
            {
                transSpeed = battle.P10DataService.GetBattleSetting().Fight_TransitionSceneMoveSpd;
            }

            if ( transDuration > 0 )
                AddCondition(new FsBattleTimerCondition<FsBattleWave_MoveStart_State>(this, transDuration), nextState);
            else
                AddCondition(new FsBattleAlwaysTrueCondition<FsBattleWave_MoveStart_State>(this), nextState);
            return true;
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);

            var battle = fsm.Owner.battle;

            var evt = GameEvent.Create<GE_BattlePhase_MoveTransit>(battle.GetCurrentCmd());
            evt.phase = FsBattleTransitionPhase.TransitionEnterStart;
            evt.duration = -1f;
            evt.transitSpeed = transSpeed;
            evt.RaiseToBattle(battle);
            evt.Recycle();
        }
        // OnLeave 不发送 TransitionEnterEnd —— 移动持续到 MoveStop
    }

    /// <summary>
    /// 场景移动停止状态
    ///
    /// 用途：独立控制场景滚动和单位跑动的停止
    /// 配合MoveStart_State使用，在需要停止移动时插入状态链
    ///
    /// OnEnter: 发送GE_BattlePhase_MoveTransit(TransitionEnterEnd) → 场景停止滚动，单位停止跑动
    /// 立即过渡到下一状态
    /// </summary>
    public class FsBattleWave_MoveStop_State : FsBattleWave_State
    {
        public FsBattleWave_MoveStop_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }

        /// <summary>
        /// 设置下一状态（立即过渡）
        /// </summary>
        public bool SetNext( FsBattleWave_State nextState )
        {
            AddCondition(new FsBattleAlwaysTrueCondition<FsBattleWave_MoveStop_State>(this), nextState);
            return true;
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);

            var battle = fsm.Owner.battle;

            var evt = GameEvent.Create<GE_BattlePhase_MoveTransit>(battle.GetCurrentCmd());
            evt.phase = FsBattleTransitionPhase.TransitionEnterEnd;
            evt.duration = 0;
            evt.transitSpeed = 0;
            evt.RaiseToBattle(battle);
            evt.Recycle();
        }
    }

    /// <summary>
    /// 重复等待UI响应的状态（支持多轮选择）
    ///
    /// 用途：用于需要多次弹出UI让玩家选择的场景（如Buff选择多轮）
    ///
    /// 与WaitUIReply_State的区别：
    /// - 支持重复N次（通过SetRepeatTime设置）
    /// - 每轮响应后index递增，直到达到MaxRepeatCount才进入下一状态
    /// </summary>
    public class FsBattleWave_RepeatUIReply_State : FsBattleWave_WaitUIReply_State
    {
        /// <summary>
        /// 当前轮次索引
        /// </summary>
        public int index;
        /// <summary>
        /// 最大重复次数
        /// </summary>
        public int MaxRepeatCount = 0;

        /// <summary>
        /// 设置重复次数
        /// </summary>
        /// <param name="Count">最大重复次数</param>
        public void SetRepeatTime(int Count)
        {
            this.MaxRepeatCount = Count;
            index = 0;
        }
        public FsBattleWave_RepeatUIReply_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }

        protected void NextState()
        {
            index++;
            if ( index >= MaxRepeatCount )
            {
                ChangeState(owner.Fsm, next.GetType());
            }else 
            {
                IsPopGameEventBlock = false; // 依然在这个state，只是index增加了
            }
        }

        override public FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            
            if ( battle.IsReplayMode )  // in replay mode 
            {
                if ( !IsPopGameEventBlock )
                {
                    if ( !BeforePopGameBlock(battle, cmd) )
                    {
                        ChangeState(owner.Fsm, next.GetType());
                    }else
                    {
                        IsPopGameEventBlock = true;
                    }
                }else  if ( cmd.BlockReturn != 0 )
                {
                    // 刷新请求：不推进 index（刷新同一轮重随），只重弹事件块
                    if ( TryHandleRefreshRequest(battle, cmd) )
                    {
                        return FsBattleWaveProcessResult.NoResult();
                    }
                    AfterResponse(battle, cmd);
                    NextState();
                }
            }else // in real time mode 
            {
                if (!IsPopGameEventBlock)
                {
                    if ( !BeforePopGameBlock(battle, cmd) )
                    {
                        NextState();
                    }else
                    {
                        battle.PopEventBlock(owner.Processor);
                        IsPopGameEventBlock = true;
                    }
                }else if ( owner.Fsm.HasData(eventBlockKey) )
                {
                    var block = owner.Fsm.GetData<UnityGameFramework.Runtime.VarBoolean>(eventBlockKey);
                    if ( block == false )
                    {
                        // 刷新请求：不推进 index（刷新同一轮重随），重新弹出事件块
                        if ( TryHandleRefreshRequest(battle, cmd) )
                        {
                            return FsBattleWaveProcessResult.NoResult();
                        }
                        AfterResponse(battle, cmd);
                        NextState();
                    }
                }
            }
            return FsBattleWaveProcessResult.NoResult();
        }



    }



    /// <summary>
    /// 等待UI响应的状态
    ///
    /// 用途：用于需要弹出UI并等待玩家交互的场景（如事件选择）
    ///
    /// 行为流程：
    /// 1. 进入状态后调用BeforePopGameBlock检查是否需要弹出UI
    /// 2. 需要弹出时调用battle.PopEventBlock()阻塞游戏逻辑
    /// 3. UI响应后（Fsm收到eventBlockKey=false）调用AfterResponse处理结果
    /// 4. 切换到next状态
    ///
    /// 重播模式支持：
    /// - 重播模式下直接使用cmd.BlockReturn作为响应
    /// - 不需要真正弹出UI
    /// </summary>
    public class FsBattleWave_WaitUIReply_State : FsBattleWave_State
    {
        public FsBattleWave_WaitUIReply_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }

        /// <summary>
        /// 是否已经弹出过游戏事件块
        /// </summary>
        protected bool IsPopGameEventBlock = false;

        /// <summary>
        /// UI响应完成后的下一个状态
        /// </summary>
        protected FsBattleWave_State next;

        /// <summary>
        /// 设置下一个状态
        /// </summary>
        /// <param name="next">UI响应完成后切换到的状态</param>
        public void SetNext( FsBattleWave_State next)
        {
            this.next = next;
        }

        /// <summary>
        /// 事件块数据键名（用于Fsm中存储事件块状态）
        /// </summary>
        protected string eventBlockKey = "EventBlock";

        /// <summary>
        /// 设置事件块键名（可自定义以支持多个UI事件块）
        /// </summary>
        /// <param name="key">键名</param>
        public void SetEventBlockKey( string key )
        {
            eventBlockKey = key;
        }

        public string GetEventBlockKey()
        {
            return eventBlockKey;
        }

        //////////////////////////////////////////////////////////////////////////
        ////// 三选一刷新（Refresh）///////////////////////////////////////////////
        //////////////////////////////////////////////////////////////////////////

        /// <summary>
        /// 刷新请求的 UI 返回码（三选一界面点「刷新」时通过 FinishEventArgs 回传）。
        ///
        /// 取值 666 的依据：合法响应的编码族见 <see cref="FsSelectionCodec"/>——
        /// 候选下标/枚举值走 100+payload（100~199），0 是「未响应」哨兵
        /// （<see cref="FsGameBlockCallbackResult.GetBlockReturnValue"/> 把 0 夹成 1），
        /// 稀有度族 ≤ 十几。666 与上述任何一档都不重叠，且能原样穿过 stopBlock 的夹取。
        /// </summary>
        public const int RefreshRequestCode = 666;

        /// <summary>
        /// 本状态是否支持刷新重随。默认 false：只有三选一系状态（Stat / 升级链）覆盖为 true。
        ///
        /// 【为什么需要本标志】刷新按钮只在支持刷新的 UI 上显示，但防御性仍需拦住
        /// 非法 666（例如埋点/伪协议注入），避免被当成「选第 6 项」进入 AfterResponse。
        /// </summary>
        protected virtual bool SupportsRefresh { get { return false; } }

        /// <summary>
        /// 刷新重随钩子：仅在「消耗刷新次数成功」后、重新弹出事件块之前调用。
        ///
        /// 派生状态在这里为下一轮重随做准备（例如 Stat 状态复用已解析稀有度、
        /// 重置幸运值与候选缓存），**不要**在这里改 index/推进状态机。
        /// </summary>
        protected virtual void OnRefreshReroll( FsBattleLogic battle , FsCmd cmd )
        {
        }

        /// <summary>
        /// 尝试把本帧的 cmd 当作「刷新请求」处理。
        ///
        /// 返回 true 表示本帧已被刷新逻辑消费：调用方必须跳过 AfterResponse 与
        /// ChangeState/NextState（刷新不消耗回合轮次，只有真正的选择才推进）。
        ///
        /// 【两种模式下的重新弹出】
        /// 实时模式：玩家点刷新那一帧，FsBattleWaveEventInteract.CheckBlock 已经走完
        /// FinishGameBlock（解订 FinishEventArgs + VarBoolean=false + 清 GameBlock），
        /// 即事件块已被拆除。因此这里不能「原地不动」（会软锁），而是把
        /// IsPopGameEventBlock 置回 false，让下一帧自然重走
        /// BeforePopGameBlock → PopEventBlock，用新的种子重新弹出（与
        /// <see cref="FsBattleWave_RepeatUIReply_State"/> 多轮选择的翻页路径同构，
        /// 单次弹出、不会二次订阅）。这也顺带覆盖了「刷新次数为 0 被拒绝」的情况：
        /// 拒绝时同样重弹，界面恢复可交互，只是候选不变。
        ///
        /// 回放模式：同样只置回 false，下一帧用同一 BlockReturn 序列（666 以后才出现
        /// 最终选择）重新跑一遍 BeforePopGameBlock。候选由
        /// TotalRefreshConsumed × RefreshRandSeedOffset 决定，实时/回放必然一致。
        /// </summary>
        protected bool TryHandleRefreshRequest( FsBattleLogic battle , FsCmd cmd )
        {
            if ( cmd == null || cmd.BlockReturn != RefreshRequestCode )
            {
                return false;
            }

            bool consumed = false;

            // 总开关：P10BattleSetting.EnableRefresh=0 时整场不接受刷新请求。
            // 与 UI 侧一致——关掉玩法后界面没有按钮，但回放流/异常包仍可能带着 666 进来，
            // 这里必须同样拒绝（不消耗、不改种子），否则「关了开关却仍能刷新」。
            bool globallyEnabled = battle == null || battle.P10DataService == null
                || battle.P10DataService.GetBattleSetting().EnableRefresh == 1;

            if ( SupportsRefresh && globallyEnabled && battle != null && battle.GlobalDynamicService != null )
            {
                consumed = battle.GlobalDynamicService.TryConsumeRefreshCount();
            }

            if ( consumed )
            {
                OnRefreshReroll(battle, cmd);
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $"★★★【刷新】重随 状态:{this.GetType().Name}  剩余次数:{battle.GlobalDynamicService.GetRefreshCount()}  累计已用:{battle.GlobalDynamicService.GetTotalRefreshConsumed()}  波次:{battle.CurrentWaveData?.WaveIndex}/{battle.ProcessorHelper?.TotalWave}", BattleLogType.BattlePhase);
#endif
            }
#if UNITY_EDITOR
            else
            {
                FsBattleLogUnity.Log(battle, $"【刷新】拒绝（不消耗、重弹原候选） 状态:{this.GetType().Name}  支持刷新:{SupportsRefresh}  剩余次数:{(battle != null && battle.GlobalDynamicService != null ? battle.GlobalDynamicService.GetRefreshCount() : 0)}", BattleLogType.BattlePhase);
            }
#endif

            IsPopGameEventBlock = false;
            return true;
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);
        }


        /// <summary>
        /// 判断是否需要弹出游戏事件块
        ///
        /// 重写此方法实现自定义的UI弹出逻辑
        /// - 返回true: 弹出UI等待玩家交互
        /// - 返回false: 跳过UI交互，直接进入next状态
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="cmd">当前帧命令</param>
        /// <returns>是否需要弹出UI</returns>
        virtual protected bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            return true;
        }

        /// <summary>
        /// UI响应完成后的回调
        ///
        /// 重写此方法处理玩家的选择结果
        /// - 可从cmd.BlockReturn获取玩家选择的索引
        /// - 可执行buff应用、物品发放等逻辑
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="cmd">当前帧命令（cmd.BlockReturn包含UI响应结果）</param>
        // 默认保留旧状态行为；需要合法选项校验的状态可拒绝回复并重发缓存 UI。
        protected virtual bool ValidateResponse(FsBattleLogic battle, FsCmd cmd) => true;

        virtual protected void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
        }



        override public FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            if ( battle.IsReplayMode )  // in replay mode 
            {
                if ( !IsPopGameEventBlock )
                {
                    if ( !BeforePopGameBlock(battle, cmd) )
                    {
                        ChangeState(owner.Fsm, next.GetType());
                    }else
                    {
                        IsPopGameEventBlock = true;
                    }
                }
                
                if ( cmd.BlockReturn != 0 )
                {
                    // 刷新请求：消费刷新次数后重随候选，不推进状态机（不消耗回合轮次）
                    if ( TryHandleRefreshRequest(battle, cmd) )
                    {
                        return FsBattleWaveProcessResult.NoResult();
                    }
                    if (!ValidateResponse(battle, cmd))
                    {
                        if (!battle.IsReplayMode) battle.PopEventBlock(owner.Processor);
                        return FsBattleWaveProcessResult.NoResult();
                    }
                    AfterResponse(battle, cmd);
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle, $"★★★【UI回复】状态: {this.GetType().Name}  选择: {cmd.BlockReturn}  波次: {battle.CurrentWaveData?.WaveIndex}/{battle.ProcessorHelper?.TotalWave}  类型: {battle.CurrentWaveData?.WaveType}", BattleLogType.BattlePhase);
#endif
                    ChangeState(owner.Fsm, next.GetType());
                }
            }else // in real time mode 
            {
                if (!IsPopGameEventBlock)
                {
                    if ( !BeforePopGameBlock(battle, cmd) )
                    {
                        ChangeState(owner.Fsm, next.GetType());
                    }else
                    {
                        battle.PopEventBlock(owner.Processor);
                        IsPopGameEventBlock = true;
                    }
                }else
                {
#if UNITY_EDITOR
                    UnityEngine.Debug.Log($"[FsBattleWave_WaitUIReply_State] ProcessFrame, cmd.BlockReturn={cmd.BlockReturn}  {owner.Fsm.HasData(eventBlockKey)}");
#endif
                    if ( owner.Fsm.HasData(eventBlockKey) )
                    {
                        var block = owner.Fsm.GetData<UnityGameFramework.Runtime.VarBoolean>(eventBlockKey);
                        if ( block == false )
                        {
                            // 刷新请求：消费刷新次数后重随候选并重新弹出事件块，不推进状态机。
                            // 点击刷新那一帧 FinishGameBlock 已把事件块拆掉（VarBoolean=false），
                            // 所以这里同样靠 IsPopGameEventBlock=false 让下一帧重走弹出流程。
                            if ( TryHandleRefreshRequest(battle, cmd) )
                            {
                                return FsBattleWaveProcessResult.NoResult();
                            }
                            if (!ValidateResponse(battle, cmd))
                            {
                                battle.PopEventBlock(owner.Processor);
                                return FsBattleWaveProcessResult.NoResult();
                            }
                            AfterResponse(battle, cmd);
#if UNITY_EDITOR
                            FsBattleLogUnity.Log(battle, $"★★★【UI回复】状态: {this.GetType().Name}  选择: {cmd.BlockReturn}  波次: {battle.CurrentWaveData?.WaveIndex}/{battle.ProcessorHelper?.TotalWave}  类型: {battle.CurrentWaveData?.WaveType}", BattleLogType.BattlePhase);
#endif
                            ChangeState(owner.Fsm, next.GetType());
                        }
                    }
                }
            }
            return FsBattleWaveProcessResult.NoResult();
        }

    }


    // ========== Region 3: 段落结束 ==========

    /// <summary>
    /// 玩家胜利结束状态
    ///
    /// 用途：标记波次战斗玩家胜利
    ///
    /// 行为：
    /// - OnEnter: 发送GE_BattlePhase_FinishWave(winTeam=PlayerTeam)
    /// - ProcessFrame: 返回BattlePlayerWinResult()通知ProcessorHelper处理胜利逻辑
    /// </summary>
    public class FsBattleWave_FinishWave_PlayerWin_State : FsBattleWave_State
    {
        public FsBattleWave_FinishWave_PlayerWin_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }
        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);

            var enermyData = Owner.Processor.EnermyData;
            if ( enermyData != null ) // 说明该波次处理了enermyData 
            {
                // 调用AfterFightService处理经验获取和升级波次插入
                battle.AfterFightService?.OnAfterFight(battle, enermyData);
            }

            var evt = GameEvent.Create<GE_BattlePhase_FinishWave>(battle.GetCurrentCmd());
            evt.winTeam = FsBattleWave_Team.PlayerTeam;
            evt.RaiseToBattle(battle);
            evt.Recycle();

        }

        public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            return FsBattleWaveProcessResult.BattlePlayerWinResult();
        }

    }

    /// <summary>
    /// 敌人胜利结束状态
    ///
    /// 用途：标记波次战斗敌人胜利（玩家失败）
    ///
    /// 行为：
    /// - OnEnter: 发送GE_BattlePhase_FinishWave(winTeam=EnermyTeam)
    /// - ProcessFrame: 返回BattleEnemyWinResult()通知ProcessorHelper处理失败逻辑
    /// </summary>
    public class FsBattleWave_FinishWave_EnermyWin_State : FsBattleWave_State
    {
        public FsBattleWave_FinishWave_EnermyWin_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }
        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);
            var evt = GameEvent.Create<GE_BattlePhase_FinishWave>(battle.GetCurrentCmd());
            evt.winTeam = FsBattleWave_Team.EnermyTeam;
            evt.RaiseToBattle(battle);
            evt.Recycle();

        }

        public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            return FsBattleWaveProcessResult.BattleEnemyWinResult();
        }

    }


    /// <summary>
    /// 事件交互完成结束状态
    ///
    /// 用途：标记事件波次（掉落、Buff选择等）交互完成
    ///
    /// 行为：
    /// - OnEnter: 发送GE_BattlePhase_FinishWave(winTeam=PlayerTeam)
    /// - ProcessFrame: 返回FinishEventInteract()通知ProcessorHelper进入下一波次
    /// </summary>
    public class FsBattleWave_FinishWave_FinishEvent_State : FsBattleWave_State
    {
        private bool playerDefeated;
        public FsBattleWave_FinishWave_FinishEvent_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }
        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);
            // 等整次事件属性修改结束后结算零血死亡，避免在 PMO 回退/重施的中间态死亡。
            battle.SettleEventPlayerDeaths();
            playerDefeated = !battle.HasLivingPlayerUnits();
            // 仅奖励事件检查累计经验，排除升级波次本身及 Fight 前置事件。
            // 先提交再通知结束，保证最后一个奖励事件也能进入新插入的升级波次。
            if (!playerDefeated && Owner.Processor.Data is WaveData_P10BattleEvent eventWave)
            {
                switch (eventWave.MechanismType)
                {
                    case P10BattleEventMechanismType.Adventure:
                    case P10BattleEventMechanismType.Loot:
                    case P10BattleEventMechanismType.Stat:
                    case P10BattleEventMechanismType.Scout:
                    case P10BattleEventMechanismType.Pact:
                    case P10BattleEventMechanismType.Combo:
                        battle.ResolvePendingExpLevelUps(eventWave);
                        break;
                }
            }
            var evt = GameEvent.Create<GE_BattlePhase_FinishWave>(battle.GetCurrentCmd());
            evt.winTeam = playerDefeated ? FsBattleWave_Team.EnermyTeam : FsBattleWave_Team.PlayerTeam;
            evt.RaiseToBattle(battle);
            evt.Recycle();

        }
        
        public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            if (playerDefeated) return FsBattleWaveProcessResult.BattleEnemyWinResult();
            return FsBattleWaveProcessResult.FinishEventInteract();
        }

    }


    

    /// <summary>
    /// 进入下一波次结束状态
    ///
    /// 用途：用于系统波次（如AllBegin）完成，不产生胜负结果
    ///
    /// 行为：
    /// - OnEnter: 发送GE_BattlePhase_FinishWave(winTeam=PlayerTeam)
    /// - ProcessFrame: 返回NextWave()通知ProcessorHelper切换到下一个WaveData
    /// </summary>
    public class FsBattleWave_FinishWave_NextWave_State : FsBattleWave_State
    {
        public FsBattleWave_FinishWave_NextWave_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }
        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);
            var evt = GameEvent.Create<GE_BattlePhase_FinishWave>(battle.GetCurrentCmd());
            evt.winTeam = FsBattleWave_Team.PlayerTeam;
            evt.RaiseToBattle(battle);
            evt.Recycle();

        }
        
        public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            return FsBattleWaveProcessResult.NextWave();
        }

    }

    // ========== Region 4: 战斗流程 ==========

    /// <summary>
    /// 等待所有单位完成上一阶段的动作
    ///
    /// 与WaitAllPlayer_State的区别：
    /// - WaitAllPlayer_State只检查玩家单位
    /// - WaitAllUnit_State检查所有单位（包括敌人）
    ///
    /// 用于战斗结束后等待死亡动画播放完毕
    /// </summary>
    public class FsBattleWave_WaitAllUnit_State : FsBattleWave_State
    {
        public FsBattleWave_WaitAllUnit_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }

        //protected：派生类 Fight_WinWaitAllUnit 的复活分支需要在就绪时 ChangeState(next)
        protected FsBattleWave_State next;
        public bool SetNext( FsBattleWave_State nextState )
        {
            next = nextState;
            return true;
        }

        protected List<FsUnitLogic> WaveTransitionUnits{ get; private set; } = new List<FsUnitLogic>();

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);

            WaveTransitionUnits = new List<FsUnitLogic>();
            WaveTransitionUnits.Clear();
            foreach (var unit in fsm.Owner.battle.EntityService.Units)
            {
                if ( !unit.EntityType.Equals(FsEntityType.Unit) ) continue;
                if (unit.IsTotalDead() || unit.IsRemoved) continue;
                WaveTransitionUnits.Add(unit);
            }
        }

        public bool IsAllUnitsHold(FsBattleLogic battle)
        {
            bool isAllReady = true;
            foreach (var unit in WaveTransitionUnits)
            {
                if ( unit == null || unit.IsRemoved ) continue;
                //波次胜利复活挂起的尸体：不等待其移除（永不 Remove），视为已就绪，
                //其复活在本状态全部就绪、切换前统一执行
                if (unit.IsDead && unit.PendingRelive) continue;
                if (unit.IsDead && !unit.IsRemoved )
                {
                    isAllReady = false;
                    break;
                }
                if ( !unit.IsUnitHold())
                {
                    isAllReady = false;
                    break;
                }
            }
            return isAllReady;
        }

        public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            if ( IsAllUnitsHold(battle))
            {
                ChangeState(owner.Fsm, next.GetType());
            }
            return FsBattleWaveProcessResult.NoResult();
        }
    }

    /// <summary>
    /// 玩家胜利后等待所有单位（含敌方 MoveBack）复位完成的状态。
    ///
    /// 继承自WaitAllUnit_State，等待双方所有单位就绪后进入胜利结束状态。
    /// 离开时发送GE_BattlePhase_FinishFight(winTeam=PlayerTeam)事件。
    /// </summary>
    public class FsBattleWave_Fight_WinWaitAllUnit_State : FsBattleWave_WaitAllUnit_State
    {
        public FsBattleWave_Fight_WinWaitAllUnit_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }

        public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            if ( IsAllUnitsHold(battle))
            {
                // 波次胜利复活：在离开 WinWait（OnLeave 发送 FinishFight/BattleEnd）之前执行，
                // 保证收尾事件链与 AfterFightService 看到的是复活后的阵容
                battle.ReviveDeadPlayersOnWaveEnd(cmd);
                ChangeState(owner.Fsm, next.GetType());
            }
            return FsBattleWaveProcessResult.NoResult();
        }

        protected override void OnLeave(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm, bool isShutdown)
        {
            var evt = GameEvent.Create<GE_BattlePhase_FinishFight>(battle.GetCurrentCmd());
            evt.winTeam = FsBattleWave_Team.PlayerTeam;
            evt.RaiseToBattle(fsm.Owner.battle);
            evt.Recycle();

            // 触发全局事件触发器（BattleEnd）
            battle.TriggerGlobalEvent(TriggerEntry.BattleEnd, new FsBattlePhaseInfo {
                Kind = BattlePhaseKind.BattleEnd,
                WinTeam = FsBattleWave_Team.PlayerTeam });

            base.OnLeave(fsm, isShutdown);
        }
    }

    /// <summary>
    /// 波次胜利复活登场演出状态（D6=A）。
    ///
    /// 位于 Fight_WinWaitAllUnit 与 FinishWave_PlayerWin 之间：
    /// - 进入前复活已在 WinWait 就绪分支统一执行（ReviveDeadPlayersOnWaveEnd → SetRelive 播 Birth + 保护窗）
    /// - 本状态按 Fight_ReliveBirthHoldTime 纯计时，保证 Birth 登场淡入不被胜利结算 / 下一波过渡截断
    /// - 开关关闭或无复活单位时 duration=0 立即穿透（条件恒真），不影响现网节奏
    /// - 败北路径（LoseWait）不经过本状态，敌人/挂起尸体走 CleanEntity 正常清理
    /// </summary>
    public class FsBattleWave_Fight_Relive_State : FsBattleWave_State
    {
        public FsBattleWave_Fight_Relive_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }

        private FsBattleWave_State next;
        public bool SetNext( FsBattleWave_State nextState )
        {
            next = nextState;
            return true;
        }

        /// <summary>是否有单位正在等复活登场演出，决定本状态是否真的计时等待</summary>
        private bool needHold;
        private float holdDuration;

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);
            needHold = false;
            holdDuration = 0f;
            foreach (var unit in battle.EntityService.Units)
            {
                if (unit.IsDead || unit.IsRemoved) continue;
                if (unit.WaitingForReliveBirth)
                {
                    needHold = true;
                    holdDuration = Mathf.Max(holdDuration, unit.ReliveBirthHoldTimer);
                }
            }
#if UNITY_EDITOR
            if (needHold)
                FsBattleLogUnity.Log(battle, $"【波次复活】登场演出等待 {holdDuration:F2}s", BattleLogType.BattlePhase);
#endif
        }

        public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            // 无复活单位：立即放行（与 ApplyCachedBuffs 等空状态一致，AlwaysTrue 一帧穿透）
            if (!needHold)
            {
                ChangeState(owner.Fsm, next.GetType());
                return FsBattleWaveProcessResult.NoResult();
            }
            // 保护窗由 LogicFrame 计时清除；状态侧按最长 holdDuration 等待，双重兜底防死锁
            bool allDone = true;
            foreach (var unit in battle.EntityService.Units)
            {
                if (unit.IsDead || unit.IsRemoved) continue;
                if (unit.WaitingForReliveBirth)
                {
                    allDone = false;
                    break;
                }
            }
            if (!allDone && GetStateTime() < holdDuration + 0.5f) return FsBattleWaveProcessResult.NoResult();
            ChangeState(owner.Fsm, next.GetType());
            return FsBattleWaveProcessResult.NoResult();
        }
    }

    /// <summary>
    /// 敌人胜利后等待所有单位（含玩家 MoveBack）复位完成的状态。
    ///
    /// 继承自WaitAllUnit_State，等待双方所有单位就绪后进入失败结束状态。
    /// 离开时发送GE_BattlePhase_FinishFight(winTeam=EnermyTeam)事件。
    /// </summary>
    public class FsBattleWave_Fight_LoseWaitAllUnit_State : FsBattleWave_WaitAllUnit_State
    {        public FsBattleWave_Fight_LoseWaitAllUnit_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }

        protected override void OnLeave(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm, bool isShutdown)
        {
            var evt = GameEvent.Create<GE_BattlePhase_FinishFight>(battle.GetCurrentCmd());
            evt.winTeam = FsBattleWave_Team.EnermyTeam;
            evt.RaiseToBattle(fsm.Owner.battle);
            evt.Recycle();

            // 触发全局事件触发器（BattleEnd）
            battle.TriggerGlobalEvent(TriggerEntry.BattleEnd, new FsBattlePhaseInfo {
                Kind = BattlePhaseKind.BattleEnd,
                WinTeam = FsBattleWave_Team.EnermyTeam });

            base.OnLeave(fsm, isShutdown);
        }
    }

    /// <summary>
    /// 核心战斗状态
    ///
    /// 进入时发送GE_BattlePhase_WaveFunctionalStart(FsWavePhase.Fight)事件
    /// 每帧检测胜负条件：
    /// - 敌人全部死亡 → 切换到Fight_WinWaitAllUnit_State
    /// - 玩家全部死亡 → 切换到Fight_LoseWaitAllUnit_State
    /// </summary>
    public class FsBattleWave_Fight_State : FsBattleWave_State
    {
        public FsBattleWave_Fight_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }

        FsBattleWave_State win;
        FsBattleWave_State lose;

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);
            // 正式开战前统一打乱双方单位轮询；本帧实体更新已结束，下一帧使用新顺序。
            if (battle.IsDuelMode)
                battle.ShuffleDuelUnitUpdateOrder(Owner.Processor.GetWaveRandomSeed());
            var evt = GameEvent.Create<GE_BattlePhase_WaveFunctionalStart>(battle.GetCurrentCmd());
            evt. phase = FsWavePhase.Fight;
            evt.RaiseToBattle(battle);
            evt.Recycle();

            // 触发全局事件触发器（BattleStart）
            battle.TriggerGlobalEvent(TriggerEntry.BattleStart, new FsBattlePhaseInfo {
                Kind = BattlePhaseKind.BattleStart,
                WinTeam = FsBattleWave_Team.None });

            // 狂暴战意条：进入真正开打状态时启动（普通/非 Fight 路径在 StartWave 内判空自动 return）
            battle.BossMadService.StartWave(battle, Owner.Processor.EnermyData);
        }

        protected override void OnLeave(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm, bool isShutdown)
        {
            battle.BossMadService.Stop(battle);
            base.OnLeave(fsm, isShutdown);
        }

        public bool SetWinNext(FsBattleWave_State winNext)
        {
            if ( winNext == null) return false;
            win = winNext;
            return true;
        }

        public bool SetLoseNext(FsBattleWave_State loseNext)
        {
            if ( loseNext == null) return false;
            lose = loseNext;
            return true;
        }

        override public FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            return ProcessFight(battle, cmd);
        }

        private FsBattleWaveProcessResult ProcessFight(FsBattleLogic battle, FsCmd cmd )
        {
            battle.BossMadService.Tick(battle, cmd);
            var _winTeam = (FsBattleWave_Team)battle.GetWinTeamID();

            if ( _winTeam == FsBattleWave_Team.PlayerTeam)
            {
                var evt = GameEvent.Create<GE_BattlePhase_SoftFinishFight>(battle.GetCurrentCmd());
                evt.winTeam = _winTeam;
                evt.RaiseToBattle(battle);
                evt.Recycle();
                ChangeState(Owner.Fsm, win.GetType());
            } else if ( _winTeam == FsBattleWave_Team.EnermyTeam )
            {
                var evt = GameEvent.Create<GE_BattlePhase_SoftFinishFight>(battle.GetCurrentCmd());
                evt.winTeam = _winTeam;
                evt.RaiseToBattle(battle);
                evt.Recycle();
                ChangeState(Owner.Fsm, lose.GetType());
            }
            return FsBattleWaveProcessResult.NoResult();
        }
    }


    // ========== Region 5: 升级路由 ==========

    /// <summary>
    /// Click Upgrade State - 玩家在 UI 上点击选择稀有度
    /// 根据 P10BattleSetting.DefaultUpgradeRarityWeight 随机选取稀有度，然后发送事件让 UI 显示确认
    /// </summary>
    public class FsBattleWave_ClickUpgradeState : FsBattleWave_WaitUIReply_State
    {
        public bool isDefaultUpgrade = true;
        public void SetIsDefautUpgrade( bool isDefault )
        {
            isDefaultUpgrade = isDefault;
        }

        public FsBattleWave_ClickUpgradeState(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
            SetEventBlockKey("ClickUpgrade");
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var randomSeed = Owner.Processor.GetWaveRandomSeed();
            var rarity = P10Ext.SelectUpgradeRarity(battle, isDefaultUpgrade, randomSeed);
            var baseRarity = P10Ext.GetBaseRarity(battle, isDefaultUpgrade);
            if ( baseRarity > rarity )
                rarity = baseRarity;
            BattleEventUtility.UpdateUpgradeSelectionCache(rarity: (int)rarity);
            var arg = GameEvent.Create<GE_BattlePhase_ClickUpgrade>(battle.GetCurrentCmd());
            arg.BaseRarity = baseRarity;
            arg.TargetRarity = rarity;
            arg.RaiseToBattle(battle);
            arg.Recycle();
            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            if ( isDefaultUpgrade )
            {
                BattleEventUtility.UpdateUpgradeSelectionCache(upgradeType: (int)BattleUpgradeType.SkillSelection);
            }
        }
    }

    /// <summary>
    /// Select Upgrade Type State - 选择升级类型
    /// 随机选择两个升级类型选项，发送事件让 UI 显示让玩家选择，然后根据选择进入对应状态
    /// </summary>
    public class FsBattleWave_SelectUpgradeTypeState : FsBattleWave_WaitUIReply_State
    {
        public bool isDefaultUpgrade = true;
        public void SetIsDefautUpgrade( bool isDefault )
        {
            isDefaultUpgrade = isDefault;
        }

        private FsBattleWave_State _skillSelectionState;
        private FsBattleWave_State _buffSelectionState;
        private FsBattleWave_State _miningState;
        private FsBattleWave_State _adventureState;
        private FsBattleWave_State _itemDropState;
        private FsBattleWave_State _finishState;

        public void InitUpgradeTypeStates(
            FsBattleWave_State skillSelectionState,
            FsBattleWave_State buffSelectionState,
            FsBattleWave_State miningState,
            FsBattleWave_State adventureState,
            FsBattleWave_State itemDropState,
            FsBattleWave_State finishState)
        {
            _skillSelectionState = skillSelectionState;
            _buffSelectionState = buffSelectionState;
            _miningState = miningState;
            _adventureState = adventureState;
            _itemDropState = itemDropState;
            _finishState = finishState;
        }

        public FsBattleWave_SelectUpgradeTypeState(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
            SetEventBlockKey("SelectUpgradeType");
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var randomSeed = Owner.Processor.GetWaveRandomSeed();

            // 获取缓存的稀有度
            var cache = BattleEventUtility.GetUpgradeSelectionCache();
            var rarity = (BattleRarity)cache.Rarity;

            // 随机选择两个升级类型选项
            var (leftType, rightType) = P10Ext.SelectTwoUpgradeTypes(battle, rarity, isDefaultUpgrade, randomSeed);

            // 保存选项到 BattleEventUtility
            BattleEventUtility.UpdateUpgradeTypeOptions((int)leftType, (int)rightType);

            // 发送事件，UI 返回选择的 UpgradeType
            var arg = GameEvent.Create<GE_BattlePhase_SelectUpgradeType>(battle.GetCurrentCmd());
            arg.Rarity = rarity;
            arg.LeftUpgradeType = leftType;
            arg.RightUpgradeType = rightType;
            arg.RaiseToBattle(battle);
            arg.Recycle();
 
            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {

            var upgradeType = (BattleUpgradeType)(cmd.BlockReturn % 100);

            BattleEventUtility.UpdateUpgradeSelectionCache(upgradeType: (int)upgradeType);

            // 根据 upgradeType 设置下一个状态
            SetNextStateByUpgradeType(battle, upgradeType);
        }

        private void SetNextStateByUpgradeType(FsBattleLogic battle, BattleUpgradeType upgradeType)
        {
            // 【升级挖矿已下线】Mining 分支已注释，落到 _ => _finishState（防呆：即使配表把它选出来也不会卡流程）
            FsBattleWave_State nextState = upgradeType switch
            {
                BattleUpgradeType.SkillSelection => _skillSelectionState,
                BattleUpgradeType.StatusUpgrade => _buffSelectionState,
                // BattleUpgradeType.Mining => _miningState,
                BattleUpgradeType.Adventure => _adventureState,
                BattleUpgradeType.DropItem => _itemDropState,
                _ => _finishState
            };
           

            // 直接设置 next 状态为对应的升级类型状态
            // 注意：这里需要通过 ChangeState 切换到目标状态
            // 因为 SetNext 已经被调用过了，我们需要在 AfterResponse 中直接切换状态
            if (nextState != null)
            {
                // ChangeState(Owner.Fsm, nextState.GetType());
                next = nextState;
            }
            else
            {
                UnityEngine.Debug.LogWarning($"[SelectUpgradeType] nextState is null, cannot change state!");
            }
        }
    }

    // ========== Region 6: 升级类型UI ==========

    /// <summary>
    /// SkillSelection State - 根据稀有度显示技能选择 UI
    ///
    /// pool / ignoreRarity 支持升级模式扩展（Exp 链路）：
    /// - All + false：现状技能三选一（模式 2 Skill）
    /// - BaseSkillOnly + true：技能解锁（模式 4 SkillUnlock，仅 SkillLogicType==1，遵循英雄选择，无视稀有度）
    /// - SkillAndCoreOnly + true：角色升级（模式 5 CharacterUpgrade，仅 SkillLogicType==1 或 ==2，遵循英雄选择，无视稀有度）
    /// - forceAutoGenOnly = true：只出 PMO 自动生成卡（模式 6 AutoGenSkill，英雄独立规划，与技能池无关）
    ///
    /// upgradeMode：由 processor 解析后传入（Default / Exp 链路），用于 ticket / lucky 的允许列表判定
    /// （见 P10Ext.IsTicketAllowedForUpgradeMode / IsLuckyUpgradeAllowedForUpgradeMode）。
    /// </summary>
    public class FsBattleWave_UpgradeSkillSelection_State : FsBattleWave_WaitUIReply_State
    {
        private readonly P10SkillSelectionPool m_Pool;
        private readonly bool m_IgnoreRarity;
        /// <summary>true = 只出 PMO 自动生成卡（不读技能池，英雄独立规划）</summary>
        private readonly bool m_ForceAutoGenOnly;
        /// <summary>true = 正常技能池按 AutoGenSkillAppearRate 概率替换为自动生成卡（仅「技能三选一」模式开启）</summary>
        private readonly bool m_ApplyAutoGenAppearRate;
        /// <summary>本次升级链路解析出的模式（ticket / lucky 忽略列表判定用；默认技能三选一）</summary>
        private readonly P10UpgradeMode m_UpgradeMode;

        public FsBattleWave_UpgradeSkillSelection_State(
            IFsBattleWaveProcessor processor,
            FsBattleLogic battle,
            P10SkillSelectionPool pool = P10SkillSelectionPool.All,
            bool ignoreRarity = false,
            bool forceAutoGenOnly = false,
            bool applyAutoGenAppearRate = false,
            P10UpgradeMode upgradeMode = P10UpgradeMode.Skill) : base(processor, battle)
        {
            m_Pool = pool;
            m_IgnoreRarity = ignoreRarity;
            m_ForceAutoGenOnly = forceAutoGenOnly;
            m_ApplyAutoGenAppearRate = applyAutoGenAppearRate;
            m_UpgradeMode = upgradeMode;
        }

        protected override bool SupportsRefresh { get { return true; } }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            // 刷新重随：同一轮内换种子重抽（候选与幸运都重算，稀有度仍取缓存，不重摇品质）。
            // TotalRefreshConsumed 为整场累计消耗数，回放时由同一 BlockReturn 序列重演，种子必然一致；
            // 为 0 时退化为原来的波次种子（旧回放逐位兼容）。
            var randomSeed = Owner.Processor.GetWaveRandomSeed();
            var refreshUsed = battle.GlobalDynamicService != null ? battle.GlobalDynamicService.GetTotalRefreshConsumed() : 0;
            if (refreshUsed != 0)
            {
                var refreshSeedOffset = battle.P10DataService != null ? battle.P10DataService.GetBattleSetting().RefreshRandSeedOffset : 0;
                randomSeed += refreshUsed * refreshSeedOffset;
            }

            // 获取缓存的稀有度
            var cache = BattleEventUtility.GetUpgradeSelectionCache();
            var rarity = (BattleRarity)cache.Rarity;

            // 获取幸运升级选项（upgradeMode 命中忽略列表 → 全 0，不显示幸运角标也不抬升稀有度）
            var luckUpgrade = P10Ext.GetUpgradeOption(battle, rarity, randomSeed, m_UpgradeMode);

            // 缓存幸运升级（供 AfterResponse 构造 FsSelectionDoneInfo 时填 LuckUpgradeLevel）
            BattleEventUtility.UpdateLuckUpgradeCache(luckUpgrade.ToArray());

            List<BattleSkillSelectionItem> skillSelItems;
            if (m_ForceAutoGenOnly)
            {
                // 模式 6：只出自动生成卡（英雄独立规划；不读技能池）
                skillSelItems = P10Ext.GetAutoGenSelectionItemsByRarity(
                    battle, (int)rarity, randomSeed, luckUpgrade.ToArray());
            }
            else
            {
                // 根据稀有度和幸运升级获取技能选项（按候选池语义路由：现状 / 技能解锁 / 角色升级）
                skillSelItems = P10Ext.GetSkillSelectionByCharacterV2(
                    battle, (int)rarity, randomSeed, luckUpgrade.ToArray(), m_Pool, m_IgnoreRarity);

                // 无视稀有度的池子（技能解锁 / 角色升级）不再消费幸运升级 → 清 0，避免 UI 显示"幸运却无效果"
                if (m_IgnoreRarity)
                {
                    for (int i = 0; i < luckUpgrade.Count; i++)
                        luckUpgrade[i] = 0;
                }

                // 正常技能三选一：按 AutoGenSkillAppearRate 逐槽概率替换为 PMO 自动生成卡
                if (m_ApplyAutoGenAppearRate)
                {
                    skillSelItems = P10Ext.ApplyAutoGenSkillAppearRate(
                        battle, skillSelItems, (int)rarity, luckUpgrade.ToArray(), randomSeed);
                }
            }

            if (skillSelItems.Count <= 0)
            {
                UnityEngine.Debug.LogWarning("[SkillSelection] No skill items found for rarity");
                return false;
            }

            // 生成奖券数组（upgradeMode 命中忽略列表 / TicketEnable=0 → 全 0）
            int[] tickets = P10Ext.GenerateTicketsForOptions(battle, rarity, skillSelItems.Count, randomSeed + 500, m_UpgradeMode);

            // 缓存结果
            List<IWeightIdItem> weightItems = new List<IWeightIdItem>(skillSelItems);
            BattleEventUtility.UpdateEventResultCache(0, 0, weightItems);
            BattleEventUtility.UpdateTicketsCache(tickets);

            // 发送技能选择事件
            var arg = GameEvent.Create<GE_BattlePhase_SkillEvent>(battle.GetCurrentCmd());
            arg.skillSelectionItems = skillSelItems.ToArray();
            arg.luckUpgrade = luckUpgrade.ToArray();
            arg.tickets = tickets;
            arg.eventId = 0;
            arg.rarity = rarity;
            arg.mapId = Owner.Processor.GetMapLevelID().Value;
            // 刷新元数据：剩余次数/是否置灰与逻辑层共享池同源（UI 只展示，不自行增减）
            arg.FillRefreshInfo(battle, SupportsRefresh);
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            var returnCode = cmd.BlockReturn;

            BattleEventUtility.TryGetEventResultFromCache(0, 0, out List<IWeightIdItem> items);
            var selectedItem = (BattleSkillSelectionItem)items[returnCode % 100];

            // 通过通用接口添加技能（内部已包含 SkillHandler.AddSkillSelection + AddSelectedSkill + info 事件）
            DealAddSkill(battle, selectedItem);

            // 触发全局事件触发器（SkillSelectionDone + ThreeSelectDone）—— 技能三选一完成
            BattleEventUtility.TryGetLuckUpgradeFromCache(returnCode % 100, out int luckLevel);
            battle.TriggerThreeSelectDone(TriggerEntry.SkillSelectionDone, new FsSelectionDoneInfo {
                Kind = SelectionKind.SkillSelection,
                IsRightSelected = (returnCode % 100) == (items.Count - 1),  // 最右侧选项（三选一 = 索引 2）
                SkillSelectionKey = selectedItem.SkillSelectionKey,
                LuckUpgradeLevel = luckLevel });

            // 添加奖券
            int selectedIndex = returnCode % 100;
            if (BattleEventUtility.TryGetTicketsFromCache(selectedIndex, out int ticketCount))
            {
                battle.AddTicket(ticketCount, Owner.Processor.Data);
            }
        }

        private void DealAddSkill(FsBattleLogic battle, BattleSkillSelectionItem item)
        {
            var unitId = item.characterId;

            List<FsUnitLogic> targetUnits = new List<FsUnitLogic>();
            if (unitId.Equals(SkillSelectionData.AllPlayer))
            {
                battle.EntityService.CollectAlivePlayerUnits(targetUnits);

            }
            else
            {
                battle.EntityService.CollectUnits(targetUnits, (battle, unit) =>
                {
                    return unit.Data.Id == unitId;
                });
            }

            P10Ext.ApplySkillSelection(battle, targetUnits, item.SkillSelectionKey);
        }

    }

    /// <summary>
    /// Buff State - 根据稀有度显示 Buff 选择 UI
    /// </summary>
    public class FsBattleWave_UpgradeBuff_State : FsBattleWave_WaitUIReply_State
    {
        public FsBattleWave_UpgradeBuff_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
        }

        /// <summary>属性三选一（经验升级链路的属性/Buff 页）支持刷新重抽。</summary>
        protected override bool SupportsRefresh { get { return true; } }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            // 刷新重随：同一轮内换种子重抽（稀有度仍取缓存，不重摇品质）。
            // TotalRefreshConsumed 只增不减，回放时由同一 BlockReturn 序列（若干次 666 + 最终选择）
            // 重演出同一个值 ⇒ 实时/回放种子一致；为 0 时退化为原来的波次种子（旧回放逐位兼容）。
            var randomSeed = Owner.Processor.GetWaveRandomSeed();
            var refreshUsed = battle.GlobalDynamicService != null ? battle.GlobalDynamicService.GetTotalRefreshConsumed() : 0;
            if (refreshUsed != 0)
            {
                var refreshSeedOffset = battle.P10DataService != null ? battle.P10DataService.GetBattleSetting().RefreshRandSeedOffset : 0;
                randomSeed += refreshUsed * refreshSeedOffset;
            }

            // 获取缓存的稀有度（Exp 链路由 ClickUpgrade/DefaultUpgrade 事先写入，本状态不重摇）
            var cache = BattleEventUtility.GetUpgradeSelectionCache();
            var rarity = (BattleRarity)cache.Rarity;

            // 幸运升级选项（本状态 = 属性/Buff 链路，模式按 Property 参与忽略列表判定）
            var luckUpgrade = P10Ext.GetUpgradeOption(battle, rarity, randomSeed, P10UpgradeMode.Property);

            // 根据稀有度和幸运升级获取 Buff 选项（使用加权选择）
            List<BattleSkillSelectionItem> buffItems = P10Ext.GetWeightedTeamPropertyItemsByRarity(battle, (int)rarity, randomSeed, luckUpgrade.ToArray());

            if (buffItems.Count <= 0)
            {
                UnityEngine.Debug.LogWarning("[Buff] No buff items found for rarity");
                return false;
            }

            // 生成奖券数组
            int[] tickets = P10Ext.GenerateTicketsForOptions(battle, rarity, buffItems.Count, randomSeed + 600, P10UpgradeMode.Property);

            // 缓存结果
            List<IWeightIdItem> weightItems = new List<IWeightIdItem>(buffItems);
            BattleEventUtility.UpdateEventResultCache(0, 0, weightItems);
            BattleEventUtility.UpdateTicketsCache(tickets);

            // 发送 Buff 选择事件
            var arg = GameEvent.Create<GE_BattlePhase_BuffEvent>(battle.GetCurrentCmd());
            arg.skillSelectionItems = buffItems.ToArray();
            arg.luckUpgrade = luckUpgrade.ToArray();
            arg.tickets = tickets;
            arg.eventId = 0;
            arg.mapId = Owner.Processor.GetMapLevelID().Value;
            arg.rarity = rarity;
            // 刷新元数据：剩余次数/是否置灰与逻辑层共享池同源（UI 只展示，不自行增减）
            arg.FillRefreshInfo(battle, SupportsRefresh);
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            var returnCode = cmd.BlockReturn;

            BattleEventUtility.TryGetEventResultFromCache(0, 0, out List<IWeightIdItem> items);
            var selectedItem = (BattleSkillSelectionItem)items[returnCode % 100];

            AddSkillSelectionToAllEntities(battle, selectedItem);

            // 添加奖券
            int selectedIndex = returnCode % 100;
            if (BattleEventUtility.TryGetTicketsFromCache(selectedIndex, out int ticketCount))
            {
                battle.AddTicket(ticketCount, Owner.Processor.Data);
            }

            var arg = GameEvent.Create<GE_BattlePhase_BuffEventResolve>(battle.GetCurrentCmd());
            arg.eventId = 0;
            arg.mapId = Owner.Processor.GetMapLevelID().Value;
            arg.skillSelectionKey = selectedItem.SkillSelectionKey;
            arg.RaiseToBattle(battle);
            arg.Recycle();
        }

        private void AddSkillSelectionToAllEntities(FsBattleLogic battle, BattleSkillSelectionItem item)
        {
            var unitId = item.characterId;
            if (unitId.Equals(SkillSelectionData.AllPlayer))
            {
                List<FsUnitLogic> units = new List<FsUnitLogic>();
                battle.EntityService.CollectAlivePlayerUnits(units);
                foreach (var unit in units)
                {
                    unit.SkillHandler.AddSkillSelection(battle, item.SkillSelectionKey);
                }
            } else if ( unitId.Equals(SkillSelectionData.Team))
            {
                var waveData = Owner.Processor.Data;
                battle.GetTeamUpgrade(item, waveData);
            }
            else
            {
                foreach (var unit in battle.EntityService.CollectUnits(new List<FsUnitLogic>(), (battle, unit) => unit.Data.Id == unitId))
                {
                    unit.SkillHandler.AddSkillSelection(battle, item.SkillSelectionKey);
                }
            }
        }
    }


    /// <summary>
    /// 职业升级状态（Class Upgrade）
    /// 按稀有度（含幸运升级）抽取 3 个职业选项，UI 复用 DlgSkillEventUI，选中后全体存活 Player Unit 获得对应技能。
    /// 仅替换 ExpUpgrade 处理器中的原 Buff 升级；TicketBox / Debug 处理器仍使用 FsBattleWave_UpgradeBuff_State。
    /// </summary>
    public class FsBattleWave_ClassUpgrade_State : FsBattleWave_WaitUIReply_State
    {
        public FsBattleWave_ClassUpgrade_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
        }

        protected override bool SupportsRefresh { get { return true; } }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var randomSeed = Owner.Processor.GetWaveRandomSeed();

            // 刷新重随：同一轮内换种子重抽（稀有度仍取缓存，不重摇品质）。
            // TotalRefreshConsumed 为整场累计消耗数，回放时由同一 BlockReturn 序列重演，种子必然一致；
            // 为 0 时退化为原来的波次种子（旧回放逐位兼容）。
            var refreshUsed = battle.GlobalDynamicService != null ? battle.GlobalDynamicService.GetTotalRefreshConsumed() : 0;
            if (refreshUsed != 0)
            {
                var refreshSeedOffset = battle.P10DataService != null ? battle.P10DataService.GetBattleSetting().RefreshRandSeedOffset : 0;
                randomSeed += refreshUsed * refreshSeedOffset;
            }

            // 获取缓存的稀有度（Exp 链路由 ExpLevelUp 预缓存；Default 链路无预缓存 → 内联选并写缓存）
            var cache = BattleEventUtility.GetUpgradeSelectionCache();
            var rarity = (BattleRarity)cache.Rarity;
            if (cache.Rarity <= 0)
            {
                rarity = P10Ext.SelectUpgradeRarity(battle, isDefaultUpgrade: true, randomSeed);
                var baseRarity = P10Ext.GetBaseRarity(battle, isDefaultUpgrade: true);
                if (baseRarity > rarity)
                    rarity = baseRarity;
                BattleEventUtility.UpdateUpgradeSelectionCache(rarity: (int)rarity);
            }

            // 幸运升级选项（本状态即体系三选一，模式固定为 Class）
            var luckUpgrade = P10Ext.GetUpgradeOption(battle, rarity, randomSeed, P10UpgradeMode.Class);

            // 获取职业选项（主池按 ParentSkill=SS 前置筛选，抽取 3 个；是否按 ClassType 去重取
            // BattleSetting.ClassSelectionTypeDedupe —— 1 = 同流派最多 1 张，0/缺省 = 不去重；
            // 本层派系卡不够时回退到"全部派系技能（不限层）"补位，前置 SS 仍必须满足；不再按稀有度筛选）
            List<BattleSkillSelectionItem> classItems = P10Ext.GetClassSelectionItemsByParent(battle, randomSeed);

            if (classItems.Count <= 0)
            {
                UnityEngine.Debug.LogWarning("[ClassUpgrade] No class items found for rarity");
                return false;
            }

            // 生成奖券数组（保留奖券机制；模式固定为 Class）
            int[] tickets = P10Ext.GenerateTicketsForOptions(battle, rarity, classItems.Count, randomSeed + 600, P10UpgradeMode.Class);

            // 缓存结果
            List<IWeightIdItem> weightItems = new List<IWeightIdItem>(classItems);
            BattleEventUtility.UpdateEventResultCache(0, 0, weightItems);
            BattleEventUtility.UpdateTicketsCache(tickets);

            // 发送职业升级选择事件（UI 复用 DlgSkillEventUI）
            var arg = GameEvent.Create<GE_BattlePhase_ClassUpgradeEvent>(battle.GetCurrentCmd());
            arg.skillSelectionItems = classItems.ToArray();
            arg.luckUpgrade = luckUpgrade.ToArray();
            arg.tickets = tickets;
            arg.eventId = 0;
            arg.mapId = Owner.Processor.GetMapLevelID().Value;
            arg.rarity = rarity;
            // 刷新元数据：剩余次数/是否置灰与逻辑层共享池同源（UI 只展示，不自行增减）
            arg.FillRefreshInfo(battle, SupportsRefresh);
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            var returnCode = cmd.BlockReturn;

            BattleEventUtility.TryGetEventResultFromCache(0, 0, out List<IWeightIdItem> items);
            var selectedItem = (BattleSkillSelectionItem)items[returnCode % 100];

            // 通过统一接口添加技能（内部 AddSkillSelection + AddSelectedSkill + 发 SkillEventResolve → 统一 BCU 文本 + 场景特效）
            List<FsUnitLogic> classUnits = new List<FsUnitLogic>();
            battle.EntityService.CollectAlivePlayerUnits(classUnits);
            P10Ext.ApplySkillSelection(battle, classUnits, selectedItem.SkillSelectionKey);

            // 触发全局事件触发器（ClassSkillSelected + ThreeSelectDone）——流派选择完成，携带所选流派类型
            var classData = battle.DataService.GetSkillSelectionData(selectedItem.SkillSelectionKey) as ClassSelectionData;
            battle.TriggerThreeSelectDone(TriggerEntry.ClassSkillSelected, new FsSelectionDoneInfo {
                Kind = SelectionKind.ClassSelection,
                SkillSelectionKey = selectedItem.SkillSelectionKey,
                ClassType = classData?.ClassType ?? ClassSelectionClassType.None });

            // 添加奖券
            int selectedIndex = returnCode % 100;
            if (BattleEventUtility.TryGetTicketsFromCache(selectedIndex, out int ticketCount))
            {
                battle.AddTicket(ticketCount, Owner.Processor.Data);
            }

            var arg = GameEvent.Create<GE_BattlePhase_ClassUpgradeResolve>(battle.GetCurrentCmd());
            arg.eventId = 0;
            arg.mapId = Owner.Processor.GetMapLevelID().Value;
            arg.skillSelectionKey = selectedItem.SkillSelectionKey;
            arg.RaiseToBattle(battle);
            arg.Recycle();
        }
    }

    /// <summary>
    /// Mixed Upgrade State - 混池三选一（模式 3）
    /// 同一稀有度体系下混合 SkillSelection 与 ClassSelection（50/50：2技能+1体系 或 2体系+1技能）。
    /// 发 GE_BattlePhase_SkillEvent（与技能/体系同面板 DlgSkillEventUI，卡面按类型自渲染）；
    /// AfterResponse 按选中项类型分派技能/体系结算路径。
    /// </summary>
    public class FsBattleWave_UpgradeMixed_State : FsBattleWave_WaitUIReply_State
    {
        public FsBattleWave_UpgradeMixed_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
        }

        protected override bool SupportsRefresh { get { return true; } }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var randomSeed = Owner.Processor.GetWaveRandomSeed();

            // 刷新重随：同一轮内换种子重抽（稀有度仍取缓存，不重摇品质）。
            // TotalRefreshConsumed 为整场累计消耗数，回放时由同一 BlockReturn 序列重演，种子必然一致；
            // 为 0 时退化为原来的波次种子（旧回放逐位兼容）。
            var refreshUsed = battle.GlobalDynamicService != null ? battle.GlobalDynamicService.GetTotalRefreshConsumed() : 0;
            if (refreshUsed != 0)
            {
                var refreshSeedOffset = battle.P10DataService != null ? battle.P10DataService.GetBattleSetting().RefreshRandSeedOffset : 0;
                randomSeed += refreshUsed * refreshSeedOffset;
            }

            // 稀有度：缓存非空用缓存（Exp 链路），否则内联选 + 写缓存（Default 链路）
            var cache = BattleEventUtility.GetUpgradeSelectionCache();
            var rarity = (BattleRarity)cache.Rarity;
            if (cache.Rarity <= 0)
            {
                rarity = P10Ext.SelectUpgradeRarity(battle, isDefaultUpgrade: true, randomSeed);
                var baseRarity = P10Ext.GetBaseRarity(battle, isDefaultUpgrade: true);
                if (baseRarity > rarity)
                    rarity = baseRarity;
                BattleEventUtility.UpdateUpgradeSelectionCache(rarity: (int)rarity);
            }

            // 幸运升级选项（本状态即混池，模式固定为 Mixed）
            var luckUpgrade = P10Ext.GetUpgradeOption(battle, rarity, randomSeed, P10UpgradeMode.Mixed);

            // 缓存幸运升级（选中技能卡时 AfterResponse 填 LuckUpgradeLevel）
            BattleEventUtility.UpdateLuckUpgradeCache(luckUpgrade.ToArray());

            // 生成混池选项（2+1 / 1+2，50/50）
            List<BattleSkillSelectionItem> mixedItems = P10Ext.GetMixedSelectionItemsByRarity(battle, (int)rarity, randomSeed, luckUpgrade.ToArray());

            if (mixedItems.Count <= 0)
            {
                UnityEngine.Debug.LogWarning("[MixedUpgrade] No mixed items found for rarity");
                return false;
            }

            // 生成奖券数组（模式固定为 Mixed）
            int[] tickets = P10Ext.GenerateTicketsForOptions(battle, rarity, mixedItems.Count, randomSeed + 500, P10UpgradeMode.Mixed);

            // 缓存结果
            List<IWeightIdItem> weightItems = new List<IWeightIdItem>(mixedItems);
            BattleEventUtility.UpdateEventResultCache(0, 0, weightItems);
            BattleEventUtility.UpdateTicketsCache(tickets);

            // 发送技能选择事件（UI 复用 DlgSkillEventUI，技能/体系卡按类型自渲染）
            var arg = GameEvent.Create<GE_BattlePhase_SkillEvent>(battle.GetCurrentCmd());
            arg.skillSelectionItems = mixedItems.ToArray();
            arg.luckUpgrade = luckUpgrade.ToArray();
            arg.tickets = tickets;
            arg.eventId = 0;
            arg.rarity = rarity;
            arg.mapId = Owner.Processor.GetMapLevelID().Value;
            // 刷新元数据：剩余次数/是否置灰与逻辑层共享池同源（UI 只展示，不自行增减）
            arg.FillRefreshInfo(battle, SupportsRefresh);
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            var returnCode = cmd.BlockReturn;

            BattleEventUtility.TryGetEventResultFromCache(0, 0, out List<IWeightIdItem> items);
            var selectedItem = (BattleSkillSelectionItem)items[returnCode % 100];
            int selectedIndex = returnCode % 100;

            // 按选中项类型分派结算：体系卡走 ClassUpgrade 路径，技能卡走 SkillSelection 路径
            var data = battle.DataService.GetSkillSelectionData(selectedItem.SkillSelectionKey);
            if (data is ClassSelectionData)
            {
                // 体系路径：全体 Player Unit 获得 + ClassSkillSelected 触发器 + ClassUpgradeResolve
                List<FsUnitLogic> classUnits = new List<FsUnitLogic>();
                battle.EntityService.CollectAlivePlayerUnits(classUnits);
                P10Ext.ApplySkillSelection(battle, classUnits, selectedItem.SkillSelectionKey);

                var classData = (ClassSelectionData)data;
                battle.TriggerThreeSelectDone(TriggerEntry.ClassSkillSelected, new FsSelectionDoneInfo
                {
                    Kind = SelectionKind.ClassSelection,
                    SkillSelectionKey = selectedItem.SkillSelectionKey,
                    ClassType = classData?.ClassType ?? ClassSelectionClassType.None,
                });

                var arg = GameEvent.Create<GE_BattlePhase_ClassUpgradeResolve>(battle.GetCurrentCmd());
                arg.eventId = 0;
                arg.mapId = Owner.Processor.GetMapLevelID().Value;
                arg.skillSelectionKey = selectedItem.SkillSelectionKey;
                arg.RaiseToBattle(battle);
                arg.Recycle();
            }
            else
            {
                // 技能路径：按角色/AllPlayer 应用 + SkillSelectionDone 触发器
                DealAddSkill(battle, selectedItem);

                BattleEventUtility.TryGetLuckUpgradeFromCache(selectedIndex, out int luckLevel);
                battle.TriggerThreeSelectDone(TriggerEntry.SkillSelectionDone, new FsSelectionDoneInfo
                {
                    Kind = SelectionKind.SkillSelection,
                    IsRightSelected = selectedIndex == (items.Count - 1),   // 最右侧选项
                    SkillSelectionKey = selectedItem.SkillSelectionKey,
                    LuckUpgradeLevel = luckLevel,
                });
            }

            // 奖券（两类路径共有）
            if (BattleEventUtility.TryGetTicketsFromCache(selectedIndex, out int ticketCount))
            {
                battle.AddTicket(ticketCount, Owner.Processor.Data);
            }
        }

        private void DealAddSkill(FsBattleLogic battle, BattleSkillSelectionItem item)
        {
            var unitId = item.characterId;

            List<FsUnitLogic> targetUnits = new List<FsUnitLogic>();
            if (unitId.Equals(SkillSelectionData.AllPlayer))
            {
                battle.EntityService.CollectAlivePlayerUnits(targetUnits);
            }
            else
            {
                battle.EntityService.CollectUnits(targetUnits, (battle, unit) =>
                {
                    return unit.Data.Id == unitId;
                });
            }

            P10Ext.ApplySkillSelection(battle, targetUnits, item.SkillSelectionKey);
        }
    }

    /// <summary>
    /// Adventure State - 根据稀有度显示冒险选择 UI
    /// </summary>
    public class FsBattleWave_UpgradeAdventure_State : FsBattleWave_WaitUIReply_State
    {
        public FsBattleWave_UpgradeAdventure_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var randomSeed = Owner.Processor.GetWaveRandomSeed();

            // 获取缓存的稀有度
            var cache = BattleEventUtility.GetUpgradeSelectionCache();
            var rarity = (BattleRarity)cache.Rarity;

            // 根据稀有度获取 Adventure 选项
            P10PropertyAdventureData adventureData = P10Ext.GetAdventureDataByRarity(battle, (int)rarity, randomSeed);

            if (adventureData == null)
            {
                UnityEngine.Debug.LogWarning("[Adventure] No adventure data found for rarity");
                return false;
            }

            // Adventure 改为确定性收益 + 确定性代价。
            // 不再根据 Adventure_PositiveWeight 随机成功/失败。
            const bool isRightPositive = true;

            // 缓存 Adventure 选择结果（保留旧字段仅为兼容）
            BattleEventUtility.UpdateAdventureSelectionCache(adventureData.Id, isRightPositive);

            // [SSEL] 技能获得：在弹 UI 前预抽左右两侧结果并缓存，
            // UI（SkillResultPanel 的 icon / 简化描述）与 AfterResponse 生效共用同一份结果。
            P10Ext.PredrawSkillObtain(battle, adventureData, randomSeed);

            // 发送 Adventure 选择事件给UI
            var arg = GameEvent.Create<GE_BattlePhase_AdventureEvent>(battle.GetCurrentCmd());
            arg.adventureData = adventureData;
            arg.isRightPositive = isRightPositive;
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override bool ValidateResponse(FsBattleLogic battle, FsCmd cmd)
        {
            var cache = BattleEventUtility.GetAdventureSelectionCache();
            return P10Ext.ValidateAdventureSkillObtainResponse(battle,
                battle.DataService.GetAdventureData(cache.AdventureId), cmd.BlockReturn);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            var returnCode = cmd.BlockReturn;

            // 获取缓存的冒险选择数据
            var cache = BattleEventUtility.GetAdventureSelectionCache();
            string adventureId = cache.AdventureId;

            // 获取 Adventure 数据（包含完整配置）
            var adventureData = battle.DataService.GetAdventureData(adventureId);
            if (adventureData == null)
            {
                UnityEngine.Debug.LogError($"[Adventure] Adventure data not found: {adventureId}");
                return;
            }

            // 102 为两侧都无奖励时的无代价离开；非法/不可用选项不结算。
            int option = returnCode % 100;
            if (option == 2 && !P10Ext.IsAdventureSkillObtainOptionAvailable(adventureData, true)
                && !P10Ext.IsAdventureSkillObtainOptionAvailable(adventureData, false)) return;
            if (option != 0 && option != 1) return;
            bool isLeftSelected = option == 0;
            if (adventureData.skillObtainApplied
                || !P10Ext.IsAdventureSkillObtainOptionAvailable(adventureData, isLeftSelected)) return;

            // 应用冒险效果：左右两侧都是收益+代价同时生效
            ApplyAdventureEffect(battle, adventureData, isLeftSelected);

            // 发送冒险结算事件；已无失败随机，isPositive 固定 true。
            var arg = GameEvent.Create<GE_BattlePhase_AdventureResolve>(battle.GetCurrentCmd());
            arg.adventureData = adventureData;
            arg.isLeftSelected = isLeftSelected;
            arg.isPositive = true;
            arg.RaiseToBattle(battle);
            arg.Recycle();
        }

        private void ApplyAdventureEffect(FsBattleLogic battle, P10PropertyAdventureData adventureData, bool isLeftSelected)
        {
            FsUnitPropertyModifyConfig config;
            string desc;

            if (isLeftSelected)
            {
                config = MergeAdventureConfigs(adventureData.leftEffectConfig,adventureData.leftNegativeEffectConfig);
            }
            else
            {
                config = MergeAdventureConfigs(adventureData.rightPositiveEffectConfig,adventureData.rightNegativeEffectConfig);
            }

            // 新 Adventure 事件优先使用事件级 ResultDesc。
            // 旧 P10BattleAdventure 没有 ResultDesc 时，回退原描述组合。
            desc = adventureData.resultDesc;
            if (string.IsNullOrEmpty(desc))
            {
                desc = isLeftSelected ? CombineAdventureDesc(adventureData.leftDesc, adventureData.leftNegDesc) : CombineAdventureDesc(adventureData.rightPosDesc, adventureData.rightNegDesc);
            }

            var batch = isLeftSelected ? adventureData.leftSkillObtainResults : adventureData.rightPositiveSkillObtainResults;
            if (batch != null) P10Ext.ApplySkillObtainResult(battle, adventureData, isLeftSelected, desc);

            if (config.modifiers != null && config.modifiers.Length > 0)
            {
                List<FsUnitLogic> units = new List<FsUnitLogic>();
                battle.EntityService.CollectAlivePlayerUnits(units);

                foreach (var unit in units)
                {
                    string rewardTitle = adventureData.Title != null && adventureData.Title.StartsWith("[DIALOGUE]", System.StringComparison.Ordinal)
                        ? (adventureData.EventTitle ?? "冒险奖励")
                        : (adventureData.Title ?? "冒险奖励");
                    unit.SkillHandler.AddTeamPropertySkill(battle,adventureData.Id,config,rewardTitle,desc,"");
                }
            }

            // [SSEL] 技能获得：直接使用 BeforePopGameBlock 的预抽结果，**不再二次抽卡**（否则 UI 与生效不一致）
            P10Ext.ApplySkillObtainResult(battle, adventureData, isLeftSelected, desc);

            // [EADD] 后续波次追加敌方单位（与 P10BattleEvent 事件波同口径：整局累积、无场数）
            if (isLeftSelected)
            {
                P10Ext.ApplyAdventureEnemyAdd(battle, adventureData.leftEffectEnemyAddConfig, adventureData.Id, "LeftConfig");
                P10Ext.ApplyAdventureEnemyAdd(battle, adventureData.leftNegativeEffectEnemyAddConfig, adventureData.Id, "LeftNegConfig");
            }
            else
            {
                P10Ext.ApplyAdventureEnemyAdd(battle, adventureData.rightPositiveEffectEnemyAddConfig, adventureData.Id, "RightPosConfig");
                P10Ext.ApplyAdventureEnemyAdd(battle, adventureData.rightNegativeEffectEnemyAddConfig, adventureData.Id, "RightNegConfig");
            }
        }

        private static FsUnitPropertyModifyConfig MergeAdventureConfigs(FsUnitPropertyModifyConfig first,FsUnitPropertyModifyConfig second)
        {
            bool firstEmpty = first.modifiers == null || first.modifiers.Length == 0;
            bool secondEmpty = second.modifiers == null || second.modifiers.Length == 0;

            if (firstEmpty) return second;
            if (secondEmpty) return first;

            var modifiers = new FsUnitPropertyModify[first.modifiers.Length + second.modifiers.Length];

            System.Array.Copy(first.modifiers, 0, modifiers, 0, first.modifiers.Length);
            System.Array.Copy(second.modifiers, 0, modifiers, first.modifiers.Length, second.modifiers.Length);

            return new FsUnitPropertyModifyConfig
            {
                modifiers = modifiers
            };
        }

        private static string CombineAdventureDesc(string positiveDesc, string negativeDesc)
        {
            if (string.IsNullOrEmpty(positiveDesc))
                return negativeDesc ?? string.Empty;

            if (string.IsNullOrEmpty(negativeDesc))
                return positiveDesc;

            return positiveDesc + "\n" + negativeDesc;
        }
    }

    /// <summary>
    /// Mining State - 显示 4x4 挖掘网格 UI
    /// </summary>
    public class FsBattleWave_UpgradeMining_State : FsBattleWave_WaitUIReply_State
    {
        public float MiningRate { get; private set; }
        public float MiningLuckyBounces { get; private set; }
        public float MiningCritRate { get; private set; }
        public float MiningCritLuckyBounces { get; private set; }
        public int MiningMinCount { get; private set; }

        public FsBattleWave_UpgradeMining_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var randomSeed = Owner.Processor.GetWaveRandomSeed();
            var cache = BattleEventUtility.GetUpgradeSelectionCache();
            var rarity = (BattleRarity)cache.Rarity;
            var rarityIdx = (int)rarity;

            // 生成挖掘序列
            var (successList, critList) = GenerateMiningSequence(battle, rarity, randomSeed);

            // 生成挖掘物品序列（根据成功序列从P10Ext.GetMiningItem中随机抽取）
            var (itemIdList, itemCountList) = GenerateMiningItem(battle, successList, critList, rarity, randomSeed);

            // 缓存序列
            BattleEventUtility.UpdateMiningSequenceCache(successList, critList);
            BattleEventUtility.UpdateMiningItemCache(itemIdList, itemCountList);

            // 发送事件到 UI
            var arg = GameEvent.Create<GE_BattlePhase_MiningEvent>(battle.GetCurrentCmd());
            arg.successList = successList;
            arg.critList = critList;
            arg.rarity = rarityIdx;
            arg.itemIdList = itemIdList;
            arg.itemCountList = itemCountList;
            arg.miningRate = MiningRate;
            arg.miningLuckyBouncs = MiningLuckyBounces;
            arg.miningCritRate = MiningCritRate;
            arg.mingingCritLuckyBouncs = MiningCritLuckyBounces;
            arg.miningMinCount = MiningMinCount;
            arg.RaiseToBattle(battle);
            arg.Recycle();


            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            int clickedIndex = cmd.BlockReturn % 100;

            BattleEventUtility.TryGetMiningSequenceFromCache(out List<bool> successList, out List<bool> critList);
            BattleEventUtility.TryGetMiningItemFromCache(out List<int> itemIdList, out List<int> itemCountList);

            // 遍历成功列表，调用 battle.AddDropItem 存入 cache
            for (int i = 0; i < successList.Count; i++)
            {
                if (!successList[i]) continue;

                var itemId = itemIdList[i];
                var itemCount = itemCountList[i];
                battle.AddDropItem(itemId, itemCount);
            }

            // 发送 Resolve 事件
            var resolveArg = GameEvent.Create<GE_BattlePhase_MiningResolve>(battle.GetCurrentCmd());
            resolveArg.RaiseToBattle(battle);
            resolveArg.Recycle();
        }

        private (List<bool> successList, List<bool> critList) GenerateMiningSequence(FsBattleLogic battle, BattleRarity rarity, int randomSeed)
        {
            var setting = battle.P10DataService.GetBattleSetting();
            var rarityIndex = P10Ext.RarityToIndex(rarity);
            int minCount = setting.MiningMinCount[rarityIndex];
            int maxCount = setting.MiningMaxCount[rarityIndex];
            float miningRate = P10Ext.GetMiningRate(battle, rarity);
            float critRate = P10Ext.GetMiningCrit(battle, rarity);
            MiningLuckyBounces = P10Ext.GetMiningLuckyBonus(battle, rarity);
            MiningCritLuckyBounces = P10Ext.GetMiningCritLuckyBonus(battle, rarity);
            MiningRate = miningRate;
            MiningCritRate = critRate;
            MiningMinCount = minCount;


            var random = new System.Random(randomSeed);
            int totalSlots = maxCount;

            var successList = new List<bool>(totalSlots);
            var critList = new List<bool>(totalSlots);

            bool chainBroken = false;

            for (int i = 0; i < totalSlots; i++)
            {
                bool isSuccess = false;

                if (i < minCount)
                {
                    // Guaranteed successes for first minCount slots
                    isSuccess = true;
                }
                else if (!chainBroken)
                {
                    // After minCount, each slot has miningRate chance
                    float roll = (float)random.NextDouble();
                    isSuccess = roll < miningRate;
                    if (!isSuccess)
                    {
                        chainBroken = true; // Once fail, all subsequent are false
                    }
                }

                bool isCrit = false;
                if (isSuccess)
                {
                    float critRoll = (float)random.NextDouble();
                    isCrit = critRoll < critRate;
                }

                successList.Add(isSuccess);
                critList.Add(isCrit);
            }

            return (successList, critList);
        }

        private (List<int> itemIdList, List<int> itemCountList) GenerateMiningItem(
            FsBattleLogic battle, List<bool> successList, List<bool> critList, BattleRarity rarity, int randomSeed)
        {
            // 【升级挖矿已下线】本状态已不再注册进任何 Processor 的状态表（见 §3.5 B-c）。
            // 奖励组不再读 MapLevel.MiningReward/MiningCritReward（列将删除），改传 0 → P10Ext 回落默认组 1001/1002。
            var random = new System.Random(randomSeed);
            var itemIdList = new List<int>(successList.Count);
            var itemCountList = new List<int>(successList.Count);
            for (int i = 0; i < successList.Count; i++)
            {
                if (!successList[i])
                {
                    itemIdList.Add(0);
                    itemCountList.Add(0);
                    continue;
                }
                var isCrit = critList[i];
                var selectedItem = P10Ext.WeightedPickMiningItem(battle, 0, rarity, isCrit, random);
                itemIdList.Add(selectedItem.itemId);
                itemCountList.Add(selectedItem.count);
            }
            return (itemIdList, itemCountList);
        }
    }

    // ========== Region 7: 升级结算 ==========

    /// <summary>
    /// 技能选择解析状态
    ///
    /// 进入时发送GE_BattlePhase_EventResolve事件，通知UI技能选择已完成
    /// 等待duration时间后进入结束状态
    /// </summary>
    public class FsBattleWave_SkillSelection_Resolve_State : FsBattleWave_State
    {
        public FsBattleWave_SkillSelection_Resolve_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);
            var evt = GameEvent.Create<GE_BattlePhase_EventResolve>(battle.GetCurrentCmd());
            evt.RaiseToBattle(battle);
            evt.Recycle();
        }

        public void SetNext( FsBattleWave_State next, float duration )
        {
            AddCondition(new FsBattleTimerCondition<FsBattleWave_SkillSelection_Resolve_State>(this,duration), next);
        }
    }

    /// <summary>
    /// Buff事件解析状态
    ///
    /// 进入时发送GE_BattlePhase_EventResolve事件，通知UI Buff选择已完成
    /// 等待duration时间后进入结束状态
    /// </summary>
    public class FsBattleWave_BuffEvent_Resolve_State : FsBattleWave_State
    {
        public FsBattleWave_BuffEvent_Resolve_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);
            var evt = GameEvent.Create<GE_BattlePhase_EventResolve>(battle.GetCurrentCmd());
            evt.RaiseToBattle(battle);
            evt.Recycle();
        }

        public void SetNext( FsBattleWave_State next, float duration )
        {
            AddCondition(new FsBattleTimerCondition<FsBattleWave_BuffEvent_Resolve_State>(this,duration), next);
        }
    }

    /// <summary>
    /// Adventure 结算状态 - 冒险选择后结算
    /// </summary>
    public class FsBattleWave_Adventure_Resolve_State : FsBattleWave_State
    {
        private float duration;
        private FsBattleWave_State next;

        public FsBattleWave_Adventure_Resolve_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
        }

        public void SetNext(FsBattleWave_State next, float duration)
        {
            this.next = next;
            this.duration = duration;
            AddCondition(new FsBattleTimerCondition<FsBattleWave_Adventure_Resolve_State>(this, duration), next);
        }
    }

    /// <summary>
    /// Mining 结算状态
    /// </summary>
    public class FsBattleWave_Mining_Resolve_State : FsBattleWave_State
    {
        private float duration;
        private FsBattleWave_State next;

        public FsBattleWave_Mining_Resolve_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
        }

        public void SetNext(FsBattleWave_State next, float duration)
        {
            this.next = next;
            this.duration = duration;
            AddCondition(new FsBattleTimerCondition<FsBattleWave_Mining_Resolve_State>(this, duration), next);
        }
    }



    /// <summary>
    /// BattleEventUIStatPage State —— 在 Stat_State 之前展示 UI 统计页面
    ///
    /// 流程：
    /// BeforePopGameBlock: 获取 MapLevel 和 EventID，发送 GE_BattlePhase_BattleEventUIStatPage 到 UI
    /// AfterResponse: 读取 cmd.BlockReturn 获取 UI 返回结果
    ///
    /// 数据流：WaveData → GE_BattlePhase_BattleEventUIStatPage(MapId, EventId) → UI（DlgBattleEventUIStatPage）
    ///       → FsBattleWave_FinishEventArgs → GameBlock → AfterResponse
    /// </summary>
    public class FsBattleWave_BattleEventUIStatPage_State : FsBattleWave_WaitUIReply_State
    {
        public FsBattleWave_BattleEventUIStatPage_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
            SetEventBlockKey("BattleEventUIStatPage");
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var randomSeed = Owner.Processor.GetWaveRandomSeed();

            // 获取 MapLevel 和 EventID
            var mapId = Owner.Processor.GetMapLevelID().Value > 0
                ? Owner.Processor.GetMapLevelID()
                : new MapLevelID(0);
            var eventId = new BattleWaveEventID(0);

            // 获取 eventID（从 WaveData 中读取）
            var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
            if (p10EventWave != null)
            {
                eventId = p10EventWave.EventIndex;
            }

            // 获取 StatData
            var statData = battle.DataService.GetBattleEventStatData(eventId);

            // 发送 GE_BattlePhase_BattleEventUIStatPage 到 UI
            var arg = GameEvent.Create<GE_BattlePhase_BattleEventUIStatPage>(battle.GetCurrentCmd());
            arg.MapId = mapId;
            arg.EventId = eventId;
            arg.StatData = statData;
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            int cmdReturn = cmd.BlockReturn % 100;
        }
    }



    // ========== Region 8: P10Event 公用 State ==========

    /// <summary>
    /// P10Event 进入内部的公用 State（所有 P10Event 子 Processor 的第一个 State）
    ///
    /// 用途：
    /// 1. 在 OnEnter 中发送 GE_BattlePhase_P10EventEnter，通知 BattleCommonUI
    ///    「已经进入 P10Event 内部」—— UI 把 NextWaveButton 切到 Inactive + 按 MechanismType
    ///    解析文字（Loot→ButtonDesc，其他→EventTitle）+ 播放 ButtonText 的 ... 四帧动画
    /// 2. 通过 FsBattleAlwaysTrueCondition 立即切换到下一个 State（一帧的广播作用，不阻塞流程）
    ///
    /// 使用方式：
    ///   p10EventEnter.SetNext(nextState);
    ///
    /// 数据流：WaveData_P10BattleEvent → GE_BattlePhase_P10EventEnter(P10EventData)
    ///       → GEV_BattlePhase_P10EventEnter → BattleCommonUI.OnP10EventEnter
    ///       → 按 P10EventData.MechanismType 自取数据 → SetInactive(text) + PlayDotsAnimation()
    /// </summary>
    public class FsBattleWave_P10EventEnter_State : FsBattleWave_State
    {
        public FsBattleWave_P10EventEnter_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
        }

        /// <summary>
        /// 设置下一状态（OnEnter 广播 P10EventEnter 事件后立即切走）
        /// </summary>
        public bool SetNext(FsBattleWave_State nextState)
        {
            AddCondition(new FsBattleAlwaysTrueCondition<FsBattleWave_P10EventEnter_State>(this), nextState);
            return true;
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);

            // 收集 P10EventData
            var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
            if (p10EventWave == null)
            {
                Debug.LogWarning("[P10EventEnter] p10EventWave is null, skip P10EventEnter event");
                return;
            }

            // 发送 GE_BattlePhase_P10EventEnter 到 Battle
            // 只携带 P10EventData，具体业务数据（LootData / EventTitle 等）由 UI 按 MechanismType 自取
            var evt = GameEvent.Create<GE_BattlePhase_P10EventEnter>(battle.GetCurrentCmd());
            evt.P10EventData = p10EventWave;
            evt.RaiseToBattle(battle);
            evt.Recycle();
        }
    }

    /// <summary>
    /// NextWaveButton 状态控制 State
    ///
    /// 用途：统一控制 BattleCommonUI NextWaveButton 的 Active/Inactive 状态和文字
    ///
    /// 使用方式：
    ///   var state = new FsBattleWave_NextWaveButtonState_State(processor, battle);
    ///   state.SetActive(true);   // Active：取 Data.ButtonDesc，停止 DotAnimation
    ///   state.SetActive(false);  // Inactive：取 Data.ButtonRunning，播放 DotAnimation
    ///   state.SetNext(nextState);
    ///
    /// OnEnter: 从 Owner.Processor.Data 读取 WaveData_P10BattleEvent，
    ///          按 _isActive 取 ButtonDesc / ButtonRunning 发送 GE_BattlePhase_NextWaveButtonState
    /// ProcessFrame: 立即切换到 _next State
    /// </summary>
    public class FsBattleWave_NextWaveButtonState_State : FsBattleWave_State
    {
        private bool _isActive;
        private FsBattleWave_State _next;

        public FsBattleWave_NextWaveButtonState_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
        }

        /// <summary>
        /// 设置是 Active 还是 Inactive
        /// true  → Active：取 Data.ButtonDesc，按钮停止 DotAnimation、可交互
        /// false → Inactive：取 Data.ButtonRunning，按钮播放 DotAnimation、不可交互
        /// </summary>
        public void SetActive(bool isActive)
        {
            _isActive = isActive;
        }

        /// <summary>
        /// 设置下一状态（OnEnter 发送事件后立即切换）
        /// </summary>
        public void SetNext(FsBattleWave_State nextState)
        {
            _next = nextState;
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);

            var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
            string text;
            if (_isActive)
            {
                text = p10EventWave?.ButtonDesc ?? "";
            }
            else
            {
                text = p10EventWave?.ButtonRunning ?? "";
            }

            var evt = GameEvent.Create<GE_BattlePhase_SetNextWaveButton>(battle.GetCurrentCmd());
            evt.IsActive = _isActive;
            evt.Text = text;
            evt.RaiseToBattle(battle);
            evt.Recycle();
        }

        public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            if (_next != null)
            {
                ChangeState(owner.Fsm, _next.GetType());
            }
            return FsBattleWaveProcessResult.NoResult();
        }
    }

    /// <summary>
    /// NextWaveButton UIReply 状态控制 State
    ///
    /// 用途：在 OnEnter 时将 NextWaveButton 设为 Active（取 Data.ButtonDesc），
    ///       等待 UI 响应后（AfterResponse）自动切回 Inactive（取 Data.ButtonRunning）
    ///
    /// 使用方式：
    ///   var state = new FsBattleWave_NextWaveButtonUIReply_State(processor, battle);
    ///   state.SetEventBlockKey("MyEventBlock");
    ///   state.SetNext(nextState);
    ///
    /// 数据流：
    ///   BeforePopGameBlock → GE_BattlePhase_SetNextWaveButton(IsActive=true, Text=Data.ButtonDesc)
    ///   AfterResponse       → GE_BattlePhase_SetNextWaveButton(IsActive=false, Text=Data.ButtonRunning)
    /// </summary>
    public class FsBattleWave_NextWaveButtonUIReply_State : FsBattleWave_WaitUIReply_State
    {
        public FsBattleWave_NextWaveButtonUIReply_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
            var text = p10EventWave?.ButtonDesc ?? "";

            // Fallback: 如果 ButtonDesc 为空，从 DataService 反查 EventTitle / EventDesc
            if (string.IsNullOrEmpty(text) && p10EventWave != null)
            {
                var eventData = battle.DataService.GetP10BattleEventData(
                    p10EventWave.MechanismType, p10EventWave.EventIndex);
                text = eventData?.ButtonDesc ?? eventData?.EventDesc ?? eventData?.EventTitle ?? "";
            }


            var evt = GameEvent.Create<GE_BattlePhase_SetNextWaveButton>(battle.GetCurrentCmd());
            evt.IsActive = true;
            evt.Text = text;
            evt.RaiseToBattle(battle);
            evt.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
            var text = p10EventWave?.ButtonRunning ?? "";

            // Fallback: 如果 ButtonRunning 为空，从 DataService 反查
            if (string.IsNullOrEmpty(text) && p10EventWave != null)
            {
                var eventData = battle.DataService.GetP10BattleEventData(
                    p10EventWave.MechanismType, p10EventWave.EventIndex);
                text = eventData?.ButtonRunning ?? eventData?.EventDesc ?? eventData?.EventTitle ?? "";
            }

            var evt = GameEvent.Create<GE_BattlePhase_SetNextWaveButton>(battle.GetCurrentCmd());
            evt.IsActive = false;
            evt.Text = text;
            evt.RaiseToBattle(battle);
            evt.Recycle();

            base.AfterResponse(battle, cmd);
        }
    }

    /// <summary>
    /// P10Event 通用 SpawnSceneEntity 阶段 - 在场景中生成事件的 Model + 出现特效
    ///
    /// 按 MechanismType 分派读取对应的 Data：
    ///   所有类型  → 从基类 FsP10BattleEventData.Model 读取（DR 的 EventModel 列）
    ///
    /// 行为：
    /// 1. 第一帧 ProcessFrame 中根据 Data.Model 创建 FsBattleEventObjLogic
    /// 2. 同时根据 BattleSetting.P10Event_AppearVFX spawn FxEntity 作为出现特效
    /// 3. isSpawn 守门，避免每帧生成
    /// 4. AlwaysTrueCondition 触发切到下一个 State
    /// </summary>
    public class FsBattleWave_P10BattleEvent_SpawnSceneEntity_State : FsBattleWave_State
    {
        private bool _isSpawn;

        public FsBattleWave_P10BattleEvent_SpawnSceneEntity_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            _isSpawn = false;
            base.OnEnter(fsm);
        }

        /// <summary>
        /// 设定下一个状态，等待 BattleSetting.P10Event_AppearDuration 秒后过渡
        /// </summary>
        public bool SetNext(FsBattleWave_State nextState)
        {
            var duration = Mathf.Max(0.05f, battle.P10DataService.GetBattleSetting().P10Event_AppearDuration);
            AddCondition(new FsBattleTimerCondition<FsBattleWave_P10BattleEvent_SpawnSceneEntity_State>(this, duration), nextState);
            return true;
        }

        /// <summary>
        /// 获取当前 P10Event 的 Model 名称（按 MechanismType 分派读取对应 Data）
        /// </summary>
        public static string GetEventModel(FsBattleLogic battle, WaveData_P10BattleEvent p10EventWave)
        {
            if (battle == null || p10EventWave == null)
                return null;

            switch (p10EventWave.MechanismType)
            {
                case P10BattleEventMechanismType.Battle:
                {
                    var data = battle.DataService.GetBattleEventFightData(p10EventWave.EventIndex);
                    return data?.Model;
                }
                case P10BattleEventMechanismType.Adventure:
                {
                    var data = battle.DataService.GetBattleEventAdventureData(p10EventWave.EventIndex);
                    return data?.Model;
                }
                case P10BattleEventMechanismType.Stat:
                {
                    var data = battle.DataService.GetBattleEventStatData(p10EventWave.EventIndex);
                    return data?.Model;
                }
                case P10BattleEventMechanismType.Loot:
                {
                    var data = battle.DataService.GetBattleEventLootData(p10EventWave.EventIndex);
                    return data?.Model;
                }
                case P10BattleEventMechanismType.Scout:
                {
                    var data = battle.DataService.GetBattleEventScoutData(p10EventWave.EventIndex);
                    return data?.Model;
                }
                case P10BattleEventMechanismType.Pact:
                {
                    var data = battle.DataService.GetBattleEventPactData(p10EventWave.EventIndex);
                    return data?.Model;
                }
                case P10BattleEventMechanismType.Mining:
                {
                    var data = battle.DataService.GetBattleEventMiningData(p10EventWave.EventIndex);
                    return data?.Model;
                }
                case P10BattleEventMechanismType.Combo:
                {
                    var data = battle.DataService.GetBattleEventComboData(p10EventWave.EventIndex);
                    return data?.Model;
                }
                default:
                    return null;
            }
        }

        public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            if (!_isSpawn)
            {
                var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
                if (p10EventWave == null)
                {
                    Debug.LogWarning("[P10BattleEvent_SpawnSceneEntity] p10EventWave is null, skip spawning");
                    _isSpawn = true;
                    return base.ProcessFrame(battle, cmd);
                }

                var setting = battle.P10DataService.GetBattleSetting();
                var ap = battle.DataService.GetEventObjPoint();

                string modelName = GetEventModel(battle, p10EventWave);

                // 1) Spawn Model (if available)
                if (!string.IsNullOrEmpty(modelName))
                {
                    var modelData = new FsBattleEventObjData
                    {
                        viewModel = modelName,
                        showDuration = 99999f,
                        hideDuration = setting.P10Event_HideDuration,
                        ap = ap,
                        useRollingOffset = false,
                        RollingSpeed = setting.P10Event_TransitionTime,
                        RollingTime = 0,
                    };
                    battle.CreateSceneEntity(modelName, ap.Position, ap.Euler, modelData);
                }
                else
                {
                }

                // 2) Appear VFX
                var vfxName = setting.P10Event_AppearVFX;
                if (!string.IsNullOrEmpty(vfxName))
                {
                    var autoRemoveTime = setting.DefaultFxAutoRemoveDuration;
                    battle.CreateFxEntity(
                        vfxName, 1f, ap.Position, ap.Euler,
                        autoPlay: true, autoRemoveTime: autoRemoveTime);
                }

                _isSpawn = true;
            }
            return base.ProcessFrame(battle, cmd);
        }
    }

    /// <summary>
    /// P10Event 通用 ResolveSceneEntity 阶段 - 播放 LeaveVFX + 触发 EventResolve 让 Model 走 Hide 动画
    ///
    /// 行为：
    /// 1. OnEnter 播放 BattleSetting.P10Event_LeaveVFX（一次性 Fx）
    /// 2. 发送 GE_BattlePhase_EventResolve 让场景中的 Model + AppearVFX 走 Hide 动画
    /// 3. AlwaysTrueCondition 切下一状态
    /// </summary>
    public class FsBattleWave_P10BattleEvent_ResolveState : FsBattleWave_State
    {
        private bool _hasModel;

        public FsBattleWave_P10BattleEvent_ResolveState(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
        }

        /// <summary>
        /// 设置是否有 Model（决定是否播放 LeaveVFX + EventResolve 清理动画）
        /// </summary>
        public void SetHasModel(bool hasModel)
        {
            _hasModel = hasModel;
        }

        public bool SetNext(FsBattleWave_State nextState, float duration)
        {
            AddCondition(new FsBattleTimerCondition<FsBattleWave_P10BattleEvent_ResolveState>(this, duration), nextState);
            return true;
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);

            // 2) 触发 EventResolve：让场景中的 Model + VFX 走 Hide 动画
            var resolveEvt = GameEvent.Create<GE_BattlePhase_EventResolve>(battle.GetCurrentCmd());
            resolveEvt.RaiseToBattle(battle);
            resolveEvt.Recycle();
        }
    }

    /// <summary>
    /// P10Event 通用事件信息展示阶段 - 发送事件信息给 BattleCommonUI
    ///
    /// OnEnter:
    ///   1. 从 WaveData_P10BattleEvent 获取 MechanismType + EventIndex
    ///   2. 调用 GetP10BattleEventData 获取基类 FsP10BattleEventData
    ///   3. 创建 GE_BattlePhase_P10EventShowInfo，填充 EventTitle/EventDesc/EventIcon/Rarity/MechanismType
    ///   4. RaiseToBattle → BattleCommonUI.OnP10EventShowInfo 按 Rarity/MechanismType 分派展示
    /// AlwaysTrueCondition 切下一状态
    /// </summary>
    public class FsBattleWave_P10BattleEvent_BCUShowInfo_State : FsBattleWave_State
    {
        public FsBattleWave_P10BattleEvent_BCUShowInfo_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
        }

        /// <summary>
        /// 设定下一个状态，等待 BattleSetting.P10Event_ShowInfoTime 秒后过渡
        /// </summary>
        public bool SetNext(FsBattleWave_State nextState)
        {
            var duration = Mathf.Max(0.05f, battle.P10DataService.GetBattleSetting().P10Event_ShowInfoTime);
            AddCondition(new FsBattleTimerCondition<FsBattleWave_P10BattleEvent_BCUShowInfo_State>(this, duration), nextState);
            return true;
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);

            var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
            if (p10EventWave == null)
            {
                Debug.LogWarning("[P10BattleEvent_BCUShowInfo] p10EventWave is null, skip");
                return;
            }

            var eventData = battle.DataService.GetP10BattleEventData(p10EventWave.MechanismType, p10EventWave.EventIndex);
            if (eventData == null)
            {
                Debug.LogWarning($"[P10BattleEvent_BCUShowInfo] eventData is null for MechanismType={p10EventWave.MechanismType}, EventIndex={p10EventWave.EventIndex.Value}");
                return;
            }

            var evt = GameEvent.Create<GE_BattlePhase_P10EventShowInfo>(battle.GetCurrentCmd());
            evt.EventTitle = eventData.EventTitle;

            // “遭遇提示”和“正式事件界面描述”拆分：
            //
            // Adventure 流程当前顺序为：
            // P10EventEnter -> WaitAllPlayer -> BCUShowInfo
            // -> MoveTransition/MoveStart -> SpawnSceneEntity
            // -> NextWaveButton -> Adventure UI
            //
            // 所以这里显示 EncounterDesc，正好发生在角色/镜头移动到事件人物之前；
            // 后面的 Adventure UI 仍然读取 eventData.Desc / EventDesc，不受这里影响。
            string showInfoDesc;

            if (eventData is FsP10BattleEventAdventureData adventureData)
            {
                // Adventure 外层遭遇提示只允许读取 EncounterDesc。
                showInfoDesc = adventureData.EncounterDesc;

                if (string.IsNullOrEmpty(showInfoDesc))
                {
                    Debug.LogWarning($"[P10BattleEvent_BCUShowInfo] Adventure EncounterDesc 为空：EventId={adventureData.Id}, Key={adventureData.Key}, EventTitle={adventureData.EventTitle}。请检查 P10BattleEventAdventure.EncounterDesc 是否已配置并重新导表/重新进入战斗。");
                }
            }
            else if (eventData is FsP10BattleEventStatData statData)
            {
                // Stat 外层遭遇提示读取 EncounterDesc；进入属性三选一界面后仍然读取 Desc。
                showInfoDesc = statData.EncounterDesc;

                if (string.IsNullOrEmpty(showInfoDesc))
                {
                    Debug.LogWarning($"[P10BattleEvent_BCUShowInfo] Stat EncounterDesc 为空：EventId={statData.Id}, Key={statData.Key}, EventTitle={statData.EventTitle}。请检查 P10BattleEventStat.EncounterDesc 是否已配置并重新导表/重新进入战斗。");
                }
            }
            else
            {
                // 其它事件类型继续沿用原 EventDesc。
                showInfoDesc = eventData.EventDesc ?? GetSubclassDesc(eventData);
            }

            evt.EventDesc = showInfoDesc ?? string.Empty;
            evt.EventIcon = eventData.EventIcon;
            // 上锁事件的品质已经在前置动画阶段确定。遭遇信息必须继续使用同一个结果，
            // 不能再回读事件表的默认品质，否则转盘、结算信息和详情页会出现不同颜色。
            evt.Rarity = (int)(p10EventWave.HasLockedRarity
                ? p10EventWave.LockedRarity
                : eventData.Rarity);
            evt.MechanismType = p10EventWave.MechanismType;

            evt.RaiseToBattle(battle);
            evt.Recycle();
        }

        /// <summary>
        /// 获取子类特有的 Desc 字符串（基类 EventDesc 为空时的 fallback）
        /// </summary>
        private static string GetSubclassDesc(FsP10BattleEventData data)
        {
            switch (data)
            {
                case FsP10BattleEventLootData loot:       return loot.Desc;
                case FsP10BattleEventPactData pact:       return pact.Desc;
                case FsP10BattleEventScoutData scout:     return scout.Desc;
                case FsP10BattleEventStatData stat:       return stat.Desc;
                case FsP10BattleEventAdventureData adv:   return adv.Desc;
                case FsP10BattleEventComboData combo:     return combo.Desc;
                default: return data.Info;
            }
        }
    }
}
