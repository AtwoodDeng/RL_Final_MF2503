using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FrameSyncBattle;
using Game.Hotfix;

namespace P10Battle.Harness
{
    // Research-only observer. Never changes wave scheduling or combat state.
    internal sealed class CombatLedger : IDisposable
    {
        public const string Version = "mainline_combat_ledger_v1";
        private readonly HarnessBattle battle;
        private readonly string episode;
        private readonly Dictionary<string, string> scheduled = new Dictionary<string, string>();
        private readonly HashSet<WaveData_Enemies> direct = new HashSet<WaveData_Enemies>();
        private readonly HashSet<string> claimed = new HashSet<string>();
        private readonly Dictionary<WaveData_Enemies, Entry> instances = new Dictionary<WaveData_Enemies, Entry>();
        private readonly List<Entry> settled = new List<Entry>();
        private Entry active;
        private int serial;

        internal sealed class Entry
        {
            public string FightInstanceId { get; set; }
            public string Source { get; set; }
            public string Difficulty { get; set; }
            public string SourceEvidence { get; set; }
            public bool Completed { get; set; }
            public int WinTeam { get; set; }
            public int StartFrame { get; set; }
            public int SettledFrame { get; set; }
            public long EventId { get; set; }
            public int MonsterWaveIndex { get; set; }
        }

        private static string Key(long map, int wave, long evt, int monster) => $"{map}:{wave}:{evt}:{monster}";
        private static string Key(WaveData_Enemies wave) => Key(wave.MapLevelId.Value, wave.WaveIndex, wave.EventIndex.Value, wave.MonsterWaveIndex);
        private string Difficulty(BattleWaveEventID id)
        {
            var row = battle.DataService.GetBattleEventFightData(id);
            return row?.EventFightType switch { 1 => "normal", 2 => "elite", 3 => "boss", _ => "unknown" };
        }

        public CombatLedger(HarnessBattle battle, string episode, IEnumerable<IWaveData> initial)
        {
            this.battle = battle; this.episode = episode;
            foreach (var wave in initial)
            {
                if (wave is WaveData_Enemies enemy) direct.Add(enemy);
                if (wave is WaveData_P10BattleEvent evt && evt.MechanismType == P10BattleEventMechanismType.Battle)
                {
                    // These four fields are inherited by Fight_InsertBattle_State. Scout
                    // uses its own event ID; runtime events are not in this frozen schedule.
                    var key = Key(evt.MapLevelId.Value, evt.WaveIndex, evt.EventIndex.Value, evt.MonsterWaveIndex);
                    if (scheduled.ContainsKey(key)) throw new InvalidDataException("Ambiguous initial Fight identity");
                    scheduled.Add(key, Difficulty(evt.EventIndex));
                }
            }
            battle.LogicEventHandler.GRegist<GE_BattlePhase_WaveFunctionalStart>(OnStart);
            battle.LogicEventHandler.GRegist<GE_BattlePhase_FinishFight>(OnFinish);
        }

        private void OnStart(GE_BattlePhase_WaveFunctionalStart evt)
        {
            if (evt.phase != FsWavePhase.Fight) return;
            var wave = battle.CurrentWaveData as WaveData_Enemies;
            if (wave == null) throw new InvalidDataException("Fight start without enemy wave");
            if (instances.ContainsKey(wave)) return; // FSM re-entry, not a new combat.
            if (active != null) throw new InvalidDataException("New combat before prior settlement");
            var key = Key(wave);
            var mainline = direct.Contains(wave) || (scheduled.ContainsKey(key) && claimed.Add(key));
            active = new Entry { FightInstanceId = $"{episode}:fight:{++serial}",
                Source = mainline ? "mainline" : "extra",
                Difficulty = scheduled.TryGetValue(key, out var kind) ? kind : Difficulty(wave.EventIndex),
                SourceEvidence = mainline ? "initial_stage_schedule_and_inherited_fight_identity" : "runtime_insert_or_repeat",
                StartFrame = battle.FrameIndex, EventId = wave.EventIndex.Value, MonsterWaveIndex = wave.MonsterWaveIndex };
            instances.Add(wave, active);
        }

        private void OnFinish(GE_BattlePhase_FinishFight evt)
        {
            // Core can emit FinishFight again from OnLeave. Only a started, unsettled
            // instance can produce a ledger row; never synthesize timeout settlements.
            if (active == null) return;
            if (evt.winTeam != FsBattleWave_Team.PlayerTeam && evt.winTeam != FsBattleWave_Team.EnermyTeam)
                throw new InvalidDataException("Combat settlement missing winner");
            active.Completed = true; active.WinTeam = (int)evt.winTeam;
            active.SettledFrame = battle.FrameIndex;
            settled.Add(active); active = null;
        }

        public object Snapshot() => new { version = Version, episodeId = episode, fights = settled.ToArray() };
        public void Dispose()
        {
            battle.LogicEventHandler.GUnRegist<GE_BattlePhase_WaveFunctionalStart>(OnStart);
            battle.LogicEventHandler.GUnRegist<GE_BattlePhase_FinishFight>(OnFinish);
        }
    }
}
