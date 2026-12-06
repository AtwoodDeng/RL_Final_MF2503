using System.Collections.Generic;
using System.Diagnostics;

namespace FrameSyncBattle
{
    
    // public class FsAutoBattleAI
    // {
    //     protected FsUnitLogic Me { get; private set; }
    //     private bool TargetFilter(FsBattleLogic battle, FsUnitLogic target)
    //     {
    //         return battle.EntityService.IsEntityValidTobeTargeted(Me,target) && battle.EntityService.IsEnemy(Me,target);
    //     }
        
    //     public bool PauseState { get; set; }
        
    //     private static SkillCastOrder TryAICastSkill(FsBattleLogic battleLogic,FsUnitLogic source)
    //     {
    //         if (source.SkillHandler == null) return null;
    //         if (source.TargetSelectAI == null) return null;

    //         var orderList = new List<SkillCastOrder>();
    //         foreach (var skillBase in source.SkillHandler.GetSkills())
    //         {
    //             var order = source.TargetSelectAI.TryCastSkill(battleLogic, source, skillBase);
    //             if (order != null)
    //             {
    //                 orderList.Add(order);
    //             }
    //         }

    //         if ( orderList.Count == 0) return null;
    //         if (orderList.Count > 1)
    //         {
    //             orderList.Sort((x, y) =>
    //             {
    //                 return source.SkillHandler.FindById(y.SkillId).CostMp.CompareTo(source.SkillHandler.FindById(x.SkillId).CostMp);
    //             });
    //         }
    //         return orderList[0];
    //     }

    //     public void ProcessUnitAI(FsBattleLogic battle, FsUnitLogic unit)
    //     {
    //         if (unit.IsDead || unit.IsRemoved) return;
    //         if (PauseState) return;
    //         this.Me = unit;
    //         //-----auto battle logic------
    //         var unitAi = Me.UnitAI;
    //         if (Me.UnitAI.CurrentMiddleState != AIMiddleState.Skill)
    //         {
    //             var skillCastOrder = TryAICastSkill(battle, Me);
    //             if (skillCastOrder != null)
    //             {
    //                 //释放技能
    //                 // unitAi.PM_SkillId = skillCastOrder.Id;
    //                 // unitAi.PM_TargetEntity = skillCastOrder.CastTarget;
    //                 // unitAi.PM_TargetPosition = skillCastOrder.CastPoint;

    //                 unitAi.SetupMidSkill(skillCastOrder.SkillId, skillCastOrder.CastTarget, skillCastOrder.CastPoint);
    //                 unitAi.RequestChangeMiddle(AIMiddleState.Skill);
    //             }
    //             else
    //             {
    //                 //可以攻击的情况下 按照AI找到目标
    //                 if (Me.CanAttack() && Me.NormalAttack.AttackReady(false))
    //                 {
    //                     var target = Me.TargetSelectAI.TryAttack(battle, Me);
    //                     if (target != null)
    //                     {
    //                         // unitAi.PM_TargetEntity = target;
    //                         unitAi.SetupMidTarget(target);
    //                         unitAi.RequestChangeMiddle(AIMiddleState.AttackEntity);
    //                     }
    //                 }
    //             }
    //         }
    //     }
    // }
}