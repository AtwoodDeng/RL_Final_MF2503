// using UnityEngine;
// using System;
// using System.Collections.Generic;
// using GameFramework;
// using GameFramework.Fsm;

// namespace FrameSyncBattle
// {
//     public class FsBattleWave_SelectUpgrade_Processor : FsBattleWave_Processor_Base
//     {
//         public override Type GetStartState(FsBattleLogic battle)
//         {
//             return typeof(FsBattleWave_WaitAllPlayer_State);
//         }

//         public override string GetProcessorName()
//         {
//             return "SelectUpgrade";
//         }

//         override public FsWavePhase GetCurrentPhase()
//         {
//             if ( fsmManager.Fsm.CurrentState is FsBattleWave_DropEvent_ShowDropItem_State or FsBattleWave_DropEvent_GetDropItem_State )
//             {
//                 return FsWavePhase.Event;
//             }
            
//             return base.GetCurrentPhase();
//         }

        
//         public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
//         {
//             var sl = new List<FsmState<FsBattleWave_StateManager>>();
//             var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this,battle);

//             sl.Add(waitAllUnit);
//             return sl;

//         }

//     }
// }