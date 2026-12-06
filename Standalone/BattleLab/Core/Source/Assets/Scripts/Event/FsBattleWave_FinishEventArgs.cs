using System;
using System.Collections.Generic;
using Game.Hotfix;
using UnityEngine;
using GameFramework.Event;


namespace Game.Hotfix
{

    /// <summary>
    /// Wave Finish Event 的事件
    /// </summary>

    public sealed class FsBattleWave_FinishEventArgs : GameEventArgs
    {

        /// <summary>
        /// Wave Finish Event 事件编号。
        /// </summary>
        public static readonly int EventId = typeof(FsBattleWave_FinishEventArgs).GetHashCode();

        public override int Id
        {
            get
            {
                return EventId;
            }
        }

        public FsBattleWave_FinishEventArgs( int returnCode )
        {
            this.returnCode = returnCode;
        }


        public int returnCode { get; private set;  }

        public override void Clear()
        {
            returnCode = 0;
        }
    }
}