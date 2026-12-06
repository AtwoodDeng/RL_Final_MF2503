using System;
using UnityEngine;

namespace FrameSyncBattle
{
    public delegate void OnMissileCallBackEvent(FsBattleLogic battle,FsMissileLogic missile,bool valid);
    
    /// <summary>
    /// 弹道对象 实现跟踪目标打击
    /// </summary>
    public class FsMissileLogic : FsEntityLogic
    {
        public override void Init(FsBattleLogic battle, BattleUnitTeam team, FsEntityType entityType, object initData)
        {
            base.Init(battle, team, entityType, initData);
            DeadRemoveTime = 3f;
        }

        protected override void LogicStart(FsBattleLogic battle, FsCmd cmd)
        {
            base.LogicStart(battle, cmd);
            PlayAnimation(AnimationConstant.Birth);
        }

        protected override void LogicUpdate(FsBattleLogic battle, FsCmd cmd)
        {
            base.LogicUpdate(battle, cmd);
            this.MissileFrame(battle, battle.GetFrameDeltaTime(cmd));
        }

        public FsUnitLogic Source;//来源 可能为空
        
        public FsUnitLogic Target;//目标 可能为空

        public Vector3 StartPosition;//起点

        public Vector3 TargetPosition;//目标位置

        public bool LockTarget;//是否锁定
        
        public float LockAngle;//超过锁定角度会导致锁定无效

        public float LockAngularSpeed;//转向速度

        public float UnLockKeepTime;//锁定失败后剩余时间
        
        public float Speed;//飞行速度

        public float Arc;//高度比率决定曲线
        
        public float SideSpin;//侧旋角度
        
        //runtime var
        public float ArcHeight { get; private set; }
        public Vector3 MissileBasePosition { get; private set; }
        public Vector3 MissileResultPosition { get; private set; }
        public Vector3 MissileDirection { get; private set; }
        public float ReachTime { get; private set; }
        public float CurveReachTime { get; private set; }
        public float Timer { get; private set; }
        public bool Finished { get; private set; }
        public OnMissileCallBackEvent FlyEndCallBack { get; private set; }
        public object BindData { get; private set; }

        /// <summary>
        /// 施放来源链快照（非池化，随导弹存活）：命中回调创建伤害时上溯识别触发技能（同技能不触发）。
        /// </summary>
        public FsLinkableInfo parentSnapshot;
        public EquipmentSetActionContext EquipmentAction;
        
        public FsMissileLogic SetBase(float speed,float arc, float sideSpin)
        {
            this.Speed = speed;
            this.Arc = arc;
            this.SideSpin = sideSpin;
            return this;
        }

        /**是否为瞬间移动*/
        public bool IsInstantMove()
        {
            return Speed <= 0;
        }

        public FsMissileLogic Fire(FsUnitLogic source,object bindData,OnMissileCallBackEvent callback)
        {
            Source = source;
            return Fire(bindData,callback);
        }

        public FsMissileLogic Fire(object bindData, OnMissileCallBackEvent callback)
        {
            BindData = bindData;
            EquipmentAction = (bindData as P10Skill)?.EquipmentAction;
            Timer = 0;
            Finished = false;
            MissileBasePosition = StartPosition;
            MissileResultPosition = MissileBasePosition;
            FlyEndCallBack = callback;

            float distance = DistanceUtils.DistanceBetween(StartPosition, TargetPosition);
            string skillInfo = bindData is P10Skill skill ? $"skill={skill.SkillParamData?.Key}" : $"bindData={bindData?.GetType().Name}";
            // 保持rotation的xyz始终为0
            // this.SetPosition(MissileBasePosition).SetEuler(Quaternion.LookRotation(MissileDirection).eulerAngles);
            this.SetPosition(MissileBasePosition).SetEuler(Vector3.zero);
            // if (IsInstantMove())
            // {
            //     this.SetPosition(TargetPosition);
            //     FlyEnd(RefBattle, true);
            // }
            return this;
        }

        /// <summary>
        /// 设置锁定相关数据
        /// 注意锁定相关的判定 都是无曲线偏移的情况下计算的
        /// </summary>
        /// <param name="lockAngle">锁定失效角度</param>
        /// <param name="lockAngleSpeed">锁定调整角速度每秒</param>
        /// <param name="keepTime">锁定失效后投射物持续时间</param>
        /// <returns></returns>
        public FsMissileLogic SetLockAngle(float lockAngle,float lockAngleSpeed,float keepTime)
        {
            this.LockAngle = lockAngle;
            this.LockAngularSpeed = lockAngleSpeed;
            this.UnLockKeepTime = keepTime;
            return this;
        }
        public FsMissileLogic AimTarget(Vector3 start,FsUnitLogic target,bool lockTarget)
        {
            AimTarget(start,target.GetBeHitPosition());
            Target = target;
            LockTarget = lockTarget;
            return this;
        }
        public FsMissileLogic AimTarget(Vector3 start,Vector3 target)
        {
            StartPosition = start;
            TargetPosition = target;
            float distance = DistanceUtils.DistanceBetween(StartPosition, TargetPosition);
            ReachTime = CalReachTime(distance);
            CurveReachTime = ReachTime;
            MissileDirection = (TargetPosition - StartPosition).normalized;
            ArcHeight = distance * Arc;
            return this;
        }
        
        private float CalReachTime(float distance)
        {
            if (Speed <= 0)
            {
                return 0;
            }
            else
            {
                return distance / Speed;
            }
        }
        
        public void FlyEnd(FsBattleLogic battle,bool valid)
        {
            if (Finished) return;
            //battle.RemoveEntity(this);
            SetDead(battle,battle.GetCurrentCmd());//use delay time to remove
            if (FlyEndCallBack != null)
                FlyEndCallBack.Invoke(battle,this,valid);
            Finished = true;
        }

        private bool IsLockValid(FsUnitLogic target)
        {
            bool targetValid = IsTargetValid(target);
            if (LockAngle > 0)
            {
                //无曲线Offset的情况下的角度
                var dir = target.GetBeHitPosition() - MissileBasePosition;
                if (Vector3.Angle(MissileDirection, dir) > LockAngle)
                {
                    return false;
                }
            }
            return targetValid;
        }
        
        private bool IsTargetValid(FsUnitLogic target)
        {
            return target.IsRemoved == false;
        }



        #if UNITY_EDITOR
        public override string DebugGUIMsg(FsBattleLogic battle)
        {
            var targetName = Target?.Id ;
            var distance = DistanceUtils.DistanceBetween(MissileBasePosition, TargetPosition);
            var view = ((FsBattleGame)RefBattle).GetViewByLogic(this);
            var info = $"MissileLogic \n Target :{targetName} Lock:{LockTarget} Dis : {distance} Finished:{Finished} ";
            if ( view  != null)
                info += $"\n View:{view.GetCurrentAnimation()}";
            return info;
        }
        #endif
        
        private void MissileFrame(FsBattleLogic battle,float deltaTime)
        {
            if (Finished) return;
            if (IsInstantMove())
            {
                this.SetPosition(TargetPosition);
                FlyEnd(RefBattle, true);
                return;
            }

            //为了保证精准命中位置 要对step做限制
            var remainTime = ReachTime - Timer;
            if (deltaTime > ReachTime)
                deltaTime = remainTime;
            Timer += deltaTime;
            if (LockTarget)
            {
                TargetPosition = Target.GetBeHitPosition();
                if (IsLockValid(Target) == false)
                {
                    Target = null;//lost
                    LockTarget = false;//锁定失效
                    ReachTime = Timer + UnLockKeepTime;//倒计时结束
                }
                else
                {
                    var aimDir = (TargetPosition - MissileBasePosition).normalized;
                    if (LockAngularSpeed > 0)
                    {
                        aimDir = Vector3.RotateTowards(MissileDirection, aimDir, LockAngularSpeed * deltaTime, 0);
                    }
                    MissileDirection = aimDir;
                    //update reach time
                    float distance = DistanceUtils.DistanceBetween(StartPosition, TargetPosition);
                    CurveReachTime = CalReachTime(distance);
                    ReachTime = Timer + 1f; //LockTarget模式下 不会因为时间结束
                }
            }
            //Vector3 modelPosition;
            bool targetPointHit = false;
            Vector3 curveOffset = Vector3.zero;
            Vector3 baseOffset;
            if (ReachTime > 0)
            {
                var baseStep = Speed * deltaTime;
                float distance = DistanceUtils.DistanceBetween(MissileBasePosition, TargetPosition);
                if (baseStep >= distance)
                {
                    baseStep = distance;
                    targetPointHit = true;
                }
                baseOffset = MissileDirection * baseStep;
                
                //curve offset calculate
                bool stopArc = Timer >= CurveReachTime;
                if (stopArc == false && ArcHeight > 0)//--Arc Process
                {
                    float px = Mathf.Min(Timer / CurveReachTime,1f);
                    float height = ArcHeight * Mathf.Sin(px * 180f * Mathf.Deg2Rad);
                    curveOffset = Quaternion.LookRotation(MissileDirection,Vector3.up)*(Quaternion.Euler(0, 0, SideSpin) * (Vector3.up * height));
                }
            }
            else
            {
                baseOffset = TargetPosition - MissileBasePosition;
            }
            
            MissileBasePosition += baseOffset;//基础路径推进
            Vector3 nextGoal = MissileBasePosition + curveOffset;
            Vector3 nextStep = nextGoal - MissileResultPosition;
            MissileResultPosition = MissileResultPosition + nextStep;
            // 保持rotation的xyz始终为0
            // this.SetPosition(MissileResultPosition).SetEuler(Quaternion.LookRotation(nextStep).eulerAngles);
            this.SetPosition(MissileResultPosition);
            this.SetEuler(Quaternion.LookRotation(nextStep).eulerAngles);
            
            //时间到达 或者 移动到位
            if (ReachTime <= 0 || Timer >= ReachTime || targetPointHit)
            {
                FlyEnd(battle,true);
                return;
            }
            //目标体积内命中判定
            if (Target != null && Target.BeHitCheck(MissileResultPosition, 0))
            {
                FlyEnd(battle,true);
                return;
            }

            #if UNITY_EDITOR
            if ( FsBattleUnity.Instance.debugMissile )
            {
                // show temp and target 
                UnityEngine.Debug.DrawLine(MissileBasePosition, TargetPosition, Color.yellow);
                UnityEngine.Debug.DrawLine(MissileBasePosition, MissileBasePosition + baseOffset.normalized * 0.5f , Color.Lerp( Color.red, Color.yellow,0.5f));
            }
            #endif
        }
    }
}
