using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using FrameSyncBattle;
using Game.Hotfix;
using P10Battle.Harness;

internal static partial class Program
{
    // Kept in Research/Level/Script; the existing executable links this entry point.
    private static int RunLevelStdio(string[] args)
    {
        string Arg(string key)
        {
            var i = Array.IndexOf(args, key);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
        Console.OutputEncoding = new System.Text.UTF8Encoding(false);
        Console.InputEncoding = new System.Text.UTF8Encoding(false);
        var output = Console.Out;
        Console.SetOut(Console.Error);
        var wire = new LevelWire(output);
        try
        {
            var root = ResolveRepoRoot(Arg("--repo-root"));
            var requested = Arg("--datatable-dir") ?? throw new InvalidDataException("Explicit frozen --datatable-dir required");
            var dataDir = ResolveDataTableDir(root, requested, null);
            if (!Directory.Exists(dataDir) || IsSameOrUnder(dataDir, Path.Combine(root, "Assets/GameRes/DataTables")))
                throw new InvalidDataException("Invalid frozen snapshot directory");
            var tables = DataTablesManifest.Read(dataDir);
            if (string.IsNullOrEmpty(tables.Sha256)) throw new InvalidDataException("Snapshot manifest required");
            StandaloneTableLoader.LoadAll(dataDir);
            StandaloneTableLoader.InitCfg();
            Uinfo.Ins.Hero = new HarnessHeroAttr();
            AttributeTypeManager.LoadAttributeTypes();
            FsBattleUnity.Instance = new FsBattleUnity();
            var provide = StandaloneTableLoader.BuildProvide();
            wire.Send("hello", new { task = "level_challenge", snapshotSchema = 1,
                supportedSnapshotSchemas = new[] { 1, 2, 3, 4 }, publicV4 = "public_minimal_events_v4", publicV3 = "public_events_v3", observationVersions = new[] { "level_structured_v1", "level_structured_v2", "level_minimal_v3", "level_mechanism_v3", "level_minimal_events_v4" },
                visibilityVersion = "public_events_v2", effectSchemaVersion = "typed_effects_v2",
                actionVersions = new[] { "candidate_index_v1", "candidate_index_events_v2" },
                dataFingerprint = tables.Sha256, dataVersion = tables.Version, combatLedgerVersion = CombatLedger.Version,
                capabilities = new { synchronousDecision = true, afterProcessorSnapshot = true,
                    enemyStats = true, refresh = false, bossProbe = false } });
            while (true)
            {
                var request = wire.Read(0);
                if (request == null || request.Value.GetProperty("type").GetString() == "close") return 0;
                if (request.Value.GetProperty("type").GetString() == "wide_table_probe")
                {
                    var probeService = new FsBattleDataService();
                    var probeProvide = new P10DataService(probeService, provide);
                    wire.Send("wide_table_probe", LevelConfigurationProbe.Export(probeService, tables.Sha256));
                    continue;
                }
                if (request.Value.GetProperty("type").GetString() == "mechanism_catalog")
                {
                    var mechanismService = new FsBattleDataService();
                    var mechanismProvide = new P10DataService(mechanismService, provide);
                    wire.Send("mechanism_catalog", P10Battle.Harness.Mechanisms.MechanismAuditExporter.Export(mechanismService, tables.Sha256, mechanismProvide, provide.GetSkillParameters()));
                    continue;
                }
                if (request.Value.GetProperty("type").GetString() == "catalog")
                {
                    var catalogService = new FsBattleDataService();
                    var catalogProvide = new P10DataService(catalogService, provide);
                    wire.Send("catalog", LevelCatalog.Export(tables.Sha256, catalogService, catalogProvide.GetBattleSetting()));
                    continue;
                }
                HarnessBattle battle = null;
                LevelSession session = null;
                string episode = null;
                try
                {
                    var r = request.Value;
                    if (r.GetProperty("type").GetString() != "reset" || r.GetProperty("protocolVersion").GetInt32() != 1)
                        throw new InvalidDataException("Expected protocolVersion=1 reset");
                    episode = r.GetProperty("episodeId").GetString();
                    if (string.IsNullOrWhiteSpace(episode)) throw new InvalidDataException("Missing episodeId");
                    var cfg = JsonSerializer.Deserialize<BattleJsonConfig>(r.GetProperty("config").GetRawText(), BatchJsonOptions);
                    if (!cfg.IsStageMode) throw new InvalidDataException("Level task requires stage mode");
                    var errors = cfg.Validate();
                    if (errors.Count > 0) throw new InvalidDataException(string.Join("\n", errors));
                    if (cfg.WaveCoefOverrides.Count != 0 || cfg.IsDuelMode)
                        throw new InvalidDataException("Level baseline does not override monsters or enable Duel");
                    var outDir = Path.GetFullPath(r.GetProperty("outDir").GetString());
                    if (!IsSameOrUnder(outDir, Path.Combine(root, "out/BattleLab")))
                        throw new InvalidDataException("Artifacts must be under out/BattleLab");
                    if (Directory.Exists(outDir) && Directory.EnumerateFileSystemEntries(outDir).Any())
                        throw new InvalidDataException("Episode output directory must be empty");
                    Directory.CreateDirectory(outDir);
                    cfg.DataTableDir = dataDir;
                    cfg.DataTables = tables;
                    cfg.LogDecisions = true;
                    cfg.SelectionPolicy ??= new SelectionPolicyConfig { Name = "first" };
                    BattleEventUtility.OnBattleClear();
                    P10WaveSeedProvider.UseDeterministic(cfg.Seed, cfg.WaveSeed == 0 ? 1 : cfg.WaveSeed);
                    var service = new FsBattleDataService();
                    var p10 = new P10DataService(service, provide);
                    var start = BattleBuilder.Build(cfg, p10);
                    var stageRow = StandaloneDataTables.Get<DRBigMapLevel>()?.FirstOrDefault(x => x.Stage == cfg.StageId);
                    if (stageRow == null) throw new InvalidDataException("Stage missing from BigMapLevel");
                    if (stageRow.HeroLimit > 0 && cfg.PlayerUnits.Count(x => x.IsEnabled) != stageRow.HeroLimit)
                        throw new InvalidDataException($"Stage HeroLimit requires exactly {stageRow.HeroLimit} units");
                    var unitRows = StandaloneDataTables.Get<DRP10BattleUnit>();
                    foreach (var unit in cfg.PlayerUnits.Where(x => x.IsEnabled))
                    {
                        if (!unit.UseTableProperty || (!string.IsNullOrEmpty(unit.UnitKind) && unit.UnitKind != "hero" && unit.UnitKind != "auto"))
                            throw new InvalidDataException("Level roster requires real hero attributes");
                        var row = unitRows.FirstOrDefault(x => x.Key == unit.UnitId);
                        var expected = row?.ChaseType == 1 ? "Front" : row?.ChaseType == 2 ? "Mid" : null;
                        if (expected == null || !expected.Equals(unit.PosRow, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException($"Invalid hero position: {unit.UnitId} requires {expected}");
                    }
                    var layout = LayoutLoader.Load(root, cfg.LayoutFile, out var fallback);
                    if (fallback) throw new InvalidDataException("Explicit valid layout required");
                    var layoutErrors = ValidateLayoutPositions(start, layout);
                    if (layoutErrors.Count > 0) throw new InvalidDataException(string.Join("\n", layoutErrors));
                    battle = InitializeBattle(cfg, p10, layout, start, out var responder);
                    var wait = r.TryGetProperty("actionTimeoutSeconds", out var w) ? w.GetDouble() : 10;
                    if (wait <= 0 || wait > 300) throw new InvalidDataException("action timeout must be (0,300]");
                    // 默认 2：schema 1 不接管 Adventure/Scout（会退化成恒左 / 恒停），
                    // 而这些是关卡难度里最关键的决策点，所以默认值必须是 2。
                    int snapshotSchema = r.TryGetProperty("snapshotSchema", out var schema) ? schema.GetInt32() : 2;
                    if (snapshotSchema < 1 || snapshotSchema > 4) throw new InvalidDataException("Unsupported snapshot schema");
                    // artifacts=summary keeps summary.json only: evaluation sweeps produce thousands of
                    // episodes that no verifier reads, and the three ndjson streams dominate run size.
                    var artifacts = r.TryGetProperty("artifacts", out var artifactMode) ? artifactMode.GetString() : "full";
                    if (!string.Equals(artifacts, "full", StringComparison.Ordinal) &&
                        !string.Equals(artifacts, "summary", StringComparison.Ordinal))
                        throw new InvalidDataException("artifacts must be full or summary");
                    session = new LevelSession(wire, episode, cfg, battle, outDir, wait, snapshotSchema,
                        string.Equals(artifacts, "full", StringComparison.Ordinal), start.WaveDataList);
                    responder.ExternalContext = session.Context;
                    responder.ExternalChoose = session.Choose;
                    battle.AfterLogicFrame = session.AfterFrame;
                    battle.DecisionSink = session.Record;
                    var result = BattleRunner.Run(battle, cfg, responder, outDir);
                    session.Finish(result);
                }
                catch (Exception ex)
                {
                    wire.Send("error", new { code = ex is TimeoutException ? "ActionTimeout" : "EpisodeError",
                        message = ex.ToString(), completed = false }, episode);
                    // A failed synchronous exchange cannot accept a late action as another reset.
                    return 3;
                }
                finally
                {
                    session?.Dispose();
                    try { battle?.ProcessorHelper?.Clear(); }
                    finally { BattleEventUtility.OnBattleClear(); GameEntry.Fsm = new FsmStub(); P10WaveSeedProvider.Reset(); }
                }
            }
        }
        catch (Exception ex) { wire.Send("error", new { code = "InitializationError", message = ex.ToString() }); return 3; }
        finally { Console.SetOut(output); }
    }
}

namespace P10Battle.Harness
{
    internal sealed class LevelWire
    {
        private readonly TextWriter output;
        public static readonly JsonSerializerOptions Json = new JsonSerializerOptions {
            IncludeFields = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
        public LevelWire(TextWriter output) { this.output = output; }
        public string Send(string type, object data, string episodeId = null, int? decisionId = null)
        {
            var line = JsonSerializer.Serialize(new { protocolVersion = 1, type, episodeId,
                decisionId, snapshotVersion = decisionId, data }, Json);
            output.WriteLine(line); output.Flush(); return line;
        }
        public JsonElement? Read(double timeout)
        {
            // Only this reader touches stdin; timeout ends the process, so no orphan competing read.
            var task = Task.Run(() => Console.ReadLine());
            if (timeout > 0 && !task.Wait(TimeSpan.FromSeconds(timeout))) throw new TimeoutException("Waiting for Python action");
            var line = task.GetAwaiter().GetResult();
            if (line == null) return null;
            using var doc = JsonDocument.Parse(line);
            return doc.RootElement.Clone();
        }
    }
}
