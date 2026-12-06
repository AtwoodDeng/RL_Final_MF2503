using System;
using System.Collections.Generic;
using UnityEngine;

namespace FrameSyncBattle
{
    
    public class BState_Idle_V2 : FsUnitAIStateBase
    {
        public override void Enter(FsUnitAI content)
        {
            content.Me.SetAnimationSpeedMultiplyer(1.0f);
            // 复活登场保护窗：Birth 演出期间抑制 Idle 循环请求。
            // V2 是实际在用的 AI（FsUnitAI_V2 注册的是 BState_*_V2，旧版 BState_* 已不在用），
            // 这里必须和旧版一样拦截：复活发生在 Fight_WinWaitAllUnit.ProcessFrame 内，
            // 紧接着同一逻辑帧 WinWait.OnLeave 的 FinishFight → SState_Idle → BState_Idle_V2.Enter
            // 会立刻把 SetRelive 刚写入的 Birth 请求覆盖成 Idle，视图层收到非 Birth 动画后
            // 会 ResetDeath + KillSpawnedBirthFx，导致复活既无登场淡入也无出生特效。
            if (content.Me.WaitingForReliveBirth)
            {
                content.CurrentStateJustEnteredFromReliveHold = true;
                return;
            }
            content.Me.PlayLoopAnimation(AnimationConstant.Idle);
        }
        public override void Update(FsUnitAI content, float deltaTime)
        {
            // 保护窗到期的那一帧由这里接管补播 Idle（Enter 已被保护窗跳过，不会重入）
            if (content.Me.WaitingForReliveBirth == false && content.CurrentStateJustEnteredFromReliveHold)
            {
                content.CurrentStateJustEnteredFromReliveHold = false;
                content.Me.PlayLoopAnimation(AnimationConstant.Idle);
            }
            var buffHandler = content.GetBuffHandler();
            if (buffHandler != null)
            {
                buffHandler.OnFocusedEntityFrame(content.Battle,content.Me,deltaTime,content.Battle.GetCurrentCmd());
            }

        }
        public override void Exit(FsUnitAI content)
        {

        }
    }

    public class BState_Move_V2 : FsUnitAIStateBase
    {
        public override void Enter(FsUnitAI content)
        {
            content.Me.SetAnimationSpeedMultiplyer(1.0f);
            // 复活登场保护窗：Birth 期间不请求 Move，避免顶掉登场演出
            if (content.Me.WaitingForReliveBirth) return;
            content.Me.PlayLoopAnimation(AnimationConstant.Move);
        }
        public override void Update(FsUnitAI content, float deltaTime)
        {
            var buffHandler = content.GetBuffHandler();
            if (buffHandler != null)
            {
                buffHandler.OnFocusedEntityFrame(content.Battle,content.Me,deltaTime,content.Battle.GetCurrentCmd());
            }

            var moveHandler = content.GetMoveHandler();
            if ( moveHandler != null )
            {
                moveHandler.OnFocusedEntityFrame(content.Battle,content.Me,deltaTime,content.Battle.GetCurrentCmd());
                if ( moveHandler.IsMoving(content.Battle,content.Me) == false )
                {
                    content.RequestChangeBase(AIBaseState.Idle);
                }
            }else{
                content.RequestChangeBase(AIBaseState.Idle);
            }


        }
        public override void Exit(FsUnitAI content)
        {
            var moveHandler = content.GetMoveHandler();
            if (moveHandler != null && moveHandler.IsMoving(content.Battle,content.Me) == true )
            {
                Debug.LogWarning($"Move Handler is moving, not natural exit, unit:{content.Me}");
                // FsDebug.LogError("Move Handler is moving, not natural exit");
            }
            moveHandler.CleanMover();
        }
    }

    public class BState_Skill_V2 : FsUnitAIStateBase
    {
        public override void Enter(FsUnitAI content)
        {
            var isAttackSkill = content.SkillHandler.CastingSkill?.IsAttackSkill == true;
            var factor = isAttackSkill ? content.Me.GetAttackSpeedFactor() : 1.0f;
            content.Me.SetAnimationSpeedMultiplyer(factor);;
        }
        public override void Update(FsUnitAI content, float deltaTime)
        {
            var skillHandler = content.GetSkillHandler();
            if ( skillHandler != null )
            {
                skillHandler.OnFocusedEntityFrame(content.Battle,content.Me,deltaTime,content.Battle.GetCurrentCmd());
            }
            // move Handler 会托管给 Skill Handler
            var moveHandler = content.GetMoveHandler();
            if (moveHandler != null)
            {
                moveHandler.OnFocusedEntityFrame(content.Battle,content.Me,deltaTime,content.Battle.GetCurrentCmd());
            }
            var buffHandler = content.GetBuffHandler();
            if (buffHandler != null)
            {
                buffHandler.OnFocusedEntityFrame(content.Battle,content.Me,deltaTime,content.Battle.GetCurrentCmd());
            }


        }
        public override void Exit(FsUnitAI content)
        {
            var skillHandler = content.GetSkillHandler();
            if ( skillHandler != null )
            {
                if ( skillHandler.GetCastingSkill() != null && skillHandler.GetCastingSkill().IsCasting() )
                {
                    Debug.LogWarning($"Skill Handler is casting, not natural exit, unit:{content.Me}");
                    // FsDebug.LogError("Move Handler is moving, not natural exit");
                    skillHandler.CleanCastingSkill(content.Battle);
                }
                // else
                // {
                //     // 触发下一个施法
                //     skillHandler.CleanAndCastNextSkill(content.Battle);
                // }
            }

        }
    }



    public class BState_Death_V2 : FsUnitAIStateBase
    {
        public override void Enter(FsUnitAI content)
        {
            content.Me.SetAnimationSpeedMultiplyer(1.0f);
            content.Me.PlayAnimation(AnimationConstant.Death);
        }
        public override void Update(FsUnitAI content, float deltaTime)
        {
            
        }
        public override void Exit(FsUnitAI content)
        {
            
        }
    }


    public class BState_Hurt_V2 : FsUnitAIStateBase
    {
        public override void Enter(FsUnitAI content)
        {
            // // 判断是否是友军攻击友军
            // var lastDamageSource = content.Me.GetCustomData("LastDamageSource") as FsUnitLogic;
            // bool isFriendlyFire = false;
            
            // if (lastDamageSource != null && !lastDamageSource.IsDead && !lastDamageSource.IsRemoved)
            // {
            //     // 判断伤害来源和目标是否是友军关系
            //     isFriendlyFire = content.Battle.EntityService.IsFriend(lastDamageSource, content.Me);
            // }
            
            // // 如果是友军攻击友军，播放 idle2 动画，否则播放 underhit 动画
            // if (isFriendlyFire)
            // {
            //     content.Me.PlayLoopAnimation(AnimationConstant.Idle);
            // }
            // else
            // {
            //     content.Me.PlayAnimation(AnimationConstant.UnderHit);
            // }
            
            content.Me.SetAnimationSpeedMultiplyer(1.0f);
            // 复活登场保护窗：Birth 期间不请求受击动画，避免顶掉登场演出
            if (content.Me.WaitingForReliveBirth) return;
            content.Me.PlayAnimation(AnimationConstant.UnderHit);
        }
        public override void Update(FsUnitAI content, float deltaTime)
        {
            var buffHandler = content.GetBuffHandler();
            if (buffHandler != null)
            {
                buffHandler.OnFocusedEntityFrame(content.Battle,content.Me,deltaTime,content.Battle.GetCurrentCmd());
            }

            var skillHandler = content.GetSkillHandler();
            if ( skillHandler != null )
            {
                skillHandler.ProcessBaseCD(content.Battle, content.Me, deltaTime, content.Battle.GetCurrentCmd());
                if ( skillHandler.IsBaseCDFinished () ) // 防止角色呆住
                {
                    content.RequestChangeBase(AIBaseState.Idle);
                }
            }
        }
        public override void Exit(FsUnitAI content)
        {
            // 清除存储的伤害来源信息
            content.Me.SetCustomData("LastDamageSource", null);
        }
    }

    

    public class BState_CoolDownIdle_V2 : FsUnitAIStateBase
    {
        public override void Enter(FsUnitAI content)
        {
            content.Me.SetAnimationSpeedMultiplyer(1.0f);
            // 复活登场保护窗：Birth 期间不请求 Idle，避免顶掉登场演出
            if (content.Me.WaitingForReliveBirth) return;
            content.Me.PlayLoopAnimation(AnimationConstant.Idle);
        }
        public override void Update(FsUnitAI content, float deltaTime)
        {
            var buffHandler = content.GetBuffHandler();
            if (buffHandler != null)
            {
                buffHandler.OnFocusedEntityFrame(content.Battle,content.Me,deltaTime,content.Battle.GetCurrentCmd());
            }
            
            var skillHandler = content.GetSkillHandler();
            if ( skillHandler != null )
            {
                skillHandler.ProcessBaseCD(content.Battle, content.Me, deltaTime, content.Battle.GetCurrentCmd());
            }
        }
        public override void Exit(FsUnitAI content)
        {
            
        }
    }

     public class BState_CoolDownFinish_V2 : FsUnitAIStateBase
    {
        public override void Enter(FsUnitAI content)
        {
            content.Me.SetAnimationSpeedMultiplyer(1.0f);
            // 复活登场保护窗：Birth 期间不请求 Idle，避免顶掉登场演出
            if (content.Me.WaitingForReliveBirth) return;
            content.Me.PlayLoopAnimation(AnimationConstant.Idle);
        }
        public override void Update(FsUnitAI content, float deltaTime)
        {
        }
        public override void Exit(FsUnitAI content)
        {
        }
    }

    public class BState_Hold_V2 : FsUnitAIStateBase
    {
        public override void Enter(FsUnitAI content)
        {
            content.Me.SetAnimationSpeedMultiplyer(1.0f);
            // 复活登场保护窗：Birth 期间不请求 Idle，避免顶掉登场演出
            if (content.Me.WaitingForReliveBirth) return;
            content.Me.PlayLoopAnimation(AnimationConstant.Idle);
        }
        public override void Update(FsUnitAI content, float deltaTime)
        {
        }
        public override void Exit(FsUnitAI content)
        {
        }

    }

    
    public class BState_Hold_Hurt_V2 : FsUnitAIStateBase
    {
        public override void Enter(FsUnitAI content)
        {
            // 判断是否是友军攻击友军
            // var lastDamageSource = content.Me.GetCustomData("LastDamageSource") as FsUnitLogic;
            // bool isFriendlyFire = false;
            
            // if (lastDamageSource != null && !lastDamageSource.IsDead && !lastDamageSource.IsRemoved)
            // {
            //     // 判断伤害来源和目标是否是友军关系
            //     isFriendlyFire = content.Battle.EntityService.IsFriend(lastDamageSource, content.Me);
            // }
            
            // // 如果是友军攻击友军，播放 idle2 动画，否则播放 underhit 动画
            // if (isFriendlyFire)
            // {
            //     content.Me.PlayLoopAnimation(AnimationConstant.Idle);
            // }
            // else
            // {
            //     content.Me.PlayAnimation(AnimationConstant.UnderHit);
            // }
            content.Me.SetAnimationSpeedMultiplyer(1.0f);
            // 复活登场保护窗：Birth 期间不请求受击动画，避免顶掉登场演出
            if (content.Me.WaitingForReliveBirth) return;
            content.Me.PlayAnimation(AnimationConstant.UnderHit);
        }
        public override void Update(FsUnitAI content, float deltaTime)
        {
        }
        public override void Exit(FsUnitAI content)
        {
        }

    }
    

}