namespace FrameSyncBattle
{
    // public class AttackBashSkill : SkillBase
    // {
    //     /*
    //      * 重击技能模板
    //      * TODO 要支持 暴击 重击 附加伤害 暴击倍率 附加buff/层数/时间 响应 攻击伤害/技能伤害
    //      */
        
    //     // public static SkillData TestData()
    //     // {
    //     //     var data =  new SkillData();
    //     //     data.Id = "attack_bash";
    //     //     data.Icon = "attack_bash_icon";
    //     //     data.Desc = "attack_bash_desc";
    //     //     data.Name = "attack_bash_name";
    //     //     // data.CastRange = 0f;
    //     //     data.CoolDown = 0f;
    //     //     data.CostMp = 0;
    //     //     data.SkillType = SkillType.Passive;
    //     //     // data.TargetType = SkillTargetType.None;
    //     //     // data.AITargetRx = SelectTargetRx.None;
    //     //     // data.AITargetSort = SelectTargetSort.None;
    //     //     return data;
    //     // }

    //     public override void OnInit(FsBattleLogic battle, SkillHandler handler, FsBattleSkillParameterData skillData)
    //     {
    //         base.OnInit(battle, handler, skillData);
    //     }

    //     public override void OnAdd(FsBattleLogic battle)
    //     {
    //         base.OnAdd(battle);
    //         battle.LogicEventHandler.GRegist<GE_AnyUnitCauseDamageBeforeStepI>(OnDamageCauseBefore);
    //     }

    //     private void OnDamageCauseBefore(GE_AnyUnitCauseDamageBeforeStepI evt)
    //     {
    //         var battle = evt.Battle;
    //         var damageInfo = evt.DamageInfo;
    //         if (damageInfo.Source == this.Owner && damageInfo.HasTags(FsDamageInfoTag.IsSkillAttack))
    //         {
    //             if (battle.RandomGen.Next(100) < 35)
    //             {
    //                 FsDebug.Log($"bash stun target {damageInfo.Target.Id}");
    //                 // damageInfo.Target.BuffHandler.AddBuff(battle,Owner,null,Buff_Stun.CommonId,1,1);
    //             }
    //         }
    //     }

    //     public override void OnRemove(FsBattleLogic battle)
    //     {
    //         base.OnRemove(battle);
    //         battle.LogicEventHandler.GUnRegist<GE_AnyUnitCauseDamageBeforeStepI>(OnDamageCauseBefore);
    //     }
    // }
}