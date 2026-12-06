using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework.Fsm;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10战斗事件_Combo Processor（二选一融合事件）
    ///
    /// 流程（与 Stat 同构，只是把「一个三选一状态」拆成两个）：
    /// 有 Model: P10EventEnter → WaitAllPlayer → MoveTransition → SpawnSceneEntity
    ///           → UIComboPage → NextWaveBtnUIReply → Combo_State（阶段1 二选一）
    ///           → ComboProperty_State（阶段2 三选一）→ BuffResolve → ResolveState → FinishEvent
    /// 无 Model: 同上，但走 MoveStart 短链。
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Combo_Processor : FsBattleWave_Processor_Base
    {
        // ==================== 阶段 1 → 阶段 2 结果传递 ====================
        // 放在 Processor 实例上（两个 State 共享同一个 processor），
        // 不用 static：避免多战斗实例 / 回放串数据（规划 §4.4）。
        /// <summary>阶段 1 选中的条目（类型 + 目标）</summary>
        public FsComboPoolEntry Phase1Entry;
        /// <summary>阶段 1 选中侧的最终品质（含人数下限）</summary>
        public BattleRarity Phase1Rarity = BattleRarity.Common;
        /// <summary>整事件的基础品质（权重 roll，一次）</summary>
        public BattleRarity Phase1BaseRarity = BattleRarity.Common;

        // ==================== 阶段 2 单轮候选缓存 ====================
        // 阶段 2 的 BeforePopGameBlock 出卡后写这里，AfterResponse 只读这份缓存结算。
        // 原因：Type 11 的候选生成会调用 RecordSkillSelectionOffer（DDA 权重副作用），
        // 结算时重算会得到不同候选 → 显示≠生效；同时避免同一轮重复记 offer。
        /// <summary>本轮阶段 2 展示的候选（UI 与结算共用同一份）</summary>
        public List<BattleSkillSelectionItem> Phase2Items;
        /// <summary>本轮阶段 2 每个槽位的幸运加级</summary>
        public int[] Phase2Luck;

        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_P10EventEnter_State);
        }

        public override string GetProcessorName()
        {
            return "P10BattleEvent_Combo";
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

            // 阶段 1：二选一（类型 + 目标）
            var comboState = new FsBattleWave_P10BattleEvent_Combo_State(this, battle);
            // 阶段 2：三选一（具体卡）
            var comboPropertyState = new FsBattleWave_P10BattleEvent_ComboProperty_State(this, battle);

            var buffResolve = new FsBattleWave_BuffEvent_Resolve_State(this, battle);
            var resolveSceneEntity = new FsBattleWave_P10BattleEvent_ResolveState(this, battle);
            var finishEvent = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

            // 三个事件块 Key 必须与 UI 侧完全一致（规划 §5.1）
            nextWaveBtnUIReply.SetEventBlockKey("P10BattleEvent_Combo_NextWaveBtn_Block");
            comboState.SetEventBlockKey("P10BattleEvent_Combo_Block");
            comboPropertyState.SetEventBlockKey("P10BattleEvent_ComboProperty_Block");

            resolveSceneEntity.SetHasModel(true);

            var p10Wave = this.Data as WaveData_P10BattleEvent;
            string eventModel = FsBattleWave_P10BattleEvent_SpawnSceneEntity_State.GetEventModel(battle, p10Wave);
            bool hasModel = !string.IsNullOrEmpty(eventModel);

            var comboData = p10Wave != null
                ? battle.DataService.GetBattleEventComboData(p10Wave.EventIndex)
                : null;
            int selectCount = comboData != null ? UnityEngine.Mathf.Max(1, comboData.Count) : 1;
            comboPropertyState.SetRepeatTime(selectCount);

            p10EventEnter.SetNext(waitAllUnit);
            waitAllUnit.SetNext(bcUShowInfo);

            if (hasModel)
            {
                bcUShowInfo.SetNext(moveTrans);
                moveTrans.SetNext(battle, spawnSceneEntity, setting.P10Event_TransitionTime);
                spawnSceneEntity.SetNext(nextWaveBtnUIReply);
                nextWaveBtnUIReply.SetNext(comboState);
            }
            else
            {
                bcUShowInfo.SetNext(moveStart);
                moveStart.SetNext(battle, nextWaveBtnUIReply);
                nextWaveBtnUIReply.SetNext(comboState);
            }

            // 阶段 1 → 阶段 2 → 收尾（无分支）
            comboState.SetNext(comboPropertyState);
            comboPropertyState.SetNext(buffResolve);

            if (hasModel)
            {
                buffResolve.SetNext(resolveSceneEntity, 0);
                resolveSceneEntity.SetNext(finishEvent, setting.P10Event_ResultDuration);
            }
            else
            {
                buffResolve.SetNext(finishEvent, 0);
            }

            sl.Add(p10EventEnter);
            sl.Add(waitAllUnit);
            sl.Add(moveTrans);
            sl.Add(moveStart);
            sl.Add(spawnSceneEntity);
            sl.Add(bcUShowInfo);
            sl.Add(nextWaveBtnUIReply);
            sl.Add(comboState);
            sl.Add(comboPropertyState);
            sl.Add(buffResolve);
            sl.Add(resolveSceneEntity);
            sl.Add(finishEvent);

            return sl;
        }

        public override string GetEventBlockKey()
        {
            if (fsmManager.Fsm.CurrentState is FsBattleWave_WaitUIReply_State state)
                return state.GetEventBlockKey();
            return "EventBlock";
        }
    }
}