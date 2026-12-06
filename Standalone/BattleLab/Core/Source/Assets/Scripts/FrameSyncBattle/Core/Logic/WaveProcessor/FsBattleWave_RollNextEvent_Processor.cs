using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework.Fsm;

namespace FrameSyncBattle
{
    /// <summary>
    /// RollNextEvent Processor
    ///
    /// 管理 RollNextEvent 机制的完整生命周期，弹出 DlgRollNextEventUI 进行事件交互
    ///
    /// 状态转换流程：
    /// WaitAllPlayer_State → MoveStart_State → RollNextEvent_State(WaitUIReply)
    ///     → FinishWave_FinishEvent_State
    ///
    /// 说明：
    /// - WaitAllPlayer: 等待所有玩家单位就绪
    /// - MoveStart: 场景移动开始
    /// - RollNextEvent_State: 通过 BeforePopGameBlock 发送 GE_BattlePhase_RollNextEvent
    ///   （携带 MapId + 随机事件类型/ID + 第二事件类型/ID），AfterResponse 处理玩家响应结果
    /// - FinishWave_FinishEvent: 结束事件波次
    /// </summary>
    public class FsBattleWave_RollNextEvent_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_WaitAllPlayer_State);
        }

        public override string GetProcessorName()
        {
            return "RollNextEvent";
        }

        override public FsWavePhase GetCurrentPhase()
        {
            if (fsmManager.Fsm.CurrentState is FsBattleWave_WaitUIReply_State)
                return FsWavePhase.Event;
            return base.GetCurrentPhase();
        }

        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();

            var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this, battle);
            var moveTrans = new FsBattleWave_MoveStart_State(this, battle);
            var eventState = new FsBattleWave_RollNextEvent_State(this, battle);
            var finishEvent = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

            waitAllUnit.SetNext(moveTrans);
            moveTrans.SetNext(battle, eventState);
            eventState.SetNext(finishEvent);

            sl.Add(waitAllUnit);
            sl.Add(moveTrans);
            sl.Add(eventState);
            sl.Add(finishEvent);
            return sl;
        }

        override public string GetEventBlockKey()
        {
            if (fsmManager.Fsm.CurrentState is FsBattleWave_WaitUIReply_State state)
                return state.GetEventBlockKey();
            return "EventBlock";
        }
    }

    
    /// <summary>
    /// RollNextEvent 自定义 WaitUIReply 状态
    ///
    /// BeforePopGameBlock: 获取 MapLevel、随机事件类型/ID、第二事件类型/ID，发送 GE_BattlePhase_RollNextEvent 到 UI
    /// AfterResponse: 读取 cmd.BlockReturn 获取 UI 返回结果
    ///
    /// 数据流：WaveData → GE_BattlePhase_RollNextEvent(MapId, RandomEventType, RandomEventId, SecondEventType, SecondEventId)
    ///       → UI（DlgRollNextEventUI）→ FsBattleWave_FinishEventArgs → GameBlock → AfterResponse
    /// </summary>
    public class FsBattleWave_RollNextEvent_State : FsBattleWave_WaitUIReply_State
    {
        public FsBattleWave_RollNextEvent_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
            SetEventBlockKey("RollNextEvent");
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var randomSeed = Owner.Processor.GetWaveRandomSeed();

            // 获取 MapLevel
            var mapId = Owner.Processor.GetMapLevelID().Value > 0
                ? Owner.Processor.GetMapLevelID()
                : new MapLevelID(0);

            // 从 WaveData_RollNext 读取包裹的 P10 事件信息
            var rollNextData = battle.CurrentWaveData as WaveData_RollNext;
            var p10Data = rollNextData?.P10EventData;
            var eventId = p10Data?.EventIndex ?? new BattleWaveEventID(0);
            var mechanismType = p10Data?.MechanismType ?? P10BattleEventMechanismType.None;

            // 从事件配置读取 EventIcon（最终定格图标）
            var eventData = battle.DataService.GetP10BattleEventData(mechanismType, eventId);
            var eventIcon = eventData?.EventIcon ?? "";

            // 发送 GE_BattlePhase_RollNextEvent 到 UI
            var arg = GameEvent.Create<GE_BattlePhase_RollNextEvent>(battle.GetCurrentCmd());
            arg.MapId = mapId;
            arg.EventIcon = eventIcon;
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            // UI 交互完成，BlockReturn = 返回码 + 100
            int cmdReturn = cmd.BlockReturn % 100;
        }
    }
}
