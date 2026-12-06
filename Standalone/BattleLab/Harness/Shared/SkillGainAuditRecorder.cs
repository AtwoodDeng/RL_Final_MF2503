#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using FrameSyncBattle;

namespace P10Battle.Harness
{
    /// <summary>Opt-in, streaming measured effects. No editor history capacity limit.</summary>
    internal sealed class SkillGainAuditRecorder : IDisposable
    {
        private readonly HarnessBattle battle;
        private readonly StreamWriter output;
        private readonly Dictionary<FsArmorInfo, int> armorBefore = new Dictionary<FsArmorInfo, int>();
        private long count;
        private readonly string directory;
        public SkillGainAuditRecorder(HarnessBattle battle, string directory)
        {
            this.battle = battle;
            this.directory = directory;
            Directory.CreateDirectory(directory);
            output = new StreamWriter(Path.Combine(directory, "skill_gain_events.jsonl"), false);
            P10BattleAuditTrace.RecordCompleted += Damage;
            battle.LogicEventHandler.GRegist<GE_AnyUnitArmorBefore>(ArmorBefore);
            battle.LogicEventHandler.GRegist<GE_AnyUnitArmorAfter>(ArmorAfter);
        }
        private void Write(object value) { output.WriteLine(JsonSerializer.Serialize(value)); count++; }
        private void Damage(FsBattleLogic owner, P10BattleAuditTrace.DamageRecord r)
        {
            if (!ReferenceEquals(owner, battle)) return;
            Write(new {
                kind = r.IsHeal ? "heal" : "damage", frame = r.Frame, skill = r.SkillKey,
                source = r.SourceUnitId, sourceHero = r.SourceHeroId,
                sourceTeam = r.SourceSnapshot?.Team, sourcePosition = r.SourceSnapshot?.Position,
                target = r.TargetUnitId, targetTeam = r.TargetSnapshot?.Team,
                damageType = (int)r.DamageType, tags = (int)r.Tags,
                calculated = r.FinalValues.Where(v => v > 0).Sum(v => (double)v),
                hpDelta = r.AppliedHpDelta, armorDelta = r.AppliedArmorDelta,
                hpBefore = r.HpBefore, hpAfter = r.HpAfter,
                armorBefore = r.ArmorBefore, armorAfter = r.ArmorAfter
            });
        }
        private void ArmorBefore(GE_AnyUnitArmorBefore e)
        {
            if (e?.ArmorInfo?.Target != null) armorBefore[e.ArmorInfo] = e.ArmorInfo.Target.ArmorCurrent;
        }
        private void ArmorAfter(GE_AnyUnitArmorAfter e)
        {
            var info = e?.ArmorInfo;
            if (info == null) return;
            try {
                if (info.Target == null || !armorBefore.TryGetValue(info, out var before)) return;
                Write(new {
                    kind = "armor", frame = battle.FrameIndex, skill = info.Skill?.Key,
                    source = info.Source?.Data?.Id, sourceHero = info.Source?.HeroId,
                    sourceTeam = info.Source?.TeamID.ToString(), sourcePosition = info.Source?.PositionID.ToString(),
                    target = info.Target.Data?.Id, targetTeam = info.Target.TeamID.ToString(),
                    given = Math.Max(0, info.Target.ArmorCurrent - before),
                    nominal = Math.Max(0, info.FinalArmor),
                    armorBefore = before, armorAfter = info.Target.ArmorCurrent
                });
            } finally { armorBefore.Remove(info); }
        }
        public void Dispose()
        {
            P10BattleAuditTrace.RecordCompleted -= Damage;
            battle.LogicEventHandler.GUnRegist<GE_AnyUnitArmorBefore>(ArmorBefore);
            battle.LogicEventHandler.GUnRegist<GE_AnyUnitArmorAfter>(ArmorAfter);
            output.Dispose();
            File.WriteAllText(Path.Combine(directory, "skill_gain_audit.json"),
                JsonSerializer.Serialize(new { version = "skill_gain_events_v1", events = count,
                    pendingArmor = armorBefore.Count, closed = true }));
        }
    }
}
#endif
