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

    public sealed class FsBattleWave_BuffEventArgs : GameEventArgs
    {

        /// <summary>
        /// Buff Event 事件编号。
        /// </summary>
        public static readonly int EventId = typeof(FsBattleWave_BuffEventArgs).GetHashCode();

        public override int Id
        {
            get
            {
                return EventId;
            }
        }

#pragma warning disable CS0618 // 旧事件波次流程仍使用废弃类 WaveData_Events
        public FsBattleWave_BuffEventArgs(WaveData_Events eventData , List<BattleAttrItem> attrItems)
        {
            EventData = eventData;
            AttrItems = attrItems;
        }

        public WaveData_Events EventData { get; private set; }
#pragma warning restore CS0618
        public List<BattleAttrItem> AttrItems { get; private set; }

        public override void Clear()
        {
            EventData = null;
        }
    }
}