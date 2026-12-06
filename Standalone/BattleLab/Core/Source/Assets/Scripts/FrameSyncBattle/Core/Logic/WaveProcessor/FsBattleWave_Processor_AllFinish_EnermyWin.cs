using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework;
using GameFramework.Fsm;
using UnityEngine;


namespace FrameSyncBattle
{
    public class FsBattleWave_Processor_AllFinish_EnermyWin : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_WaitAllPlayer_State);
        }

        public override string GetProcessorName()
        {
            return "AllFinishEnermyWin";
        }


        override public FsWavePhase GetCurrentPhase()
        {
            return FsWavePhase.System;
        }

        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();
            var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this,battle);
            var allFinish = new FsBattleWave_FinishWave_EnermyWin_State(this,battle);

            waitAllUnit.SetNext(allFinish);

            sl.Add(waitAllUnit);
            sl.Add(allFinish);
            return sl;
        }

    }

}