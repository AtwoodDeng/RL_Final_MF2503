namespace FrameSyncBattle
{
    public class Buff_Stun : BuffBase
    {
        public const string CommonId = "stun";
        public const string TemplateId = "buff_stun";

        public static BuffData CommonData()
        {
            var data = new BuffData();
            data.FlagTags = BuffFlagTags.IsBad;
            data.Id = CommonId;
            data.TemplateKey = TemplateId;
            data.MaxLayerCount = 1;
            data.BuffIcon = "stun_icon";
            data.CoverCheckType = BuffCoverCheckType.Key;
            return data;
        }

        // public override BuffCoverOperate CoverCheck(FsUnitLogic source, FsUnitLogic target, BuffData data, AddBuffRequest request)
        // {
        //     return BuffCoverOperate.Old_CountC_TimeBigger;
        // }

        protected override void OnAttach(FsBattleLogic battle)
        {
            base.OnAttach(battle);
            // 眩晕使用独立状态，不再借用 缴械/禁足/沉默 组合（2026-12-01 控制状态解耦）
            Ownner.StateFlags.Attach(FsUnitStateFlag.Stun);
        }
        protected override void OnDeAttach(FsBattleLogic battle)
        {
            base.OnDeAttach(battle);
            Ownner.StateFlags.Detach(FsUnitStateFlag.Stun);
        }
    }
}