using System;
using System.Collections.Generic;
using System.Linq;
using Game.Hotfix;
using GameFramework.Fsm;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10战斗事件_Scout Processor —— 管理 DlgBattleEventUIScoutPage 的完整生命周期
    ///
    /// 流程（按事件 Model 是否为空分支）：
    /// 有 Model: P10EventEnter → WaitAllPlayer → MoveTransition → SpawnSceneEntity → ScoutState(WaitUIReply) → FinishEvent
    /// 无 Model: P10EventEnter → WaitAllPlayer → MoveStart → ScoutState(WaitUIReply) → FinishEvent
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Scout_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_P10EventEnter_State);
        }

        public override string GetProcessorName()
        {
            return "P10BattleEvent_Scout";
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
            var scoutState = new FsBattleWave_BattleEventUIScoutPage_State(this, battle);
            var resolveSceneEntity = new FsBattleWave_P10BattleEvent_ResolveState(this, battle);
            var finishEvent = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

            nextWaveBtnUIReply.SetEventBlockKey("P10BattleEvent_Scout_NextWaveBtn_Block");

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
                nextWaveBtnUIReply.SetNext(scoutState);
            }
            else
            {
                bcUShowInfo.SetNext(moveStart);
                moveStart.SetNext(battle, nextWaveBtnUIReply);
                nextWaveBtnUIReply.SetNext(scoutState);
            }

            if (hasModel)
            {
                scoutState.SetNext(resolveSceneEntity);
                resolveSceneEntity.SetNext(finishEvent, setting.P10Event_ResultDuration);
            }
            else
            {
                scoutState.SetNext(finishEvent);
            }

            sl.Add(p10EventEnter);
            sl.Add(waitAllUnit);
            sl.Add(moveTrans);
            sl.Add(moveStart);
            sl.Add(spawnSceneEntity);
            sl.Add(bcUShowInfo);
            sl.Add(nextWaveBtnUIReply);
            sl.Add(scoutState);
            sl.Add(resolveSceneEntity);
            sl.Add(finishEvent);
            return sl;
        }

        public override string GetEventBlockKey()
        {
            if (fsmManager.Fsm.CurrentState is FsBattleWave_WaitUIReply_State state)
                return state.GetEventBlockKey();
            return "P10BattleEvent_Scout_Block";
        }
    }


    
    /// <summary>
    /// P10战斗事件_Scout State (RepeatUIReply) —— 每轮独立阻塞，成功奖励延迟统一结算
    ///
    /// BeforePopGameBlock：
    /// 1. 首轮(index==0): 获取 ScoutData，预生成成功队列存入 BattleEventUtility 缓存，设置 MaxRepeatCount
    /// 2. 每轮: 发送 GE_BattlePhase_BattleEventUIScoutPage（携带 RoundIndex），UI 从缓存读取本轮结果
    ///
    /// AfterResponse：
    /// 1. 根据 returnCode 判断 Cancel(0) 或 Confirm(1)
    /// 2. Cancel: 统一结算前 index 轮奖励后退出
    /// 3. Confirm+Success: 不立即发放；若为最后一轮（全部成功走完）则统一结算全部
    /// 4. Confirm+Failure: 先统一结算前 index 轮奖励，再调用 ApplyScoutRisk，退出
    /// </summary>
    public class FsBattleWave_BattleEventUIScoutPage_State : FsBattleWave_RepeatUIReply_State
    {
        private readonly Dictionary<int, BattleSkillSelectionItem> _skillRewards = new Dictionary<int, BattleSkillSelectionItem>();

        private BattleSkillSelectionItem PrepareSkillReward(FsBattleLogic battle, int roundIndex)
        {
            if (_cachedScoutData.RewardConfigType != ScoutRewardConfigType.SkillSelection) return null;
            if (_skillRewards.TryGetValue(roundIndex, out var cached)) return cached;
            var config = _cachedScoutData.RewardSkillObtainConfig;
            if (config == null || config.IsNull()) return null;
            int seed = unchecked(Owner.Processor.GetWaveRandomSeed() + (roundIndex + 1) * _cachedScoutData.RandSeedOffset + 4079);
            var candidates = P10Ext.GetSkillObtainCandidates(battle, config, (int)_cachedScoutData.Rarity, seed, -1);
            // 前轮已预留的卡不再参与抽取，防止结算前重复承诺同一张卡。
            if (candidates != null)
                candidates.RemoveAll(candidate => candidate == null || _skillRewards.Values.Any(previous =>
                    previous != null && previous.SkillSelectionKey == candidate.SkillSelectionKey
                    && previous.characterId == candidate.characterId));
            var selected = candidates != null && candidates.Count > 0
                ? candidates[new System.Random(unchecked(seed + 7)).Next(candidates.Count)] : null;
            _skillRewards[roundIndex] = selected;
            return selected;
        }
#if UNITY_EDITOR
        private static bool s_EditorOverrideNextScout;
        private static int s_EditorOverridePosibility = -1;
        private static int s_EditorOverrideCount = -1;
        private static int s_EditorForceFailureRound = -1;

        public static void EditorConfigureNextScout(int posibility, int count, int forceFailureRound)
        {
            s_EditorOverrideNextScout = true;
            s_EditorOverridePosibility = posibility;
            s_EditorOverrideCount = count;
            s_EditorForceFailureRound = forceFailureRound;
        }

        public static void EditorClearNextScoutOverride()
        {
            s_EditorOverrideNextScout = false;
            s_EditorOverridePosibility = -1;
            s_EditorOverrideCount = -1;
            s_EditorForceFailureRound = -1;
        }
#endif

        private FsP10BattleEventScoutData _cachedScoutData;
        private int _eventIdValue;

        /// <summary>最近一次奖励统一结算的摘要（供【事件结算】行使用；无奖励时为空串）</summary>
        private string _settleFlushSummary = string.Empty;

        /// <summary>最近一次风险结算/风险插战的摘要（供【事件结算】行使用；未触发时为空串）</summary>
        private string _settleRiskSummary = string.Empty;

        public FsBattleWave_BattleEventUIScoutPage_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
            SetEventBlockKey("P10BattleEvent_Scout_Block");
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            // 首轮：获取数据 + 生成成功队列 + 设置重复次数
            if (index == 0)
            {
                _skillRewards.Clear();
                var eventId = new BattleWaveEventID(0);
                var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
                if (p10EventWave != null)
                {
                    eventId = p10EventWave.EventIndex;
                }
                _eventIdValue = eventId.Value;

                var scoutData = battle.P10DataService.DataService.GetBattleEventScoutData(eventId);

                _cachedScoutData = scoutData;

                // 预生成成功队列，使用与按钮提示相同的逐轮风险计算。
                int count = scoutData.Count;
                int posibility = scoutData.Posibility;
                int forceFailureRound = -1;
#if UNITY_EDITOR
                if (s_EditorOverrideNextScout)
                {
                    if (s_EditorOverridePosibility >= 0) posibility = UnityEngine.Mathf.Clamp(s_EditorOverridePosibility, 0, 1000);
                    if (s_EditorOverrideCount > 0) count = UnityEngine.Mathf.Clamp(s_EditorOverrideCount, 1, 6);
                    forceFailureRound = s_EditorForceFailureRound >= 0 ? UnityEngine.Mathf.Clamp(s_EditorForceFailureRound, 0, count - 1) : -1;
                    UnityEngine.Debug.LogWarning($"[BattleEventUIScoutPage][EditorDebug] Override Scout: Posibility={posibility}, Count={count}, ForceFailureRound={forceFailureRound}");
                    EditorClearNextScoutOverride();
                }
#endif
                // 同步编辑器覆盖值，保证提示与实际判定使用同一份概率。
                scoutData.Posibility = posibility;
                var random = new System.Random(p10EventWave.RandSeed);
                var successQueue = new System.Collections.Generic.List<bool>(count);
                bool isSuccess = true;
                for (int i = 0; i < count; i++)
                {
                    int roundSuccessProbability = 1000 - scoutData.GetRiskProbability(i);
                    bool success = forceFailureRound >= 0 ? i < forceFailureRound : random.Next(0, 1000) < roundSuccessProbability;
                    isSuccess &= success;
                    successQueue.Add(isSuccess);
                }

                // 保存到 BattleEventUtility 缓存（供 UI 和 AfterResponse 读取）
                BattleEventUtility.UpdateScoutSequenceCache(successQueue);
                MaxRepeatCount = count;

            }

            // 每轮：发送 GE 事件携带 RoundIndex，UI 从缓存读取本轮结果
            var mapId = Owner.Processor.GetMapLevelID().Value > 0
                ? Owner.Processor.GetMapLevelID()
                : new MapLevelID(0);

            var arg = GameEvent.Create<GE_BattlePhase_BattleEventUIScoutPage>(battle.GetCurrentCmd());
            arg.MapId = mapId;
            arg.EventId = _eventIdValue;
            arg.ScoutData = _cachedScoutData;
            var roundResults = BattleEventUtility.GetScoutSequenceCache();
            arg.SkillReward = roundResults != null && index < roundResults.Count && roundResults[index]
                ? PrepareSkillReward(battle, index) : null;
            arg.RandSeed = Owner.Processor.GetWaveRandomSeed();
            arg.RoundIndex = index;
            arg.RaiseToBattle(battle);
            arg.Recycle();


            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            int action = cmd.BlockReturn % 100; // 0=Cancel, 1=Confirm

            _settleFlushSummary = string.Empty;
            _settleRiskSummary = string.Empty;

            var successQueue = BattleEventUtility.GetScoutSequenceCache();
            if (successQueue == null || successQueue.Count == 0)
            {
                UnityEngine.Debug.LogWarning("[BattleEventUIScoutPage] successQueue is empty, skip reward/risk");
                return;
            }

            if (index >= successQueue.Count)
            {
                UnityEngine.Debug.LogWarning($"[BattleEventUIScoutPage] index {index} out of range (max={successQueue.Count})");
                return;
            }

            bool isLastRound = index >= MaxRepeatCount - 1;

            if (action == 0)
            {
                // Cancel: 玩家停止探索，本轮不结算，统一结算前 index 轮奖励后退出
                FlushScoutRewards(battle, index);
                TriggerAdventureDone(battle, false);
                index = MaxRepeatCount - 1; // NextState 自增后触发退出
                ReportSettle(battle, "cancel", "本轮=取消");
                return;
            }

            // action == 1 (Confirm)
            bool isSuccess = successQueue[index];
            if (isSuccess)
            {
                // 成功：不立即发放；若已是最后一轮（全部成功走完），一次性结算全部
                if (isLastRound)
                {
                    FlushScoutRewards(battle, index + 1);
                    TriggerAdventureDone(battle, false);
                    ReportSettle(battle, "confirm", "本轮=成功(末轮)");
                }
                else
                {
                    ReportSettle(battle, "confirm", "本轮=成功(奖励延后)");
                }
            }
            else
            {
                // 失败(Risk)：先统一结算前 index 轮奖励，再触发 Risk，退出
                FlushScoutRewards(battle, index);
                ApplyScoutRisk(battle, index);
                TriggerAdventureDone(battle, true);
                index = MaxRepeatCount - 1; // 失败后退出
                ReportSettle(battle, "confirm", "本轮=失败(触发风险)");
            }
        }

        /// <summary>
        /// 【事件结算】Scout 一行摘要（每轮一行）：选择 cancel/confirm + 本轮结果 + 奖励/风险摘要。
        /// </summary>
        private void ReportSettle(FsBattleLogic battle, string choice, string roundResult)
        {
            P10EventSettleLog.ReportForWave(battle, Owner.Processor.Data,
                P10EventSettleLog.MechanismOf(Owner.Processor.Data, "Scout"), _eventIdValue,
                _cachedScoutData != null ? _cachedScoutData.Key : null,
                index + 1, MaxRepeatCount,
                choice,
                P10EventSettleLog.Join(roundResult, _settleFlushSummary, _settleRiskSummary),
                P10EventSettleLog.TargetsAll,
                _cachedScoutData != null ? $"count={_cachedScoutData.Count} posibility={_cachedScoutData.Posibility}" : null);
        }

        /// <summary>
        /// 触发全局事件触发器（AdventureSelectDone）—— 侦察结束（取消/失败/全部成功），触发风险视为冒险/risk 选项。
        /// </summary>
        private void TriggerAdventureDone(FsBattleLogic battle, bool isRisk)
        {
            battle.TriggerGlobalEvent(TriggerEntry.AdventureSelectDone, new FsSelectionDoneInfo {
                Kind = SelectionKind.Adventure,
                IsAdventureOption = isRisk,
                AdventureId = _cachedScoutData != null
                    ? (string.IsNullOrEmpty(_cachedScoutData.Key) ? _cachedScoutData.Id.ToString() : _cachedScoutData.Key)
                    : "" });
        }

        /// <summary>
        /// 统一结算前 successCount 轮成功累积的奖励。
        /// 成功轮次是 0..successCount-1 的连续前缀，物品按每轮 seed 重算，体系卡读取已展示的缓存。
        /// - ItemDrop：按每轮 seed 重算掉落，合并相同物品后统一飞入背包
        /// - Property：按成功轮数叠加应用属性修改（等价现状每轮 Apply 一次）
        /// - SkillSelection：发放逻辑层预抽并传递给弹窗的实际卡牌，不重复抽取。
        /// </summary>
        private void FlushScoutRewards(FsBattleLogic battle, int successCount)
        {
            // 与 Loot 同口径：事件行 Id 是 long（10 位 Id 超过 int 上限），奖励存证沿用波次的 int 口径，
            // 不能用 checked 转换（OverflowException）。
            int eventId = _eventIdValue > 0 ? _eventIdValue : unchecked((int)_cachedScoutData.Id);
            LegacyRewardEvidence.Record(battle,Owner.Processor.Data,eventId,5,successCount);
            if (successCount <= 0)
            {
                _settleFlushSummary = "奖励=无(0轮)";
                return;
            }

            if (_cachedScoutData.RewardConfigType == ScoutRewardConfigType.ItemDrop)
            {
                var items = new List<FsBattleItem>();
                int waveSeed = Owner.Processor.GetWaveRandomSeed();
                for (int i = 0; i < successCount; i++)
                {
                    int roundSeed = waveSeed + (i + 1) * _cachedScoutData.RandSeedOffset;
                    var cfg = P10Ext.ParseRewardToBattleItemConfig(_cachedScoutData.RewardDropId.ToString(), roundSeed);
                    foreach (var kv in cfg.items)
                    {
                        items.Add(kv.Value);
                    }
                }

                if (items.Count == 0) return;

                var rewardInfo = _cachedScoutData.ToP10EventRewardInfo();
                var ap = battle.DataService.GetEventObjPoint();
                P10Ext.ApplyDropItemListWithFlyIn(battle, items, waveSeed, rewardInfo, ap.Position, 0.5f, _cachedScoutData.HasModel);
                _settleFlushSummary = P10EventSettleLog.Join(
                    P10EventSettleLog.DescribeDropItems(items),
                    $"奖励轮数={successCount}");
            }
            else if (_cachedScoutData.RewardConfigType == ScoutRewardConfigType.Property)
            {
                var rewardInfo = _cachedScoutData.ToP10EventRewardInfo();
                FsUnitPropertyModifyConfig lastApplied = default;
                int appliedRounds = 0;
                for (int i = 0; i < successCount; i++)
                {
                    // [PMOR] 按轮配置：第 i 个成功轮取第 i 项；单项 [PMO] 时每轮都取同一项。
                    var roundConfig = _cachedScoutData.GetRoundRewardConfig(i);
                    if (roundConfig.modifiers == null || roundConfig.modifiers.Length == 0)
                        continue;
                    P10Ext.ApplyP10BattlePMO(battle, roundConfig, rewardInfo);
                    lastApplied = roundConfig;
                    appliedRounds++;
                }
                if (appliedRounds > 0)
                    _settleFlushSummary = P10EventSettleLog.Join(
                        P10EventSettleLog.DescribePmo(lastApplied),
                        $"奖励轮数={appliedRounds}");
            }
            else if (_cachedScoutData.RewardConfigType == ScoutRewardConfigType.SkillSelection)
            {
                var config = _cachedScoutData.RewardSkillObtainConfig;
                if (config == null || config.IsNull())
                    return;

                var grantedSkills = new List<string>();
                int waveSeed = Owner.Processor.GetWaveRandomSeed();
                for (int i = 0; i < successCount; i++)
                {
                    // 只发放此前展示并缓存的卡，不在结算时再次抽取。
                    if (!_skillRewards.TryGetValue(i, out var selected) || selected == null) continue;
                    var targets = new List<FsUnitLogic>();
                    if (string.IsNullOrEmpty(selected.characterId) || selected.characterId == SkillSelectionData.AllPlayer)
                        battle.EntityService.CollectAlivePlayerUnits(targets);
                    else
                        battle.EntityService.CollectUnits(targets, (b, unit) => unit.Data.Id == selected.characterId);

                    if (targets.Count == 0) continue;
                    var selectionData = battle.DataService.GetSkillSelectionData(selected.SkillSelectionKey);
                    string selectedName = selectionData != null ? selectionData.name : selected.SkillSelectionKey;
                    string resultDesc = string.IsNullOrEmpty(_cachedScoutData.ResultDesc)
                        ? $"读取成功，获得体系强化【{selectedName}】。"
                        : _cachedScoutData.ResultDesc.Replace("{selectedName}", selectedName);
                    P10Ext.ApplySkillSelection(battle, targets, selected.SkillSelectionKey, resultDesc);
                    grantedSkills.Add(P10EventSettleLog.DescribeSkill(selected.SkillSelectionKey, selectedName));
                }

                _settleFlushSummary = P10EventSettleLog.Join(grantedSkills.ToArray());
            }
        }

        private void ApplyScoutRisk(FsBattleLogic battle, int index)
        {
            if (_cachedScoutData.RiskConfigType == ScoutRiskConfigType.Fight)
            {
                _settleRiskSummary = $"风险=战斗层={_cachedScoutData.RiskFightEventLayerId}";
                InsertFightEventByLayer(battle, _cachedScoutData.RiskFightEventLayerId, index);
            }
            else if (_cachedScoutData.RiskConfigType == ScoutRiskConfigType.Enemy)
            {
                _settleRiskSummary = $"风险=旧怪物组={_cachedScoutData.RiskEnemyGroupId}";
                InsertEnermyFight(battle, _cachedScoutData.RiskEnemyGroupId);
            }
            else if (_cachedScoutData.RiskConfigType == ScoutRiskConfigType.Property)
            {
                if (_cachedScoutData.RiskModifyConfig.IsNotNull() )
                {
                    var riskInfo = _cachedScoutData.ToP10EventRiskInfo();
                    P10Ext.ApplyP10BattlePMO(battle, _cachedScoutData.RiskModifyConfig, riskInfo);
                    _settleRiskSummary = P10EventSettleLog.Join(
                        "风险=属性",
                        P10EventSettleLog.DescribePmo(_cachedScoutData.RiskModifyConfig));
                }
            }
            else if (_cachedScoutData.RiskConfigType == ScoutRiskConfigType.Damage)
            {
                if (_cachedScoutData.RiskDmgConfig != null)
                {
                    var riskInfo = _cachedScoutData.ToP10EventRiskInfo();
                    P10Ext.ApplyP10BattleDMG(battle, _cachedScoutData.RiskDmgConfig, riskInfo, true);
                    _settleRiskSummary = P10EventSettleLog.Join(
                        "风险=伤害",
                        P10EventSettleLog.DescribeDmg(_cachedScoutData.RiskDmgConfig));
                }
            }
        }

        private void InsertFightEventByLayer(FsBattleLogic battle, int eventLayerId, int scoutRoundIndex)
        {
            if (eventLayerId <= 0)
            {
                UnityEngine.Debug.LogWarning($"[BattleEventUIScoutPage] Invalid Fight EventLayerId: {eventLayerId}");
                return;
            }

            var scoutWave = Owner.Processor.Data as WaveData_P10BattleEvent;
            if (scoutWave == null)
            {
                UnityEngine.Debug.LogError("[BattleEventUIScoutPage] Scout p10EventWave is null, cannot insert Fight event");
                return;
            }

            int fightRandSeed = unchecked(scoutWave.RandSeed + (scoutRoundIndex + 1) * _cachedScoutData.RandSeedOffset + 3571);
            if (fightRandSeed == 0) fightRandSeed = 1;

            var scope = P10EventScopeUtil.ResolveFromMapLevel(scoutWave.MapLevelId);
            var fightEventId = battle.DataService.SelectP10BattleEventSubItem(P10BattleEventMechanismType.Battle, eventLayerId, fightRandSeed, scope);
            if (!fightEventId.IsValid)
            {
                UnityEngine.Debug.LogError($"[BattleEventUIScoutPage] Fight pool select failed: EventLayerId={eventLayerId}, Seed={fightRandSeed}, Scope={scope}");
                return;
            }

            var fightData = battle.DataService.GetBattleEventFightData(fightEventId);
            if (fightData == null)
            {
                UnityEngine.Debug.LogError($"[BattleEventUIScoutPage] FightData not found: EventId={fightEventId.Value}, EventLayerId={eventLayerId}");
                return;
            }

            var fightWave = WaveData_P10BattleEvent.Create(scoutWave.MapLevelId, scoutWave.WaveIndex, P10BattleEventMechanismType.Battle, fightEventId, eventLayerId, fightRandSeed, fightData.ButtonDesc, fightData.ButtonRunning);
            battle.ProcessorHelper.AddWave(fightWave);
            battle.ProcessorHelper.ApplyAddWave();


            _settleRiskSummary = P10EventSettleLog.Join(
                _settleRiskSummary,
                $"事件Id={fightEventId.Value}",
                $"怪物组={fightData.MonsterGroupId}",
                $"Key={fightData.Key}");
        }

        private void InsertEnermyFight(FsBattleLogic battle, int monsterGroupId)
        {
            if (monsterGroupId <= 0)
            {
                UnityEngine.Debug.LogWarning($"[BattleEventUIScoutPage] Invalid EnemyGroupId: {monsterGroupId}");
                return;
            }

            var monsterParams = Cfg.Ins.Battle.GetLevelMonsters(monsterGroupId);
            if (monsterParams == null || monsterParams.Count == 0)
            {
                UnityEngine.Debug.LogError($"[BattleEventUIScoutPage] No monsters for MonsterGroupId={monsterGroupId}");
                return;
            }

            // [EMY]{MonsterGroupId} 旧兼容路径：配置里只有怪物组、没有等级（等级只配在 P10BattleEventFight.MonsterLevel），
            // 因此这里按默认 Lv1 出怪。走 [FIGHT]{EventLayerId} 的战斗会在 Fight 处理器里按配表等级出怪。
            var enemies = P10Ext.CreateUnitFormMonsterList(monsterParams);

            var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
            if (p10EventWave == null)
            {
                UnityEngine.Debug.LogError("[BattleEventUIScoutPage] p10EventWave is null, cannot insert enemy fight");
                return;
            }
            var mapLevelId = Owner.Processor.GetMapLevelID();
            var battleType = Cfg.Ins.Battle.GetBattleType(mapLevelId);

            // var gambleWave = WaveData_ClickGambleBeforeBattle.Create(mapLevelId, monsterGroupId, waveIndex);
            var enemyWave = WaveData_Enemies.CreateByParent(p10EventWave, enemies, battleType, monsterGroupId);

            // 继承怪物波次 index（本局第 N 场怪物战，0 起）：Scout 风险插战与该 Scout 轮次共用同一编号，
            // 避免经验表 P10BattleExp 取到 Value0 或错行。
            enemyWave.MonsterWaveIndex = p10EventWave.MonsterWaveIndex;

            // battle.ProcessorHelper.AddWave(gambleWave);
            battle.ProcessorHelper.AddWave(enemyWave);
            battle.ProcessorHelper.ApplyAddWave();


            _settleRiskSummary = P10EventSettleLog.Join(
                _settleRiskSummary,
                $"怪物数={enemies.Count}");
        }
    }
}
