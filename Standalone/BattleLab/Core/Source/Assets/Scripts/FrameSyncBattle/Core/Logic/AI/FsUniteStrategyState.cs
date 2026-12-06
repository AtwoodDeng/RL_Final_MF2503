using Game.Hotfix;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FrameSyncBattle
{
    public class FsUnitFsm<T> : IFsm<T> where T : IFsmContent
    {
        protected T Context;
        public IFsmState<T> Current;
        public string CurrentStateName { get; private set; }
        public Dictionary<string, IFsmState<T>> StateMap = new();

        private float m_StateTimer;

        private Dictionary<string,object> StateData = new();

        public float GetStateTime()
        {
            return m_StateTimer;
        }
        public void AddState(string key,IFsmState<T> state)
        {
            if (StateMap.ContainsKey(key)) return;
            StateMap.Add(key,state as IFsmState<T>);
        }
        public IFsmState<T> GetState(string stateName)
        {
            if (StateMap.ContainsKey(stateName)) return StateMap[stateName];
            return null;
        }
        public void ChangeState(string stateName,bool sameChange = false)
        {
           
            var next = GetState(stateName);
            if (next == null) return;
            if (sameChange == false && next == Current) return;
            Current?.Exit(Context);
            Current = next;
            CurrentStateName = stateName;
            m_StateTimer = 0;
            Current.Enter(Context);
        }

        public void UpdateFsm(float deltaTime)
        {
            m_StateTimer += deltaTime;
            Current?.Update(Context,deltaTime);
        }

        public void SetStateData(string key,object value)
        {
            StateData[key] = value;
        }
        public object GetStateData(string key)
        {
            if (StateData.ContainsKey(key)) return StateData[key];
            return null;
        }

        public void Create( T context , string intState )
        {
            Context = context;
            ChangeState(intState);
        } 

    }



    public class StrategyFsm : FsUnitFsm<FsUnitStrategyAI>
    {
    }


    public abstract class FsStrategyStateBase: IFsmState<FsUnitStrategyAI>
    {
        public abstract void Enter(FsUnitStrategyAI content);

        public abstract void Update(FsUnitStrategyAI content, float deltaTime);

        public abstract void Exit(FsUnitStrategyAI content);

        /// <summary>
        /// 回合开始的护甲刷新（上限夹紧 → 乘衰减系数 → 再夹上限）。
        ///
        /// 【唯一调用点】SState_Skill_Cast.Enter —— 每个行动循环恰好进入一次。
        ///
        /// ⚠️ 锚点选择经过两轮实测修正，改动前务必读完本节。
        ///
        /// 判据：SkillHandler.ResetBaseCD() 全局**只有一个调用点**（SState_Skill_Cast.Enter，
        /// 本文件 :746），因此「基础 CD 被重置」与「Skill_Cast.Enter 执行」一一对应，
        /// 而后者就是「本回合行动开始」的唯一定义点时。故锚点定在 ResetBaseCD 之后，
        /// 护甲即本回合出手前的有效护甲。
        ///
        /// 【第一轮尝试：SState_TryCastSkill.Enter】❌ 失败。
        /// TryCastSkill 是**兜底状态**，同一回合内可被多次进入：追击失败、被沉默、被禁足、
        /// ChaseTarget 失效、单位展示恢复（UnitDisplayCut 回退）等都会 RequestChangeState 回它。
        /// 实测（battle_log_20260918_151910）在同一回合内被连续执行两次
        /// （帧 257 护甲 119→59、帧 259 护甲 59→29）。
        /// 当时用 SkillHandler.IsBaseCDFinished() 做幂等守卫也拦不住 —— 两次进入时基础 CD 都已归零。
        ///
        /// 【第二轮尝试：SState_Skill_CoolDown.Enter】❌ 仍然失败。
        /// 表面看它每循环只进一次，但 SState_UnitDisplayCut.Update 会
        /// RequestChangeState(content.UnitDisplayFallbackStateName)，
        /// 而该 fallback 的**默认值就是 Skill_CoolDown**（FsUnitStrategyAI.cs:128），
        /// 并在单位处于 CoolDown/Hurt 时被显式设置为 Skill_CoolDown（:304）：
        ///     Skill_CoolDown.Enter（衰减①）→ 展示打断 → UnitDisplayCut(fallback=Skill_CoolDown)
        ///       → 展示结束 → ChangeState(Skill_CoolDown) → Enter（衰减②）
        /// FsUnitFsm.ChangeState 的 sameChange 早退只比较**当前**状态，
        /// 此处 Current 是 UnitDisplayCut，切换合法 —— 于是同一回合又扣了两次。
        ///
        /// 说明：SState_Skill_Cast 不在 SkillPrepareStateNames / SkillStateNames 中，
        /// 不会被 IsSkillPrepare() 判定为「施法中」，因此展示打断不会把 fallback 指回来（:301）。
        /// 这也是本锚点安全的依据之一。
        ///
        /// 【战斗闸门】IsInFightAndNoWinner —— 战斗结束 / 软结束阶段不扣。
        /// 【展示豁免】展示窗口中的单位不扣，避免与展示流程的时序纠缠。
        /// 【作用对象】双方单位都生效（不区分阵营）。
        /// </summary>
        protected static void ApplyTurnStartArmorRefresh(FsUnitStrategyAI content)
        {
            var unit = content?.Me;
            if (unit == null) return;

            var battle = unit.RefBattle;
            if (battle == null) return;

            // 战斗结束 / 软结束阶段不扣
            if (!battle.IsInFightAndNoWinner) return;

            // 已阵亡 / 已移除的单位不扣
            if (unit.IsRemoved || unit.IsDead) return;

            // 单位展示暂停中的不扣（自身展示期间不该消耗回合资源）
            if (content.ShouldHoldForFinalShow()) return;

            // 无护甲：不做衰减（避免把 0 变 1，也避免无意义日志）
            if (unit.ArmorCurrent <= 0) return;

            battle.GlobalDynamicService?.ApplyTurnStartDecay(unit);
        }
    }

    /// <summary>
    /// 【初始/兜底状态】空闲状态：
    /// - 通常作为状态机的起始状态
    /// - 不执行任何主动行为，仅等待外部事件触发状态切换
    /// - 实际战斗中很少长期停留在此状态
    /// </summary>
    public class SState_Idle : FsStrategyStateBase
    {
        public override void Enter(FsUnitStrategyAI content)
        {
            content.DealUnitAI_StrategyChangeState(FsStrategyType.Idle);

        }
        public override void Update(FsUnitStrategyAI content, float deltaTime)
        {
            // 自愈兜底：战斗进行中停在 Idle = 错过了开场 MoveTransit / WaveFunctionalStart 事件。
            // 典型场景：调试工具/Scout 插战等【战斗中途插入的单位】，出生时战斗已开打，
            // 两个事件都已发过，正常流转路径永远不会再踢它，导致怪物站着不动且零报错。
            // 正常开局单位不受影响（战斗未进入 Fight 时条件不成立）；战斗结束后的 Idle 也不触发。
            var battle = content.Me.RefBattle;
            if (battle != null && battle.IsInFightAndNoWinner
                && !content.Me.IsDead
                && content.Me.SkillHandler != null)
            {
                content.RequestChangeState(FsUnitStrategyState.TryCastSkill);
            }
        }
        public override void Exit(FsUnitStrategyAI content)
        {

        }
    }

    
    /// <summary>
    /// 【挂起/终前状态】Hold 状态：
    /// - 用于单位处于非活跃但未死亡的特殊场景（如战斗结算阶段）
    /// - 行为与 Idle 类似，通知 UnitAI 切换为 Idle 动画策略
    /// - 常作为死亡前的过渡或异常流程兜底
    /// </summary>
    public class SState_Hold : FsStrategyStateBase
    {
        public override void Enter(FsUnitStrategyAI content)
        {
            content.DealUnitAI_StrategyChangeState(FsStrategyType.Idle);
        }
        public override void Update(FsUnitStrategyAI content, float deltaTime)
        {
            
        }
        public override void Exit(FsUnitStrategyAI content)
        {
            
        }
    }

    /// <summary>
    /// 【移动初始化状态】MoveTransitEnter（入场移动）：
    /// - 战斗开始时响应 GE_BattlePhaseMoveTransit 事件进入
    /// - 根据阵营创建对应移动器（Player用随机移动，Enemy用直线站立进入）
    /// - 启动移动并等待战斗阶段变更
    /// - 阶段结束时自动转入 TryCastSkill
    /// </summary>
    public class SState_MoveTransitEnter : FsStrategyStateBase
    {
        public override void Enter(FsUnitStrategyAI content)
        {
            var evt = content.GetFsmData("MoveTransEvent") as GE_BattlePhase_MoveTransit;
            if (evt == null)
            {
                FsDebug.LogError($"SState_MoveTransitEnter: Event is null");
                return;
            }

            var phase = evt.phase;

            if ( phase == FsBattleTransitionPhase.TransitionEnterStart )
            {
                var duration = evt.duration;

                var unit = content.Me;
                var id = unit.PositionID;
                var ap = unit.RefBattle.DataService.GetTeamIndexPoint(unit.TeamID, id);

                // TODO : 处理不同场景下的入场方式 , 考虑由 wave processor 来处理？
                if ( unit.TeamID == BattleUnitTeam.Player ) // Player Team
                {
                    var mover = new FsUnitRandomMover2D();
                    mover.SetBase(int.MaxValue, 0).SetAnim(AnimationConstant.Move, true , AnimationConstant.Idle , true );

                    mover.SetTarget(ap.Position, 0 , false).SetBySpeed(1.5f);
                    // 计算预估到达时间，确保 RandomMover 的 PlateauFunction 有合理的 MinTime
                    float dist = Vector3.Distance(unit.Position, ap.Position);
                    float estimatedTime = dist > 0.01f ? dist / 1.5f : 1f;
                    if ( duration > 0 )
                    {
                        mover.SetByTime(duration, duration, 0);
                    }else if ( duration < 0 )
                    {
                        mover.SetByTime(estimatedTime, 9999999f , 0);
                        mover.SetSustained(true);
                    }else
                    {
                        mover.SetByTime(estimatedTime, 0, 0);
                    }
                    var setting = content.Me.RefBattle.P10DataService.GetBattleSetting();
                    mover.SetRandom(setting.TransitionRandomMoveDistance, setting.TransitionRandomMoveFrequency, unit.Id);
                    content.Me.UnitAI.Strategy_SetToMove(mover);
                } else if ( unit.TeamID == BattleUnitTeam.Enermy )
                {
                    var mover = new FsUnitMover2D();
                    mover.SetBase(int.MaxValue, 0).SetAnim(AnimationConstant.Idle, true , AnimationConstant.Idle , true ).SetAnimOverride(true);
                    mover.SetTarget(ap.Position, 0 , false ).SetBySpeed(-1).SetByTime(duration, duration, 0);

                    content.Me.UnitAI.Strategy_SetToMove(mover);
                }else{  // default move
                    var mover = new FsUnitMover2D();
                    mover.SetBase(int.MaxValue, 0).SetAnim(AnimationConstant.Move, true , AnimationConstant.Idle , true ).SetAnimOverride(true);
                    mover.SetTarget(ap.Position, 0 , false ).SetBySpeed(-1).SetByTime(duration, duration, 0);

                    content.Me.UnitAI.Strategy_SetToMove(mover);
                }
            }
        }

        public override void Update(FsUnitStrategyAI content, float deltaTime)
        {
            // 不再检查 BattlePhase 退出跑步状态。
            // 单位保持 MoveTransitEnter 直到收到 TransitionEnterEnd 事件，
            // 这样 MoveStart/MoveStop 拆分后，移动可以跨越多个中间状态持续进行。
        }
        public override void Exit(FsUnitStrategyAI content)
        {
            // content.Me.UnitAI.StrategyChangeState(FsStrategyType.Idle);
        }
    }


    
    /// <summary>
    /// 【决策状态】尝试施放技能：
    /// - 优先检查终结技（HeroFinalSkill），若可放则进入 Skill_WaitFinalCast
    /// - 否则检查普通攻击技能（HeroAttackSkill），若可放则进入 Skill_Start
    /// - 若均不可放，则保持在此状态等待 CD 或条件满足
    /// </summary>
    public class SState_TryCastSkill : FsStrategyStateBase
    {
        int innerOffset;
        public override void Enter(FsUnitStrategyAI content)
        {
            content.DealUnitAI_StrategyChangeState(FsStrategyType.Idle);
            // 2026-12-05：展示暂停一律走真值判据（ShouldHoldForFinalShow）。
            // 其中已内建"当前大招持有者豁免"，所以队首不会再被展示窗压回 Hold 造成饿死闭环。
            if ( content.ShouldHoldForFinalShow() )
            {
                // fallback 明确为 TryCastSkill：恢复后继续施法尝试，而不是先进一轮基础 CD
                content.BeginDisplayHold(FsUnitStrategyState.TryCastSkill);
                content.RequestChangeState(FsUnitStrategyState.UnitDisplayCut);
            }else{
                ResetInnerOffset();
            }
        }

        public void ResetInnerOffset()
        {
            innerOffset = 3;
        }

        public override void Update(FsUnitStrategyAI content, float deltaTime)
        {

            if ( content.Me.RefBattle.IsInFightAndNoWinner )
            {
                innerOffset -= 1;
                if ( innerOffset <= 0 )
                {
                    // Try Final Cast First
                    var battle = content.Me.RefBattle;
                    var unit = content.Me;
                    bool canCast = unit.CanCast();
                    bool canAttack = unit.CanAttack();
                    bool isInWaitList = battle.IsUnitInFinalSkillWaittingList(unit);

                    // 如果正在排队等大招
                    if ( isInWaitList )
                    {
                        // Silence/Stun 检查：被沉默或眩晕时脱离大招队列
                        if (!canCast)
                        {
#if UNITY_EDITOR
                            FsBattleLogUnity.Log(battle, $"[Strategy] {unit.DisplayName} 被沉默或眩晕，脱离 FinalSkill 队列 → TryCastSkill", BattleLogType.BattlePhase);
#endif
                            battle.RemoveFinalSkillRequest(unit);
                            ResetInnerOffset();
                        }
                        else
                        {
                            // 大招展示期间禁止再次尝试施放，等待展示结束
                            if ( battle.IsUnitShowingFinalSkill(unit) )
                            {
                                ResetInnerOffset();
                                return;
                            }

                            var FinalSkillOrder = SkillHandler.TryAICastSkill(battle, unit, P10BattleSkillType.Final);
                            if (FinalSkillOrder != null)
                            {
                                content.SetFsmData("SkillOrder", FinalSkillOrder);
                                content.RequestChangeState(FsUnitStrategyState.Skill_WaitFinalCast);
                            } else {
                                // 大招不可放，脱离队列，重新等待
                                battle.RemoveFinalSkillRequest(unit);
                                ResetInnerOffset();
                            }
                        }

                    } else { // 如果不是在排队等大招

                        // Silence/Stun 优先检查 → 被沉默或眩晕时跳过 FinalSkill
                        SkillCastOrder FinalSkillOrder = null;
                        if (canCast)
                        {
                            FinalSkillOrder = SkillHandler.TryAICastSkill(battle, unit, P10BattleSkillType.Final);
                        }
#if UNITY_EDITOR
                        else
                        {
                            FsBattleLogUnity.Log(battle, $"[Strategy] {unit.DisplayName} 被沉默或眩晕，跳过 FinalSkill 尝试", BattleLogType.BattlePhase);
                        }
#endif

                        if (FinalSkillOrder != null)
                        {
                            content.SetFsmData("SkillOrder", FinalSkillOrder);

                            var order = content.GetFsmData("SkillOrder") as SkillCastOrder;
                            var evt = GameEvent.Create<GE_BattlePhaseUnitRequestFinalSkill>(battle.GetCurrentCmd());
                            evt.Unit = unit;
                            evt.Order = order;
                            evt.Skill = order.Skill;
                            evt.RaiseToBattle(battle);
                            evt.Recycle();

                            content.RequestChangeState(FsUnitStrategyState.Skill_WaitFinalCast);
                        }
                        else
                        {
                            // Disarm 检查 → 被缴械时跳过 AttackSkill
                            SkillCastOrder normalSkillOrder = null;
                            if (canAttack)
                            {
                                normalSkillOrder = SkillHandler.TryAICastSkill(battle, unit, P10BattleSkillType.Attack);
                            }
#if UNITY_EDITOR
                            else
                            {
                                FsBattleLogUnity.Log(battle, $"[Strategy] {unit.DisplayName} 被缴械(Disarm)，跳过 AttackSkill → TryCastSkill", BattleLogType.BattlePhase);
                            }
#endif

                            if (normalSkillOrder != null)
                            {
                                content.SetFsmData("SkillOrder", normalSkillOrder);
                                var chase = normalSkillOrder.ChaseTarget;
                                if (chase != null && chase.Result != ChaseInfo.ChaseResult.Pass
                                    && chase.Result != ChaseInfo.ChaseResult.NoChase
                                    && chase.NeedsChase)
                                {
                                    // Root 检查 → 被禁足时跳过追击
                                    if (unit.CanMove())
                                    {
                                        content.RequestChangeState(FsUnitStrategyState.Skill_ChaseObject);
                                    }
                                    else
                                    {
#if UNITY_EDITOR
                                        FsBattleLogUnity.Log(battle, $"[Strategy] {unit.DisplayName} 被禁足(Root)，跳过 ChaseObject → TryCastSkill", BattleLogType.BattlePhase);
#endif
                                        content.RequestChangeState(FsUnitStrategyState.TryCastSkill);
                                    }
                                }
                                else
                                    content.RequestChangeState(FsUnitStrategyState.Skill_Pre_Cast);
                            } else {
                                ResetInnerOffset();
                            }
                        }
                    }
                }
            } else {
                content.RequestChangeState(FsUnitStrategyState.Idle);

            }
        }
        public override void Exit(FsUnitStrategyAI content)
        {
            
        }
    }

    /// <summary>
    /// 【协调状态】等待全局允许释放终结技：
    /// - 发送 GE_AnyUnitRequestFinalSkill 请求
    /// - 每帧轮询 IsUnitCastCurrentFinalSkill()
    /// - 获准后转入 Skill_Pre_Cast 走正常流程（Skill_Start 已合并）
    /// </summary>
    public class SState_Skill_WaitFinalCast : FsStrategyStateBase
    {
        public override void Enter(FsUnitStrategyAI content)
        {

            content.DealUnitAI_StrategyChangeState(FsStrategyType.Idle);

        }
        public override void Update(FsUnitStrategyAI content, float deltaTime)
        {
            if ( content.Me.RefBattle.IsInFightAndNoWinner )
            {
                var battle = content.Me.RefBattle;
                var unit = content.Me;

                // Silence/Stun 检查：等待大招期间被沉默或眩晕，脱离队列回到 TryCastSkill
                if (!unit.CanCast())
                {
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle, $"[Strategy] {unit.DisplayName} 等待 FinalSkill 期间被沉默或眩晕，脱离队列 → TryCastSkill", BattleLogType.BattlePhase);
#endif
                    battle.RemoveFinalSkillRequest(unit);
                    content.RequestChangeState(FsUnitStrategyState.TryCastSkill);
                    return;
                }

                if ( battle.IsUnitCastCurrentFinalSkill(unit) )
                {
                    // 大招展示期间等待展示结束，不进入施放流程
                    if ( battle.IsUnitShowingFinalSkill(unit) ) return;

                    // 复用 TryCastSkill 中已存储的 SkillOrder，避免重复调用 TryAICastSkill
                    var existingOrder = content.GetFsmData("SkillOrder") as SkillCastOrder;
                    if (existingOrder != null)
                    {
                        var chase = existingOrder.ChaseTarget;
                        if (chase != null && chase.Result != ChaseInfo.ChaseResult.Pass
                            && chase.Result != ChaseInfo.ChaseResult.NoChase
                            && chase.NeedsChase)
                        {
                            // Root 检查 → 被禁足时跳过追击
                            if (unit.CanMove())
                            {
                                content.RequestChangeState(FsUnitStrategyState.Skill_ChaseObject);
                            }
                            else
                            {
#if UNITY_EDITOR
                                FsBattleLogUnity.Log(battle, $"[Strategy] {unit.DisplayName} FinalSkill 追击前被禁足(Root)，跳过 ChaseObject → TryCastSkill", BattleLogType.BattlePhase);
#endif
                                battle.RemoveFinalSkillRequest(unit);
                                content.RequestChangeState(FsUnitStrategyState.TryCastSkill);
                            }
                        }
                        else
                            content.RequestChangeState(FsUnitStrategyState.Skill_Pre_Cast);
                    }
                    else
                    {
                        // SkillOrder 丢失：先重新尝试生成一次再决定是否让位，避免把已排到的大招请求白白丢掉
                        var retryOrder = SkillHandler.TryAICastSkill(battle, unit, P10BattleSkillType.Final);
                        if ( retryOrder != null )
                        {
                            content.SetFsmData("SkillOrder", retryOrder);
                            content.RequestChangeState(FsUnitStrategyState.Skill_Pre_Cast);
                        }
                        else
                        {
                            battle.RemoveFinalSkillRequest(unit);
                            content.RequestChangeState(FsUnitStrategyState.TryCastSkill);
                        }
                    }
                }
                else if ( !battle.IsUnitInFinalSkillWaittingList(unit) )
                {
                    content.RequestChangeState(FsUnitStrategyState.TryCastSkill);
                }
            }else{
                content.RequestChangeState(FsUnitStrategyState.Idle);
            }

        }

        public override void Exit(FsUnitStrategyAI content)
        {

        }
    }


    /// <summary>
    /// 【追击状态】Skill_ChaseObject（移动到攻击位置）：
    /// - 近战单位：计算攻击站位（衍生位置/角度展开），创建 Mover 移动过去
    /// - 远程单位 / 开关关闭：直通 Skill_Pre_Cast
    /// </summary>
    public class SState_Skill_ChaseObject : FsStrategyStateBase
    {
        public override void Enter(FsUnitStrategyAI content)
        {
            var battle = content.Me.RefBattle;
            var unit = content.Me;
            var setting = battle.P10DataService.GetBattleSetting();
            var posMgr = battle.PositionManager;

            // Root 检查：被禁足时不能移动，回退 TryCastSkill 重新选技能
            if (!unit.CanMove())
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $"[Strategy] {unit.DisplayName} 被禁足(Root)，跳过 ChaseObject → TryCastSkill", BattleLogType.BattlePhase);
#endif
                content.RequestChangeState(FsUnitStrategyState.TryCastSkill);
                return;
            }

            // 开关关闭 → 直通 Skill_Pre_Cast
            if (!setting.IsPositionManagerEnabled || posMgr == null || !posMgr.IsEnabled)
            {
                // 校验日志：PM 总开关未生效 → 追击直通（原地施放）
                FsBattleLogUnity.Log(battle, $"【Chase 校验】{unit.DisplayName} PM 开关未开启(IsPositionManagerEnabled={setting.IsPositionManagerEnabled}, posMgr.IsEnabled={posMgr?.IsEnabled}) → ChaseObject 直通，原地施放", BattleLogType.BattlePhase);
                return; // Update 中跳转
            }

            var order = content.GetFsmData("SkillOrder") as SkillCastOrder;
            if (order?.ChaseTarget == null || !order.ChaseTarget.HasTarget)
            {
                // 校验日志：追击目标已失效（死亡/移除/对抗组满员等）
                FsBattleLogUnity.Log(battle, $"【Chase 校验】{unit.DisplayName} ChaseTarget 无效或目标已死亡，回退 TryCastSkill", BattleLogType.BattlePhase);
                // ChaseInfo 无效（对抗组满员等）→ 回退 TryCastSkill
                content.RequestChangeState(FsUnitStrategyState.TryCastSkill);
                return;
            }

            var chaseInfo = order.ChaseTarget;

            // Pass / NoChase → 不追击，直通 Pre_Cast
            if (chaseInfo.Result == ChaseInfo.ChaseResult.Pass
                || chaseInfo.Result == ChaseInfo.ChaseResult.NoChase)
            {
                FsBattleLogUnity.Log(battle, $"【Chase 校验】{unit.DisplayName} ChaseInfo.Result={chaseInfo.Result} → 不追击，原地施放", BattleLogType.BattlePhase);
                return;
            }

            // 远程 → 直通
            if (!posMgr.IsMelee(content.Me))
            {
                FsBattleLogUnity.Log(battle, $"【Chase 校验】{unit.DisplayName} 非近战(IsMelee=false) → 不追击，原地施放", BattleLogType.BattlePhase);
                return;
            }

            if (!chaseInfo.NeedsChase)
            {
                FsBattleLogUnity.Log(battle, $"【Chase 校验】{unit.DisplayName} NeedsChase=false（决策时判定已在攻击位）→ 原地施放，攻击位 {chaseInfo.AttackPosition}", BattleLogType.BattlePhase);
                return; // 已在攻击位，Update 中直通 Pre_Cast
            }

            // 实时距离兜底：TryCastSkill 到 Enter 之间单位可能被其他系统移动
            float currentDist = Vector3.Distance(content.Me.Position, chaseInfo.AttackPosition);
            if (currentDist < 0.2f)
            {
                FsBattleLogUnity.Log(battle, $"【Chase 校验】{unit.DisplayName} 实测距攻击位 {currentDist:0.000} < 0.2 → 原地施放，攻击位 {chaseInfo.AttackPosition}", BattleLogType.BattlePhase);
                return;
            }

            var mover = new FsUnitMover2D();
            mover.SetBase(200, 0.1f)
                 .SetAnim(AnimationConstant.Move, true, AnimationConstant.Attack, true)
                 .SetAnimOverride(true)
                 .SetTarget(chaseInfo.AttackPosition, 0.05f, false)
                 .SetBySpeed(chaseInfo.MoveSpeed);

            content.Me.UnitAI.Strategy_SetToMove(mover);

            // 校验日志：追击 Mover 已创建（真正会走位的分支）
            FsBattleLogUnity.Log(battle, $"【Chase 校验】{unit.DisplayName} 创建追击 Mover → 攻击位 {chaseInfo.AttackPosition}（移动前距离 {currentDist:0.000}，速度 {chaseInfo.MoveSpeed}，到达阈值 0.05）", BattleLogType.BattlePhase);
        }

        public override void Update(FsUnitStrategyAI content, float deltaTime)
        {
            var moveHandler = content.Me.UnitAI.GetMoveHandler();
            bool isMoving = moveHandler != null
                && moveHandler.IsMoving(content.Me.RefBattle, content.Me);
            if (!isMoving)
            {
                content.RequestChangeState(FsUnitStrategyState.Skill_Pre_Cast);
            }
        }

        public override void Exit(FsUnitStrategyAI content)
        {
            // 对抗组在技能周期内持续存在，由 OnUnitDead 或下次 TryCastSkill 清理
        }
    }

    /// <summary>
    /// 【技能准备与校验状态】Skill_Pre_Cast（施法前启动与最终校验）：
    /// - 发送 GE_AnyUnitStartSkill 事件通知系统
    /// - 调用 SkillHandler.StartCast() 初始化技能上下文
    /// - 检查 castingSkill.IsReadyToStartCast()
    /// - 调用 TryCast 进行最终校验
    /// - 校验成功 → 进入 Skill_Cast；失败 → 回退到 TryCastSkill
    /// - 合并了原 Skill_Start 的启动逻辑
    /// </summary>
    public class SState_Skill_Pre_Cast : FsStrategyStateBase
    {
        SkillBase castingSkill;
        SkillCastOrder skillOrder;

        /// <summary>
        /// 检查 Order 中的目标是否仍然存活。
        /// 仅验证存活/死亡状态，不重新计算目标选择、追击或对抗组逻辑。
        /// </summary>
        /// <returns>所有目标存活返回 true，否则返回 false</returns>
        static bool ValidateTargets(FsUnitStrategyAI content, SkillCastOrder order)
        {
            if (order == null || order.Skill == null) return false;

            var targets = order.CastTargets;
            if (targets == null || targets.Count <= 0) return false;

            for (int i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                if (target == null || target.IsDead || target.IsRemoved)
                    return false;
            }

            return true;
        }

        public override void Enter(FsUnitStrategyAI content)
        {
            var order = content.GetFsmData("SkillOrder") as SkillCastOrder;

            // 校验日志：近战追击结束时实测“距攻击位”的最终距离（验证 Mover 是否真的贴到位，0.05 即贴脸）
            var battle = content.Me.RefBattle;
            var posMgr = battle?.PositionManager;
            var chase = order?.ChaseTarget;
            if (battle != null && posMgr != null && posMgr.IsEnabled && posMgr.IsMelee(content.Me)
                && chase != null && chase.Result == ChaseInfo.ChaseResult.Success && chase.HasTarget)
            {
                var gap = Vector3.Distance(content.Me.Position, chase.AttackPosition);
                FsBattleLogUnity.Log(battle, $"【Chase 校验】{content.Me.DisplayName} 进入施放(Pre_Cast)，实测距攻击位 {gap:0.000}（攻击位 {chase.AttackPosition}）", BattleLogType.BattlePhase);
            }

            // 目标存活验证：原目标可能在等待期间已死亡
            if (!ValidateTargets(content, order))
            {
                FsDebug.LogWarning($"Skill_Pre_Cast: Skill {order?.SkillId} target validation failed, fallback to TryCastSkill");
                content.RequestChangeState(FsUnitStrategyState.TryCastSkill);
                return;
            }

            var validatedOrder = order;

            // 发送启动事件 + StartCast
            var startEvt = GameEvent.Create<GE_AnyUnitStartSkill>(content.Me.RefBattle.GetCurrentCmd());
            startEvt.Source = content.Me;
            startEvt.Order = order;
            startEvt.RaiseToBattle(content.Me.RefBattle);
            startEvt.Recycle();

            if (!content.Me.SkillHandler.StartCast(validatedOrder))
            {
                FsDebug.LogError($"Skill_Pre_Cast: Skill {validatedOrder.SkillId} StartCast failed");
                content.RequestChangeState(FsUnitStrategyState.TryCastSkill);
                return;
            }

            castingSkill = content.Me.SkillHandler.CastingSkill;
            skillOrder = content.Me.SkillHandler.SkillOrder;
        }

        public override void Update(FsUnitStrategyAI content, float deltaTime)
        {
            if ( !castingSkill.IsReadyToStartCastSkill() ) // 再次检查COST,在等待final skill 的过程中可能cost已经不够了
            {
                content.RequestChangeState(FsUnitStrategyState.TryCastSkill);
            }else{
                bool castResult = castingSkill.TryCast(content.Me.RefBattle, skillOrder);

                if (castResult == false )
                {
                    content.RequestChangeState(FsUnitStrategyState.TryCastSkill);
                }else{
                    var evt = GameEvent.Create<GE_AnyUnit_PreCastSkill>(content.Me.RefBattle.GetCurrentCmd()); // 打断其他放技能的单位
                    evt.Source = content.Me;
                    evt.Skill = castingSkill;
                    evt.RaiseToBattle(content.Me.RefBattle);
                    evt.Recycle();

                    content.RequestChangeState(FsUnitStrategyState.Skill_Cast);
                }
            }
        }
        public override void Exit(FsUnitStrategyAI content)
        {
            castingSkill = null;
            skillOrder = null;
        }
    }


    /// <summary>
    /// 【执行状态】Skill_Cast（正在施放技能）：
    /// - 发送 GE_AnyUnitCastSkill 事件
    /// - 通知 UnitAI 切换为 Skill 动画策略
    /// - 每帧检测 !castingSkill.IsCasting()（即施法结束）
    /// - 施法完成后直接转入 Skill_CoolDown（已合并 Skill_Post_Cast + Skill_Enter_CoolDown）
    /// - Exit 时发送 GE_AnyUnitEndCastSkill（原 Skill_Post_Cast.Exit 逻辑）
    /// </summary>
    public class SState_Skill_Cast : FsStrategyStateBase
    {
        SkillBase castingSkill;
        SkillCastOrder skillOrder;

        public override void Enter(FsUnitStrategyAI content)
        {
            if( !content.Me.RefBattle.IsInFightAndNoWinner )
            {
                content.RequestChangeState(FsUnitStrategyState.Idle);
                return;
            }

            castingSkill = content.Me.SkillHandler.CastingSkill;
            skillOrder = content.Me.SkillHandler.SkillOrder;

            var evt = GameEvent.Create<GE_AnyUnitCastSkill>(content.Me.RefBattle.GetCurrentCmd());
            evt.Source = content.Me;
            evt.Skill = castingSkill;
            evt.Order = skillOrder;
            evt.RaiseToBattle(content.Me.RefBattle);
            evt.Recycle();

            
            content.Me.SkillHandler.ResetBaseCD(content.Me.RefBattle, content.Me.RefBattle.GetCurrentCmd());

            content.DealUnitAI_StrategyChangeState(FsStrategyType.Skill);

            // 回合开始：护甲刷新（上限夹紧 → 乘衰减系数 → 再夹上限）
            ApplyTurnStartArmorRefresh(content);
        }
        public override void Update(FsUnitStrategyAI content, float deltaTime)
        {
            if ( !castingSkill.IsCasting() )
            {
                content.RequestChangeState(FsUnitStrategyState.Skill_CoolDown);
            }
        }
        public override void Exit(FsUnitStrategyAI content)
        {
            // 发送技能结束事件（原 Skill_Post_Cast.Exit 逻辑）
            var evt = GameEvent.Create<GE_AnyUnitEndCastSkill>(content.Me.RefBattle.GetCurrentCmd());
            evt.Source = content.Me;
            evt.Skill = castingSkill;
            evt.Order = skillOrder;
            evt.RaiseToBattle(content.Me.RefBattle);
            evt.Recycle();

            castingSkill = null;
            skillOrder = null;
        }
    }

    /// <summary>
    /// 【死亡过渡状态】Dead_Post_Cast（死亡后处理技能结束）：
    /// - 当单位死亡时，如果正在释放技能，进入此状态
    /// - 发送 GE_AnyUnitEndCastSkill 事件通知系统技能已结束
    /// - 打断所有正在施放的技能
    /// - 立即转入 Dead 状态
    /// </summary>
    public class SState_Skill_Dead_Post_Cast : FsStrategyStateBase
    {
        SkillBase castingSkill;
        SkillCastOrder skillOrder;

        public override void Enter(FsUnitStrategyAI content)
        {
            // 获取当前正在施放的技能信息
            castingSkill = content.Me.SkillHandler.CastingSkill;
            skillOrder = content.Me.SkillHandler.SkillOrder;

            content.DealUnitAI_StrategyChangeState(FsStrategyType.Hold);
        }

        public override void Update(FsUnitStrategyAI content, float deltaTime)
        {
            // 打断所有正在施放的技能
            content.Me.SkillHandler.InterruptAllCastingSkills(
                content.Me.RefBattle,
                content.Me.RefBattle.GetCurrentCmd()
            );

            // 发送技能结束事件
            if (castingSkill != null)
            {
                var evt = GameEvent.Create<GE_AnyUnitEndCastSkill>(
                    content.Me.RefBattle.GetCurrentCmd()
                );
                evt.Source = content.Me;
                evt.Skill = castingSkill;
                evt.Order = skillOrder;
                evt.RaiseToBattle(content.Me.RefBattle);
                evt.Recycle();
            }

            // 立即进入死亡状态
            content.RequestChangeState(FsUnitStrategyState.Dead);
        }

        public override void Exit(FsUnitStrategyAI content)
        {
            castingSkill = null;
            skillOrder = null;
        }
    }

    /// <summary>
    /// 【等待状态】Skill_CoolDown（技能冷却中）：
    /// - 清空当前技能订单、重置基础冷却计时器（合并自 Skill_Enter_CoolDown）
    /// - 通知 UnitAI 切换为 CoolDown 动画策略
    /// - 每帧检测 IsBaseCDFinished()
    /// - 冷却结束后自动回到 TryCastSkill，重新尝试放技能
    /// - 是技能循环的核心等待节点
    /// </summary>
    public class SState_Skill_CoolDown : FsStrategyStateBase
    {
        public override void Enter(FsUnitStrategyAI content)
        {
            // 原 Skill_Enter_CoolDown 逻辑：清空 SkillOrder + 重置 CD
            content.SetFsmData("SkillOrder", null);

            content.DealUnitAI_StrategyChangeState(FsStrategyType.CoolDown);
        }

        public override void Update(FsUnitStrategyAI content, float deltaTime)
        {
            if ( content.Me.SkillHandler.IsBaseCDFinished() )
            {
                content.RequestChangeState(FsUnitStrategyState.TryCastSkill);
            }
        }

        public override void Exit(FsUnitStrategyAI content)
        {

        }
    }


    /// <summary>
    /// 【表现状态】Hurt（受击中）：
    /// - 通知 UnitAI 播放 Hurt 动画策略
    /// - 启动固定时长计时器（默认1.0秒，由 GetHurtInterval 控制）
    /// - 计时结束后强制转入 Skill_CoolDown（不直接回到 TryCastSkill）
    /// - 用于打断技能循环，确保受击反馈完整
    /// </summary>
    public class SState_Hurt : FsStrategyStateBase
    {
        float hurtTimer;

        public override void Enter(FsUnitStrategyAI content)
        {
            content.DealUnitAI_StrategyChangeState(FsStrategyType.Hurt);
            hurtTimer = content.Me.GetHurtInterval();

        }
        public override void Update(FsUnitStrategyAI content, float deltaTime)
        {
            hurtTimer -= deltaTime;
            if ( hurtTimer <= 0 )
            {
                // 2026-12-05：受击结束后若正处大招展示窗，先进展示暂停，窗口结束再回冷却/继续出手
                if ( content.ShouldHoldForFinalShow() )
                {
                    content.BeginDisplayHold(FsUnitStrategyState.Skill_CoolDown);
                    content.RequestChangeState(FsUnitStrategyState.UnitDisplayCut);
                }
                else
                {
                    content.RequestChangeState(FsUnitStrategyState.Skill_CoolDown);
                }
            }

        }
        public override void Exit(FsUnitStrategyAI content)
        {
            
        }
    }


    /// <summary>
    /// 【终态】Dead（死亡）：
    /// - 收到 GE_AnyUnitDead 且目标为自身时进入
    /// - 通知 UnitAI 播放 Dead 动画策略
    /// - 不再响应任何更新或事件，为状态机终止状态
    /// </summary>
    public class SState_Dead : FsStrategyStateBase
    {
        public override void Enter(FsUnitStrategyAI content)
        {
            content.DealUnitAI_StrategyChangeState(FsStrategyType.Dead);
        }
        public override void Update(FsUnitStrategyAI content, float deltaTime)
        {
            if ( content.Me.IsRemoved )
            {
                content.RequestChangeState(FsUnitStrategyState.Remove);
            }
        }
        public override void Exit(FsUnitStrategyAI content)
        {
            
        }
    }

    
    public class SState_UnitDisplayCut : FsStrategyStateBase
    {
        public override void Enter(FsUnitStrategyAI content)
        {
            content.DealUnitAI_StrategyChangeState(FsStrategyType.Hold);
        }

        public override void Update(FsUnitStrategyAI content, float deltaTime)
        {
            // 2026-12-05：退出条件改为读 DisplayCutService 真值，不再等 GE_BattlePhase_DisplayCutEnd。
            // 窗口结束、或本单位成为窗口持有者（豁免）→ 立刻回 fallback，不会因事件漏发永久僵在此状态。
            if ( content.ShouldHoldForFinalShow() ) return;

            var fallback = content.UnitDisplayFallbackStateName;
            content.RequestChangeState(string.IsNullOrEmpty(fallback)
                ? FsUnitStrategyState.Skill_CoolDown
                : fallback);
        }

        public override void Exit(FsUnitStrategyAI content)
        {
        }
    }



    /// <summary>
    /// 【表现状态】Hurt（受击中）：
    /// - 通知 UnitAI 播放 Hurt 动画策略
    /// - 启动固定时长计时器（默认1.0秒，由 GetHurtInterval 控制）
    /// - 计时结束后强制转入 Skill_CoolDown（不直接回到 TryCastSkill）
    /// - 用于打断技能循环，确保受击反馈完整
    /// </summary>
    public class SState_UnitDisplayHurt : FsStrategyStateBase
    {
        float hurtTimer;
        string fallbackState = "";

        public override void Enter(FsUnitStrategyAI content)
        {
            content.DealUnitAI_StrategyChangeState(FsStrategyType.HoldHurt);
            hurtTimer = content.Me.GetHurtInterval();
            fallbackState = content.UnitDisplayFallbackStateName;
        }

        public override void Update(FsUnitStrategyAI content, float deltaTime)
        {
            hurtTimer -= deltaTime;
            if ( hurtTimer <= 0 )
            {
                content.RequestChangeState(FsUnitStrategyState.UnitDisplayCut);
            }
        }

        public override void Exit(FsUnitStrategyAI content)
        {
            fallbackState = "";
        }
    }

    // public class SState_UnitDisplayCut_InSkill : FsStrategyStateBase
    // {
    //     float coolDownTimer = 0;
    //     public override void Enter(FsUnitStrategyAI content)
    //     {
    //         content.DealUnitAI_StrategyChangeState(FsStrategyType.Hold);
    //         coolDownTimer = content.Me.RefBattle.P10DataService.GetBattleSetting().UnitDisplayCutDurationAtk;
    //     }

    //     public override void Update(FsUnitStrategyAI content, float deltaTime)
    //     {
    //         coolDownTimer -= deltaTime;
    //         if ( coolDownTimer <= 0 )
    //         {
    //             content.RequestChangeState(FsUnitStrategyState.TryCastSkill);
    //         }

    //     }

    //     public override void Exit(FsUnitStrategyAI content)
    //     {
    //     }
    // }

    // public class SState_UnitDisplayCut_InCoolDown : FsStrategyStateBase
    // {
    //     float coolDownTimer = 0;
    //     public override void Enter(FsUnitStrategyAI content)
    //     {
    //         content.DealUnitAI_StrategyChangeState(FsStrategyType.Hold);
    //         coolDownTimer = content.Me.RefBattle.P10DataService.GetBattleSetting().UnitDisplayCutDurationAtk;
    //     }

    //     public override void Update(FsUnitStrategyAI content, float deltaTime)
    //     {
    //         coolDownTimer -= deltaTime;
    //         if ( coolDownTimer <= 0 )
    //         {
    //             content.RequestChangeState(FsUnitStrategyState.Skill_CoolDown);
    //         }
    //     }

    //     public override void Exit(FsUnitStrategyAI content)
    //     {
    //     }
    // }


    /// <summary>
    /// 【回位状态】MoveBack（战斗软结束时跑回原始站位）：
    /// - 响应 GE_BattlePhase_SoftFinishFight 事件进入
    /// - 获取单位的原始站位 (GetTeamIndexPoint)
    /// - 创建 Mover 移动到原始站位
    /// - 移动完成后转入 Idle
    /// </summary>
    public class SState_MoveBack : FsStrategyStateBase
    {
        public override void Enter(FsUnitStrategyAI content)
        {
            var unit = content.Me;
            var battle = unit.RefBattle;
            var setting = battle.P10DataService.GetBattleSetting();
            var ap = battle.DataService.GetTeamIndexPoint(unit.TeamID, unit.PositionID);
            var targetPos = ap.Position;

            var dist = Vector3.Distance(unit.Position, targetPos);
            if (dist < 0.05f)
            {
                content.RequestChangeState(FsUnitStrategyState.Idle);
                return;
            }

            var mover = new FsUnitMover2D();
            mover.SetBase(int.MaxValue, 0.1f)
                 .SetAnim(AnimationConstant.Move, true, AnimationConstant.Idle, true)
                 .SetAnimOverride(!content.Me.WaitingForReliveBirth)
                 .SetTarget(targetPos, 0.05f, false)
                 .SetBySpeed(setting.PositionManager_MoveBackSpeed);

            content.Me.UnitAI.Strategy_SetToMove(mover);
        }

        public override void Update(FsUnitStrategyAI content, float deltaTime)
        {
            var moveHandler = content.Me.UnitAI.GetMoveHandler();
            bool isMoving = moveHandler != null
                && moveHandler.IsMoving(content.Me.RefBattle, content.Me);
            if (!isMoving)
                content.RequestChangeState(FsUnitStrategyState.Idle);
        }

        public override void Exit(FsUnitStrategyAI content)
        {
        }
    }


    public class SState_Remove : FsStrategyStateBase
    {
        public override void Enter(FsUnitStrategyAI content)
        {
        }
        public override void Update(FsUnitStrategyAI content, float deltaTime)
        {
        }
        public override void Exit(FsUnitStrategyAI content)
        {
            
        }


    }


    public class SState_FinishWave : FsStrategyStateBase
    {
        public override void Enter(FsUnitStrategyAI content)
        {
            var evt = content.GetFsmData("FinishWaveEvent") as GE_BattlePhase_FinishWave;
            // TODO deal with evt;
            content.Me.SkillHandler.CleanOnWaveEnd(content.Me.RefBattle, content.Me.RefBattle.GetCurrentCmd());
            content.Me.BuffHandler.RemoveAllBuffs(content.Me.RefBattle);
            content.Me.ClearArmor();

            var preState = content.GetFsmData("PreFinishWaveState") as string;
            if (preState == FsUnitStrategyState.MoveTransitEnter)
            {
                content.RequestChangeState(FsUnitStrategyState.MoveTransitEnter);
            }
            else
            {
                content.RequestChangeState(FsUnitStrategyState.Idle);
            }
        }
        
        public override void Update(FsUnitStrategyAI content, float deltaTime)
        {
            
        }
        public override void Exit(FsUnitStrategyAI content)
        {
            
        }
    }


}
