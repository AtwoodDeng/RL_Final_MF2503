using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework.Fsm;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10战斗事件_Loot Processor
    ///
    /// 流程（按事件 Model 是否为空分支）：
    /// 有 Model: P10EventEnter → WaitAllPlayer → BCUShowInfo → MoveTransition → SpawnSceneEntity → Experience → ResolveSceneEntity → Result → FinishEvent
    /// 无 Model: P10EventEnter → WaitAllPlayer → MoveStart → Result → FinishEvent
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Loot_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_P10EventEnter_State);
        }

        public override string GetProcessorName()
        {
            return "P10BattleEvent_Loot";
        }

        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();

            var p10EventEnter = new FsBattleWave_P10EventEnter_State(this, battle);
            var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this, battle);
            var moveTrans = new FsBattleWave_MoveTransition_State(this, battle);
            var moveStart = new FsBattleWave_MoveStart_State(this, battle);
            var spawnSceneEntity = new FsBattleWave_P10BattleEvent_SpawnSceneEntity_State(this, battle);
            var bcUShowInfo = new FsBattleWave_P10BattleEvent_BCUShowInfo_State(this, battle);
            var experience = new FsBattleWave_P10BattleEvent_Loot_Experience_State(this, battle);
            var resolveSceneEntity = new FsBattleWave_P10BattleEvent_ResolveState(this, battle);
            var result = new FsBattleWave_P10BattleEvent_Loot_Result_State(this, battle);
            var finishEvent = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

            resolveSceneEntity.SetHasModel(true);

            var setting = battle.P10DataService.GetBattleSetting();

            // Model 检查: 从 DR EventModel 列读取，为空则走短路径
            var p10Wave = this.Data as WaveData_P10BattleEvent;
            string eventModel = FsBattleWave_P10BattleEvent_SpawnSceneEntity_State.GetEventModel(battle, p10Wave);
            bool hasModel = !string.IsNullOrEmpty(eventModel);

            p10EventEnter.SetNext(waitAllUnit);

            if (hasModel)
            {
                // 长路径: 展示 Desc → 场景过渡 → 生成 Model → 体验 → 清理 Model → 展示结果 → 结束
                waitAllUnit.SetNext(bcUShowInfo);
                bcUShowInfo.SetNext(moveTrans);
                moveTrans.SetNext(battle, spawnSceneEntity, setting.P10Event_TransitionTime);
                spawnSceneEntity.SetNext(experience);
                experience.SetNext(resolveSceneEntity);
                resolveSceneEntity.SetNext(result, 0.05f);
            }
            else
            {
                // 短路径: EventModel 为空时不显示 Desc，直接进入结果表现。
                waitAllUnit.SetNext(moveStart);
                moveStart.SetNext(battle, result);
            }

            // 展示结果（P10Event_ResultDuration 秒），最少 0.05s 防止跳帧
            result.SetNext(finishEvent, Mathf.Max(0.05f, setting.P10Event_ResultDuration));

            sl.Add(p10EventEnter);
            sl.Add(waitAllUnit);
            sl.Add(moveTrans);
            sl.Add(moveStart);
            sl.Add(spawnSceneEntity);
            sl.Add(bcUShowInfo);
            sl.Add(experience);
            sl.Add(resolveSceneEntity);
            sl.Add(result);
            sl.Add(finishEvent);

            return sl;
        }

        override public string GetEventBlockKey()
        {
            return "EventBlock";
        }
    }

    /// <summary>
    /// Loot 体验阶段
    ///
    /// OnEnter：发送 GE_BattlePhase_LootExperience（→ GEV_SystemMessage 弹 Title+Desc 提示），缓存 LootData
    /// 期间：UI 上展示 Title+Desc，玩家在场景中观察 LootModel
    /// OnLeave：持续 Duration 后切走
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Loot_Experience_State : FsBattleWave_State
    {
        private FsP10BattleEventLootData _cachedLootData;
        private FsBattleTimerCondition<FsBattleWave_P10BattleEvent_Loot_Experience_State> _timerCondition;

        public FsBattleWave_P10BattleEvent_Loot_Experience_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            _cachedLootData = GetCurrentLootData(battle);
            if (_cachedLootData == null)
            {
                Debug.LogWarning("[P10BattleEvent_Loot_Experience] no LootData, skip experience event");
            }
            else
            {
                // var evt = GameEvent.Create<GE_BattlePhase_LootExperience>(battle.GetCurrentCmd());
                // evt.LootData = _cachedLootData;
                // evt.RaiseToBattle(battle);
                // evt.Recycle();

                if (_timerCondition != null)
                {
                    _timerCondition.duration = Mathf.Max(0.05f, _cachedLootData.Duration);
                }
            }
            base.OnEnter(fsm);
        }

        public void SetNext(FsBattleWave_State next)
        {
            _timerCondition = new FsBattleTimerCondition<FsBattleWave_P10BattleEvent_Loot_Experience_State>(this, 0.05f);
            AddCondition(_timerCondition, next);
        }

        protected override void OnLeave(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm, bool isShutdown)
        {
            base.OnLeave(fsm, isShutdown);
        }

        private FsP10BattleEventLootData GetCurrentLootData(FsBattleLogic battle)
        {
            var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
            if (p10EventWave == null)
                return null;
            return battle.DataService.GetBattleEventLootData(p10EventWave.EventIndex);
        }
    }

    /// <summary>
    /// Loot 结果阶段 —— Loot 实际生效 + 结果展示
    ///
    /// OnEnter:
    ///   1) ApplyLootResult 把 Loot 的真实效果应用到战场
    ///   2) Property 类型 → 发 GE_BattlePhase_LootResult 通知 UI 展示
    /// 持续：BattleSetting.P10Event_ResultDuration 秒
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Loot_Result_State : FsBattleWave_State
    {
        private FsP10BattleEventLootData _cachedLootData;

        public FsBattleWave_P10BattleEvent_Loot_Result_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            _cachedLootData = GetCurrentLootData(battle);
            if (_cachedLootData == null)
            {
                Debug.LogWarning("[P10BattleEvent_Loot_Result] no LootData, skip result event");
            }
            else
            {
                // 把 Loot 效果真实应用到战场
                //   Property → ApplyPropertyModifierConfig 内部发 GE_BattlePhase_PropertyBuff → UI 播报
                //   ItemDrop → ApplyDropItem 内部发 GE_BattlePhase_ApplyDropItem → UI 播报
                ApplyLootResult(battle, _cachedLootData);
            }
            base.OnEnter(fsm);
        }

        private void ApplyLootResult(FsBattleLogic battle, FsP10BattleEventLootData lootData)
        {
            if (lootData == null) return;

            // 事件行 Id 在数据表里是 long，6001/6101 批次的 10 位 Id 会超过 int 上限；
            // 波次/UI/奖励存证沿用 BattleWaveEventID 的 int 口径（与 FsBattleDataService 的
            // 「截断 int → 原始 long Id」反查表一致），不能用 checked 转换，否则会抛 OverflowException。
            int eventId = ResolveEventIdInt(lootData.Id);
            LegacyRewardEvidence.Record(battle,Owner.Processor.Data,eventId,4);
            var randSeed = Owner.Processor.GetWaveRandomSeed();

            // 【事件结算】效果摘要（一行一次结算）：按 ConfigType 累积，结束后统一输出
            string settleEffect = string.Empty;
            string settleTargets = P10EventSettleLog.TargetsAll;
            string settleDetail = $"configType={lootData.ConfigType}({(int)lootData.ConfigType})";

            switch (lootData.ConfigType)
            {
                case LootConfigType.Property:
                    {
                        if (lootData.Config.IsNotNull()
                            && lootData.Config.modifiers != null
                            && lootData.Config.modifiers.Length > 0)
                        {
                            var info = lootData.ToP10EventRewardInfo();
                            P10Ext.ApplyP10BattlePMO(battle, lootData.Config, info);
                            settleEffect = P10EventSettleLog.DescribePmo(lootData.Config);

                            // 团队经验在公共事件结束状态统一结算，等待本事件结果展示完成。
                        }
                        break;
                    }
                case LootConfigType.ItemDrop:
                    {
                        if (lootData.DropId <= 0)
                            break;
                        var ap = battle.DataService.GetEventObjPoint();
                        var dropInfo = lootData.ToP10EventRewardInfo();
                        P10Ext.ApplyDropItemsWithFlyIn(battle,lootData.DropId.ToString(),randSeed,dropInfo,ap.Position,0.5f,lootData.HasModel);
                        // 掉落池未在本层展开（物品由 ApplyDropItemsWithFlyIn 内部按 dropId+seed 解析），故只记 dropId
                        settleEffect = P10EventSettleLog.DescribeDrop(lootData.DropId);
                        settleDetail += $" dropId={lootData.DropId}";
                        break;
                    }
                case LootConfigType.Damage:
                    {
                        // [DMG] 对友方全队作用：每个存活友方单位各受一次伤害/回血，并显示结果信息
                        P10Ext.ApplyP10BattleDMG(battle, lootData.DmgConfig, lootData.ToP10EventRewardInfo(), true);
                        settleEffect = P10EventSettleLog.DescribeDmg(lootData.DmgConfig);
                        break;
                    }
            }

            // 【事件结算】Loot 无选择（拾取即结算），choice 固定 pickup；轮次固定 1/1
            P10EventSettleLog.ReportForWave(battle, Owner.Processor.Data,
                P10EventSettleLog.MechanismOf(Owner.Processor.Data, "Loot"),
                eventId, lootData.Key,
                1, 1, "pickup", settleEffect, settleTargets, settleDetail);
        }

        public void SetNext(FsBattleWave_State next, float duration)
        {
            AddCondition(new FsBattleTimerCondition<FsBattleWave_P10BattleEvent_Loot_Result_State>(
                this, Mathf.Max(0.05f, duration)), next);
        }

        private FsP10BattleEventLootData GetCurrentLootData(FsBattleLogic battle)
        {
            var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
            if (p10EventWave == null)
                return null;
            return battle.DataService.GetBattleEventLootData(p10EventWave.EventIndex);
        }

        /// <summary>
        /// 取运行时口径的事件 Id（int）：优先用波次上选中的事件 Id；取不到时按 long→int 截断。
        /// 10 位事件 Id 超过 int.MaxValue，用 checked 转换会抛 OverflowException。
        /// </summary>
        private int ResolveEventIdInt(long rowId)
        {
            if (Owner.Processor.Data is WaveData_P10BattleEvent p10Wave)
                return p10Wave.EventIndex.Value;
            return unchecked((int)rowId);
        }
    }
}
