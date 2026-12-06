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

    /*
    public class FsBattleWave_Processor_Base : IFsBattleWaveProcessor
    {
        protected WaveData_Events waveData;
        protected  FsBattleWave_StateManager fsmManager;
        protected List<FsUnitLogic> WaveTransitionPlayerUnits{ get; private set; } = new List<FsUnitLogic>();

        protected bool isInitProcessFrame = false;

        virtual public FsBattlePhase GetCurrentPhase()
        {
            if ( fsmManager.Fsm.CurrentState is FsBattleWave_MoveTransition_State )
            {
                return FsBattlePhase.TransitionEnter;
            }

            return FsBattlePhase.Event;
        }

        public FsBattleWave_Processor_Base()
        {
            isInitProcessFrame = false;
        }

        virtual public string GetProcessorName()
        {
            return "Base";
        }

        virtual public string GetCurrentStateName()
        {
            var currentStateName = fsmManager.Fsm.CurrentState.ToString();
            currentStateName = currentStateName.Split(".").Last();
            return currentStateName;
        }

        virtual public string GetDebugInfo(){
            
            return $"Prc {GetProcessorName()}: State:{GetCurrentStateName()}";
        }


        #region  IFsBattleWaveProcessor

        virtual public void InitProcessor(IWaveData data , FsBattleLogic battle)
        {

            this.waveData = (WaveData_Events)data;
            
            fsmManager = new FsBattleWave_StateManager(this,battle);
            fsmManager.CreateFsm(GetStateList(), GetProcessorName() + "_FSM" );
            fsmManager.StartFsm(GetStartState());
            // MInitProcessor(battle);
        }

        virtual public void EndProcessor(FsBattleLogic battle)
        {
            fsmManager.DestroyFsm();
            WaveTransitionPlayerUnits.Clear();
            isInitProcessFrame = false;
            // MEndProcessor(battle);
        }

        
        public FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            if ( !isInitProcessFrame)
            {
                InitProcessFrame(battle, cmd);
                isInitProcessFrame = true;
            }
            return MProcessFrame(battle, cmd);
        }

        IFsBattleGameBlock m_block;
        public void StartGameBlock(FsBattleLogic battle , IFsBattleGameBlock block)
        {
            SubscribeGameBlockEvent(battle,block);
            FireCustomGameBlockEvent(battle,block);
        }


        public void FinishGameBlock(FsBattleLogic battle , IFsBattleGameBlock block)
        {
            UnsubscribeGameBlockEvent(battle,block);
            ProcessToAfterGameBlockState(battle,block);
        }

        #endregion

        virtual protected FsBattleWaveProcessResult MProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            var result = fsmManager.ProcessFrame(battle, cmd);
            return result;
        }

        virtual protected void InitProcessFrame( FsBattleLogic battle, FsCmd cmd )
        {
            WaveTransitionPlayerUnits = new List<FsUnitLogic>();
            WaveTransitionPlayerUnits.Clear();
            foreach (var unit in battle.EntityService.Units)
            {
                if(unit.TeamID != BattleUnitTeam.Player) continue;
                var id =  unit.GetCustomData("InitPosId");
                if(id==null)continue;
                if (unit.IsTotalDead() || unit.IsRemoved) continue;
                WaveTransitionPlayerUnits.Add(unit);
            }
            
        }

        virtual public List< FsmState<FsBattleWave_StateManager>> GetStateList( )
        {
            var list = new List< FsmState<FsBattleWave_StateManager>>();
            // list.Add(FsBattleWave_EventState.CreateBase());
            return list;
        }
        virtual public Type GetStartState()
        {
            return typeof(FsBattleWave_EventState);
        }

        // public void MInitProcessor( FsBattleLogic battle )
        // {
        //     fsmManager = new FsBattleWave_StateManager(this,battle);
        //     fsmManager.CreateFsm(GetStateList(), GetProcessorName() + "_FSM" );
        //     fsmManager.StartFsm(GetStartState());

        // }

        // public void MEndProcessor(FsBattleLogic battle)
        // {
        //     fsmManager.DestroyFsm();
        //     WaveTransitionPlayerUnits.Clear();
        //     isInitProcessFrame = false;
        // }

        protected virtual void SubscribeGameBlockEvent(FsBattleLogic battle , IFsBattleGameBlock block)
        {
            // Call UI 
            GameEntry.Event.Subscribe(FsBattleWave_FinishEventArgs.EventId, OnFinishEvent);
            m_block = block;
        }

        protected virtual void FireCustomGameBlockEvent( FsBattleLogic battle , IFsBattleGameBlock block)
        {
            // var arg = new FsBattleWave_DefaultEventArgs(waveData);
            // GameEntry.Event.Fire(FsBattleWave_DefaultEventArgs.EventId, arg);
        }

        protected virtual void UnsubscribeGameBlockEvent(FsBattleLogic battle , IFsBattleGameBlock block)
        {
            m_block = null;
            GameEntry.Event.Unsubscribe(FsBattleWave_FinishEventArgs.EventId, OnFinishEvent);
        }

        protected virtual void ProcessToAfterGameBlockState( FsBattleLogic battle , IFsBattleGameBlock block )
        {
            // fsmManager.ChangeState<FsBattleWave_AfterGameBlock_State>(battle);
        }




        public void OnFinishEvent(object sender, GameEventArgs e)
        {
            var arg = (FsBattleWave_FinishEventArgs)e;

            var returnCode = arg.returnCode;
            var callbackResult = FsGameBlockCallbackResult.Create(returnCode, true);
            m_block?.BlockCallBack(callbackResult);
        }

        /// <summary>
        /// 等待所有Unit移动到目标位置
        /// </summary>
        /// <param name="battle"></param>
        /// <returns> 是否等待完成 </returns>
        public bool WaitUntilAllUnitsHold(FsBattleLogic battle)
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
            //     foreach (var unit in this.WaveTransitionPlayerUnits)
            //     {
            //         unit.Pause();
            //         UnitTransitionMove(battle,unit,FsBattleLogic.TransitionEnemyTime);
            //     }

                return true;
            }

            return false;
        }

        private void UnitTransitionMove(FsBattleLogic battle,FsUnitLogic unit,float time)
        {
            var id = unit.GetCustomData("InitPosId");
            var ap = battle.DataService.GetTeamIndexPoint(unit.TeamID, (BattlePositionID)id);
            //切换位hold策略
            unit.UnitAI.RequestChangeMiddle(AIMiddleState.Hold);
            unit.SetEuler(ap.Euler);//调整朝向
            
            //这里可以让角色脚底加点特效显示在狂奔
            FsUnitMover2D move = new FsUnitMover2D();
            move.SetBase(int.MaxValue, 0).SetAnim(AnimationConstant.Move, AnimationConstant.Idle);
            move.SetTarget(ap.Position, 0).SetBySpeed(-1).SetByTime(time, 0, 0);
            unit.MoverHandler.AddMover(battle, unit, move);
            
            // unit.UnitAI.PB_TargetPosition = ap.Position;
            // unit.UnitAI.PB_MoveReachDistance = 0;
            // unit.UnitAI.RequestChangeBase(AIBaseState.Move);
            
        }

        public void BeginBackgroundRoll( FsBattleLogic battle )
        {
            battle.EntityService.Scene.RollingSpeed = FsBattleLogic.TransitionSceneMoveSpd;   
        }

        public void StopBackgroundRoll( FsBattleLogic battle )
        {
            battle.EntityService.Scene.RollingSpeed = 0f;
        }


    }


    public class FsBattleWave_EventState : FsmState<FsBattleWave_StateManager>, IReference
    {
        
        protected FsBattleWave_StateManager owner;

        public FsBattleWave_EventState()
        {
            owner = null;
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

        virtual public FsBattleWaveProcessResult ProcessFrame( FsBattleLogic battle, FsCmd cmd )
        {
            return FsBattleWaveProcessResult.NoResult();
        }

        protected override void OnLeave(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm, bool isShutdown)
        {
            base.OnLeave(fsm, isShutdown);
        }

        protected override void OnDestroy(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnDestroy(fsm);
        }

        public static FsBattleWave_EventState CreateBase()
        {
            FsBattleWave_EventState state = ReferencePool.Acquire<FsBattleWave_EventState>();
            return state;
        }
        public void Clear()
        {
            owner = null;
        }
    }


    /// <summary>
    /// 用来存FSM的数据类型,有一些初始化fsm的接口
    /// 以及提供一些全局变量的引用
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
        
        public void CreateFsm( List<FsmState<FsBattleWave_StateManager>> stateList , string fsmName = "FSM"  )
        {
            this.stateList = new List<FsmState<FsBattleWave_StateManager>>( stateList );
            fsm = GameEntry.Fsm.CreateFsm<FsBattleWave_StateManager>(fsmName, this, this.stateList );
        }

        public void StartFsm( Type startState )
        {
            fsm.Start(startState);
        }

        public FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            if ( fsm != null && fsm.CurrentState != null )
            {
                return ((FsBattleWave_EventState)fsm.CurrentState).ProcessFrame(battle, cmd);
            }
            return FsBattleWaveProcessResult.NoResult();
        }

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
    
*/

}