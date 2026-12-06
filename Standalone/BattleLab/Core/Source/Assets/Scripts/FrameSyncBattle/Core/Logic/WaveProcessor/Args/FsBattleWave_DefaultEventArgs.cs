using System;
using System.Collections.Generic;
using Game.Hotfix;
using UnityEngine;
using GameFramework.Event;


namespace FrameSyncBattle
{

    /// <summary>
    /// Drop Event 的事件
    /// </summary>

    public sealed class FsBattleWave_DefaultEventArgs : GameEventArgs
    {

        /// <summary>
        /// Drop Event 事件编号。
        /// </summary>
        public static readonly int EventId = typeof(FsBattleWave_DefaultEventArgs).GetHashCode();

        public override int Id
        {
            get
            {
                return EventId;
            }
        }

        public FsBattleWave_DefaultEventArgs(IWaveData eventData)
        {
            EventData = eventData;
        }

        public IWaveData EventData { get; private set; }

        public override void Clear()
        {
            EventData = null;
        }
    }
}