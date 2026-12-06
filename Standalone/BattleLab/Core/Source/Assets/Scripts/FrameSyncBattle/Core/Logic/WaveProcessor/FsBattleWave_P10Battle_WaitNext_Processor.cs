using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework.Fsm;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10Battle_WaitNext Processor
    ///
    /// 管理 WaitNext 机制的完整生命周期，在 BattleCommonUI 上激活 BotButton 进行事件交互
    ///
    /// 状态转换流程：
    /// WaitAllPlayer_State → MoveStart_State → WaitNext_State(WaitUIReply)
    ///     → FinishWave_FinishEvent_State
    ///
    /// 说明：
    /// - WaitAllPlayer: 等待所有玩家单位就绪
    /// - MoveStart: 场景移动开始
    /// - WaitNext_State: 通过 BeforePopGameBlock 发送 GE_BattlePhase_WaitNext
    ///   （携带 MapId + P10EventData），AfterResponse 处理响应结果
    /// - FinishWave_FinishEvent: 结束事件波次
    /// </summary>
    public class FsBattleWave_P10Battle_WaitNext_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_WaitAllPlayer_State);
        }

        public override string GetProcessorName()
        {
            return "P10Battle_WaitNext";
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
            var moveTrans = new FsBattleWave_MoveStart_State(this, battle);
            var eventState = new FsBattleWave_P10Battle_WaitNext_State(this, battle);
            var finishEvent = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

            waitAllUnit.SetNext(moveTrans);
            moveTrans.SetNext(battle, eventState);
            eventState.SetNext(finishEvent);

            sl.Add(waitAllUnit);
            sl.Add(moveTrans);
            sl.Add(eventState);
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


    /// <summary>
    /// P10Battle_WaitNext 自定义 WaitUIReply 状态
    ///
    /// BeforePopGameBlock: 获取 MapLevel + P10EventData，发送 GE_BattlePhase_WaitNext 到 UI
    /// AfterResponse: 读取 cmd.BlockReturn 获取 UI 返回结果
    ///
    /// 数据流：WaveData_P10Battle_WaitNext → GE_BattlePhase_WaitNext(MapId, P10EventData)
    ///       → UI（BattleCommonUI → BattleCommonUIBotButton）
    ///       → FsBattleWave_FinishEventArgs → GameBlock → AfterResponse
    /// </summary>
    public class FsBattleWave_P10Battle_WaitNext_State : FsBattleWave_WaitUIReply_State
    {
        public FsBattleWave_P10Battle_WaitNext_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
            SetEventBlockKey("P10BattleWaitNext");
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var randomSeed = Owner.Processor.GetWaveRandomSeed();

            // 获取 MapLevel
            var mapId = Owner.Processor.GetMapLevelID().Value > 0
                ? Owner.Processor.GetMapLevelID()
                : new MapLevelID(0);

            // 从 WaveData_P10Battle_WaitNext 读取包裹的 P10 事件信息
            var waitNextData = battle.CurrentWaveData as WaveData_P10Battle_WaitNext;
            var p10Data = waitNextData?.P10EventData;

            // 发送 GE_BattlePhase_WaitNext 到 UI
            var arg = GameEvent.Create<GE_BattlePhase_WaitNext>(battle.GetCurrentCmd());
            arg.MapId = mapId;
            arg.P10EventData = p10Data;
            arg.RaiseToBattle(battle);
            arg.Recycle();

#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle, $"★★★【进入波次】{battle.CurrentWaveData?.WaveIndex}/{battle.ProcessorHelper?.TotalWave}  类型: {GetWaveTypeChinese(battle.CurrentWaveData?.WaveType)}  MapId: {mapId.Value}  EventIndex: {p10Data?.EventIndex.Value}  Mechanism: {p10Data?.MechanismType}", BattleLogType.BattlePhase);
#endif

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            int cmdReturn = cmd.BlockReturn % 100;
        }

#if UNITY_EDITOR
        private static string GetWaveTypeChinese(FsBattleWaveType? waveType) => waveType switch
        {
            FsBattleWaveType.Enemies => "敌人波次",
            FsBattleWaveType.System => "系统",
            FsBattleWaveType.Events => "事件",
            FsBattleWaveType.Upgrade => "升级",
            FsBattleWaveType.AfterBattleDrop => "战后掉落",
            FsBattleWaveType.ClickGambleBeforeBattle => "战前赌博",
            FsBattleWaveType.P10Event => "P10事件",
            FsBattleWaveType.RollNext => "掷骰",
            FsBattleWaveType.WaitNext => "等待下一波",
            FsBattleWaveType.Debug => "调试",
            _ => waveType?.ToString() ?? "未知",
        };
#endif
    }
}
