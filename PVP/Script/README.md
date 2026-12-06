# P10 6V6 PVP Python RL

食物预算随机账号生成及训练接入见 [随机账号模拟器](ACCOUNT_SIMULATOR.md)：高星优先、整档培养、四槽随机装备。使用 `configs/pvp_food_account_v1.json` 启用动态训练账号，原默认配置保留固定采样分布。

首版实现：精简 S v1 + 六步固定槽位选人 + MaskablePPO。Python 负责采样、训练与评估，C# BattleLab 负责真实战斗。默认使用 CPU、4 个采样进程、1800 秒总预算，其中 300 秒留给收尾。

## 安装与启动

在仓库根目录执行 PowerShell 命令。需要 Python 3.12、.NET 10，以及已构建的 BattleLab、导出的布局和数据快照。BattleLab 构建操作见 [BattleLab README](../../../Tools/BattleLab/README.md)。本机虚拟环境及依赖已安装；换机器时执行：

```powershell
python -m venv out/BattleLab/rl/.venv
& out/BattleLab/rl/.venv/Scripts/python.exe -B -m pip install -r Research/PVP/Script/requirements.lock.txt
```

锁文件记录本次实测版本，不自动升级。源码不放运行产物；请保留 `-B`。旧固定模式输出位于 `out/BattleLab/rl/`，汇总报告位于 `out/BattleLab/report/`；随机账号模式的生成数据与训练输出均位于 `Research/PVP/`。

```powershell
# 配置、数据、词表和案例检查
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/train.py validate
# 实战 A→B→A 与独立进程对拍，不更新模型
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/train.py benchmark
# 短程验收
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/train.py train --budget-seconds 60 --max-updates 2
# 默认训练预算半小时
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/train.py train --budget-seconds 1800
```

控制台末尾的 `RUN_DIR` 是此次运行目录。以下将占位符替换为该目录，保留双引号：

```powershell
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/train.py resume --checkpoint "<RUN_DIR>/checkpoints/latest.json" --budget-seconds 1800
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/train.py evaluate --checkpoint "<RUN_DIR>/checkpoints/best.json" --split test
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/train.py plot --run-dir "<RUN_DIR>"
& out/BattleLab/rl/.venv/Scripts/python.exe -B -m pytest Research/PVP/Script/tests --basetemp=out/BattleLab/rl/pytest-tmp -q
```

`--config` 可指定另一份配置；续训与评估读取存档配置。`evaluate --cases <JSONL>` 可使用额外案例，格式参照运行目录的 `cases.jsonl`；仍须满足同一词表、12 个候选、6 个合法对手槽位。`--split test` 使用预留测试集，只做最终独立评价，不参与训练中选 best。评估输出位于 `out/BattleLab/rl/checks/`。

## 当前固定口径

PVP 训练、评估及测试生成的战斗配置统一启用 `isDuelMode=true`（2026-11-27 修正）。生命、治疗和护甲倍率使用数据快照中的对决设置；当前实验快照为生命 ×6、治疗/护甲获得 ×1。竞技场类型本身不会开启这些倍率。

历史实验使用 `isDuelMode=false`，历史数据及 Milestone 保留原样，不能与新口径直接混合比较。从旧 JSON 复制配置做镜像或复跑测试时，也必须显式设为 `isDuelMode=true`；旧模型需要按新口径重新评估。战斗缓存键包含完整配置，新旧模式不会共用结果。

- 12 个不同英雄候选，固定顺序填写 Front1–3、Mid1–3；动作是候选索引 0–11，mask 禁止重复、前排远程和后排近战。C# 再校验一次站位。
- 观测为 Dict：候选 `[12] hero IDs / [12,4] equipment IDs / [12,6] numeric`；对手对应 `[6] / [6,4] / [6,6]`；己方引用 `[6]`，进度 `[1]`。共 205 个标量，mask 为额外 12 个布尔值。
- 数值含等级、星级、4 个强化等级，以 `[80,15,100,100,100,100]` 归一化。类别 ID 经持久化词表转为 embedding 索引，不把 ID 大小当成属性。
- `HeroEncoder` 共享编码英雄；`DraftContextEncoder` 汇总候选池、双方槽位和进度；`CandidateActorCritic` 逐候选共享打分并输出一个价值。候选重排后动作概率相应重排。
- 前五步奖励为零，第六步胜 1、负 0。正式 Arena 时限读取快照中的 `ARENA_BATTLE_TIME_SEC`，由 `arenaTimeLimitSeconds` 显式启用，到时防守胜；旧配置默认 0，不改变原行为。保护性 `maxFrames`、死锁、异常不计作败局。
- 默认固定 12 名英雄、等级 30、星级 0、装备 260004 强化 10；32 个训练、12 个验证、12 个测试对手上下文互不重复。扩大分布前应重新验证难度与泛化。

## 项目模块

| 模块 | 主要类 / 用途 |
|---|---|
| config / schemas / catalog / cases | TrainingConfig、DraftCase、BattleCatalog、FeatureVocabulary、CaseDataset、FixedCaseSampler |
| rules / observation / env | DraftRules、SlimObservationEncoder、PvpDraftEnv |
| battle_config / battle_client / battle_service / cache | ArenaBattleConfigBuilder、BattleLabProcess、BattleService、BattleCache |
| vector_env | PvpVecEnvFactory、SafePvpSubprocVecEnv；Windows spawn，带超时和异常传输 |
| networks / policy | HeroEncoder、DraftContextEncoder、CandidateActorCritic、CandidateMaskablePolicy |
| trainer / callbacks | PpoTrainingRunner、WallClockBudget、TrainingLifecycleCallback |
| baselines / evaluation | RandomLegalPolicy、FixedTemplatePolicy、PowerGreedyPolicy、LearnedPolicyAdapter、PairedEvaluator、BestModelSelector |
| checkpoint / metrics / plotting | CheckpointManager、MetricsWriter、TrainingPlotter |

## 存档、轨迹与结果

每次运行单独一个目录：

| 文件 | 内容 |
|---|---|
| resolved_config.json / manifest.json | 实际配置；表、DLL、布局哈希；词表、模型、归一化及依赖版本 |
| catalog.json / vocabulary.json / cases.jsonl | 此次元数据、词表和三个数据分区 |
| checkpoints/update_*/model.zip | 策略、价值网络、优化器及 SB3 训练参数 |
| checkpoints/update_*/state.pt | Python/NumPy/Torch RNG，worker sampler、待用案例、计数及 update |
| checkpoints/latest.json / best.json | 原子替换的指针，指向完整且不可变的存档目录 |
| trajectories/worker_*.jsonl | 完整案例、最终动作序列、reward、policy_version 和缓存键 |
| rollouts/update_*.npz | 该轮观测、动作、mask、旧 logProb/value、奖励、episode 标记、GAE 与 returns |
| metrics/train.csv | policy/value loss、entropy、KL、clip fraction、训练回报、步数、真实调用及缓存计数 |
| metrics/eval.csv / eval_cases.jsonl | 评估汇总及逐案例结果 |
| errors/ / metrics/errors.jsonl | 模拟器 stderr 与采样错误 |
| plots/training.png / sample_efficiency.png | 学习曲线和按真实战斗次数计算的样本效率 |
| result.json | 本次状态、总耗时、模型路径与最后一次验证结果 |

SQLite 成功战斗缓存共用 `out/BattleLab/rl/cache/battles.sqlite3`，key 包括规范化配置和版本。缓存可跨运行复用；旧 PPO rollout 仅供审计，不重新作为 on-policy 样本训练。修改表、DLL、布局、网络或依赖后，旧存档续训会因 manifest 不同而拒绝。请新建训练，避免混用环境。存档指针含绝对路径，迁移时可直接指定搬迁后的 update 目录；只加载可信的本地存档。

保存点在完整 rollout 的 PPO 更新后；部分 rollout 遇预算或采样错误会丢弃。续训恢复优化器、随机状态与 sampler，从安全边界继续，不恢复尚在途的请求。续训会新建运行目录。

## 如何看策略与曲线

主要看同案例、同 seed 的验证胜率和相对基线的配对胜负。loss 用于排查训练异常，不能单独代表策略强弱。`policy_loss`、`value_loss`、正值 entropy、approx KL 与 clip fraction 均在更新完成后读取；训练回报来自近期训练 episode。

随机合法基线和固定模板基线每次均参与评估。固定模板按 heroId 排序填充合法槽位，候选不变时即固定阵容。PowerGreedyPolicy 接受外部可信评分，但默认 CLI 不启用，尚无正式战力评分数据。best 只在完整验证集上严格提升时替换，平局保留旧模型；评估不完整不会晋升 best。

默认数据很小，Wilson 区间较宽，短程结果仅用于证明闭环；同一上下文多 seed 的扩展评估尚未提供分组置信区间，外部案例应每个上下文一条。Unity 客户端对拍、扩大独立测试集与完整 30 分钟验收尚待完成，不能以当前短程胜率认定已训练出更优策略。

预算覆盖训练器内准备、采样、更新、评估、保存和关闭进程；进程启动/依赖安装不在该计时内。短预算会按三分之一留收尾时间；异常进程有超时/终止保护，但任意系统阻塞下的严格硬截止尚未保证。

## 扩大规模重复实验

2026-11-27 对决轮询修正后的扩大实验使用 `experiment_duel_scale.py`：5 个训练种子各 30 次更新，共用 512/128/256 个训练/验证/独立测试对手，每个测试对手重复 3 组战斗种子。显式设置 `battle.wave_seed_mode="battle_seed"`，使配置字段 waveSeed 等于 battleSeed；默认 `fixed` 保留旧配置字段 `waveSeed=1`。注意实际波次 RandSeed 由 battleSeed、waveSeed 和波次上下文共同派生，因此旧配置也会随 battleSeed 改变洗牌顺序；fixed 只指配置字段固定。该设置已加入版本 manifest，旧存档不能直接续训到新口径。

```powershell
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/experiment_duel_scale.py
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/analyze_duel_scale.py "<SUITE绝对目录>"
```

此版本按对手上下文分组统计三个战斗种子的结果，并对五训练种子与两种主要对照共十项比较进行 Holm 校正。运行目录保存实际请求/结果、模型、DLL、表格、布局及源码快照；测试只用于最终评价。下面的 `scale_v1` 为历史方案，不能与新引擎结果直接混合比较。

`experiment_scale.py` 预先登记并运行固定方案：训练 seed 为 11/22/33/44/55，共用 dataset_seed=20261127，256/128/256 案例，每次 20 轮更新。独立测试比较初始、best、latest、固定模板及 5 次随机基线。数据种子与训练种子分离，默认不设置 dataset_seed 时兼容旧行为。

```powershell
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/experiment_scale.py
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/analyze_scale.py <控制台打印的SUITE值>
```

实验根目录为 `out/BattleLab/rl/`，总记录为其下 `实验记录.md`。每个独立运行先创建 `results/_local/<时间>_scale_v1_seed<N>/`，保存 config、logs、raw、analysis。训练器支持 `train(..., run_dir=...)` 显式输出到该次实验目录，禁止覆盖已存在目录。分析只读取既有原始数据，输出跨种子曲线、逐案例配对 bootstrap 区间及精确 McNemar 检验；5 个种子内用 Holm 校正，同一批测试案例不按种子数重复计为独立样本。
# 日志精简（2026-11-27）

训练默认关闭逐帧战斗日志；控制台仅在首次及每5次更新输出进度，结束时输出结果目录。loss、胜率、检查点和失败诊断继续保存。

`trajectories/worker_*.jsonl` 每场保留选人、奖励、缓存键、策略版本和最终战斗结果；完整样本按内容哈希去重保存在同级 `trajectory_cases/worker_*.jsonl`，通过 `case_key` 关联。即使动态账号复用 case_id，也不会混淆不同输入。进程重启可能追加重复样本键，读取时按键合并即可；旧格式的内联 `case` 记录仍可直接读取。此变更不影响战斗结果缓存或训练恢复状态。
