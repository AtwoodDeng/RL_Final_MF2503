using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework.Fsm;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10战斗事件_Adventure Processor
    ///
    /// 流程（按事件 Model 是否为空分支）：
    /// 有 Model: P10EventEnter → WaitAllPlayer → MoveTransition → SpawnSceneEntity → Adventure_State → FinishEvent
    /// 无 Model: P10EventEnter → WaitAllPlayer → MoveStart → Adventure_State → FinishEvent
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Adventure_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_P10EventEnter_State);
        }

        public override string GetProcessorName()
        {
            return "P10BattleEvent_Adventure";
        }

        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();

            var setting = battle.P10DataService.GetBattleSetting();

            var p10EventEnter = new FsBattleWave_P10EventEnter_State(this, battle);
            var waitAllPlayer = new FsBattleWave_P10BattleEvent_Adventure_WaitAllPlayer_State(this, battle);
            var moveTrans = new FsBattleWave_MoveTransition_State(this, battle);
            var moveStart = new FsBattleWave_MoveStart_State(this, battle);
            var spawnSceneEntity = new FsBattleWave_P10BattleEvent_SpawnSceneEntity_State(this, battle);
            var bcUShowInfo = new FsBattleWave_P10BattleEvent_BCUShowInfo_State(this, battle);
            var nextWaveBtnUIReply = new FsBattleWave_NextWaveButtonUIReply_State(this, battle);
            var adventure = new FsBattleWave_P10BattleEvent_Adventure_State(this, battle);
            var resolveSceneEntity = new FsBattleWave_P10BattleEvent_ResolveState(this, battle);
            var finishEvent = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

            nextWaveBtnUIReply.SetEventBlockKey("P10BattleEvent_Adventure_NextWaveBtn_Block");
            adventure.SetEventBlockKey("P10BattleEvent_Adventure_Block");
            resolveSceneEntity.SetHasModel(true);

            // Model 检查: 从 DR EventModel 列读取，为空则走短路径
            var p10Wave = this.Data as WaveData_P10BattleEvent;
            string eventModel = FsBattleWave_P10BattleEvent_SpawnSceneEntity_State.GetEventModel(battle, p10Wave);
            bool hasModel = !string.IsNullOrEmpty(eventModel);

            p10EventEnter.SetNext(waitAllPlayer);
            waitAllPlayer.SetNext(bcUShowInfo);

            if (hasModel)
            {
                bcUShowInfo.SetNext(moveTrans);
                moveTrans.SetNext(battle, spawnSceneEntity, setting.P10Event_TransitionTime);
                spawnSceneEntity.SetNext(nextWaveBtnUIReply);
                nextWaveBtnUIReply.SetNext(adventure);
            }
            else
            {
                bcUShowInfo.SetNext(moveStart);
                moveStart.SetNext(battle, nextWaveBtnUIReply);
                nextWaveBtnUIReply.SetNext(adventure);
            }

            if (hasModel)
            {
                adventure.SetNext(resolveSceneEntity);
                resolveSceneEntity.SetNext(finishEvent, setting.P10Event_ResultDuration);
            }
            else
            {
                adventure.SetNext(finishEvent);
            }

            sl.Add(p10EventEnter);
            sl.Add(waitAllPlayer);
            sl.Add(moveTrans);
            sl.Add(moveStart);
            sl.Add(spawnSceneEntity);
            sl.Add(bcUShowInfo);
            sl.Add(nextWaveBtnUIReply);
            sl.Add(adventure);
            sl.Add(resolveSceneEntity);
            sl.Add(finishEvent);

            return sl;
        }

        override public string GetEventBlockKey()
        {
            if ( fsmManager.Fsm.CurrentState is FsBattleWave_WaitUIReply_State state )
                return state.GetEventBlockKey();
            return "EventBlock";
        }
    }

    /// <summary>
    /// 第一阶段：等待所有玩家单位停止移动
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Adventure_WaitAllPlayer_State : FsBattleWave_WaitAllPlayer_State
    {
        public FsBattleWave_P10BattleEvent_Adventure_WaitAllPlayer_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
        }
    }

    /// <summary>
    /// 第二阶段：弹冒险选择 UI 并处理玩家选择
    ///
    /// 数据来源与 UpgradeAdventure_State 不同：
    /// - UpgradeAdventure：按稀有度从随机池选取
    /// - P10BattleEvent_Adventure：按 eventID 从子表精确查找
    ///
    /// BeforePopGameBlock：
    /// 1. 从 WaveData_P10BattleEvent.EventIndex 获取 eventID
    /// 2. 调用 DataService.GetBattleEventAdventureData(eventID) 获取 FsP10BattleEventAdventureData
    /// 3. 调用 ConvertToPropertyAdventureData() 转为 P10PropertyAdventureData
    /// 4. 随机决定 isRightPositive
    /// 5. 缓存选择数据 + 发送 GE_BattlePhase_AdventureEvent
    ///
    /// AfterResponse：
    /// 1. 获取缓存的冒险选择数据
    /// 2. 根据 returnCode 判断左/右选择
    /// 3. 应用冒险效果到全体存活玩家
    /// 4. 发送 GE_BattlePhase_AdventureResolve
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Adventure_State : FsBattleWave_WaitUIReply_State
    {
        /// <summary>
        /// 缓存在 BeforePopGameBlock 中转换的 AdventureData，供 AfterResponse 使用
        /// </summary>
        private P10PropertyAdventureData _cachedAdventureData;

        public FsBattleWave_P10BattleEvent_Adventure_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            // 1. 获取 eventID
            var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
            if (p10EventWave == null)
            {
                Debug.LogWarning("[P10BattleEvent_Adventure] p10EventWave is null, skip Adventure UI");
                return false;
            }

            var eventId = p10EventWave.EventIndex;

            // 2. 获取 FsP10BattleEventAdventureData
            var eventData = battle.DataService.GetBattleEventAdventureData(eventId);
            if (eventData == null)
            {
                Debug.LogWarning($"[P10BattleEvent_Adventure] eventData is null for eventId={eventId}, skip Adventure UI");
                return false;
            }

            // 3. 转换为 P10PropertyAdventureData
            var adventureData = eventData.ConvertToPropertyAdventureData();
            if (adventureData == null)
            {
                Debug.LogWarning($"[P10BattleEvent_Adventure] ConvertToPropertyAdventureData returned null for eventId={eventId}, skip Adventure UI");
                return false;
            }


            // 缓存转换后的数据
            _cachedAdventureData = adventureData;

            // [SSEL] 技能获得：在弹 UI 前预抽左右两侧结果并缓存，
            // UI（SkillResultPanel 的 icon / 简化描述）与 AfterResponse 生效共用同一份结果。
            P10Ext.PredrawSkillObtain(battle, adventureData, Owner.Processor.GetWaveRandomSeed());

            // 4. Adventure 改为“确定性收益 + 确定性代价”。
            // 不再根据 Adventure_PositiveWeight 随机成功/失败。
            // 为兼容旧 UI / 事件数据结构，isRightPositive 固定传 true，
            // 但实际结算不会再使用该字段做分支。
            const bool isRightPositive = true;

            // 5. 缓存选择数据
            BattleEventUtility.UpdateAdventureSelectionCache(adventureData.Id, isRightPositive);

            // 6. 发送 Adventure 选择事件给 UI
            var arg = GameEvent.Create<GE_BattlePhase_AdventureEvent>(battle.GetCurrentCmd());
            arg.adventureData = adventureData;
            arg.isRightPositive = isRightPositive;
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override bool ValidateResponse(FsBattleLogic battle, FsCmd cmd)
        {
            return P10Ext.ValidateAdventureSkillObtainResponse(battle, _cachedAdventureData, cmd.BlockReturn);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            var returnCode = cmd.BlockReturn;

            if (_cachedAdventureData == null || _cachedAdventureData.skillObtainApplied) return;
            if (returnCode == 102
                && !P10Ext.IsAdventureSkillObtainOptionAvailable(_cachedAdventureData, true)
                && !P10Ext.IsAdventureSkillObtainOptionAvailable(_cachedAdventureData, false)) return;
            if (returnCode != 100 && returnCode != 101) return;
            bool isLeftSelected = returnCode == 100;
            if (!P10Ext.IsAdventureSkillObtainOptionAvailable(_cachedAdventureData, isLeftSelected)) return;

            // 应用冒险效果：
            // 左侧 = LeftConfig + LeftNegConfig
            // 右侧 = RightPosConfig + RightNegConfig
            // 两边都是收益与代价同时生效。
            ApplyAdventureEffect(battle, _cachedAdventureData, isLeftSelected);

            // 【事件结算】一行摘要：选择(left/right) + 正负效果 + 原始配置串
            ReportSettle(battle, isLeftSelected);

            // 发送冒险结算事件。
            // 现在没有“失败结果”，因此 isPositive 固定为 true，
            // 仅用于兼容已有事件结构/表现逻辑。
            var arg = GameEvent.Create<GE_BattlePhase_AdventureResolve>(battle.GetCurrentCmd());
            arg.adventureData = _cachedAdventureData;
            arg.isLeftSelected = isLeftSelected;
            arg.isPositive = true;
            arg.RaiseToBattle(battle);
            arg.Recycle();

            // 触发全局事件触发器（AdventureSelectDone）
            battle.TriggerGlobalEvent(TriggerEntry.AdventureSelectDone, new FsSelectionDoneInfo {
                Kind = SelectionKind.Adventure,
                IsAdventureOption = !isLeftSelected,  // 选右侧 = 冒险/risk
                AdventureId = _cachedAdventureData.Id });
        }

        /// <summary>
        /// 【事件结算】Adventure 摘要行（left/right + 正负 PMO/DMG/BBUF/技能获得 + 原始配置串）。
        /// 在 ApplyAdventureEffect 之后调用，保证"日志写的 = 实际应用的"。
        /// </summary>
        private void ReportSettle(FsBattleLogic battle, bool isLeftSelected)
        {
            if (_cachedAdventureData == null)
                return;

            var data = _cachedAdventureData;
            string skillKey = isLeftSelected
                ? (data.leftSkillObtainResult != null ? data.leftSkillObtainResult.SkillSelectionKey : null)
                : (data.rightPositiveSkillObtainResult != null ? data.rightPositiveSkillObtainResult.SkillSelectionKey : null);

            string effect;
            if (isLeftSelected)
            {
                effect = P10EventSettleLog.Join(
                    P10EventSettleLog.DescribePmo(data.leftEffectConfig),
                    P10EventSettleLog.DescribePmo(data.leftNegativeEffectConfig),
                    P10EventSettleLog.DescribeDmg(data.leftEffectDmgConfig),
                    P10EventSettleLog.DescribeDmg(data.leftNegativeEffectDmgConfig),
                    P10EventSettleLog.DescribeBuff(data.leftEffectBBufConfig),
                    P10EventSettleLog.DescribeBuff(data.leftNegativeEffectBBufConfig),
                    P10EventSettleLog.DescribeEnemyAdd(data.leftEffectEnemyAddConfig),
                    P10EventSettleLog.DescribeEnemyAdd(data.leftNegativeEffectEnemyAddConfig),
                    P10EventSettleLog.DescribeSkill(skillKey));
            }
            else
            {
                effect = P10EventSettleLog.Join(
                    P10EventSettleLog.DescribePmo(data.rightPositiveEffectConfig),
                    P10EventSettleLog.DescribePmo(data.rightNegativeEffectConfig),
                    P10EventSettleLog.DescribeDmg(data.rightPositiveEffectDmgConfig),
                    P10EventSettleLog.DescribeDmg(data.rightNegativeEffectDmgConfig),
                    P10EventSettleLog.DescribeBuff(data.rightPositiveEffectBBufConfig),
                    P10EventSettleLog.DescribeBuff(data.rightNegativeEffectBBufConfig),
                    P10EventSettleLog.DescribeEnemyAdd(data.rightPositiveEffectEnemyAddConfig),
                    P10EventSettleLog.DescribeEnemyAdd(data.rightNegativeEffectEnemyAddConfig),
                    P10EventSettleLog.DescribeSkill(skillKey));
            }

            var p10Wave = Owner.Processor.Data as WaveData_P10BattleEvent;
            int eventId = p10Wave != null ? p10Wave.EventIndex.Value : 0;
            var drRow = eventId > 0 ? battle.DataService.GetBattleEventAdventureData(new BattleWaveEventID(eventId)) : null;

            string detail = P10EventSettleLog.Truncate(P10EventSettleLog.Text(
                $"adventureId={data.Id} leftConfig={data.leftConfig} leftNegConfig={data.leftNegConfig} rightPosConfig={data.rightPosConfig} rightNegConfig={data.rightNegConfig}"),
                P10EventSettleLog.MaxEffectLength);

            P10EventSettleLog.ReportForWave(battle, Owner.Processor.Data,
                P10EventSettleLog.MechanismOf(Owner.Processor.Data, "Adventure"), eventId,
                drRow != null ? drRow.Key : null,
                1, 1,
                isLeftSelected ? "left" : "right",
                effect,
                P10EventSettleLog.TargetsAll,
                detail);
        }

        /// <summary>
        /// 应用冒险效果到全体存活玩家（调用统一的 ApplyPropertyModifierConfig 接口，
        /// 内部自动分离团队/单位 modifier 并发送 GE_BattlePhase_PropertyBuff → UI 播报）
        /// </summary>
        private void ApplyAdventureEffect(FsBattleLogic battle, P10PropertyAdventureData adventureData, bool isLeftSelected)
        {
            if (adventureData == null)
                return;

            FsUnitPropertyModifyConfig positivePmo;
            FsUnitPropertyModifyConfig negativePmo;
            P10DamageProp positiveDmg;
            P10DamageProp negativeDmg;
            P10BBufConfig positiveBbuf;
            P10BBufConfig negativeBbuf;
            P10EnemyAddConfig positiveEnemyAdd;
            P10EnemyAddConfig negativeEnemyAdd;

            if (isLeftSelected)
            {
                positivePmo = adventureData.leftEffectConfig;
                negativePmo = adventureData.leftNegativeEffectConfig;
                positiveDmg = adventureData.leftEffectDmgConfig;
                negativeDmg = adventureData.leftNegativeEffectDmgConfig;
                positiveBbuf = adventureData.leftEffectBBufConfig;
                negativeBbuf = adventureData.leftNegativeEffectBBufConfig;
                positiveEnemyAdd = adventureData.leftEffectEnemyAddConfig;
                negativeEnemyAdd = adventureData.leftNegativeEffectEnemyAddConfig;
            }
            else
            {
                positivePmo = adventureData.rightPositiveEffectConfig;
                negativePmo = adventureData.rightNegativeEffectConfig;
                positiveDmg = adventureData.rightPositiveEffectDmgConfig;
                negativeDmg = adventureData.rightNegativeEffectDmgConfig;
                positiveBbuf = adventureData.rightPositiveEffectBBufConfig;
                negativeBbuf = adventureData.rightNegativeEffectBBufConfig;
                positiveEnemyAdd = adventureData.rightPositiveEffectEnemyAddConfig;
                negativeEnemyAdd = adventureData.rightNegativeEffectEnemyAddConfig;
            }

            string desc = adventureData.resultDesc;
            if (string.IsNullOrEmpty(desc))
            {
                desc = isLeftSelected
                    ? CombineResultDesc(adventureData.leftDesc, adventureData.leftNegDesc)
                    : CombineResultDesc(adventureData.rightPosDesc, adventureData.rightNegDesc);
            }
            desc = ApplyResultDescPlaceholders(adventureData, desc, isLeftSelected);

            // 新批量奖励先获得、再结算代价；避免代价致死使已展示的预抽奖励落空。
            var batch = isLeftSelected ? adventureData.leftSkillObtainResults : adventureData.rightPositiveSkillObtainResults;
            if (batch != null) P10Ext.ApplySkillObtainResult(battle, adventureData, isLeftSelected, desc);

            var info = new P10EventInfo
            {
                Key = adventureData.Id,
                Title = adventureData.Title != null && adventureData.Title.StartsWith("[DIALOGUE]", System.StringComparison.Ordinal)
                    ? (adventureData.EventTitle ?? "AdventureReward")
                    : (adventureData.Title ?? "AdventureReward"),
                Desc = desc ?? string.Empty,
                Icon = adventureData.Icon ?? string.Empty,
            };

            // 1) PMO：继续沿用正式属性修改流程。
            // 当前 Adventure 每个效果槽允许 PMO 或 DMG；正/负两个 PMO 仍合并后一次应用。
            var mergedPmo = MergePropertyConfigs(positivePmo, negativePmo);
            bool hasPmo = mergedPmo.modifiers != null && mergedPmo.modifiers.Length > 0;
            if (hasPmo)
            {
                P10Ext.ApplyP10BattlePMO(battle, mergedPmo, info);
            }

            // 2) DMG：用于当前血量伤害/治疗。
            // 如果本次选择没有 PMO，则第一条 DMG 同时负责输出 ChatView ResultDesc + 数值条。
            // 当前“医院”事件正好是一侧 DMG、一侧 PMO，因此不会产生重复结算消息。
            bool dmgResultShown = hasPmo;

            if (positiveDmg != null)
            {
                P10Ext.ApplyP10BattleDMG(battle,positiveDmg,info,showResult: !dmgResultShown);
                dmgResultShown = true;
            }

            if (negativeDmg != null)
            {
                P10Ext.ApplyP10BattleDMG(battle,negativeDmg,info,showResult: !dmgResultShown);
            }

            // 3) BBUF：追加到本场缓存，下一场开场施放（不立即生效）。正面槽在前、负面槽在后。
            if (positiveBbuf != null)
                battle.BuffCacheService.Add(positiveBbuf, adventureData.Id, isLeftSelected ? "LeftConfig" : "RightPosConfig");
            if (negativeBbuf != null)
                battle.BuffCacheService.Add(negativeBbuf, adventureData.Id, isLeftSelected ? "LeftNegConfig" : "RightNegConfig");

            // 4) [SSEL] 技能获得：使用 BeforePopGameBlock 的预抽结果，**不再二次抽卡**（否则 UI 与生效不一致）
            P10Ext.ApplySkillObtainResult(battle, adventureData, isLeftSelected, desc);

            // 5) [EADD] 后续波次追加敌方单位：登记到整局缓存，之后每场 Fight 出怪时按站位填充。
            //    先校验怪物 ID 是否存在（Hero 表），避免脏配置在战斗里抛异常。
            P10Ext.ApplyAdventureEnemyAdd(battle, positiveEnemyAdd, adventureData.Id, isLeftSelected ? "LeftConfig" : "RightPosConfig");
            P10Ext.ApplyAdventureEnemyAdd(battle, negativeEnemyAdd, adventureData.Id, isLeftSelected ? "LeftNegConfig" : "RightNegConfig");
        }

        private static FsUnitPropertyModifyConfig MergePropertyConfigs(FsUnitPropertyModifyConfig first,FsUnitPropertyModifyConfig second)
        {
            bool firstEmpty = first.modifiers == null || first.modifiers.Length == 0;
            bool secondEmpty = second.modifiers == null || second.modifiers.Length == 0;

            if (firstEmpty) return second;
            if (secondEmpty) return first;

            var modifiers = new FsUnitPropertyModify[
                first.modifiers.Length + second.modifiers.Length];

            System.Array.Copy(first.modifiers,0,modifiers,0,first.modifiers.Length);

            System.Array.Copy(second.modifiers,0,modifiers,first.modifiers.Length,second.modifiers.Length);

            return new FsUnitPropertyModifyConfig
            {
                modifiers = modifiers
            };
        }

        private static string CombineResultDesc(string positiveDesc, string negativeDesc)
        {
            if (string.IsNullOrEmpty(positiveDesc))
                return negativeDesc ?? string.Empty;

            if (string.IsNullOrEmpty(negativeDesc))
                return positiveDesc;

            return positiveDesc + "\n" + negativeDesc;
        }

        /// <summary>
        /// Adventure 的 ResultDesc 与 Stat/Combo/Pact/Scout 共用 {selectedName}/{selectedProp} 替换符。
        /// Adventure 的「选中项」取所选一侧的标题（leftTitle/rightTitle），无标题时回退到该侧描述。
        /// </summary>
        private static string ApplyResultDescPlaceholders(P10AdventureData data, string desc, bool isLeftSelected)
        {
            if (string.IsNullOrEmpty(desc) || data == null) return desc ?? string.Empty;

            var selectedName = isLeftSelected ? data.leftTitle : data.rightTitle;
            if (string.IsNullOrEmpty(selectedName))
                selectedName = isLeftSelected ? data.leftDesc : data.rightPosDesc;
            selectedName ??= string.Empty;

            return desc.Replace("{selectedName}", selectedName).Replace("{selectedProp}", selectedName);
        }



    }
}
