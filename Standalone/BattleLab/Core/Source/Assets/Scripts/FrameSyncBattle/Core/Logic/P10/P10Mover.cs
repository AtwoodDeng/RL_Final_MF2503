using UnityEngine;

namespace FrameSyncBattle
{
    public class P10MoverData
    {
        public int Priority;
        public string EnterAnim;
        public bool IsEnterAnimLoop;
        public string ExitAnim;
        public bool IsExitAnimLoop;
        public float Delay;
        public float Speed;
        public float MinSpeed;
        public float MinTime;
        public float MaxTime;
        public float Reach;
        public bool IsBackMover; //back to skill cast point
        public bool IsCollider ; // 是否需要碰撞检测
    }
}