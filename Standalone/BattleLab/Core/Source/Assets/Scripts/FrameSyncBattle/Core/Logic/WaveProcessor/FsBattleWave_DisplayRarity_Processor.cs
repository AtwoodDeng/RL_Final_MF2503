using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework.Fsm;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// DisplayRarity Processor
    ///
    /// 在 WaitNext 之后、P10Event 之前运行。
    /// 插入条件（2026-11-29 起）：事件组「显示稀有度升级按钮」=0 强制关 / 1 自动(R3~R6) / 2 强制开；
    /// 不再限定机制，也不再抽 4/5/6（演出显示事件自身稀有度，转盘只展示已抽好事件）。
    ///
    /// 状态转换流程：
    /// WaitAllPlayer → ShowKey_State(WaitUIReply) → RarityDisplay_State(WaitUIReply)
    ///     → Turntable_State(WaitUIReply) → FinishEvent（Confirm_State 历史死状态）
    /// </summary>
    public class FsBattleWave_DisplayRarity_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_WaitAllPlayer_State);
        }

        public override string GetProcessorName()
        {
            return "DisplayRarity";
        }

        override public FsWavePhase GetCurrentPhase()
        {
            if (fsmManager.Fsm.CurrentState is FsBattleWave_WaitUIReply_State)
                return FsWavePhase.Event;
            return base.GetCurrentPhase();
        }

        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();

            var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this, battle);
            var showKey = new FsBattleWave_DisplayRarity_ShowKey_State(this, battle);
            var rarityDisplay = new FsBattleWave_DisplayRarity_RarityDisplay_State(this, battle);
            var turntable = new FsBattleWave_DisplayRarity_Turntable_State(this, battle);
            var confirm = new FsBattleWave_DisplayRarity_Confirm_State(this, battle);
            var finishEvent = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

            waitAllUnit.SetNext(showKey);
            showKey.SetNext(rarityDisplay);
            rarityDisplay.SetNext(turntable);
            turntable.SetNext(finishEvent);
            confirm.SetNext(finishEvent);

            sl.Add(waitAllUnit);
            sl.Add(showKey);
            sl.Add(rarityDisplay);
            sl.Add(turntable);
            sl.Add(confirm);
            sl.Add(finishEvent);

            return sl;
        }

        override public string GetEventBlockKey()
        {
            if (fsmManager.Fsm.CurrentState is FsBattleWave_WaitUIReply_State state)
                return state.GetEventBlockKey();
            return "EventBlock";
        }
    }

    // ─── State 1: ShowKey ─────────────────────────────────────────────

    public class FsBattleWave_DisplayRarity_ShowKey_State : FsBattleWave_WaitUIReply_State
    {
        public FsBattleWave_DisplayRarity_ShowKey_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
            SetEventBlockKey("DisplayRarityShowKey");
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var displayRarityData = Owner.Processor.Data as WaveData_DisplayRarity;
            if (displayRarityData == null)
            {
                Debug.LogWarning("[DisplayRarity_ShowKey] WaveData is not WaveData_DisplayRarity");
                return false;
            }


            var arg = GameEvent.Create<GE_BattlePhase_DisplayRarity_ShowKey>(battle.GetCurrentCmd());
            arg.MechanismType = displayRarityData.MechanismType;
            arg.Rarity = displayRarityData.Rarity;
            arg.EventIndex = displayRarityData.EventIndex;
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            int cmdReturn = cmd.BlockReturn % 100;
        }
    }

    // ─── State 2: RarityDisplay ──────────────────────────────────────

    public class FsBattleWave_DisplayRarity_RarityDisplay_State : FsBattleWave_WaitUIReply_State
    {
        public FsBattleWave_DisplayRarity_RarityDisplay_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
            SetEventBlockKey("DisplayRarityRarityDisplay");
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var displayRarityData = Owner.Processor.Data as WaveData_DisplayRarity;
            if (displayRarityData == null)
            {
                Debug.LogWarning("[DisplayRarity_RarityDisplay] WaveData is not WaveData_DisplayRarity");
                return false;
            }

            var arg = GameEvent.Create<GE_BattlePhase_DisplayRarity_RarityDisplay>(battle.GetCurrentCmd());
            arg.Rarity = displayRarityData.Rarity;
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            int cmdReturn = cmd.BlockReturn % 100;
        }
    }

    // ─── State 3: Turntable ──────────────────────────────────────────

    public class FsBattleWave_DisplayRarity_Turntable_State : FsBattleWave_WaitUIReply_State
    {
        public FsBattleWave_DisplayRarity_Turntable_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
            SetEventBlockKey("DisplayRarityTurntable");
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var displayRarityData = Owner.Processor.Data as WaveData_DisplayRarity;
            if (displayRarityData == null)
            {
                Debug.LogWarning("[DisplayRarity_Turntable] WaveData is not WaveData_DisplayRarity");
                return false;
            }

            var arg = GameEvent.Create<GE_BattlePhase_DisplayRarity_Turntable>(battle.GetCurrentCmd());
            arg.MechanismType = displayRarityData.MechanismType;
            arg.Rarity = displayRarityData.Rarity;
            arg.EventIndex = displayRarityData.EventIndex;
            arg.EventGroupId = displayRarityData.EventGroupId;
            arg.EventScope = displayRarityData.EventScope;
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            int cmdReturn = cmd.BlockReturn % 100;
        }
    }

    // ─── State 4: Confirm ────────────────────────────────────────────

    public class FsBattleWave_DisplayRarity_Confirm_State : FsBattleWave_WaitUIReply_State
    {
        public FsBattleWave_DisplayRarity_Confirm_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
            SetEventBlockKey("DisplayRarityConfirm");
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var displayRarityData = Owner.Processor.Data as WaveData_DisplayRarity;
            if (displayRarityData == null)
            {
                Debug.LogWarning("[DisplayRarity_Confirm] WaveData is not WaveData_DisplayRarity");
                return false;
            }

            var arg = GameEvent.Create<GE_BattlePhase_DisplayRarity_Confirm>(battle.GetCurrentCmd());
            arg.MechanismType = displayRarityData.MechanismType;
            arg.Rarity = displayRarityData.Rarity;
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            int cmdReturn = cmd.BlockReturn % 100;
        }
    }
}
