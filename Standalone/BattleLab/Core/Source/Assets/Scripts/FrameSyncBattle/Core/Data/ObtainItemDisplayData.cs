using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// 掉落/奖励展示数据：逻辑层产出，表现层消费（获得物品飘字/飞图标）。
    /// 原定义在 Unity/BattleUI/BattleCommonUI.cs（表现层），下沉到 Core 以消除逻辑层反向依赖。
    /// </summary>
    public struct ObtainItemDisplayData
    {
        public FsBattleItem itemData;
        public Vector3 startPosition;
        public bool isHidden;
    }
}