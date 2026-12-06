# 01 · BattleLab 接口现状与 RL 就绪度（实测核查）

> 版本：v1（2026-11-15）｜作者：Lead（只读核查）｜约束：**未修改任何项目代码/表格**
> 核查方式：读代码 + 跑现成 Harness（`out/BattleLab/harness/P10Battle.Harness.dll`）+ 读既有产物。
> 结论先行：**“能跑真关 + 能注入策略 + 能落决策”已经具备；“能当 RL 环境用”还差环境层。**

---

## 0. TL;DR

1. **入口**：`dotnet out/BattleLab/harness/P10Battle.Harness.dll --config <json> --out <dir> [--print-decisions]`；退出码 0=完成、1=未完成（超时/死锁）、2=参数/配置错、3=致命异常（通常不写 summary）。
2. **两种波次来源**：`waveSourceMode=manual`（手填敌波，只支持 `enemy`）与 `waveSourceMode=stage`（按 `stageId` 反查 `BigMapLevel→MapLevel→P10BattleEvent`，**含 Stat/Loot/Adventure/Fight 全部事件波**）。三选一必须用 stage 模式。
3. **策略注入**：配置 `selectionPolicy: {name, fixedCode, heroIds, seed}`；支持 `first / fixed / rarityFirst / heroFirst / seededRandom`，由 `HarnessBattle.AutoResponder` 转成 Core 的 `ISelectionPolicy`。未配置时保持历史 `firstOption` 行为。
4. **只路由“像 Select 的块”**：`LooksLikeSelectBlock` 匹配名字含 `Stat / Upgrade / SkillSelection / SelectUpgrade` 的 processor/blockKey；因此 Stat 三选一、技能解锁、升级类型、ExpUpgrade 会走策略；**Adventure / Pact / Scout 的 binary 块不交给策略**，固定回 `code=100`（左/确认）。
5. **决策日志**：`decisions.ndjson` 每行一个非 UI 块；**包含 binary/confirm 的 fallback 行**。真决策要过滤 `options.length > 0`；Stage 9901 实测 10 行中只有 5 行是真决策（4 Stat + 1 ExpUpgrade）。
6. **动作编码**：`Select: code = 100 + slot`；`EnumChoice: 100 + enum`；`Confirm: 100`；`AllBegin: 0`。动作身份应绑定 `FsSelectionOption.Key` + `candidateHash`，slot 只是本次位置。
7. **观测原料已在 Core**：`FsSelectionContext` 提供候选 key/charId/layer/logicType/rarity/luck/ticket/weight/selectable/binary、队伍存活/HP%、已选卡、waveIndex/eventId/usedRarity。**但没有定长编码、没有 obsVersion、没有白名单 getter 层**。
8. **没有 stdio/Gym 通道**：`--serve-stdio`、`PolicyStdioServer`、`rl/env.py` 只存在于文档；当前每次跑测是一个进程（启动 + 加载 94 张表）。
9. **确定性可对拍**：同 config + 同 seed 的 `summary.json` 除 `realSeconds` 外应一致（README §5 的替换法）。表版本记录在 `summary.dataTables`（version/sha256/fileCount）。
10. **PVP 的“战斗层”已经能跑**：manual 模式下的敌方单位虽然走 `FsMonsterStartUnitData`，但 `MonsterId` 可以直接填英雄 Id，`P10BattleUnit`/Hero 表会解析出英雄属性；仓库已有 6v6 配置（`out/BattleLab/configs/all12_rarity.json`、`battlejd_player.json`、`blue7_smoke.json`），本次实测 `all12_rarity.json` 跑通（winTeam=1、0.09 s、1 个 block）。**不能代理的是元玩法**：`BattleType` 不可配（只能 Normal/Challenge）、没有对手池/刷新/排名/结算；且 `isDuelMode=true` 是“对决数值”（代码实际 ×6，文档写 ×5），正式竞技场并不开 Duel。

---

## 1. 构建与运行

### 1.1 构建

```powershell
powershell -NoProfile -File Tools/BattleLab/build.ps1
```

- 三阶段：`P10Framework`（GameFramework + Shim）→ `P10Battle.Core`（Core + 数据）→ `P10Battle.Harness`（控制台）。
- 工程文件由 `Tools/BattleLab/gen-project.ps1` 维护；源码增删后先跑它，再 build。
- 产物：`out/BattleLab/build/`、`out/BattleLab/lib/`、`out/BattleLab/harness/P10Battle.Harness.dll`；`Tools/BattleLab/` 不写生成物。

### 1.2 跑测

```powershell
# 配置校验
dotnet out/BattleLab/harness/P10Battle.Harness.dll `
  --config out/BattleLab/configs/battlejd_player_small.json --validate-only

# 真关 + 决策日志
dotnet out/BattleLab/harness/P10Battle.Harness.dll `
  --config out/BattleLab/_lead_probe/stage9901.json `
  --out out/BattleLab/_lead_probe/run1 --print-decisions
```

### 1.3 CLI 全量

| 参数 | 含义 | 备注 |
|---|---|---|
| `--config <path>` | 必填，JSON 配置 | 不存在/解析失败 → 2 |
| `--out <dir>` | 输出目录 | 默认 `out/BattleLab/out/<name>_<时间>` |
| `--repo-root <dir>` | 工程根 | 默认从 cwd 向上找含 `Assets`+`Docs` 的目录 |
| `--datatable-dir <dir>` | 表目录 | 优先级：CLI > 环境变量 `P10_BATTLE_DATATABLE_DIR` > 配置 `dataTableDir`；**指向项目 `Assets/GameRes/DataTables` 会直接拒绝** |
| `--seed <int>` | 覆盖配置 seed | 0 非法（CFG-004） |
| `--print-decisions` | 打印决策 + 落 `decisions.ndjson` | 等价于 `logDecisions=true` 或 `P10_BATTLE_LOG_DECISIONS=1` |
| `--validate-only` | 只校验配置 | 不加载表 |
| `--print-tables` | 加载表并打印每表行数 | |
| `--verbose` | 详细日志 | |
| `-h/--help` | 用法 | |

退出码：

| code | 含义 |
|---:|---|
| 0 | `result.Completed == true` |
| 1 | 未完成（`MaxFramesExceeded` / `BlockDeadlock` / `Unknown`） |
| 2 | 参数/配置/表目录错误 |
| 3 | 未捕获异常（`StartBattle` 之外；通常不写 summary） |

---

## 2. 配置 schema（`BattleJsonConfig.cs`）

### 2.1 顶层字段

| 字段 | 类型/默认 | 作用 | 校验 |
|---|---|---|---|
| `schemaVersion` | int，1 | 配置版本 | 非 1 → CFG-001 |
| `name` | string | 跑测名 | |
| `fps` | int，30 | 逻辑帧率 | 1–120，否则 CFG-002 |
| `seed` | int，1 | 战斗种子 | 0 非法，CFG-004 |
| `waveSeed` | int，0 | 波次种子；0 时用确定性回退 `(seed,1)` 并 warn | 与 Unity 对拍要一致 |
| `maxFrames` | int，18000 | 最大逻辑帧 | >0，CFG-003 |
| `sceneName` | string | 场景名（表现层用） | |
| `bigMapId` / `stageId` | long | 关卡 | stage 模式必须 stageId>0（CFG-016） |
| `waveSourceMode` | `manual` / `stage` | 波次来源 | 非法 → CFG-017 |
| `waveCoefOverrides[]` | `{eventId, lifeCoef, attackCoef}` | 逐波攻/血系数覆盖（只 stage） | CFG-018/019 |
| `selectionPolicy` | `{name, fixedCode, heroIds, seed}` | 策略 | 见 §3 |
| `logDecisions` | bool，false | 决策日志 | |
| `healingRes` | int | 治疗资源 | |
| `isDuelMode` | bool，false | 英雄对决数值（生命倍率、治疗/护甲×2.5）；**代码默认 ×6，文档写 ×5** | 见 §8 |
| `playerUnits[]` | 见 §2.2 | 我方单位 | 不能为空（CFG-005） |
| `waves[]` | `{type, mapId, units[], eventId, eventGroupId}` | manual 敌波 | 必须 type=enemy（CFG-010） |
| `extraInitSkills` / `extraInitSkillSelections` / `replaceDefaultSkills` | | 初始技能注入 | 全局默认 |
| `customSkillSelectionKeys` / `customClassSelectionKeys` / `initTeamSkillSelectionKeys` | string[] | 预置卡 | |
| `layoutFile` | string | 布局 JSON | 找不到时回退默认布局 |
| `dataTableDir` | string，`out/BattleLab/DataTables` | 本地表库 | 空 → CFG-013；项目 bytes 拒绝 |
| `autoRespond` | `{mode, fixedCode, delayFrames}` | 仅未配 selectionPolicy 时的旧行为 | |
| `battleLog` | `{enabled, skill, battlePhase, targetSelect, timing}` | 文件日志开关 | |

### 2.2 `playerUnits[]`

| 字段 | 含义 |
|---|---|
| `isEnabled` | 默认 true |
| `unitId` | 真实 Key（P10BattleUnit 的数字 ID，或 Hero/Monster 的 Key） |
| `posRow` / `posIndex` | `Front/Mid/Back` + 1–3（CFG-007） |
| `useTableProperty` | true=走表属性；false=覆盖属性（`initHp` 等，CFG-008） |
| `level` / `star` | 等级/星级；属性走 `Hero.Base+Extra + HeroLvUp + HeroStarUp + 装备`。注意 `0.25+0.75×Lv/MaxLevel` **只是装备主属性成长**，不是英雄等级曲线 |
| `equipSpecs` | `装备Id#强化等级|...`；仅 `useTableProperty=true` 生效（CFG-014/015） |
| `extraInitSkills` / `extraInitSkillSelections` / `replaceDefaultSkills` | 单位级注入 |

### 2.3 manual vs stage

| | manual | stage |
|---|---|---|
| 波次 | 手填 `waves[]`，只支持 enemy | `P10StageWaveBuilder.BuildFromStage(stageId)`，含事件波 |
| 三选一 | ❌ 不会出现 | ✅ Stat/Adventure/Loot/Fight |
| 用途 | 单场战斗、6v6、Duel | 真关、域 A 训练/评估 |
| 关键代码 | `BattleBuilder.BuildManual` | `BattleBuilder.BuildStage` |

> README §3 仍写“仅 enemy 波次（P5 待支持）”，但代码与 `batch/level/README.md` 已支持 stage 模式；以代码/实测为准。

---

## 3. 策略注入与决策路由

### 3.1 配置

```jsonc
"selectionPolicy": {
  "name": "seededRandom",   // first | fixed | rarityFirst | heroFirst | seededRandom
  "fixedCode": 0,           // fixed：0 基 slot
  "heroIds": [1012003],     // heroFirst：优先角色
  "seed": 7                 // seededRandom：额外种子
}
```

- 未配置：走 `AutoResponder.LegacyChoose`，保持历史 `firstOption`（恒 code=1，即 slot 1/右选项）。
- 配置后：所有路由块按 `FsSelectionCodec` 编码应答；`Kind=Select` 时 `code=100+slot`。
- 未知 name：构造时抛异常（`CreatePolicy` 内部），表现为跑测失败；配置校验不会提前报错。

### 3.2 路由判定

```csharp
LooksLikeSelectBlock(name, blockKey) =
    text.Contains("Stat") || text.Contains("Upgrade") ||
    text.Contains("SkillSelection") || text.Contains("SelectUpgrade");
```

- 命中且能构建上下文 → `policy.TryChoose(ctx)`；false/异常 → fallback slot 0。
- 未命中（Adventure/Pact/Scout/Confirm/WaitNext/DisplayRarity…）→ 固定 `code=100`，并（在 `logDecisions` 时）记一行 `policy=fallback`。
- `AllBegin` 直接回 0，不记日志。
- 上下文构建时 `roundIndex=0, totalCount=1` **硬编码**（`TryBuildSelectionContext`），多轮三选一的轮次信息丢失。

### 3.3 编码

| Kind | code | payload |
|---|---|---|
| `AllBegin` | 0 | 无（最终被夹成 1） |
| `Confirm` | 100 | 0 |
| `Select` | 100 + slot | slot |
| `EnumChoice` | 100 + enum | 枚举值 |

> 0 不是合法 payload：`GetBlockReturnValue()` 会把 stopBlock 的 0 夹成 1，所以“0 号选项”必须用 100 表达。

---

## 4. 观测原料（`FsSelectionContext` / `FsSelectionOption`）

### 4.1 上下文

| 字段 | 说明 | 是否适合进观测 |
|---|---|---|
| `Kind` | 决策种类 | 是（one-hot） |
| `ProcessorName` / `BlockKey` | 处理器/块键 | 是（类别特征） |
| `RoundIndex` / `TotalCount` | 轮次 | 是（但 harness 目前恒 0/1） |
| `EventId` | 事件 Id（升级链为 0） | 是（hash/类别） |
| `MapLevelId` / `WaveIndex` | 关卡/波次 | 是（归一化） |
| `UsedRarity` | 本次稀有度（GE 下发，不要重算） | 是 |
| `Options[]` | 候选 | 是（集合） |
| `AliveHpPct` | 队伍 HP% | 课程口径可不用；工程口径可用 |
| `AliveCount` | 存活数 | 同上 |
| `SelectedSkillKeys[]` | 已选卡 | 是（集合/计数） |
| `Frame` | 逻辑帧 | 仅日志；可做时间特征（工程口径） |

### 4.2 候选

| 字段 | 说明 | 观测用法 |
|---|---|---|
| `Slot` | 本次位置（EnumChoice 时是枚举值） | 不要作为身份；可置 0 防位置偏置 |
| `Key` | 持久身份 `eventId:layer:candidateKey[:charId]` | key embedding / hash |
| `CharacterId` | `""` 兜底 / `ALL_PLAYER` / `TEAM` / 具体 id | one-hot + 目标槽位 |
| `Layer` | 候选层 | 数值/类别 |
| `SkillLogicType` | 0 默认 / 1 基础 / 2 核心 | one-hot |
| `Rarity` | 卡面稀有度 | 数值/one-hot |
| `LuckLevel` | 幸运加级 | 数值 |
| `Ticket` | 本槽票券 | 数值 |
| `Weight` | 权重 | 数值 |
| `Selectable` | 是否可选 | mask |
| `Binary` | 是否左右二选一 | 类型特征 |

### 4.3 明确不采集（防泄漏）

- 未来波配置、敌方阵容/血量（课程口径）、随机种子、候选池全量、`#if UNITY_EDITOR` 调试字段；
- Mining 预生成成功序列、Scout 成功队列、下一轮缓存（`FsSelectionContext` 注释已声明）。

### 4.4 缺口

- 没有 `FsObservationBuilder`（白名单 getter）+ `obs_schema.json`；
- 没有定长向量/特征字典版本；
- 没有 `obsVersion` 握手；
- `round/total` 在多轮场景不可信。

### 4.5 Core 策略层类型清单（`Assets/Scripts/FrameSyncBattle/Core/Logic/Policy/`）

| 类型 | 角色 | 关键成员 |
|---|---|---|
| `ISelectionPolicy` | 策略契约 | `Name`；`TryChoose(ctx, out code, out reason)`；不得抛异常 |
| `FsSelectionContext` | 决策输入 DTO | Kind/ProcessorName/BlockKey/RoundIndex/TotalCount/EventId/MapLevelId/WaveIndex/UsedRarity/Options/AliveHpPct/AliveCount/SelectedSkillKeys/Frame |
| `FsSelectionOption` | 候选 DTO | Slot/Key/CharacterId/Layer/SkillLogicType/Rarity/LuckLevel/Ticket/Weight/Selectable/Binary |
| `FsSelectionKind` | 决策种类 | AllBegin/Confirm/Select/EnumChoice |
| `FsSelectionCodec` | 编解码 | `PayloadBase=100`；`Encode/Decode/IsValidResponse/ClampSlot` |
| `FsSelectionContextBuilder` | 上下文装配 | `FromCandidates`、`FromBinary`、`FromOptions`、`FillBattleState`、`ComposeKey` |
| `FsPolicyDecisionRecord` | 日志 DTO | `ComputeCandidateHash`（FNV-1a）、`ToNdjson` |
| `FsFixedPolicy` | 内置兜底 | 默认 slot=1（复刻历史 firstOption）；越界夹取/就近可选 |
| `FsSeededRandomPolicy` | 内置随机 | `Name="random"`；不消耗 `battle.RandomGen` |
| `FsRarityFirstPolicy` / `FsHeroFirstPolicy` | 内置弱基线 | 稀有度优先 / 指定英雄优先（无命中回退稀有度） |

---

## 5. 日志与结果

### 5.1 `decisions.ndjson`

每行一个非 UI 交互块（`FsPolicyDecisionRecord.ToNdjson`）：

| 字段 | 含义 |
|---|---|
| `schemaVersion` | 1 |
| `frame` | 逻辑帧 |
| `kind` | `AllBegin/Confirm/Select/EnumChoice` |
| `eventId` | 事件 Id（升级链 0） |
| `roundIndex` | 轮次（harness 恒 0） |
| `blockKey` | FSM 事件块键 |
| `policy` | `random/first/fixed/fallback/...` |
| `chosenSlot` | 选中的 slot（EnumChoice 为枚举值） |
| `chosenKey` | 选中候选的持久 key |
| `chosenCode` | 写回 BlockReturn 的 code |
| `candidateHash` | FNV-1a 32，按 key 排序拼接；与顺序无关 |
| `reason` | 策略理由 |
| `options[]` | `{slot,key,characterId,rarity,selectable}`（**不含 layer/logicType/luck/ticket/weight**） |

**重要**：`options[]` 只记了 5 个字段；训练需要的 layer/logicType/luck/ticket/weight 要么从 Core 重新取，要么扩展日志 schema（建议加，保持“只增不改”）。

### 5.2 `summary.json`

| 字段 | 含义 |
|---|---|
| `schemaVersion` / `config` / `seed` / `waveSeed` / `fps` | 元信息 |
| `dataTables{dir,version,sha256,fileCount,mirror}` | 表版本回溯 |
| `completed` / `exitReason` / `timedOut` | 完成状态 |
| `frames` / `logicSeconds` / `realSeconds` | 帧数/逻辑秒/墙钟秒 |
| `winTeam` | 1=Player，2=Enemy，0=未分胜负 |
| `playState` | `End` 等 |
| `blockCount` | **所有**交互块数（含 AllBegin/WaitNext/DisplayRarity），不是决策数 |
| `blocks[]` | 每个 block 的 `{frame,processor,code,policy,key,reason}` |
| `battleWaves[]` | 每个战斗波 `{index,mapLevelId,waveIndex,eventId,monsterWaveIndex,startFrame,endFrame,cleared,aliveCount,hpPct,logicSeconds,endReason}` |
| `unitStats[]` | 每个单位 `{unitId,damage,heal,damageTaken,dps,hps}` |
| `selectedSkillKeys[]` | 已选卡（排序） |
| `warnings[]` / `errors[]` | 告警/错误 |

> `blockCount=24` 但真实决策只有 5：**不要用 blockCount 当决策数**。另外 `summary.blocks` 只有 `{frame,processor,code,policy,key,reason}`，**没有 blockKey/candidateHash**；`decisions.ndjson` 有 blockKey/hash 但没有 `blockCount` 的 join id——两份日志只能靠 frame/顺序弱关联。

### 5.3 确定性对拍

```powershell
$a = Get-Content out\...\run_a\summary.json -Raw
$b = Get-Content out\...\run_b\summary.json -Raw
($a -replace '"realSeconds":\s*[0-9.]+','"realSeconds": X') -eq
($b -replace '"realSeconds":\s*[0-9.]+','"realSeconds": X')
```

`unitStats`/`battleWaves` 也应一致；`realSeconds` 是唯一允许的差异。

---

## 6. 数据表版本治理

- BattleLab 只读**本地表库** `out/BattleLab/DataTables/`（`current.json` 指向不可变版本目录），不直读项目 `Assets/GameRes/DataTables`；
- 同步：`python Tools/BattleLab/datatable.py sync`；状态：`status`；任务内镜像：`mirror --dest out/BattleLab/<task>/dt`；
- `summary.dataTables` 记录 `version/sha256/fileCount/mirror`；
- 改表链路：`skillval` 改 xlsx → `--regen` 写项目 bytes → 下次任务 `sync` 带过来；
- 环境变量：`P10_BATTLE_DT_STORE`、`P10_BATTLE_DT_SYNC=0`、`P10_BATTLE_DT_MIRROR`。
- **实测坑**：Harness 不会自动 sync，当前本地库（94 表，`20261110_183352_7f36b98d`）落后项目（95 表，差 `Research.bytes`，`sourceChanged=true`）；旧配置若写死版本目录且该版本被 GC，会直接 exit 2。跑之前先 `datatable.py sync` / `status`，或显式 `--datatable-dir out/BattleLab/DataTables`。

---

## 7. 吞吐与并发

| 口径 | 数字 | 来源 |
|---|---|---|
| 单局（含进程启动 + 94 表加载） | 0.515 s/局；1320 局/680.78 s | `out/BattleLab/report/timing_history_all.md` |
| 单局墙钟（本次实测，1v1 manual） | **0.50–0.63 s**；`summary.realSeconds` 0.05–0.06 s | 本轮只读实测（draft 01 §7.1） |
| 单局墙钟（本次实测，stage 9912，7 场 Fight） | **0.87–0.93 s**；`realSeconds` 0.41 s | 同上 |
| 6v6 duel smoke（`blue7_smoke`） | **0.59 s**；`realSeconds` 0.079 s | 同上；本次另跑 `all12_rarity.json` 0.09 s 战斗循环 |
| `--print-tables`（94 表 / 86,701 行） | **0.29 s** | 同上 |
| 单局（仅战斗循环，8 波 9901） | **0.155–0.163 s** | 本次实测 `_lead_probe/run1/summary.json`（realSeconds=0.155） |
| 逻辑时间（9901） | 55.6 s（30 fps，1668 帧） | 同上 |
| 常驻进程可行性 | 未实现 | 没有 `--serve-stdio`；Core 有进程级静态单例，不能同进程并发 |
| 推荐并行 | 进程池，`N = min(核数-2, 8~16)` | RL 框架稿 §5.1 |

> 结论：**固定成本在进程启动/表加载（约 0.4–0.5 s）**；`summary.realSeconds` 只覆盖战斗循环，不能当端到端吞吐。不做常驻通道，10^5 局 ≈ 0.5–0.9 s × 10^5 / 8 workers ≈ 1.8–3 h；做了常驻可到 20–80 eps/s，10^5 局 ≈ 20–80 min。文档里“纯逻辑 10–60 ms”只适用于轻量局；9912 关逻辑约 0.41 s，**要按关卡规模重估**。

---

## 8. PVP / 英雄对决支持度

| 能力 | 现状 | 证据 |
|---|---|---|
| 配置 `isDuelMode` | ✅ 有 | `BattleJsonConfig.IsDuelMode`；`BattleBuilder` 写入 `start.IsDuelMode` |
| Core 对决口径 | ✅ | `FsBattleStartData.IsDuelMode`、`P10BattleSetting.DuelModeHpScale/DuelModeHealArmorGainScale`、`P10Ext.CalculateBaseValue` 等 |
| manual 敌方英雄 | ✅ **可跑** | 敌方走 `FsMonsterStartUnitData`，但 `MonsterId = unitId` 可以是英雄 Id（`P10BattleUnit`/Hero 表解析）；已有 6v6 配置；本次实测 `all12_rarity.json` 跑通（winTeam=1、0.09 s） |
| 敌方装备/科研 | ❌ 不可配 | `FsMonsterStartUnitData` 只查 Hero 表、`HeroEntityId=0` → 装备/科研为 0；这与正式竞技场“防守方无装备/科研”的路径**一致**，但不能模拟双方都带装备 |
| `BattleType` 可配 | ❌ | `BattleJsonConfig` 没有 battle type 字段；manual 下 `bigMapId` 决定 Challenge/Normal，走不到 `ArenaBattle` 专属技能路径 |
| Arena/Radar 的 sceneData 构建 | ✅ Core 有 | `P10Ext.Parse2FsBattleData` 的 `ArenaBattle`/`RadarRaidBattle` 分支；Harness 不暴露 `BattleSceneData` |
| 元玩法（对手池/刷新/排名/结算） | ❌ | 只在 `ReqArena` + 服务端；BattleLab 无网络层 |
| `unitStats` 覆盖 | ⚠️ 仅玩家方 | `BattleRunner` 只统计玩家；敌方逐单位需从日志解析 |
| 站位合法性 | ⚠️ 不校验 | 配置可写重复槽位/超过 6 人，需调用方自律 |
| Unity 侧 6v6 对拍 | ✅ 有 | `CodexP10DuelTeamTestRunner`（PlayMode 跑测器） |
| **Duel 数值倍率** | ⚠️ 代码 6.0 / 文档 5.0 | `P10BattleSetting.cs:258` 默认 `DuelModeHpScale=6.0f`；表内无 Key；`英雄对决模式规则.md` 写 5.0；历史跑测比值 5.00。引用“×5”结论需重跑 |
| 结论 | **PVP 战斗层可直接用 BattleLab 代理**；元玩法不能。做 VFA 时用 `isDuelMode=false` 对齐正式竞技场（普通血量），`isDuelMode=true` 只用于平衡实验 | 见 `03_PVP策略选择与VFA.md` §6 |

---

## 9. RL 就绪度矩阵

| 能力 | 状态 | 说明 | 优先级 |
|---|---|---|---|
| 真关 + 事件波 | ✅ | `waveSourceMode=stage` | — |
| 策略注入 | ✅ | 5 个内置策略 + `ISelectionPolicy` | — |
| 决策日志 | ✅ | `decisions.ndjson` | — |
| 动作 mask | ⚠️ | 只有 `Selectable`；没有“策略自定义 mask” | P2 |
| 多轮 round/total | ⚠️ | harness 恒 0/1 | P2 |
| binary 路由 | ❌ | Adventure/Pact/Scout 固定左 | P2 |
| 定长观测 + obsVersion | ❌ | 需要 `FsObservationBuilder` + schema | P1 |
| stdio reset/step | ❌ | 需要 `--serve-stdio` + `p10policy/1` | P1 |
| reward 计算 | ❌ | 建议 Python 侧 | P1 |
| 常驻进程复用 | ❌ | 需要 reset 不重启 | P1 |
| 表指纹 | ✅ | `summary.dataTables` | — |
| 确定性 | ✅ | 同 seed 双跑对拍 | — |
| Unity 桥 | ✅ | `UnityPolicyHost` + `ISelectionPolicy` | — |
| PVP 6v6（战斗层） | ✅/⚠️ | 可跑 6v6；但 BattleType/元玩法/敌方装备不支持，见 §8 | P3 |
| 并行 | ⚠️ | 只能进程池 | P1 |

---

## 10. 最小改造清单（后续独立任务，不在本次执行）

> 目标：把 BattleLab 变成可训练的 RL 环境；每项都可独立验收、可回滚。

| # | 改造 | 层 | 规模 | 验收 |
|---|---|---|---|---|
| C1 | `--serve-stdio` + `PolicyStdioServer`（hello/reset/decision/episode_end） | Harness | 中 | Python 端跑通 1 局多决策；同 seed 可复现 |
| C2 | `FsObservationBuilder`（白名单 getter）+ `obs_schema.json` + `obsVersion` | Core | 中 | obs 维度/mask 与 Python 断言一致 |
| C3 | `reset` 不重启进程（换 config/seed，清静态状态） | Harness | 中 | 200 局常驻吞吐 ≥ 5 eps/s/core |
| C4 | `decisions.ndjson` 补 layer/logicType/luck/ticket/weight | Core | 小 | 训练侧可直接读全特征；旧字段不变 |
| C5 | binary 路由（`FromBinary` + `TryChoose`） | Harness | 小 | Adventure/Pact/Scout 出现真决策；默认关闭以保持旧行为 |
| C6 | 透传 `roundIndex/totalCount` | Core/Harness | 小 | 多轮 Stat 的日志轮次正确 |
| C7 | PVP 保真度：`BattleType` 可配 / 敌方装备 / 敌方逐单位统计 | Harness | 中 | 6v6 与 Unity 竞技场结果对拍；或明确接受“战斗层代理”的差异 |
| C8 | reward 计算（Python） | Python | 小 | 同一 ndjson 两次重算一致 |

> C1–C4 是域 A 的硬前置；C5/C6 是扩展；C7 是域 B；C8 只是 Python 层。

### 10.1 本次核查新发现的“坑”（写方案时必须知道）

1. **`--validate-only` 不校验表目录/layout/项目 bytes**：`Program.cs` 在数据表解析之前就返回；能通过校验但运行失败（draft 01 §1.4/§13）。
2. **Harness 不校验表 hash**：`summary.dataTables.sha256` 只是 manifest 声称值；bytes 被替换/损坏不会被发现；`datatable.py verify` 没有被调用。
3. **旧配置可能 pin 到已被 GC 的版本目录**：`batch/level` 生成的 config 写绝对版本路径，版本保留 3 个，旧目录被清后直接 exit 2。
4. **`--seed` 非整数会未捕获崩溃**（负退出码），不是受控错误。
5. **`decisions.ndjson` 没有 `totalCount`、`optionCount`、`binary`、`layer/logicType/ticket/weight`**；训练需要的字段要么从 Core 重取，要么扩 schema。
6. **`unitStats` 只统计玩家阵营**；敌方逐单位统计要从日志解析（Duel 跑测器才给）。
7. **`selectedSkillKeys` 在 summary 里排序**，丢失获取顺序；上下文里的 `SelectedSkillKeys` 来自 HashSet，跨进程顺序未保证。
8. **Harness 构建候选固定用 `(mapLevelId=0, eventId=0)` 的全局缓存键**（`TryGetEventResultFromCache(0,0,...)`），不是当前事件的 map/eventId；多事件嵌套时的正确性依赖 Core 的缓存写入顺序（边界未实测）。
9. **`--print-tables` 需要额外 `--verbose` 才打印每表行数**，且会产生 out 目录/日志文件副作用。

---

## 11. 本次实测记录（可复现）

### 11.1 命令

```powershell
dotnet out\BattleLab\harness\P10Battle.Harness.dll `
  --config out\BattleLab\_lead_probe\stage9901.json `
  --out out\BattleLab\_lead_probe\run1 --print-decisions
```

### 11.2 结果

| 项 | 值 |
|---|---|
| completed | true |
| exitReason | End |
| winTeam | 1（Player） |
| frames | 1668 |
| logicSeconds | 55.599 |
| realSeconds | 0.155 |
| blockCount | 24 |
| 真决策（options 非空） | 5（Stat×4 + ExpUpgrade×1） |
| fallback 行 | DisplayRarity×3、Adventure×1、EventBlock×1 |
| dataTables.version | `20261110_183352_7f36b98d` |
| dataTables.sha256 | `7f36b98d…`（94 文件，7.55 MB） |
| decisions.ndjson 行数 | 10 |

### 11.3 观察

1. Stat 决策的候选 K=3，rarity 1–5；`candidateHash` 每次不同；
2. `roundIndex` 全部为 0（single-round 场景无影响，多轮会丢信息）；
3. Adventure（eventId 2991401）确实没交给策略，`policy=fallback`；
4. ExpUpgrade（eventId=0，layer=-1）产生了真决策，key 形如 `0:-1:AutoGenSkill_1011005_2_...:1011005`；
5. `summary.blocks` 里的 `FsBattleWave_P10BattleEvent_Stat_Processor` 出现两次（frame 244 code=100 无 key、frame 246 code=102 有 key），说明“点开界面”和“真正选卡”是两个 block；RL 决策只应取后者（有 options 的那次）。

### 11.4 6v6 PVP 代理实测

```powershell
dotnet out\BattleLab\harness\P10Battle.Harness.dll `
  --config out\BattleLab\configs\all12_rarity.json `
  --out out\BattleLab\_lead_probe\duel1
```

结果：`completed=true`、`winTeam=1`、685 帧、`realSeconds=0.09`、1 个 block；双方各 6 个英雄 Id，`isDuelMode=true`。证明 manual 6v6 英雄对英雄可跑；注意该配置是 Duel 数值（×6），做 Arena 代理时应设 `isDuelMode=false` 并用 `--print-tables`/`datatable.py sync` 确认表版本。

---

## 12. 给后续任务的最小契约建议

1. **决策定义**：`decisions.ndjson` 中 `options.length > 0 && policy != "fallback"` 的行；`AllBegin/Confirm/WaitNext/DisplayRarity` 不算 step。
2. **动作身份**：`(kind, eventId, candidateHash, chosenKey)`；slot 只用于复现 code。
3. **观测白名单**：`FsObservationBuilder` 只调 `FsSelectionContext`/`FsBattleLogic` 的只读 getter；新增字段必须改 `obsVersion`。
4. **reward**：Python 侧从 `summary.json` + `decisions.ndjson` 计算，`rewardVersion` 写入报告。
5. **回退**：`candidateHash` 不符 / `obsVersion` 不符 / 策略异常 → 回退生产启发式，episode 标 `stale`。
6. **数据版本**：每次 episode 记 `dataFingerprint`；跨版本只做趋势，不做逐位对拍。
7. **PVP**：战斗层可以直接用 manual 6v6 + `isDuelMode=false` 代理；但要明确“不是 Arena 完整语义”（BattleType/技能路径/元玩法/敌方装备不同），不要声称是 PVP 在线环境。
8. **`first` 语义**：`selectionPolicy.name=first` 现在映射为 `FsFixedPolicy(0)`（=100，第一张），**不是**历史 `autoRespond.mode=firstOption` 的 `code=1`（中间卡）；任何“与历史跑测逐字节对比”的结论都要先确认这一点。
