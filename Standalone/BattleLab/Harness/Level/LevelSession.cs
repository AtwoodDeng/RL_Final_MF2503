using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using FrameSyncBattle;
using Game.Hotfix;

namespace P10Battle.Harness
{
    internal sealed class LevelSession : IDisposable
    {
        private readonly LevelWire wire;
        private readonly string episode, outDir;
        private readonly BattleJsonConfig config;
        private readonly HarnessBattle battle;
        private readonly double timeout;
        private readonly int snapshotSchema;
        private readonly StreamWriter protocol, decisions, damage;
        private readonly UnitLifecycleTrace lifecycle;
        private readonly CombatLedger combatLedger;
        private List<BattleSkillSelectionItem> items;
        private int serial;
        private int? pending;
        private string pendingKey;
        private int pendingPayload;
        private object branchCandidates;
        private readonly Dictionary<int, FsUnitLogic> entities = new Dictionary<int, FsUnitLogic>();
        private readonly Dictionary<int, long> dealt = new Dictionary<int, long>(), taken = new Dictionary<int, long>();

        public LevelSession(LevelWire wire, string episode, BattleJsonConfig config, HarnessBattle battle, string outDir, double timeout, int snapshotSchema = 2, bool recordArtifacts = true, IEnumerable<IWaveData> initialWaves = null)
        {
            combatLedger = new CombatLedger(battle, episode, initialWaves ?? Array.Empty<IWaveData>());
            this.snapshotSchema = snapshotSchema;
            this.wire = wire; this.episode = episode; this.config = config; this.battle = battle; this.outDir = outDir; this.timeout = timeout;
            // summary.json is always produced by BattleRunner; the three diagnostic streams below are
            // only for episodes whose evidence is actually read later. Evaluation sweeps run thousands of
            // episodes that no script parses, so they request artifacts=summary and skip these writers.
            if (recordArtifacts)
            {
                protocol = new StreamWriter(Path.Combine(outDir, "protocol.ndjson"));
                decisions = new StreamWriter(Path.Combine(outDir, "decisions.ndjson"));
                damage = new StreamWriter(Path.Combine(outDir, "damage.ndjson"));
            }
            lifecycle = new UnitLifecycleTrace(battle, outDir);
            battle.LogicEventHandler.GRegist<GE_AnyUnitCauseDamageAfter>(OnDamage);
        }
        private void Send(string type, object data, int? id = null)
        {
            // wire.Send must run even when artifact recording is off: put it outside the null-conditional,
            // which would otherwise short-circuit the argument and drop the message entirely.
            var line = wire.Send(type, data, episode, id);
            protocol?.WriteLine(line);
            protocol?.Flush();
        }

        public FsSelectionContext Context(FsBattleLogic b, IFsBattleWaveProcessor processor)
        {
            branchCandidates = null;
            items = null;
            var current = DecisionSnapshot.State(processor);
            var currentName = current?.GetType().Name;
            if (snapshotSchema >= 2 && (currentName == "FsBattleWave_P10BattleEvent_Adventure_State" ||
                currentName == "FsBattleWave_BattleEventUIScoutPage_State"))
                return EventDecisionAdapters.Binary(b, processor, out branchCandidates);
            if (currentName == "FsBattleWave_P10BattleEvent_Combo_State")
            {
                var entries = new[] { DecisionSnapshot.Member(current, "m_LeftEntry") as FsComboPoolEntry,
                    DecisionSnapshot.Member(current, "m_RightEntry") as FsComboPoolEntry };
                if (entries.Any(x => x == null)) throw new InvalidDataException("Missing visible Combo directions");
                var rarities = new[] { Convert.ToInt32(DecisionSnapshot.Member(current, "m_LeftRarity")), Convert.ToInt32(DecisionSnapshot.Member(current, "m_RightRarity")) };
                var options = entries.Select((x, i) => new FsSelectionOption { Slot = i, Selectable = true,
                    Key = $"combo:{x.Type}:{x.TargetId}:{x.TargetCharacterId}", CharacterId = x.TargetCharacterId, Rarity = rarities[i] }).ToList();
                var categories = new Dictionary<int, string> { [11]="HeroSkill", [12]="HeroProperty", [21]="CampSkill", [22]="TeamProperty", [31]="JobSkill", [32]="TeamProperty" };
                branchCandidates = entries.Select((x, i) => new { candidateIndex = i, payload = i, key = options[i].Key,
                    rawCardKey = options[i].Key, target = x.TargetCharacterId, targetGroup = x.TargetId,
                    rarity = rarities[i], category = categories[x.Type], present = true, selectable = true,
                    status = "Valid", branch = true, main = (object)null, secondary = (object)null }).ToArray();
                var comboWave = b.CurrentWaveData as WaveData_P10BattleEvent;
                int comboCount = System.Math.Max(1, b.DataService.GetBattleEventComboData(comboWave.EventIndex)?.Count ?? 1);
                return FsSelectionContextBuilder.FromOptions(b, FsSelectionKind.Select, processor.GetType().Name,
                    currentName, 0, comboCount, 0, 0, options);
            }
            if (currentName == "FsBattleWave_SelectUpgradeTypeState")
            {
                var available = BattleEventUtility.GetUpgradeTypeOptions();
                var payloads = new[] { available.LeftUpgradeType, available.RightUpgradeType };
                var options = payloads.Select(x => new FsSelectionOption { Key = "upgradeType:" + x, Selectable = true }).ToList();
                var context = FsSelectionContextBuilder.FromOptions(b, FsSelectionKind.EnumChoice, processor.GetType().Name,
                    currentName, 0, 1, 0, 0, options);
                for (var i = 0; i < options.Count; i++) options[i].Slot = payloads[i];
                branchCandidates = payloads.Select((p, i) => new { candidateIndex = i, payload = p, key = options[i].Key,
                    rawCardKey = options[i].Key, target = (string)null, rarity = 0, category = "UpgradeBranch",
                    present = true, selectable = true, status = "Unsupported", branch = true,
                    main = (object)null, secondary = (object)null }).ToArray();
                return context;
            }
            items = DecisionSnapshot.Items(b, processor);
            if (items == null || items.Count == 0) return null;
            var ss = items.Select(x => b.DataService.GetSkillSelectionData(x)).ToArray();
            if (ss.Any(x => x == null)) throw new InvalidDataException("Unknown candidate reference");
            var state = DecisionSnapshot.State(processor);
            var round = DecisionSnapshot.Member(state, "index") as int? ?? 0;
            var total = DecisionSnapshot.Member(state, "MaxRepeatCount") as int? ?? 1;
            return FsSelectionContextBuilder.FromCandidates(b, processor.GetType().Name, state.GetType().Name, round, total,
                (b.CurrentWaveData as WaveData_P10BattleEvent)?.EventIndex.Value ?? 0, 0,
                items.Select(x => x.SkillSelectionKey).ToList(), items.Select(x => x.characterId).ToList(),
                ss.Select(x => (int)x.Rarity).ToList(), ss.Select(x => x.Layer).ToList(), ss.Select(x => (int)x.LogicType).ToList());
        }

        public int Choose(FsBattleLogic b, IFsBattleWaveProcessor processor, FsSelectionContext ctx)
        {
            if (pending.HasValue) throw new InvalidDataException("Previous action has no application boundary");
            var id = ++serial;
            var candidates = branchCandidates ?? DecisionSnapshot.Candidates(b, ctx, items, config, processor);
            var semantic = snapshotSchema >= 2 ? EventDecisionAdapters.Build(b, processor, config, candidates, items) : null;
            if (snapshotSchema == 3) { semantic.Version = "level_public_v3"; semantic.VisibilityVersion = "public_events_v3"; }
            var team = DecisionSnapshot.Team(b, config, entities.Values, snapshotSchema >= 2);
            var mechanisms = snapshotSchema == 3 ? V3DecisionSnapshot.MechanismSources(b, semantic, team, items) : null;
            var snapshot = new { schemaVersion = snapshotSchema, semantic, mechanisms, combatLedger = combatLedger.Snapshot(),
                progress = new { stageId = config.StageId, mapLevelId = ctx.MapLevelId, waveIndex = ctx.WaveIndex,
                    totalWaves = b.ProcessorHelper.TotalWave, totalWavesMeaning = "currently scheduled; dynamic waves may be added",
                    frame = b.FrameIndex, processor = processor.GetType().Name, phase = ctx.BlockKey,
                    roundIndex = DecisionSnapshot.Member(DecisionSnapshot.State(processor), "index"),
                    roundStatus = DecisionSnapshot.Member(DecisionSnapshot.State(processor), "index") == null ? "NotApplicable" : "Valid" },
                team, resources = DecisionSnapshot.Resources(b), selectedSkills = b.GetSelectedSkillKeys().OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                candidates, mask = ctx.Options.Select(x => x.Selectable).ToArray(),
                candidateHash = FsPolicyDecisionRecord.ComputeCandidateHash(ctx.Options),
                status = new { resources = "Valid", finalDelta = "NotApplicable" } };
            Send("decision", snapshotSchema == 4 ? MinimalEventsSnapshot.Augment(snapshot, b, processor, config, semantic, items) : snapshot, id);
            var message = wire.Read(timeout) ?? throw new EndOfStreamException("Python EOF while awaiting action");
            protocol?.WriteLine(message.GetRawText()); protocol?.Flush();
            if (message.GetProperty("type").GetString() != "action" || message.GetProperty("protocolVersion").GetInt32() != 1 ||
                message.GetProperty("episodeId").GetString() != episode || message.GetProperty("decisionId").GetInt32() != id ||
                message.GetProperty("snapshotVersion").GetInt32() != id) throw new InvalidDataException("Stale/cross-episode action");
            var index = message.GetProperty("candidateIndex").GetInt32();
            if (index < 0 || index >= ctx.Options.Count || !ctx.Options[index].Selectable) throw new InvalidDataException("Illegal candidate index/mask");
            var option = ctx.Options[index];
            pending = id; pendingKey = option.Key; pendingPayload = option.Slot;
            return FsSelectionCodec.Encode(ctx.Kind, option.Slot);
        }

        public void Record(FsPolicyDecisionRecord record)
        {
            // Preserve the existing decision record verbatim; the envelope only supplies correlation.
            using var doc = JsonDocument.Parse(record.ToNdjson());
            decisions?.WriteLine(JsonSerializer.Serialize(new { episodeId = episode,
                decisionId = record.PolicyName == "levelExternal" ? pending : null, record = doc.RootElement }, LevelWire.Json));
            decisions?.Flush();
        }

        public void AfterFrame(FsCmd cmd)
        {
            lifecycle.AfterFrame();
            foreach (var u in battle.EntityService.Units) entities[u.Id] = u;
            if (!pending.HasValue || cmd.BlockReturn == 0) return;
            Send("applied", new { key = pendingKey, payload = pendingPayload, wireCode = cmd.BlockReturn,
                accepted = cmd.BlockReturn == FsSelectionCodec.Encode(FsSelectionKind.Select, pendingPayload),
                node = "after GameLogicFrame processor, before next frame", frame = battle.FrameIndex,
                team = DecisionSnapshot.Team(battle, config, entities.Values, snapshotSchema >= 2), resources = DecisionSnapshot.Resources(battle), selectedSkills = battle.GetSelectedSkillKeys().OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                effectVerification = "requires before/after comparison; deferred installation is not asserted" }, pending);
            pending = null;
        }

        private void OnDamage(GE_AnyUnitCauseDamageAfter evt)
        {
            var info = evt?.DamageInfo;
            if (info == null) return;
            var value = (long)Math.Round(info.FinalDamageList?.Where(x => x > 0).Sum(x => (double)x) ?? 0);
            if (info.Source != null) { entities[info.Source.Id] = info.Source; dealt[info.Source.Id] = dealt.GetValueOrDefault(info.Source.Id) + value; }
            if (info.Target != null) { entities[info.Target.Id] = info.Target; taken[info.Target.Id] = taken.GetValueOrDefault(info.Target.Id) + value; }
            damage?.WriteLine(JsonSerializer.Serialize(new { frame = battle.FrameIndex, source = info.Source?.Id, target = info.Target?.Id,
                finalDamage = value, metric = "sum positive FinalDamageList; not effective HP loss" }, LevelWire.Json));
        }

        public void Finish(BattleRunner.RunResult result)
        {
            if (result.TimedOut)
            {
                Console.Error.WriteLine("[LevelTimeoutDiagnostic] " + battle.ProcessorHelper.CurrentProcessor?.GetDebugInfo());
                var waiting = DecisionSnapshot.Member(DecisionSnapshot.State(battle.ProcessorHelper.CurrentProcessor), "WaveTransitionPlayerUnits") as List<FsUnitLogic>;
                if (waiting != null) foreach (var u in waiting)
                    Console.Error.WriteLine($"[LevelTimeoutUnit] id={u.Id} unit={u.Data?.Id} dead={u.IsDead} totalDead={u.IsTotalDead()} removed={u.IsRemoved} hold={u.IsUnitHold()} hp={u.HpCurrent}/{u.HpMax}");
            }
            if (pending.HasValue) throw new InvalidDataException("Terminal with unapplied action");
            var summaryPath = Path.Combine(outDir, "summary.json");
            if (!File.Exists(summaryPath)) throw new InvalidDataException("No summary: " + string.Join(";", result.Errors));
            using var summary = JsonDocument.Parse(File.ReadAllText(summaryPath));
            var instanceStats = entities.Values.OrderBy(x => x.Id).Select(u => new { entityId = u.Id,
                unitId = u.Data?.Id, team = u.TeamID.ToString(), teamHost = u.IsTeamHost,
                originalRoster = u.TeamID == BattleUnitTeam.Player && config.PlayerUnits.Any(c => c.UnitId == u.Data?.Id && c.PosIndex == u.PositionID.Index && c.PosRow == u.PositionID.Row.ToString()),
                finalDamage = dealt.GetValueOrDefault(u.Id), finalDamageTaken = taken.GetValueOrDefault(u.Id),
                hp = u.HpCurrent, hpMax = u.HpMax }).ToArray();
            Send("terminal", new { summary = summary.RootElement, finalPlayState = result.FinalPlayState, combatLedger = combatLedger.Snapshot(),
                controlledDecisions = serial, instanceStats, damageMetric = "FinalDamage", effectiveHpDamageStatus = "Unsupported" });
        }
        public void Dispose()
        {
            combatLedger.Dispose();
            lifecycle.Dispose();
            battle.LogicEventHandler.GUnRegist<GE_AnyUnitCauseDamageAfter>(OnDamage);
            protocol?.Dispose(); decisions?.Dispose(); damage?.Dispose();
        }
    }
}
