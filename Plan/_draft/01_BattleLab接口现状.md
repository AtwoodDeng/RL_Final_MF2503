# BattleLab 接口现状（RL 环境读者版）

> 调研对象：`D:\Unity\Silence\game_p10\game_p10` 仓库中的 BattleLab（无头战斗模拟器）。
> 调研时间：2026-11-15 18:20–18:35（Asia/Shanghai）。
> 约束：全程只读；未修改任何项目代码、配置、xlsx/bytes。真局输出只写到 `out/BattleLab/_rlinv/`（临时目录），本文件是唯一新建的 Markdown。
> 标注约定：
> - **【已核实】**：本会话直接读代码确认；
> - **【已核实·实测】**：本会话实际运行命令确认；
> - **【未核实】**：仅来自文档/推断，未独立验证。
> 行号均为当前工作区文件的真实行号；命令均在仓库根执行。

---

## 0. 结论速览

| # | 结论 | 状态 |
|---|---|---|
| 1 | Harness 是**单次、单配置、单局进程**：`Main` 解析一个 `--config`，跑完一局写 `summary.json` 后退出；没有常驻循环、reset/step、stdio 协议。 | 【已核实】`Tools/BattleLab/P10Battle.Harness/Program.cs:13-240` |
| 2 | stage 模式已接通真实关卡链：`P10StageWaveBuilder.BuildFromStage` → WaitNext/DisplayRarity/Stat/Adventure/Fight 等事件波；实测 9912 关 7 场战斗、47 个交互块、9480 帧正常打完。 | 【已核实·实测】 |
| 3 | 策略层已接进 Harness：`selectionPolicy` 的 first/fixed/rarityFirst/heroFirst/seededRandom 都会真实改写 BlockReturn；但 **Adventure/Pact/Scout 的 binary 块不走策略**，固定回退 `code=100`。 | 【已核实】`HarnessBattle.cs:95-199,407-452`；实测 Adventure 记录 `policy=fallback` |
| 4 | `decisions.ndjson` 是“决策输入快照”，不是完整 transition：只记录经过 `Choose/Record` 的块，WaitNext/NextWaveBtn/AllBegin 不写；不含胜负/奖励；`roundIndex` 在 Harness 恒为 0。 | 【已核实】`HarnessBattle.cs:204-260,401-403`；实测 47 blocks → 16 decisions |
| 5 | `summary.json` 可重复：同 config+seed 双跑，除 `realSeconds` 外逐字节一致（小局与 9912 关均实测通过）。 | 【已核实·实测】README §5 方法 |

---

## 1. 构建与运行

### 1.1 构建流水线（build.ps1）

【已核实】`Tools/BattleLab/build.ps1`

| 阶段 | 做什么 | 证据 |
|---|---|---|
| 0 | 跑 `gen-project.ps1 -Check`；csproj/lock 与源码不一致时自动重新生成（生成物只写 `out/BattleLab/build`） | `build.ps1:27-35`；`gen-project.ps1:194-218` |
| 1 | 编译 `P10Framework.Standalone.csproj`（GameFramework + UnityEngine/GameHotfix 垫片） | `build.ps1:42-63`；`gen-project.ps1:60-80,190-191` |
| 2 | 编译 `P10Battle.Standalone.csproj`（Core + 数据层） | 同上 |
| 3 | 把 Framework/Core 的 dll/pdb 复制到 `out/BattleLab/lib` | `build.ps1:66-80` |
| 4 | 编译 Harness（固定引用 `out/BattleLab/lib` 的 DLL），产物复制到 `out/BattleLab/harness` | `build.ps1:82-109`；`P10Battle.Harness.csproj:13-23` |
| 5 | 可选：若 `gen-audit.ps1` 已生成审计工程，再编 Audit 变体到 `out/BattleLab/audit`；失败只告警 | `build.ps1:111-154` |

> 术语不一致：README/脚本注释称“两阶段”（指 `gen-project` 生成的 stage1/stage2 两个 csproj），但 `build.ps1` 实际顺序编译 **3 个程序集**（P10Framework、P10Battle.Core、P10Battle.Harness），外加可选 Audit 变体。【已核实】`README.md:12-13`、`build.ps1:4,155`
>
> 依赖：.NET **10** SDK、PowerShell 5.1+、离线 NuGet（`NuGet.config` 带 `<clear/>`）。Harness 目标框架 `net10.0`。【已核实】`P10Battle.Harness.csproj:4`、`README.md:4`、`gen-project.ps1:219-221`

### 1.2 可执行入口

【已核实·实测】稳定入口：

```powershell
dotnet out/BattleLab/harness/P10Battle.Harness.dll --config <cfg> [--out <dir>] [...]
```

- 目录内是 `P10Battle.Harness.dll/.deps.json/.runtimeconfig.json` + `P10Battle.Core.dll` + `P10Framework.dll`；build.ps1 只复制 `.dll/.json/.pdb`，没有复制 apphost `.exe`，因此必须用 `dotnet` 启动。【已核实】`build.ps1:97-109`；目录实测
- 也可 `dotnet run --project Tools/BattleLab/P10Battle.Harness -- ...`，但 Harness 工程按固定路径引用 `out/BattleLab/lib`，所以仍需先 build Framework/Core。【已核实】`P10Battle.Harness.csproj:14-22`、`README.md:61-74`
- `out/BattleLab/harness` 的 DLL 时间戳/版本取决于上次 build；本次调研直接使用现有产物，未重新构建。

### 1.3 CLI 参数（全集）

【已核实】`Program.cs:22-44,242-246,308-328`

| 参数 | 语义 | 优先级/默认 | 证据 |
|---|---|---|---|
| `--config <path>` | 跑测配置 JSON，**必填** | 缺失/不存在 → exit 2 | `Program.cs:26,46-50` |
| `--out <dir>` | 输出目录 | 默认 `out/BattleLab/out/<name>_<yyyyMMdd_HHmmss>` | `Program.cs:119-124` |
| `--repo-root <dir>` | 工程根 | 默认从 cwd 向上找同时含 `Assets`+`Docs` 的目录 | `Program.cs:294-306` |
| `--datatable-dir <dir>` | 数据表目录 | CLI > 环境变量 `P10_BATTLE_DATATABLE_DIR` > 配置 `dataTableDir` > 默认 `out/BattleLab/DataTables`；若指向本地库根则跟随 `current.json` | `Program.cs:252-281` |
| `--seed <int>` | 覆盖配置 `seed` | 在配置校验**之前**覆盖，因此可把 0 传成 CFG-004 | `Program.cs:30,63,98` |
| `--print-decisions` | 打开决策日志（控制台+战斗日志+`decisions.ndjson`） | 等价 `logDecisions=true` / `P10_BATTLE_LOG_DECISIONS=1` | `Program.cs:31,65-69,204-219` |
| `--validate-only` | 只做配置 schema 校验 | 在数据表/输出目录/布局之前返回（repoRoot 已解析并打印）；**不检查表目录、manifest、layout、表内容** | `Program.cs:32,81-88` |
| `--print-tables` | 加载数据表并打印表名（带 `--verbose` 时打印 `表名=行数`） | 会创建 out 目录与日志 sink，然后 return 0 | `Program.cs:33,127-148` |
| `--verbose` | 详细日志（表初始化、layout 行数/队形、TeamIndexPoint、Cfg 各模块 OK） | 不打印决策；决策需 `--print-decisions` | `Program.cs:34,142-150,173-201` |
| `-h` / `--help` | 用法，exit 0 | — | `Program.cs:35-38` |
| 其他 | 未知参数 → stderr + 用法，exit 2 | — | `Program.cs:39-43` |

补充事实：

- 不支持 `--flag=value` 形式；所有带值参数必须空格分隔。【已核实】`Program.cs:24-34,242-246`
- 没有 `--fps`、`--stage`、`--serve-stdio`、`--reset` 等覆盖项；这些只能进 config 或不存在。【已核实】`Program.cs:22-44` 全表
- `--seed abc` 在 `int.Parse` 处**未捕获异常**（在 `try` 之前），进程以 .NET 未处理异常退出，实测退出码为 `-532462766`，不是 2/3。【已核实·实测】`Program.cs:30`

### 1.4 退出码

【已核实·实测】

| 退出码 | 条件 | 证据/实测 |
|---|---|---|
| `0` | 正常跑完且 `completed=true`；或 `--validate-only`/`--print-tables`/`--help` | `Program.cs:84-88,144-148,226`；实测 validate-only=0 |
| `1` | 战斗没有以 `PlayState.End` 结束（超时、卡死、StartBattle 异常、未完成） | `Program.cs:226`；实测 MaxFramesExceeded 配置 → 1 |
| `2` | 未知参数；缺/找不到 `--config`；配置反序列化失败；`cfg.Validate()` 有错；数据表目录不存在；数据表目录指向项目 `Assets/GameRes/DataTables` | `Program.cs:39-61,72-78,96-109`；实测未知参数/缺配置/项目 bytes 均=2 |
| `3` | `try` 块内未捕获异常（如 stage 构建返回 null、未知 selectionPolicy、表解析失败） | `Program.cs:228-232` |
| 非标准负数 | `--seed` 非整数、参数缺值等解析期未捕获异常 | 实测 `-532462766` |

> 注意：`--validate-only` 与项目 bytes 检查的顺序是“先返回”。实测 `--validate-only --datatable-dir Assets/GameRes/DataTables` 退出 0；去掉 `--validate-only` 才退出 2。【已核实·实测】

### 1.5 运行期产物

【已核实】`Program.cs:119-138,204-224`、`BattleRunner.cs:145-202`

| 产物 | 内容 | 何时产生 |
|---|---|---|
| `summary.json` | 单局结果汇总（字段见 §5） | 每局结束都写 |
| `logs/battle_log_*.txt` | 与 Unity 同格式战斗日志（UTF-8，无 BOM） | 启动时创建 sink；`battleLog.enabled=false` 时通常只剩文件头 |
| `decisions.ndjson` | 每次决策一行 JSON（UTF-8，无 BOM） | 仅 `logDecisions=true` 且该块未被过滤时追加 |

> `--print-tables`/`--print-decisions` 也会先创建 out 目录和日志文件；实测 `--print-tables` 在 `out/BattleLab/out/` 下留下一个只含日志头的目录。【已核实·实测】

---

## 2. 配置 schema（`BattleJsonConfig`）

【已核实】`Tools/BattleLab/P10Battle.Harness/BattleJsonConfig.cs`

### 2.1 反序列化规则

- `System.Text.Json`，`PropertyNameCaseInsensitive=true`，允许 `//` 注释与尾逗号，枚举用字符串。【已核实】`BattleJsonConfig.cs:76-82`
- **未知字段被静默忽略**（没有 `UnmappedMemberHandling.Disallow`）：拼错字段不会报错。【已核实】`BattleJsonConfig.cs:76-90`
- 顶层 `schemaVersion` 必须为 1（CFG-001）。【已核实】`:95`

### 2.2 顶层字段

| 字段 | 类型/默认 | 作用与落点 | 证据 |
|---|---|---|---|
| `schemaVersion` | int / 1 | 必须 1 | `:12,95` |
| `name` | string / "unnamed" | 写入 `summary.config`、默认 out 目录名 | `:13`；`BattleRunner.cs:150` |
| `fps` | int / 30 | 1–120；`dt=1/fps`，决定 `logicSeconds≈frames/fps` | `:14,96`；`BattleRunner.cs:59` |
| `seed` | int / 1 | 不能为 0；战斗 RNG 种子；`--seed` 可覆盖 | `:15,98` |
| `waveSeed` | int / 0 | 0 → 确定性回退 `(seed,1)` 并告警；非 0 → `P10WaveSeedProvider.UseDeterministic(seed,waveSeed)` | `:16`；`Program.cs:159-168` |
| `maxFrames` | int / 18000 | >0；Runner 另有 `maxTicks=max(1000,4×maxFrames)` | `:17,97`；`BattleRunner.cs:75,88-94` |
| `sceneName` | string / null | manual 缺省 `BattleJDTestPlayerBattleAI`；stage 只在非空时覆盖关卡表值 | `:18`；`BattleBuilder.cs:21,64` |
| `bigMapId` | long / 0 | **仅 manual**：>0 时 `SetupBigMap`（BattleType 从 BigMapLevel 表来）；=0 时 `BigMapData(0,0,NormalBattle)` | `:19`；`BattleBuilder.cs:43-44`；`FsBattleStartData.cs:300-306` |
| `stageId` | long / 0 | stage 模式必填 >0；**manual 模式实际被 `SetupBigMap` 忽略** | `:20,133`；`FsBattleStartData.cs:359-363` |
| `waveSourceMode` | string / "manual" | `manual` / `stage`，其他 CFG-017 | `:26,135-138` |
| `waveCoefOverrides` | list / [] | 仅 stage 生效；按 `P10BattleEventFight.Id` 内存覆盖攻/血系数 | `:32,157-170`；`BattleBuilder.cs:82-127` |
| `selectionPolicy` | object / null | 空 = 旧 legacy 行为；非空 = 走 `ISelectionPolicy` | `:37`；`HarnessBattle.cs:407-431` |
| `logDecisions` | bool / false | 决策日志开关；CLI/env 可覆盖 | `:45`；`Program.cs:65-69` |
| `healingRes` | int / 0 | manual 直接写入；stage 仅在 >0 时覆盖关卡表值（关卡表默认 1000） | `:47`；`BattleBuilder.cs:22,65`；`P10StageWaveBuilder.cs:46,238` |
| `isDuelMode` | bool / false | 写入 `FsBattleStartData.IsDuelMode`，两种模式都生效 | `:48`；`BattleBuilder.cs:23,66` |
| `playerUnits` | list / [] | 至少 1 个；CFG-005 | `:50,99` |
| `waves` | list / [] | manual 必填；stage 模式即使填了也会被 builder 忽略，但仍参与校验 | `:51,114-129`；`BattleBuilder.cs:54-76` |
| `extraInitSkills` | string[] / null | 全局额外初始技能，单位未填时兜底 | `:53`；`BattleBuilder.cs:221` |
| `extraInitSkillSelections` | string[] / null | 全局预置 SS，单位未填时兜底 | `:54`；`BattleBuilder.cs:222` |
| `replaceDefaultSkills` | bool / false | 与单位字段取 OR，决定 `AdditionalSkillMode.Replace` | `:55`；`BattleBuilder.cs:232-234` |
| `customSkillSelectionKeys` | string[] / null | 透传到 `FsBattleStartData` | `:56`；`BattleBuilder.cs:24,67` |
| `customClassSelectionKeys` | string[] / null | 同上 | `:57`；`BattleBuilder.cs:25,68` |
| `initTeamSkillSelectionKeys` | string[] / null | 开局预置团队 SS | `:58`；`BattleBuilder.cs:26,69` |
| `layoutFile` | string / `out/BattleLab/Data/layout_battlejd.json` | 相对 repoRoot；找不到再试 `out/BattleLab/<layoutFile>`；再不行用内置默认布局并告警 | `:60`；`LayoutLoader.cs:23-41`；`Program.cs:171-172` |
| `dataTableDir` | string / `out/BattleLab/DataTables` | CLI/env/config 三级优先级；指向库根时跟随 `current.json`；禁止项目 bytes | `:67`；`Program.cs:252-281,96-103` |
| `dataTables` | object / `[JsonIgnore]` | 运行期由 Program 填充，不参与反序列化 | `:70-71`；`Program.cs:111-112` |
| `autoRespond` | object / `{mode:"firstOption",fixedCode:1,delayFrames:1}` | **仅在无 selectionPolicy 时决定旧应答**；`delayFrames` 始终生效 | `:73`；`BattleJsonConfig.cs:265-271`；`HarnessBattle.cs:103,350-359` |
| `battleLog` | object / 全开（targetSelect 除外） | 日志 sink 开关 | `:74`；`Program.cs:127-135` |

### 2.3 嵌套结构

【已核实】`BattleJsonConfig.cs:204-311`

| 类型 | 字段 |
|---|---|
| `PlayerUnitConfig` | `isEnabled`(默认 true)、`unitId`、`posRow`(Front/Mid/Back)、`posIndex`(1–3)、`useTableProperty`(默认 true)、`level`、`star`、`adv`、`researchBoss`、`initHp/initMp/initAttack/initMagicAttack/initAttackInterval/initDef/initMagDef/initAttackSpeed/initMoveSpeed`、`initPhysicalDmgPct/initPhysicalDefPct/initMagicDmgPct/initMagicDefPct/initAllDmgPct/initAllDefPct/initCritPct/initCritBonus/initCritPctDef/initAccurate/initDodge/initGetHealPct/initCauseHealPct/initEffectAccuratePct/initEffectDefPct/initMpRecoverRate`、`extraInitSkills`、`extraInitSkillSelections`、`replaceDefaultSkills`、`equipSpecs` |
| `WaveConfig` | `type`(默认 enemy)、`mapId`、`eventId`(默认 -1)、`eventGroupId`(默认 -1)、`units` |
| `AutoRespondConfig` | `mode`(firstOption/fixed)、`fixedCode`、`delayFrames` |
| `BattleLogConfigOverride` | `enabled`、`skill`、`battlePhase`、`targetSelect`、`timing` |
| `WaveCoefOverride` | `eventId`（Fight 行主键）、`lifeCoef`、`attackCoef`（0=不覆盖） |
| `SelectionPolicyConfig` | `name`(默认 first)、`fixedCode`（**0 基槽位**）、`heroIds`、`seed`（seededRandom 额外偏移） |

> `adv`、`researchBoss` 两个字段在 Harness 里**只声明、从未被 `BattleBuilder` 读取**（全工程 grep 无消费点）。【已核实】`BattleJsonConfig.cs:213-214`
> `WaveConfig.eventId/eventGroupId` 在 manual 构建中也**未被使用**；manual 只认 `type=enemy` + `units`。【已核实】`BattleBuilder.cs:17-48`

### 2.4 manual vs stage 模式差异

| 维度 | manual | stage | 证据 |
|---|---|---|---|
| 波次来源 | JSON `waves[]` 手填 | `stageId` → BigMapLevel/MapLevel → `P10BattleEvent` | `BattleBuilder.cs:12-15` |
| 事件波 | **不支持**（非 enemy → CFG-010） | 支持：WaitNext、可选 DisplayRarity、Stat/Adventure/Pact/Scout/Loot/Fight… | `BattleJsonConfig.cs:124-125`；`P10StageWaveBuilder.cs:365-410` |
| BattleType | `AddEnemyWave(..., NormalBattle, ...)`；若 `bigMapId>0` 则 `BigMapData.BattleType` 取表值 | 取关卡表 `BigMapLevel.BattleType` | `BattleBuilder.cs:38,43`；`P10StageWaveBuilder.cs:108` |
| 敌队单位 | `FsMonsterStartUnitData`（useTableProperty=true）或 `FsOverrideStartUnitData`（false） | 由事件波/Fight 行生成 | `BattleBuilder.cs:129-178` |
| SceneName/HealingRes | 配置直写；SceneName 缺省 `BattleJDTestPlayerBattleAI`；HealingRes 默认 0 | 关卡表值；配置只在显式非空/>0 时覆盖 | `BattleBuilder.cs:21-22,63-65` |
| monsterWaveIndex | 恒 `-1`（manual 的 Enemies 波不参与 `AssignMonsterWaveIndex`） | 按 Fight 事件波 0 起编号 | 实测 small= -1、stage=0..6；`P10StageWaveBuilder.cs:199-228` |
| 决策块 | 通常只有 AllBegin + 战后升级/掉落确认（无事件波） | 大量 WaitNext/Stat/Adventure/Upgrade 块 | 实测 small/blue7 均只有 1 个 AllBegin |
| 校验 | waves 必填、type 必须 enemy、mapId>0、units 非空 | 可省略 waves；stageId>0 | `BattleJsonConfig.cs:114-138` |

### 2.5 校验错误码（CFG-0xx）

【已核实】`BattleJsonConfig.cs:92-143,157-201`

| 码 | 触发条件 | 说明 |
|---|---|---|
| `CFG-001` | `schemaVersion != 1` | 仅支持 1 |
| `CFG-002` | `fps<=0` 或 `>120` | 1–120 |
| `CFG-003` | `maxFrames<=0` | 必须 >0 |
| `CFG-004` | `seed==0` | 确定性要求非 0 |
| `CFG-005` | `playerUnits` 为 null/空 | 至少 1 个 |
| `CFG-006` | 单位项为 null；启用单位 `unitId` 为空 | 只校验启用单位 |
| `CFG-007` | `posRow` 不是 Front/Mid/Back；`posIndex` 不在 1–3 | — |
| `CFG-008` | `useTableProperty=false` 且 `initHp<=0` | 覆盖属性模式必须给血 |
| `CFG-009` | waves 为空（manual）；或 wave 项为 null | stage 模式允许空 |
| `CFG-010` | manual 波 `type != enemy` | 事件波请用 stage |
| `CFG-011` | wave `mapId<=0` | — |
| `CFG-012` | wave `units` 为空 | — |
| `CFG-013` | `dataTableDir` 为空 | 注意：只是空串校验，不检查目录存在 |
| `CFG-014` | 填了 `equipSpecs` 但 `useTableProperty=false` | 装备不会生效 |
| `CFG-015` | `equipSpecs` 格式非法（装备 Id/强化等级） | 装备 Id 必须 >0，强化等级可省略或 -1 |
| `CFG-016` | `stage` 模式 `stageId<=0` | — |
| `CFG-017` | `waveSourceMode` 既不是 manual 也不是 stage | — |
| `CFG-018` | `waveCoefOverrides` 项为 null 或 `eventId<=0` | — |
| `CFG-019` | 系数为负；或 lifeCoef/attackCoef 都 <=0 | 0 表示不覆盖 |

> 校验只做 schema/字段级检查；**不校验** `unitId` 是否存在于表、`layoutFile` 是否存在、`dataTableDir` 是否可读、`stageId` 是否在表中、`equipSpecs` 的装备 Id 是否存在（后者在 Build 阶段查表时才发现）。【已核实】`BattleJsonConfig.cs:172-175`、`Program.cs:84-88`、`BattleBuilder.cs:61`

### 2.6 最小可用 stage 模式字段清单（不是完整文件）

【已核实】基于 `BattleJsonConfig.Validate` 与 `BattleBuilder.BuildStage` 的实际读取路径：

| 必需字段 | 说明 |
|---|---|
| `schemaVersion: 1` | 否则 CFG-001 |
| `name` | 任意非空字符串 |
| `fps` | 如 30 |
| `seed` | 非 0 |
| `maxFrames` | >0（常用 `fps × 目标秒数`） |
| `waveSourceMode: "stage"` | 区分 manual |
| `stageId` | >0，且必须是 BigMapLevel/MapLevel 中真实存在的 Stage |
| `playerUnits` | 至少 1 个启用单位；每项需要 `unitId`、`posRow`、`posIndex`、`useTableProperty`、`level`、`star`（用表属性时） |
| `layoutFile` | 通常 `out/BattleLab/Data/layout_battlejd.json` |
| `dataTableDir` | 建议 `out/BattleLab/DataTables`（本地库根，跟随 current.json） |
| `waveSeed` | 建议非 0（0 会回退 `(seed,1)` 并告警） |

可选：`sceneName`（非空才覆盖）、`healingRes`（>0 才覆盖）、`waveCoefOverrides`、`selectionPolicy`、`battleLog`、`isDuelMode`、`initTeamSkillSelectionKeys` 等。
**不要填 `waves`**（stage 模式会忽略；填了反而会参与校验并可能触发 CFG-010/011/012）。

---

## 3. 事件波 / 三选一接入现状

### 3.1 stage 构建链

【已核实】`BattleBuilder.cs:54-76`、`P10StageWaveBuilder.cs:97-119,251-284,365-410`

```
BattleBuilder.BuildStage(cfg.StageId)
  └─ P10StageWaveBuilder.BuildFromStage(stageId, p10DataService)
       ├─ TryResolveStage: Cfg.Ins.Battle.GetMapLevelWellenList / GetBigMapLevelByStage / GetSceneName
       ├─ NewStartData: Init() → SceneName → HealingRes=1000 → SetupBigMap(bigMapId, stageId)
       ├─ 逐 MapLevel（按表行序，不排序）:
       │    waveIndex = Wellen - 1
       │    randSeed = P10WaveSeedProvider.Resolve(StageWave, ...)
       │    AppendP10EventWave → BuildP10EventWaveSequence:
       │        ① WaveData_P10Battle_WaitNext
       │        ② 条件插入 WaveData_DisplayRarity（仅当品质能约束最终结果）
       │        ③ WaveData_P10BattleEvent（Stat/Adventure/Pact/Scout/Loot/Fight/Mining…）
       └─ AssignMonsterWaveIndex: 只给 MechanismType==Battle 的 Fight 波编号（0 起）
```

要点：

- `BuildFromStage` 对 `RetiredCrisisBattle` 直接返回 null；无 MapLevel 行也返回 null，随后 `BuildStage` 抛异常 → Harness exit 3。【已核实】`P10StageWaveBuilder.cs:69-72,103-107`；`BattleBuilder.cs:59-61`
- **stage 模式下** Harness 总是走 `BuildFromStage`，不会走 Unity 对爬塔用的 `BuildTowerFromStage`（`P10Ext.BattleData.cs:418-420`）。因此对 `TowerBattle/TalentTowerBattle` 关卡，Harness 会按普通事件链构建，和 Unity 的爬塔路径可能不同。【已核实-代码；未实测】
- `DisplayRarity` 是否插入由 `WaveData_DisplayRarity.ShouldInsert` 决定；插入时会先锁定品质再进事件。【已核实】`P10StageWaveBuilder.cs:396-404`
- `Loot` 是定时状态机，不 `PopEventBlock`，因此不产生决策块（文档也如此说明）。【已核实】`Docs/specs/2026-11-05_交互自动化_RL框架调研与架构建议.md:99`

### 3.2 Harness 的交互块实现

【已核实】`HarnessBattle.cs:10-86`、`BattleRunner.cs:104-120`

| 环节 | 行为 | 证据 |
|---|---|---|
| 进入块 | `HarnessBattle.PopEventBlock` 把 `GameBlock` 换成 `HeadlessEventBlock` | `HarnessBattle.cs:14-18` |
| 启动 | `CheckBlock` 首 tick 调 `processor.StartGameBlock(battle,this)` | `:41-47` |
| 延迟 | 前 `DelayFrames` 个 tick 返回 0；默认 1 | `:55`；`BattleRunner.cs:104-116` |
| 决策 | `AutoResponder.Choose` 返回 code；`Record` 记录；`StopBlock(code)` | `:57-63` |
| 回传 | 无 UI 事件总线，反射写 `processor.eventReturnCode`，模拟 Unity 的 `OnFinishEvent` | `:60-80` |
| 死锁保护 | 同一块连续 600 tick 未返回 → `BlockDeadlock`，退出码 1 | `BattleRunner.cs:109-114` |

### 3.3 selectionPolicy 支持的名字

【已核实】`HarnessBattle.cs:407-431`

| 配置名（不区分大小写） | 实际类型 | 行为 |
|---|---|---|
| `first` / `firstoption` | `FsFixedPolicy(0)` | 选 slot 0（`Encode`→100） |
| `fixed` | `FsFixedPolicy(cfg.fixedCode)` | `fixedCode` 是 **0 基槽位**；越界夹取；目标不可选时先向下再向上找最近可选 |
| `rarityFirst` | `FsRarityFirstPolicy` | 可选里 Rarity 最大；同 rarity 按 Key 字典序，再按 slot |
| `heroFirst` | `FsHeroFirstPolicy(cfg.heroIds)` | CharacterId 命中目标集合优先；多命中按 rarity/key；无命中回退 rarityFirst |
| `seededRandom` / `random` | `FsSeededRandomPolicy(battle.RandomSeed, cfg.waveSeed, p.Seed)` | 只在可选里均匀抽；不消耗战斗 RNG；种子由 `(battleSeed,waveSeed,waveIndex,roundIndex,eventId,mapLevelId,kind,candidateHash,seedOverride)` FNV 派生 |
| 其他 | 抛 `InvalidOperationException` | 在 AutoResponder 构造期抛出 → Program catch → exit 3 |

补充：

- **不配置 `selectionPolicy`** 时走 legacy：`firstOption` 恒回 `1`（即 slot 1/中间卡），`autoRespond.mode=fixed` 回 `autoRespond.fixedCode`（原始 code，不是 0 基槽位）。【已核实】`HarnessBattle.cs:350-359`
- 因此“加不加 selectionPolicy”会改变 BlockReturn 编码（1 vs 100+slot），旧 batch 基线与新策略结果不可直接混比。【已核实】`FsFixedPolicy.cs:5-9`、`README.md:43-46`
- `AutoRespondConfig.fixedCode` 与 `SelectionPolicyConfig.fixedCode` **同名不同义**：前者是原始 returnCode，后者是 0 基槽位。【已核实】`BattleJsonConfig.cs:267-270,300-304`
- `selectionPolicy` 的类型注释说“只对非 manual 的 stage 跑测生效”，但代码没有 mode 判断；manual 也能注入，只是 manual 通常没有事件波可路由（战后升级/掉落块除外）。【已核实】`BattleJsonConfig.cs:295-297`；`HarnessBattle.cs:145-199`

### 3.4 `FsSelectionCodec` 编码

【已核实】`Assets/Scripts/FrameSyncBattle/Core/Logic/Policy/FsSelectionCodec.cs`

| 规则 | 值 |
|---|---|
| `PayloadBase` | `100` |
| `Encode(AllBegin, v)` | `0` |
| `Encode(Confirm, v)` | `100` |
| `Encode(Select/EnumChoice, slot)` | `100 + slot`（负值先夹 0） |
| `Decode(kind, code)` | `code % 100`；`code<=0` → -1 |
| `IsValidResponse` | 非 AllBegin 时 `code>0` |
| `EncodeClamped` | 先 `ClampSlot(slot,count)` 再 Encode |

> 为什么 0 不是合法 payload：`FsGameBlockCallbackResult.GetBlockReturnValue()` 会对 stopBlock 的 0 做 `Max(1, rtnData)`，把 0 夹成 1；所以“第 0 个选项”必须写成 100。【已核实】`FsSelectionCodec.cs:12-16`；`FsSelectionKind.cs:6-9`

### 3.5 binary（Adventure/Pact/Scout）块当前是否交给策略

**不交给策略。**

- Harness 只在 `LooksLikeSelectBlock` 命中 `Stat`/`Upgrade`/`SkillSelection`/`SelectUpgrade` 时才构建候选上下文；`P10BattleEvent_Adventure/Pact/Scout` 不在名单内。【已核实】`HarnessBattle.cs:445-452`
- 未命中时走 fallback：`return FsSelectionCodec.Encode(FsSelectionKind.Select, 0)`，即 `code=100`，并记录 `policy=fallback`、`options=[]`、`reason="非策略路由块（binary/confirm 等），回退 code=100"`。【已核实】`HarnessBattle.cs:190-198,232-259`
- Core 其实提供了 `FsSelectionContextBuilder.FromBinary(...)`（左右两个 option，`Binary=true`），但 Harness **没有任何调用点**；只有 Unity 页面（`DlgBattleEventUIAdventurePage`/`PactPage`/`ScoutPage`）调用它。【已核实】`FsSelectionContextBuilder.cs:92-121`；Unity 页面 grep
- 实测 9912 关：3 次 Adventure 决策全部是 `policy=fallback chosenCode=100 options=[]`；同一事件会有一个 NextWaveBtn 块（不写 decisions）加一个 Adventure 块（写 fallback）。【已核实·实测】`out/BattleLab/_rlinv/run_stage_1/decisions.ndjson`
- Pact/Scout 本局未出现；按同一路由逻辑推断同样不交给策略。【未核实-实测，已核实-代码】

### 3.6 confirm / wait 块是否产生决策

| 块类型 | 是否进 `summary.blocks` | 是否写 `decisions.ndjson` | 证据 |
|---|---|---|---|
| `AllBegin` | 是（code 0） | **否**（`_skipDecisionLog=true`） | `HarnessBattle.cs:154-174` |
| `WaitNext` / `NextWaveBtn`（按 processor 名或 blockKey 含关键字） | 是（code 100） | **否** | `HarnessBattle.cs:433-438`；实测 20 个 WaitNext 全在 summary、不在 ndjson |
| 非策略路由的 confirm（如 ExpUpgrade 的 `EventBlock` 页面打开块） | 是（code 100） | **是**，`policy="fallback"`、`options=[]` | `HarnessBattle.cs:190-198`；实测 3 条 |
| Stat/Upgrade 真正选择 | 是 | 是（策略成功或 fallback） | 实测 |
| Adventure/Pact/Scout | 是 | 是（fallback） | 实测 Adventure |

> 结论：`decisions.ndjson` 不是“所有交互块日志”，而是“有决策语义或 confirm fallback 的块”；UI-only 块只存在于 `summary.blocks`。【已核实】

### 3.7 round / total 固定值问题

- Harness 构建上下文时**硬编码** `roundIndex=0, totalCount=1`：`TryBuildSelectionContext` 调 `FromCandidates(..., 0, 1, eventId, ...)`；`BuildBaseContext` 同样传 `0,1`。【已核实】`HarnessBattle.cs:345-347,401-403`
- 因此 `decisions.ndjson.roundIndex` 在 Harness 恒为 0；`total` 只出现在控制台/战斗日志的 `FormatDecisionLine`（`total=1`），**不在 ndjson 中**。【已核实】`HarnessBattle.cs:283-293`
- 多轮三选一（同一 eventId 多次 Stat，如 9912 的 event 1201021424 在 frame 3350/3352 连续两次）两行 `roundIndex` 都是 0，只能靠 frame/顺序区分。【已核实·实测】
- 影响：`seededRandom` 的轮次熵丢失（同候选集合不同轮会得到同一随机值）；日志无法直接表达“第几轮/共几轮”。【已核实-代码；影响为推断】`FsSeededRandomPolicy.cs:84-100`、`README.md:58-59`

### 3.8 实测的块/决策统计（stage 9912，seed 770009）

【已核实·实测】`summary.json` + `decisions.ndjson`

| processor | summary blocks | decisions 行 | 说明 |
|---|---:|---:|---|
| `FsBattleWave_P10Battle_WaitNext_Processor` | 20 | 0 | UI-only，跳过 |
| `FsBattleWave_AllBegin_Processor` | 1 | 0 | 开场仪式，跳过 |
| `FsBattleWave_P10BattleEvent_Stat_Processor` | 14 | 7 | 7 个 NextWaveBtn 跳过 + 7 个真实选择（NextWaveBtn 键见 `FsBattleWave_P10BattleEvent_Stat_Processor.cs:51`） |
| `FsBattleWave_P10BattleEvent_Adventure_Processor` | 6 | 3 | 3 个 NextWaveBtn 跳过 + 3 个 fallback（键见 `FsBattleWave_P10BattleEvent_Adventure_Processor.cs:45`） |
| `FsBattleWave_ExpUpgrade_Processor` | 6 | 6 | 3 个 confirm fallback + 3 个真实选择 |
| **合计** | **47** | **16** | — |

---

## 4. 决策日志（`decisions.ndjson`）

### 4.1 `FsPolicyDecisionRecord` 字段（内存 DTO，逐字段）

【已核实】`Assets/Scripts/FrameSyncBattle/Core/Logic/Policy/FsPolicyDecisionRecord.cs:16-55`

| 字段 | 类型 | 默认/来源 | 说明 |
|---|---|---|---|
| `SchemaVersion` | int | 1 | 记录 schema 版本 |
| `Frame` | int | `battle.FrameIndex` 或 `ctx.Frame` | 决策发生逻辑帧 |
| `EventId` | long | `ctx.EventId` | 事件 Id；升级链为 0 |
| `RoundIndex` | int | `ctx.RoundIndex` | Harness 恒 0 |
| `BlockKey` | string | `ctx.BlockKey` 或反射 `GetEventBlockKey()` | 如 `P10BattleEvent_Stat_Block`、`EventBlock` |
| `Kind` | `FsSelectionKind` | `ctx.Kind` | Select/Confirm/EnumChoice/AllBegin |
| `Options` | `List<FsSelectionOption>` | `ctx.Options` 拷贝 | 内存里是完整 option 对象 |
| `ChosenSlot` | int | `Decode(kind, code)` | EnumChoice 时为枚举值；默认 -1 |
| `ChosenKey` | string | 按 slot 找 option | 找不到为 null |
| `ChosenCode` | int | 最终 BlockReturn | 100+slot 等 |
| `PolicyName` | string | `_policy.Name` / `"fallback"` / `"legacy"` | 见 §4.3 |
| `Reason` | string | `LastReason ?? _lastFallbackReason` | 策略理由 |
| `CandidateHash` | int | `ComputeCandidateHash(options)` | FNV-1a 32，非负 |

方法：`ComputeCandidateHash(IReadOnlyList<FsSelectionOption>)`、`Mix(int,int)`、`ToNdjson()`、`ToString()`。【已核实】`:61-104,109-148,200-204`

### 4.2 落盘 `decisions.ndjson` 的实际字段（逐字段）

【已核实】`FsPolicyDecisionRecord.ToNdjson`（`:109-148`）；实测文件逐行核对

```json
{"schemaVersion":1,"frame":119,"kind":"Select","eventId":2431006,"roundIndex":0,
 "blockKey":"P10BattleEvent_Stat_Block","policy":"heroFirst","chosenSlot":0,
 "chosenKey":"2431006:10:CSL_Crit_Claw:ALL_PLAYER","chosenCode":100,
 "candidateHash":931580323,"reason":"heroFirst(fallback=rarity,slot=0,rarity=4)",
 "options":[{"slot":0,"key":"...","characterId":"ALL_PLAYER","rarity":4,"selectable":true}, ...]}
```

| 字段 | 类型 | 备注 |
|---|---|---|
| `schemaVersion` | int | 1 |
| `frame` | int | 逻辑帧 |
| `kind` | string | `AllBegin`/`Confirm`/`Select`/`EnumChoice` |
| `eventId` | long | 0 表示升级链/无事件 |
| `roundIndex` | int | Harness 恒 0 |
| `blockKey` | string/null | FSM 块键 |
| `policy` | string | 策略名 / `fallback` / `legacy` |
| `chosenSlot` | int | 选中的 slot（EnumChoice 为枚举值） |
| `chosenKey` | string/null | 稳定身份 key |
| `chosenCode` | int | 最终 BlockReturn |
| `candidateHash` | int | 见 §4.2 算法 |
| `reason` | string/null | 策略理由或回退原因 |
| `options[]` | array | 仅 5 个字段：`slot`、`key`、`characterId`、`rarity`、`selectable` |

**没有** `optionCount`、`totalCount`、`layer`、`skillLogicType`、`luckLevel`、`ticket`、`weight`、`binary`、`winTeam`、`reward`、`dataVersion`。【已核实】`:125-146`

- `optionCount` 只能由 `options.length` 推导；内存里的 `FsSelectionContext.OptionCount` 是计算属性，不进记录。【已核实】`FsSelectionContext.cs:59-62`
- `candidateHash` 算法：取每个 option 的 `Key`（空则 `#slot{i}`），按 Ordinal 排序，逐个 key 加 `\n` 做 FNV-1a 32，最后 `& 0x7FFFFFFF`；空候选返回 0。【已核实】`FsPolicyDecisionRecord.cs:61-90`
- `kind` 在 fallback 时也总是 `Select`（`AutoResponder` 未构建上下文时默认 `Select`），不会写 `Confirm`。【已核实】`HarnessBattle.cs:234-236`

### 4.3 落盘时机与过滤

【已核实】`HarnessBattle.cs:204-230`、`Program.cs:204-219`

- 每次 `Choose` 返回后，`Record` 立即执行；若 `logDecisions && !skip`：
  1. 控制台打印一行 `[PolicyDecision] ...`；
  2. 写战斗日志 `BattleLogType.BattlePhase`；
  3. 调 `battle.DecisionSink(record)`；
  4. Program 的 sink 用 `File.AppendAllText(..., UTF8Encoding(false))` **逐条追加**到 `out/decisions.ndjson`（每行一个 JSON + `\n`）。
- 不是“整局结束一次性写”，而是决策发生时即时落盘；异常时只告警不中断战斗。【已核实】`Program.cs:207-217`
- 过滤：
  - `AllBegin` 不写；
  - `WaitNext`/`NextWaveBtn` 不写；
  - 其他未路由块写 fallback；
  - 策略未表态时写 fallback（并加 warning）。
- `policy` 取值：
  - 有策略且正常 → `FsFixedPolicy` 的 `Name` 是 `"fixed"`，`FsSeededRandomPolicy` 的 `Name` 是 `"random"`；
  - 策略返回 false/上下文缺失 → `"fallback"`；
  - 完全没配 `selectionPolicy` → `"legacy"`。
- 文件编码 UTF-8 无 BOM；中文原样输出（PowerShell 5.1 默认按 ANSI 读会显示乱码，需 `-Encoding UTF8`）。【已核实·实测】

### 4.4 与 `summary.json` 的关系

【已核实】

| 维度 | `summary.json` | `decisions.ndjson` |
|---|---|---|
| 是否默认产生 | 是 | 否（需 `logDecisions`） |
| 覆盖范围 | 所有 `Choose/Record` 过的块（含 WaitNext/AllBegin/NextWaveBtn） | 仅决策语义块 + confirm fallback |
| 每条内容 | `frame/processor/code/policy/key/reason` | 完整输入上下文 + options + hash + 选中项 |
| 全局结果 | 有 `completed/winTeam/frames/...` | 无 |
| 关联键 | `frame` + `processor`；**没有 blockKey** | `frame` + `blockKey`；没有唯一 decision id |
| 策略回退表示 | `blocks[].policy` 仍是策略名（如 `heroFirst`），看不出 fallback | `policy` 明确写 `fallback` |
| 候选集合 | 无 | `options[]` + `candidateHash` |

> 现状：两份文件不能仅靠一个稳定 id 一一对齐；同一帧若出现多个块，只能按顺序/processor 猜。`summary.blocks` 也不含 `candidateHash`。【已核实】`BattleRunner.cs:171`、`HarnessBattle.cs:204-259`

---

## 5. `summary.json` 字段

### 5.1 字段表（按写盘顺序）

【已核实】`BattleRunner.cs:145-202`

| 字段 | 类型 | 来源/含义 |
|---|---|---|
| `schemaVersion` | int | 固定 1 |
| `config` | string | `cfg.Name` |
| `seed` | int | 实际使用的 `cfg.Seed`（含 `--seed` 覆盖） |
| `waveSeed` | int | `cfg.WaveSeed` |
| `fps` | int | `cfg.Fps` |
| `dataTables.dir` | string | 实际加载的绝对目录（解析 `current.json` 后） |
| `dataTables.version` | string/null | manifest/`.battlelab-dt.json` 的 `version` |
| `dataTables.sha256` | string/null | 聚合 sha256（94 张表） |
| `dataTables.fileCount` | int | manifest `fileCount`（缺 manifest 时为 0） |
| `dataTables.mirror` | bool | 是否任务镜像 |
| `completed` | bool | `PlayState == End` 才为 true |
| `exitReason` | string | `End` / `MaxTicksExceeded` / `MaxFramesExceeded` / `BlockDeadlock` / `StartBattleException` / `Unknown` |
| `timedOut` | bool | 超时标志 |
| `frames` | int | 结束时 `battle.FrameIndex` |
| `logicSeconds` | double | `battle.LogicTime`，保留 3 位；本次实测= `frames/fps` |
| `realSeconds` | double | Run 循环墙钟（Stopwatch，从 StartBattle 前到结束），保留 3 位 |
| `winTeam` | int | 1=Player，2=Enemy，0=未分胜负（枚举值） |
| `playState` | string | `End`/`Play` 等 |
| `blockCount` | int | `responder.Records.Count`（所有交互块） |
| `blocks[]` | array | `{frame, processor, code, policy, key, reason}`；见 §4.4 |
| `battleWaves[]` | array | `{index, mapLevelId, waveIndex, eventId, monsterWaveIndex, startFrame, endFrame, cleared, aliveCount, hpPct, logicSeconds, endReason}` |
| `unitStats[]` | array | `{unitId, damage, heal, damageTaken, dps, hps}`；**只统计玩家单位** |
| `selectedSkillKeys[]` | string[] | `battle.GetSelectedSkillKeys()`，按 Ordinal 排序 |
| `warnings[]` | string[] | `AutoResponder.Warnings`（未知 autoRespond.mode、策略未表态等） |
| `errors[]` | string[] | `RunResult.Errors`（超时、卡死、StartBattle 异常） |

### 5.2 语义要点

- `logicSeconds` 是模拟时间；`realSeconds` 是墙钟，且**不含**进程启动、表加载与输出目录创建（这些发生在 `BattleRunner.Run` 之前）。【已核实】`BattleRunner.cs:56-60,134-135`；`Program.cs:119-142`
- `battleWaves` 以 `GE_BattlePhase_FinishFight` 为准；超时/卡死的未完成战斗会在 `Finish` 时补一条 `cleared=false`、`endReason=exitReason` 的记录。【已核实】`BattleRunner.cs:354-382`
- manual 模式的 `monsterWaveIndex` 恒 -1（实测）；stage 模式为 0..N-1。
- `unitStats` 只统计 Player 阵营；以 `PlayerTeamUnits` 初始化，事件累计按 Source/Target 的 Player 阵营 id 追加；`dps/hps = 总量 / logicSeconds`（代码注释称召唤物/子弹不计入，未逐类核对）。【已核实】`BattleRunner.cs:208-315`
- `warnings` 只收 AutoResponder 的告警；装备忽略等告警走 stderr，不在 summary。【已核实】`BattleBuilder.cs:214-217`、`BattleRunner.cs:197`
- `errors` 非空不一定代表 `completed=false`；但超时/卡死会同时置 `timedOut/exitReason`。【已核实】

### 5.3 确定性对拍方法（README §5）

【已核实】`README.md:135-141`

```powershell
$a = Get-Content .\out\BattleLab\run_a\summary.json -Raw
$b = Get-Content .\out\BattleLab\run_b\summary.json -Raw
($a -replace '"realSeconds":\s*[0-9.]+','"realSeconds": X') -eq
  ($b -replace '"realSeconds":\s*[0-9.]+','"realSeconds": X')
```

实测结果：

| 用例 | 双跑 | summary 差异 |
|---|---|---|
| `battlejd_player_small`（1v1，987 帧） | 0.625 s / 0.504 s 墙钟，`realSeconds` 0.061/0.05 | **除 realSeconds 外完全一致** |
| stage 9912（7 场战斗，9480 帧，47 blocks） | 0.93 s / 0.87 s 墙钟，`realSeconds` 0.41 | **除 realSeconds 外完全一致** |

前提/注意：

- `waveSeed` 非 0 才与 Unity 对拍口径一致；0 时 Harness 用 `(seed,1)` 回退并告警，Unity 需把 waveSeed 设为 1。【已核实】`Program.cs:159-168`、`README.md:151`
- Harness 在 `finally` 里 `P10WaveSeedProvider.Reset()` 并清空 `FsBattleLog.Sink`；同一进程只跑一局，所以没有跨局污染问题（但也因此没有 reset/step）。【已核实】`Program.cs:233-239`
- 数据表版本变化会改变结果；`summary.dataTables.sha256` 用于回溯，但 Harness 不校验该 hash 是否与当前 bytes 一致（详见 §6.5）。
- 控制台/战斗日志里的 `[PolicyDecision] ... selected=[...]` 来自 `HashSet` 枚举，跨进程顺序未保证；`summary.selectedSkillKeys` 已排序，不受影响。【未核实-跨进程顺序；代码依据 `FsSelectionContextBuilder.cs:185-195`、`BattleRunner.cs:196`】

---

## 6. 数据表版本治理

### 6.1 本地库与 CLI

【已核实】`Tools/BattleLab/datatable.py`（入口）、`Tools/BattleLab/tools/datatable.py`（实现）

| 命令 | 作用 | 证据 |
|---|---|---|
| `python Tools/BattleLab/datatable.py sync [--force] [--verbose]` | 把项目 `Assets/GameRes/DataTables/*.bytes` 同步为不可变版本目录 `out/BattleLab/DataTables/v/<时间>_<sha8>`；内容没变则复用 | `tools/datatable.py:327-428` |
| `... status [--json]` | 当前版本/目录/表数/sha256/源是否已变/`staleXlsx`/保留版本 | `:547-573` |
| `... path` | 打印本任务应使用的版本目录（会先 sync） | `:452-463,632-635` |
| `... mirror --dest <dir> [--force]` | 把当前版本复制到任务目录，写 `.battlelab-dt.json` 标记；任务可改镜像 | `:467-506` |
| `... gc [--keep 3]` | 保留当前 + 最近 keep-1 个旧版本 | `:270-285` |
| `... verify` | 逐文件 sha256 与 manifest 对比 | `:525-544` |

环境变量：`P10_BATTLE_DT_STORE`（库根）、`P10_BATTLE_DT_SYNC=0`（跳过自动 sync）、`P10_BATTLE_DT_MIRROR`（强制任务镜像）。【已核实】`tools/datatable.py:40-45,58-60`

### 6.2 本地库布局与 manifest/sha256

【已核实】`tools/datatable.py:91-98,383-412`；实测 `out/BattleLab/DataTables/`

```
out/BattleLab/DataTables/
  current.json                  # {schema,version,dir,sha256,fileCount,totalBytes,source,sourceSignature,syncedAt,checkedAt,staleXlsx}
  v/<version>/manifest.json     # {schema,kind,version,source,syncedAt,fileCount,totalBytes,sha256,sourceSignature,staleXlsx,files{name:{size,mtime,sha256}}}
  v/<version>/*.bytes
  .sync.lock                    # 跨进程互斥，300s 视为 stale
```

- 聚合 sha256 = 对 `文件名|单文件sha256\n` 按文件名排序拼接后再 sha256。【已核实】`:129-146`
- sync 会等源目录“安静”1 秒，复制后校验大小一致，失败重试 3 次；正在导表时抛 `DataTableBusy`。【已核实】`:289-301,344-428`
- `staleXlsx`：比较外部 xlsx 与 bytes mtime，提示“改了表没重导”。【已核实】`:303-324`

### 6.3 Harness 的硬拦截与 summary 记录

【已核实】`Program.cs:95-117,252-281`

- 解析优先级：`--datatable-dir` > `P10_BATTLE_DATATABLE_DIR` > `dataTableDir` > `out/BattleLab/DataTables`。
- 若目标是本地库根（含 `current.json`），跟随 `dir` 到具体版本目录。
- 若目录等于或位于 `<repoRoot>/Assets/GameRes/DataTables` 之下 → 打印“禁止直接使用项目 bytes”、提示先 sync，exit 2。
- 目录不存在 → exit 2，并提示先 sync。
- 读取 `manifest.json`（版本目录）或 `.battlelab-dt.json`（镜像）填充 `summary.dataTables`；没有 manifest 只告警，仍继续跑。
- **不检查**数据表目录是否在 `out/BattleLab` 下；任意其他目录（如 `%TEMP%` 镜像）都允许。【已核实】`Program.cs:96-109`

### 6.4 改表 → skillval → regen → sync 链路

【已核实】`README.md:37-39,190-193`、`Tools/BattleLab/tools/README.md:10-11,177-187`、`skillval/regen.py:1-19`

```
xlsx（外部表） 
  → skillval set/patch（默认 dry-run；--apply 写 xlsx，备份到 out/BattleLab/backup）
  → skillval ... --regen（经 Unity MCP http://127.0.0.1:8080/mcp 执行菜单 Tools/DataTables Generator Excel）
  → 项目 Assets/GameRes/DataTables/*.bytes（Unity 导表写入）
  → 下次 batch 任务 datatable.current()/sync 把 bytes 复制成本地库新版本
  → Harness 只读本地库版本目录
```

- Harness 本身**不会自动 sync**；只有 batch 脚本在启动时 `datatable.current()` 自动 sync。【已核实】`Tools/BattleLab/batch/class/common.py:74`、`batch/hero/common.py:37`、`batch/level/common.py:46-51`
- `skillval --regen` 需要 Unity 已打开且非 Play；没有 Unity 时只改 xlsx，bytes 仍旧。【已核实】`tools/README.md:177-186`

### 6.5 现状与坑（本次实测）

| 项 | 现状 | 证据 |
|---|---|---|
| 当前本地库版本 | `20261110_183352_7f36b98d`，94 张表，sha256 `7f36b98d…` | 【已核实·实测】`datatable.py status --json` |
| 项目表是否已变 | `sourceChanged=true`；项目 95 个 `.bytes`，库里 94 个；差 `Research.bytes`（库同步于 2026-11-10，项目最新 mtime 2026-11-15） | 【已核实·实测】Compare-Object |
| 直接跑 Harness | 使用**旧的 94 张表**，不会自动同步 | 【已核实】`Program.cs:95-117` |
| 旧配置里的绝对版本目录 | 可能已被 `gc --keep 3` 删除；实测 `s770009/config.json` 指向 `v/20261110_002920_0afbd9e9`，已不存在 → exit 2；用 `--datatable-dir out/BattleLab/DataTables` 才能跑 | 【已核实·实测】 |
| Harness 校验表 hash | **不校验**；只把 manifest 的 sha256 写进 summary | 【已核实】`Program.cs:337-361` |
| `datatable.py verify` | 真正逐文件校验，但 Harness 不会自动调用 | 【已核实】`tools/datatable.py:525-544` |
| G5 数据表 lock | `Tools/BattleLab/datatable.lock.json` 不存在 → check-gates G5 只 WARN；P2 前未启用 | 【已核实】`check-gates.ps1:118-136`；`Test-Path` = False |
| G6 来源门禁 | 扫描 `batch/tools/*.py`，禁止出现项目 bytes 路径（skillval/datatable 例外） | 【已核实】`check-gates.ps1:138-173` |

---

## 7. 吞吐与成本

### 7.1 本次实测（同一台机器，现有 Release 产物）

【已核实·实测】

| 用例 | 墙钟（整个 `dotnet` 进程） | `summary.realSeconds` | 帧数/块数 | 说明 |
|---|---:|---:|---|---|
| `--validate-only`（small 配置） | **0.22 s** | — | — | 不含表加载、不建 out 目录 |
| `--print-tables` | **0.29 s** | — | 94 张 / 86,701 行 | 含进程启动 + 全表加载 |
| 1v1 manual（987 帧 @30fps） | **0.50–0.63 s** | 0.050–0.061 | 1 block | 两次双跑 |
| 6v6 manual duel smoke（`blue7_smoke`，155 帧 @15fps） | **0.59 s** | 0.079 | 1 block | 6 玩家 + 6 英雄敌队 |
| stage 9912（7 场 Fight，9480 帧 @30fps） | **0.87–0.93 s** | 0.41 | 47 blocks | 两次双跑 |
| 超时配置（1351 帧 @15fps，`MaxFramesExceeded`） | **0.55 s** | 0.11 | 1 block | exit 1 |

由此可拆出粗略量级（【推断】，不是独立计时）：

- `dotnet` 进程启动 + 配置解析：约 0.1–0.2 s（validate-only 0.22 s 的上限）；
- 94 张表加载 + 初始化：约 0.1–0.2 s（`--print-tables` 0.29 s 减去启动）；
- 战斗逻辑本体：轻量局 **50–80 ms**，完整 9912 关 **约 410 ms**；
- 因此“0.5–1.0 s/局”在当前表量/关卡量级下成立；`summary.realSeconds` 只覆盖战斗本体，不能直接当端到端吞吐。

### 7.2 文档声称 vs 实测

| 来源 | 声称 | 本次核对 |
|---|---|---|
| `Docs/Proposal/2026-11-08_RL_BattleLab_Proposal.md:29,90` | 单局 **0.5–1.0 s**（含进程启动 + 92 张表；0.515 s 实测口径） | 【已核实·实测】9912 = 0.87–0.93 s；small = 0.50–0.63 s。表数已变为 **94**，不是 92 |
| 同上 / Proposal:90 | 纯逻辑 **10–60 ms** | **部分不符**：轻量局 50–80 ms 接近上限；9912 关 410 ms。该数字来自“1121 逻辑帧、6 木桩”的旧口径，Proposal 自己标注为“estimated，待 G1 复核”【未核实】 |
| Proposal:87 | 92 张表 / 58,830 行 | 实测 **94 张 / 86,701 行**（表已增长）【已核实·实测】 |
| `Docs/specs/2026-11-05_交互自动化_RL框架调研与架构建议.md:93-94` | 0.515 s/场（1320 场 680.78 s），纯逻辑 10–60 ms 为估算 | 与旧记录一致；本次未复跑 1320 场。【未核实】 |
| Proposal:94-97 | “harness 目前只支持 manual enemy 波”“AutoResponder 只能返回固定 code”“obsVersion/Gymnasium 未实现” | **前两条已过时**：stage 模式与策略注入已落地；obs/reward/stdio 仍未落地。【已核实-代码】 |

### 7.3 批量能力与进程模型

【已核实】`Tools/BattleLab/batch/**`、`Program.cs`

| 问题 | 现状 | 证据 |
|---|---|---|
| 有没有常驻进程/批量 API？ | **没有**；仓库里也没有名为 `BatchRunner` 的类型/脚本。每个 episode 都 `subprocess.run(["dotnet", dll, "--config", ..., "--out", ...])`，一个进程一局 | `batch/class/common.py:405-419`；`batch/level/common.py:333-359`；`batch/batch_all.py:405-423` |
| 有没有并行池？ | **没有**。脚本都是 `for` 顺序循环；没有 `multiprocessing`/`ThreadPool`/`ProcessPool`/`concurrent.futures` | 全 `Tools/BattleLab` grep 无命中 |
| 最接近“批量器”的东西 | `batch/level/run_level_tune.py`：多轮 seed 扫描 + 通过率统计 + 自动调 `waveCoefOverrides`；内部仍逐局起进程 | `run_level_tune.py:231-263` |
| 每局超时 | 默认 180 s（`run_one`），可用参数改 | `batch/level/common.py:333-343` |
| 能否复用 JIT/表加载？ | **不能**。没有 `--serve-stdio`/stdin 循环/reset；`Main` 只处理一个 config 后退出 | `Program.cs:13-240`；全 Harness grep 无 `stdin/ReadLine/serve` |
| 进程级静态 | `P10WaveSeedProvider.Custom`、`BattleEventUtility` 静态缓存、`FsBattleLog.Sink`、`FsBattleUnity.Instance`、`Cfg.Ins` 都是进程级 | `P10WaveSeedProvider.cs:46-49`；`BattleEventUtility.cs:12,25,408`；`FsBattleLog.cs:22-27`；`Program.cs:92-93`；`FsBattleUnity.cs:29` |
| 因此并行方式 | 只能**多进程**；同进程多局需要每局重建 battle 并确认 AllBegin 清缓存，当前 Harness 没有暴露该循环 | 代码结构 + `Docs/specs/2026-11-05_交互自动化_RL框架调研与架构建议.md:349,610-612`【文档明确写“一进程一局”】 |

> “每局一个进程”是当前**唯一**公开运行方式（除 `--validate-only/--print-tables` 这类非战斗模式）。【已核实】

---

## 8. 策略层代码（`Assets/Scripts/FrameSyncBattle/Core/Logic/Policy/`）

### 8.1 类型与公开成员

【已核实】

| 文件 | 公开成员/职责 |
|---|---|
| `ISelectionPolicy.cs` | `string Name`；`bool TryChoose(in FsSelectionContext ctx, out int returnCode, out string reason)`。契约：不感知 UI/时间/战斗随机流；返回 false = 不表态；实现不得抛异常（Core 不包 try/catch） |
| `FsSelectionContext.cs` | 决策输入快照：`Kind`、`ProcessorName`、`BlockKey`、`RoundIndex`、`TotalCount`、`EventId`、`MapLevelId`、`WaveIndex`、`UsedRarity`、`Options`、`AliveHpPct`、`AliveCount`、`SelectedSkillKeys`、`Frame`；计算属性 `OptionCount`、`SelectableCount`、`HasNoChoice`；方法 `GetOption(int)` |
| `FsSelectionContextBuilder.cs` | `FromCandidates(...)`（变长候选）、`FromBinary(...)`（左右二选一，`Binary=true`）、`FromOptions(...)`（已有 option 列表）、`FillBattleState(...)`（读存活/血量/已选卡/波次/帧）、`ComposeKey(eventId,layer,key,charId)` |
| `FsSelectionOption.cs` | `Slot`、`Key`、`CharacterId`、`Layer`、`SkillLogicType`、`Rarity`、`LuckLevel`、`Ticket`、`Weight`、`Selectable`、`Binary`；构造 `(slot,key,charId,rarity)`；`HasKey`、`ToString` |
| `FsSelectionKind.cs` | `AllBegin=0`、`Confirm=1`、`Select=2`、`EnumChoice=3` |
| `FsSelectionCodec.cs` | `PayloadBase=100`、`Encode`、`Decode`、`IsValidResponse`、`ClampSlot`、`EncodeClamped` |
| `FsPolicyDecisionRecord.cs` | 决策 DTO（字段见 §4.1）；`ComputeCandidateHash`、`Mix`、`ToNdjson`、`ToString` |
| `Policies/FsFixedPolicy.cs` | `Name="fixed"`；构造 `slot=1`；越界夹取、就近可选；是其他策略“不表态”时的宿主兜底 |
| `Policies/FsRarityFirstPolicy.cs` | `Name="rarityFirst"`；rarity 降序 → Key Ordinal → slot 升序 |
| `Policies/FsHeroFirstPolicy.cs` | `Name="heroFirst"`；CharacterId 命中目标集合优先；无命中回退 rarityFirst |
| `Policies/FsSeededRandomPolicy.cs` | `Name="random"`；`TryChoose` 只在可选里均匀；`DeriveSeed` 用 FNV 链；不消耗 `battle.RandomGen` |

策略名与配置名的映射见 §3.3。

### 8.2 观测里有哪些字段

【已核实】`FsSelectionContext.cs`、`FsSelectionContextBuilder.cs:154-196`

| 类别 | 字段 | 来源 |
|---|---|---|
| 决策元信息 | `Kind`、`ProcessorName`、`BlockKey`、`EventId`、`RoundIndex`、`TotalCount`、`Frame` | 宿主/上下文构建器；`Frame` 明确“不属于观测特征”（`:55`） |
| 关卡/波次 | `WaveIndex`、`MapLevelId` | `battle.CurrentWaveData` |
| 队伍状态 | `AliveCount`、`AliveHpPct`（存活单位 HpCurrent 和/HpMax 和） | `EntityService.CollectAlivePlayerUnits` |
| 已选卡 | `SelectedSkillKeys` | `battle.GetSelectedSkillKeys()` 的拷贝（默认空数组） |
| 候选 | `Options[]`：`Slot`、`Key`、`CharacterId`、`Layer`、`SkillLogicType`、`Rarity`、`LuckLevel`、`Ticket`、`Weight`、`Selectable`、`Binary` | 页面/宿主传入 + `BattleSkillSelectionData` |
| 本次稀有度 | `UsedRarity` | GE 的 UsedRarity（不自行重算） |
| 派生 | `OptionCount`、`SelectableCount`、`HasNoChoice` | 计算属性 |

### 8.3 明确不采集的字段

【已核实】`FsSelectionContext.cs:6-12`、`FsSelectionContextBuilder.cs:5-13`

| 不采集项 | 原因 |
|---|---|
| Mining 预生成成功序列 | 未来信息，防观测泄漏 |
| Scout 成功队列 | 同上 |
| 随机种子 / RNG 状态 | 防策略利用随机流；`seededRandom` 自己用配置/上下文派生种子 |
| 敌方单位血量/阵容/位置 | 当前上下文没有 enemy 状态字段 |
| 后续波次/关卡事件列表 | 没有“未来波次”字段 |
| 玩家逐单位 HP/MP/技能 CD | 只有聚合 `AliveCount/AliveHpPct` 与已选卡 key |
| 金币/奖券总数（非候选级） | 只有 option 级 `Ticket` |
| 编辑器调试字段 | 文档明确排除 |

> 结论：当前“观测”是**变长 C# 对象 + JSON 行**，不是定长向量；没有 obs schema、没有 action mask 的独立输出（`Selectable` 只在 options 里）。【已核实-代码】

### 8.4 Harness 构建上下文的细节

【已核实】`HarnessBattle.cs:361-405`

- 候选来源：`BattleEventUtility.TryGetEventResultFromCache(0, 0, out items)` —— 固定用 `(mapLevelId=0, eventId=0)` 这个全局缓存键，而不是当前事件的 map/eventId。
- 对每个 item：`as BattleSkillSelectionItem` 成功才取 `SkillSelectionKey/characterId`；失败时用 `item.ToString()` 当 key、characterId=null、rarity/layer/logicType=0。
- `rarity/layer/logicType` 来自 `battle.DataService.GetSkillSelectionData(item)`；`usedRarity` 来自 `BattleEventUtility.GetUpgradeSelectionCache().Rarity`。
- `eventId` 来自 `battle.CurrentWaveData as WaveData_P10BattleEvent`；升级链为 0。
- 只有 `items.Count>0` 才返回 true；否则走 fallback。
- 候选 key 由 `ComposeKey` 组合为 `eventId:layer:candidateKey[:charId]`，重复 key 追加 `#occ`。

> 这意味着：Harness 的候选依赖 Core 在 `BeforePopGameBlock` 写入的全局缓存；它没有显式传当前 `mapLevelId/eventId` 去取缓存。多事件并发/嵌套时是否总能取到正确候选，取决于 Core 的缓存写入顺序。【已核实-代码；边界未实测】

---

## 9. PVP / 对决模式在 Harness 的支持度

### 9.1 `IsDuelMode` / `DuelModeHpScale`

| 项 | 现状 | 证据 |
|---|---|---|
| 配置能否传 `IsDuelMode` | **能**。`BattleJsonConfig.IsDuelMode` → `FsBattleStartData.IsDuelMode`（manual/stage 都写） | `BattleJsonConfig.cs:48`；`BattleBuilder.cs:23,66` |
| 有没有 `DuelModeHpScale` 配置项 | **没有**。Harness/CLI/config 都没有；它来自 `P10BattleSetting` 表（KeyName `DuelModeHpScale`） | `P10BattleSetting.cs:245-258,1699-1700`；全 Harness grep 无 |
| 实际缩放入口 | `FsBattleLogic.IsDuelMode` → `DuelHpScale`；单位初始化时 `GetInitData(..., DuelHpScale)`，`HpMax × scale`，生命挂钩伤害/治疗/护甲 ÷ scale（另有 `DuelModeHealArmorGainScale`） | `FsBattleLogic.cs:940-976,1184`；`FsBattleStartData.cs:95-118`；`P10BattleSetting.cs:245-269` |
| 默认值 | 字段默认 **6.0**，但注释/Unity Tooltip 写“默认 5.0”；以表值为准，表里没有行时用 6.0。**实际生效值未核实**（取决于当前 `P10BattleSetting` 表行） | `P10BattleSetting.cs:247,258`（注释与代码不一致） |
| 想改缩放 | 只能改表（或任务镜像表）后 sync；Harness config 无覆盖字段 | 【已核实-代码】 |

补充：Unity 生产侧的入口是 `P10BattleController.IsDuelMode`（Inspector 开关）→ `lobbyData.Parse2FsBattleData(P10DataService, IsDuelMode)` → `FsBattleStartData.IsDuelMode`；Harness 不经过 lobby，直接把 config 的 `isDuelMode` 写进同一个字段。EditorJD 同理（`StartBuiltBattle` 里 `startData.IsDuelMode = IsDuelMode`）。【已核实】`P10BattleController.cs:30-34,149`；`P10Ext.BattleData.cs:428`；`P10BattleControllerEditorJD.cs:1076`；`BattleBuilder.cs:23,66`

### 9.2 manual 模式能否配 6v6 英雄 vs 英雄

**可以配出来，且本次实测跑通；但它不是生产 PvP/Arena 语义。**

- 结构上：`playerUnits` 可放 6 个（Front1-3 + Mid1-3），每个 enemy wave 的 `units` 也可放 6 个英雄 Id；位置枚举支持到 3×3（`posIndex` 1–3）。【已核实】`BattleJsonConfig.cs:204-254`、`DataCfgBattle.cs:1146-1157`
- 实测配置：`out/BattleLab/configs/blue7_smoke.json`（6 玩家 + 6 敌方英雄 Id，`isDuelMode=true`，`bigMapId=2003001`，`stageId=1101`）→ exit 0，155 帧，`winTeam=1`，日志出现 `InitializeGroups 完成：常驻对决组 12 个（2队 × Front/Mid × 3列）`，BattleType 日志为 `ChallengeBattle`。【已核实·实测】
- 敌方单位走 `FsMonsterStartUnitData` → `P10Ext.ParseMonsterProperty(MonsterId, Level, Star)`，即**读 Hero 表但无装备、无玩家拥有标记**；这与生产 Arena 的防守方路径相同（`P10Ext.BattleData.cs:403`）。【已核实】
- manual 每波 `AddEnemyWave(..., MapLevelBattleType.NormalBattle, ...)` 硬编码 NormalBattle；只有 `bigMapId>0` 时 `BigMapData.BattleType` 才取 BigMapLevel 表值（本次 2003001 → ChallengeBattle）。`stageId` 在 manual 被 `SetupBigMap` 忽略。【已核实】`BattleBuilder.cs:38,43`；`FsBattleStartData.cs:359-363`
- **关键语义差**：英雄原生技能（`HeroStarSkill`）只在 `ArenaBattle/TowerBattle/TalentTowerBattle` 生效；普通/挑战关的双方单位都走 `P10Unit`/`InitSkills` 初始化。因此 manual 6v6 即使双方都是英雄 Id，也不会自动获得“按星级解锁的原生技能组”。【已核实】`FsUnitLogic.cs:249-258`
- 真 PvP 的 Arena 路径只存在于 Core 的 `P10Ext.Parse2FsBattleData`：它需要 `sceneData`（大厅/防守阵容）并直接 `new BigMapData(0,0,ArenaBattle)`、按 `SlotId 1..6` 建 6v6；Harness 没有任何 lobby/sceneData 输入。【已核实】`P10Ext.BattleData.cs:386-407`
- Arena/Radar 没有 BigMapLevel/MapLevel 行，因此不可能通过 `stageId` 进入；文档明确“没有 BigMapLevel/MapLevel 行，单场 6v6”。【已核实】`Docs/specs/2026-11-06_关卡类型盘点与节奏分析.md:19-20`
- Harness 也没有 Arena 倒计时/超时判负逻辑（Unity 在 `P10BattleController.Update` 处理），只有 `maxFrames` 超时。【已核实】`P10BattleController.cs:186-198`；`BattleRunner.cs:88-94`
- 未核实路线：manual 把 `bigMapId` 指到一个 `TowerBattle/TalentTowerBattle` 的 BigMapLevel 行，理论上可让 `BattleType` 变成 Tower 并启用原生星级技能；需要真实 BigMapLevel Id 且未测试。【未核实】

### 9.3 stage 模式只适用 PvE 关卡

- `BuildFromStage` 只读 `MapLevel/BigMapLevel/P10BattleEvent`，这条链是 PvE 关卡链；Arena/Radar 不在表里。【已核实】`P10StageWaveBuilder.cs:57-119`
- 若 stage 属于 `RetiredCrisisBattle` → 返回 null；若没有 MapLevel 行 → 返回 null → exit 3。【已核实】`P10StageWaveBuilder.cs:69-72,103-107`
- 爬塔/天赋爬塔在 Unity 走 `BuildTowerFromStage`，Harness 仍走 `BuildFromStage`，可能多插 WaitNext/事件波；这是 stage 模式对非普通 PvE 关卡的口径差。【已核实-代码；未实测】

### 9.4 结论表

| 能力 | Harness 现状 | 状态 |
|---|---|---|
| PvE stage（含事件波/三选一/掉落/战斗） | 支持，已实测 9912 | 【已核实·实测】 |
| manual 手填敌波（PvE 木桩/怪物） | 支持 | 【已核实·实测】 |
| manual 6v6 英雄 Id + `isDuelMode=true` | 可跑；`isDuelMode` 已传入（HP 缩放路径见 §9.1，未做开关 A/B）；不是 Arena 语义 | 【已核实·实测】 |
| 真 Arena/Radar PvP（大厅阵容、6v6、倒计时/结算） | **不支持**，无 lobby 输入 | 【已核实-代码】 |
| 通过 config 改 `DuelModeHpScale` | **不支持**，只能改表/镜像 | 【已核实-代码】 |
| 通过 config 强制 `ArenaBattle` | **不支持**；只能通过 `bigMapId` 间接取表值，而 Arena 无表行 | 【已核实-代码】 |

---

## 10. 当前缺口清单（对 RL）

> 只描述“当前不具备/不完整”，不写方案建议。状态栏区分实测/代码/推断。

| # | 缺口 | 证据 | 状态 |
|---|---|---|---|
| 1 | 无 Gymnasium/stdio 常驻协议：没有 `--serve-stdio`、stdin 循环、握手、action 回包 | `Program.cs:22-44,13-240`；全 Harness grep 无 `stdin/ReadLine/serve` | 【已核实】 |
| 2 | 无 `reset`/`step` 复用：一个进程只跑一个 config 一局；无 episode 生命周期 API | `Program.cs:170-226`；`BattleRunner.Run` 只调用一次 | 【已核实】 |
| 3 | 无定长观测向量/编码器：上下文是 C# 对象，决策日志是变长 JSON；无 obs schema | 无 `obs/gym` 代码；`FsSelectionContext.cs` 字符串/列表字段 | 【已核实-代码缺失】 |
| 4 | 无 reward 计算：summary 没有 reward/return，Harness 无 reward 字段或函数 | `BattleRunner.cs:145-199`；Harness grep `reward` 只命中表名 | 【已核实-代码缺失】 |
| 5 | binary 块不路由：Adventure/Pact/Scout 永远 `code=100`，策略无法左右 | `HarnessBattle.cs:445-452,190-198`；实测 Adventure fallback | 【已核实·实测】 |
| 6 | `roundIndex` 固定 0、`totalCount` 固定 1；多轮三选一的轮次信息丢失 | `HarnessBattle.cs:401-403`；实测同 eventId 两次选择 round 都是 0 | 【已核实·实测】 |
| 7 | 决策日志不是完整 transition：UI-only 块不写；无唯一 decision id；summary 无 candidateHash | §4.3/§4.4；`HarnessBattle.cs:433-438` | 【已核实】 |
| 8 | 只采玩家单位统计：无敌方 HP/阵容、无逐单位 MP/CD、无掉落/经验明细 | `BattleRunner.cs:208-315`；`unitStats` 只遍历 PlayerTeamUnits | 【已核实-代码】 |
| 9 | 进程级静态单例：`P10WaveSeedProvider.Custom`、`BattleEventUtility` 缓存、`FsBattleLog.Sink`、`FsBattleUnity.Instance`、`Cfg.Ins`；同进程多局/并行不安全 | `P10WaveSeedProvider.cs:46-49`；`BattleEventUtility.cs:12,25`；`FsBattleLog.cs:22-27`；`Program.cs:92-93` | 【已核实-代码；并行受限为推断/文档】 |
| 10 | 批量脚本无进程池：`batch/**` 顺序 `subprocess.run`，无 multiprocessing/线程池 | 全 `Tools/BattleLab` grep | 【已核实】 |
| 11 | `selectedSkillKeys` 在 summary 里排序，丢失获取顺序；上下文里的 `SelectedSkillKeys` 来自 HashSet 枚举，跨进程顺序未保证 | `BattleRunner.cs:196`；`FsSelectionContextBuilder.cs:185-195` | 【已核实-代码；跨进程顺序未实测】 |
| 12 | 配置校验浅：未知字段静默忽略；`adv/researchBoss` 声明但未消费；stage 模式仍校验 `waves` 却忽略它 | `BattleJsonConfig.cs:76-90,213-214,114-129`；`BattleBuilder.cs:54-76` | 【已核实】 |
| 13 | `--validate-only` 不检查数据表目录/manifest/layout/表内容/项目 bytes；能通过校验但运行失败 | `Program.cs:84-88` 在数据表解析之前 return | 【已核实·实测】 |
| 14 | 旧配置会 pin 已 GC 的版本目录，直接 exit 2；当前生成器仍写绝对版本路径 | 实测 `s770009/config.json`；`batch/level/common.py:325` 写 `datatable.current()` 绝对路径 | 【已核实·实测】 |
| 15 | Harness 不校验表 hash；summary.dataTables.sha256 只是 manifest 声称值，bytes 被替换/损坏不会被发现 | `Program.cs:337-361`；`datatable.py verify` 未被调用 | 【已核实-代码】 |
| 16 | `--seed` 非整数会未捕获崩溃（负退出码），不是受控错误 | 实测 `-532462766`；`Program.cs:30` | 【已核实·实测】 |
| 17 | 无 Arena/Radar PvP；无 `DuelModeHpScale` 覆盖；无法通过 stage 进入 PvP | §9 | 【已核实-代码】 |
| 18 | 无内建确定性/配对种子检查；README 只给手工 diff 命令 | `README.md:135-141` | 【已核实】 |
| 19 | 无自动表同步：直接调 Harness 不会 sync，可能用旧表；当前库已落后项目 1 张表 | 实测 `sourceChanged=true`；`Program.cs:95-117` | 【已核实·实测】 |
| 20 | `--print-tables` 的“每表行数”需要额外 `--verbose`，且会产生 out 目录/日志文件副作用 | 实测；`StandaloneTableLoader.cs:54-57`、`Program.cs:144-148` | 【已核实·实测】 |

---

## 11. 可直接用于设计的事实清单（10–20 条）

1. 【已核实】入口是 `dotnet out/BattleLab/harness/P10Battle.Harness.dll --config <cfg>`；一个进程只跑一局，没有 `--serve-stdio`/reset/step。
2. 【已核实】CLI 共 9 个业务参数（`--config/--out/--repo-root/--datatable-dir/--seed/--print-decisions/--validate-only/--print-tables/--verbose`）加 `-h/--help`，退出码 0/1/2/3，语义见 §1.4。
3. 【已核实】`--validate-only` 只做 schema 校验，在数据表/布局/项目 bytes 检查之前返回；不能当作“可跑”验证。
4. 【已核实】`waveSourceMode=stage` 走真实关卡链，能产出 WaitNext/DisplayRarity/Stat/Adventure/Pact/Scout/Loot/Fight 等全部事件波；实测 9912 关 7 场战斗、9480 帧、47 blocks。
5. 【已核实】manual 模式只支持 `waves[].type=enemy`；`eventId/eventGroupId` 字段存在但未消费；manual 的 `stageId` 也被 `SetupBigMap` 忽略。
6. 【已核实】`selectionPolicy` 支持 first/fixed/rarityFirst/heroFirst/seededRandom（大小写不敏感），实际类型与默认槽位见 §3.3；未知名字会 exit 3。
7. 【已核实】策略输出统一编码 `wireCode=100+payload`；AllBegin 回 0，Confirm 回 100；0 不是合法 payload（会被 Clamp 成 1）。
8. 【已核实】Adventure/Pact/Scout 的 binary 块当前**不经过策略**，固定 `code=100`、`policy=fallback`、`options=[]`；Core 已有 `FromBinary` 但 Harness 未调用。
9. 【已核实】WaitNext/NextWaveBtn/AllBegin 不写 decisions，只进 `summary.blocks`；confirm 类块会写 fallback 记录。
10. 【已核实】Harness 的 `roundIndex` 恒 0、`totalCount` 恒 1；`decisions.ndjson` 里没有 `totalCount`，多轮三选一只能靠 frame/顺序区分。
11. 【已核实】`decisions.ndjson` 字段：schemaVersion/frame/kind/eventId/roundIndex/blockKey/policy/chosenSlot/chosenKey/chosenCode/candidateHash/reason/options[5 字段]；**没有 optionCount**，没有 layer/logicType/ticket/weight/binary/胜负。
12. 【已核实】`candidateHash` 是“按 Key 排序后 FNV-1a 32 再取非负”；空候选为 0；可做候选集合对拍，但不含 slot 顺序。
13. 【已核实】`summary.json` 核心字段：completed/exitReason/timedOut/frames/logicSeconds/realSeconds/winTeam/playState/blockCount/blocks/battleWaves/unitStats/selectedSkillKeys/warnings/errors/dataTables；没有 reward。
14. 【已核实·实测】同 config+seed 双跑，summary 除 `realSeconds` 外逐字节一致（small 与 9912 均通过）；`realSeconds` 只覆盖战斗循环，不含进程启动/表加载。
15. 【已核实】`unitStats` 只统计玩家阵营，按 `LogicSeconds` 算 DPS/HPS；`battleWaves` 以 FinishFight 为准，超时会补 `cleared=false` 记录；manual 的 `monsterWaveIndex` 恒 -1。
16. 【已核实】数据表只读本地库 `out/BattleLab/DataTables`（或任务镜像），禁止项目 `Assets/GameRes/DataTables`；summary 记录 version/sha256/fileCount/mirror，但 Harness 不校验 hash。
17. 【已核实】`datatable.py` 提供 sync/status/path/mirror/gc/verify；版本目录不可变、保留 3 个；旧配置里写死的版本目录可能被 GC 后失效。
18. 【已核实·实测】吞吐：9912 关约 0.87–0.93 s 墙钟（逻辑 0.41 s），1v1 约 0.50–0.63 s（逻辑 0.05–0.06 s）；`--print-tables` 0.29 s/94 表/86,701 行。文档“0.5–1.0 s/局”成立；“纯逻辑 10–60 ms”只适用于轻量局。
19. 【已核实】批量脚本全部是“每局一个 `dotnet` 进程”的顺序循环，没有常驻/进程池；并行只能外部起多进程。
20. 【已核实】`isDuelMode` 可由 config 传入且 manual 6v6 英雄对英雄可跑，但真 Arena/Radar 路径不可达；`DuelModeHpScale` 只能改表，默认 6.0（注释写 5.0）。

---

## 附录 A：本次实测命令与结果

> 所有输出目录均在 `out/BattleLab/_rlinv/`（临时）；未改任何项目文件。

| 命令（仓库根） | 结果 |
|---|---|
| `dotnet out/BattleLab/harness/P10Battle.Harness.dll --config out/BattleLab/configs/battlejd_player_small.json --validate-only` | exit 0，0.22 s |
| `... --print-tables` | exit 0，0.29 s，94 张 / 86,701 行；在 `out/BattleLab/out/` 建目录+日志 |
| `... --config ...battlejd_player_small.json --out out/BattleLab/_rlinv/run_small_1` | exit 0，0.625 s；frames=987；winTeam=2；realSeconds=0.061 |
| 同上 `run_small_2` | exit 0，0.504 s；summary 除 realSeconds 外一致 |
| `... --config out/BattleLab/batch/level/_table_check10/s770009/config.json --out out/BattleLab/_rlinv/run_stage_1 --print-decisions --datatable-dir out/BattleLab/DataTables` | 原配置的版本目录已被 GC → 不加 `--datatable-dir` 时 exit 2；加后 exit 0，0.93 s；frames=9480；blocks=47；decisions=16 |
| 同上 `run_stage_2`（无 --print-decisions） | exit 0，0.87 s；summary 除 realSeconds 外一致 |
| `... --config out/BattleLab/configs/blue7_smoke.json --out out/BattleLab/_rlinv/run_duel_6v6` | exit 0，0.59 s；6v6 + isDuelMode；155 帧；winTeam=1；日志 `ChallengeBattle`、12 个对决组 |
| `... --config out/BattleLab/batch/class/blue/barrier/configs/barrier_base.json --out out/BattleLab/_rlinv/run_timeout --datatable-dir out/BattleLab/DataTables` | exit 1；state=Play；frames=1351；`MaxFramesExceeded` |
| `... --datatable-dir Assets/GameRes/DataTables`（不带 validate-only） | exit 2；“禁止直接使用项目 bytes” |
| `... --bogus` / `... --config nope.json` | 均 exit 2 |
| `... --seed abc` | 未捕获 `FormatException`，exit `-532462766` |
| `python Tools/BattleLab/datatable.py status --json` | version `20261110_183352_7f36b98d`；94 表；`sourceChanged=true`；保留 3 版 |
| `Compare-Object` 项目/库表名 | 项目 95，库 94，差 `Research.bytes` |

## 附录 B：未核实项（明确标注）

1. Pact/Scout 的 fallback 行为未在本局出现；按代码路由推断与 Adventure 一致（§3.5）。
2. 爬塔/天赋爬塔 stage 用 `BuildFromStage` 与 Unity `BuildTowerFromStage` 的实际差异未跑测（§3.1）。
3. 通过 `bigMapId` 指到 Tower BigMapLevel 以启用原生星级技能，未测试（§9.2）。
4. `System.Random` 在 Unity Mono 与 .NET 10 下对同一 seed 的序列是否一致，未跨运行时验证；`seededRandom` 的跨宿主可复现性未核实（§8.1）。
5. 控制台/战斗日志里 `selected=[...]` 的跨进程顺序未实测；summary 已排序，不受影响（§5.3）。
6. Proposal 的“1320 场 0.515 s/场”未复跑；本次只测了单局/双跑（§7.2）。
7. Harness 候选缓存固定用 `(0,0)` 在多事件嵌套时是否始终正确，未构造边界用例（§8.4）。
