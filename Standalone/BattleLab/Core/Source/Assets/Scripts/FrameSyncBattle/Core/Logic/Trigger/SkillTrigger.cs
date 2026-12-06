namespace FrameSyncBattle
{
    // public class SkillTrigger : UnitTrigger
    // {
    //     public SkillBase Skill;

    //     public override TriggerResult CheckFinishSkill(FsBattleLogic battle, FsCmd cmd, FsUnitLogic source, SkillBase skill)
    //     {
    //         if ( skill.Id.Equals(Skill.Id) )
    //             return TriggerResult.GetAllFail(1);

    //         if ( DoUnitFilterCheck(battle, source , null ) && DoSkillCheck(battle, skill))
    //         {
    //             return base.CheckFinishSkill(battle, cmd, source, skill);
    //         }
            
    //         return TriggerResult.GetAllFail(1);
    //     }

    //     public override void Deal(FsBattleLogic battle , FsCmd cmd , TriggerResult result )
    //     {
    //         base.Deal(battle, cmd, result);
            
    //         // TODO : Deal Skill Effect
    //         if ( Skill.Data.IsPassive )
    //         {
    //             for (int i = 0; i < result.result.Length; i++)
    //             {
    //                 if (result.result[i])
    //                 {
    //                     var order = Unit.TargetSelectAI.TryCastSkill(battle, Unit, Skill);
    //                     if ( order != null )
    //                     {
    //                         Skill.TryCast(battle, order);
    //                     }
    //                 }
    //             }
    //         }
    //     }

        


    // }
}