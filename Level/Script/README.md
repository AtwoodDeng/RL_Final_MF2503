# 关卡研究实现

## 代码分层（2026-12-05）

| 目录 | 职责 |
|---|---|
| `Train/` | 训练实现：`train_*.py` 实验入口、`run_serial_*.py` 调度器，以及通用 `trainer.py`。训练内评估仍与对应实验放在一起。 |
| `level_challenge/` | 模型与环境核心：`policy.py`、`networks_*.py`、`observation_*.py`、schema、奖励、Gym 环境、通信与实验记录。`trainer.py` 仅保留兼容转发。 |
| `Harness/` | C# 关卡决策、快照与 stdio 协议扩展，以及独立构建项目。 |
| `Prepare/`（6 个） | 准备队伍与冻结包、冻结机制 schema、构建专用 Harness、生成训练入口、完成准备包验收。包含 `prepare_*`、`Prepare/freeze_mechanism_schema.py`、`Prepare/build_suite_original.py`、`Prepare/finalize_suite_original.py`。 |
| `Audit/`（11 个） | 审计输入覆盖、机制来源和技能收益证据；从已有记录生成技能参考值、恢复护甲数据及执行输入过滤。包含 `audit_*`、`Audit/preaudit_skill_inputs.py`、`Audit/build_gain_reference.py`、`Audit/recover_nominal_armor.py`、`Audit/review_remaining_skill_metrics.py`、`Audit/skill_input_policy.py`。 |
| `Evaluate/`（3 个） | 独立模型留出评测、续跑与确定性回放：`Evaluate/evaluate_heldout_50x100.py`、`Evaluate/resume_heldout_50x100.py`、`Evaluate/replay_stage66.py`。 |
| `Verify/`（22 个） | `verify_*` 核验协议、事件、模型输入和运行数据；`smoke_*`、`Verify/compare_v3_10steps.py` 检查训练链路。部分会运行真实战斗或短训练，不能当作仅静态检查。 |
| `Calibration/`（10 个） | 随机策略难度标定、续跑、进度查询、阵型修复和系数部署。包含 `calibrate_*`、`tune_*`、`retarget_*`、`Calibration/repair_event_suite_boss_formation.py`、`Calibration/resume_event_suite_target15.py`、`Calibration/status_event_suite_target15.py`、`Calibration/finalize_event_suite_target15.py`、`Calibration/deploy_suite_level70.py`。其中部署/收尾脚本可能写配置。 |
| `Report/`（15 个） | `report_*`、`plot_*` 汇总已有结果、绘制曲线、生成报告或候选数据产物。与运行新战斗的脚本分开放置。 |
| `tests/` | Python 单元测试与 C# 契约测试。 |

根目录只保留 `challenge.py`、`build.ps1` 和本说明。79 个旧转发入口已移除；运行命令统一使用分类路径，例如 `Research/Level/Script/Verify/verify_protocol.py`、`Research/Level/Script/Train/train_suite_original.py`。Python 导入也使用分类模块名，例如 `from Train.train_reference_comparison import RecordedPPO`。旧名称与分类路径对照见 [configs/script_layout.json](configs/script_layout.json)，该清单用于查找，不会恢复旧命令。

`Prepare/prepare_serial_runner.py` 读写 `Train/`；`Prepare/finalize_suite_original.py` 冻结所有分类的实现。迁移已修正仓库根路径及 configs/tests 相对路径。历史冻结包保持原样；专场训练入口按包内结构选择分类模块或旧版根目录模块。当前源码已删除的旧入口会记为源码差异，不影响旧包自身的指纹核验。

Harness 并非两套独立重写：`Harness/P10.Level.Harness.csproj` 编译 `Tools/BattleLab/P10Battle.Harness/*.cs` 与本目录扩展；Tools 的 `P10Battle.Harness.csproj` 也直接编译本目录 `Harness/*.cs`。共享的是同一份源码，无需复制同步。`Program.cs` 的 `--rl-stdio` 分派及 `HarnessBattle.cs` 的外部选择回调连接这两部分。

源码共用不表示二进制始终一致：Tools 构建输出到 `out/BattleLab/harness`，Level 的 `build.ps1` 输出到 `out/BattleLab/level_harness`；实验还可能使用冻结的 `frozen/runtime`。2026-12-05 整理时，Tools Harness 为当日 14:04 构建，Level Harness 为 12-04 22:13 构建，配套 Core 的 SHA256 也不同。默认 Level 路径并未自动更新到 Tools 最新产物。本次只整理 Python 源码，不重建或替换实验运行时。

以下各版本记录保留其原有时间和适用范围，不应将早期准入状态视作所有当前实验的统一状态。

### 根目录入口清理验收（2026-12-05）

- 已删除 79 个根目录转发脚本，活跃代码、测试和 Tools/BattleLab 调用方统一使用分类模块；新冻结包不再收集旧转发文件。
- 190 项 Python 回归全部通过，44 个分类命令入口 `--help` 全部通过，显式脚本路径检查无缺失文件。
- 对既有 20261204 准备包执行 `Train/train_serial_stage_base.py --stage 662301 --check-only` 通过，确认加载包内旧源码；源码差异只记录，不会将当前实现混入旧包。
- 本轮未启动训练、战斗或部署，历史冻结包和实验产物未修改。

### 分类迁移第一阶段引用检查（2026-12-05，保留转发入口时）

- 856 个本地导入符号与脚本路径静态检查未发现断裂引用；44 组新旧 `--help` 入口全部一致。检查进程阻止启动子进程和向临时目录外写文件，没有启动战斗、训练或部署。
- Python 回归 189 项全部通过，包含新增的生成器重建一致性和冻结源码独立导入检查。冻结源码测试保留工作区作为后备搜索路径，并验证实际导入均来自冻结副本。
- 修复 `Prepare/prepare_serial_runner.py` 重建时遗漏英雄升级关卡 `662301` 的问题；`Tools/BattleLab/merge_skill_value_rerun.py` 的来源指纹同时记录兼容入口和实际实现。
- 旧技能参考格式测试改为验证主入口明确拒绝退役格式；当前九指标格式的正向编码、属性屏蔽、网络输入和检查点测试继续通过。
- 本轮验证覆盖源码引用、入口、模型单元行为和冻结导入，不代表重新验证了全部历史关卡、长训练或 Harness 二进制。

最新四事件极简V4：见[实现与验证记录](../Specs/08_四事件极简V4实现与验证记录.md)。Stat/Combo/Adventure/Scout均接入strict编码，支持Add/Pct、目标、方向、真实稀有度有效位和Scout风险/积累奖励。104项Python回归、36局及36次回放、两版各64步工程试训通过；正式学习信号未准入。

V4入口：`Audit/audit_minimal_events.py --catalog <catalog.json>`冻结注册表；`challenge.py schema --config configs/schema.minimal_events_embedding.json --output <out/BattleLab/schema.json>`生成schema；`Verify/verify_minimal_events.py --snapshot <匹配冻结快照>`验证六关；`Verify/smoke_minimal_events.py --snapshot <匹配冻结快照>`执行有记录的工程试训。命令从仓库根执行时脚本和配置路径须加 `Research/Level/Script/`。CLI运行使用 `--snapshot-schema 4 --schema <schema.json> --representation minimal_events_embedding`，或独热表示 `minimal_events_onehot`。旧V3检查点不兼容；训练模板缺少真实准入文件时拒绝。

机制转换第二批代码已接入：[09实现与验证记录](../Specs/09_V3机制转换第二批实现与验证记录.md)。使用本目录build.ps1构建、verify_mechanisms_v3.py登记审计并回放六关；74项机制契约、106项Python回归及139快照观察开关对照通过。运行目录被占用时可独立构建并通过`--harness`指定程序集。真实图仍Incomplete，宽版PPO准入保持关闭。

V3 实施更新：[首轮实现与验证记录](../Specs/04_V3首轮实现与验证记录.md)。极简 189 / 165 维已接通 schema 3、混合路由与 PPO；宽版 1,974 维图网络已完成构造测试，但游戏侧机制图尚未完成，不能训练。六关 mixed 回放和极简各16步工程训练不构成正式训练准入。

Python 与关卡专用 C# 源码统一位于本目录。复用现有 BattleLab Core，以及 [PVP 工程依赖锁](../../PVP/Script/requirements.lock.txt) 和 `out/BattleLab/rl/.venv`；不另建 PPO 或依赖环境。

2026-12-02 更新：v2 与 A/B1 已补齐六个 66 测试关卡的事件接入，冻结这批配置的工程 schema；60 局事件验收、两版各 64 步真实 PPO 工程短训练以及当前版本六关独立进程回放已通过。Mining 使用 Core 随机结算。范围、维度和证据见[66 测试关卡验证记录](../Plan/2026-12-02_66测试关卡事件支持与验证.md)。正式训练仍保留学习信号与独立结算核验门槛；旧版训练说明不能作为 v2 的正式训练许可。[前期实施记录](../Plan/2026-12-02_四事件PPO实施记录与字段注册表.md)保留历史状态。

## v2 使用与检查

```powershell
# 普通测试：构造数据，不启动真实战斗
$env:PYTHONPATH='Research/Level/Script'
out/BattleLab/rl/.venv/Scripts/python.exe -B -m pytest Research/Level/Script/tests -q -p no:cacheprovider

# 一局真实快照检查：先自动登记，再运行；明确报告 Unsupported，不产生训练资格
out/BattleLab/rl/.venv/Scripts/python.exe -B Research/Level/Script/Verify/verify_events.py --config Research/Level/Script/configs/stage_663111_six_hero_smoke.json

# Scout 继续分支检查；该策略仅用于验证，不是学习基线
out/BattleLab/rl/.venv/Scripts/python.exe -B Research/Level/Script/Verify/verify_events.py --config Research/Level/Script/configs/stage_120110_six_hero_smoke.json --policy continueScout

# 普通运行显式指定 schema 2；默认仍为 1
out/BattleLab/rl/.venv/Scripts/python.exe -B Research/Level/Script/challenge.py run --config Research/Level/Script/configs/stage_120113_six_hero_smoke.json --snapshot-schema 2
```

`schema --config <目录与上界说明.json> --output <out/BattleLab 下路径>` 接受 `heroes/skills/references/targetTypes/capacities/capacityEvidence`，输出固定 schema。capacities 必须含 candidates/effects/persistent/banked 正整数；capacityEvidence 必须提供 Stat/Combo/Adventure/Scout 四类的依据；targetTypes 使用 `Camp:11`、`Job:1` 等离散类别，None/Hero 自动保留。此命令只做结构与指纹校验，不能证明所填上界或词表覆盖完整；不能填写单测数值冒充 P0 完成。

`inspect --schema <schema.json> --trace <protocol.ndjson> --representation A|B1 --output <报告路径>` 仅读已有协议，输出维度、覆盖和错误，不拟合测试轨迹。无有效决策或存在错误时以失败退出。

`audit --snapshot-schema 2 --schema <schema.json> ...` 必须使用事先冻结的 schema。`confirm --config <复核说明.json> --output <报告路径>` 读取两个独立审计与工程验证文件，说明字段为 screeningAudit、confirmationAudit、eventVerification。工程验证必须匹配 runtimeHash、snapshotManifestHash、schemaFingerprint、obsVersion、visibilityVersion、effectSchemaVersion，并为 `contracts.EVENT_CHECKS` 每项提供 PASS 和证据；缺一项不能准入。复核阈值和种子隔离见实施记录。

`configs/cached/training.v2.A.template.json` 与 `cached/training.v2.B1.template.json` 是**尚不可执行的配置模板**，缺少真实准入文件时会明确报错；本次不生成伪造 PASS 文件。实际运行通过后才填写 schema、signalAudit、eventVerification 和 configs。A/B1 检查点互不混载。rarityFirst 在 Adventure 回退首个合法侧，在 Scout 回退 Stop，报告为混合规则。

v2 主要模块：`normalization.py`（公开白名单）、`schema.py`（容量/词表/指纹）、`observation_v2.py`（A/B1）、`networks_v2.py`（共享候选评分与 Embedding）、`contracts.py`（兼容与工程门槛）、`signal_confirmation.py`（独立信号复核）。`tests/EventsContract` 调用实际 Scout 导出器检查隐藏缓存隔离；共享的 `Tools/BattleLab/tests/AdventureResponder` 保留旧回归并增加 external 路径。

当前冻结数据要求 120113 使用六人队。旧 `cached/stage_120113_smoke.json` 是历史三人样例，不能直接用于当前数据；使用新 `stage_120113_six_hero_smoke.json`。历史 `cached/prepare_main14.json` 也需依当前目录补充六人阵容，不能沿用旧人数假设。

## 模块

| 路径 | 职责 |
|---|---|
| `challenge.py` | 运行、回放、三基线评测、信号审计、目录导出和 PPO 训练入口 |
| `Harness/LevelStdio.cs` | `--rl-stdio` JSON 同步协议、冻结数据、真实 stage 初始化、异常退出 |
| `Harness/LevelSession.cs` | 真实选择路由、动作校验、执行后快照、原决策日志关联、终局反馈及实例伤害日志 |
| `Harness/DecisionSnapshot.cs` | 原始队员状态、主副槽 PMO 解析、技能引用、目标与缺失状态 |
| `Harness/LevelCatalog.cs` | 第一章 14 关、全部有效 Fight 候选、链路和人数限制导出 |
| `level_challenge/bridge.py` | 子进程生命周期、日志排空、超时、严格动作/消息关联 |
| `level_challenge/observation.py` | 从实测候选生成 schema，按 schema 编码；拒绝缺失必需字段和容量溢出 |
| `level_challenge/env.py`、`policy.py`、`trainer.py` | Gymnasium、候选逐项打分、MaskablePPO、检查点和独立验证/测试 |
| `level_challenge/evaluation.py`、`audit.py` | 配对基线、回放、统计、胜负信号与观测覆盖门槛 |
| `level_challenge/teams.py` | 按每种人数的独立 A/B 阵容生成关卡配置，校验真实近远程站位与人数 |
| `level_challenge/records.py` | 实验前登记、独立目录、配置和源码指纹、结束/失败记录 |
| `Verify/verify_protocol.py`、`tests/` | 显式真实 Core 集成检查、普通单元测试 |

宿主只修改三个接入点：Harness 工程链接本目录 C#；Program 分派 `--rl-stdio`；HarnessBattle 提供外部候选/动作与逻辑帧后回调。未启用关卡模式时继续原运行路径。没有修改游戏 Core、正式表或 UI。

## 使用

以下命令从仓库根目录运行。构建依赖现有 `out/BattleLab/lib/P10Framework.dll` 和 `P10Battle.Core.dll`。

```powershell
# 构建到独立 level_harness，保留默认 Harness 产物
./Research/Level/Script/build.ps1

# 单关真实运行：输出独立实验目录
out/BattleLab/rl/.venv/Scripts/python.exe -B Research/Level/Script/challenge.py run --config Research/Level/Script/configs/cached/stage_120113_smoke.json

# 导出第一章目录（不运行战斗）
out/BattleLab/rl/.venv/Scripts/python.exe -B Research/Level/Script/challenge.py catalog

# 生成14关×A/B阵容的28份标准开局配置，不启动战斗
out/BattleLab/rl/.venv/Scripts/python.exe -B Research/Level/Script/challenge.py prepare --config Research/Level/Script/configs/cached/prepare_main14.json

# first/random/rarityFirst 配对评测，同时生成 schema 和信号审计
out/BattleLab/rl/.venv/Scripts/python.exe -B Research/Level/Script/challenge.py audit --config Research/Level/Script/configs/cached/stage_120113_smoke.json --seeds 61001,61002,61003,61004,61005,61006,61007,61008,61009,61010

# 八项真实协议检查，会登记并启动真实战斗
out/BattleLab/rl/.venv/Scripts/python.exe -B Research/Level/Script/Verify/verify_protocol.py --config Research/Level/Script/configs/cached/stage_120113_smoke.json

# 普通测试仅用构造数据，包含 MaskablePPO 保存/加载自检
out/BattleLab/rl/.venv/Scripts/python.exe -B -m pytest Research/Level/Script/tests -q -p no:cacheprovider --basetemp=out/BattleLab/level_challenge/unit_tests
```

所有运行可用 `--snapshot` 显式指定冻结版本；省略时仅在启动时解析 `current.json`，worker 不自动切换。`--harness` 可指定独立构建。`replay` 额外传 `--trace <上次 raw/episode/trace.json>`，校验候选 hash/key、动作和确定性终局；它复用 trace 内实际配置。

Windows 受限进程环境可能阻止 .NET、ctypes 或 PyTorch DLL 初始化；须在允许本地子进程的终端执行。程序不会自动下载或替换运行时。

## 训练

复制并填写 `configs/cached/training.example.json` 中的真实审计与 schema 路径，配置通过门槛的队伍，然后运行：

```powershell
out/BattleLab/rl/.venv/Scripts/python.exe -B Research/Level/Script/challenge.py train --config <填写后的训练配置.json>
```

示例是配置格式，不是已通过门槛的训练任务。`120113` 目前实测三基线全胜，不能据此开始胜负 PPO；不提供绕过门槛的开关。

训练检查：相同 Harness/Core/Framework/依赖和数据指纹；配置已通过至少 10 个成对 audit seeds 的筛查；audit/train/validation/test seeds 隔离；必需观测字段可解析。策略学习选择候选，五类语义不是动作编号。首版单 worker，真实通关奖励 1、真实战败 0；技术失败和截断中止轨迹，不伪装成战败。

候选编码共享权重，换序后概率随候选等变、value 不变。动态卡 key、episode/decision ID、随机种子和候选 hash 均不进入网络。数字采用带符号 log1p 缩放；模板、属性、操作、解析状态分别编码。schema 容量从导出数据生成，超限拒绝，不能当作证明了全项目最大容量。

每批更新后保存检查点；训练进程关闭后在 validation seeds 上选最佳，再只用最终 test seeds 评估。避免长验证任务使训练进程中的待处理选择超时。训练动作等待上限 300 秒，普通回归为 10 秒。`resume` 指向兼容 zip，并校验同名 `.manifest.json`；不兼容的 PVP 或旧 SAR/schema 检查点会拒绝。

## 当前实现边界

- 已接入 Stat、技能/属性/阵营/混合升级的实际候选缓存、Combo 两阶段和升级枚举的真实 payload。纯确认与不接管的风险事件继续由宿主执行；原 decision 记录保存 fallback 信息。
- PMO 通过 Core 解析器导出操作、属性、原值与等级参数，Pct 单位为千分比。技能模板和全部声明引用保留；非 PMO 效果的完整数值解析尚未覆盖时显式标 Unsupported，严格训练会拒绝该轨迹。不会把引用解析成功冒充完整技能效果验证。
- `applied` 在 Core 处理响应的逻辑帧结束、下一帧之前采集。它证明动作进入执行边界；延迟安装/触发结果仍需独立效果预期核验。
- 终局 summary 原样回传并与文件逐字段比较；额外按实体实例记录伤害，避免同模板多波怪物混为一个实例。FinalDamage 与有效 HP 损失分开，后者仍标 Unsupported；团队宿主明确标识。
- Boss HP×999 探针、自动强度校准、完整 F1/F2/F3 共 22 次效果验证及正式 PPO 学习效果实验尚未执行。此版提供运行框架及已验证的协议闭环，不把协议测试当作上述实验完成。
- 第一章导出验证了表内链路，主线 UI 入口仍标 NotVerified，特别是 120112；不会用其他章节替补。

## 产物分级与 transport 关闭（2026-12-03）

- `transport.ndjson` 默认不再写。它是 `protocol.ndjson` 的逐字节镜像（外加时间戳外壳），占单次实验约 47–48% 体积，全库无任何脚本读取；需要抓协议时设 `P10_LEVEL_TRANSPORT_LOG=1`，或 `BattleBridge(..., record_transport=True)`。已删除存量 822 个文件（13.1 GB），Milestone 中的副本未动。
- reset 新增 `artifacts` 字段：`full`（默认，写 protocol/decisions/damage）与 `summary`（只留 `summary.json`）。评测局用 `summary`，`*_first`/`*_replay`/审计等证据局保持 `full`。旧 harness 忽略该字段，退回全量，行为兼容。
- 已切到 `summary` 的评测调用点：`Train/train_minimal_events_recorded.py` 的逐步评估、`level_challenge/trainer.py` 的 validation/test 评估、`Research/Learn/Train/*/run.py` 的 `evaluate()`。`cli.py audit`、`evaluate_model` 默认值与各 `verify_*.py` 仍为 `full`。
- 等价性：同一 seed 下 `summary` 与 `full` 的胜负、帧数、决策数与伤害轨迹一致（实测 `win=2 frames=2801 decisions=22`），只有落盘文件集不同。
- 该改动需重建 harness（`build.ps1`），重建后 `runtimeHash` 变化；沿用 Milestone 中冻结的旧 `frozen/runtime` 时 `artifacts=summary` 被忽略。

## 产物

V4 逐步记录入口：`Train/train_minimal_events_recorded.py --snapshot <冻结数据目录> --steps 200`。
两种编码分别从初始权重训练；每步是一次环境决策，每 10 步进行一次 PPO 更新（batch_size=10、n_epochs=2），随后在独立进程评估六关 × 两个固定种子，并记录第 0 步基线。评估前后恢复训练随机状态和策略模式。该入口是工程实验，不授予正式训练准入。

`analysis/<representation>/training_steps.json` 保存每步动作、奖励、终局、value、logProbability；非更新步的 loss 为 null，更新步附完整指标。`updates.json` 保存总 loss、policy/value loss、entropy、KL、clip_fraction、explained_variance 等；`evaluations.json` 保存各次通过率与逐关逐种子胜负。`raw/` 保留每次评估及训练的真实协议和战斗记录。最后不足一局的收尾动作不计入训练。

绘图：`Report/plot_minimal_events_recorded.py <本次实验目录>`，输出 PNG、SVG、指标 CSV、逐场评估 CSV 与汇总；不平滑、不补造缺失 loss。

V3 的固定 10 步对照入口为 `Verify/compare_v3_10steps.py`：极简两种表示各训练 10 次模型决策，使用六关和两个独立种子作训练前后评估，归档逐次 loss 与耗时；宽版真实数据不完整时记录阻断。它是工程短测，不生成正式训练准入。实际结果见[十步短训记录](../Specs/05_V3十步短训对照记录.md)。

所有产物在 `out/BattleLab/`。实验根为 `out/BattleLab/level_challenge/`，总记录 `实验记录.md`，每次运行建立 `results/_local/<时间_目的_唯一后缀>/`：

- `config/`：参数、逐局配置、源码和运行版本指纹；
- `raw/`：每局原始协议、决策、summary、伤害、trace；
- `logs/`：双向传输原文和 stderr；
- `analysis/`：统计、schema、信号审计、失败原因或模型检查点。

原计划与实现状态入口：[Level README](../README.md)、[实施与验证记录](../Plan/03_框架实施与验证记录.md)。
