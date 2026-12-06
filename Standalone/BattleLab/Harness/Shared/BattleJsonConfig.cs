using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using FrameSyncBattle;

namespace P10Battle.Harness
{
    /// <summary>单位属性来源（由 <see cref="PlayerUnitConfig.UnitKind"/> / <see cref="BattleJsonConfig.EnemyUnitSource"/> 解析）。</summary>
    public enum HarnessUnitKind
    {
        Auto = 0,
        Hero = 1,
        Monster = 2,
        Override = 3,
    }
    /// <summary>跑测配置（与《P10Battle跑测配置规范》对齐的 Harness 侧模型）。</summary>
    public sealed class BattleJsonConfig
    {
        public int SchemaVersion { get; set; } = 1;
        public bool SkillGainAudit { get; set; }
        public string Name { get; set; } = "unnamed";
        public int Fps { get; set; } = 30;
        public int Seed { get; set; } = 1;
        public int WaveSeed { get; set; }
        public int MaxFrames { get; set; } = 30 * 60 * 10;
        /// <summary>可选 Arena 正常规则时限，0 保留旧跑测行为；与保护性 MaxFrames 区分。</summary>
        public int ArenaTimeLimitSeconds { get; set; }
        public string SceneName { get; set; }
        public long BigMapId { get; set; }
        public long StageId { get; set; }

        /// <summary>
        /// 波次来源：<c>manual</c>（默认，用 <see cref="Waves"/> 手填敌波）或 <c>stage</c>
        /// （按 <see cref="StageId"/> 反查 BigMapLevel/MapLevel/P10BattleEvent，连事件波一起构建）。
        /// </summary>
        public string WaveSourceMode { get; set; } = "manual";

        /// <summary>
        /// 手动模式（<c>waveSourceMode=manual</c>）的战斗类型，决定技能安装口径与战后流程：
        /// <c>Normal</c>（默认）、<c>Arena</c>、<c>Tower</c>、<c>TalentTower</c>。
        ///
        /// 说明：
        /// - 仅 <c>Arena/Tower/TalentTower</c> 会启用 HeroStarSkill 原生星级技能（双方均会装大招）；
        ///   当前数据表 <c>IsLearnFinal=1</c>，所以 Normal 模式下大招初始不装；
        /// - <c>Arena</c> 同时跳过经验/升级波（与线上竞技场一致）；
        /// - stage 模式由关卡表决定 BattleType，本字段被忽略（构建时打印 warning）；
        /// - BigMapLevel 表没有 ArenaBattle 行，Arena 口径只能靠本字段（不能用 bigMapId 间接选）。
        /// </summary>
        public string BattleType { get; set; } = "Normal";

        /// <summary>
        /// 解析后的战斗类型（运行期由 Validate 填充，不参与配置反序列化）。
        /// 供 BattleBuilder / summary 使用，保证校验与构建同一口径。
        /// </summary>
        [JsonIgnore]
        public Game.Hotfix.MapLevelBattleType ResolvedBattleType { get; set; } = Game.Hotfix.MapLevelBattleType.NormalBattle;

        /// <summary>
        /// 敌方波（<c>waves[].units</c>）默认属性来源，仅在 <c>useTableProperty=true</c> 且未显式指定
        /// <c>unitKind</c> 时生效：
        /// <c>auto</c>（默认 = 现状 <c>monster</c>）、<c>monster</c>（Hero 表 + Lv/Star，无装备/科研）、
        /// <c>hero</c>（与 EditorJD 敌波同口径：HeroInfo + <c>equipSpecs</c>，装备/套装生效）。
        ///
        /// 想模拟「线上竞技场防守方」用 <c>monster</c>；想复现 EditorJD 手填敌波（双方英雄带装备）用 <c>hero</c>。
        /// </summary>
        public string EnemyUnitSource { get; set; } = "auto";

        /// <summary>
        /// 逐波攻防系数覆盖（只对 stage 模式生效；按事件行 Id 覆盖，不改 xlsx/bytes）。
        /// 用于「先无头扫系数，收敛后再落表」的调参闭环。
        /// </summary>
        public List<WaveCoefOverride> WaveCoefOverrides { get; set; } = new List<WaveCoefOverride>();

        /// <summary>
        /// 三选一策略（为空 = 保持旧 AutoResponder 行为）。非空时所有交互块按 FsSelectionCodec 编码应答。
        /// </summary>
        public SelectionPolicyConfig SelectionPolicy { get; set; }

        /// <summary>
        /// 打印每次交互决策的输入（战斗态 + 候选）与输出（策略/编码/槽位/key/理由）：
        /// 控制台一行 + 战斗日志（BattlePhase）+ 输出目录下 decisions.ndjson。
        /// 默认 false；也可用 CLI <c>--print-decisions</c> 或环境变量
        /// <c>P10_BATTLE_LOG_DECISIONS=1</c> 开启。
        /// </summary>
        public bool LogDecisions { get; set; }

        public int HealingRes { get; set; }
        public bool IsDuelMode { get; set; }

        public List<PlayerUnitConfig> PlayerUnits { get; set; } = new List<PlayerUnitConfig>();
        public List<WaveConfig> Waves { get; set; } = new List<WaveConfig>();

        public string[] ExtraInitSkills { get; set; }
        public string[] ExtraInitSkillSelections { get; set; }
        public bool ReplaceDefaultSkills { get; set; }
        public string[] CustomSkillSelectionKeys { get; set; }
        public string[] CustomClassSelectionKeys { get; set; }
        public string[] InitTeamSkillSelectionKeys { get; set; }

        public string LayoutFile { get; set; } = "out/BattleLab/Data/layout_battlejd.json";

        /// <summary>
        /// BattleLab 本地数据表库（默认 out/BattleLab/DataTables，BattleLab 任务禁止直读项目
        /// Assets/GameRes/DataTables）。也接受版本目录/任务镜像目录的绝对路径；
        /// 指向本地库根时由 Harness 跟随 current.json 解析到具体版本。
        /// </summary>
        public string DataTableDir { get; set; } = "out/BattleLab/DataTables";

        /// <summary>运行期解析出的数据表来源信息（不参与配置反序列化；由 Program 填充、summary 输出）。</summary>
        [JsonIgnore]
        public DataTablesMeta DataTables { get; set; }

        public AutoRespondConfig AutoRespond { get; set; } = new AutoRespondConfig();
        public BattleLogConfigOverride BattleLog { get; set; } = new BattleLogConfigOverride();

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            Converters = { new JsonStringEnumConverter() }
        };

        public static BattleJsonConfig Load(string path)
        {
            var json = File.ReadAllText(path);
            var cfg = JsonSerializer.Deserialize<BattleJsonConfig>(json, Options);
            if (cfg == null) throw new InvalidDataException("配置反序列化结果为空: " + path);
            return cfg;
        }

        public List<string> Validate()
        {
            var errors = new List<string>();
            if (SchemaVersion != 1) errors.Add($"[CFG-001] schemaVersion={SchemaVersion}，当前仅支持 1");
            if (Fps <= 0 || Fps > 120) errors.Add($"[CFG-002] fps={Fps} 非法（1~120）");
            if (MaxFrames <= 0) errors.Add("[CFG-003] maxFrames 必须 > 0");
            if (ArenaTimeLimitSeconds < 0) errors.Add("[CFG-033] arenaTimeLimitSeconds 必须 >= 0");
            if (Seed == 0) errors.Add("[CFG-004] seed 不能为 0（确定性要求非 0）");
            var enemySource = (EnemyUnitSource ?? "auto").Trim();
            if (enemySource.Length > 0 &&
                !string.Equals(enemySource, "auto", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(enemySource, "hero", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(enemySource, "monster", StringComparison.OrdinalIgnoreCase))
                errors.Add($"[CFG-020] enemyUnitSource='{EnemyUnitSource}' 非法（auto/hero/monster）");

            if (PlayerUnits == null || PlayerUnits.Count == 0) errors.Add("[CFG-005] playerUnits 为空");
            else
            {
                var playerSlots = new HashSet<string>(StringComparer.Ordinal);
                for (var i = 0; i < PlayerUnits.Count; i++)
                {
                    var u = PlayerUnits[i];
                    var label = $"playerUnits[{i}]";
                    if (u == null) { errors.Add($"[CFG-006] {label} 为 null"); continue; }
                    if (!u.IsEnabled) continue;
                    ValidateOneUnit(errors, label, u, BattleUnitTeam.Player, isWaveUnit: false, usedSlots: playerSlots);
                }
            }
            if (Waves == null || Waves.Count == 0)
            {
                if (!IsStageMode) errors.Add("[CFG-009] waves 为空（manual 模式必须手填；stage 模式可省略）");
            }
            else
            {
                for (var i = 0; i < Waves.Count; i++)
                {
                    var w = Waves[i];
                    if (w == null) { errors.Add($"[CFG-009] waves[{i}] 为 null"); continue; }
                    if (!string.Equals(w.Type, "enemy", StringComparison.OrdinalIgnoreCase))
                        errors.Add($"[CFG-010] waves[{i}].type='{w.Type}'：manual 模式仅实现 enemy（事件波请用 waveSourceMode=stage）");
                    if (w.MapId <= 0) errors.Add($"[CFG-011] waves[{i}].mapId 必须 > 0");
                    if (w.Units == null || w.Units.Count == 0) { errors.Add($"[CFG-012] waves[{i}].units 为空"); continue; }

                    var enemySlots = new HashSet<string>(StringComparer.Ordinal);
                    for (var j = 0; j < w.Units.Count; j++)
                    {
                        var u = w.Units[j];
                        var label = $"waves[{i}].units[{j}]";
                        if (u == null) { errors.Add($"[CFG-022] {label} 为 null"); continue; }
                        if (!u.IsEnabled) continue;
                        ValidateOneUnit(errors, label, u, BattleUnitTeam.Enermy, isWaveUnit: true, usedSlots: enemySlots);
                    }
                }
            }

            if (IsStageMode)
            {
                if (StageId <= 0) errors.Add("[CFG-016] waveSourceMode=stage 时 stageId 必须 > 0");
            }
            else if (!string.Equals(WaveSourceMode, "manual", StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"[CFG-017] waveSourceMode='{WaveSourceMode}' 非法（manual / stage）");
            }

            ValidateWaveCoefOverrides(errors);
            if (!TryResolveBattleType(BattleType, out var resolvedBattleType))
                errors.Add($"[CFG-021] battleType='{BattleType}' 非法（支持 Normal/Arena/Tower/TalentTower，可写全名 xxxBattle）");
            else
                ResolvedBattleType = resolvedBattleType;
            if (string.IsNullOrWhiteSpace(DataTableDir)) errors.Add("[CFG-013] dataTableDir 为空");
            return errors;
        }

        public static bool TryParseRow(string text, out Game.Hotfix.BattlePositionRow row)
        {
            row = Game.Hotfix.BattlePositionRow.Front;
            if (string.IsNullOrWhiteSpace(text)) return false;
            return Enum.TryParse(text, true, out row);
        }

        /// <summary>
        /// battleType 字符串 → MapLevelBattleType。允许短名（Normal/Arena/Tower/TalentTower）
        /// 或完整枚举名（NormalBattle/ArenaBattle/...）；未填视为 Normal。
        /// 仅开放四种口径；其余枚举（RadarRaid/Challenge/WorldMap/RetiredCrisis）暂不支持。
        /// </summary>
        public static bool TryResolveBattleType(string text, out Game.Hotfix.MapLevelBattleType battleType)
        {
            battleType = Game.Hotfix.MapLevelBattleType.NormalBattle;
            if (string.IsNullOrWhiteSpace(text)) return true;
            var name = text.Trim();
            if (name.EndsWith("Battle", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - "Battle".Length);
            switch (name.ToLowerInvariant())
            {
                case "normal": battleType = Game.Hotfix.MapLevelBattleType.NormalBattle; return true;
                case "arena": battleType = Game.Hotfix.MapLevelBattleType.ArenaBattle; return true;
                case "tower": battleType = Game.Hotfix.MapLevelBattleType.TowerBattle; return true;
                case "talenttower":
                case "talent": battleType = Game.Hotfix.MapLevelBattleType.TalentTowerBattle; return true;
                default: return false;
            }
        }

        public bool IsStageMode
        {
            get { return string.Equals(WaveSourceMode, "stage", StringComparison.OrdinalIgnoreCase); }
        }

        /// <summary>
        /// 解析单位属性来源（校验与构建共用，避免两处默认逻辑不一致）。
        /// 返回 false 时 <paramref name="errorCode"/> 为 CFG-020 / CFG-028 / CFG-029。
        /// </summary>
        public bool TryResolveUnitKind(PlayerUnitConfig unit, BattleUnitTeam team,
            out HarnessUnitKind kind, out string errorCode, out string error)
        {
            kind = HarnessUnitKind.Auto;
            errorCode = null;
            error = null;
            if (unit == null) { errorCode = "CFG-006"; error = "unit 为 null"; return false; }

            var raw = unit.UnitKind?.Trim();
            if (!string.IsNullOrEmpty(raw) && !string.Equals(raw, "auto", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryParseUnitKind(raw, out var explicitKind))
                {
                    errorCode = "CFG-029";
                    error = $"unitKind='{raw}' 非法（auto/hero/monster/override）";
                    return false;
                }
                if (explicitKind == HarnessUnitKind.Override)
                {
                    if (unit.UseTableProperty)
                    {
                        errorCode = "CFG-028";
                        error = "unitKind=override 需要 useTableProperty=false（当前 true）";
                        return false;
                    }
                }
                else if (!unit.UseTableProperty)
                {
                    errorCode = "CFG-028";
                    error = $"unitKind={explicitKind.ToString().ToLowerInvariant()} 需要 useTableProperty=true（当前 false）";
                    return false;
                }
                kind = explicitKind;
                return true;
            }

            if (!unit.UseTableProperty) { kind = HarnessUnitKind.Override; return true; }
            if (team == BattleUnitTeam.Player) { kind = HarnessUnitKind.Hero; return true; }

            // 敌方 + 查表：enemyUnitSource（auto→monster 保持旧行为）
            var src = (EnemyUnitSource ?? "auto").Trim();
            if (src.Length == 0 || string.Equals(src, "auto", StringComparison.OrdinalIgnoreCase))
            { kind = HarnessUnitKind.Monster; return true; }
            if (string.Equals(src, "hero", StringComparison.OrdinalIgnoreCase)) { kind = HarnessUnitKind.Hero; return true; }
            if (string.Equals(src, "monster", StringComparison.OrdinalIgnoreCase)) { kind = HarnessUnitKind.Monster; return true; }

            errorCode = "CFG-020";
            error = $"enemyUnitSource='{EnemyUnitSource}' 非法（auto/hero/monster）";
            return false;
        }

        private static bool TryParseUnitKind(string raw, out HarnessUnitKind kind)
        {
            switch (raw.Trim().ToLowerInvariant())
            {
                case "auto": kind = HarnessUnitKind.Auto; return true;
                case "hero": kind = HarnessUnitKind.Hero; return true;
                case "monster": kind = HarnessUnitKind.Monster; return true;
                case "override": kind = HarnessUnitKind.Override; return true;
                default: kind = HarnessUnitKind.Auto; return false;
            }
        }

        /// <summary>逐单位校验：站位（含同队重复）、属性来源解析、装备组合（CFG-006/007/008/014/015/022~029）。</summary>
        private void ValidateOneUnit(List<string> errors, string label, PlayerUnitConfig u,
            BattleUnitTeam team, bool isWaveUnit, HashSet<string> usedSlots)
        {
            var emptyCode = isWaveUnit ? "CFG-022" : "CFG-006";
            var posCode = isWaveUnit ? "CFG-023" : "CFG-007";

            if (string.IsNullOrWhiteSpace(u.UnitId)) errors.Add($"[{emptyCode}] {label}.unitId 为空");

            var rowOk = TryParseRow(u.PosRow, out var row);
            if (!rowOk) errors.Add($"[{posCode}] {label}.posRow='{u.PosRow}' 非法（Front/Mid/Back/Append）");
            if (u.PosIndex < 1 || u.PosIndex > 3) errors.Add($"[{posCode}] {label}.posIndex={u.PosIndex} 非法（1~3）");
            if (rowOk && u.PosIndex >= 1 && u.PosIndex <= 3)
            {
                var slotKey = $"{row}_{u.PosIndex}";
                if (!usedSlots.Add(slotKey))
                    errors.Add($"[CFG-024] {label} 站位({row},{u.PosIndex}) 与同队其他单位重复");
            }

            if (!TryResolveUnitKind(u, team, out var kind, out var code, out var msg))
            {
                // CFG-020 已在 Validate 顶层统一报一次，避免同一非法 enemyUnitSource 每单位重复刷屏
                if (code != "CFG-020") errors.Add($"[{code}] {label}: {msg}");
                return;
            }

            var hasEquip = !string.IsNullOrWhiteSpace(u.EquipSpecs);
            if (kind == HarnessUnitKind.Override)
            {
                if (u.InitHp <= 0) errors.Add($"[CFG-008] {label} 覆盖属性模式下 initHp 必须 > 0");
                if (hasEquip)
                    errors.Add($"[{(isWaveUnit ? "CFG-025" : "CFG-014")}] {label}.equipSpecs 仅支持 hero 口径（useTableProperty=true）");
                return;
            }

            if (!string.IsNullOrWhiteSpace(u.UnitId) && !int.TryParse(u.UnitId, out _))
                errors.Add($"[CFG-022] {label}.unitId='{u.UnitId}' 必须为数字 HeroId（hero/monster 查表）");
            if (kind == HarnessUnitKind.Monster && hasEquip)
                errors.Add($"[CFG-026] {label}.equipSpecs: monster 口径无装备落点；敌方请设 unitKind/enemyUnitSource=hero");
            else if (hasEquip)
                ValidateEquipSpecs(errors, label, u);
        }

        private void ValidateWaveCoefOverrides(List<string> errors)
        {
            if (WaveCoefOverrides == null) return;
            for (var i = 0; i < WaveCoefOverrides.Count; i++)
            {
                var o = WaveCoefOverrides[i];
                if (o == null) { errors.Add($"[CFG-018] waveCoefOverrides[{i}] 为 null"); continue; }
                if (o.EventId <= 0) errors.Add($"[CFG-018] waveCoefOverrides[{i}].eventId 必须 > 0");
                if (o.LifeCoef < 0f || o.AttackCoef < 0f)
                    errors.Add($"[CFG-019] waveCoefOverrides[{i}] 系数不能为负（0 = 不覆盖）");
                if (o.LifeCoef <= 0f && o.AttackCoef <= 0f)
                    errors.Add($"[CFG-019] waveCoefOverrides[{i}] lifeCoef/attackCoef 至少要有一个 > 0");
            }
        }

        /// <summary>
        /// equipSpecs 的**格式**校验（表存在性在 Build 阶段查表校验，那时表已加载）。
        /// 规则与 EditorJD EquipSpecs 一致：装备Id#强化等级，'|' 分隔；强化等级可省略或 -1（满级）。
        /// </summary>
        private static void ValidateEquipSpecs(List<string> errors, string label, PlayerUnitConfig unit)
        {
            foreach (var raw in unit.EquipSpecs.Split('|'))
            {
                var token = raw?.Trim();
                if (string.IsNullOrEmpty(token)) continue;

                var parts = token.Split('#');
                if (!int.TryParse(parts[0].Trim(), out var equipId) || equipId <= 0)
                {
                    errors.Add($"[CFG-015] {label}.equipSpecs 条目 '{token}' 的装备Id 非法（期望 装备Id#强化等级）");
                    continue;
                }

                if (parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]) &&
                    !int.TryParse(parts[1].Trim(), out _))
                {
                    errors.Add($"[CFG-015] {label}.equipSpecs 条目 '{token}' 的强化等级非法（期望整数，缺省=满级）");
                }
            }
        }
    }

    public sealed class PlayerUnitConfig
    {
        public bool IsEnabled { get; set; } = true;
        public string UnitId { get; set; }
        public string PosRow { get; set; } = "Front";
        public int PosIndex { get; set; } = 1;
        public bool UseTableProperty { get; set; } = true;

        /// <summary>
        /// 属性来源，可选 <c>auto</c>（默认）/ <c>hero</c> / <c>monster</c> / <c>override</c>。
        ///
        /// - 未填或 <c>auto</c>：<c>useTableProperty=false</c> → override；否则我方 hero、敌方按
        ///   <see cref="BattleJsonConfig.EnemyUnitSource"/>（auto→monster）；
        /// - 显式指定时必须与 <see cref="UseTableProperty"/> 一致：hero/monster 要求 true，override 要求 false；
        /// - 仅 hero/monster 会查表算属性；hero 才支持 <see cref="EquipSpecs"/>。
        /// </summary>
        public string UnitKind { get; set; }

        public int Level { get; set; } = 1;
        public int Star { get; set; } = 1;
        public int Adv { get; set; }
        public bool ResearchBoss { get; set; }

        // override 模式属性（useTableProperty=false）
        public int InitHp { get; set; }
        public int InitMp { get; set; }
        public int InitAttack { get; set; }
        public int InitMagicAttack { get; set; }
        public int InitAttackInterval { get; set; } = 1000;
        public int InitDef { get; set; }
        public int InitMagDef { get; set; }
        public int InitAttackSpeed { get; set; }
        public float InitMoveSpeed { get; set; } = 1f;
        public int InitPhysicalDmgPct { get; set; }
        public int InitPhysicalDefPct { get; set; }
        public int InitMagicDmgPct { get; set; }
        public int InitMagicDefPct { get; set; }
        public int InitAllDmgPct { get; set; }
        public int InitAllDefPct { get; set; }
        public int InitCritPct { get; set; }
        public int InitCritBonus { get; set; }
        public int InitCritPctDef { get; set; }
        public int InitAccurate { get; set; }
        public int InitDodge { get; set; }
        public int InitGetHealPct { get; set; }
        public int InitCauseHealPct { get; set; }
        public int InitEffectAccuratePct { get; set; }
        public int InitEffectDefPct { get; set; }
        public int InitMpRecoverRate { get; set; }

        public string[] ExtraInitSkills { get; set; }
        public string[] ExtraInitSkillSelections { get; set; }
        public bool ReplaceDefaultSkills { get; set; }

        /// <summary>
        /// 装备 / 武器槽："装备Id#强化等级|装备Id#强化等级|..."（与 EditorJD 的 EquipSpecs 同格式）。
        /// 例：<c>260010#50|260022#50|260034#50|260046#50</c>（S01 四件套满强化）。
        /// 装备Id = Equipment 表主键（= 道具Id）；强化等级缺省或 -1 = 满级；同部位以先填的为准。
        /// 仅 hero 口径（<c>useTableProperty=true</c> 且解析为 hero，双方均可）生效；
        /// monster/override 路径没有装备落点，填了会报配置错误（CFG-026/CFG-014/CFG-025）。
        /// </summary>
        public string EquipSpecs { get; set; }

        /// <summary>
        /// 血量系数：最终最大生命 × 该值（对应 <c>FsBattleStartUnitData.LifeCoef</c>，
        /// 与 <c>P10BattleEventFight.LifeCoef</c> 同语义）。
        /// 只对 monster 口径生效（手填敌波复现关卡系数）；0 或未填 = 1（不缩放），≤0 由引擎按 1 处理。
        /// </summary>
        public float LifeCoef { get; set; }

        /// <summary>
        /// 攻击系数：物理攻击 / 魔法攻击 × 该值（对应 <c>FsBattleStartUnitData.AttackCoef</c>）。
        /// 只对 monster 口径生效；0 或未填 = 1（不缩放）。
        /// 注意：防御、攻速、暴击、伤害百分比<b>都不</b>被该系数缩放（与引擎一致）。
        /// </summary>
        public float AttackCoef { get; set; }
    }

    public sealed class WaveConfig
    {
        public string Type { get; set; } = "enemy";
        public long MapId { get; set; }
        public long EventId { get; set; } = -1;
        public long EventGroupId { get; set; } = -1;
        public List<PlayerUnitConfig> Units { get; set; } = new List<PlayerUnitConfig>();
    }

    public sealed class AutoRespondConfig
    {
        /// <summary>firstOption / fixed</summary>
        public string Mode { get; set; } = "firstOption";
        public int FixedCode { get; set; } = 1;
        public int DelayFrames { get; set; } = 1;
    }

    public sealed class BattleLogConfigOverride
    {
        public bool Enabled { get; set; } = true;
        public bool Skill { get; set; } = true;
        public bool BattlePhase { get; set; } = true;
        public bool TargetSelect { get; set; }
        public bool Timing { get; set; } = true;
    }

    /// <summary>只覆盖某一波怪物（按 P10BattleEventFight 行 Id 定位）的攻/血系数。</summary>
    public sealed class WaveCoefOverride
    {
        /// <summary>P10BattleEventFight.Id（战斗事件行主键）。</summary>
        public long EventId { get; set; }

        /// <summary>生命系数（怪物最大生命 × 该值）；0 = 不覆盖。</summary>
        public float LifeCoef { get; set; }

        /// <summary>进攻系数（怪物物攻/魔攻 × 该值）；0 = 不覆盖。</summary>
        public float AttackCoef { get; set; }

        /// <summary>怪物等级覆盖（对应 P10BattleEventFight.MonsterLevel）；0 = 不覆盖。用于“只改等级”的跑测。</summary>
        public int MonsterLevel { get; set; }
    }

    /// <summary>
    /// 三选一 / 交互策略配置（只对非 manual 的 stage 跑测生效；为空时保持旧行为）。
    /// 策略实现复用 Core 的 ISelectionPolicy：
    /// - <c>random</c> / <c>seededRandom</c>：种子派生，同 seed 同结果（可复现，用于对拍/回归）；
    /// - <c>realRandom</c> / <c>real</c>：进程熵源，**同 seed 也不同结果**（不可复现，用于观察真随机分布）；
    /// - <c>first</c> / <c>fixed</c> / <c>rarityFirst</c> / <c>heroFirst</c>：确定性偏好。
    /// Scout 与 Pact 不参与随机：两者固定走保守方案（停止 / 拒绝），日志记 policy=conservative。
    /// </summary>
    public sealed class SelectionPolicyConfig
    {
        public string Name { get; set; } = "first";

        /// <summary>fixed 策略的目标槽位（0 基；默认 0 = 第一张）。</summary>
        public int FixedCode { get; set; }

        /// <summary>heroFirst 策略优先选择的角色 Id（可多个）。</summary>
        public int[] HeroIds { get; set; } = Array.Empty<int>();

        /// <summary>seededRandom 的额外种子偏移（默认 0）。realRandom 不使用该值。</summary>
        public int Seed { get; set; }
    }

    /// <summary>
    /// 本次跑测实际使用的数据表来源。来自 BattleLab 本地库的 manifest.json
    /// （版本目录）或任务镜像的 .battlelab-dt.json；用于 summary 回溯"这一局用的是哪版表"。
    /// </summary>
    public sealed class DataTablesMeta
    {
        public string Dir { get; set; }
        public string Version { get; set; }
        public string Sha256 { get; set; }
        public int FileCount { get; set; }
        public long TotalBytes { get; set; }
        public bool Mirror { get; set; }
        public string SyncedAt { get; set; }
    }
}
