namespace FrameSyncBattle
{
    public class KillRecoverMp : SkillBase
    {
        
        public override void OnInit(FsBattleLogic battle, SkillHandler handler, FsBattleSkillParameterData data)
        {
            base.OnInit(battle, handler, data);
        }

        public override void OnAdd(FsBattleLogic battle)
        {
            base.OnAdd(battle);
            battle.LogicEventHandler.GRegist<GE_AnyUnitBeKilled>(OnAnyUnitBeKilled);
        }

        private void OnAnyUnitBeKilled(GE_AnyUnitBeKilled evt)
        {
            var battle = evt.Battle;
            var damageInfo = evt.DamageInfo;
            if (damageInfo.Source == this.Owner)
            {
                // this.Owner.ReceiveMp(FsMpUseInfo.Create(MpUseType.RecoverFromKill, damageInfo.Skill, 20, damageInfo.Source, damageInfo.Source));
                // if (damageInfo.HasTags(FsDamageInfoTag.IsSkillAttack))
                // {
                //     this.Owner.ReceiveMp(FsMpUseInfo.Create(MpUseType.RecoverFromKill, damageInfo.Skill, 20, damageInfo.Source, damageInfo.Source));
                // }
                // else if (damageInfo.HasTags(FsDamageInfoTag.NormalAttack))
                // {
                //     this.Owner.ReceiveMp(FsMpUseInfo.Create(MpUseType.RecoverFromKill, damageInfo.Skill, 20, damageInfo.Source, damageInfo.Source));
                // }
            }
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            base.OnRemove(battle);
            battle.LogicEventHandler.GUnRegist<GE_AnyUnitBeKilled>(OnAnyUnitBeKilled);
        }
    }
}