using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using FrameSyncBattle;
using Game.Hotfix;
using P10Battle.Harness;

internal static partial class Program
{
    private static int Main(string[] args)
    {
        if (Array.IndexOf(args, "--rl-stdio") >= 0) return RunLevelStdio(args);
        string configPath = null, outDir = null, repoRoot = null, dataTableOverride = null;
        var validateOnly = false;
        var printTables = false;
        var verbose = false;
        var printDecisions = false;
        var batchStdin = false;
        string exportRlCatalog = null;
        int? seedOverride = null;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--batch-stdin": batchStdin = true; break;
                case "--export-rl-catalog": exportRlCatalog = Next(args, ref i); break;
                case "--config": configPath = Next(args, ref i); break;
                case "--out": outDir = Next(args, ref i); break;
                case "--repo-root": repoRoot = Next(args, ref i); break;
                case "--datatable-dir": dataTableOverride = Next(args, ref i); break;
                case "--seed": seedOverride = int.Parse(Next(args, ref i)); break;
                case "--print-decisions": printDecisions = true; break;
                case "--validate-only": validateOnly = true; break;
                case "--print-tables": printTables = true; break;
                case "--verbose": verbose = true; break;
                case "-h":
                case "--help":
                    PrintUsage();
                    return 0;
                default:
                    Console.Error.WriteLine($"未知参数: {args[i]}");
                    PrintUsage();
                    return 2;
            }
        }

        if (exportRlCatalog != null)
            return ExportRlCatalog(ResolveRepoRoot(repoRoot), dataTableOverride, exportRlCatalog);

        if (batchStdin)
            return RunBatchFromStdin(ResolveRepoRoot(repoRoot), dataTableOverride);

        if (string.IsNullOrEmpty(configPath) || !File.Exists(configPath))
        {
            Console.Error.WriteLine($"缺少或找不到 --config: {configPath}");
            return 2;
        }

        BattleJsonConfig cfg;
        try
        {
            cfg = BattleJsonConfig.Load(configPath);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"配置解析失败: {ex.Message}");
            return 2;
        }

        if (seedOverride.HasValue) cfg.Seed = seedOverride.Value;

        if (printDecisions) cfg.LogDecisions = true;
        var envDecisions = Environment.GetEnvironmentVariable("P10_BATTLE_LOG_DECISIONS");
        if (!string.IsNullOrEmpty(envDecisions) &&
            (envDecisions == "1" || envDecisions.Equals("true", StringComparison.OrdinalIgnoreCase)))
            cfg.LogDecisions = true;

        Console.WriteLine($"[harness] config = {cfg.Name}  fps={cfg.Fps} seed={cfg.Seed} waveSeed={cfg.WaveSeed}");
        var errors = cfg.Validate();
        if (errors.Count > 0)
        {
            Console.Error.WriteLine("[harness] 配置校验失败:");
            foreach (var e in errors) Console.Error.WriteLine("  " + e);
            return 2;
        }
        Console.WriteLine("[harness] 配置校验通过");
        Console.WriteLine($"[harness] 配置口径 battleType={cfg.ResolvedBattleType} isDuelMode={cfg.IsDuelMode}（manual 生效；stage 以关卡表为准）");

        repoRoot = ResolveRepoRoot(repoRoot);
        Console.WriteLine($"[harness] repoRoot = {repoRoot}");

        // 审计变体（定义 UNITY_EDITOR）下 Core 的编辑器调试代码会访问 FsBattleUnity.Instance（探针垫片），
        // 这里创建空壳实例，避免 debugMissile/debugFx 等访问 null。
        if (FrameSyncBattle.FsBattleUnity.Instance == null)
            FrameSyncBattle.FsBattleUnity.Instance = new FrameSyncBattle.FsBattleUnity();

        var dataDir = ResolveDataTableDir(repoRoot, dataTableOverride, cfg.DataTableDir);
        var projectDataDir = Path.GetFullPath(Path.Combine(repoRoot, "Assets/GameRes/DataTables"));
        if (IsSameOrUnder(dataDir, projectDataDir))
        {
            Console.Error.WriteLine($"[harness] 禁止直接使用项目 bytes: {dataDir}");
            Console.Error.WriteLine("[harness] BattleLab 任务只能使用本地数据表库（默认 out/BattleLab/DataTables）。先同步：");
            Console.Error.WriteLine("           python Tools/BattleLab/datatable.py sync");
            return 2;
        }
        if (!Directory.Exists(dataDir))
        {
            Console.Error.WriteLine($"数据表目录不存在: {dataDir}");
            Console.Error.WriteLine("[harness] 本地数据表库未初始化？先运行：python Tools/BattleLab/datatable.py sync");
            return 2;
        }
        // 后续 summary 记录实际使用的版本/哈希（来自版本目录 manifest.json 或任务镜像 marker）
        cfg.DataTableDir = dataDir;
        cfg.DataTables = DataTablesManifest.Read(dataDir);
        Console.WriteLine($"[harness] dataTables = {dataDir}  version={cfg.DataTables.Version ?? "-"} " +
                          $"sha256={ShortSha(cfg.DataTables.Sha256)} files={cfg.DataTables.FileCount} " +
                          $"mirror={cfg.DataTables.Mirror}");
        if (cfg.DataTables.Sha256 == null)
            Console.WriteLine("[harness][warn] 数据表目录没有 manifest/marker，无法回溯版本；建议用 datatable.py 同步/镜像后再跑");

        if (validateOnly)
        {
            try
            {
                StandaloneTableLoader.LoadAll(dataDir);
                BattleBuilder.ValidateArenaHeroPositions(cfg);
                Console.WriteLine("[harness] --validate-only，结构及竞技场英雄排位校验通过");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 2;
            }
        }

        outDir = string.IsNullOrEmpty(outDir)
            ? Path.Combine(repoRoot, "out/BattleLab/out", $"{cfg.Name}_{DateTime.Now:yyyyMMdd_HHmmss}")
            : outDir;
        Directory.CreateDirectory(outDir);
        var logDir = Path.Combine(outDir, "logs");
        Directory.CreateDirectory(logDir);

        // 日志 sink（P10_BATTLE_LOG 在 csproj 定义；Core 门面 + 共享 FileSink）
        var logSettings = new FsBattleLogFileSinkSettings
        {
            Enabled = cfg.BattleLog == null || cfg.BattleLog.Enabled,
            EnableSkillLog = cfg.BattleLog == null || cfg.BattleLog.Skill,
            EnableBattlePhaseLog = cfg.BattleLog == null || cfg.BattleLog.BattlePhase,
            EnableTargetSelectLog = cfg.BattleLog != null && cfg.BattleLog.TargetSelect,
            EnableTimingLog = cfg.BattleLog == null || cfg.BattleLog.Timing,
            OutputDir = logDir
        };
        var sink = new FsBattleLogFileSink(logSettings);
        FsBattleLog.Sink = sink;
        Console.WriteLine($"[harness] battleLog = {sink.FilePath}");

        try
        {
            var loaded = StandaloneTableLoader.LoadAll(dataDir, verbose);
            Console.WriteLine($"[harness] 数据表: {loaded.TableCount} 张 / {loaded.RowCount} 行（未匹配类型 {loaded.MissingTypes.Count}）");
            if (printTables)
            {
                foreach (var name in loaded.LoadedTables) Console.WriteLine("  " + name);
                return 0;
            }

            StandaloneTableLoader.InitCfg(verbose);
            Game.Hotfix.Uinfo.Ins.Hero = new HarnessHeroAttr();
            Console.WriteLine("[harness] 真实属性计算已安装（Hero/Base+Extra + LvUp + StarUp + 装备；研究效果=0）");
            // Unity 启动时在热更入口调用；独立包必须显式收集 [P10TypeKey] 等标签映射，否则技能节点工厂 NRE
            Game.Hotfix.AttributeTypeManager.LoadAttributeTypes();
            var provide = StandaloneTableLoader.BuildProvide();
            var dataService = new FsBattleDataService();
            var p10DataService = new P10DataService(dataService, provide);
            // 波次随机种子：与 Unity P10BattleControllerEditorJD 对齐（waveSeed!=0 → (seed,waveSeed) 派生）
            if (cfg.WaveSeed != 0)
            {
                P10WaveSeedProvider.UseDeterministic(cfg.Seed, cfg.WaveSeed);
                Console.WriteLine($"[harness] waveSeed 确定化: seed={cfg.Seed} waveSeed={cfg.WaveSeed}");
            }
            else
            {
                P10WaveSeedProvider.UseDeterministic(cfg.Seed, 1);
                Console.WriteLine("[harness][warn] config.waveSeed=0，已用确定性回退 (seed,1)；与 Unity 对拍请把 Unity waveSeed 设为 1");
            }

            var startData = BattleBuilder.Build(cfg, p10DataService);
            Console.WriteLine($"[harness] 战斗口径 battleType={startData.BigMapData?.BattleType} isDuelMode={startData.IsDuelMode}（实际开局数据）");
            var layout = LayoutLoader.Load(repoRoot, cfg.LayoutFile, out var fallback);
            if (fallback) Console.WriteLine("[harness][warn] 未找到布局 JSON，使用内置默认布局（P4 导出后可替换）");

            var layoutErrors = ValidateLayoutPositions(startData, layout);
            if (layoutErrors.Count > 0)
            {
                Console.Error.WriteLine("[harness] 站位/布局校验失败:");
                foreach (var e in layoutErrors) Console.Error.WriteLine("  " + e);
                return 2;
            }
            if (verbose)
            {
                Console.WriteLine($"[harness][debug] layout rows={layout.battleLayoutRowData?.Count} baseFormations={layout.ConfrontationBaseFormations?.Count} derivedFormations={layout.ConfrontationDerivedFormations?.Count}");
                if (layout.ConfrontationBaseFormations != null)
                {
                    for (var i = 0; i < layout.ConfrontationBaseFormations.Count; i++)
                    {
                        var f = layout.ConfrontationBaseFormations[i];
                        Console.WriteLine($"[harness][debug] baseFormation[{i}] count={f?.Count} " + string.Join(";", f ?? new System.Collections.Generic.List<UnityEngine.Vector3>()));
                    }
                }
            }

            var battle = InitializeBattle(cfg, p10DataService, layout, startData, out var responder, verbose);
            if (cfg.LogDecisions)
            {
                var decisionPath = Path.Combine(outDir, "decisions.ndjson");
                battle.DecisionSink = record =>
                {
                    try
                    {
                        File.AppendAllText(decisionPath, record.ToNdjson() + "\n", new UTF8Encoding(false));
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine("[harness][warn] 写 decisions.ndjson 失败: " + ex.Message);
                    }
                };
                Console.WriteLine($"[harness] decisions = {decisionPath}");
            }
            Console.WriteLine($"[harness] 开局: 玩家单位 {startData.PlayerTeamUnits.Count}，波次 {startData.WaveDataList.Count}，布局行 {layout.battleLayoutRowData.Count}");

            var result = BattleRunner.Run(battle, cfg, responder, outDir);
            Console.WriteLine($"[harness] 结束: state={result.FinalPlayState} winTeam={result.WinTeam} frames={result.Frames} blocks={result.BlockCount} 用时={result.RealSeconds:F2}s");
            Console.WriteLine($"[harness] summary = {Path.Combine(outDir, "summary.json")}");
            foreach (var err in result.Errors) Console.Error.WriteLine("[harness][error] " + err);
            return result.Completed ? 0 : 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("[harness][fatal] " + ex);
            return 3;
        }
        finally
        {
            P10WaveSeedProvider.Reset();
            FsBattleLog.Sink = null;
            sink.Dispose();
            Console.WriteLine("[harness] log sink closed");
        }
    }

    private static HarnessBattle InitializeBattle(
        BattleJsonConfig cfg, P10DataService p10DataService, BattleLayoutData layout,
        FsBattleStartData startData, out AutoResponder responder, bool verbose = false)
    {
        var battle = new HarnessBattle();
        battle.Init(cfg.Fps, cfg.Seed);
        responder = new AutoResponder(cfg, battle);
        battle.Responder = responder;
        var dataService = p10DataService.DataService;
        dataService.InitTeamIndexPoints(battle, layout, startData);
        if (verbose)
        {
            foreach (var team in new[] { BattleUnitTeam.Player, BattleUnitTeam.Enermy })
            foreach (var rowPos in new[] { Game.Hotfix.BattlePositionRow.Front, Game.Hotfix.BattlePositionRow.Mid, Game.Hotfix.BattlePositionRow.Back, Game.Hotfix.BattlePositionRow.Append })
            for (var idx = 1; idx <= 3; idx++)
            {
                var ap = dataService.GetTeamIndexPoint(team, new BattlePositionID(rowPos, idx));
                Console.WriteLine($"[harness][debug] {team}_{rowPos}_{idx} => {(ap == null ? "NULL" : ap.Position.ToString())}");
            }
        }
        battle.InitService(dataService, p10DataService);
        battle.InitStartData(startData);
        return battle;
    }

    private static readonly JsonSerializerOptions BatchJsonOptions = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    private sealed class BatchRequest
    {
        public BattleJsonConfig Config { get; set; }
        public string OutDir { get; set; }
    }

    private static int ExportRlCatalog(string repoRoot, string dataTableOverride, string output)
    {
        try
        {
            var dir = ResolveDataTableDir(repoRoot, dataTableOverride, null);
            if (!Directory.Exists(dir) || IsSameOrUnder(dir, Path.Combine(repoRoot, "Assets/GameRes/DataTables")))
                throw new InvalidDataException("RL catalog requires a BattleLab snapshot");
            StandaloneTableLoader.LoadAll(dir);
            var units = StandaloneDataTables.Get<Game.Hotfix.DRP10BattleUnit>();
            var heroes = StandaloneDataTables.Get<Game.Hotfix.DRHero>();
            var equipment = StandaloneDataTables.Get<Game.Hotfix.DREquipment>();
            var constants = StandaloneDataTables.Get<Game.Hotfix.DRConstants>();
            var data = new {
                schemaVersion = 1,
                dataTables = DataTablesManifest.Read(dir),
                arenaTimeSeconds = int.Parse(constants.First(x => x.KeyName == "ARENA_BATTLE_TIME_SEC").KeyValue),
                heroes = heroes.Select(h => new { heroId = h.Id,
                    chaseType = units.FirstOrDefault(u => u.Key == h.Id.ToString())?.ChaseType ?? 0 }),
                equipment = equipment.Select(e => new { equipmentId = e.Id, slot = e.EquipType, maxLevel = e.MaxLevel })
            };
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            File.WriteAllText(output, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true, IncludeFields = true }));
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 2; }
    }

    private static int RunBatchFromStdin(string repoRoot, string dataTableOverride)
    {
        if (string.IsNullOrWhiteSpace(dataTableOverride))
        {
            Console.Error.WriteLine("--batch-stdin requires --datatable-dir");
            return 2;
        }

        var dataDir = ResolveDataTableDir(repoRoot, dataTableOverride, null);
        if (IsSameOrUnder(dataDir, Path.Combine(repoRoot, "Assets/GameRes/DataTables")) || !Directory.Exists(dataDir))
        {
            Console.Error.WriteLine($"Invalid BattleLab snapshot directory: {dataDir}");
            return 2;
        }

        var responses = Console.Out;
        Console.SetOut(TextWriter.Null);
        try
        {
            StandaloneTableLoader.LoadAll(dataDir);
            StandaloneTableLoader.InitCfg();
            Uinfo.Ins.Hero = new HarnessHeroAttr();
            AttributeTypeManager.LoadAttributeTypes();
            FsBattleUnity.Instance = new FsBattleUnity();
            var tables = DataTablesManifest.Read(dataDir);
            var provide = StandaloneTableLoader.BuildProvide();
            var layouts = new Dictionary<string, BattleLayoutData>(StringComparer.Ordinal);

            string line;
            while ((line = Console.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                long stageId = 0;
                object response;
                HarnessBattle batchBattle = null;
                try
                {
                    var request = JsonSerializer.Deserialize<BatchRequest>(line, BatchJsonOptions);
                    var cfg = request?.Config ?? throw new InvalidDataException("Missing request.config");
                    stageId = cfg.StageId;
                    var errors = cfg.Validate();
                    if (errors.Count > 0)
                        throw new InvalidDataException(string.Join("\n", errors));

                    cfg.DataTableDir = dataDir;
                    cfg.DataTables = tables;
                    BattleEventUtility.OnBattleClear();
                    P10WaveSeedProvider.UseDeterministic(cfg.Seed, cfg.WaveSeed == 0 ? 1 : cfg.WaveSeed);
                    var dataService = new FsBattleDataService();
                    var p10DataService = new P10DataService(dataService, provide);
                    var startData = BattleBuilder.Build(cfg, p10DataService);
                    if (!layouts.TryGetValue(cfg.LayoutFile, out var layout))
                    {
                        layout = LayoutLoader.Load(repoRoot, cfg.LayoutFile, out var fallback);
                        if (fallback)
                            throw new InvalidDataException($"Missing batch layout: {cfg.LayoutFile}");
                        layouts.Add(cfg.LayoutFile, layout);
                    }

                    var layoutErrors = ValidateLayoutPositions(startData, layout);
                    if (layoutErrors.Count > 0)
                        throw new InvalidDataException(string.Join("\n", layoutErrors));

                    var battle = InitializeBattle(cfg, p10DataService, layout, startData, out var responder);
                    batchBattle = battle;

                    if (!string.IsNullOrWhiteSpace(request.OutDir))
                        Directory.CreateDirectory(request.OutDir);
                    var result = BattleRunner.Run(battle, cfg, responder, request.OutDir);
                    response = new {
                        completed = result.Completed,
                        winTeam = result.WinTeam,
                        stageId,
                        fightCount = result.BattleWaves.Count,
                        errors = result.Errors,
                        timedOut = result.TimedOut,
                        frames = result.Frames,
                        exitReason = result.ExitReason,
                        logicSeconds = result.LogicSeconds,
                        battleType = startData.BigMapData?.BattleType.ToString(),
                    };
                }
                catch (Exception ex)
                {
                    response = new { completed = false, winTeam = 0, stageId, fightCount = 0,
                        errors = new[] { ex.ToString() }, timedOut = false, frames = 0 };
                }
                finally
                {
                    // Forced Arena endings and guard exits skip the final wave's FSM teardown.
                    // Release the active processor before accepting another request.
                    try { batchBattle?.ProcessorHelper?.Clear(); }
                    finally
                    {
                        BattleEventUtility.OnBattleClear();
                        // Also isolate partially initialized battles whose creation threw.
                        Game.Hotfix.GameEntry.Fsm = new Game.Hotfix.FsmStub();
                    }
                    P10WaveSeedProvider.Reset();
                }

                responses.WriteLine(JsonSerializer.Serialize(response));
                responses.Flush();
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 3;
        }
        finally
        {
            Console.SetOut(responses);
        }
    }

    /// <summary>
    /// 布局存在性校验：开局数据里用到的 (team,row) 必须在布局 JSON 行里存在，否则
    /// <c>FsBattleDataService.GetTeamIndexPoint</c> 返回 null（spawn 时 NRE）。覆盖双方与 stage 表驱动波次。
    /// </summary>
    private static List<string> ValidateLayoutPositions(FsBattleStartData start, BattleLayoutData layout)
    {
        var errors = new List<string>();
        if (layout?.battleLayoutRowData == null || layout.battleLayoutRowData.Count == 0)
        {
            errors.Add("[CFG-030] 布局行为空，无法初始化站位点");
            return errors;
        }

        var rows = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in layout.battleLayoutRowData)
            if (row != null) rows.Add($"{row.Team}_{row.RowPosition}");

        void Check(FsBattleStartUnitData unit, BattleUnitTeam team, string label)
        {
            if (unit == null) return;
            var pos = unit.positionID;
            if (!rows.Contains($"{team}_{pos.Row}"))
                errors.Add($"[CFG-030] {label} 站位({pos.Row},{pos.Index}) 在布局中不存在（可用行: {string.Join(",", rows)}）");
        }

        if (start?.PlayerTeamUnits != null)
            for (var i = 0; i < start.PlayerTeamUnits.Count; i++)
                Check(start.PlayerTeamUnits[i], BattleUnitTeam.Player, $"playerUnits[{i}]");

        if (start?.WaveDataList != null)
            for (var w = 0; w < start.WaveDataList.Count; w++)
                if (start.WaveDataList[w] is WaveData_Enemies enemies && enemies.Enemies != null)
                    for (var i = 0; i < enemies.Enemies.Count; i++)
                        Check(enemies.Enemies[i], BattleUnitTeam.Enermy, $"waves[{w}].units[{i}]");
        return errors;
    }

    private static string Next(string[] args, ref int i)
    {
        if (i + 1 >= args.Length) throw new ArgumentException($"参数 {args[i]} 缺少值");
        return args[++i];
    }

    /// <summary>
    /// 解析数据表目录：CLI --datatable-dir > 环境变量 P10_BATTLE_DATATABLE_DIR > 配置 dataTableDir。
    /// 若指向 BattleLab 本地库根（含 current.json），跟随指针到不可变版本目录。
    /// </summary>
    private static string ResolveDataTableDir(string repoRoot, string cliOverride, string configValue)
    {
        var raw = cliOverride;
        if (string.IsNullOrWhiteSpace(raw))
            raw = Environment.GetEnvironmentVariable("P10_BATTLE_DATATABLE_DIR");
        if (string.IsNullOrWhiteSpace(raw))
            raw = configValue;
        if (string.IsNullOrWhiteSpace(raw))
            raw = "out/BattleLab/DataTables"; // 与 BattleJsonConfig.DataTableDir 默认值一致

        var dir = Path.IsPathRooted(raw) ? Path.GetFullPath(raw) : Path.GetFullPath(Path.Combine(repoRoot, raw));
        var current = Path.Combine(dir, "current.json");
        if (File.Exists(current))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(current));
                if (doc.RootElement.TryGetProperty("dir", out var rel) &&
                    rel.GetString() is string relDir && relDir.Length > 0)
                {
                    dir = Path.GetFullPath(Path.Combine(dir, relDir));
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[harness][warn] 解析本地库 current.json 失败: {ex.Message}");
            }
        }
        return dir;
    }

    private static bool IsSameOrUnder(string path, string root)
    {
        var p = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var r = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.Equals(p, r, StringComparison.OrdinalIgnoreCase)) return true;
        return p.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static string ShortSha(string sha)
        => string.IsNullOrEmpty(sha) ? "-" : sha.Substring(0, Math.Min(12, sha.Length));

    private static string ResolveRepoRoot(string explicitRoot)
    {
        if (!string.IsNullOrEmpty(explicitRoot)) return Path.GetFullPath(explicitRoot);
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "Assets")) &&
                Directory.Exists(Path.Combine(dir.FullName, "Docs")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return Directory.GetCurrentDirectory();
    }

    private static void PrintUsage()
    {
        Console.WriteLine(@"P10Battle.Harness 用法:
  --batch-stdin        从标准输入逐行读取 JSON 请求，复用同一份数据表快照
  --config <path>       跑测配置 JSON（必填）
  --out <dir>           输出目录（默认 out/BattleLab/out/<name>_<时间>）
  --repo-root <dir>     工程根目录（默认从当前目录向上查找含 Assets/Docs 的目录）
  --datatable-dir <dir> 数据表目录（默认配置 dataTableDir；优先于环境变量
                        P10_BATTLE_DATATABLE_DIR；禁止指向项目 Assets/GameRes/DataTables）
  --seed <int>          覆盖配置里的 seed
  --print-decisions     打印每次交互决策的输入/输出（控制台 + 战斗日志 + decisions.ndjson）
  --validate-only       只做配置校验
  --print-tables        加载数据表并打印每表行数
  --verbose             详细日志
说明:
  BattleLab 跑测只读本地数据表库（默认 out/BattleLab/DataTables，由
  `python Tools/BattleLab/datatable.py sync` 从项目 DataTables 同步）；任务内需要改表时用
  `datatable.py mirror --dest <任务目录>` 复制镜像后再改。
示例:
  python Tools/BattleLab/datatable.py sync
  dotnet run --project Tools/BattleLab/P10Battle.Harness -- --config out/BattleLab/configs/battlejd_player_small.json --validate-only");
    }
}

/// <summary>
/// 读取 BattleLab 本地库版本清单（版本目录 manifest.json / 任务镜像 .battlelab-dt.json），
/// 供 summary 记录本次跑测使用的数据表版本，便于结果回溯。
/// </summary>
internal static class DataTablesManifest
{
    public static DataTablesMeta Read(string dir)
    {
        var meta = new DataTablesMeta { Dir = dir };
        var manifest = Path.Combine(dir, "manifest.json");
        var mirror = Path.Combine(dir, ".battlelab-dt.json");
        var path = File.Exists(manifest) ? manifest : (File.Exists(mirror) ? mirror : null);
        if (path == null) return meta;

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            meta.Version = Str(root, "version") ?? Str(root, "storeVersion");
            meta.Sha256 = Str(root, "sha256");
            meta.FileCount = root.TryGetProperty("fileCount", out var fc) && fc.TryGetInt32(out var n) ? n : 0;
            meta.TotalBytes = root.TryGetProperty("totalBytes", out var tb) && tb.TryGetInt64(out var b) ? b : 0;
            meta.SyncedAt = Str(root, "syncedAt") ?? Str(root, "mirroredAt");
            meta.Mirror = path.EndsWith(".battlelab-dt.json", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[harness][warn] 读取数据表清单失败（{path}）: {ex.Message}");
        }
        return meta;
    }

    private static string Str(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
