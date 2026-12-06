using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// 属性修改特效实体（Logic 层）。
    /// 携带单个 FsUnitPropertyModify 数据，View 层的 FsPropertyBuffPlayer 在初始化时读取并自行设置图标。
    /// </summary>
    public class FsStatBuffFxEntityLogic : FsEntityLogic
    {
        /// <summary>单个属性修改</summary>
        public FsUnitPropertyModify Modifier { get; private set; }
        /// <summary>拥有者单位</summary>
        public FsUnitLogic OwnerUnit { get; private set; }
        /// <summary>特效 prefab 名</summary>
        public string FxName { get; private set; }
        /// <summary>特效缩放</summary>
        public float Scale { get; private set; }
        /// <summary>自动移除时间</summary>
        public float AutoRemoveTime { get; private set; }
        /// <summary>相对 owner 的位置偏移（View 层插值时叠加）</summary>
        public Vector3 Offset { get; private set; }
        /// <summary>技能图标名（可选；空时 FsPropertyBuffPlayer 回退按属性类型解析）</summary>
        public string IconName { get; private set; }
        /// <summary>属性Buff特效跟随英雄，场景滚动时保持世界位置</summary>
        public override bool KeepWorldPositionOnSceneRoll => true;

        public override void Init(FsBattleLogic battle, BattleUnitTeam team, FsEntityType entityType, object initData)
        {
            base.Init(battle, team, entityType, initData);
            DeadRemoveTime = 0.1f;

            if (initData is FsStatBuffFxInitData data)
            {
                Modifier = data.Modifier;
                OwnerUnit = data.OwnerUnit;
                FxName = data.FxName;
                Scale = data.Scale;
                AutoRemoveTime = data.AutoRemoveTime;
                Offset = data.Offset;
                IconName = data.IconName;
            }
        }

        protected override void LogicStart(FsBattleLogic battle, FsCmd cmd)
        {
            base.LogicStart(battle, cmd);

            if (AutoRemoveTime > 0)
            {
                SetLiveTime(AutoRemoveTime);
            }
        }

        #if UNITY_EDITOR
        public override string DebugGUIMsg(FsBattleLogic battle)
        {
            var msg = $"StatBuffFxEntityLogic \n id:{this.Id}";
            msg += $"\n Property: {Modifier.Property} Value: {Modifier.Value}";
            return $"{msg}\n DeadRemoveTime:{DeadRemoveTime}";
        }
        #endif
    }

    public struct FsStatBuffFxInitData
    {
        public FsUnitPropertyModify Modifier;
        public FsUnitLogic OwnerUnit;
        public string FxName;
        public float Scale;
        public float AutoRemoveTime;
        public Vector3 Offset;
        public string IconName;
    }
}
