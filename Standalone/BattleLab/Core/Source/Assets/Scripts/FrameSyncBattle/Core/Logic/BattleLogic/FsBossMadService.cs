using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Hotfix;   // MapLevelBattleType

namespace FrameSyncBattle
{
    /// <summary>
    /// 狂暴战意条（BossMad）逻辑主体。
    /// 生效条件：本波敌人来自 P10 Fight 行（EventIndex 命中），且战斗类型 ∈
    /// {挑战关 ChallengeBattle、世界地图 WorldMapBattle、爬塔 TowerBattle / TalentTowerBattle}，
    /// 并且 BossMadEnable == 1、能解析出有效 buffKey。
    /// 不再要求 EventFightType ∈ {Elite, Boss}：普通小怪波（Normal）只要命中 Fight 行同样生效。
    /// 其余链路（Scout 直插怪组、Editor 路径等）EventIndex=0 或取不到 Fight 数据，StartWave 判空直接 return。
    /// 全程只依赖逻辑帧与配置，无随机、无视图依赖，帧同步 / 回放确定性安全。
    /// </summary>
    public class FsBossMadService
    {
        public bool Active { get; private set; }
        public P10BattleEventFightType Type { get; private set; }
        public bool IsBoss => Type == P10BattleEventFightType.Boss;  // BOSS=true；精英与普通波=false
        public int PhaseIndex { get; private set; }                 // 已完成段数 = 已发狂暴次数（也是"当前段颜色索引"）
        public float PhaseDuration { get; private set; }
        public float PhaseElapsed { get; private set; }
        public float Progress01 => PhaseDuration <= 0 ? 0 : Mathf.Clamp01(PhaseElapsed / PhaseDuration);

        // 私有状态
        private P10BattleSetting settings;
        private List<string> buffKeys = new List<string>();
        /// <summary>已走过时长的峰值（累计，只增不减）：回退下限 = peakElapsed × BossMadRollbackFloorRatio</summary>
        private float peakElapsed;

        /// <summary>段时长：段号越界（波次超过配置段数）时取最后一个</summary>
        private float DurationAt(int phase)
        {
            if (settings == null || settings.BossMadDurations == null || settings.BossMadDurations.Length == 0)
                return 0f;
            return settings.BossMadDurations[Mathf.Min(phase, settings.BossMadDurations.Length - 1)];
        }

        /// <summary>段 BUFF key：段号越界时取最后一个</summary>
        private string BuffKeyAt(int phase)
        {
            if (buffKeys == null || buffKeys.Count == 0)
                return "";
            return buffKeys[Mathf.Min(phase, buffKeys.Count - 1)];
        }

        public void StartWave(FsBattleLogic battle, WaveData_Enemies wave)
        {
            ResetAll();
            if (battle == null || wave == null) { Diag("wave/battle null"); return; }

            var fightData = battle.DataService.GetBattleEventFightData(wave.EventIndex);
            if (fightData == null) { Diag($"no fightData eventIndex={wave.EventIndex.Value}"); return; }

            // 战斗类型门槛：挑战关 / 世界地图 / 爬塔。不再按 EventFightType 限制精英或 BOSS。
            var battleType = P10Ext.GetBattleType(battle);
            if (!IsBossMadBattleType(battleType)) { Diag($"battleType={battleType} not enabled"); return; }

            Type = (P10BattleEventFightType)fightData.EventFightType;

            settings = battle.P10DataService.GetBattleSetting();
            if (settings == null || settings.BossMadEnable != 1
                || settings.BossMadDurations == null || settings.BossMadDurations.Length == 0)
            { Diag($"settings null={settings == null} enable={settings?.BossMadEnable}"); return; }

            ResolveBuffKeys(battle, fightData.BossMadBuff);
            if (buffKeys.Count == 0)
            {
                Diag($"无可用狂暴 BUFF key，raw={fightData.BossMadBuff}");
                return;
            }

            PhaseIndex = 0;
            PhaseElapsed = 0f;
            peakElapsed = 0f;
            PhaseDuration = DurationAt(0);
            Active = true;

            Diag($"start battleType={battleType} fightType={Type} durations={settings.BossMadDurations.Length} buffs={string.Join("/", buffKeys)}");

            RaisePhaseStart(battle);
        }

        /// <summary>
        /// 战意条门槛诊断。默认静默：FsDebug 只在宿主注入 ILogger 后才输出，而 BattleLab
        /// 批量跑会按局落 stderr，逐波打印会污染产物。需要排查门槛时设环境变量
        /// P10_TRACE_BOSSMAD=1（与 UnitLifecycleTrace 的 P10_TRACE_LIFECYCLE 同一约定）。
        /// </summary>
        private static void Diag(string message)
        {
            if (!TraceEnabled) return;
            Console.Error.WriteLine("[BossMadDiag] " + message);
        }

        private static bool? traceEnabled;
        private static bool TraceEnabled
        {
            get
            {
                if (traceEnabled == null)
                    traceEnabled = Environment.GetEnvironmentVariable("P10_TRACE_BOSSMAD") == "1";
                return traceEnabled.Value;
            }
        }

        /// <summary>
        /// 战意条生效的战斗类型：挑战关、世界地图、爬塔（含天赋爬塔）。
        /// 新增类型在此扩展；主线 / 竞技场 / 雷达掠夺不启用。
        /// </summary>
        private static bool IsBossMadBattleType(MapLevelBattleType battleType)
        {
            switch (battleType)
            {
                case MapLevelBattleType.ChallengeBattle:
                case MapLevelBattleType.WorldMapBattle:
                case MapLevelBattleType.TowerBattle:
                case MapLevelBattleType.TalentTowerBattle:
                    return true;
                default:
                    return false;
            }
        }

        public void Tick(FsBattleLogic battle, FsCmd cmd)
        {
            if (!Active || battle == null) return;

            // 敌人全灭 → 停止（条隐藏，避免收尾期还在读秒）
            var enemies = new List<FsUnitLogic>();
            battle.EntityService.CollectEnemyUnits(enemies);
            bool anyAlive = false;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] != null && enemies[i].IsLive()) { anyAlive = true; break; }
            }
            if (!anyAlive) { Stop(battle); return; }

            PhaseElapsed += battle.GetFrameDeltaTime(cmd);
            peakElapsed += battle.GetFrameDeltaTime(cmd);  // 累计已走过峰值

            // 走满 → 发狂暴；段号越界时 DurationAt 取最后一段时长
            int guard = 0;
            while (PhaseElapsed >= PhaseDuration && guard++ < 8)
            {
                GrantBerserk(battle, cmd);
                PhaseIndex++;
                PhaseElapsed = 0f;
                peakElapsed = 0f;
                PhaseDuration = DurationAt(PhaseIndex);
                RaisePhaseStart(battle);                                            // 进入新一段 → 通知视图换色/复位
            }
        }

        public void OnPlayerDamageSingle(FsBattleLogic battle, FsDamageSingleInfo info)
        {
            if (!Active || battle == null || info == null || info.Source == null || info.Target == null) return;
            if (info.Source.TeamID != BattleUnitTeam.Player || info.Target.TeamID != BattleUnitTeam.Enermy) return;
            if (info.FinalDamage <= 0) return;   // 覆盖闪避 / 无效段（Miss 段 FinalDamage=0）

            // 回退下限 = 已走过时长的峰值 × FloorRatio（累计，只增不减）：
            // 受击必定回退，但单次回退最多回退到当前段已走过峰值的一半，非当前值的一半。
            PhaseElapsed = Mathf.Max(
                PhaseElapsed - settings.BossMadDamageRollback,
                peakElapsed * settings.BossMadRollbackFloorRatio);
        }

        public void Stop(FsBattleLogic battle)
        {
            if (!Active) return;
            Active = false;

            if (battle != null)
            {
                var evt = GameEvent.Create<GE_BattlePhase_BossMadEnd>(battle.GetCurrentCmd());
                evt.RaiseToBattle(battle);
                evt.Recycle();
            }
        }

        // 解析 + 校验 BUFF 列表：按 | / # 拆，去空；空则回退默认 key；逐 key GetBuffData 校验，缺失丢弃 + 告警
        private void ResolveBuffKeys(FsBattleLogic battle, string raw)
        {
            buffKeys.Clear();

            var rawKeys = string.IsNullOrEmpty(raw)
                ? new string[0]
                : raw.Split(new char[] { '|', '#' }, StringSplitOptions.RemoveEmptyEntries);

            var list = new List<string>();
            for (int i = 0; i < rawKeys.Length; i++)
            {
                var k = rawKeys[i].Trim();
                if (!string.IsNullOrEmpty(k)) list.Add(k);
            }

            if (list.Count == 0)
            {
                // Fight 行未配 BossMadBuff 时的回退：BOSS 用 Boss，精英与普通波（Normal）统一用 Elite。
                // 普通波复用精英 BUFF 是有意为之，避免为小怪波新增一套默认值；需要区分时在 Fight 行显式配 BossMadBuff。
                string fallback = Type == P10BattleEventFightType.Boss
                    ? settings.BossMadBuffDefaultBoss
                    : settings.BossMadBuffDefaultElite;
                if (!string.IsNullOrEmpty(fallback)) list.Add(fallback);
            }

            for (int i = 0; i < list.Count; i++)
            {
                var key = list[i];
                if (battle.DataService.GetBuffData(key) == null)
                {
                    FsDebug.LogWarning($"[BossMad] buff key 不存在，跳过: {key}");
                    continue;
                }
                buffKeys.Add(key);
            }
        }

        private void GrantBerserk(FsBattleLogic battle, FsCmd cmd)
        {
            var buffKey = BuffKeyAt(PhaseIndex);
            if (string.IsNullOrEmpty(buffKey)) return;
            if (battle.DataService.GetBuffData(buffKey) == null)
            {
                FsDebug.LogWarning($"[BossMad] buff key 不存在，跳过本段狂暴: {buffKey}");
                return;
            }

            var units = new List<FsUnitLogic>();
            battle.EntityService.CollectEnemyUnits(units);   // 含死亡单位，下面过滤

            var castInfo = FsBuffCastInfo.Create();
            castInfo.Source = null;         // 系统来源
            castInfo.SourceSkill = null;
            castInfo.Target = null;
            castInfo.BuffCnt = 1;
            castInfo.castBuffResult = new FsBuffInfoProcessTag[1];

            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit == null || !unit.IsLive()) continue;   // 已死掉的 enermy 不挂狂暴

                var caster = new FsBuffCaster { buffKey = buffKey };
                var buffInfo = FsBuffSingleCasterInfo.Create(battle, null, unit, caster, 0, castInfo);
                FsBuffSingleCasterInfo.SetupBuffCasterInfo(battle, buffInfo, caster);
                unit.AddBuff(battle, cmd, castInfo, buffInfo);
                FsBuffSingleCasterInfo.Remove(buffInfo);
            }

            FsBuffCastInfo.Remove(castInfo);
            FsDebug.Log($"[BossMad] grant {buffKey} to {units.Count} enemy units (phase={PhaseIndex})");
        }

        private void RaisePhaseStart(FsBattleLogic battle)
        {
            if (battle == null) return;
            FsDebug.Log($"[BossMad] RaisePhaseStart phase={PhaseIndex} isBoss={IsBoss} duration={PhaseDuration}");
            var evt = GameEvent.Create<GE_BattlePhase_BossMadPhaseStart>(battle.GetCurrentCmd());
            evt.IsBoss = IsBoss;
            evt.PhaseIndex = PhaseIndex;
            evt.Duration = PhaseDuration;
            evt.RaiseToBattle(battle);
            evt.Recycle();
        }

        private void ResetAll()
        {
            Active = false;
            Type = P10BattleEventFightType.Normal;
            PhaseIndex = 0;
            PhaseDuration = 0f;
            PhaseElapsed = 0f;
            peakElapsed = 0f;
            settings = null;
            buffKeys.Clear();
        }
    }
}
