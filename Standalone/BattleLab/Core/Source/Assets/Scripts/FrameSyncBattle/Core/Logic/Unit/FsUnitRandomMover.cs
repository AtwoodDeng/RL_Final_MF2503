using System;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// 2D随机,在直线移动的基础上，增加一点随机偏移
    /// </summary>
    public class FsUnitRandomMover2D : FsUnitMover2D
    {
        protected float randomDistance;
        protected float randomFrequency;
        protected float seed;
        protected bool sustainedJitter = false;
        public FsUnitRandomMover2D SetRandom(float randDistance, float randFrequency,float seed)
        {
            this.randomDistance = randDistance;
            this.randomFrequency = randFrequency;
            this.seed = seed;
            return this;
        }

        /// <summary>
        /// 持续抖动模式：duration&lt;0（MoveStart 持续跑）时开启，
        /// 跳过 PlateauFunction 包络，让随机偏移幅度保持恒定，不再随时间衰减到 0。
        /// </summary>
        public FsUnitRandomMover2D SetSustained(bool sustained = true)
        {
            this.sustainedJitter = sustained;
            return this;
        }

        float QuinticSmoothStep(float t) {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            return t * t * t * (6f * t * t - 15f * t + 10f);
        }

        float PlateauFunction(float x) {
            // 假设 x ∈ [0, 1]
            float left = QuinticSmoothStep(x / 0.25f);          // 上升沿：0 → 0.25
            float right = QuinticSmoothStep((1f - x) / 0.25f);  // 下降沿：0.75 ← 1
            return left * right;
        }

        protected float SmoothStep( float t )
        {
            return 4.0f * t * ( 1.0f - t );
        }
        protected override FsUnitMoveStep OnMoveUpdate(FsBattleLogic battle, FsUnitLogic owner)
        {
            // Randomness
            var angle = MoverTimer * randomFrequency + seed * 891.3f;

            float noiseX = Mathf.PerlinNoise(angle, 123.4f) * 2f - 1f;
            float noiseY = Mathf.PerlinNoise(angle, 567.8f) * 2f - 1f;

            // 防御性保护：MinTime 必须 > 0，否则 PlateauFunction 会除以零产生 NaN
            float timeRef = MinTime > 0 ? MinTime : (MaxTime > 0 ? MaxTime : 1f);
            float envelope = sustainedJitter ? 1f : PlateauFunction(MoverTimer / timeRef);
            var randDis = envelope * randomDistance;
            Vector3 jitter = new Vector3(noiseX, noiseY, 0) * randDis;

            var goal = CalGoalPosition() + jitter ;
            var dir = goal - owner.Position;
            dir.z = 0;
            
            var speed = Speed;
            var stepDis = speed * battle.GetFrameDeltaTime();
            var remainDis = DistanceUtils.DistanceBetween2D(owner.Position, goal);
            
            if (remainDis - stepDis <= ReachDistance)
            {
                stepDis = Mathf.Max(0f, remainDis - ReachDistance);
            }

            var step = dir.normalized * stepDis;

            // Debug.Log($"Pos : {owner.Position} , Goal : {goal} , Jitter : {jitter} , Dir : {dir} , Step : {step} , stepDis : {stepDis}");
            // Debug.DrawLine(owner.Position, goal, Color.red);
            // Debug.DrawLine(owner.Position, owner.Position + step * 30f , Color.green);

            return new FsUnitMoveStep(){ Step = step , Type = MoveStepType.UnitMove};
        }

        
        public override string ToString()
        {
            string info = $"Type: RandMover2D , S {Status} , FM {FinishMode} , MT :{MoverTimer.ToString("00.0")} / {MaxTime.ToString("00.0")}";
            info += $"| RandD :{randomDistance.ToString("00.0")} , RandF :{randomFrequency.ToString("00.0")}";
            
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


    }

}