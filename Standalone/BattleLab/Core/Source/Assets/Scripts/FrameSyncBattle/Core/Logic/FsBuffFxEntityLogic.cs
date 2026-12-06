using UnityEngine;

namespace FrameSyncBattle
{
    public class FsBuffFxEntityLogic : FsEntityLogic
    {
        public BuffBase Buff { get; private set; }
        public FsUnitLogic OwnerUnit { get; private set; }
        public string BodyFxName { get; private set; }
        public int LayerCount => Buff?.Count ?? 0;
        /// <summary>Buff特效跟随英雄，场景滚动时保持世界位置</summary>
        public override bool KeepWorldPositionOnSceneRoll => true;

        public override void Init(FsBattleLogic battle, BattleUnitTeam team, FsEntityType entityType, object initData)
        {
            base.Init(battle, team, entityType, initData);
            DeadRemoveTime = 0.1f;

            if (initData is FsBuffFxInitData data)
            {
                Buff = data.Buff;
                OwnerUnit = data.OwnerUnit;
                BodyFxName = data.BodyFxName;
            }
        }

        #if UNITY_EDITOR
        public override string DebugGUIMsg(FsBattleLogic battle)
        {
            var msg = $"BuffFxEntityLogic \n id:{this.Id}";
            msg += $"\n BuffId: {Buff?.Id} Layer: {LayerCount}";
            return $"{msg}\n DeadRemoveTime:{DeadRemoveTime}";
        }
        #endif
    }

    public struct FsBuffFxInitData
    {
        public BuffBase Buff;
        public FsUnitLogic OwnerUnit;
        public string BodyFxName;
    }
}