namespace FrameSyncBattle
{
    public struct AttachFxInitData
    {
        public int AttachUnitId;
        public string BoneName;
        public float OffsetX;
        public float OffsetY;
    }

    public class FsFxAttachToUnitLogic : FsFxEntityLogic
    {
        public new FsUnitLogic AttachUnit { get; private set; }
        public string BoneName { get; private set; }
        public float OffsetX { get; private set; }
        public float OffsetY { get; private set; }

        public override void Init(FsBattleLogic battle, BattleUnitTeam team, FsEntityType entityType, object initData)
        {
            base.Init(battle, team, entityType, initData);
            if (initData is AttachFxInitData data)
            {
                BoneName = data.BoneName;
                OffsetX = data.OffsetX;
                OffsetY = data.OffsetY;
                if (battle.EntityService.EntitiesMap.TryGetValue(data.AttachUnitId, out var entity)
                    && entity is FsUnitLogic unit)
                    AttachUnit = unit;
            }
        }
    }
}
