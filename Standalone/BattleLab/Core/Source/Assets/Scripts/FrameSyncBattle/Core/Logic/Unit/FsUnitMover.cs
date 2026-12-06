using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FrameSyncBattle
{
    
    /// <summary>
    /// 运动器接口
    /// 运动器会控制角色进行强制移动
    /// </summary>
    public interface IFsUnitMover
    {
        public FsUnitMoverStatus CheckStatus(FsBattleLogic battle, FsUnitLogic owner);
        public int GetMoverPriority(FsBattleLogic battle, FsUnitLogic owner);
        public FsUnitMoveStep MoveStepLogic(FsBattleLogic battle, FsUnitLogic owner);
        public void Cancel();
    }


    
    public struct FsUnitMoveStep
    {
        public Vector3 Step;
        public MoveStepType Type;

        public static FsUnitMoveStep Zero = new FsUnitMoveStep()
        {
            Step = Vector3.zero,
            Type = MoveStepType.ExtraMove,
        };
    }

    public enum FsUnitMoverStatus
    {
        Running,
        Wait,
        End,
        Null,
    }

    /// <summary>
    /// Mover 结束判定模式
    /// </summary>
    public enum FsUnitMoverFinishMode
    {
        /// <summary>按距离结束：到达 ReachDistance 内即结束</summary>
        ByDistance,
        /// <summary>按时间结束：到达 MaxTime 结束，受 MinTime 约束</summary>
        ByTime,
        /// <summary>先满足 MinTime，再按距离结束</summary>
        ByMinTimeThenDistance,
    }

    public class FsUnitMover2D : IFsUnitMover
    {
        protected Vector3 TargetPosition;
        protected FsUnitLogic Target;
        protected float Delay;
        protected float Speed;
        protected float MinSpeed;
        protected float MinTime;
        protected float MaxTime;
        protected float ReachDistance;
        protected bool ConsidierCollider;
        protected FsUnitMoverFinishMode FinishMode = FsUnitMoverFinishMode.ByDistance;
        protected int Priority = 0;
        protected string EnterAnim;
        protected bool IsEnterAnimLoop;
        protected string ExitAnim;
        protected bool IsExitAnimLoop;
        protected float AnimSpeed;

        protected bool OverrideAnimation = false;

        /// <summary>
        /// 设置动画
        /// </summary>
        /// <param name="enter">会循环播放</param>
        /// <param name="exit"></param>
        /// <param name="speed"></param>
        /// <returns></returns>
        public FsUnitMover2D SetAnim(string enter, bool isEnterAnimLoop, string exit, bool isExitAnimLoop,float speed = 1f  )
        {
            this.EnterAnim = enter;
            this.ExitAnim = exit;
            this.IsEnterAnimLoop = isEnterAnimLoop;
            this.IsExitAnimLoop = isExitAnimLoop;
            this.AnimSpeed = speed;
            return this;
        }
        
        public FsUnitMover2D SetAnimOverride( bool overAnim )
        {
            this.OverrideAnimation = overAnim;
            return this;
        }
        
        public FsUnitMover2D SetBase(int priority,float delay)
        {
            this.Priority = priority;
            this.Delay = delay;
            return this;
        }
        
        public FsUnitMover2D SetTarget(Vector3 target,float reach , bool isCollider )
        {
            this.TargetPosition = target;
            this.Target = null;
            this.ReachDistance = reach;
            this.ConsidierCollider = isCollider;
            return this;
        }
        
        public FsUnitMover2D SetTarget(FsUnitLogic target,float reach , bool isCollider )
        {
            this.Target = target;
            this.TargetPosition = target.Position;
            this.ReachDistance = reach;
            this.ConsidierCollider = isCollider;
            return this;
        }



        public FsUnitMover2D SetBySpeed(float speed)
        {
            this.Speed = speed;
            this.FinishMode = FsUnitMoverFinishMode.ByDistance;
            return this;
        }

        public FsUnitMover2D SetByTime(float min, float max,float minSpeed)
        {
            this.MinSpeed = minSpeed;
            this.MinTime = min;
            this.MaxTime = max;

            if (max > 0)
                this.FinishMode = FsUnitMoverFinishMode.ByTime;
            else if (min > 0)
                this.FinishMode = FsUnitMoverFinishMode.ByMinTimeThenDistance;
            else
                this.FinishMode = FsUnitMoverFinishMode.ByDistance;

            return this;
        }
        
        protected float DelayTimer { get; private set; }
        protected float MoverTimer { get; private set; }
        protected int InitState { get; private set; }

        public override string ToString()
        {
            string info = $"Type: Mover2D , S {Status} , FM {FinishMode} , MT :{MoverTimer.ToString("00.0")} / {MaxTime.ToString("00.0")}";
            
            if ( Delay > 0 )
            {
                info += $"| Delay :{DelayTimer.ToString("00.0")}/{Delay.ToString("00.0")}";
            }

            if ( OverrideAnimation )
            {
                info += $"| EnterA : {EnterAnim} , ExitA : {ExitAnim} ";
            }

            return info;
        }

        public float GetMoverTimer()
        {
            return MoverTimer;
        }

        public float GetDelayTimer()
        {
            return DelayTimer;
        }
        
        protected Vector3 CalGoalPosition()
        {
            if (Target != null && !Target.IsRemoved)
                TargetPosition = Target.Position;
            return TargetPosition;
        }

        protected FsUnitMoverStatus Status = FsUnitMoverStatus.Running;

        public FsUnitMoverStatus CheckStatus(FsBattleLogic battle, FsUnitLogic owner)
        {
            return Status;
        }

        public FsUnitMoverStatus GetCurrentStatus()
        {
            return Status;
        }

        public int GetMoverPriority(FsBattleLogic battle, FsUnitLogic owner)
        {
            return Priority;
        }


        protected virtual void OnMoveStart(FsBattleLogic battle, FsUnitLogic owner)
        {
            var goal = CalGoalPosition();
            var dir = goal - owner.Position;
            dir.y = 0;
            if (Speed < 0 && MinTime > 0)
            {
                //小于0代表要用时间计算 起始位置很靠近的话可能速度就是会很低 需要有一个最小速度
                Speed = dir.magnitude / MinTime;
                if (Speed < MinSpeed)
                    Speed = MinSpeed;
            }
        }
        protected virtual FsUnitMoveStep OnMoveUpdate(FsBattleLogic battle, FsUnitLogic owner)
        {
            var goal = CalGoalPosition();
            var dir = goal - owner.Position;
            
            var speed = Speed;
            var stepDis = speed * battle.GetFrameDeltaTime();
            // var remainDis = DistanceUtils.DistanceBetween2D(owner.Position, goal);
            var remainDis = GetRemainDistance(owner);
            if (remainDis - stepDis <= ReachDistance)
            {
                stepDis = Mathf.Max(0f, remainDis - ReachDistance);
            }

            var step = dir.normalized * stepDis;


            return new FsUnitMoveStep() {Step = step, Type = MoveStepType.ExtraMove};
            
        }
        protected virtual void OnMoveEnd(FsBattleLogic battle, FsUnitLogic owner)
        {
            // 移动结束时强制对齐 Z 坐标：到达判断基于 XZ 平面 2D 距离，
            // 当目标与自身 Y 不同时 3D 归一化会分流步长到 Y，导致 Z 未完全到位，
            // 进而在透明深度排序中出现视觉层级错误（攻击者被目标遮挡）。
            var goal = CalGoalPosition();
            var pos = owner.Position;
            pos.z = goal.z;
            owner.SetPosition(pos);
        }

        protected float GetRemainDistance( FsUnitLogic owner  )
        {
            var goal = CalGoalPosition();
            var remainDis = DistanceUtils.DistanceBetween2D(owner.Position, goal);

            if ( ConsidierCollider )
            {
                if ( Target != null )
                {
                    remainDis -= Target.Radius;
                
                }
                remainDis -= owner.Radius;
            }

            return Mathf.Max( 0 , remainDis );
        }

        protected virtual bool CheckMoveFinish(FsBattleLogic battle, FsUnitLogic owner)
        {
            switch (FinishMode)
            {
                case FsUnitMoverFinishMode.ByTime:
                    // 没到最小时间 即使抵达也不会结束
                    if (MinTime > 0 && MoverTimer < MinTime)
                        return false;
                    // 到了最大时间 即使没抵达也会结束
                    if (MaxTime > 0 && MoverTimer >= MaxTime)
                        return true;
                    return false;

                case FsUnitMoverFinishMode.ByMinTimeThenDistance:
                    // 没到最小时间 即使抵达也不会结束
                    if (MinTime > 0 && MoverTimer < MinTime)
                        return false;
                    // 直接break 通过距离判断
                    break;

                case FsUnitMoverFinishMode.ByDistance:
                default:
                    break;
            }

            var stepDis = Speed * battle.GetFrameDeltaTime() * 0.1f;
            var remainDis = GetRemainDistance(owner);
            return remainDis - stepDis <= ReachDistance;
        }

         public FsUnitMoveStep MoveStepLogic(FsBattleLogic battle, FsUnitLogic owner)
        {
            if (Status != FsUnitMoverStatus.Running)
                return FsUnitMoveStep.Zero;

            if (InitState == 0)
            {
                InitState = 1; //初始化
                DelayTimer = Delay;
                OnMoveStart(battle,owner);
                // 一些历史遗留问题，尽量不要在FsUnitAI 之外的地方修改动画
                if(OverrideAnimation && string.IsNullOrEmpty(EnterAnim)==false)
                {
                    if ( IsEnterAnimLoop )
                        owner.PlayLoopAnimation(EnterAnim,AnimSpeed);
                    else 
                        owner.PlayAnimation(EnterAnim,AnimSpeed);

                }
            } 

            //配有延迟时间则要等待延迟后才有移动
            if (Delay > 0)
            {
                DelayTimer -= battle.GetFrameDeltaTime();
                if (DelayTimer > 0)
                    return FsUnitMoveStep.Zero;
            }

            MoverTimer += battle.GetFrameDeltaTime();
            var step = OnMoveUpdate(battle,owner);
            var isDone = CheckMoveFinish(battle,owner);


            //var isDone = remainDis <= ReachDistance + 0.001f;
            if (isDone)
            {
                Status = FsUnitMoverStatus.End;
                // 一些历史遗留问题，尽量不要在FsUnitAI 之外的地方修改动画
                if( OverrideAnimation && string.IsNullOrEmpty(ExitAnim)==false)
                {
                    if ( IsExitAnimLoop )
                        owner.PlayLoopAnimation(ExitAnim,AnimSpeed);
                    else 
                        owner.PlayAnimation(ExitAnim,AnimSpeed);
                }
                OnMoveEnd(battle,owner);
            }
            return step;
        }

        
        // public FsUnitMoveStep MoveStepLogic(FsBattleLogic battle, FsUnitLogic owner)
        // {
        //     if (Status != FsUnitMoverStatus.Running)
        //         return FsUnitMoveStep.Zero;

        //     if (InitState == 0)
        //     {
        //         InitState = 1; //初始化
        //         DelayTimer = Delay;
        //         OnMoveStart(battle,owner);
        //         // 一些历史遗留问题，尽量不要在FsUnitAI 之外的地方修改动画
        //         if(OverrideAnimation && string.IsNullOrEmpty(EnterAnim)==false)
        //             owner.PlayAnimation(EnterAnim,AnimSpeed);
        //     } 

        //     //配有延迟时间则要等待延迟后才有移动
        //     if (Delay > 0)
        //     {
        //         DelayTimer -= battle.GetFrameDeltaTime();
        //         if (DelayTimer > 0)
        //             return FsUnitMoveStep.Zero;
        //     }

        //     MoverTimer += battle.GetFrameDeltaTime();
        //     var goal = CalGoalPosition();
        //     var dir = goal - owner.Position;
        //     dir.y = 0;
        //     if (Speed < 0 && MinTime > 0)
        //     {
        //         //小于0代表要用时间计算 起始位置很靠近的话可能速度就是会很低 需要有一个最小速度
        //         Speed = dir.magnitude / MinTime;
        //         if (Speed < MinSpeed)
        //             Speed = MinSpeed;
        //     }
        //     var speed = Speed;
        //     var stepDis = speed * battle.GetFrameDeltaTime();
        //     var remainDis = DistanceUtils.DistanceBetween2D(owner.Position, goal);
        //     var isDone = false;
        //     if (remainDis - stepDis <= ReachDistance)
        //     {
        //         stepDis = remainDis - ReachDistance;
        //         isDone = true;
        //     }
        //     var step = dir.normalized * stepDis;
        //     //var isDone = remainDis <= ReachDistance + 0.001f;
        //     //没到最小时间 即使抵达也不会结束
        //     if (MinTime > 0 && MoverTimer < MinTime)
        //         isDone = false;
        //     //到了最大时间 即使没抵达也会结束
        //     if (MaxTime > 0 && MoverTimer >= MaxTime)
        //         isDone = true;
                
        //     OnMoveUpdate(battle,owner);


        //     if (isDone)
        //     {
        //         Status = FsUnitMoverStatus.End;
        //         // 一些历史遗留问题，尽量不要在FsUnitAI 之外的地方修改动画
        //         if( OverrideAnimation && string.IsNullOrEmpty(ExitAnim)==false)
        //             owner.PlayAnimation(ExitAnim,AnimSpeed);
        //         OnMoveEnd(battle,owner);
        //     }
        //     return new FsUnitMoveStep() {Step = step, Type = MoveStepType.ExtraMove};
        // }

        public void Cancel()
        {
            Status = FsUnitMoverStatus.End;
        }
    }
}
