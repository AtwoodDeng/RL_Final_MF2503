using System;
using UnityEngine;
using UnityEngine.EventSystems;
namespace FrameSyncBattle
{

    /// <summary>
    /// 和V1版本最大的不同是，V2版本的 Move Handler 和 Skill Handler 以及 UnitLogic 将不参与动画的播放
    /// 只有在FsUnitAI 这一层会进行动画的播放，统一对动画播放进行管理
    /// Move Handler 和 Skill Handler  将只处理移动和放技能相关的逻辑
    /// 而 对 单位逻辑的处理将在 FsUnitStrategyAI 中进行
    /// 同时Mid StateMachine将不再被更新
    /// </summary>

    public class FsUnitAI_V2 : FsUnitAI
    {


        public FsUnitAI_V2(FsBattleLogic battle, FsUnitLogic owner) : base(battle, owner)
        {
            InitStateMachine();
        }



        public void InitStateMachine()
        {
            BaseAIFsm = new UnitAIFsm();
            BaseAIFsm.AddState(AIBaseState.Idle,new BState_Idle_V2());
            BaseAIFsm.AddState(AIBaseState.Move,new BState_Move_V2());
            BaseAIFsm.AddState(AIBaseState.Skill,new BState_Skill_V2());
            BaseAIFsm.AddState(AIBaseState.Death,new BState_Death_V2());
            BaseAIFsm.AddState(AIBaseState.Hurt,new BState_Hurt_V2());
            BaseAIFsm.AddState(AIBaseState.CoolDownIdle,new BState_CoolDownIdle_V2());
            BaseAIFsm.AddState(AIBaseState.CoolDownFinish,new BState_CoolDownFinish_V2());
            BaseAIFsm.AddState(AIBaseState.Hold,new BState_Hold_V2());
            BaseAIFsm.AddState(AIBaseState.HoldHurt,new BState_Hold_Hurt_V2());
            
            // BaseAIFsm.Context = this;
            // BaseAIFsm.ChangeState(AIBaseState.Idle);
            BaseAIFsm.Create(this,AIBaseState.Idle);

            // 不需要 MiddleAIFsm
            MiddleAIFsm = new UnitAIFsm();

        }


        override public void OnEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
            base.OnEntityFrame(battle, entity, deltaTime, cmd);


            if ( entity.IsDead)
            {
                BaseAIFsm.ChangeState(AIBaseState.Death);
            }
            BaseAIFsm.UpdateFsm(battle.GetFrameDeltaTime(cmd));
        }


        public override void Strategy_SetToMove(IFsUnitMover mover)
        {
            MoverHandler.CleanMover();

            MoverHandler.AddMover(Battle,Me,mover);

              BaseAIFsm.ChangeState(AIBaseState.Move);

        }

        public override void StrategyChangeState(FsStrategyType state)
        {
            if ( state == FsStrategyType.Idle)
            {
                BaseAIFsm.ChangeState(AIBaseState.Idle);
            }
             else if ( state == FsStrategyType.Skill )
            {
                BaseAIFsm.ChangeState(AIBaseState.Skill);
            } 
            else if ( state == FsStrategyType.Hurt )
            {
                BaseAIFsm.ChangeState(AIBaseState.Hurt);
            } 
            else if ( state == FsStrategyType.Dead )
            {
                BaseAIFsm.ChangeState(AIBaseState.Death);
            }else if ( state == FsStrategyType.CoolDown )
            {
                BaseAIFsm.ChangeState(AIBaseState.CoolDownIdle);
            }else if ( state == FsStrategyType.Hold )
            {
                BaseAIFsm.ChangeState(AIBaseState.Hold);
            }else if ( state == FsStrategyType.HoldHurt )
            {
                BaseAIFsm.ChangeState(AIBaseState.HoldHurt);
            }
        }

    }
}