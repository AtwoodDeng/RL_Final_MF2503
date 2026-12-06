namespace FrameSyncBattle
{
    public class P10Buff_Taunt : P10BuffBase
    {
        public const string TemplateId = "tmpl_taunt";

        protected override void OnAttach(FsBattleLogic battle)
        {
            base.OnAttach(battle);
            Ownner.StateFlags.Attach(FsUnitStateFlag.Taunt);
        }

        protected override void OnDeAttach(FsBattleLogic battle)
        {
            base.OnDeAttach(battle);
            Ownner.StateFlags.Detach(FsUnitStateFlag.Taunt);
        }
    }
}