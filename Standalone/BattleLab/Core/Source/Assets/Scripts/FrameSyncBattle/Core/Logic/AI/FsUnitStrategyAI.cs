using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace FrameSyncBattle
{
    public static class FsUnitStrategyAIFactory
    {
        /// <summary>
        /// 必须在UnitAI初始化后调用s
        /// </summary>
        /// <param name="unit"></param>
        /// <param name="battle"></param>
        /// <returns></returns>
        public static FsUnitStrategyAI CreateStrategyAI( FsUnitLogic unit, FsBattleLogic battle)
        {
            if (unit.UnitAI == null)
                FsDebug.LogError("UnitAI must be initialized before StrategyAI");
            var strategyAI = new FsUnitStrategyAI(unit,unit.UnitAI);
            strategyAI.Init(battle);
            return strategyAI;
        }
    }

    public static class FsUnitStrategyState
    {
        public const string None = "None";
        /// <summary>
        /// 一般不会处在这个情况，用来处理一些特殊情况
        /// </summary>
        public const string Idle = "Idle";
        /// <summary>
        /// 等待下一个行为，比如战斗完之后，等待所有施法结束
        /// </summary>
        public const string Hold = "Hold";
        /// <summary>
        /// 战斗开场/事件开场移动到目标为止
        /// </summary>
        public const string MoveTransitEnter = "MoveTransitEnter";

        /// <summary>
        /// 当角色静止时，尝试去释放技能的state
        /// </summary>
        public const string TryCastSkill = "TryCastSkill";

        /// <summary>
        /// 放技能
        /// </summary>
        public const string Skill_Start = "Skill_Start";

        public const string Skill_ChaseObject = "Skill_ChaseObject";

        /// <summary>
        /// 放技能
        /// </summary>
        public const string Skill_WaitFinalCast = "Skill_WaitFinalCast";

        public const string Skill_Pre_Cast = "Skill_Pre_Cast";
        public const string Skill_Cast = "Skill_Cast";
        public const string Skill_Post_Cast = "Skill_Post_Cast";
        public const string Skill_Dead_Post_Cast = "Skill_Dead_Post_Cast";

        /// <summary>
        /// 技能冷却中
        /// </summary>
        public const string Skill_Enter_CoolDown = "Skill_Enter_CoolDown";
        public const string Skill_CoolDown = "Skill_CoolDown";


        /// <summary>
        /// 收到伤害
        /// </summary> 
        public const string Hurt_Start = "Hurt_Start";
        public const string Hurt = "Hurt";

        /// <summary>
        /// 死亡
        /// </summary>
        public const string Dead = "Dead";
        public const string Remove = "Remove";

        /// <summary>
        /// 结束一个波次
        /// </summary>
        public const string FinishWave = "FinishWave";

        /// <summary>
        /// 战斗软结束时跑回原始站位
        /// </summary>
        public const string MoveBack = "MoveBack";

        /// <summary>
        /// 单位显示冷却中
        /// </summary>
        // public const string UnitDisplayCut_InCoolDown = "UnitDisplayCut_InCoolDown";
        // public const string UnitDisplayCut_InSkill = "UnitDisplayCut_InSkill";
        /// <summary>
        /// 单位显示受到伤害
        /// </summary>
        public const string UnitDisplayCut_Hurt = "UnitDisplayCut_InHurt";
        /// <summary>
        /// 单位显示冷却中
        /// </summary>
        public const string UnitDisplayCut = "UnitDisplayCut";
    }


    /// <summary>
    /// 和V1版本最大的不同是，V2版本的 Move Handler 以及 UnitLogic 将不参与动画的播放
    /// 只有在FsUnitAI 这一层会进行动画的播放，统一对动画播放进行管理
    /// Move Handler 和 Skill Handler  将只处理移动和放技能相关的逻辑
    /// 而 对 单位逻辑的处理将在 FsUnitStrategyAI 中进行
    /// =====================
    /// StrategyAI 将会接受所有单位需要接收的 GameEvent 并且使用自己的StateMachine，对UnitAI的BaseState进行驱动
    /// 可以吧StrategyAI 理解为原来的Mid State
    /// </summary>

    public class FsUnitStrategyAI : IFsEntityFrame , IFsmContent
    {
        public FsUnitLogic Me { get; private set; }
        public FsUnitAI UnitAI { get; private set; }

        protected StrategyFsm StrategyFsm { get; private set; }

        public StrategyFsm Fsm => StrategyFsm;

        // inner data
        public string UnitDisplayFallbackStateName { get; private set; } = FsUnitStrategyState.Skill_CoolDown;

        /// <summary>
        /// 进入展示暂停时记录「被打断前想去的状态」，暂停结束后回该状态。
        /// 2026-12-05 起不再维护 IsInDisplayCut 布尔缓存：暂停与否一律查 DisplayCutService 真值，
        /// 事件漏发/插队不会再把单位永久钉在 UnitDisplayCut。
        /// </summary>
        public void BeginDisplayHold( string fallbackStateName )
        {
            UnitDisplayFallbackStateName = string.IsNullOrEmpty(fallbackStateName)
                ? FsUnitStrategyState.Skill_CoolDown
                : fallbackStateName;
        }

        /// <summary>波次结束时清回默认回退状态，避免跨波次残留。</summary>
        public void ClearDisplayHoldFallback()
        {
            UnitDisplayFallbackStateName = FsUnitStrategyState.Skill_CoolDown;
        }

        /// <summary>
        /// 此刻是否应因「别的大招展示窗」而暂停出手。
        /// 逻辑层唯一判据：每帧读 DisplayCutService 真值，不依赖 DisplayCutStart/End 事件。
        /// </summary>
        public bool ShouldHoldForFinalShow()
        {
            var battle = Me?.RefBattle;
            if ( battle?.DisplayCutService == null ) return false;
            if ( !battle.DisplayCutService.IsPausingOthers(Me) ) return false;
            return !HoldsFinalSkillPriority();
        }

        /// <summary>
        /// 是否持有全局大招施放许可（且不处于大招展示中）。
        ///
        /// 2026-12-05：展示窗口只应压制"普通出手节奏"，不应把**已获许可的大招**再压回 Hold。
        /// 否则队首会被展示窗口饿死在施法循环外：它不施法 → 不会进入展示队列 → 永远轮不到
        /// CurrentUnit 豁免 → 永远解不出 UnitDisplayCut，最终堵住全队大招队列
        /// （对照实验：关掉展示窗口后同一队首从 cast=Pending 卡死变为直接 Casting）。
        /// </summary>
        public bool HoldsFinalSkillPriority()
        {
            var battle = Me?.RefBattle;
            if ( battle == null ) return false;
            return battle.IsUnitCastCurrentFinalSkill(Me) && !battle.IsUnitShowingFinalSkill(Me);
        }


        public void DealUnitAI_StrategyChangeState( FsStrategyType state )
        {
            UnitAI.StrategyChangeState(state);
        }

        public FsUnitStrategyAI(FsUnitLogic me , FsUnitAI unitAI)
        {
            Me = me;
            UnitAI = unitAI;
        }

        public void Init(FsBattleLogic battle)
        {
            RegisterAllGameEvent(battle);
            InitStateMachine(battle);
        }

        public void OnRemove( FsBattleLogic battle )
        {
            UnRegisterAllGameEvent(battle);
        }

        public void SetFsmData(string key, object data )
        {
            Fsm.SetStateData(key,data);
        }
        public object GetFsmData(string key)
        {
            return Fsm.GetStateData(key);
        }

        

        /// <summary>
        /// 单位策略行为状态机（FSM）上下文
        /// 负责协调单位在战斗中的行为状态流转，包括移动、技能释放、受击、死亡等
        /// 动画播放由 FsUnitAI 层统一管理，本层仅处理逻辑决策与状态切换
        /// </summary>
        public void InitStateMachine(FsBattleLogic battle )
        {
            StrategyFsm = new StrategyFsm();
         
            // 基础状态
            StrategyFsm.AddState(FsUnitStrategyState.Idle,new SState_Idle());    // 初始/空闲状态
            StrategyFsm.AddState(FsUnitStrategyState.Hold,new SState_Hold());    // 挂起等待（如死亡前）
            StrategyFsm.AddState(FsUnitStrategyState.MoveTransitEnter,new SState_MoveTransitEnter());  // 战斗开场移动
            
            // 技能释放主流程（已合并 Skill_Start→Skill_Pre_Cast, Skill_Post_Cast+Skill_Enter_CoolDown→Skill_Cast.Exit+Skill_CoolDown.Enter）
            StrategyFsm.AddState(FsUnitStrategyState.TryCastSkill, new SState_TryCastSkill());           // 尝试放技能（优先大招）
            StrategyFsm.AddState(FsUnitStrategyState.Skill_WaitFinalCast, new SState_Skill_WaitFinalCast()); // 等待大招许可
            StrategyFsm.AddState(FsUnitStrategyState.Skill_ChaseObject, new SState_Skill_ChaseObject()); // 追击目标至攻击位置
            StrategyFsm.AddState(FsUnitStrategyState.Skill_Pre_Cast, new SState_Skill_Pre_Cast());       // 技能启动+施法前校验
            StrategyFsm.AddState(FsUnitStrategyState.Skill_Cast, new SState_Skill_Cast());               // 正式施放技能
            StrategyFsm.AddState(FsUnitStrategyState.Skill_Dead_Post_Cast, new SState_Skill_Dead_Post_Cast()); // 死亡过渡处理技能结束

            // 冷却流程（已合并 Skill_Enter_CoolDown 的 ResetBaseCD 到 Enter）
            StrategyFsm.AddState(FsUnitStrategyState.Skill_CoolDown, new SState_Skill_CoolDown());       // 进入冷却+冷却中

            // 受击流程（已合并 Hurt_Start → Hurt，直接跳转）
            StrategyFsm.AddState(FsUnitStrategyState.Hurt, new SState_Hurt());                          // 播放受击动画并计时

            // 波次转换
            StrategyFsm.AddState(FsUnitStrategyState.FinishWave, new SState_FinishWave());              // 结束一个波次
            StrategyFsm.AddState(FsUnitStrategyState.MoveBack, new SState_MoveBack());                  // 战斗软结束回位

            // 终态
            StrategyFsm.AddState(FsUnitStrategyState.Dead, new SState_Dead());                          // 死亡（不再响应任何行为）
            StrategyFsm.AddState(FsUnitStrategyState.Remove, new SState_Remove());                      // 移除（从战斗中移除）

            // 设置初始状态s
            StrategyFsm.Create(this, FsUnitStrategyState.Idle);

            // 单位显示冷却
            // StrategyFsm.AddState(FsUnitStrategyState.UnitDisplayCut_InCoolDown, new SState_UnitDisplayCut_InCoolDown()); // 单位显示冷却中
            // StrategyFsm.AddState(FsUnitStrategyState.UnitDisplayCut_InSkill, new SState_UnitDisplayCut_InSkill()); // 单位显示技能中
            StrategyFsm.AddState(FsUnitStrategyState.UnitDisplayCut, new SState_UnitDisplayCut()); // 单位显示冷却中
            StrategyFsm.AddState(FsUnitStrategyState.UnitDisplayCut_Hurt, new SState_UnitDisplayHurt()); // 单位显示受击中

        }

        
        virtual public bool RequestChangeState(string stateName, bool sameChange = false)
        {
            this.StrategyFsm.ChangeState(stateName, sameChange);
            return true;
        }


        public void OnEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime,FsCmd cmd)
        {
            // 2026-11-27 14:44:18 +08:00：停用重复更新。调用方传入的 deltaTime 与下方
            // GetFrameDeltaTime(cmd) 相同；同帧更新两次会重复推进计时器，并可能立即推进新状态。
            // 保留下方在死亡状态判断后的统一更新，确保策略状态机每个逻辑帧只推进一次。
            // StrategyFsm.UpdateFsm(deltaTime);

            if (entity.IsDead)
            {
                StrategyFsm.ChangeState(FsUnitStrategyState.Hold);
            }

            StrategyFsm.UpdateFsm(battle.GetFrameDeltaTime(cmd));
        }


        public void RegisterAllGameEvent( FsBattleLogic battle )
        {
            battle.LogicEventHandler.GRegist<GE_BattlePhase_MoveTransit>(OnMoveTransit);
            battle.LogicEventHandler.GRegist<GE_BattlePhase_WaveFunctionalStart>(OnBattlePhase);
            battle.LogicEventHandler.GRegist<GE_BattlePhase_FinishFight>(OnFinishFight);
            battle.LogicEventHandler.GRegist<GE_BattlePhase_SoftFinishFight>(OnSoftFinishFight);
            battle.LogicEventHandler.GRegist<GE_AnyUnitCauseDamageAfter>(OnAnyUnitCauseDamageAfter);
            battle.LogicEventHandler.GRegist<GE_BattlePhaseUnitDead>(OnAnyUnitDead);
            battle.LogicEventHandler.GRegist<GE_BattlePhase_FinishWave>(OnBattleFinishWave);
            // 2026-12-05：展示暂停改为真值查询（ShouldHoldForFinalShow），逻辑层不再订阅
            // GE_BattlePhase_DisplayCutStart/End；事件保留给表现层做镜头。
        }

        public void UnRegisterAllGameEvent( FsBattleLogic battle )
        {
            battle.LogicEventHandler.GUnRegist<GE_BattlePhase_MoveTransit>(OnMoveTransit);
            battle.LogicEventHandler.GUnRegist<GE_BattlePhase_WaveFunctionalStart>(OnBattlePhase);
            battle.LogicEventHandler.GUnRegist<GE_BattlePhase_FinishFight>(OnFinishFight);
            battle.LogicEventHandler.GUnRegist<GE_BattlePhase_SoftFinishFight>(OnSoftFinishFight);

            battle.LogicEventHandler.GUnRegist<GE_AnyUnitCauseDamageAfter>(OnAnyUnitCauseDamageAfter);
            battle.LogicEventHandler.GUnRegist<GE_BattlePhaseUnitDead>(OnAnyUnitDead);
            battle.LogicEventHandler.GUnRegist<GE_BattlePhase_FinishWave>(OnBattleFinishWave);
        }

        /// <summary>


        // /// <summary>
        // /// 任意单位开始施法，此时会打断别的单位的施法流程
        // /// </summary>
        // /// <param name="evt"></param>
        // public void OnUnitCastSkill( GE_BattlePhase_UnitCastSkill evt )
        // {
        //     if ( evt.Source == Me) return;


        //     // Deal Skill 
        //     var skill = evt.Skill;
        //     float timer = 0;
        //     if ( skill.IsAttackSkill )
        //     {
        //         timer = evt.Battle.P10DataService.GetBattleSetting().UnitDisplayCutDurationAtk;
                
        //     }else if ( skill.IsFinalSkill )
        //     {
        //         timer = evt.Battle.P10DataService.GetBattleSetting().UnitDisplayCutDurationFinal;
        //     }else {
        //         timer = 0;
        //         return;
        //     }
            
        //     // Deal tempState 
        //     if ( IsUnitCoolDown() )
        //     {
        //         UnitDisplayFallbackStateName = FsUnitStrategyState.Skill_CoolDown;
        //         UnitDisplayCutTimer = timer;
        //         StrategyFsm.ChangeState(FsUnitStrategyState.UnitDisplayCut);
        //     }else if ( IsSkillPrepare() )
        //     {
        //         UnitDisplayFallbackStateName = FsUnitStrategyState.TryCastSkill;
        //         UnitDisplayCutTimer = timer;
        //         StrategyFsm.ChangeState(FsUnitStrategyState.UnitDisplayCut);

        //     }else {
        //         UnitDisplayCutTimer = 0;
        //         return;// 不进行状态转换
        //     }
                
            
        // }

        /// <summary>
        /// 战斗结束时，需要根据战斗结果变更状态机
        /// </summary>
        public void OnFinishFight( GE_BattlePhase_FinishFight evt )
        {
            if ( Me.IsDead) return;

            StrategyFsm.ChangeState(FsUnitStrategyState.Idle);
        }

        /// <summary>
        /// 战斗软结束时，需要重置状态
        /// </summary>
        public void OnSoftFinishFight( GE_BattlePhase_SoftFinishFight evt )
        {
            if ( Me.IsDead) return;

            StrategyFsm.ChangeState(FsUnitStrategyState.MoveBack);
        }

        /// <summary>
        /// 战斗阶段变更时，需要根据阶段变更状态机
        /// </summary>
        public void OnBattlePhase( GE_BattlePhase_WaveFunctionalStart evt )
        {
            if ( Me.IsDead) return;

            if ( evt.phase == FsWavePhase.Fight )
            {
                StrategyFsm.ChangeState(FsUnitStrategyState.TryCastSkill);
            }
        }


        /// <summary>
        /// 战斗结束时，需要将其状态设置为 Finish Wave 
        /// </summary>
        public void OnBattleFinishWave( GE_BattlePhase_FinishWave evt )
        {
            if ( Me.IsDead) return;
            SetFsmData("FinishWaveEvent", evt);
            SetFsmData("PreFinishWaveState", StrategyFsm.CurrentStateName);
            StrategyFsm.ChangeState(FsUnitStrategyState.FinishWave);
        }


        // 单位死亡时，需要将其状态设置为 Dead
        public void OnAnyUnitDead( GE_BattlePhaseUnitDead evt )
        {
            if (evt.Unit != Me) // When Unit is not me
                return;

            // 检查是否正在施放技能
            if (IsCastSkill())
            {
                // 如果正在施放技能，先进入 Dead_Post_Cast 处理技能结束
                StrategyFsm.ChangeState(FsUnitStrategyState.Skill_Dead_Post_Cast);
            }
            else
            {
                // 如果没有在施放技能，直接进入死亡状态
                StrategyFsm.ChangeState(FsUnitStrategyState.Dead);
            }
        }

        public void OnMoveTransit( GE_BattlePhase_MoveTransit evt )
        {
            if ( evt.phase == FsBattleTransitionPhase.TransitionEnterStart )
            {
                SetFsmData("MoveTransEvent", evt);
                // All Unit Move to Transition
                StrategyFsm.ChangeState(FsUnitStrategyState.MoveTransitEnter, sameChange: true);
            } else if ( evt.phase == FsBattleTransitionPhase.TransitionEnterEnd )
            {
                StrategyFsm.ChangeState(FsUnitStrategyState.Idle);
            }

        } 

        // 伤害已经结算过了，这里只用作处理效果相关
        public void OnAnyUnitCauseDamageAfter( GE_AnyUnitCauseDamageAfter evt )
        {
            if ( Me.IsDead) return;
            if (evt.DamageInfo.Target != Me) // When Damage Target is not me 
                return;

            // 0 伤害不该触发受击表现与状态切换（原实现的切换在 Damage>0 判断之外）
            if ( evt.DamageInfo.Damage <= 0 ) return;

            // 播放伤害动画
            Me.PlayAnimationEffect(BattleEffectConstant.OnHurtGlitch);

            // 2026-12-05：大招展示窗内一律不处理受击切换。否则 1.0s 受击会叠在固定暂停时长之后，
            // 把"暂停 N 秒"变成"暂停 N 秒 + 受击冷却"，暂停时长不可预期。
            if ( ShouldHoldForFinalShow() ) return;

            if ( IsInCoolDownState()  )
            {
                // 存储伤害来源信息，用于判断是否是友军攻击友军
                if (evt.DamageInfo.Source != null)
                {
                    Me.SetCustomData("LastDamageSource", evt.DamageInfo.Source);
                }
                StrategyFsm.ChangeState(FsUnitStrategyState.Hurt);
            } else if ( IsInUnitDisplayCutState() )
            {
                // 存储伤害来源信息，用于判断是否是友军攻击友军
                if (evt.DamageInfo.Source != null)
                {
                    Me.SetCustomData("LastDamageSource", evt.DamageInfo.Source);
                }
                StrategyFsm.ChangeState(FsUnitStrategyState.UnitDisplayCut_Hurt);

            }
        }

        public static readonly HashSet<string> UnitDisplayCut = new HashSet<string>
        {
            FsUnitStrategyState.UnitDisplayCut,
            FsUnitStrategyState.UnitDisplayCut_Hurt
        };
        public bool IsInUnitDisplayCutState() => UnitDisplayCut.Contains(StrategyFsm.CurrentStateName);


        public static readonly HashSet<string> SkillCoolDownStats = new HashSet<string>
        {
            FsUnitStrategyState.TryCastSkill,
            FsUnitStrategyState.Skill_CoolDown,
            FsUnitStrategyState.Hurt,
        };
        public bool IsInCoolDownState() => SkillCoolDownStats.Contains(StrategyFsm.CurrentStateName);


        public static readonly HashSet<string> SkillPrepareStateNames = new HashSet<string>
        {
            FsUnitStrategyState.TryCastSkill,
            FsUnitStrategyState.Skill_WaitFinalCast,
            // FsUnitStrategyState.Skill_ChaseObject,
            FsUnitStrategyState.Skill_Pre_Cast,
        };
        public bool IsSkillPrepare() => SkillPrepareStateNames.Contains(StrategyFsm.CurrentStateName);

        // 技能释放中状态集（Pre_Cast → Cast，不含 Dead_Post_Cast）
        public static readonly HashSet<string> SkillStateNames = new HashSet<string>
        {
            FsUnitStrategyState.Skill_ChaseObject,
            FsUnitStrategyState.Skill_WaitFinalCast,
            FsUnitStrategyState.Skill_Pre_Cast,
            FsUnitStrategyState.Skill_Cast,
        };
        public bool IsCastSkill() => SkillStateNames.Contains(StrategyFsm.CurrentStateName);

        public static readonly HashSet<string> ReadyToEndStateNames = new HashSet<string>
        {
            FsUnitStrategyState.Hold,
            FsUnitStrategyState.Idle,
            FsUnitStrategyState.Skill_CoolDown,
            FsUnitStrategyState.TryCastSkill,
            FsUnitStrategyState.MoveTransitEnter,
        };
        // 通过状态机判断Unit是否在挂起状态
        public bool IsUnitReadyToEnd() => ReadyToEndStateNames.Contains(StrategyFsm.CurrentStateName);

        public static readonly HashSet<string> CoolDownNames = new HashSet<string>
        {
            FsUnitStrategyState.Skill_CoolDown,
            FsUnitStrategyState.Hurt,
        };
        // 通过状态机判断Unit是否在CD等待阶段
        public bool IsUnitCoolDown() => CoolDownNames.Contains(StrategyFsm.CurrentStateName);

    }

    
}
