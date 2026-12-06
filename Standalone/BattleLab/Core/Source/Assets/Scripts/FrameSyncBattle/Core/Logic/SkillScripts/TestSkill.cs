// using System;
// using UnityEngine;

// namespace FrameSyncBattle
// {
//     [Obsolete("仅做测试用")]
//     public class TestSkill : SkillBase
//     {

//         public static SkillData TestData()
//         {
//             var data =  new SkillData();
//             data.Id = "test1";
//             data.Icon = "test1_icon";
//             data.Desc = "test1_desc";
//             data.Name = "test1_name";
//             // data.CastRange = 10f;
//             data.CoolDown = 15f;
//             data.CostMp = 1000;
//             data.SubType = SkillSubType.HeroFinalSkill;
//             // data.TargetType = SkillTargetType.Unit;
//             // data.AITargetRx = SelectTargetRx.Enemy;
//             // data.AITargetSort = SelectTargetSort.Near;
//             return data;
//         }

//         protected override void OnEnterFlowState(FsBattleLogic battle, SkillFlow preState)
//         {
//             base.OnEnterFlowState(battle, preState);
//             switch (State)
//             {
//                 case SkillFlow.None:
//                     break;
//                 case SkillFlow.StartCast:
//                     Owner.PlayAnimation(AnimationConstant.SkillAttack);
//                     break;
//                 case SkillFlow.StartEffect:
//                     ResetCastCoolDown();
//                     var target = TargetPoint;
//                     var start = Owner.Position;
//                     for (int i = 0; i < 5; i++)
//                     {
//                         var lockMissile = battle.AddEntity<FsMissileLogic>(this.Owner.TeamID,FsEntityType.Missile,start,Owner.Euler,new FsEntityInitData());
//                         lockMissile.SetModel("fx_idol_music_missile", 1f);
//                         lockMissile.SetBase((i+6), 0.5f, battle.RandomGen.Next(-90, 90)).AimTarget(start,target).Fire(Owner,null, MissileCallback);
//                     }
//                     break;
//                 case SkillFlow.Affecting:
//                     break;
//                 case SkillFlow.EndEffect:
//                     break;
//                 case SkillFlow.EndCast:
//                     break;
//                 case SkillFlow.Finish:
//                     break;
//                 default:
//                     throw new ArgumentOutOfRangeException();
//             }
//         }

//         private void MissileCallback(FsBattleLogic battle, FsMissileLogic missileLogic, bool valid )
//         {
//             if (valid)
//             {
//                 FsDamageInfo damageInfo = FsDamageInfo.CreateSkillDamage(missileLogic.Source,missileLogic.Target,1f);
//                 battle.ProcessDamage(damageInfo,battle.GetCurrentCmd());
//                 missileLogic.Target.BuffHandler.AddBuff(battle,missileLogic.Source,null,Buff_Stun.CommonId,1,1);
//                 battle.CreateFxEntity("test_fx",5,missileLogic.Position,Vector3.zero).Kill(1f);
//             }
//         }

//         protected override SkillFlow OnFlowStateFrame(FsBattleLogic battle, FsCmd cmd)
//         {
//             switch (State)
//             {
//                 case SkillFlow.None:
//                     break;
//                 case SkillFlow.StartCast:
//                     if (StateTimer >= 3.8f)
//                     {
//                         ChangeFlowState(battle,SkillFlow.StartEffect);
//                     }
//                     break;
//                 case SkillFlow.StartEffect:
//                     ChangeFlowState(battle,SkillFlow.EndEffect);
//                     break;
//                 case SkillFlow.Affecting:
//                     //非持续性技能 不会进入该状态
//                     break;
//                 case SkillFlow.EndEffect:
//                     ChangeFlowState(battle,SkillFlow.EndCast);
//                     break;
//                 case SkillFlow.EndCast:
//                     //施法后摇1s 测试
//                     if(StateTimer >= 1f)
//                         ChangeFlowState(battle,SkillFlow.Finish);
//                     break;
//                 case SkillFlow.Finish:
//                     break;
//                 default:
//                     throw new ArgumentOutOfRangeException();
//             }
            
//             return State;
//         }
//     }
// }