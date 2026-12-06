// using System;
// using UnityEngine;

// namespace FrameSyncBattle
// {
//     [Obsolete("请使用 P10Skill 来创建普通攻击技能")]
//     public class NormalAttackSkill : SkillBase
//     {
//         public class AttackSkillData : SkillData
//         {
//             /**动作时间*/
//             public float HitPostTime;
//             /**打击发起时间*/
//             public float HitTime;
//             /**伤害倍率*/
//             public float DamagePct;
//             /**攻击命中特效*/
//             public string HitFx;
//             /**攻击命中特效附加节点*/
//             public string HitFxAttach;
//             /**是否锁定目标*/
//             public bool LockTarget;
//             /**攻击弹道模型*/
//             public string AttackModel;
//             /**攻击弹道模型缩放*/
//             public float AttackModelScale = 1f;
//             /**攻击弹道速度*/
//             public float AttackFlySpeed;
//             /**攻击弹道曲率*/
//             public float AttackFlyArc;
//             /**攻击弹道侧旋角度*/
//             public float AttackFlySideSpin;
//             /**攻击弹道起始点(相对于角色坐标系)*/
//             public Vector3 AttackFireOffset;
//         }
        
//         public static AttackSkillData CreateIdolAttackData()
//         {
//             var data =  new AttackSkillData();
//             data.Id = "idol_attack";
//             data.Icon = "idol_attack_icon";
//             data.Desc = "idol_attack_desc";
//             data.Name = "idol_attack_name";
//             // data.CastRange = 10f;
//             data.CoolDown = 2f;
//             data.CostMp = 0;
//             data.SubType = SkillSubType.HeroAttackSkill;
//             // data.TargetType = SkillTargetType.Unit;
//             // data.AITargetRx = SelectTargetRx.Enemy;
//             // data.AITargetSort = SelectTargetSort.Near;

            
//             data.HitPostTime = 1.1f;
//             data.HitTime = 0.7f;
//             data.AttackFireOffset = Vector3.up;
//             data.AttackFlyArc = 0.1f;
//             data.AttackFlySideSpin = 0;
//             data.AttackFlySpeed = 10;
//             data.AttackModel = "fx_idol_music_missile";
//             data.AttackModelScale = 1f;
//             data.DamagePct = 1f;
//             data.LockTarget = true;
//             data.HitFx = null;
            
//             return data;
//         }

//         protected new AttackSkillData Data => (AttackSkillData) base.Data;
        
//         protected override void OnEnterFlowState(FsBattleLogic battle, SkillFlow preState)
//         {
//             base.OnEnterFlowState(battle, preState);
//             switch (State)
//             {
//                 case SkillFlow.None:
//                     break;
//                 case SkillFlow.StartCast:
//                     Owner.PlayAnimation(AnimationConstant.Attack);
//                     break;
//                 case SkillFlow.StartEffect:
//                     SetCastCool();
//                     var targetPoint = TargetPoint;

//                     var start = Owner.Position;
//                     var lockMissile = battle.AddEntity<FsMissileLogic>(this.Owner.TeamID,FsEntityType.Missile,start,Owner.Euler,new FsEntityInitData());
//                     lockMissile.SetModel(Data.AttackModel, Data.AttackModelScale);
//                     lockMissile.SetBase(Data.AttackFlySpeed, Data.AttackFlyArc, 0).AimTarget(start,targetPoint).Fire(Owner,null, MissileCallback);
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

//         private static void MissileCallback(FsBattleLogic battle, FsMissileLogic missileLogic, bool valid)
//         {
//             if (valid)
//             {
//                 //TODO 这里还得获取Skill的伤害信息配置
//                 FsDamageInfo damageInfo = FsDamageInfo.CreateSkillDamage(missileLogic.Source,missileLogic.Target,1f);
//                 battle.ProcessDamage(damageInfo,battle.GetCurrentCmd());
//             }
//         }

//         protected override SkillFlow OnFlowStateFrame(FsBattleLogic battle, FsCmd cmd)
//         {
//             switch (State)
//             {
//                 case SkillFlow.None:
//                     break;
//                 case SkillFlow.StartCast:
//                     if (StateTimer >= Data.HitTime)
//                     {
//                         ChangeFlowState(battle,SkillFlow.StartEffect);
//                     }
//                     break;
//                 case SkillFlow.StartEffect:
//                     ChangeFlowState(battle,SkillFlow.EndEffect);
//                     break;
//                 case SkillFlow.EndEffect:
//                     ChangeFlowState(battle,SkillFlow.EndCast);
//                     break;
//                 case SkillFlow.EndCast:
//                     if(StateTimer >= Data.HitPostTime)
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