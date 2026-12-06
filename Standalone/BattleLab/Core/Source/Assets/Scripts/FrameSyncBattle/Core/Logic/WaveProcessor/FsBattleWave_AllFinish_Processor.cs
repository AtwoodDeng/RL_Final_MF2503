using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework;
using GameFramework.Fsm;
using UnityEngine;


namespace FrameSyncBattle
{
    /// <summary>
    /// 全局结束事件Processor
    ///
    /// 管理战斗结束时的全局事件
    ///
    /// 状态转换流程：
    /// WaitAllPlayer_State → FinishWave_PlayerWin_State
    ///
    /// 说明：
    /// - WaitAllPlayer: 等待所有玩家单位就绪
    /// - FinishWave_PlayerWin: 标记玩家胜利并结束波次
    ///
    /// 特点：
    /// - 返回FsWavePhase.System阶段
    /// - 这是一个简化的Processor，仅用于标记战斗胜利结束
    /// - 不涉及UI交互，直接进入胜利结束状态
    /// </summary>
    public class FsBattleWave_AllFinish_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_WaitAllPlayer_State);
        }

        public override string GetProcessorName()
        {
            return "AllFinish";
        }


        override public FsWavePhase GetCurrentPhase()
        {
            return FsWavePhase.System;
        }


        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();
            var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this,battle);
            var allFinish = new FsBattleWave_FinishWave_PlayerWin_State(this,battle);

            waitAllUnit.SetNext(allFinish);

            sl.Add(waitAllUnit);
            sl.Add(allFinish);
            return sl;
        }

    }

}