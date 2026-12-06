using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework;
using GameFramework.Fsm;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// TitleDisplay Processor —— 管理 DlgTitleDisplayUI 的完整生命周期
    ///
    /// 状态转换流程：
    /// WaitAllPlayer_State → MoveStart_State → TitleDisplay_State(Timer)
    ///     → TitleDisplayClose_State(Timer) → FinishWave_FinishEvent_State
    ///
    /// 说明：
    /// - WaitAllPlayer: 等待所有玩家单位就绪
    /// - MoveStart: 场景移动开始
    /// - TitleDisplay_State: OnEnter 时读取事件配置（Rarity/EventTitle/EventIcon），
    ///   发送 GE_BattlePhase_TitleDisplay → DlgTitleDisplayUI 展示；
    ///   定时器等待 BattleSetting.TitleDisplayDuration 秒后自动推进
    /// - TitleDisplayClose_State: 发送 GE_BattlePhase_TitleDisplayClose → DlgTitleDisplayUI 播放关闭动画；
    ///   定时器等待 BattleSetting.TitleDisplayCloseDuration 秒后推进
    /// - FinishWave_FinishEvent: 结束事件波次
    /// </summary>
    public class FsBattleWave_TitleDisplay_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_WaitAllPlayer_State);
        }

        public override string GetProcessorName()
        {
            return "TitleDisplay";
        }

        override public FsWavePhase GetCurrentPhase()
        {
            if (fsmManager.Fsm.CurrentState is FsBattleWave_TitleDisplay_State)
                return FsWavePhase.Event;
            return base.GetCurrentPhase();
        }

        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();

            var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this, battle);
            var moveTrans = new FsBattleWave_MoveStart_State(this, battle);
            var titleDisplayShow = new FsBattleWave_TitleDisplay_State(this, battle);
            var titleDisplayClose = new FsBattleWave_TitleDisplayClose_State(this, battle);
            var finishEvent = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

            var setting = battle.P10DataService.GetBattleSetting();

            waitAllUnit.SetNext(moveTrans);
            moveTrans.SetNext(battle, titleDisplayShow);
            titleDisplayShow.SetNext(titleDisplayClose);
            titleDisplayClose.SetNext(finishEvent);

            sl.Add(waitAllUnit);
            sl.Add(moveTrans);
            sl.Add(titleDisplayShow);
            sl.Add(titleDisplayClose);
            sl.Add(finishEvent);
            return sl;
        }

        override public string GetEventBlockKey()
        {
            return "EventBlock";
        }
    }
}
