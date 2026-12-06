
using System;

namespace FrameSyncBattle
{
    
    [Flags]
    public enum FsButton
    {
        W = 1<<0,
        S = 1<<1,
        A = 1<<2,
        D = 1<<3,
        Fire = 1<<4,
    }
    
    public class FsCmd
    {
        public int LogicFrameIndex;
        public FsButton Buttons = 0;
        public float FireYaw;
        public int BlockReturn;
        public float battlePlaySpeed;
        public float gameTime;

        public FsCmd()
        {
            LogicFrameIndex = 0;
            Buttons = 0;
            FireYaw = 0;
            BlockReturn = 0;
            battlePlaySpeed = 1.0f;
            gameTime = UnityEngine.Time.time;
        }

        public FsCmd( FsCmd other )
        {
            LogicFrameIndex = other.LogicFrameIndex;
            Buttons = other.Buttons;
            FireYaw = other.FireYaw;
            BlockReturn = other.BlockReturn;
            battlePlaySpeed = other.battlePlaySpeed;
            gameTime = other.gameTime;
        }
        
        public bool ButtonContains(FsButton button)
        {
            return (Buttons & button) > 0;
        }

        public bool IsEmpty()
        {
            return Buttons == 0;
        }
    }

}