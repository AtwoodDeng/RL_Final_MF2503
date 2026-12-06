using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework.Fsm;
using UnityEngine;


namespace FrameSyncBattle
{
    /// <summary>
    /// Debug Processor - 用于调试 UI 效果的 Processor
    /// 主要用于测试 FsBattleWave_ClickUpgradeState 的 UI 展示效果
    /// 
    /// 流程：WaitAllPlayer → ClickUpgrade → SelectUpgradeType → SkillSelection → SkillResolve → Finish
    /// </summary>
    public class FsBattleWave_Debug_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_WaitAllPlayer_State);
        }

        public override string GetProcessorName()
        {
            return "Debug";
        }

        override public FsWavePhase GetCurrentPhase()
        {
            return FsWavePhase.Event;
        }

        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();
            var randomSeed = GetWaveRandomSeed();

            // WaitAllPlayer - 等待单位就绪
            var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this, battle);

            // ClickUpgrade state - 显示稀有度选择 UI
            var clickUpgrade = new FsBattleWave_ClickUpgradeState(this, battle);
            clickUpgrade.SetIsDefautUpgrade(false);

            // SelectUpgradeType state - 选择升级类型
            var selectUpgradeType = new FsBattleWave_SelectUpgradeTypeState(this, battle);
            selectUpgradeType.SetIsDefautUpgrade(false);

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

            // Finish state
            var finishWave = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);


            // State transitions
            waitAllUnit.SetNext(clickUpgrade);
            clickUpgrade.SetNext(selectUpgradeType);

            skillSelection.SetNext(skillResolve);
            skillResolve.SetNext(finishWave,0);

            buffSelection.SetNext(buffResolve);
            buffResolve.SetNext(finishWave, 0);

            adventureSelection.SetNext(adventureResolve);
            adventureResolve.SetNext(finishWave,0);

            // 【升级挖矿已下线】miningSelection / miningResolve 的 SetNext 已注释
            // miningSelection.SetNext(miningResolve);
            // miningResolve.SetNext(finishWave, 0);

            // Initialize SelectUpgradeType state with upgrade type states
            selectUpgradeType.InitUpgradeTypeStates(
                skillSelection,
                buffSelection,
                miningSelection,
                adventureSelection,
                null,
                finishWave);

            // Add all states
            sl.Add(waitAllUnit);
            sl.Add(clickUpgrade);
            sl.Add(selectUpgradeType);
            sl.Add(skillSelection);
            sl.Add(skillResolve);
            sl.Add(buffSelection);
            sl.Add(buffResolve);
            sl.Add(adventureSelection);
            sl.Add(adventureResolve);
            // 【升级挖矿已下线】不再注册这两个状态
            // sl.Add(miningSelection);
            // sl.Add(miningResolve);
            sl.Add(finishWave);

            UnityEngine.Debug.Log("[Debug] GetStateList completed, all states added");

            return sl;
        }

        /// <summary>
        /// Get SkillSelection state for upgrade type routing
        /// </summary>
        public FsBattleWave_State GetSkillSelectionState()
        {
            return FindState(typeof(FsBattleWave_UpgradeSkillSelection_State));
        }

        /// <summary>
        /// Get BuffSelection state for upgrade type routing
        /// </summary>
        public FsBattleWave_State GetBuffSelectionState()
        {
            return FindState(typeof(FsBattleWave_UpgradeBuff_State));
        }

        /// <summary>
        /// Get Adventure state for upgrade type routing
        /// </summary>
        public FsBattleWave_State GetAdventureState()
        {
            return FindState(typeof(FsBattleWave_UpgradeAdventure_State));
        }

        /// <summary>
        /// Get Mining state for upgrade type routing
        /// </summary>
        public FsBattleWave_State GetMiningState()
        {
            return FindState(typeof(FsBattleWave_UpgradeMining_State));
        }


        /// <summary>
        /// Get Finish state for upgrade type routing
        /// </summary>
        public FsBattleWave_FinishWave_FinishEvent_State GetFinishState()
        {
            return (FsBattleWave_FinishWave_FinishEvent_State)FindState(typeof(FsBattleWave_FinishWave_FinishEvent_State));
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
}
