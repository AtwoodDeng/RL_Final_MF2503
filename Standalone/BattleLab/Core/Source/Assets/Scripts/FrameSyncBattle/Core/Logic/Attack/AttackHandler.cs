using System;
using System.Collections.Generic;
using UnityEngine;

namespace FrameSyncBattle
{

    public interface IFsEntityFrame
    {
        /// <summary>
        /// 在战斗帧中每帧更行的方法
        /// </summary>
        /// <param name="battle"></param>
        /// <param name="entity"></param>
        /// <param name="deltaTime"></param>
        /// <param name="cmd"></param>
        void OnEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime,FsCmd cmd);
        /// <summary>
        /// 从战斗中移除时调用,用于清理资源
        /// </summary>
        /// <param name="battle"></param>
        void OnRemove(FsBattleLogic battle);
    }

    
    /// <summary>
    /// 在战斗状态机中，对战斗内角色逻辑进行处理的处理器
    /// </summary>
    public interface IFsUnitLogicHandler : IFsEntityFrame
    {
        /// <summary>
        /// 聚焦目标实体帧更新，发生在状态机内部，适用于处理状态机内部的Handler触发的事件
        /// </summary>
        /// <param name="battle"></param>
        /// <param name="entity"></param>
        /// <param name="deltaTime"></param>
        /// <param name="cmd"></param>
        void OnFocusedEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime,FsCmd cmd);


    }

    public enum AttackFlowState
    {
        None,
        Start,
        FirstFired,
        FireEnd,
    }

    public class AttackTempData
    {
        public AttackData AttackData;
        public int AttackHitIndex;
        public int AttackId;
    }
    public interface IAttackHandlerCaller
    {
        float GetAttackRangeBuffer();
        AttackFlowState GetCurrentState();
        bool AttackReady(bool ignoreBackSwing);
        int CommitOverrideAttack(AttackData attackData, int priority);
        void AttackTarget(FsUnitLogic target);
        /// <summary>
        /// 打断攻击流程
        /// </summary>
        void StopAttack();
    }
    public interface IAttackHandler: IAttackHandlerCaller,IFsUnitLogicHandler
    {
        
    }

    // [Obsolete("Use Skill Handler instead")]
    // public class NormalAttackHandler : IAttackHandler
    // {
    //     //攻击速度归一到统一攻击间隔 如果动画时间大于攻击间隔，则要带默认速度修正
    //     public const float ExtraAttackRangeBuffer = 1.5f;
    //     public AttackData[] NormalAttack { get; private set; }

    //     public float GetAttackRangeBuffer()
    //     {
    //         float attackRange = Owner.GetAttackRange();
    //         if (FlowState == AttackFlowState.Start || FlowState == AttackFlowState.FirstFired)
    //             return ExtraAttackRangeBuffer + attackRange;
    //         return attackRange;
    //     }

    //     public AttackFlowState GetCurrentState()
    //     {
    //         return FlowState;
    //     }
    //     public FsUnitLogic Owner { get; private set; }

    //     public float CoolDown { get; private set; }
        
    //     public NormalAttackHandler(FsUnitLogic owner,float cooldown,UnitAttackData data)
    //     {
    //         Owner = owner;
    //         CoolDown = cooldown;
    //         AttackId = 0;
    //         NormalAttack = data.AttackDatas;
    //     }
        
    //     //--攻击相关--
    //     /// <summary>
    //     /// 默认是1 攻速+100%后 这个数值会为2
    //     /// </summary>
    //     protected float CurrentAttackTimeScale { get; private set; } = 1f;
    //     /// <summary>
    //     /// 攻击冷却
    //     /// </summary>
    //     protected float CurrentAttackCoolDown{ get; private set; }
    //     protected AttackFlowState FlowState { get; private set; }
    //     protected AttackData CurrentAttack { get; private set; }
    //     protected int AttackId { get; private set; }
    //     protected int CurrentAttackHitIndex { get; private set; }
    //     protected float CurrentAttackTimer { get; private set; }
    //     protected FsUnitLogic CurrentTarget { get; private set; }
    //     protected bool AttackActive { get; private set; }

    //     protected FsCmd currentCmd;

    //     protected AttackData GetOneAttack(FsBattleLogic battle,FsUnitLogic target)
    //     {
    //         //按照目标类型 距离等情况 可以考虑取出不同的攻击行为去攻击目标
    //         var length = NormalAttack.Length;
    //         var atk =  NormalAttack[battle.RandomGen.Next(length)];
            
    //         //--发起事件--
    //         var evt = GameEvent.New<GE_AnyUnitPrepareAttack>();
    //         evt.Source = Owner;
    //         evt.Target = target;
    //         evt.OriginAttack = atk;
    //         evt.RaiseToBattle(battle);
    //         evt.Recycle();
    //         //--
            
    //         if (CommittedAttack != null)
    //         {
    //             atk = CommittedAttack;
    //             ResetCommittedAttack();
    //         }
    //         return atk;
    //     }

    //     /// <summary>
    //     /// 下一次攻击
    //     /// </summary>
    //     protected AttackData CommittedAttack { get; private set; }
    //     protected int CommittedPriority { get; private set; }
    //     void ResetCommittedAttack()
    //     {
    //         CommittedAttack = null;
    //         CommittedPriority = 0;
    //     }
    //     public int CommitOverrideAttack(AttackData attackData,int priority)
    //     {
    //         if (CommittedAttack == null || priority >= CommittedPriority)
    //         {
    //             CommittedAttack = attackData;
    //             CommittedPriority = priority;
    //             AttackId++;
    //             return AttackId;
    //         }
    //         return 0;
    //     }
        
    //     public void AttackTarget(FsUnitLogic target)
    //     {
    //         CurrentTarget = target;
    //         AttackActive = true;
    //     }

    //     public void StopAttack()
    //     {
    //         AttackActive = false;
    //         if (FlowState == AttackFlowState.None) return;
    //         FlowState = AttackFlowState.None;
    //         CurrentTarget = null;
    //         CurrentAttackTimer = 0;
    //         CurrentAttackHitIndex = 0;
    //         CurrentAttack = null;
    //         CurrentAttackTimeScale = 1f;
    //     }

    //     public bool AttackReady(bool ignoreBackSwing)
    //     {
    //         //None说明完全就绪 FireEnd说明正处于后摇中
    //         return CurrentAttackCoolDown <= 0 && (FlowState == AttackFlowState.None || (ignoreBackSwing && FlowState == AttackFlowState.FireEnd));
            
    //     }

    //     private void OnAttackObjectEnd(FsBattleLogic battle,FsMissileLogic missileObject,bool valid)
    //     {
    //         var target = missileObject.Target;
    //         var position = missileObject.MissileResultPosition;
    //         if (!(missileObject.BindData is AttackTempData data)) return;
    //         //battle.CreateFxEntity("test_fx",5,missileObject.Position,Vector3.zero).Destroy(1f);
    //         DoAttackDamage(battle,0,data,position,target);
    //     }
        
    //     private bool HitFilter(FsBattleLogic battle,FsUnitLogic target)
    //     {
    //         if (target.IsDead) return false;
    //         if (battle.EntityService.IsEnemy(Owner, target) == false) return false;
    //         return true;
    //     }

    //     private void MeleeHitEnd(FsBattleLogic battle,AttackTempData data)
    //     {
    //         bool hit = DoAttackDamage(battle,Owner.GetAttackRange(),data,Owner.Position,CurrentTarget);
    //         if (hit)
    //         {
    //             //todo create fx
    //             //var attackHitData = data.Attack.HitDatas[data.AttackHitIndex];
    //             //AnimateModel.Create(attackHitData.MeleeHitFx).SetPosition(CurrentTarget.GetBeHitPosition()).SetAutoRemove();
    //         }
    //     }

    //     private bool DoAttackDamage(FsBattleLogic battle,float baseRange,AttackTempData data,Vector3 position,FsUnitLogic target)
    //     {
    //         var hit = false;
    //         var attackHitData = data.AttackData.HitDatas[data.AttackHitIndex];
    //         var damageRange = attackHitData.DamageRange;
    //         if (damageRange <= 0)
    //         {
    //             if (HitFilter(battle,target) && target.BeHitCheck(position, baseRange+ExtraAttackRangeBuffer))
    //             {
    //                 FsDamageInfo damageInfo = FsDamageInfo.CreateAttackDamage(Owner,target,attackHitData.DamagePct).BindAttackIndex(data.AttackId);
    //                 battle.ProcessDamage(damageInfo,currentCmd);
    //                 hit = true;
    //             }
    //         }
    //         else
    //         {
    //             List<FsUnitLogic> list = new List<FsUnitLogic>();
    //             battle.EntityService.CollectUnitsInPositionRange2D(list,position,damageRange,HitFilter);
    //             foreach (var aoeTarget in list)
    //             {
    //                 FsDamageInfo damageInfo = FsDamageInfo.CreateAttackDamage(Owner,aoeTarget,attackHitData.DamagePct).BindAttackIndex(data.AttackId);
    //                 battle.ProcessDamage(damageInfo,currentCmd);
    //                 hit = true;
    //             }
    //         }
    //         return hit;
    //     }
        
        
    //     public void OnFocusedEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
    //     {

    //     }

    //     public void OnRemove(FsBattleLogic battle)
    //     {
    //     }

    //     public void OnEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
    //     {
    //         currentCmd = new FsCmd(cmd);
    //         //cool down timer
    //         if (CurrentAttackCoolDown > 0)
    //             CurrentAttackCoolDown -= deltaTime * CurrentAttackTimeScale;
            
    //         //try to start
    //         if (AttackReady(true) && AttackActive)
    //         {
    //             AttackActive = false;
    //             ChangeState(battle,AttackFlowState.Start);
    //         }
    //         if (FlowState == AttackFlowState.None) return;
    //         CurrentAttackTimer += deltaTime * CurrentAttackTimeScale;
    //         if (FlowState == AttackFlowState.Start)
    //         {
    //             //todo face target
    //             //if(CurrentTarget!=null)
    //                 //Owner.LookAtTarget2D(CurrentTarget.Position);
    //         }
    //         if (FlowState == AttackFlowState.Start || FlowState == AttackFlowState.FirstFired)
    //         {
    //             var hit = CurrentAttack.GetCurrentHit(CurrentAttackTimer,CurrentAttackHitIndex);
    //             if (hit != null)
    //             {
    //                 ChangeState(battle,AttackFlowState.FirstFired,hit);
    //                 CurrentAttackHitIndex++;
    //             }
    //             if (CurrentAttack.IsLastHitIndex(CurrentAttackHitIndex))
    //             {
    //                 ChangeState(battle,AttackFlowState.FireEnd);
    //             }
    //         }
    //         if (FlowState == AttackFlowState.FireEnd )
    //         {
    //             if (CurrentAttackTimer >= CurrentAttack.AnimTime)
    //             {
    //                 ChangeState(battle,AttackFlowState.None);
    //             }
    //         }
    //     }


    //     protected void ChangeState(FsBattleLogic battle,AttackFlowState state,object param = null)
    //     {
    //         if (FlowState == state && state!= AttackFlowState.FirstFired) return;
    //         if (state == AttackFlowState.Start)
    //         {
    //             //真正开始攻击流程 
    //             AttackId++;
    //             CurrentAttackTimeScale = Owner.CurrentAttackTimeScaler;
    //             CurrentAttack = GetOneAttack(battle,CurrentTarget);
    //             Owner.ViewModel = AttackId.ToString();
    //             CurrentAttackHitIndex = 0;
    //             Owner.PlayAnimation(new PlayAnimParam(CurrentAttack.Anim,false,0,CurrentAttackTimeScale,false));
    //             //Owner.PlayAnimation(CurrentAttack.Anim,CurrentAttack.AnimSuffix,CurrentAttackTimeScale,CurrentAttack.NoFade?0f:0.15f);
    //         }
    //         else if (state == AttackFlowState.FirstFired)
    //         {
    //             if (CurrentAttackHitIndex == 0)
    //             {
    //                 CurrentAttackCoolDown = CoolDown / CurrentAttackTimeScale;
                    
    //                 //--发起事件--
    //                 var evt = GameEvent.New<GE_AnyUnitStartAttackAffect>();
    //                 evt.Source = Owner;
    //                 evt.Target = CurrentTarget;
    //                 evt.OriginAttack = CurrentAttack;
    //                 evt.RaiseToBattle(battle);
    //                 evt.Recycle();
    //                 //--
                    
    //             }
    //             if (param is AttackHitData attack)
    //             {
    //                 if (attack.IsMelee)
    //                 {
    //                     AttackTempData bindData = new AttackTempData();
    //                     bindData.AttackData = CurrentAttack;
    //                     bindData.AttackHitIndex = CurrentAttackHitIndex;
    //                     bindData.AttackId = AttackId;
    //                     MeleeHitEnd(battle,bindData);
    //                 } else
    //                 {
    //                     AttackTempData bindData = new AttackTempData();
    //                     bindData.AttackData = CurrentAttack;
    //                     bindData.AttackHitIndex = CurrentAttackHitIndex;
    //                     bindData.AttackId = AttackId;
    //                     Vector3 start = Owner.Position + Quaternion.Euler(Owner.Euler) * attack.AttackFireOffset;
                        
    //                     var missile = battle.AddEntity<FsMissileLogic>(Owner.TeamID,FsEntityType.Missile,start,Owner.Euler,new FsEntityInitData());
    //                     missile.SetModel(attack.AttackModel, attack.AttackModelScale);
    //                     missile.SetBase(attack.AttackFlySpeed,attack.AttackFlyArc, attack.AttackFlySideSpin)
    //                         .AimTarget(start,CurrentTarget,attack.LockTarget)
    //                         .Fire(Owner,bindData,OnAttackObjectEnd);
                        
    //                 }
    //             }
    //         }
    //         else if (state == AttackFlowState.FireEnd)
    //         {
                
    //         }
    //         else if (state == AttackFlowState.None)
    //         {
    //             // Owner.PlayLoopAnimation(AnimationConstant.Idle);
    //             StopAttack();
    //         }
    //         FlowState = state;
    //     }

    // }
}