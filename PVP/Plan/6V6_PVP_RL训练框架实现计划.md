> 专题整理：2026-11-27；来源为 Research/Plan/6V6_PVP_RL训练框架实现计划.md。保留原文历史状态，当前规格与进度请先阅读 PVP计划汇总.md（草稿位于上一级）。

# 6V6 PVP RL 训练框架实现计划

> 日期：2026-11-27｜版本：v3｜状态：首版 Python 训练闭环已实现并完成短程实战验证；完整 30 分钟验收与 Unity 对拍待完成。

技术选型已落地：**Python 训练主工程 + C# BattleLab 战斗模拟**。入口为 `Research/PVP/Script/train.py`，操作说明见 [训练项目 README](../../../Research/PVP/Script/README.md)。下文保留设计契约；实际交付差异与验收范围见第 18 节。

目标：先完成正确采样、训练、评估和续训的最小闭环，再扩展自博弈。每次训练采用半小时预算，不承诺首次训练即超过基线。

依据：[精简 S v1 规格](6V6_PVP_精简S_v1规格.md)。背景：[RL 策略训练框架](11_6V6_PVP挑战_RL策略训练框架.md)。S、A 与两者旧描述冲突时，以精简 S v1 为准。

## 1. 阶段与验收

| 阶段 | 实现内容 | 验收条件 |
|---|---|---|
| 1. 固定训练规格 | 锁定精简 S v1、离散 A、奖励、环境参数和版本 | 同一配置可完整复现 |
| 2. 配队环境 | 候选池、固定填槽、mask、状态编码、终局触发 | 所有动作合法，六步完成阵容 |
| 3. 战斗采样层 | BattleLab 常驻进程池、规范排序、缓存、异常处理 | 重复结果一致，异常不污染训练 |
| 4. PPO 训练 | Actor/Critic、轨迹采集、GAE、PPO 更新 | 能完成训练并保存、恢复 |
| 5. 策略评估 | 固定案例、随机与贪心基线、最佳模型选择 | 能判断策略是否优于基线 |
| 6. 日志与曲线 | loss、熵、KL、胜率、吞吐与缓存命中率 | 每轮训练自动产出报告 |
| 7. 半小时预算与扩展 | 时间控制、增量续训、后续对手池 | 半小时内完成训练与评估闭环 |

## 2. 固定首版口径

- S：已确认的精简 S v1。
- A：candidateIndex，固定顺序填 Front1–3、Mid1–3。
- R：前五步为 0，最后一步胜利为 1、失败为 0。
- 正常竞技场超时按防守胜；异常、死锁、保护性超限不作为普通败局。
- 每个 episode 默认模拟一个 seed。
- 首版固定候选池为 12 名英雄，先固定等级、星级和装备模板，跑通后再扩展采样。
- 使用固定对手阵容池，暂不加入动态自博弈。
- 在本阶段核实正式战斗时限，以及双方输入排序是否与正式客户端一致。

## 3. 配队环境

环境接口：

```text
reset(case) → 初始 S
step(candidateIndex) → 下一 S、reward、结束标记
```

实现英雄与装备类别词表、数值归一化、六槽引用及当前填槽进度。mask 同时处理近战/远程、重复选择和候选可用性。候选不足时拒绝创建 episode。

第六次选择后生成最终战斗配置。终局不再调用策略，避免全空 mask 导致数值异常。

重点验证：候选重排后的动作映射、非法动作拦截、未选英雄养成变化能否进入 S。

## 4. 战斗采样与缓存

复用现有 `--batch-stdin`，不另造模拟器：

- 启动可配置数量的常驻进程。
- 双方按固定槽位顺序构建战斗输入。
- 缓存完整配置、seed、模拟器和数据表版本。
- 保存原始结果，由训练层计算奖励。
- 请求异常时重启对应进程，记录原因。
- 训练 seed 与评估 seed 分开管理。

正式训练前完成单次运行与常驻运行对拍，以及 A→B→A 跨局污染检查。首版纯胜负奖励可以直接使用现有批处理响应。

## 5. 最小 PPO

网络结构起点：

```text
候选英雄与装备共享编码
    ↓
候选集合＋己方槽位＋对手槽位＋当前进度
    ↓
Actor：输出 12 个候选分数
Critic：输出 1 个期望回报
```

- Actor 对每个候选打分，再应用 mask。
- Critic 使用独立输出头，不与完整阵容胜率模型混用。
- 记录 oldLogProb、oldValue、reward、结束标记。
- 使用 GAE 和 PPO 更新。
- 保存模型、优化器、词表、归一化参数及随机状态。
- 初始采用 γ=1、λ=0.95、clip=0.2，其他参数记录到配置文件。

先验证一次完整更新和中断恢复，再运行正式训练。

## 6. 评估基线

固定同一批候选池、对手和 seed，比较随机合法配队、战力贪心配队、上一版最佳策略和当前策略。

战力贪心必须采用明确、可复现的评分。若当前没有可信的离线战力评分，先使用固定合法模板，不能用临时公式冒充正式战力。

输出胜率、配对胜负变化、非法动作率和选人耗时。验证集用于选择模型，最终测试集单独保留。

## 7. 训练曲线和存档

每次运行保存运行配置与版本、战斗缓存、选人轨迹、latest/best checkpoint、逐案例评估结果、训练指标及曲线。

默认输出六类曲线：

1. 验证胜率及基线。
2. 平均训练回报。
3. Policy loss。
4. Value loss。
5. Entropy。
6. Approx KL 与 clip fraction。

横轴同时保留训练分钟数和新增真实战斗次数。最佳模型按验证表现保存，不按最低 loss 保存。

## 8. 半小时预算

采用时间截止控制，不保证跑满固定局数：

```text
初始化与短基准 → 采样/更新循环 → 预留评估时间 → 保存退出
```

首次运行先测吞吐，再计算采样预算。时间不足时停止派发新战斗，完成或终止在途请求后评估、保存。后续加载存档继续训练。

## 9. 首版之后

首版通过后，依次加入养成差异、历史策略对手池、动态自博弈，以及“精简 S＋属性摘要”消融。DQN、beam search 和复杂奖励暂不进入首版。

首版交付标准：一次命令在半小时预算内完成合法配队采样、PPO 更新、独立评估、曲线生成和可续训存档。不承诺首轮半小时就超过基线。

## 10. Python 技术栈与边界

| 技术 | 用途与决定 |
|---|---|
| Python 3.12 | 沿用当前机器已有的版本，独立虚拟环境 |
| PyTorch | embedding、共享英雄编码器、候选打分和 critic |
| Gymnasium | 配队环境 reset/step/close 接口 |
| stable-baselines3 + sb3-contrib | 采用 MaskablePPO，复用 rollout、GAE、PPO 更新，不另写 PPO 算法 |
| NumPy | 观测数组、mask 与评估统计 |
| Matplotlib | 输出静态 PNG 曲线 |
| TensorBoard | 可选实时指标；CSV/JSONL 为必有的原始指标 |
| sqlite3 / dataclasses / argparse / subprocess | 缓存、数据结构、命令行、常驻 Harness 通信 |
| pytest | 关键环境契约、策略适配、缓存与进程集成测试 |

具体依赖版本在实施阶段安装兼容性验证后锁定到 requirements.lock.txt，不用未验证的“最新版”组合。CPU 为首版默认设备，GPU 只作为可配置选项，经吞吐测试后启用。

C# 是战斗属性、技能、装备结算和最终合法性校验的唯一事实来源；Python 不复制伤害或属性计算。mask 所需 ChaseType、装备部位/强化上限从同一表快照的元数据导出，不手工维护英雄类型表。

## 11. 源码与产物目录

以下均为规划路径，尚未创建：

```text
Research/PVP/Script/
  pyproject.toml
  requirements.lock.txt
  README.md
  train.py                     # 极薄入口，调用 p10_pvp_rl.cli.main
  configs/
    pvp_slim_v1.json            # 手工训练配置
  p10_pvp_rl/
    __init__.py
    cli.py
    config.py
    schemas.py
    catalog.py
    cases.py
    observation.py
    rules.py
    env.py
    vector_env.py
    battle_config.py
    battle_client.py
    battle_service.py
    cache.py
    rewards.py
    networks.py
    policy.py
    trainer.py
    callbacks.py
    checkpoint.py
    baselines.py
    evaluation.py
    metrics.py
    plotting.py
  tests/
    test_observation.py
    test_draft_env.py
    test_policy.py
    test_battle_client.py
    test_cache.py
    test_training_resume.py
    test_evaluation.py

out/BattleLab/rl/
  .venv/                       # 独立依赖环境
  catalog/<fingerprint>/       # 导出的只读元数据与词表
  datasets/<case_set_version>/ # train/validation/test 案例
  cache/battles.sqlite3
  runs/<run_id>/
    manifest.json
    resolved_config.json
    metrics/train.csv
    metrics/eval.csv
    metrics/eval_cases.jsonl
    trajectories/worker_<id>.jsonl
    errors/worker_<id>.jsonl
    checkpoints/latest/
    checkpoints/best/
    plots/*.png
    tensorboard/

out/BattleLab/report/<日期>_<HHmm>_pvp_rl_<run_id>.md
```

遵守 BattleLab 产物规范：日志、虚拟环境、缓存、图、构建缓存均不落 Tools；入口禁用 bytecode 写入，测试缓存重定向到 out。首版可从仓库根执行 train.py，不依赖 editable install 在源码目录生成安装元数据。

## 12. 数据对象与配置类

采用 dataclass；数组边界使用明确 dtype 与 shape。类名固定如下：

| 文件 | 类名 | 关键字段/职责 |
|---|---|---|
| config.py | TrainingConfig | seed、候选数、worker数、总预算、评估预算、输入/输出路径、device；validate() |
| config.py | PPOConfig | n_steps、batch_size、n_epochs、gamma、gae_lambda、clip_range、learning_rate、ent_coef、target_kl |
| config.py | BattleRuntimeConfig | Harness 路径、不可变表快照、布局、FPS、规则时限、请求超时、重试次数 |
| config.py | ModelConfig | hero_embedding_dim、equipment_embedding_dim、unit_hidden_dim、context_hidden_dim |
| schemas.py | EquipmentSpec | equipment_id、enhance_level；四部位由容器顺序表达 |
| schemas.py | HeroSpec | hero_id、level、star、equipment[4] |
| schemas.py | DraftCase | case_id、candidates[12]、opponent_slots[6]、battle_seed、split |
| schemas.py | DraftState | case、selected_slots[6]、draft_step |
| schemas.py | BattleRequest | 本地 request_id、规范完整 config、可选 out_dir、cache_key |
| schemas.py | BattleResult | completed、win_team、timed_out、errors、frames、来源/缓存标记、原始响应 |
| schemas.py | VersionManifest | obs/action/reward 版本、表/布局/二进制指纹、词表/归一化/案例集指纹、依赖版本 |
| schemas.py | EpisodeRecord | case_id、六次选择、战斗键、结果、终局奖励、policy_version |
| schemas.py | EvaluationResult | 逐案例结果引用、胜率、有效数、错误数、基线差值、耗时 |

TrainingConfig 首版默认：12 候选、4 workers（可调）、1800秒总预算、末尾至少预留300秒评估/保存。固定模板并非将养成字段删出 S。

PPOConfig 起始值：n_steps=192/worker，4 workers 共768决策；batch_size=128、n_epochs=4、gamma=1、gae_lambda=0.95、clip_range=0.2、learning_rate=3e-4、ent_coef=0.01、target_kl=0.02。n_steps 为6的倍数，缓冲区从 reset 边界开始采集完整 episode；后续参数调整均入存档。

## 13. 模块与 Python 类接口

### 13.1 配置、案例与观测

| 文件/类 | 主要方法 | 契约 |
|---|---|---|
| catalog.py / BattleCatalog | load(snapshot_path)、chase_type(hero_id)、validate_hero(spec) | 读取与运行表指纹一致的元数据；缺失项直接报错 |
| catalog.py / FeatureVocabulary | fit(catalog)、save(path)、load(path)、encode_ids(spec) | 保存固定 ID→索引映射；空装备索引0；首版未知英雄拒绝，不用 hash 碰撞替代 |
| observation.py / SlimObservationEncoder | encode(state)、observation_space() | 对应精简 S v1，不加入面板或技能摘要；共享归一化配置 |
| rules.py / DraftRules | validate_case(case)、action_mask(state)、apply(state, action) | 3近战/3远程、去重、占位和补齐可行性；非法动作抛 InvalidDraftAction |
| cases.py / FixedCaseSampler | sample(rng)、get_state()、set_state(state) | 训练只取 train split；案例、对手和随机状态可追溯 |
| cases.py / CaseDataset | load(path)、validate_splits() | 分组隔离阵容/候选上下文，不能只换 seed 就宣称未见对手泛化 |

SlimObservationEncoder 使用 Dict 观测，将每英雄11字段拆成整数类别和数值数组：

```text
candidate_hero_ids       int64   [12]
candidate_equipment_ids int64   [12,4]
candidate_numeric       float32 [12,6]  # level, star, 四部位强化
selected_slots          int64   [6]     # -1 空位，否则0..11
opponent_hero_ids        int64   [6]
opponent_equipment_ids  int64   [6,4]
opponent_numeric        float32 [6,6]
draft_step              int64   [1]
```

合计205个原始观测项；action_masks()另返回12个bool。mask不再重复喂入特征编码器，但属于逻辑 S 契约并由 PPO rollout buffer 保存。类别使用整数 Box 空间和自定义编码；禁止通用预处理将数据库 ID 当连续标量学习。单个设备上的网络计算入口再按需转 long/float。首版固定12候选，不实现 padding 和可变N。

数值采用冻结的训练配置尺度，先做除尺度归一化、不静默 clip；记录超范围情况。所选引用 -1 必须安全 gather 并替换为空槽向量，不能误取最后一个候选。

### 13.2 配队环境与战斗服务

| 文件/类 | 主要方法 | 契约 |
|---|---|---|
| env.py / PvpDraftEnv(gymnasium.Env) | reset(seed=None, options=None)、step(action)、action_masks()、close() | action_space=Discrete(12)；reset返回(obs,info)，step返回(obs,reward,terminated,truncated,info) |
| battle_config.py / ArenaBattleConfigBuilder | build(case, selected_slots)、canonicalize(config) | 固定双方槽位排序，写明全部战斗条件；不重新实现属性计算 |
| battle_client.py / BattleLabProcess | start()、request(config, timeout_s)、restart()、close() | 持有一个dotnet --batch-stdin进程；每进程最多一个在途请求 |
| battle_service.py / BattleService | simulate(request) | 先查缓存，后调用进程；重试同配置同seed；只缓存有效原始结果 |
| cache.py / BattleCache | get(key)、put_success(key,result)、close() | sqlite3 WAL，各worker独立连接，事务短且有busy timeout；异常不能占用成功缓存键 |
| rewards.py / TerminalReward | compute(result) | 正常胜1负0；基础设施超时不返回普通失败奖励 |
| vector_env.py / PvpVecEnvFactory | create(config) | 创建 SafePvpSubprocVecEnv，Windows spawn，每个子环境自有一个常驻BattleLab进程 |
| vector_env.py / SafePvpSubprocVecEnv(SubprocVecEnv) | step_wait()、close()；配套 safe_env_worker() | 对env.step异常传递显式错误包；父进程有等待上限并抛 BattleExecutionError，不将错误包写入rollout |

说明：不需要额外的中央进程池。并行由 SafePvpSubprocVecEnv 管理，避免双层池和进程通信重复调度。main 入口必须有 __name__ 保护；环境构造器在子进程中初始化进程和数据库连接。

BattleLab 当前协议为逐行 {config,outDir} 请求及逐行结果，没有可并发路由的 request_id；Python 的 request_id 只用于本地日志，不能假设服务端会回传。stdout 仅用于协议，stderr 持续排空到日志，使用带超时的读取机制，避免管道堵塞。

重试耗尽抛 BattleExecutionError。首版通过 SafePvpSubprocVecEnv / safe_env_worker 的受控通道传回父进程，父进程丢弃尚未更新的整个 rollout、清理并重建环境；不能让 worker 异常退出导致父进程永久等待。首版以重试和整批丢弃保证 PPO 不吃伪造奖励，不实现逐 transition 过滤。预算中断同样丢弃未完成批次。

正常终局返回 terminated=True、truncated=False。六步只是构建过程，不是TimeLimit截断。规则超时只有在C#明确返回可信结算语义后才计负；当前 timedOut/errors 应归为基础设施/保护性异常，不能直接映射 reward=0。

### 13.3 网络与 PPO 适配

| 文件/类 | 主要方法 | 输出 |
|---|---|---|
| networks.py / HeroEncoder(nn.Module) | forward(hero_ids,equipment_ids,numeric) | 每英雄128维表示，双方和候选共享参数 |
| networks.py / DraftContextEncoder(nn.Module) | forward(candidate_embeddings,selected_slots,opponent_embeddings,draft_step) | 当前配队上下文256维 |
| networks.py / CandidateActorCritic(nn.Module) | forward(obs) | logits[B,12]、values[B,1] |
| policy.py / CandidateMaskablePolicy(MaskableActorCriticPolicy) | forward、evaluate_actions、get_distribution、predict_values；适配_build与序列化参数 | 接入SB3-Contrib训练、评估、推理的全部路径 |
| trainer.py / PpoTrainingRunner | train(config)、resume(checkpoint)、close() | 管理MaskablePPO及运行生命周期，不重写PPO损失/GAE |

初始网络尺寸：hero embedding=16、equipment embedding=8；单英雄编码前向量为16+2+4×(8+1)=54维，MLP映射至128维。它是模型超参，写入ModelConfig，不改变精简S的事实字段。

DraftContextEncoder 对候选做对称pool，对己方六槽按引用gather，对对手六槽按固定槽序编码；添加当前槽位表示后形成上下文。每个候选用同一个打分头处理 [候选表示, 上下文]，输出一个logit；critic从上下文输出无sigmoid的标量。

不得用“候选池扁平拼接+固定12输出头”替代上述共享打分，否则候选重排等变性不能保证。候选重排时需同步重映射selected_slots；价值近似不变、logits按同一排列变化。相同logit的确定性argmax平局不要求保持同一个数组索引，应另定义稳定身份平局规则。

CandidateMaskablePolicy 必须在_build阶段注册所有网络并构造覆盖它们的optimizer；训练evaluate_actions与采样forward共用同一分布/价值路径。get_distribution负责应用action_masks，predict_values不访问动作采样。通过保存加载和梯度覆盖测试后才能正式训练。

使用 MaskablePPO 自带 MaskableDictRolloutBuffer；不要另写第二套GAE或反复用旧PPO轨迹更新。原始战斗缓存可以跨训练复用，旧策略轨迹不能作为新on-policy rollout。

### 13.4 预算、存档与指标

| 文件/类 | 主要方法 | 职责 |
|---|---|---|
| callbacks.py / TrainingLifecycleCallback(BaseCallback) | _on_step、_on_rollout_start、_on_rollout_end、_on_training_end | 预算检查、更新边界存档、指标转存、触发评估 |
| callbacks.py / WallClockBudget | remaining_s()、can_start_rollout(estimate_s)、reserve_finalization() | 启动、采样、训练、评估、保存共用1800秒截止时间 |
| checkpoint.py / CheckpointManager | save_latest、promote_best、load、validate_manifest | 原子保存模型、优化器、配置、词表、归一化、RNG、sampler状态和版本 |
| metrics.py / MetricsWriter | write_train、write_evaluation、write_error | 由主进程写全局CSV/JSONL；worker轨迹独立文件，避免并发追加破坏记录 |
| plotting.py / TrainingPlotter | render(run_dir) | 从CSV生成曲线，不依赖内存训练对象 |

checkpoint含 model.zip（策略及optimizer）、配置/版本/词表、Python/NumPy/Torch CPU及CUDA随机状态、worker sampler状态和训练计数。正常存档点选择完整rollout已更新且episode边界处；崩溃恢复从最近安全存档开始，不声称恢复未提交的在途进程或跨版本逐位确定性。

callbacks 在上一次 PPO update 完成后的安全边界读取 logger 的 train/* 指标并存档；不要在 _on_rollout_end 将更新前的旧loss误记为当前update。最后一次更新后需要显式flush。

记录 policy_gradient_loss、value_loss、entropy（注意SB3 entropy_loss符号）、approx_kl、clip_fraction、训练回报、累计episode、真实战斗次数、缓存命中数、错误数及墙钟时间。TensorBoard可选，CSV必有。

半小时控制先测整批吞吐，再决定是否派发下一rollout。请求超时受剩余预算约束；预留末尾至少300秒，评估超预算时记录未完成并保留旧best，不把未评估latest自动升为best。训练中超时退出时丢弃部分rollout，保存最近完整更新。进程清理和写盘预留缓冲，实测验收总时长。

### 13.5 评估与基线

| 文件/类 | 主要方法 | 职责 |
|---|---|---|
| baselines.py / DraftPolicy(Protocol) | select_action(obs,mask,case,state) | 评估策略统一接口 |
| baselines.py / RandomLegalPolicy | select_action | 用独立可复现RNG从合法候选采样 |
| baselines.py / FixedTemplatePolicy | select_action | 用预先验证合法且来自候选池的固定模板 |
| baselines.py / PowerGreedyPolicy | select_action | 仅在有可信评分数据时启用，否则拒绝配置 |
| baselines.py / LearnedPolicyAdapter | select_action | 包装checkpoint，推理显式传mask |
| evaluation.py / PairedEvaluator | evaluate(policies,cases,budget) | 对相同案例及seed分别选人实战，输出逐案例记录 |
| evaluation.py / BestModelSelector | compare(current,best) | 在相同完整验证集上判断；首版胜率严格提升才替换，平局保留旧best |

自定义PairedEvaluator负责与基线配对；若调用SB3评估辅助函数，仅使用sb3_contrib的mask-aware版本。不得使用不传mask的普通EvalCallback。报告有效数量、异常数量、配对胜负和置信区间；同上下文多seed按上下文分组统计，微小提升不称为显著。

## 14. CLI 与完整数据流

已实现命令（使用项目虚拟环境中的 Python；完整路径见 README）：

```text
python -B Research/PVP/Script/train.py validate --config Research/PVP/Script/configs/pvp_slim_v1.json
python -B Research/PVP/Script/train.py benchmark --config ...
python -B Research/PVP/Script/train.py train --config ... --budget-seconds 1800
python -B Research/PVP/Script/train.py resume --checkpoint <latest目录> --budget-seconds 1800
python -B Research/PVP/Script/train.py evaluate --checkpoint <best目录> --cases <validation.jsonl>
python -B Research/PVP/Script/train.py plot --run-dir <运行目录>
```

cli.py 使用 build_parser()、main(argv=None)，分别调用 PpoTrainingRunner、PairedEvaluator、TrainingPlotter。validate检查依赖、manifest、元数据、案例与mask；benchmark测单进程/常驻吞吐和对拍，不更新模型。

```text
TrainingConfig + VersionManifest + BattleCatalog
  → FixedCaseSampler
  → PvpDraftEnv.reset → SlimObservationEncoder
  → CandidateMaskablePolicy → mask → candidateIndex
  → DraftRules.apply（共6次）
  → ArenaBattleConfigBuilder（规范排序）
  → BattleService → BattleCache / BattleLabProcess
  → TerminalReward
  → MaskableDictRolloutBuffer → MaskablePPO更新
  → CheckpointManager + PairedEvaluator + MetricsWriter + TrainingPlotter
```

## 15. C# 对接的最小待办

现有排位校验已实现，不重写。训练接入还需：

1. 提供只读元数据导出入口（拟 `--export-rl-catalog <path>`），从已加载的固定表快照输出 heroId→ChaseType、装备ID→部位/强化上限及manifest。不是导出面板，也不修改数据表。
2. 明确正式Arena时限与批处理结果的退出原因；只有通过结算口径验证才启用“规则超时=防守胜”。必要时批处理响应补充exitReason/logicSeconds。
3. 验证所有逐局静态状态重置、常驻与独立进程对拍及布局/输入排序口径。

上述接口已接入；正式时限从快照常量导出，训练配置显式启用。常驻/独立进程与异常后恢复已验证；正式客户端布局及时间口径仍需 Unity 对拍。

## 16. 分阶段文件交付与测试门槛

| 阶段 | 主要交付文件 | 必须通过的检查 |
|---|---|---|
| 1 | config/schemas/catalog/cases + 依赖锁定 | 类型、表指纹、案例split、词表恢复一致 |
| 2 | observation/rules/env（先接FakeBattleService） | 六步终局；非法动作；候选重排引用；等级/装备变更；空槽不误gather |
| 3 | battle_config/client/service/cache/vector_env | 合法实战；A→B→A；与独立进程一致；超时/坏响应/子进程退出不挂起；成功缓存命中与版本失效 |
| 4 | networks/policy/trainer | 前向与evaluate_actions的logProb/value一致；mask非法概率为0；候选重排等变；actor/critic参数都收到梯度；一次更新；模型保存加载 |
| 5 | baselines/evaluation/checkpoint | 同案例同seed；已知胜负fixture；无效样本不计败；latest不自动变best |
| 6 | callbacks/metrics/plotting/cli | loss对应正确更新；熵符号正确；缓存不计新增战斗；恢复训练后计数连续 |
| 7 | 30分钟端到端运行 | 预算、关闭子进程、最终评估/明确未完成标记、存档与报告均可用 |

测试中 FakeBattleService 放 tests 辅助代码，不成为另一套生产战斗实现。优先测试上述边界，不为简单字段访问器增加镜像实现测试。

## 17. 参考接口

- [SB3-Contrib MaskablePPO](https://sb3-contrib.readthedocs.io/en/master/modules/ppo_mask.html)：Dict观测、Discrete动作及mask-aware训练/评估；SubprocVecEnv要求环境自身实现action_masks。
- [Gymnasium Env](https://gymnasium.farama.org/api/env/)：reset、step、terminated/truncated和close契约。

接口依据2026-11-27查阅的官方文档；实施时锁定实际依赖版本，并针对自定义Policy的完整调用链做适配验证。

## 18. 首版交付记录（2026-11-27）

已实现 `Research/PVP/Script/` 全套训练闭环、默认配置、依赖锁、14 项测试及使用文档。MaskablePPO 使用 SB3-Contrib 的 rollout/GAE；项目负责领域环境、候选共享网络、模拟器接入、缓存、评估与持久化。FakeBattleService 只用于测试。

落地差异：

- 更新后的指标读取、checkpoint 与评估调度统一在 `PpoTrainingRunner`；callback 负责逐步预算检查，避免读取更新前的 loss。
- checkpoint 使用不可变 `update_*` 目录和原子 `latest.json/best.json` 指针，不替换非空目录。续训新建运行目录，保留来源模型。
- 固定模板基线明确为按 heroId 排序填充合法槽位；PowerGreedyPolicy 已有外部评分接口，默认 CLI 不启用未经验证的战力分。
- 额外实现有界 worker 通信，采样错误会抛至主进程并丢弃部分 rollout；修复强制结束后波次 FSM 残留导致下一局无法初始化的问题。
- rollout 每轮归档 NPZ，episode 按 worker 归档 JSONL；所有运行产物位于 out/BattleLab。
- `evaluate --split test` 使用预留测试集；训练中的 best 选择只使用 validation。

已验证：标准与 Audit Harness 编译；14 项测试通过；常驻 A→B→A 与独立进程一致；规则超时/保护性超限/非法站位后恢复；网络梯度、候选重排、mask、保存加载及优化器续训。最终两轮实战训练耗时约 19.4 秒，完成 1,536 次决策、256 场训练战斗，续训继续至第 3 轮、2,304 次决策。另一次 60 秒预算试跑在约 39.4 秒内完成 12 轮更新并收尾。

最终模型在 12 个独立测试案例上为 12/12，随机基线 10/12、固定模板 12/12；目前与固定模板持平，不能认定策略更优。仍待验收：Unity 正式客户端对拍、完整 30 分钟长跑、扩大案例与养成分布，以及跨上下文多 seed 的分组统计。首版不包含动态自博弈或默认战力贪心评分。

## 19. 扩大规模实测（2026-11-27）

已完成 5 个训练 seed（11/22/33/44/55），各 20 轮，共用 256/128/256 训练/验证/测试案例，固定 dataset_seed=20261127；初始养成及英雄池不变。新增 dataset_seed 将数据随机性与模型初始化/采样随机性分离，新增显式 run_dir 输出路由和独立实验记录。固定方案脚本为 `experiment_scale.py`，分析为 `analyze_scale.py`。

共 12,800 场训练 episode、12,631 次真实训练调用、169 次缓存命中、训练错误 0；测试集每组 9 个策略/随机重复共 11,520 次评估，全部完整。每次训练及独立测试总耗时约 123–242 秒。

best 测试胜率均值 99.06%（种子间标准差 0.76 个百分点），初始均值 78.05%，固定模板 97.66%；五组均改善初始模型。两组最终模型低于各自 best。相比固定模板的平均提升只有 1.41 个百分点，逐种子配对检验经五组 Holm 校正后均未达 0.05。

五个 best 在各自 256 个测试上下文中均只输出一种阵容，当前证据支持固定配队优化，尚未展示针对对手的条件化配队。下一阶段应增加对手难度、候选池和养成变化，并加入固定阵容搜索基线；本轮未改变这些分布，也未实施该扩展。

记录：[实验记录](../../../out/BattleLab/rl/实验记录.md)；[报告与曲线](../../../out/BattleLab/rl/results/_local/20261127_132343_scale_v1_analysis/report.md)。扩大案例测试已完成；Unity 对拍、完整 30 分钟长跑及多 seed 上下文分组评估仍待完成。
