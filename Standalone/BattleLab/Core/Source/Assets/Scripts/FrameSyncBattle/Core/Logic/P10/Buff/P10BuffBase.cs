namespace FrameSyncBattle
{

    public interface IP10BuffConfigParse
    {
        void P10BuffDataParse(string config);
    }

    public class P10BuffData : BuffData, IP10BuffConfigParse
    {
        // /**对象处理*/
        // public BuffCoverType BuffCoverType;

        // /**层数处理*/
        // public BuffCountCoverType CountCoverType;

        // /**剩余时间处理*/
        // public BuffTimeCoverType RemainTimeCoverType;


        public override void CopyFrom(BuffData other)
        {
            base.CopyFrom(other);

            // if (other is P10BuffData propertyOther)
            // {
            //     this.BuffCoverType = propertyOther.BuffCoverType;
            //     this.CountCoverType = propertyOther.CountCoverType;
            //     this.RemainTimeCoverType = propertyOther.RemainTimeCoverType;
            // }
        }


        public virtual void P10BuffDataParse(string config)
        {
        }
    }

    public class P10BuffBase : BuffBase
    {
        public P10BuffData Data { get; private set; }
        // public BuffCoverOperate CoverOperate { get; private set; }

        protected override void OnInitData(FsBattleLogic battle, BuffData data)
        {
            base.OnInitData(battle, data);
            this.Data = (P10BuffData) data;
            // CoverOperate = new BuffCoverOperate()
            // {
            //     BuffCoverType = Data.BuffCoverType,
            //     CountCoverType = Data.CountCoverType,
            //     RemainTimeCoverType = Data.RemainTimeCoverType,
            // };
        }

        // public override BuffCoverOperate CoverCheck(FsUnitLogic source, FsUnitLogic target, BuffData data,
        //     AddBuffRequest request)
        // {
        //     return CoverOperate;
        // }
    }

    
}