namespace FrameSyncBattle
{
    /// <summary>常驻、无表现的队伍技能持有者。只由实体帧循环驱动被动技能。</summary>
    public sealed class FsTeamHostLogic : FsUnitLogic
    {
        public override void SetDead(FsBattleLogic battle, FsCmd cmd) { }
    }
}
