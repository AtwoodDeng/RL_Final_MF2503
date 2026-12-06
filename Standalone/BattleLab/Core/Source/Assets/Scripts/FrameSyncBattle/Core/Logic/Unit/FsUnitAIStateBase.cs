using System;
using System.Collections.Generic;
using UnityEngine;
namespace FrameSyncBattle
{
    public class UnitAIFsm : FsUnitFsm<FsUnitAI>
    {

    }

    // public class UnitAIFsm :IFsm<FsUnitAI>
    // {
    //     public FsUnitAI Context;
    //     public IFsmState<FsUnitAI> Current;
    //     public string CurrentStateName { get; private set; }
    //     public Dictionary<string, FsUnitAIStateBase> StateMap = new();

    //     private float m_StateTimer;


    //     public float GetStateTime()
    //     {
    //         return m_StateTimer;
    //     }
    //     public void AddState(string key,IFsmState<FsUnitAI> state)
    //     {
    //         if (StateMap.ContainsKey(key)) return;
    //         StateMap.Add(key,state as FsUnitAIStateBase);
    //     }
    //     public IFsmState<FsUnitAI> GetState(string stateName)
    //     {
    //         if (StateMap.ContainsKey(stateName)) return StateMap[stateName];
    //         return null;
    //     }
    //     public void ChangeState(string stateName,bool sameChange = false)
    //     {
    //         var next = GetState(stateName);
    //         if (next == null) return;
    //         if (sameChange == false && next == Current) return;
    //         Current?.Exit(Context);
    //         Current = next;
    //         CurrentStateName = stateName;
    //         m_StateTimer = 0;
    //         Current.Enter(Context);
    //     }

    //     public void UpdateFsm(float deltaTime)
    //     {
    //         m_StateTimer += deltaTime;
    //         Current?.Update(Context,deltaTime);
    //     }
    // }


    public class AIMiddleState
    {
        //public const string AttackMove = "AttackMove";//等于A地板
        public const string AttackEntity = "AttackEntity"; //追击并且攻击单位 完成后进入Stop
        //public const string AttackGround = "AttackGround";//一直攻击地面 如果有最小射程 会自动调整攻击位置来满足
        //public const string MoveToPosition = "MoveToPosition"; //移动到指定位置
        //public const string Follow = "Follow";//跟随移动
        //public const string Stop = "Stop";
        /**待机策略 没有单位AI行为 但是也不会管具体单位BaseAI*/
        public const string Hold = "Hold";
        /**施法策略*/
        public const string Skill = "Skill";
    }
    public class AIBaseState
    {
        public const string Move = "Move";
        public const string MoveToEntity = "MoveToEntity";
        public const string Attack = "Attack";
        public const string Idle = "Idle";
        public const string Death = "Death";
        public const string Skill = "Skill";
        public const string Hurt = "Hurt";
        public const string CoolDownIdle = "CoolDownIdle";
        
        public const string CoolDownFinish = "CoolDownFinish";
        public const string Hold = "Hold";
        public const string HoldHurt = "HoldHurt";
    }
    public abstract class FsUnitAIStateBase: IFsmState<FsUnitAI>
    {
        public abstract void Enter(FsUnitAI content);

        public abstract void Update(FsUnitAI content, float deltaTime);

        public abstract void Exit(FsUnitAI content);
        
    }

    public class BState_Death : FsUnitAIStateBase
    {
        public override void Enter(FsUnitAI content)
        {
            content.Me.PlayAnimation(AnimationConstant.Death);
        }
        public override void Update(FsUnitAI content, float deltaTime)
        {
            if (content.Me.IsDead == false)
            {
                content.RequestChangeBase(AIBaseState.Idle);
            }
        }

        public override void Exit(FsUnitAI content)
        {
            
        }
    }
    public class BState_Idle : FsUnitAIStateBase
    {
        public override void Enter(FsUnitAI content)
        {
            //复活登场保护窗：Birth 演出期间抑制 Idle 循环动画请求，
            //否则 FsSpinePlayer 非 Birth 动画会 KillSpawnedBirthFx + ResetBirth 毁掉登场淡入
            if (content.Me.WaitingForReliveBirth)
            {
                content.CurrentStateJustEnteredFromReliveHold = true;
                return;
            }
            content.Me.PlayLoopAnimation(AnimationConstant.Idle);
        }
        public override void Update(FsUnitAI content, float deltaTime)
        {
            //保护窗到期的那一帧由这里接管补播 Idle（Enter 已被保护窗跳过，不会重入）
            if (content.Me.WaitingForReliveBirth == false && content.CurrentStateJustEnteredFromReliveHold)
            {
                content.CurrentStateJustEnteredFromReliveHold = false;
                content.Me.PlayLoopAnimation(AnimationConstant.Idle);
            }
        }

        public override void Exit(FsUnitAI content)
        {
            
        }
    }
    public class BState_Skill : FsUnitAIStateBase
    {
        public FsUnitLogic TargetEntity;
        public Vector3 TargetPosition;
        public string SkillId;
        public SkillBase CastingSkill;
        public SkillBase OrderSkill;

        public override void Enter(FsUnitAI content)
        {
            TargetEntity = content.GetBaseTarget();
            TargetPosition = content.GetBaseTargetPosition();
            SkillId = content.GetBaseSkillID();
            // TargetPosition = content.PB_TargetPosition;
            // SkillId = content.PB_SkillId;
            //复活登场保护窗：抑制基础 Idle 循环请求（施法动画由技能流程单独驱动，不受影响）
            if (content.Me.WaitingForReliveBirth) return;
            content.Me.PlayLoopAnimation(AnimationConstant.Idle);
        }
        
        public override void Update(FsUnitAI content, float deltaTime)
        {
            if (CastingSkill != null)
            {
                //正在施法的话 等技能释放接受后进入普通状态
                if (CastingSkill.State is SkillFlow.None or SkillFlow.Finish)
                {
                    content.RequestChangeBase(AIBaseState.Idle);
                    return;
                }
                return;
            }
            
            
            var skill = OrderSkill??content.Me.SkillHandler.FindById(SkillId);
            var Order = SkillCastOrder.Create(content.Me, skill);
            if (skill != null)
            {
                OrderSkill = skill;
                bool castResult = false;
                if (skill.IsReadyToStartCastSkill())
                {
                    castResult = skill.TryCast(content.Battle,Order);

                    if (castResult == false)
                    {
                        content.RequestChangeBase(AIBaseState.Idle);
                        return;
                    }
                    else
                    {
                        CastingSkill = skill;
                    }
                }
            }
            else
            {
                content.RequestChangeBase(AIBaseState.Idle);
            }
        }
        
        public override void Exit(FsUnitAI content)
        {
            CastingSkill?.Stop(content.Battle);
            OrderSkill = null;
            CastingSkill = null;
            SkillId = null;
            TargetEntity = null;
        }
    }
    
    //基础攻击状态 只关心当前这一次攻击行为的控制
    public class BState_Attack : FsUnitAIStateBase
    {
        public FsUnitLogic Target;
        public override void Enter(FsUnitAI content)
        {
            //进入Attack状态就代表已经满足所有前提要求 这些条件在转换状态时候判断

            Target = content.GetBaseTarget();
            //停止移动 看向目标 发起攻击
            //不管如何先进入idle
            //复活登场保护窗：抑制 Idle 循环请求
            if (content.Me.WaitingForReliveBirth) return;
            content.Me.PlayLoopAnimation(AnimationConstant.Idle);
            // content.Me.NormalAttack.AttackTarget(Target);
        }

        public override void Update(FsUnitAI content, float deltaTime)
        {
            if (content.Me.CanAttack() == false)
            {
                content.RequestChangeBase(AIBaseState.Idle);
                return;
            }
        }
        public override void Exit(FsUnitAI content)
        {
            //强制停止攻击 攻击准备动画逻辑应该就在这个动作中实现
            // content.Me.NormalAttack.StopAttack();
            Target = null;
        }
    }
    public class BState_Move : FsUnitAIStateBase
    {
        public float ReachDistance;
        public FsUnitLogic TargetEntity;
        public Vector3 TargetPosition;
        
        private float nextUpdateRemainTime = 0;

        public override void Enter(FsUnitAI content)
        {
            // ReachDistance = content.PB_MoveReachDistance;
            // TargetEntity = content.PB_TargetEntity;
            // TargetPosition = content.PB_TargetPosition;
            ReachDistance = content.GetMoveReachDistance();
            TargetEntity = content.GetBaseTarget();
            TargetPosition = content.GetBaseTargetPosition();
            nextUpdateRemainTime = 0;
            //复活登场保护窗：抑制 Move 循环请求（FsSpinePlayer 非 Birth 动画会杀 Birth 演出）
            if (content.Me.WaitingForReliveBirth) return;
            content.Me.PlayLoopAnimation(AnimationConstant.Move);
        }
        public override void Update(FsUnitAI content, float deltaTime)
        {
            if (content.Me.CanMove() == false)
            {
                content.RequestChangeBase(AIBaseState.Idle);
                return;
            }
            
            var goal = TargetEntity?.Position ?? TargetPosition;
            var goalRadius = TargetEntity?.Radius ?? 0;
            var reachCheck = ReachDistance + goalRadius;
            //FsDebug.Log($"AI CHECK REACH TARGET {DistanceUtils.DistanceBetween2D(content.Me,goal,true)} ? {reachCheck}");
            if (DistanceUtils.IsReachPosition2D(content.Me, true, goal, reachCheck))
            {
                content.RequestChangeBase(AIBaseState.Idle);
            }
            else
            {
                nextUpdateRemainTime -= deltaTime;
                if (nextUpdateRemainTime <= 0)
                {
                    nextUpdateRemainTime = 0.2f;
                    content.Me.MoveService.MoveToPosition(goal, ReachDistance);
                }
            }
        }

        public override void Exit(FsUnitAI content)
        {
            ReachDistance = 0;
            TargetEntity = null;
            TargetPosition = Vector3.zero;
            content.Me.MoveService.StopMove();
        }
    }
    #region MiddleAI
    public class MState_Hold : FsUnitAIStateBase
    {
        public override void Enter(FsUnitAI content)
        {
            
        }

        public override void Update(FsUnitAI content, float deltaTime)
        {
            
        }

        public override void Exit(FsUnitAI content)
        {
            
        }
    }
    public class MState_Skill : FsUnitAIStateBase
    {
        //靠近去释放技能 但是现在默认技能都无限距离
        
        public FsUnitLogic TargetEntity;
        public Vector3 TargetPosition;
        public string SkillId;
        public SkillBase CastingSkill;
        public SkillBase OrderSkill;
        
        public override void Enter(FsUnitAI content)
        {
            // TargetEntity = content.PM_TargetEntity;
            // TargetPosition = content.PM_TargetPosition;
            // SkillId = content.PM_SkillId;
            TargetEntity = content.GetMidTarget();
            TargetPosition = content.GetMidTargetPosition();
            SkillId = content.GetMidSkillID();
        }

        public override void Update(FsUnitAI content, float deltaTime)
        {
            if (CastingSkill != null)
            {
                //没有正常发动技能 或者技能已经结束都退出该AI状态
                if (CastingSkill.State is SkillFlow.None or SkillFlow.Finish)
                    content.RequestChangeMiddle(AIMiddleState.Hold);
                return;
            }

            var skill = OrderSkill??content.Me.SkillHandler.FindById(SkillId);
            if (skill != null)
            {
                OrderSkill = skill;
                float castRange = skill.CastRange;
                float chaseStopDistance = castRange - content.GetCastRange();
                //-0.5 保证处于攻击范围内，防止在攻击范围边缘反复鬼畜
                var dis = DistanceUtils.DistanceBetween2D(content.Me, TargetEntity, true);
                if (dis <= castRange)
                {
                    //cast
                    if (skill.IsReadyToStartCastSkill())
                    {
                        //交由基础状态机去实际释放技能
                        // content.PB_TargetEntity = TargetEntity;
                        // content.PB_TargetPosition = TargetPosition;
                        // content.PB_SkillId = SkillId;

#if UNITY_EDITOR
                        Debug.Log($" {content.Me.Id} Ready to Cast Skill {SkillId}");
#endif
                        content.SetupBaseSkill(SkillId,TargetEntity,TargetPosition);
                        content.RequestChangeBase(AIBaseState.Skill);
                        CastingSkill = skill;
                    }
                }
                else
                {
                    ChaseTarget(content,chaseStopDistance);
                }
            }
            else
            {
                //如果skill丢失 就直接停止
                content.RequestChangeMiddle(AIMiddleState.Hold);
            }
        }
        
        private void ChaseTarget(FsUnitAI content,float stopDistance)
        {
            if(content.Me.CanMove())
            {
                // content.PB_TargetEntity = TargetEntity;
                // content.PB_TargetPosition = TargetPosition;
                // content.PB_MoveReachDistance = stopDistance;
                content.SetupMoveTarget(TargetEntity,TargetPosition,stopDistance);
                content.RequestChangeBase(AIBaseState.Move);
            }
        }

        public override void Exit(FsUnitAI content)
        {
            OrderSkill = null;
            CastingSkill = null;
            TargetEntity = null;
            SkillId = null;
        }
    }
    
    public class MState_AttackTarget : FsUnitAIStateBase
    {
        public FsUnitLogic TargetEntity;

        public override void Enter(FsUnitAI content)
        {
            TargetEntity = content.GetMidTarget();
        }
        public override void Update(FsUnitAI content, float deltaTime)
        {
            float attackRange = content.Me.GetAttackRange();
            float chaseStopDistance = attackRange - content.GetAttackRange();
            //要追击的时候额外多靠近Adjust的距离 保证处于攻击范围内，防止在攻击范围边缘反复鬼畜
            if (content.Battle.EntityService.IsEntityValidTobeTargeted(content.Me, TargetEntity) == false || content.Me.CanAttack() == false)
            {
                TargetEntity = null;
            }
            if (TargetEntity != null)
            {
                // //处于攻击行动中时 应该不能让AI切换成其他动作 比如切换进入移动等
                // //可以攻击的情况下 尝试转入攻击行动状态
                // if (content.Me.NormalAttack.AttackReady(false))
                // {
                //     var dis = DistanceUtils.DistanceBetween2D(content.Me, TargetEntity, true);
                //     if (dis <= attackRange)
                //     {
                //         //可以重复进入攻击状态 来发起新的攻击
                //         // content.PB_TargetEntity = TargetEntity;
                //         content.SetupBaseTarget(TargetEntity);
                //         content.RequestChangeBase(AIBaseState.Attack,true);
                //     }
                //     else
                //     {
                //         ChaseTarget(content,chaseStopDistance);
                //     }
                // }else
                // {
                //     var inAttacking = content.Me.NormalAttack.GetCurrentState() != AttackFlowState.None;
                //     //FsDebug.Log($"ATTACK CHASE  attacking:{inAttacking} {content.Me.NormalAttack.GetCurrentState()}");
                //     if (inAttacking == false)
                //     {
                //         //不再攻击的时候 超出攻击范围才追击
                //         var dis = DistanceUtils.DistanceBetween2D(content.Me, TargetEntity, true);
                //         if(dis>attackRange)
                //             ChaseTarget(content,chaseStopDistance);
                //     }
                // }
            }
            else
            {
                content.RequestChangeMiddle(AIMiddleState.Hold);
            }
        }

        
        public override void Exit(FsUnitAI content)
        {
            TargetEntity = null;
        }

        private void ChaseTarget(FsUnitAI content,float stopDistance)
        {
            if(content.Me.CanMove())
            {
                // content.PB_TargetEntity = TargetEntity;
                // content.PB_MoveReachDistance = stopDistance;
                content.SetupMoveTarget(TargetEntity,stopDistance);
                content.RequestChangeBase(AIBaseState.Move);
            }
        }
        
    }
    #endregion
    
}