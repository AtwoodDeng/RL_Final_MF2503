namespace FrameSyncBattle
{
    public class P10Buff_Stun : P10BuffBase
    {
        public const string TemplateId = "tmpl_stun";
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