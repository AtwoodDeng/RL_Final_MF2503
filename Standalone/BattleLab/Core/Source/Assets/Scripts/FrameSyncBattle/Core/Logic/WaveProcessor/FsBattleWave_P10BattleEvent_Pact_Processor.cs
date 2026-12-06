using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework.Fsm;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10战斗事件_Pact Processor
    ///
    /// 流程（按事件 Model 是否为空分支）：
    /// 有 Model: P10EventEnter → WaitAllPlayer → MoveTransition → SpawnSceneEntity → UIPactPage → FinishEvent
    /// 无 Model: P10EventEnter → WaitAllPlayer → MoveStart → UIPactPage → FinishEvent
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Pact_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_P10EventEnter_State);
        }

        public override string GetProcessorName()
        {
            return "P10BattleEvent_Pact";
        }

        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();

            var setting = battle.P10DataService.GetBattleSetting();

            var p10EventEnter = new FsBattleWave_P10EventEnter_State(this, battle);
            var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this, battle);
            var moveTrans = new FsBattleWave_MoveTransition_State(this, battle);
            var moveStart = new FsBattleWave_MoveStart_State(this, battle);
            var spawnSceneEntity = new FsBattleWave_P10BattleEvent_SpawnSceneEntity_State(this, battle);
            var bcUShowInfo = new FsBattleWave_P10BattleEvent_BCUShowInfo_State(this, battle);
            var nextWaveBtnUIReply = new FsBattleWave_NextWaveButtonUIReply_State(this, battle);
            var pact = new FsBattleWave_BattleEventUIPactPage_State(this, battle);
            var resolveSceneEntity = new FsBattleWave_P10BattleEvent_ResolveState(this, battle);
            var finishEvent = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

            nextWaveBtnUIReply.SetEventBlockKey("P10BattleEvent_Pact_NextWaveBtn_Block");
            pact.SetEventBlockKey("P10BattleEvent_Pact_Block");
            resolveSceneEntity.SetHasModel(true);

            // Model 检查: 从 DR EventModel 列读取，为空则走短路径
            var p10Wave = this.Data as WaveData_P10BattleEvent;
            string eventModel = FsBattleWave_P10BattleEvent_SpawnSceneEntity_State.GetEventModel(battle, p10Wave);
            bool hasModel = !string.IsNullOrEmpty(eventModel);

            p10EventEnter.SetNext(waitAllUnit);
            waitAllUnit.SetNext(bcUShowInfo);

            if (hasModel)
            {
                bcUShowInfo.SetNext(moveTrans);
                moveTrans.SetNext(battle, spawnSceneEntity, setting.P10Event_TransitionTime);
                spawnSceneEntity.SetNext(nextWaveBtnUIReply);
                nextWaveBtnUIReply.SetNext(pact);
            }
            else
            {
                bcUShowInfo.SetNext(moveStart);
                moveStart.SetNext(battle, nextWaveBtnUIReply);
                nextWaveBtnUIReply.SetNext(pact);
            }

            if (hasModel)
            {
                pact.SetNext(resolveSceneEntity);
                resolveSceneEntity.SetNext(finishEvent, setting.P10Event_ResultDuration);
            }
            else
            {
                pact.SetNext(finishEvent);
            }

            sl.Add(p10EventEnter);
            sl.Add(waitAllUnit);
            sl.Add(moveTrans);
            sl.Add(moveStart);
            sl.Add(spawnSceneEntity);
            sl.Add(bcUShowInfo);
            sl.Add(nextWaveBtnUIReply);
            sl.Add(pact);
            sl.Add(resolveSceneEntity);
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
    /// P10战斗事件_Pact State —— 弹出 DlgBattleEventUIPactPage UI 并等待玩家选择（Cancel/Confirm）
    ///
    /// BeforePopGameBlock：
    /// 1. 从 WaveData_P10BattleEvent.EventIndex 获取 eventID
    /// 2. 调用 DataService.GetBattleEventPactData(eventID) 获取 FsP10BattleEventPactData
    /// 3. 发送 GE_BattlePhase_BattleEventUIPactPage（携带 PactData）
    ///
    /// AfterResponse：
    /// 1. 根据 returnCode 判断 Cancel(0) / Confirm(1)
    /// </summary>
    public class FsBattleWave_BattleEventUIPactPage_State : FsBattleWave_WaitUIReply_State
    {
        private FsP10BattleEventPactData _cachedPactData;

        public FsBattleWave_BattleEventUIPactPage_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
            if (p10EventWave == null)
            {
                UnityEngine.Debug.LogWarning("[P10BattleEvent_Pact] p10EventWave is null, skip Pact UI");
                return false;
            }

            var eventId = p10EventWave.EventIndex;

            var eventData = battle.P10DataService.DataService.GetBattleEventPactData(eventId);
            if (eventData == null)
            {
                UnityEngine.Debug.LogWarning($"[P10BattleEvent_Pact] eventData is null for eventId={eventId}, skip Pact UI");
                return false;
            }

            _cachedPactData = eventData;

            var mapId = Owner.Processor.GetMapLevelID().Value > 0
                ? Owner.Processor.GetMapLevelID()
                : new MapLevelID(0);

            // 发送 GE_BattlePhase_BattleEventUIPactPage 到 UI
            var arg = GameEvent.Create<GE_BattlePhase_BattleEventUIPactPage>(battle.GetCurrentCmd());
            arg.MapId = mapId;
            arg.EventId = eventId.Value;
            arg.PactData = eventData;
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            int cmdReturn = cmd.BlockReturn % 100;

            // 【事件结算】效果/目标累积（confirm 才有实际效果；cancel 只留一行"拒绝"）
            string settleEffect = string.Empty;
            string settleTargets = P10EventSettleLog.TargetsAll;

            if (cmdReturn == 1 && _cachedPactData != null)
            {
                var skillData = !string.IsNullOrEmpty(_cachedPactData.RewardSkill) ? battle.P10DataService.DataService.GetSkillParameterData(_cachedPactData.RewardSkill) : null;
                var selectedName = !string.IsNullOrEmpty(_cachedPactData.RewardSkill) ? Cfg.Ins.P10BattleSkillParameterData.GetName(_cachedPactData.RewardSkill) : "";
                if (string.IsNullOrEmpty(selectedName) && skillData != null) selectedName = skillData.Name ?? "";
                var info = _cachedPactData.ToP10EventNegInfo();
                if (info != null)
                {
                    info.Desc = BuildSettlementDesc(info.Desc, selectedName);
                }
                P10Ext.ApplyP10BattlePMO(battle, _cachedPactData.NegConfig, info);

                if (skillData != null)
                {
                    List<FsUnitLogic> units = new List<FsUnitLogic>();
                    battle.EntityService.CollectAlivePlayerUnits(units);
                    foreach (var unit in units)
                    {
                        unit.SkillHandler.AddSkillByData(battle,skillData);
                    }
                    settleTargets = P10EventSettleLog.DescribeTargets(units);
                }

                settleEffect = P10EventSettleLog.Join(
                    P10EventSettleLog.DescribePmo(_cachedPactData.NegConfig),
                    P10EventSettleLog.DescribeSkill(_cachedPactData.RewardSkill, selectedName));
            }

            // 触发全局事件触发器（AdventureSelectDone）—— 契约选择完成，确认契约视为冒险/risk 选项
            if (_cachedPactData != null)
            {
                battle.TriggerGlobalEvent(TriggerEntry.AdventureSelectDone, new FsSelectionDoneInfo {
                    Kind = SelectionKind.Adventure,
                    IsAdventureOption = cmdReturn == 1,  // 确认契约 = 冒险选项
                    AdventureId = string.IsNullOrEmpty(_cachedPactData.Key) ? _cachedPactData.Id.ToString() : _cachedPactData.Key });
            }

            // 拒绝契约后继续显示 LeftDesc；签订契约后的 RightDesc 已作为 NegConfig 的红色结算文本展示，不再额外输出蓝色消息。
            if (_cachedPactData != null && cmdReturn == 0)
            {
                var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
                var desc = !string.IsNullOrEmpty(_cachedPactData.LeftDesc) ? _cachedPactData.LeftDesc : _cachedPactData.Desc;

                var showInfoEvt = GameEvent.Create<GE_BattlePhase_P10EventShowInfo>(battle.GetCurrentCmd());
                showInfoEvt.EventTitle = _cachedPactData.EventTitle;
                showInfoEvt.EventDesc = desc;
                showInfoEvt.EventIcon = _cachedPactData.EventIcon;
                showInfoEvt.Rarity = (int)_cachedPactData.Rarity;
                showInfoEvt.MechanismType = p10EventWave != null ? p10EventWave.MechanismType : P10BattleEventMechanismType.Pact;
                showInfoEvt.RaiseToBattle(battle);
                showInfoEvt.Recycle();
            }

            // 【事件结算】Pact 一行摘要：cancel/confirm + 契约效果（NegConfig 属性 + RewardSkill）
            if (_cachedPactData != null)
            {
                var p10WaveForSettle = Owner.Processor.Data as WaveData_P10BattleEvent;
                int settleEventId = p10WaveForSettle != null ? p10WaveForSettle.EventIndex.Value : 0;
                P10EventSettleLog.ReportForWave(battle, Owner.Processor.Data,
                    P10EventSettleLog.MechanismOf(Owner.Processor.Data, "Pact"), settleEventId, _cachedPactData.Key,
                    1, 1,
                    cmdReturn == 1 ? "confirm" : "cancel",
                    cmdReturn == 1 ? settleEffect : "拒绝契约(不结算)",
                    settleTargets,
                    $"negConfig={_cachedPactData.NegConfig.modifiers?.Length ?? 0}条 rewardSkill={_cachedPactData.RewardSkill}");
            }
        }

        /// <summary>
        /// 契约确认后的属性变更面板同时承担“收益 + 代价”的结算说明。
        /// RewardSkill 是直接发到英雄身上的，不会自动生成奖励行，因此必须把实际获得名称写进描述，
        /// 避免玩家只看到 NegConfig 生成的负面属性行，误以为事件没有奖励。
        /// </summary>
        internal static string BuildSettlementDesc(string configuredDesc, string selectedName)
        {
            var desc = configuredDesc ?? string.Empty;
            var safeSelectedName = selectedName ?? string.Empty;

            if (desc.Contains("{selectedName}"))
            {
                return desc.Replace("{selectedName}", safeSelectedName);
            }

            if (string.IsNullOrEmpty(safeSelectedName))
            {
                return desc;
            }

            if (desc.Contains(safeSelectedName))
            {
                return desc;
            }

            var rewardLine = $"获得：<color=#55D9FF>【{safeSelectedName}】</color>";
            return string.IsNullOrEmpty(desc) ? rewardLine : $"{desc}\n{rewardLine}";
        }
    }
}
