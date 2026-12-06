using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using FrameSyncBattle;
using Game.Hotfix;

namespace P10Battle.Harness
{
    /// <summary>无头战斗循环 + summary.json 输出。</summary>
    public static class BattleRunner
    {
        public sealed class RunResult
        {
            public bool Completed;
            public bool TimedOut;
            public string ExitReason;
            public int Frames;
            public int WinTeam;
            public string FinalPlayState;
            public double RealSeconds;
            public double LogicSeconds;
            public int BlockCount;
            public List<string> Errors = new List<string>();
            public List<WaveRecord> BattleWaves = new List<WaveRecord>();
            /// <summary>我方逐单位统计（保持旧语义：只含 Player 队）。</summary>
            public List<UnitStatRecord> UnitStats = new List<UnitStatRecord>();
            /// <summary>敌方逐单位统计（新增；与 UnitStats 同结构，按 team+站位分 key）。</summary>
            public List<UnitStatRecord> EnemyStats = new List<UnitStatRecord>();
        }

        public sealed class UnitStatRecord
        {
            public string UnitId { get; set; }
            /// <summary>Player / Enermy。</summary>
            public string Team { get; set; }
            public string PosRow { get; set; }
            public int PosIndex { get; set; }
            public int Level { get; set; }
            public int Star { get; set; }
            public long Damage { get; set; }
            public long Heal { get; set; }
            /// <summary>有效护甲获得量（After 事件时 ArmorCurrent 的增量；受上限夹紧，负值/溢出不计）。</summary>
            public long ArmorGain { get; set; }
            public long DamageTaken { get; set; }
            public double Dps { get; set; }
            public double Hps { get; set; }
        }

        public sealed class WaveRecord
        {
            public int Index { get; set; }
            public long MapLevelId { get; set; }
            public int WaveIndex { get; set; }
            public long EventId { get; set; }
            public int MonsterWaveIndex { get; set; }
            public int StartFrame { get; set; }
            public int EndFrame { get; set; }
            public bool Cleared { get; set; }
            public int AliveCount { get; set; }
            public float HpPct { get; set; }
            /// <summary>本场结束时敌方存活数 / 敌方血量比例（新增，便于双方对比）。</summary>
            public int EnemyAliveCount { get; set; }
            public float EnemyHpPct { get; set; }
            public double LogicSeconds { get; set; }
            public string EndReason { get; set; }
        }

        public static RunResult Run(HarnessBattle battle, BattleJsonConfig cfg, AutoResponder responder, string outDir)
        {
            var result = new RunResult();
            var dt = 1f / cfg.Fps;
            var stopwatch = Stopwatch.StartNew();
            var guardTicks = 0;
            var blockWaiting = 0;
#if UNITY_EDITOR
            using var skillGainAudit = cfg.SkillGainAudit ? new SkillGainAuditRecorder(battle, outDir) : null;
#else
            if (cfg.SkillGainAudit) throw new InvalidOperationException("skillGainAudit requires the audit build");
#endif

            try
            {
                battle.StartBattle();
            }
            catch (Exception ex)
            {
                result.Errors.Add($"StartBattle 异常: {ex}");
                result.ExitReason = "StartBattleException";
                return result;
            }

            var maxTicks = Math.Max(1000, cfg.MaxFrames * 4);
            var recorder = new WaveRecorder(battle);
            var unitStats = new UnitStatRecorder(battle);
            var tick = 0;
            while (battle.PlayState == FsBattlePlayState.Play)
            {
                if (cfg.ArenaTimeLimitSeconds > 0 &&
                    battle.StartData.BigMapData?.BattleType == MapLevelBattleType.ArenaBattle &&
                    battle.LogicTime >= cfg.ArenaTimeLimitSeconds)
                {
                    battle.EndBattleForce(FsBattleLogic.EnemyTeam);
                    result.ExitReason = "ArenaTimeLimit";
                    break;
                }
                if (++tick > maxTicks)
                {
                    result.TimedOut = true;
                    result.ExitReason = "MaxTicksExceeded";
                    result.Errors.Add($"超过最大迭代 {maxTicks}（frames={battle.FrameIndex}）");
                    break;
                }
                if (battle.FrameIndex > cfg.MaxFrames)
                {
                    result.TimedOut = true;
                    result.ExitReason = "MaxFramesExceeded";
                    result.Errors.Add($"超过 maxFrames={cfg.MaxFrames}");
                    break;
                }

                var cmd = new FsCmd
                {
                    LogicFrameIndex = battle.FrameIndex,
                    battlePlaySpeed = 1f
                };

                recorder.Sample();

                if (battle.GameBlock != null)
                {
                    var ret = battle.GameBlock.CheckBlock(battle, dt);
                    if (ret == 0)
                    {
                        if (++blockWaiting > 600)
                        {
                            result.ExitReason = "BlockDeadlock";
                            result.Errors.Add($"交互块等待超过 600 次 tick（frame={battle.FrameIndex}）");
                            break;
                        }
                        continue;
                    }
                    blockWaiting = 0;
                    battle.ClearBlock();
                    cmd.BlockReturn = ret;
                }

                battle.Update(dt, cmd);
                recorder.Sample();
                guardTicks = 0;
            }

            result.Frames = battle.FrameIndex;
            result.WinTeam = battle.WinTeam;
            result.FinalPlayState = battle.PlayState.ToString();
            result.BlockCount = responder.Records.Count;
            result.Completed = battle.PlayState == FsBattlePlayState.End;
            if (result.ExitReason == null)
                result.ExitReason = result.Completed ? "End" : "Unknown";
            result.RealSeconds = stopwatch.Elapsed.TotalSeconds;
            result.LogicSeconds = battle.LogicTime;

            // recorder.Finish 需要 Completed/WinTeam（最后一场若没收到 FinishFight，用它兜底），所以必须在上面字段赋值之后。
            result.BattleWaves = recorder.Finish(result);
            result.UnitStats = unitStats.Finish(result);

            if (!string.IsNullOrWhiteSpace(outDir))
                WriteSummary(outDir, cfg, battle, responder, result);
            return result;
        }

        private static void WriteSummary(string outDir, BattleJsonConfig cfg, HarnessBattle battle, AutoResponder responder, RunResult result)
        {
            // 口径以「实际开局数据」为准：stage 模式由关卡表决定 BattleType，配置里的 battleType 会被忽略；
            // manual 模式若用 bigMapId 取表内类型，也以 StartData 为准。缺失时回退配置解析值。
            var actualBattleType = battle.StartData?.BigMapData != null
                ? battle.StartData.BigMapData.BattleType
                : cfg.ResolvedBattleType;
            var actualDuelMode = battle.StartData != null ? battle.StartData.IsDuelMode : cfg.IsDuelMode;

            var summary = new
            {
                schemaVersion = 1,
                config = cfg.Name,
                seed = cfg.Seed,
                waveSeed = cfg.WaveSeed,
                fps = cfg.Fps,
                battleType = actualBattleType.ToString(),
                isDuelMode = actualDuelMode,
                dataTables = cfg.DataTables == null ? null : new
                {
                    dir = cfg.DataTables.Dir,
                    version = cfg.DataTables.Version,
                    sha256 = cfg.DataTables.Sha256,
                    fileCount = cfg.DataTables.FileCount,
                    mirror = cfg.DataTables.Mirror
                },
                completed = result.Completed,
                exitReason = result.ExitReason,
                timedOut = result.TimedOut,
                frames = result.Frames,
                logicSeconds = Math.Round(result.LogicSeconds, 3),
                realSeconds = Math.Round(result.RealSeconds, 3),
                winTeam = result.WinTeam,
                playState = result.FinalPlayState,
                blockCount = result.BlockCount,
                blocks = responder.Records.Select(r => new { frame = r.Frame, processor = r.Processor, code = r.Code, policy = r.Policy, key = r.Key, reason = r.Reason }),
                battleWaves = result.BattleWaves.Select(w => new
                {
                    index = w.Index,
                    mapLevelId = w.MapLevelId,
                    waveIndex = w.WaveIndex,
                    eventId = w.EventId,
                    monsterWaveIndex = w.MonsterWaveIndex,
                    startFrame = w.StartFrame,
                    endFrame = w.EndFrame,
                    cleared = w.Cleared,
                    aliveCount = w.AliveCount,
                    hpPct = Math.Round(w.HpPct, 4),
                    enemyAliveCount = w.EnemyAliveCount,
                    enemyHpPct = Math.Round(w.EnemyHpPct, 4),
                    logicSeconds = Math.Round(w.LogicSeconds, 3),
                    endReason = w.EndReason,
                }),
                unitStats = result.UnitStats.Select(u => new
                {
                    unitId = u.UnitId,
                    team = u.Team,
                    posRow = u.PosRow,
                    posIndex = u.PosIndex,
                    level = u.Level,
                    star = u.Star,
                    damage = u.Damage,
                    heal = u.Heal,
                    armorGain = u.ArmorGain,
                    damageTaken = u.DamageTaken,
                    dps = Math.Round(u.Dps, 2),
                    hps = Math.Round(u.Hps, 2),
                }),
                enemyStats = result.EnemyStats.Select(u => new
                {
                    unitId = u.UnitId,
                    team = u.Team,
                    posRow = u.PosRow,
                    posIndex = u.PosIndex,
                    level = u.Level,
                    star = u.Star,
                    damage = u.Damage,
                    heal = u.Heal,
                    armorGain = u.ArmorGain,
                    damageTaken = u.DamageTaken,
                    dps = Math.Round(u.Dps, 2),
                    hps = Math.Round(u.Hps, 2),
                }),
                selectedSkillKeys = battle.GetSelectedSkillKeys()?.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                warnings = responder.Warnings,
                errors = result.Errors
            };
            var json = JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(Path.Combine(outDir, "summary.json"), json);
        }

        /// <summary>
        /// 逐单位 DPS/HPS 统计：伤害/治疗事件按 Source/Target 累计，除以本局逻辑时长。
        /// 覆盖双方：Player → result.UnitStats，Enermy → result.EnemyStats；key = team|unitId|站位，
        /// 因此同 ID 双方不会合并。召唤物/子弹不计入（只统计 Unit）。
        /// </summary>
        private sealed class UnitStatRecorder
        {
            private readonly HarnessBattle _battle;
            private readonly Dictionary<string, UnitStatRecord> _stats =
                new Dictionary<string, UnitStatRecord>(StringComparer.Ordinal);
            private readonly List<string> _order = new List<string>();
            // 护甲事件是 Before→After 成对出现（同一个 FsArmorInfo 对象），用引用键记录 before 值算有效增量
            private readonly Dictionary<FsArmorInfo, int> _armorBefore = new Dictionary<FsArmorInfo, int>();

            public UnitStatRecorder(HarnessBattle battle)
            {
                _battle = battle;
                var start = battle.StartData;
                if (start != null)
                {
                    if (start.PlayerTeamUnits != null)
                        foreach (var u in start.PlayerTeamUnits) EnsureStartUnit(u, BattleUnitTeam.Player);
                    if (start.WaveDataList != null)
                        foreach (var wave in start.WaveDataList)
                            if (wave is WaveData_Enemies enemies && enemies.Enemies != null)
                                foreach (var u in enemies.Enemies) EnsureStartUnit(u, BattleUnitTeam.Enermy);
                }
                _battle.LogicEventHandler.GRegist<GE_AnyUnitCauseDamageAfter>(OnDamage);
                _battle.LogicEventHandler.GRegist<GE_AnyUnitHealAfter>(OnHeal);
                _battle.LogicEventHandler.GRegist<GE_AnyUnitArmorBefore>(OnArmorBefore);
                _battle.LogicEventHandler.GRegist<GE_AnyUnitArmorAfter>(OnArmorAfter);
            }

            public List<UnitStatRecord> Finish(RunResult result)
            {
                _battle.LogicEventHandler.GUnRegist<GE_AnyUnitCauseDamageAfter>(OnDamage);
                _battle.LogicEventHandler.GUnRegist<GE_AnyUnitHealAfter>(OnHeal);
                _battle.LogicEventHandler.GUnRegist<GE_AnyUnitArmorBefore>(OnArmorBefore);
                _battle.LogicEventHandler.GUnRegist<GE_AnyUnitArmorAfter>(OnArmorAfter);

                var seconds = result.LogicSeconds;
                var players = new List<UnitStatRecord>();
                result.EnemyStats.Clear();
                foreach (var key in _order)
                {
                    var s = _stats[key];
                    s.Dps = seconds > 0 ? s.Damage / seconds : 0;
                    s.Hps = seconds > 0 ? s.Heal / seconds : 0;
                    if (string.Equals(s.Team, BattleUnitTeam.Enermy.ToString(), StringComparison.Ordinal))
                        result.EnemyStats.Add(s);
                    else
                        players.Add(s);
                }
                return players;
            }

            private void OnDamage(GE_AnyUnitCauseDamageAfter evt)
            {
                var info = evt != null ? evt.DamageInfo : null;
                if (info == null) return;
                var value = SumDamage(info);
                if (value <= 0) return;

                var source = EnsureLive(info.Source);
                if (source != null) source.Damage += value;
                var target = EnsureLive(info.Target);
                if (target != null) target.DamageTaken += value;
            }

            private void OnHeal(GE_AnyUnitHealAfter evt)
            {
                var info = evt != null ? evt.DamageInfo : null;
                if (info == null) return;
                var value = SumDamage(info);
                if (value <= 0) return;
                var source = EnsureLive(info.Source);
                if (source != null) source.Heal += value;
            }

            /// <summary>护甲结算前：记录目标当前护甲，供 After 计算「有效获得量」（上限夹紧后的增量）。</summary>
            private void OnArmorBefore(GE_AnyUnitArmorBefore evt)
            {
                var info = evt != null ? evt.ArmorInfo : null;
                if (info == null || info.Target == null) return;
                _armorBefore[info] = info.Target.ArmorCurrent;
            }

            /// <summary>
            /// 护甲结算后：ArmorCurrent 的增量 = 实际获得的护甲（含套装加成、已按上限夹紧）。
            /// 只统计正值；削甲/护甲溢出为 0 不计入「恢复量」。
            /// </summary>
            private void OnArmorAfter(GE_AnyUnitArmorAfter evt)
            {
                var info = evt != null ? evt.ArmorInfo : null;
                if (info == null) return;
                try
                {
                    if (info.Target != null && _armorBefore.TryGetValue(info, out var before))
                    {
                        var gain = info.Target.ArmorCurrent - before;
                        if (gain > 0)
                        {
                            var s = EnsureLive(info.Target);
                            if (s != null) s.ArmorGain += gain;
                        }
                    }
                }
                finally
                {
                    _armorBefore.Remove(info);
                }
            }

            private void EnsureStartUnit(FsBattleStartUnitData unit, BattleUnitTeam team)
            {
                var id = UnitIdOf(unit);
                if (string.IsNullOrEmpty(id)) return;
                var pos = unit.positionID;
                var key = KeyOf(team, id, pos);
                if (_stats.ContainsKey(key)) return;

                var level = 0;
                var star = 0;
                if (unit is FsPlayerStartUnitData p && p.HeroInfo != null) { level = p.HeroInfo.Lv; star = p.HeroInfo.StarLv; }
                else if (unit is FsMonsterStartUnitData m) { level = m.Level; star = m.Star; }
                else if (unit is FsOverrideStartUnitData o && o.InitPropertyData != null) { level = o.InitPropertyData.Level; star = o.InitPropertyData.Star; }

                _stats[key] = new UnitStatRecord
                {
                    UnitId = id,
                    Team = team.ToString(),
                    PosRow = pos.Row.ToString(),
                    PosIndex = pos.Index,
                    Level = level,
                    Star = star,
                };
                _order.Add(key);
            }

            private UnitStatRecord EnsureLive(FsUnitLogic unit)
            {
                if (unit == null) return null;
                // 不按 EntityType 过滤：队伍虚拟宿主（TEAM_HOST_*）承载团队技能伤害/治疗，
                // 旧 summary 一直把它计入统计；过滤会改变既有跑测口径。
                var id = UnitIdOf(unit);
                if (string.IsNullOrEmpty(id)) return null;
                var pos = unit.PositionID;
                var key = KeyOf(unit.TeamID, id, pos);
                if (_stats.TryGetValue(key, out var s)) return s;

                s = new UnitStatRecord
                {
                    UnitId = id,
                    Team = unit.TeamID.ToString(),
                    PosRow = pos.Row.ToString(),
                    PosIndex = pos.Index,
                    Level = unit.Data?.PropertyData != null ? unit.Data.PropertyData.Level : 0,
                    Star = unit.Data?.PropertyData != null ? unit.Data.PropertyData.Star : 0,
                };
                _stats[key] = s;
                _order.Add(key);
                return s;
            }

            private static string KeyOf(BattleUnitTeam team, string id, BattlePositionID pos)
                => $"{team}|{id}|{pos.Row}|{pos.Index}";

            private static long SumDamage(FsDamageInfo info)
            {
                if (info.FinalDamageList == null) return 0;
                double sum = 0;
                for (var i = 0; i < info.FinalDamageList.Length; i++)
                {
                    if (info.FinalDamageList[i] > 0) sum += info.FinalDamageList[i];
                }
                return (long)Math.Round(sum);
            }

            private static string UnitIdOf(FsUnitLogic unit)
            {
                if (unit == null) return null;
                var data = unit.Data;
                if (data != null && !string.IsNullOrEmpty(data.Id)) return data.Id;
                return unit.TypeData != null ? unit.TypeData.Id : null;
            }

            private static string UnitIdOf(FsBattleStartUnitData unit)
            {
                if (unit == null) return null;
                if (unit is FsPlayerStartUnitData p && p.HeroInfo != null && p.HeroInfo.HeroId > 0)
                    return p.HeroInfo.HeroId.ToString();
                return unit.TypeId;
            }
        }

        /// <summary>
        /// 逐场怪物战记录：以 Core 的 GE_BattlePhase_FinishFight（每场真实战斗结束一次，带胜负）为准，
        /// 不依赖 CurrentWaveData 是否变成 WaveData_Enemies（事件波里插入的战斗波不一定成为 current）。
        /// </summary>
        private sealed class WaveRecorder
        {
            private readonly HarnessBattle _battle;
            private readonly List<WaveRecord> _records = new List<WaveRecord>();
            private readonly HashSet<string> _finishedFights = new HashSet<string>();
            private WaveData_Enemies _pendingWave;
            private int _pendingStartFrame;
            private double _pendingStartLogic;

            public WaveRecorder(HarnessBattle battle)
            {
                _battle = battle;
                _battle.LogicEventHandler.GRegist<GE_BattlePhase_FinishFight>(OnFinishFight);
            }

            public void Sample()
            {
                if (_battle.ProcessorHelper == null) return;
                var combat = _battle.ProcessorHelper.GetNearestCombatWave() as WaveData_Enemies;
                if (combat == null) return;
                if (_finishedFights.Contains(FightKey(combat))) return;
                if (ReferenceEquals(combat, _pendingWave)) return;

                _pendingWave = combat;
                _pendingStartFrame = _battle.FrameIndex;
                _pendingStartLogic = _battle.LogicTime;
            }

            private static string FightKey(WaveData_Enemies wave)
            {
                return wave.EventIndex.Value.ToString() + ":" + wave.MonsterWaveIndex;
            }

            private void OnFinishFight(GE_BattlePhase_FinishFight evt)
            {
                // 只有确实开打过的波才记录：FinishFight 在最后一波收尾时可能重复发（状态 OnLeave 二次进入），
                // 没有 pending 就忽略，避免给同一场战斗记两条。
                var wave = _pendingWave;
                if (wave == null) return;

                var key = FightKey(wave);
                if (_finishedFights.Contains(key)) return;
                _finishedFights.Add(key);

                var record = BuildRecord(wave, evt.winTeam == FsBattleWave_Team.PlayerTeam, "finishFight");
                _records.Add(record);
                _pendingWave = null;
            }

            public List<WaveRecord> Finish(RunResult runResult)
            {
                // 开打但没有 FinishFight（超时/卡死/异常）→ 记一场未通过，便于定位死在哪一波。
                if (_pendingWave != null)
                {
                    _records.Add(BuildRecord(_pendingWave,
                        runResult.Completed && runResult.WinTeam == (int)BattleUnitTeam.Player,
                        runResult.ExitReason ?? "unfinished"));
                    _pendingWave = null;
                }
                _battle.LogicEventHandler.GUnRegist<GE_BattlePhase_FinishFight>(OnFinishFight);
                return _records;
            }

            private WaveRecord BuildRecord(WaveData_Enemies wave, bool cleared, string endReason)
            {
                var record = new WaveRecord
                {
                    Index = _records.Count,
                    MapLevelId = wave.MapLevelId.Value,
                    WaveIndex = wave.WaveIndex,
                    EventId = wave.EventIndex.Value,
                    MonsterWaveIndex = wave.MonsterWaveIndex,
                    StartFrame = _pendingStartFrame,
                    EndFrame = _battle.FrameIndex,
                    Cleared = cleared,
                    EndReason = endReason,
                    LogicSeconds = Math.Max(0d, _battle.LogicTime - _pendingStartLogic),
                };

                var alive = new List<FsUnitLogic>();
                _battle.EntityService?.CollectAlivePlayerUnits(alive);
                long hp = 0, hpMax = 0;
                for (var i = 0; i < alive.Count; i++)
                {
                    var unit = alive[i];
                    if (unit == null) continue;
                    if (unit.HpCurrent > 0) hp += unit.HpCurrent;
                    if (unit.HpMax > 0) hpMax += unit.HpMax;
                }
                record.AliveCount = alive.Count;
                record.HpPct = hpMax > 0 ? (float)((double)hp / hpMax) : 0f;

                // 敌方存活/血量（新增，便于双方逐波对比）；CollectEnemyUnits 含死亡单位，需自行过滤 IsLive
                var enemies = new List<FsUnitLogic>();
                _battle.EntityService?.CollectEnemyUnits(enemies);
                long eHp = 0, eHpMax = 0;
                var eAlive = 0;
                for (var i = 0; i < enemies.Count; i++)
                {
                    var unit = enemies[i];
                    if (unit == null || !unit.IsLive()) continue;
                    eAlive++;
                    if (unit.HpCurrent > 0) eHp += unit.HpCurrent;
                    if (unit.HpMax > 0) eHpMax += unit.HpMax;
                }
                record.EnemyAliveCount = eAlive;
                record.EnemyHpPct = eHpMax > 0 ? (float)((double)eHp / eHpMax) : 0f;
                return record;
            }
        }
    }
}
