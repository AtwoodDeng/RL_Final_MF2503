using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework.Fsm;
using UnityEngine;


namespace FrameSyncBattle
{
    /// <summary>
    /// TicketBoxUpgrade 波次处理器
    /// 当奖券已满时进入此处理器，提供专门的奖券兑换升级界面
    /// </summary>
    public class FsBattleWave_TicketBoxUpgrade_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_WaitAllPlayer_State);
        }

        public override string GetProcessorName()
        {
            return "TicketBoxUpgrade";
        }

        override public FsWavePhase GetCurrentPhase()
        {
            return FsWavePhase.Event;
        }

        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();
            var randomSeed = GetWaveRandomSeed();

            // WaitAllPlayer
            var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this, battle);

            // Select state - 合并了选择稀有度和选择升级类型
            var selectState = new FsBattleWave_TicketBoxUpgrade_Select_State(this, battle);

            // SkillSelection state
            var skillSelection = new FsBattleWave_UpgradeSkillSelection_State(this, battle);
            var skillResolve = new FsBattleWave_SkillSelection_Resolve_State(this, battle);

            // BuffSelection state
            var buffSelection = new FsBattleWave_UpgradeBuff_State(this, battle);
            var buffResolve = new FsBattleWave_BuffEvent_Resolve_State(this, battle);

            // Adventure state
            var adventureSelection = new FsBattleWave_UpgradeAdventure_State(this, battle);
            var adventureResolve = new FsBattleWave_Adventure_Resolve_State(this, battle);

            // Mining state
            // 【升级挖矿已下线】状态与注册已注释（见 Docs/leveldesign/MapLevel删列改造清单.md §3.5 B-c）
            // var miningSelection = new FsBattleWave_UpgradeMining_State(this, battle);
            // var miningResolve = new FsBattleWave_Mining_Resolve_State(this, battle);
            FsBattleWave_State miningSelection = null;

            // Finish state - 消耗奖券并完成波次
            var finishWave = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

            // State transitions
            waitAllUnit.SetNext(selectState);
            // selectState通过AfterResponse中的next字段路由到对应状态

            skillSelection.SetNext(skillResolve);
            skillResolve.SetNext(finishWave, 0);

            buffSelection.SetNext(buffResolve);
            buffResolve.SetNext(finishWave,0);

            adventureSelection.SetNext(adventureResolve);
            adventureResolve.SetNext(finishWave,0);

            // 【升级挖矿已下线】miningSelection / miningResolve 的 SetNext 已注释
            // miningSelection.SetNext(miningResolve);
            // miningResolve.SetNext(finishWave, 0);

            // Initialize Select state with upgrade type states
            selectState.InitUpgradeTypeStates(
                skillSelection,
                buffSelection,
                miningSelection,
                adventureSelection,
                finishWave);

            // Add all states
            sl.Add(waitAllUnit);
            sl.Add(selectState);
            sl.Add(skillSelection);
            sl.Add(skillResolve);
            sl.Add(buffSelection);
            sl.Add(buffResolve);
            sl.Add(adventureSelection);
            sl.Add(adventureResolve);
            // 【升级挖矿已下线】不再注册这两个状态，避免 FSM 进入已下线的挖矿流程
            // sl.Add(miningSelection);
            // sl.Add(miningResolve);
            sl.Add(finishWave);


            return sl;
        }

        public FsBattleWave_State GetSkillSelectionState()
        {
            return FindState(typeof(FsBattleWave_UpgradeSkillSelection_State));
        }

        public FsBattleWave_State GetBuffSelectionState()
        {
            return FindState(typeof(FsBattleWave_UpgradeBuff_State));
        }

        public FsBattleWave_State GetAdventureState()
        {
            return FindState(typeof(FsBattleWave_UpgradeAdventure_State));
        }

        public FsBattleWave_State GetMiningState()
        {
            return FindState(typeof(FsBattleWave_UpgradeMining_State));
        }

        private FsBattleWave_State FindState(Type stateType)
        {
            if (fsmManager == null || fsmManager.Fsm == null)
                return null;

            if (fsmManager.Fsm.HasState(stateType))
                return (FsBattleWave_State)fsmManager.Fsm.GetState(stateType);
            return null;
        }

        override public string GetEventBlockKey()
        {
            if (fsmManager.Fsm.CurrentState is FsBattleWave_WaitUIReply_State state)
                return state.GetEventBlockKey();
            return "EventBlock";
        }
    }

    /// <summary>
    /// TicketBoxUpgrade - 选择状态（合并了选择稀有度和选择升级类型）
    /// 根据 ticketBoxRarityWeight 随机选择稀有度，根据 ticketBoxTypeWeight_LvX 随机选择升级类型
    /// 显示升级选择UI，动画结束后路由到对应的升级类型状态
    /// </summary>
    public class FsBattleWave_TicketBoxUpgrade_Select_State : FsBattleWave_WaitUIReply_State
    {
        // 各升级类型状态（初始化时传入并保存）
        private FsBattleWave_State _skillSelectionState;
        private FsBattleWave_State _buffSelectionState;
        private FsBattleWave_State _miningState;
        private FsBattleWave_State _adventureState;
        private FsBattleWave_State _finishState;

        /// <summary>
        /// 初始化各升级类型状态
        /// </summary>
        public void InitUpgradeTypeStates(
            FsBattleWave_State skillSelectionState,
            FsBattleWave_State buffSelectionState,
            FsBattleWave_State miningState,
            FsBattleWave_State adventureState,
            FsBattleWave_State finishState)
        {
            _skillSelectionState = skillSelectionState;
            _buffSelectionState = buffSelectionState;
            _miningState = miningState;
            _adventureState = adventureState;
            _finishState = finishState;
        }

        public FsBattleWave_TicketBoxUpgrade_Select_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
            SetEventBlockKey("TicketBoxSelectUpgrade");
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var randomSeed = Owner.Processor.GetWaveRandomSeed();

            // 根据 ticketBoxRarityWeight 随机选择稀有度
            var rarity = P10Ext.SelectTicketBoxRarity(battle, randomSeed);

            // 根据 ticketBoxTypeWeight_LvX 选择升级类型
            var upgradeType = P10Ext.SelectTicketBoxType(battle, rarity, randomSeed + 1);

            // 缓存稀有度和升级类型
            BattleEventUtility.UpdateUpgradeSelectionCache(rarity: (int)rarity, upgradeType: (int)upgradeType);

            // 发送事件给 UI 显示升级选择
            var arg = GameEvent.Create<GE_BattlePhase_TicketBoxEvent>(battle.GetCurrentCmd());
            arg.Rarity = rarity;
            arg.TicketBoxType = upgradeType;
            arg.eventId = 0;
            arg.mapId = Owner.Processor.GetMapLevelID().Value;
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            var returnCode = cmd.BlockReturn;

            // 从缓存获取选中的类型
            var cache = BattleEventUtility.GetUpgradeSelectionCache();
            var ticketBoxType = (BattleUpgradeType)cache.UpgradeType;

            // 路由到对应的升级类型状态
            // 【升级挖矿已下线】Mining 分支已注释，落到 _ => _finishState（防呆）
            FsBattleWave_State nextState = ticketBoxType switch
            {
                BattleUpgradeType.SkillSelection => _skillSelectionState,
                BattleUpgradeType.StatusUpgrade => _buffSelectionState,
                // BattleUpgradeType.Mining => _miningState,
                BattleUpgradeType.Adventure => _adventureState,
                _ => _finishState
            };

            if (nextState != null)
            {
                next = nextState;
            }
            else
            {
                UnityEngine.Debug.LogWarning($"[TicketBoxUpgrade_Select] nextState is null, cannot change state!");
            }
        }
    }

}
