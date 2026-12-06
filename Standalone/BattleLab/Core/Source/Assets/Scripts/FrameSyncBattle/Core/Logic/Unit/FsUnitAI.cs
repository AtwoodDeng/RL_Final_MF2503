using System;
using System.Collections.Generic;
using UnityEngine;
namespace FrameSyncBattle
{

    public enum FsStrategyType
    {
        None,
        Idle,
        Skill,
        Move,
        Hurt,
        Dead,
        CoolDown,
        Hold,
        HoldHurt,
    }

    public class FsUnitAI : IFsEntityFrame, IFsmContent
    {
        public FsBattleLogic Battle;
        public FsUnitLogic Me;
        protected UnitAIFsm BaseAIFsm;
        protected UnitAIFsm MiddleAIFsm;

        public string CurrentBaseState => BaseAIFsm.CurrentStateName;
        public string CurrentMiddleState => MiddleAIFsm.CurrentStateName;

        /// <summary>
        /// 复活登场保护窗接管标记：BState_Idle.Enter 因 WaitingForReliveBirth 被抑制后，
        /// 由 BState_Idle.Update 在保护窗到期帧接管补播 Idle 循环动画（Enter 不会重入）。
        /// </summary>
        public bool CurrentStateJustEnteredFromReliveHold { get; set; }


        protected FsMoverHandler m_moveHandler;
        public FsMoverHandler MoverHandler=>m_moveHandler;
        protected SkillHandler m_skillHandler;
        public SkillHandler SkillHandler=>m_skillHandler;
        public BuffHandler m_BuffHandler;
        public BuffHandler BuffHandler=>m_BuffHandler;
        public FsUnitAI(FsBattleLogic battle, FsUnitLogic owner)
        {
            Me = owner;
            Battle = battle;
            
            m_moveHandler = owner.MoverHandler;
            m_skillHandler = owner.SkillHandler;
            m_BuffHandler = owner.BuffHandler;
        }

        public virtual void OnEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
        }

        public virtual void OnRemove(FsBattleLogic battle)
        {
            Me = null;
            Battle = null;
            BaseAIFsm = null;
            MiddleAIFsm = null;
            m_moveHandler = null;
            m_skillHandler = null;
            m_BuffHandler = null;
        }



        virtual public bool RequestChangeBase(string stateName, bool sameChange = false)
        {
            //Base状态的转换本身应该有限制 当前动作优先级以及转换优先级要进行比较才能考虑打断
            //ExitCheck来检查能否被新的状态切入
            this.BaseAIFsm.ChangeState(stateName, sameChange);
            return true;
        }
        virtual public bool RequestChangeMiddle(string stateName, bool sameChange = false)
        {
            this.MiddleAIFsm.ChangeState(stateName, sameChange);
            return true;
        }

        public virtual void Strategy_SetToMove( IFsUnitMover mover )
        {

        }

        public virtual void StrategyChangeState( FsStrategyType state )
        {

        }


        public virtual FsMoverHandler GetMoveHandler()
        {
            return m_moveHandler;
        }

        public virtual SkillHandler GetSkillHandler()
        {
            return m_skillHandler;
        }

        public virtual BuffHandler GetBuffHandler()
        {
            return m_BuffHandler;
        }



        public virtual void SetupMidSkill( string skillID , FsUnitLogic baseTarget , Vector3 targetPosition )
        {

        }

        public virtual void SetupBaseSkill( string skillID , FsUnitLogic baseTarget , Vector3 targetPosition )
        {
            //设置技能目标 目标位置

        }

        public virtual void SetupMoveTarget( FsUnitLogic baseTarget , float moveStopDistance )
        {

        }

        public virtual void SetupMoveTarget( FsUnitLogic baseTarget , Vector3 moveTarget , float moveStopDistance )
        {

        }

        public virtual void SetupMidTarget( FsUnitLogic target )
        {

        }

        public virtual void SetupBaseTarget( FsUnitLogic target )
        {

        }


        public virtual float GetAttackRange()
        {
            return 0.0f;
        }

        public virtual float GetCastRange()
        {
            return 0.0f;
        }

        public virtual FsUnitLogic GetBaseTarget()
        {
            return null;
        }

        public virtual FsUnitLogic GetMidTarget()
        {
            return null;
        }

        public virtual Vector3 GetMidTargetPosition()
        {
            return Vector3.zero;
        }

        public virtual Vector3 GetBaseTargetPosition()
        {
            return Vector3.zero;

        }

        public virtual string GetBaseSkillID()
        {
            return "";
        }

        public virtual string GetMidSkillID()
        {
            return "";
        }

        public virtual float GetMoveReachDistance()
        {
            return 1.0f;
        }



    }

    public class FsUnitAI_V1 : FsUnitAI
    {
        //基础行为AI 待机 死亡 攻击 施法 移动(静态目标) 移动(动态目标)
        //上层策略AI 判断技能释放时机 仇恨目标管理

        public float CasterRangeAdjust = 0.5f;
        public float AttackRangeAdjust = 0.5f;
        
        public FsUnitAI_V1(FsBattleLogic battle,FsUnitLogic owner) : base(battle,owner)
        {
            
            /*
             * 总的来说
             * Base层主要负责控制最基本最具体的行动执行 比如攻击 移动 待机
             * Middle层主要是按照情况去切换Base层来达成复杂目的 追着敌人施法 追着敌人攻击 巡逻移动 警戒周围敌人 等等
             * 高层AI/玩家指令 控制Middle层的AI状态 比如一直尝试释放技能 按照仇恨优先级发布攻击目标等
             * 
             * Base层自身只关注自身行动是否因为特殊原因打断 不应该考虑更多
             * 关于行动切换/打断
             * 比如正在Base层攻击状态时 被上层控制要立刻进入Base层移动状态
             * 比如在War3中，正在攻击的单位，会被玩家发布新的移动命令直接打断
             * 但是在Middle层AI的实现中要避免出现随便打断的情况，比如Middle层攻击目标的状态中，只有攻击流程完成后才应该发布新的移动命令
             * 
             */

            // Me = owner;
            // Battle = battle;

            BaseAIFsm = new UnitAIFsm();
            BaseAIFsm.AddState(AIBaseState.Idle,new BState_Idle());
            BaseAIFsm.AddState(AIBaseState.Attack,new BState_Attack());
            BaseAIFsm.AddState(AIBaseState.Skill,new BState_Skill());
            BaseAIFsm.AddState(AIBaseState.Move,new BState_Move());
            BaseAIFsm.AddState(AIBaseState.Death,new BState_Death());
            

            MiddleAIFsm = new UnitAIFsm();
            MiddleAIFsm.AddState(AIMiddleState.Hold,new MState_Hold());
            MiddleAIFsm.AddState(AIMiddleState.AttackEntity,new MState_AttackTarget());
            MiddleAIFsm.AddState(AIMiddleState.Skill,new MState_Skill());

            
            BaseAIFsm.Create(this,AIBaseState.Idle);
            MiddleAIFsm.Create(this,AIMiddleState.Hold);

            // BaseAIFsm.Context = this;
            // MiddleAIFsm.Context = this;
            // //start state
            // BaseAIFsm.ChangeState(AIBaseState.Idle);
            // MiddleAIFsm.ChangeState(AIMiddleState.Hold);


        }

        private bool StartFlag = false;
        
        override public void OnEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
            if (StartFlag == false)
            {
                StartFlag = true;
            }
            //Any Transition
            if (entity.IsDead)
            {
                MiddleAIFsm.ChangeState(AIMiddleState.Hold);//不单独搞Death状态了 都是空状态
                BaseAIFsm.ChangeState(AIBaseState.Death);
            }
            MiddleAIFsm.UpdateFsm(battle.GetFrameDeltaTime(cmd));
            BaseAIFsm.UpdateFsm(battle.GetFrameDeltaTime(cmd));
        }


        #region 状态机切换时的参数 接收的状态Enter时就要自己记录参数 并且ResetParam

        public float PM_MoveReachDistance { get; set; }
        public FsUnitLogic PM_TargetEntity { get; set; }
        public Vector3 PM_TargetPosition { get; set; }
        public string PM_SkillId { get; set; }
        public float PB_MoveReachDistance { get; set; }
        public FsUnitLogic PB_TargetEntity { get; set; }
        public Vector3 PB_TargetPosition { get; set; }
        public string PB_SkillId { get; set; }
        #endregion

        public override void SetupMidSkill(string skillID, FsUnitLogic baseTarget, Vector3 targetPosition)
        {
            PM_SkillId = skillID;
            PM_TargetEntity = baseTarget;
            PM_TargetPosition = targetPosition;
        }

        public override void SetupBaseSkill(string skillID, FsUnitLogic target, Vector3 targetPosition)
        {
            PB_SkillId = skillID;
            PB_TargetEntity = target;
            PB_TargetPosition = targetPosition;
        }

        public override void SetupMoveTarget(FsUnitLogic baseTarget, float moveStopDistance)
        {
            PB_TargetEntity = baseTarget;
            PB_MoveReachDistance = moveStopDistance;
        }

        public override void SetupMoveTarget(FsUnitLogic baseTarget, Vector3 moveTarget , float moveStopDistance)
        {
            PB_TargetEntity = baseTarget;
            PB_TargetPosition = moveTarget;
            PB_MoveReachDistance = moveStopDistance;
        }

        public override void SetupMidTarget(FsUnitLogic target)
        {
            PM_TargetEntity = target;
        }

        public override void SetupBaseTarget(FsUnitLogic target)
        {
            PB_TargetEntity = target;
        }

        public override float GetAttackRange()
        {
            return AttackRangeAdjust;
        }

        public override float GetCastRange()
        {
            return CasterRangeAdjust;
        }

        public override FsUnitLogic GetBaseTarget()
        {
            return PB_TargetEntity;
        }

        public override FsUnitLogic GetMidTarget()
        {
            return PM_TargetEntity;
        }

        public override Vector3 GetBaseTargetPosition()
        {
            return PB_TargetPosition;
        }

        public override Vector3 GetMidTargetPosition()
        {
            return PM_TargetPosition;
        }

        public override string GetMidSkillID()
        {
            return PM_SkillId;
        }


        public override string GetBaseSkillID()
        {
            return PB_SkillId;
        }

        public override float GetMoveReachDistance()
        {
            return PB_MoveReachDistance;    
        }



        // public FsUnitLogic GetFsUnitLogic()
        // {
        //     return PM_TargetEntity;
        // }

        override public bool RequestChangeBase(string stateName, bool sameChange = false)
        {
            //Base状态的转换本身应该有限制 当前动作优先级以及转换优先级要进行比较才能考虑打断
            //ExitCheck来检查能否被新的状态切入
            this.BaseAIFsm.ChangeState(stateName, sameChange);
            ResetBaseParam();
            return true;
        }
        override public bool RequestChangeMiddle(string stateName, bool sameChange = false)
        {
            this.MiddleAIFsm.ChangeState(stateName, sameChange);
            ResetMiddleParam();
            return true;
        }
        

        public void ResetBaseParam()
        {
            PB_TargetPosition = Vector3.zero;
            PB_TargetEntity = null;
            PB_MoveReachDistance = 0;
            PB_SkillId = null;
        }
        public void ResetMiddleParam()
        {
            PM_TargetPosition = Vector3.zero;
            PM_TargetEntity = null;
            PM_MoveReachDistance = 0;
            PM_SkillId = null;
        }
    }
}