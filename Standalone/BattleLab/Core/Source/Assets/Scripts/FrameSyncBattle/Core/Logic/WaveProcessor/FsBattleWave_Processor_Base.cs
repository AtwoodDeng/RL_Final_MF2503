#pragma warning disable CS0618 // 旧事件波次流程仍使用废弃类 WaveData_Events，迁移 WaveData_P10BattleEvent 前先关闭该警告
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
    /// 波次Processor基类
    ///
    /// Processor负责管理一个波次（WaveData）的完整生命周期
    /// 每个Processor内部包含一个FSM（通过FsBattleWave_StateManager管理）
    /// FSM由多个State组成，每个State负责波次中的一个阶段
    ///
    /// 子类需要重写：
    /// - GetStateList(): 返回该Processor包含的所有状态
    /// - GetStartState(): 返回FSM的起始状态
    /// - GetProcessorName(): 返回Processor名称（用于调试）
    ///
    /// 架构：
    /// ProcessorHelper（管理器） → Processor → StateManager（FSM） → State（阶段）
    /// </summary>
    public class FsBattleWave_Processor_Base : IFsBattleWaveProcessor
    {

        /// <summary>
        /// FSM状态管理器，管理Processor内部的有限状态机
        /// </summary>
        protected  FsBattleWave_StateManager fsmManager;
        // protected List<FsUnitLogic> WaveTransitionPlayerUnits{ get; private set; } = new List<FsUnitLogic>();

        /// <summary>
        /// 是否已经处理过第一帧（用于初始化逻辑）
        /// </summary>
        protected bool isInitProcessFirstFrame = false;


        /// <summary>
        /// 当前波次数据
        /// </summary>
        protected IWaveData data = null;

        /// <summary>
        /// 波次数据访问接口
        /// </summary>
        public IWaveData Data => data;

        /// <summary>
        /// 缓存的敌人波次数据（当WaveType为Enemies时）
        /// </summary>
        public WaveData_Enemies cachedEnermyData;

        /// <summary>
        /// 敌人波次数据访问器（带缓存）
        /// </summary>
        public WaveData_Enemies EnermyData {
            get
            {
                if ( data.WaveType == FsBattleWaveType.Enemies )
                {
                    if ( cachedEnermyData == null )
                    {
                        cachedEnermyData = data as WaveData_Enemies;
                    }
                    return cachedEnermyData;
                }
                return null;
            }
        }
        protected WaveData_System cachedSystemData;
        public WaveData_System SystemData {
            get
            {
                if ( data.WaveType == FsBattleWaveType.System )
                {
                    if ( cachedSystemData == null )
                    {
                        cachedSystemData = data as WaveData_System;
                    }
                    return cachedSystemData;
                }
                return null;
            }
        }
        public WaveData_Events cachedEventData;
        public WaveData_Events EventData {
            get
            {
                if ( data.WaveType == FsBattleWaveType.Events )
                {
                    if ( cachedEventData == null )
                    {
                        cachedEventData = data as WaveData_Events;
                    }
                    return cachedEventData;
                }
                return null;
            }
        }

        protected WaveData_Upgrade cachedUpgradeData;
        public WaveData_Upgrade UpgradeEventData {
            get
            {
                if ( data.WaveType == FsBattleWaveType.Upgrade )
                {
                    if ( cachedUpgradeData == null )
                    {
                        cachedUpgradeData = data as WaveData_Upgrade;
                    }
                    return cachedUpgradeData;
                }
                return null;
            }
        }

        public int GetWaveRandomSeed()
        {
            return data.RandSeed;
        }

        public MapLevelID GetMapLevelID()
        {
            return data.MapLevelId;
        }



        /// <summary>
        /// 获取当前波次所属的阶段
        ///
        /// 阶段定义：
        /// - TransitionEnter: 场景过渡阶段
        /// - Fight: 战斗阶段
        /// - Event: 事件交互阶段
        /// - End: 波次结束阶段
        /// </summary>
        virtual public FsWavePhase GetCurrentPhase()
        {
            if ( fsmManager.Fsm.CurrentState is FsBattleWave_MoveTransition_State )
            {
                return FsWavePhase.TransitionEnter;
            }


            if ( fsmManager.Fsm.CurrentState is FsBattleWave_FinishWave_FinishEvent_State or FsBattleWave_FinishWave_EnermyWin_State or FsBattleWave_FinishWave_PlayerWin_State )
            {
                return FsWavePhase.End;
            }

            return FsWavePhase.Default;
        }

        public FsBattleWave_Processor_Base()
        {
            isInitProcessFirstFrame = false;
            data = null;
        }

        /// <summary>
        /// 获取Processor名称（用于调试和日志）
        /// </summary>
        virtual public string GetProcessorName()
        {
            return "Base";
        }

        /// <summary>
        /// 获取当前FSM状态的名称（用于调试）
        /// </summary>
        virtual public string GetCurrentStateName()
        {
            if ( fsmManager == null || fsmManager.Fsm == null || fsmManager.Fsm.CurrentState == null )
                return "";
            var currentStateName = fsmManager.Fsm.CurrentState.ToString();
            currentStateName = currentStateName.Split(".").Last().Replace("FsBattleWave_","").Replace("_State","");
            return currentStateName;
        }

        #region  IFsBattleWaveProcessor

        /// <summary>
        /// 初始化Processor
        ///
        /// - 记录波次数据（data）
        /// - 根据data类型缓存对应的数据（EventData/EnermyData/SystemData）
        /// - 创建并启动FSM
        ///
        /// 子类通常不需要重写此方法
        /// </summary>
        /// <param name="data">波次数据</param>
        /// <param name="battle">战斗逻辑实例</param>
        virtual public void InitProcessor(IWaveData data , FsBattleLogic battle)
        {
            // TODO 之前是想只支持 event wave ，现在可能需要一个更加通用的接口
            this.data = data;

            if ( this.data.WaveType == FsBattleWaveType.Events )
            {
                cachedEventData = data as WaveData_Events;
            }else if ( this.data.WaveType == FsBattleWaveType.Enemies )
            {
                cachedEnermyData = data as WaveData_Enemies;
            }else if ( this.data.WaveType == FsBattleWaveType.System )
            {
                cachedSystemData = data as WaveData_System;
            }else if ( this.data.WaveType == FsBattleWaveType.Upgrade )
            {
                cachedUpgradeData = data as WaveData_Upgrade;
            }

            fsmManager = new FsBattleWave_StateManager(this,battle);
            fsmManager.CreateFsm(GetStateList(battle), GetProcessorName() + "_FSM" );
            fsmManager.StartFsm(GetStartState(battle));
            // MInitProcessor(battle);
        }

        /// <summary>
        /// 结束Processor
        ///
        /// - 销毁FSM
        /// - 释放所有状态实例回对象池
        /// - 清空数据引用
        ///
        /// 子类通常不需要重写此方法
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        virtual public void EndProcessor(FsBattleLogic battle)
        {
            fsmManager.DestroyFsm();
            fsmManager = null;
            // WaveTransitionPlayerUnits.Clear();
            isInitProcessFirstFrame = false;
            // MEndProcessor(battle);
            data = null;
            cachedEnermyData = null;
            cachedSystemData = null;
            cachedEventData = null;

        }

        /// <summary>
        /// 处理一帧逻辑
        ///
        /// - 第一帧调用InitProcessFirstFrame()
        /// - 委托给MProcessFrame()执行具体逻辑
        /// </summary>
        public FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            if ( !isInitProcessFirstFrame)
            {
                InitProcessFirstFrame(battle, cmd);
                isInitProcessFirstFrame = true;
            }
            return MProcessFrame(battle, cmd);
        }

        /// <summary>
        /// 当前关联的游戏块（用于UI响应回调）
        /// </summary>
        IFsBattleGameBlock m_block;

        /// <summary>
        /// 开始游戏块
        ///
        /// - 订阅游戏块完成事件
        /// - 触发自定义游戏块事件
        ///
        /// 子类可重写以自定义UI弹出逻辑
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="block">游戏块接口</param>
        public void StartGameBlock(FsBattleLogic battle , IFsBattleGameBlock block)
        {
            // 流程耗时：从这里开始计"等待玩家交互"的墙钟时间。
            // 阻塞期间逻辑帧不推进，所以只能用墙钟；Stat 三选一等所有 WaitUIReply 状态都经过这里。
            FsBattleFlowTimer.OnBlockStart(battle, GetEventBlockKey(), GetCurrentStateNameForLog());

            SubscribeGameBlockEvent(battle,block);
            FireCustomGameBlockEvent(battle,block);
        }

        /// <summary>当前 FSM 状态名（仅用于流程耗时日志，取不到时回落到 Processor 名）</summary>
        private string GetCurrentStateNameForLog()
        {
            try
            {
                var state = fsmManager?.Fsm?.CurrentState;
                if (state != null) return state.GetType().Name;
            }
            catch (Exception)
            {
                // 忽略：状态名只用于日志
            }
            return GetProcessorName();
        }

        /// <summary>
        /// 结束游戏块
        ///
        /// - 取消订阅事件
        /// - 处理游戏块结束后的状态转换
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="block">游戏块接口</param>
        public void FinishGameBlock(FsBattleLogic battle , IFsBattleGameBlock block)
        {
            // 流程耗时：UI 已回传（eventReturnCode），结算并输出本次等待用时
            FsBattleFlowTimer.OnBlockEnd(battle, GetEventBlockKey(), eventReturnCode);

            UnsubscribeGameBlockEvent(battle,block);
            ProcessToAfterGameBlockState(battle,block,eventReturnCode);
        }

        #endregion

        /// <summary>
        /// 处理帧逻辑的核心方法
        ///
        /// 默认实现委托给fsmManager.ProcessFrame()
        /// 子类可重写添加额外的处理逻辑
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="cmd">当前帧命令</param>
        virtual protected FsBattleWaveProcessResult MProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            var result = fsmManager.ProcessFrame(battle, cmd);
            return result;
        }

        /// <summary>
        /// 第一帧初始化逻辑
        ///
        /// 子类可重写以在第一帧执行初始化操作
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="cmd">当前帧命令</param>
        virtual protected void InitProcessFirstFrame( FsBattleLogic battle, FsCmd cmd )
        {

        }

        /// <summary>
        /// 获取该Processor包含的所有状态
        ///
        /// 子类必须重写此方法
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <returns>状态列表</returns>
        virtual public List< FsmState<FsBattleWave_StateManager>> GetStateList( FsBattleLogic battle )
        {
            var list = new List< FsmState<FsBattleWave_StateManager>>();
            // list.Add(FsBattleWave_EventState.CreateBase());
            return list;
        }

        /// <summary>
        /// 获取FSM的起始状态类型
        ///
        /// 子类必须重写此方法
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <returns>起始状态的Type</returns>
        virtual public Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_State);
        }

        /// <summary>
        /// 订阅游戏块事件
        ///
        /// 订阅FsBattleWave_FinishEventArgs事件用于接收UI响应结果
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="block">游戏块接口</param>
        protected virtual void SubscribeGameBlockEvent(FsBattleLogic battle , IFsBattleGameBlock block)
        {
            // Call UI
            GameEntry.Event.Subscribe(FsBattleWave_FinishEventArgs.EventId, OnFinishEvent);
            m_block = block;
        }

        /// <summary>
        /// 取消订阅游戏块事件
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="block">游戏块接口</param>
        protected virtual void UnsubscribeGameBlockEvent(FsBattleLogic battle , IFsBattleGameBlock block)
        {
            m_block = null;
            GameEntry.Event.Unsubscribe(FsBattleWave_FinishEventArgs.EventId, OnFinishEvent);
        }

        /// <summary>
        /// 获取事件块数据键名
        ///
        /// 用于在Fsm中存储事件块的状态（true=正在等待UI响应）
        /// 子类可重写以支持多个不同的事件块
        /// </summary>
        /// <returns>键名字符串</returns>
        virtual public string GetEventBlockKey()
        {
            return "EventBlock";
        }

        /// <summary>
        /// 触发自定义游戏块事件
        ///
        /// 将Fsm中的事件块状态设置为true，表示正在等待UI响应
        /// 子类可重写以在UI弹出前执行额外的逻辑
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="block">游戏块接口</param>
        protected virtual void FireCustomGameBlockEvent( FsBattleLogic battle , IFsBattleGameBlock block)
        {
            fsmManager.Fsm.SetData<UnityGameFramework.Runtime.VarBoolean>(GetEventBlockKey(), true);
        }

        /// <summary>
        /// 处理游戏块结束后的状态转换
        ///
        /// 将Fsm中的事件块状态设置为false，表示UI响应已结束
        /// 子类可重写以在UI响应完成后执行额外的逻辑
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="block">游戏块接口</param>
        /// <param name="eventReturnCode">UI响应的返回码</param>
        protected virtual void ProcessToAfterGameBlockState( FsBattleLogic battle , IFsBattleGameBlock block , int eventReturnCode )
        {
            fsmManager.Fsm.SetData<UnityGameFramework.Runtime.VarBoolean>(GetEventBlockKey(), false);
        }

        /// <summary>
        /// 最近一次UI响应的返回码
        /// </summary>
        protected int eventReturnCode = -1;

        /// <summary>
        /// UI响应返回码访问器
        /// </summary>
        public int EventReturnCode => eventReturnCode;

        /// <summary>
        /// 事件完成回调（订阅FsBattleWave_FinishEventArgs事件时调用）
        ///
        /// 从事件参数中获取返回码，并触发游戏块的回调
        /// </summary>
        /// <param name="sender">事件发送者</param>
        /// <param name="e">事件参数</param>
        public void OnFinishEvent(object sender, GameEventArgs e)
        {
            var arg = (FsBattleWave_FinishEventArgs)e;

            var returnCode = arg.returnCode;

            eventReturnCode = returnCode;
            var callbackResult = FsGameBlockCallbackResult.Create(returnCode, true);
            m_block?.BlockCallBack(callbackResult);
        }

        /// <summary>
        /// 获取调试信息
        ///
        /// 返回格式：Name XXX Type : YYY MapId : ZZZ\nState: SSS
        /// </summary>
        virtual public string GetDebugInfo()
        {

            string info = $"Name {GetProcessorName()} Type : {Data.WaveType} |";
            long mapLevelID = Data.MapLevelId.Value;

            info += $"MapId : {mapLevelID} ";

            var waveIndex = Data.WaveIndex;

            info += $"Wave : {waveIndex} ";

            var randSeed = Data.RandSeed;
            info += $"Rand : {randSeed} |";

            if ( Data.WaveType == FsBattleWaveType.P10Event )
            {
                info += $" EventType : {(Data as WaveData_P10BattleEvent).MechanismType}";
            }

            var state = fsmManager?.Fsm?.CurrentState.ToString();
            state = state.Split(".").Last();
            info += $"\n State:{state}";

            return info;
        }

    }

}