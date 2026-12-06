using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework.Fsm;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10战斗事件_Mining Processor —— 管理 DlgBattleEventUIMiningPage 的完整生命周期
    ///
    /// 流程（按事件 Model 是否为空分支）：
    /// 有 Model: P10EventEnter → WaitAllPlayer → MoveTransition → SpawnSceneEntity → MiningState(WaitUIReply) → FinishEvent
    /// 无 Model: P10EventEnter → WaitAllPlayer → MoveStart → MiningState(WaitUIReply) → FinishEvent
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Mining_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_P10EventEnter_State);
        }

        public override string GetProcessorName()
        {
            return "P10BattleEvent_Mining";
        }

        public override FsWavePhase GetCurrentPhase()
        {
            if (fsmManager.Fsm.CurrentState is FsBattleWave_WaitUIReply_State)
                return FsWavePhase.Event;
            return base.GetCurrentPhase();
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
            var miningState = new FsBattleWave_P10BattleEvent_Mining_State(this, battle);
            var miningResultState = new FsBattleWave_P10BattleEvent_Mining_Result_State(this, battle);
            var resolveSceneEntity = new FsBattleWave_P10BattleEvent_ResolveState(this, battle);
            var finishEvent = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

            nextWaveBtnUIReply.SetEventBlockKey("P10BattleEvent_Mining_NextWaveBtn_Block");
            miningState.SetEventBlockKey("P10BattleEvent_Mining_Block");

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
                nextWaveBtnUIReply.SetNext(miningState);
            }
            else
            {
                bcUShowInfo.SetNext(moveStart);
                moveStart.SetNext(battle, nextWaveBtnUIReply);
                nextWaveBtnUIReply.SetNext(miningState);
            }

            miningState.SetNext(miningResultState);

            if (hasModel)
            {
                miningResultState.SetNext(resolveSceneEntity, setting.P10Event_ResultDuration);
                resolveSceneEntity.SetNext(finishEvent, setting.P10Event_ResultDuration);
            }
            else
            {
                miningResultState.SetNext(finishEvent, setting.P10Event_ResultDuration);
            }

            sl.Add(p10EventEnter);
            sl.Add(waitAllUnit);
            sl.Add(moveTrans);
            sl.Add(moveStart);
            sl.Add(spawnSceneEntity);
            sl.Add(bcUShowInfo);
            sl.Add(nextWaveBtnUIReply);
            sl.Add(miningState);
            sl.Add(miningResultState);
            sl.Add(resolveSceneEntity);
            sl.Add(finishEvent);
            return sl;
        }

        public override string GetEventBlockKey()
        {
            if (fsmManager.Fsm.CurrentState is FsBattleWave_WaitUIReply_State state)
                return state.GetEventBlockKey();
            return "P10BattleEvent_Mining_Block";
        }
    }

    /// <summary>
    /// P10战斗事件_Mining State —— 弹出 DlgBattleEventUIMiningPage 并等待玩家响应
    ///
    /// BeforePopGameBlock: 获取 MiningData，生成挖掘序列（成功/暴击/物品），发送 GE_BattlePhase_BattleEventUIMiningPage 到 UI
    /// AfterResponse: 读取 cmd.BlockReturn，把成功格子的物品加入掉落缓存
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Mining_State : FsBattleWave_WaitUIReply_State
    {
#if UNITY_EDITOR
        public static bool EditorForceFirstBombOnce { get; set; }
#endif

        private FsP10BattleEventMiningData _cachedMiningData;

        public float MiningRate { get; private set; }
        public float MiningLuckyBounces { get; private set; }
        public float MiningCritRate { get; private set; }
        public float MiningCritLuckyBounces { get; private set; }
        public int MiningMinCount { get; private set; }

        public FsBattleWave_P10BattleEvent_Mining_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
            SetEventBlockKey("P10BattleEvent_Mining_Block");
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var randomSeed = Owner.Processor.GetWaveRandomSeed();

            // 获取 MapLevel 和 EventID
            var mapId = Owner.Processor.GetMapLevelID().Value > 0
                ? Owner.Processor.GetMapLevelID()
                : new MapLevelID(0);
            var eventId = new BattleWaveEventID(0);

            var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
            if (p10EventWave != null)
            {
                eventId = p10EventWave.EventIndex;
            }

            // 获取 MiningData
            var miningData = battle.DataService.GetBattleEventMiningData(eventId);
            _cachedMiningData = miningData;
            var rarity = miningData != null ? miningData.Rarity : BattleRarity.Common;

            // 生成挖掘序列（成功/暴击）
            var (successList, critList) = GenerateMiningSequence(battle, rarity, randomSeed);

            // 生成挖掘物品序列（根据成功序列从挖掘奖励池随机抽取）
            var (itemIdList, itemCountList) = GenerateMiningItem(battle, successList, critList, rarity, randomSeed);

            // 缓存物品序列（供 Result State 读取）
            BattleEventUtility.UpdateMiningItemCache(itemIdList, itemCountList);

            // 发送 GE_BattlePhase_BattleEventUIMiningPage 到 UI
            var arg = GameEvent.Create<GE_BattlePhase_BattleEventUIMiningPage>(battle.GetCurrentCmd());
            arg.MapId = mapId;
            arg.EventId = eventId;
            arg.MiningData = miningData;
            arg.successList = successList;
            arg.critList = critList;
            arg.rarity = (int)rarity;
            arg.itemIdList = itemIdList;
            arg.itemCountList = itemCountList;
            arg.miningRate = MiningRate;
            arg.miningLuckyBouncs = MiningLuckyBounces;
            arg.miningCritRate = MiningCritRate;
            arg.mingingCritLuckyBouncs = MiningCritLuckyBounces;
            arg.miningMinCount = MiningMinCount;
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            int clickedIndex = cmd.BlockReturn % 100;
            // 掉落应用与展示已移至 FsBattleWave_P10BattleEvent_Mining_Result_State
        }

        private (List<bool> successList, List<bool> critList) GenerateMiningSequence(FsBattleLogic battle, BattleRarity rarity, int randomSeed)
        {
            var setting = battle.P10DataService.GetBattleSetting();
            var rarityIndex = P10Ext.RarityToIndex(rarity);
            int minCount = setting.MiningMinCount[rarityIndex];
            int maxCount = setting.MiningMaxCount[rarityIndex];
            float miningRate = P10Ext.GetMiningRate(battle, rarity);
            float critRate = P10Ext.GetMiningCrit(battle, rarity);
            MiningLuckyBounces = P10Ext.GetMiningLuckyBonus(battle, rarity);
            MiningCritLuckyBounces = P10Ext.GetMiningCritLuckyBonus(battle, rarity);
            MiningRate = miningRate;
            MiningCritRate = critRate;
            MiningMinCount = minCount;


            var random = new System.Random(randomSeed);
            int totalSlots = maxCount;

            var successList = new List<bool>(totalSlots);
            var critList = new List<bool>(totalSlots);

            bool chainBroken = false;

            for (int i = 0; i < totalSlots; i++)
            {
                bool isSuccess = false;

                if (i < minCount)
                {
                    // Guaranteed successes for first minCount slots
                    isSuccess = true;
                }
                else if (!chainBroken)
                {
                    // After minCount, each slot has miningRate chance
                    float roll = (float)random.NextDouble();
                    isSuccess = roll < miningRate;
                    if (!isSuccess)
                    {
                        chainBroken = true; // Once fail, all subsequent are false
                    }
                }

                bool isCrit = false;
                if (isSuccess)
                {
                    float critRoll = (float)random.NextDouble();
                    isCrit = critRoll < critRate;
                }

                successList.Add(isSuccess);
                critList.Add(isCrit);
            }

#if UNITY_EDITOR
            if (EditorForceFirstBombOnce && successList.Count > 0)
            {
                EditorForceFirstBombOnce = false;
                for (int i = 0; i < successList.Count; i++) { successList[i] = false; critList[i] = false; }
                UnityEngine.Debug.LogWarning("[P10BattleEvent_Mining][EditorDebug] 已强制本次挖矿首格触雷，用于测试无奖励 ResultDesc1。");
            }
#endif

            return (successList, critList);
        }

        private (List<int> itemIdList, List<int> itemCountList) GenerateMiningItem(
            FsBattleLogic battle, List<bool> successList, List<bool> critList, BattleRarity rarity, int randomSeed)
        {
            var random = new System.Random(randomSeed);
            var itemIdList = new List<int>(successList.Count);
            var itemCountList = new List<int>(successList.Count);
            for (int i = 0; i < successList.Count; i++)
            {
                if (!successList[i])
                {
                    itemIdList.Add(0);
                    itemCountList.Add(0);
                    continue;
                }

                var isCrit = critList[i];

                // 奖励组改读 Mining 表（MapLevel.MiningReward/MiningCritReward 已废弃并将删除列）；
                // 事件数据缺失或该列为 0 时由 P10Ext 回落默认组（1001/1002）。
                int rewardGroupIndex = 0;
                if (_cachedMiningData != null)
                {
                    rewardGroupIndex = isCrit ? _cachedMiningData.MiningCritReward : _cachedMiningData.MiningReward;
                }

                var selectedItem = P10Ext.WeightedPickMiningItem(battle, rewardGroupIndex, rarity, isCrit, random);
                itemIdList.Add(selectedItem.itemId);
                itemCountList.Add(selectedItem.count);
            }
            return (itemIdList, itemCountList);
        }
    }

    /// <summary>
    /// P10战斗事件_Mining 结果阶段 —— 应用掉落 + 发送飞入事件展示获得物品
    ///
    /// OnEnter: 从缓存读取物品列表，应用掉落，发送 GE_BattlePhase_ApplyDropItem（飞入动画 + 聊天流消息）
    /// 持续 P10Event_ResultDuration 秒后切走
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Mining_Result_State : FsBattleWave_State
    {
        public FsBattleWave_P10BattleEvent_Mining_Result_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            var randomSeed = Owner.Processor.GetWaveRandomSeed();

            var eventId = new BattleWaveEventID(0);
            var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
            if (p10EventWave != null)
            {
                eventId = p10EventWave.EventIndex;
            }

            var miningData = battle.DataService.GetBattleEventMiningData(eventId);

            // 从缓存读取物品列表：有实际奖励走 ResultDesc；从开始到结束完全没有奖励走 ResultDesc1。
            BattleEventUtility.TryGetMiningItemFromCache(out var itemIdList, out var itemCountList);
            BattleEventUtility.TryGetMiningSequenceFromCache(out var success, out var critical);
            int earned=0,crits=0;for(int i=0;itemIdList!=null&&i<itemIdList.Count;i++)if(itemIdList[i]>0&&itemCountList!=null&&i<itemCountList.Count&&itemCountList[i]>0){earned++;if(critical!=null&&i<critical.Count&&critical[i])crits++;}
            LegacyRewardEvidence.Record(battle,Owner.Processor.Data,eventId.Value,7,earned,crits);
            var items = new List<FsBattleItem>();
            if (itemIdList != null)
            {
                for (int i = 0; i < itemIdList.Count; i++)
                {
                    if (itemIdList[i] <= 0 || itemCountList == null || i >= itemCountList.Count || itemCountList[i] <= 0) continue;
                    items.Add(new FsBattleItem(itemIdList[i], itemCountList[i]));
                }
            }

            if (items.Count > 0)
            {
                var info = new P10EventInfo
                {
                    Key = miningData?.Key ?? "",
                    Title = miningData?.EventTitle ?? "",
                    Desc = !string.IsNullOrEmpty(miningData?.ResultDesc) ? miningData.ResultDesc : miningData?.Desc ?? "",
                    Icon = miningData?.Icon ?? "",
                };

                var startPos = battle.DataService.GetEventObjPoint().Position;
                P10Ext.ApplyDropItemListWithFlyIn(battle, items, randomSeed, info, startPos, 0.5f, miningData?.HasModel ?? false);
            }
            else
            {
                var evt = GameEvent.Create<GE_BattlePhase_ApplyDropItem>(battle.GetCurrentCmd());
                evt.Title = miningData?.EventTitle ?? "";
                evt.Desc = !string.IsNullOrEmpty(miningData?.ResultDesc1) ? miningData.ResultDesc1 : miningData?.Desc ?? "";
                evt.Items = new List<ItemInfo>();
                evt.DisplayData = new List<ObtainItemDisplayData>();
                evt.ShowFly = false;
                evt.RaiseToBattle(battle);
                evt.Recycle();
            }

            // 【事件结算】Mining：成功/暴击格数 + 实际奖励（点哪一格不改变结果，故 choice=pickup）
            int totalSlots = success != null ? success.Count : (itemIdList != null ? itemIdList.Count : 0);
            P10EventSettleLog.ReportForWave(battle, Owner.Processor.Data,
                P10EventSettleLog.MechanismOf(Owner.Processor.Data, "Mining"), eventId.Value, miningData?.Key,
                1, 1,
                "pickup",
                P10EventSettleLog.Join(
                    $"成功={earned}格",
                    $"暴击={crits}格",
                    items.Count > 0 ? P10EventSettleLog.DescribeDropItems(items) : "掉落: 无"),
                P10EventSettleLog.TargetsAll,
                $"总格数={totalSlots} 格子={(itemIdList != null ? itemIdList.Count : 0)}");

            base.OnEnter(fsm);
        }

        public void SetNext(FsBattleWave_State next, float duration)
        {
            AddCondition(new FsBattleTimerCondition<FsBattleWave_P10BattleEvent_Mining_Result_State>(
                this, Mathf.Max(0.05f, duration)), next);
        }
    }
}
