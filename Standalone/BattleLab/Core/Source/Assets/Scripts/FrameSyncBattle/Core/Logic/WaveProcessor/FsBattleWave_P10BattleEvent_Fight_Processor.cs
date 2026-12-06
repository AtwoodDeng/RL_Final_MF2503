using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework.Fsm;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10战斗事件_Battle Processor
    ///
    /// 流程：
    /// P10EventEnter
    ///   → FightWaitAllPlayer
    ///     → InsertBattle（读取配置、创建并插入战前赌博波和敌人波）
    ///         → WaitAllPlayer（等待玩家单位，就绪后进入下一波）
    ///             （下一波实际是 ClickGambleBeforeBattle 处理器）
    ///             （随后接 Enemies 处理器 → 完整战斗流程）
    ///   → FinishEvent
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Fight_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_P10EventEnter_State);
        }

        public override string GetProcessorName()
        {
            return "P10BattleEvent_Battle";
        }

        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();

            var p10EventEnter = new FsBattleWave_P10EventEnter_State(this, battle);
            var waitAllPlayer1 = new FsBattleWave_P10BattleEvent_Fight_WaitAllPlayer_State(this, battle);
            var bcUShowInfo = new FsBattleWave_P10BattleEvent_BCUShowInfo_State(this, battle);
            var insertBattle = new FsBattleWave_P10BattleEvent_Fight_InsertBattle_State(this, battle);
            var waitAllPlayer2 = new FsBattleWave_WaitAllPlayer_State(this, battle);
            var finishEvent = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

            p10EventEnter.SetNext(waitAllPlayer1);
            waitAllPlayer1.SetNext(bcUShowInfo);
            bcUShowInfo.SetNext(insertBattle);
            insertBattle.SetNext(waitAllPlayer2);
            waitAllPlayer2.SetNext(finishEvent);

            sl.Add(p10EventEnter);
            sl.Add(waitAllPlayer1);
            sl.Add(bcUShowInfo);
            sl.Add(insertBattle);
            sl.Add(waitAllPlayer2);
            sl.Add(finishEvent);

            return sl;
        }

        public override string GetEventBlockKey()
        {
            return "P10BattleEvent_Battle_Block";
        }
    }

    /// <summary>
    /// 第一阶段：等待所有玩家单位停止移动
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Fight_WaitAllPlayer_State : FsBattleWave_WaitAllPlayer_State
    {
        public FsBattleWave_P10BattleEvent_Fight_WaitAllPlayer_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
        }
    }

    /// <summary>
    /// 第二阶段：读取事件配置、创建并插入战前赌博波和敌人波
    ///
    /// 读取步骤：
    /// 1. 从 WaveData_P10BattleEvent 读取 EventIndex 作为 eventID
    /// 2. 调用 battle.DataService.GetBattleEventFightData(eventID) 获取战斗配置
    /// 3. 从战斗配置的 MonsterGroupId 调用 Cfg.Ins.Battle.GetLevelMonsters() 获取怪物列表
    /// 4. 调用 P10Ext.CreateUnitFormMonsterList() 转换为 FsBattleStartUnitData 列表
    /// 5. 计算 waveIndex（当前波次在 fsBattleWaveDataList 中的索引位置）
    /// 6. 创建 WaveData_ClickGambleBeforeBattle 和 WaveData_Enemies
    /// 7. 调用 processorHelper.AddWave() 排队，processorHelper.ApplyAddWave() 插入
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Fight_InsertBattle_State : FsBattleWave_State
    {
        public FsBattleWave_P10BattleEvent_Fight_InsertBattle_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
        }

        private bool hasInserted = false;

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);
            hasInserted = false;
        }

        public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            if (!hasInserted)
            {
                InsertBattleWaves(battle);
                hasInserted = true;
            }
            return FsBattleWaveProcessResult.BattlePlayerWinResult();
        }

        /// <summary>
        /// 设置下一个状态（使用 AlwaysTrue 条件，下一帧立即转换）
        /// </summary>
        public bool SetNext(FsBattleWave_State nextState)
        {
            AddCondition(new FsBattleAlwaysTrueCondition<FsBattleWave_P10BattleEvent_Fight_InsertBattle_State>(this), nextState);
            return true;
        }

        private void InsertBattleWaves(FsBattleLogic battle)
        {
            // 1. 获取当前 P10BattleEvent 波次数据
            var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
            if (p10EventWave == null)
            {
                FsDebug.LogError("[P10BattleEvent_Fight] p10EventWave is null, cannot insert battle waves");
                return;
            }

            var eventId = p10EventWave.EventIndex;
            MapLevelID mapLevelId = p10EventWave.MapLevelId;


            // 2. 获取战斗配置
            var fightData = battle.DataService.GetBattleEventFightData(eventId);
            if (fightData == null)
            {
                FsDebug.LogError($"[P10BattleEvent_Fight] fightData is null for eventId={eventId}");
                return;
            }

            int monsterGroupId = fightData.MonsterGroupId;
            // 怪物等级：源 P10BattleEventFight.MonsterLevel；未配置(≤0)/越界由 ClampMonsterLevel 修正（默认 1）
            int monsterLevel = P10Ext.ClampMonsterLevel(fightData.MonsterLevel);

            // 3. 获取怪物列表
            var monsterParams = Cfg.Ins.Battle.GetLevelMonsters(monsterGroupId);
            if (monsterParams == null || monsterParams.Count == 0)
            {
                FsDebug.LogError($"[P10BattleEvent_Fight] No monsters found for MonsterGroupId={monsterGroupId}");
                return;
            }

            // 3.1 [EADD] 合并 Adventure 登记的追加敌方单位（整局累积，无场数）：
            //     原怪顺序/站位不动，追加怪排末尾；配置站位被占则按候选顺序填充，无空位则丢弃。
            var enemyAddSnapshot = battle.EnemyAddService?.GetSnapshot();
            int enemyAddDropped;
            var mergedMonsterParams = P10Ext.MergeEnemyAddMonsters(monsterParams, enemyAddSnapshot, out enemyAddDropped);
            int enemyAddApplied = mergedMonsterParams.Count - monsterParams.Count;

            // 4. 转换为 FsBattleStartUnitData 列表（生命/进攻系数按 Fight 行逐波生效）
            var enemies = P10Ext.CreateUnitFormMonsterList(mergedMonsterParams, monsterLevel, fightData.LifeCoef, fightData.AttackCoef);
            foreach (var enemy in enemies) enemy.ResearchBoss = fightData.EventFightType == (int)P10BattleEventFightType.Boss;

            // 5. 计算 waveIndex（当前波次在列表中的位置）
            var processorHelper = battle.ProcessorHelper;
            int waveIndex = p10EventWave.WaveIndex;

            // 6. 获取战斗类型
            MapLevelBattleType battleType = Cfg.Ins.Battle.GetBattleType(mapLevelId);

            // 7. 创建 WaveData_ClickGambleBeforeBattle（带 waveIndex）
            // var gambleWave = WaveData_ClickGambleBeforeBattle.Create(
            //     mapLevelId,
            //     monsterGroupId,
            //     waveIndex
            // );

            // 8. 创建 WaveData_Enemies（从父 P10Event 继承 MapLevelId、WaveIndex、RandSeed）
            var enemyWave = WaveData_Enemies.CreateByParent(
                p10EventWave,
                enemies,
                battleType,
                monsterGroupId
            );

            // 8.1 继承怪物波次 index（本局第 N 场怪物战，0 起）：经验表 P10BattleExp.ValueN 的取值下标。
            // 同一轮事件产多条怪物波共用该值；BattleStart 未编号（-1，如运行期插入）时保持 -1，
            // 经验侧会据此走回退并打告警，而不是静默取 Value0。
            enemyWave.MonsterWaveIndex = p10EventWave.MonsterWaveIndex;

            // 9. 插入波次
            // processorHelper.AddWave(gambleWave);
            processorHelper.AddWave(enemyWave);
            processorHelper.ApplyAddWave();


            // 【事件结算】Fight：插入战斗波（胜负/经验由后续敌波结算负责，本行记录"开了哪一场"）
            bool isBoss = fightData.EventFightType == (int)P10BattleEventFightType.Boss;
            P10EventSettleLog.ReportForWave(battle, Owner.Processor.Data,
                P10EventSettleLog.MechanismOf(Owner.Processor.Data, "Battle"),
                p10EventWave.EventIndex.Value, fightData.Key,
                1, 1,
                "fight",
                P10EventSettleLog.Join(
                    "插入战斗波",
                    $"怪物组={monsterGroupId}",
                    $"等级={monsterLevel}",
                    $"敌人数={enemies.Count}",
                    $"战斗类型={fightData.EventFightType}({(P10BattleEventFightType)fightData.EventFightType})",
                    enemyAddApplied > 0 ? $"追加怪={enemyAddApplied}" : null,
                    enemyAddDropped > 0 ? $"追加溢出={enemyAddDropped}" : null),
                $"怪物组Id={monsterGroupId}/Boss={(isBoss ? "是" : "否")}",
                $"eventLayerId={p10EventWave.EventLayerId} reward={(string.IsNullOrEmpty(fightData.Rewards) ? "-" : fightData.Rewards)}");
        }
    }
}
