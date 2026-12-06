using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework;
using GameFramework.Fsm;
using UnityEngine;


namespace FrameSyncBattle
{
    /// <summary>
    /// 默认事件Processor (P10Event Default)
    ///
    /// 管理P10Event Default机制的完整生命周期，弹出 DlgDefaultEventUI 进行事件交互
    ///
    /// 状态转换流程：
    /// WaitAllPlayer_State → MoveStart_State → DefaultEvent_State(WaitUIReply)
    ///     → FinishWave_FinishEvent_State
    ///
    /// 说明：
    /// - WaitAllPlayer: 等待所有玩家单位就绪
    /// - MoveStart: 场景移动开始
    /// - DefaultEvent_State: 通过 BeforePopGameBlock 发送 GE_BattlePhase_DefaultEvent（MapId + EventId），
    ///   AfterResponse 处理玩家响应结果
    /// - FinishWave_FinishEvent: 结束事件波次
    /// </summary>
    public class FsBattleWave_DefaultEvent_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_WaitAllPlayer_State);
        }

        public override string GetProcessorName()
        {
            return "P10DefaultEvent";
        }

        override public FsWavePhase GetCurrentPhase()
        {
            if ( fsmManager.Fsm.CurrentState is FsBattleWave_WaitUIReply_State )
            {
                return FsWavePhase.Event;
            }

            return base.GetCurrentPhase();
        }

        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();

            var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this, battle);
            var moveTrans = new FsBattleWave_MoveStart_State(this, battle);
            var defaultEvent = new FsBattleWave_DefaultEvent_State(this, battle);
            var finishEvent = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

            waitAllUnit.SetNext(moveTrans);
            moveTrans.SetNext(battle, defaultEvent);
            defaultEvent.SetNext(finishEvent);

            sl.Add(waitAllUnit);
            sl.Add(moveTrans);
            sl.Add(defaultEvent);
            sl.Add(finishEvent);
            return sl;
        }

        override public string GetEventBlockKey()
        {
            if ( fsmManager.Fsm.CurrentState is FsBattleWave_WaitUIReply_State state )
                return state.GetEventBlockKey();
            return "EventBlock";
        }
    }

}
