using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using FrameSyncBattle;
using Game.Hotfix;

namespace P10Battle.Harness
{
    // Opt-in diagnostics only; observes the frozen Core without changing battle rules.
    internal sealed class UnitLifecycleTrace : IDisposable
    {
        private readonly FsBattleLogic battle;
        private readonly System.IO.StreamWriter output;
        private readonly Dictionary<FsUnitLogic, string> last = new Dictionary<FsUnitLogic, string>();
        private readonly List<Action> detach = new List<Action>();
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

        public UnitLifecycleTrace(FsBattleLogic battle, string directory)
        {
            this.battle = battle;
            if (Environment.GetEnvironmentVariable("P10_TRACE_LIFECYCLE") == "1")
                output = new System.IO.StreamWriter(System.IO.Path.Combine(directory, "lifecycle.ndjson"));
        }

        private object State(FsUnitLogic u) => new { hp = u.HpCurrent, hpMax = u.HpMax,
            rawHpMax = u.Property.GetRaw(FsUnitPropertyType.HpMax), baseHpMax = u.Property.GetBase(FsUnitPropertyType.HpMax),
            dead = u.IsDead, pending = u.PendingRelive, removed = u.IsRemoved,
            deadTimer = DecisionSnapshot.Member(u, "DeadTimer"), removeTime = DecisionSnapshot.Member(u, "DeadRemoveTime"),
            reviveEnabled = battle.P10DataService.GetBattleSetting().Fight_ReviveEnabled };

        private void Write(FsUnitLogic u, string kind, object detail)
        {
            output.WriteLine(JsonSerializer.Serialize(new { frame = battle.FrameIndex, unit = u.Data?.Id, entity = u.Id,
                kind, wave = battle.CurrentWaveData?.WaveIndex, processor = battle.ProcessorHelper.CurrentProcessor?.GetDebugInfo(),
                state = State(u), detail }));
            output.Flush();
        }

        public void AfterFrame()
        {
            if (output == null) return;
            foreach (var u in battle.EntityService.Units.Where(x => x.TeamID == BattleUnitTeam.Player && !x.IsTeamHost))
            {
                if (!last.ContainsKey(u))
                {
                    var numeric = typeof(FsUnitProperty).GetProperty("Properties", Flags).GetValue(u.Property);
                    var listener = typeof(NumericProperties).GetField("LimitedValueChangeEvent", Flags);
                    var original = (Action<int, int, int>)listener.GetValue(numeric);
                    Action<int, int, int> observe = (type, before, after) =>
                    {
                        if (type != (int)FsUnitPropertyType.HpMax) return;
                        var values = (Dictionary<int, int>)typeof(NumericProperties).GetField("NumericDic", Flags).GetValue(numeric);
                        int start = (type + 1) * 1000;
                        Write(u, "HpMax", new { before, after,
                            layers = values.Where(x => x.Key >= start && x.Key < start + 1000).ToDictionary(x => x.Key, x => x.Value),
                            stack = Environment.StackTrace });
                    };
                    listener.SetValue(numeric, original + observe);
                    detach.Add(() => listener.SetValue(numeric, original));
                    last[u] = null;
                }
            }
            foreach (var u in last.Keys.ToArray())
            {
                // Timer ticks alone are deliberately omitted; capture timers at meaningful transitions.
                string signature = $"{u.HpMax}/{u.IsDead}/{u.PendingRelive}/{u.IsRemoved}";
                if (last[u] != signature) { Write(u, "State", null); last[u] = signature; }
            }
        }

        public void Dispose() { foreach (var action in detach) action(); output?.Dispose(); }
    }
}
