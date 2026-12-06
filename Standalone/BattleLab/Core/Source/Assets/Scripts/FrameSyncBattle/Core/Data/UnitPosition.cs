using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// 单位的逻辑位置：将阵型位置与阵营组合为一个值类型。
    /// 用于对决组锚点和单位当前逻辑位置的统一表示。
    /// </summary>
    [System.Serializable]
    public readonly struct UnitLogicPosition : System.IEquatable<UnitLogicPosition>
    {
        public readonly BattlePositionID PositionID;
        public readonly BattleUnitTeam TeamID;

        public UnitLogicPosition(BattlePositionID positionID, BattleUnitTeam teamID)
        {
            PositionID = positionID;
            TeamID = teamID;
        }

        public bool Equals(UnitLogicPosition other) =>
            PositionID.Equals(other.PositionID) && TeamID == other.TeamID;

        public override bool Equals(object obj) =>
            obj is UnitLogicPosition other && Equals(other);

        public override int GetHashCode() =>
            PositionID.GetHashCode() ^ ((int)TeamID << 16);

        public static bool operator ==(UnitLogicPosition a, UnitLogicPosition b) => a.Equals(b);
        public static bool operator !=(UnitLogicPosition a, UnitLogicPosition b) => !a.Equals(b);

        public override string ToString() => $"({PositionID.Display}){TeamID}";

        public string Display => $"({PositionID.Display}){TeamID}";
    }
}
