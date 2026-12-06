
using System.Collections.Generic;

namespace FrameSyncBattle
{

    // public class UnitTrigger : P10Trigger
    // {
    //     public FsUnitLogic Unit;


    //     public bool DoUnitFilterCheck(FsBattleLogic battle, FsUnitLogic source , FsUnitLogic target )
    //     {

    //         switch ( UnitFilter )
    //         {
    //             case TriggerUnitFilter.None:
    //                 return false;
    //             case TriggerUnitFilter.All:
    //                 return true;
    //             case TriggerUnitFilter.SelfAsSource:
    //                 return Unit == source;
    //             case TriggerUnitFilter.SelfAsTarget:
    //                 return Unit == target;
    //             case TriggerUnitFilter.EnermyAsSource:
    //                 return battle.EntityService.IsEnermy(Unit.TeamID, source.TeamID);
    //             case TriggerUnitFilter.FriendAsSource:
    //                 return battle.EntityService.IsFriend(Unit.TeamID, source.TeamID);
    //             case TriggerUnitFilter.EnermyAsTarget:
    //                 return battle.EntityService.IsEnermy(Unit.TeamID, target.TeamID);
    //         }
    //         return false;
    //     }

        
    //     public bool DoSkillCheck( FsBattleLogic battle , SkillBase skill )
    //     {
    //         switch(SkillFilter)
    //         {
    //             case TriggerSkillFilter.None:
    //                 return false;
    //             case TriggerSkillFilter.Always:
    //                 return true;
    //             case TriggerSkillFilter.IsAttackSkill:
    //                 return skill.Data.SubType == SkillSubType.HeroAttackSkill;
    //             case TriggerSkillFilter.IsFinalSkill:
    //                 return skill.Data.SubType == SkillSubType.HeroFinalSkill;
    //             case TriggerSkillFilter.IsAttackOrFinalSkill:
    //                 return skill.Data.SubType == SkillSubType.HeroAttackSkill || skill.Data.SubType == SkillSubType.HeroFinalSkill;
    //             case TriggerSkillFilter.IsPassiveSkill:
    //                 return skill.Data.SubType == SkillSubType.HeroPassiveSkill;
    //             default:
    //                 return false;
    //         }
    //     }

    //     public bool DoUnitCheck( FsBattleLogic battle , FsUnitLogic unit )
    //     {
    //         switch( UnitCondition )
    //         {
    //             case TriggerUnitCondition.None:
    //                 return false;
    //             case TriggerUnitCondition.Always:
    //                 return true;
    //             case TriggerUnitCondition.HealthLess50:
    //                 return unit.HpPercent <= 0.5f;

    //             default:
    //                 return false;
    //         }
    //     }

    //     public bool DoDamageSpecialCheck( FsBattleLogic battle , FsDamageInfo damageInfo )
    //     {
    //         switch(TypeSpecialCondition)
    //         {
    //             case TriggerTypeSpecialCondition.None:
    //                 return false;
    //             case TriggerTypeSpecialCondition.Always:
    //                 return true;
    //             case TriggerTypeSpecialCondition.Damage_IsPhysics:
    //                 return damageInfo.DamageType == FsDamageType.Physics;
    //             case TriggerTypeSpecialCondition.Damage_IsMagic:
    //                 return damageInfo.DamageType == FsDamageType.Magic;
    //             case TriggerTypeSpecialCondition.Damage_IsHoly:
    //                 return damageInfo.DamageType == FsDamageType.Holy;
    //             default : 
    //                 return false;
    //         }
    //     }

    //     public bool DoBuffSpecialCheck( FsBattleLogic battle , FsBuffCastInfo buffCastInfo )
    //     {
    //         var buffData = battle.DataService.GetBuffData(buffCastInfo.FinalBuffKey);
    //         switch(TypeSpecialCondition)
    //         {
    //             case TriggerTypeSpecialCondition.None:
    //                 return false;
    //             case TriggerTypeSpecialCondition.Always:
    //                 return true;
    //             case TriggerTypeSpecialCondition.Buff_IsBadBuff:
    //                 return ( buffData.FlagTags & BuffFlagTags.IsBad ) > 0;
    //             case TriggerTypeSpecialCondition.Buff_IsGoodBuff:
    //                 return ( buffData.FlagTags & BuffFlagTags.IsGood ) > 0;
    //             default : 
    //                 return false;
    //         }
    //     }

    //     public bool DoUseMpSpecialCheck( FsBattleLogic battle , FsMpUseInfo mpInfo )
    //     {
    //         switch(TypeSpecialCondition)
    //         {
    //             case TriggerTypeSpecialCondition.None:
    //                 return false;
    //             case TriggerTypeSpecialCondition.Always:
    //                 return true;
    //             case TriggerTypeSpecialCondition.UseMP_IsRecoverSkill:
    //                 return mpInfo.Type == MpUseType.RecoverFromSkillResume;
    //             case TriggerTypeSpecialCondition.UseMP_IsUseSkill:
    //                 return mpInfo.Type == MpUseType.UseForSkillCost;
    //             case TriggerTypeSpecialCondition.UseMP_IsSkillExtraRecover:
    //                 return mpInfo.Type == MpUseType.RecoverFromKill;
    //             default : 
    //                 return false;
    //         }
    //     }


        
    //     override public TriggerResult CheckDamage(FsBattleLogic battle, FsDamageInfo dmgInfo)
    //     {
    //         var skillResult = DoSkillCheck(battle, dmgInfo.Skill);
    //         var unitFilterResult = DoUnitFilterCheck(battle, dmgInfo.Source , dmgInfo.Target );
    //         var unitCheckResult = DoUnitCheck(battle, dmgInfo.Target);
    //         var specialResult = DoDamageSpecialCheck(battle, dmgInfo);

    //         UnityEngine.Debug.Log($"[Trigger Damage]Check Damage Result {skillResult}  UnitFilterResult {unitFilterResult} UnitCheckResult {unitCheckResult} SpecialResult {specialResult} Target {dmgInfo.Target?.Id}");

    //         if ( unitFilterResult && skillResult && unitCheckResult && specialResult)
    //         {
    //             return base.CheckDamage(battle, dmgInfo);
    //         }

    //         return TriggerResult.GetAllFail(dmgInfo.DmgCnt);

    //     }

    //     override public TriggerResult CheckBuff(FsBattleLogic battle, FsDamageInfo dmgInfo, FsBuffCastInfo buffInfo)
    //     {
    //         var skillResult = DoSkillCheck(battle, dmgInfo.Skill);
    //         var unitFilterResult = DoUnitFilterCheck(battle, buffInfo.Source , buffInfo.Target );
    //         var unitCheckResult = DoUnitCheck(battle, dmgInfo.Target);
    //         var specialResult = DoBuffSpecialCheck(battle, buffInfo);

    //         UnityEngine.Debug.Log($"[Trigger Buff]Check Buff Result {skillResult}  UnitFilterResult {unitFilterResult} UnitCheckResult {unitCheckResult}  SpecialResult {specialResult}  Target {dmgInfo.Target?.Id}");

    //         if ( unitFilterResult && skillResult && unitCheckResult && specialResult)
    //         {
    //             return base.CheckBuff(battle, dmgInfo, buffInfo);
    //         }

    //         return TriggerResult.GetAllFail(buffInfo.BuffCnt);
    //     }

    //     public override TriggerResult CheckUseMp(FsBattleLogic battle, FsMpUseInfo mpInfo)
    //     {
    //         var unitFilterResult = DoUnitFilterCheck(battle, mpInfo.Source , mpInfo.Target );
    //         var skillResult = DoSkillCheck(battle, mpInfo.Skill);
    //         var unitCheckResult = DoUnitCheck(battle, mpInfo.Target);
    //         var specialResult = DoUseMpSpecialCheck(battle, mpInfo);

    //         UnityEngine.Debug.Log($"[Trigger UseMP]Check UseMp Result {skillResult}  UnitFilterResult {unitFilterResult} UnitCheckResult {unitCheckResult}  SpecialResult {specialResult} ");

    //         if ( unitFilterResult && skillResult && unitCheckResult)
    //         {
    //             return base.CheckUseMp(battle, mpInfo);
    //         }

    //         return TriggerResult.GetAllFail(1);
    //     }

    // }

}