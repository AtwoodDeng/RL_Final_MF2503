# Double DQN 与 QR-DQN（S20）实现规格

日期：2026-12-05。状态：**原型及后续修复已完成真实 Core 短训，正式对照待做**。本文保留原型记录。训练正确性、产物隔离、修复结果和回归状态以 [24_DoubleDQN与QRDQN修复实施规格](24_DoubleDQN与QRDQN修复实施规格.md) 为准。上位文档：[17_策略迭代V1总纲](17_策略迭代V1总纲与判别顺序.md)。

修订：2026-12-05 第二版。**不再参考或复用 `Research/PVP/DoubleDQN/` 的任何代码**，全部为 Level 原生实现。

## 0. 目标

在**同一观测、同一动作掩码、同一奖励、同一真实模拟**的前提下，为 Level 从零实现两个离策略算法并与 PPO 对照：

1. Masked Double DQN（最小可用版本）
2. QR-DQN（分位回归，32 分位）

S20 不宣称任何算法更强 —— 它负责让"哪个更强"这个问题第一次变得可测。

## 1. 目录隔离：独立顶层包 `offpolicy/`

Double DQN 与 QR-DQN **不放进 `level_challenge/`**，而是新建一个同级顶层包，与 PPO 线在文件系统层面完全分开。

```
Research/Level/Script/
    challenge.py            # 唯一根入口（test_script_layout.py:14 强制）
    level_challenge/        # PPO 线，本规格一个字节都不动
    offpolicy/              # ← 新增，本规格的全部实现
        __init__.py
        config.py           # 路径/预算/内存核算
        networks.py         # LevelQNetwork(K)
        replay.py           # 环形回放 + 变长轨迹 + 配额 + RNG
        agents.py           # DoubleDQN / QRDQN
        env_adapter.py      # 薄封装
        train.py
        evaluate.py
        report.py
        tests/
            test_networks.py
            test_replay.py
            test_agents.py
            test_isolation.py
    Train/ Audit/ Evaluate/ ...   # 与本规格无关
```

理由：`level_challenge/` 已有 `policy.py`（SB3）、`env.py`、`trainer.py` 三个 PPO 强耦合文件。把 DQN 塞进同一包，等于让"读一下 `policy.py` 借用点什么"成为顺手的事，而这正是前几版反复回到"复用 PVP / 复用 PPO"的根因。物理隔离比纪律约束可靠。

### 1.1 依赖边界

**允许的只读依赖**（必须是 import，不可复制代码）：

| 模块 | 用途 | 位置 |
|---|---|---|
| `level_challenge.contracts.encoder_for` | **唯一**观测入口，保证与 PPO 同一 encoder | `contracts.py:11` |
| `level_challenge.bridge.BattleBridge` | 真实模拟 | `bridge.py` |
| `level_challenge.decision_router.DecisionRouter` | host 路由 | `decision_router.py` |
| `level_challenge.reward_progress.ProgressReward` / `load_reward_config` | 奖励 | `reward_progress.py` |
| `level_challenge.records.Experiment` | 实验登记与源码归档 | `records.py:12` |
| `level_challenge.config` 的 `REPO/OUT/read_json/write_json/file_hash/runtime_hash/digest/artifact_path` | 纯工具 | `config.py` |

**禁止的依赖**（`test_isolation.py` 机器校验，见 §1.2）：

| 禁止 | 原因 |
|---|---|
| `level_challenge.policy` | SB3 `MaskableActorCriticPolicy` |
| `level_challenge.env.LevelEnv` | 其 `reset()` 在无受控决策时抛异常、`step()` 自动返回空观测，语义是 on-policy 单局；DQN 需要"不做自动 reset + 保留终局观测"，直接复用会扭曲两者 |
| `level_challenge.trainer` | PPO 训练循环 |
| `Train.*` | `RecordedPPO(MaskablePPO)` 等 |
| `stable_baselines3` / `sb3_contrib` | 完全不用 |
| `Research/PVP/**` | 见 §1.3 |
| `level_challenge.networks_minimal_events` | 见 §4.1：`LevelQNetwork` 自行定义，不 import |

### 1.2 隔离必须是机器可验证的

`offpolicy/tests/test_isolation.py` 做两件事，缺一不算通过：

1. **静态**：AST 解析 `offpolicy/` 下每个 `.py` 的 import 节点，断言
   - 无 `stable_baselines3` / `sb3_contrib`
   - 无上表"禁止"列中的任何模块（含相对 import 与 `from X import Y` 的模块部分）
   - 允许的 `level_challenge.*` 导入**逐个在白名单里**，出现白名单外的即失败
2. **运行时**：子进程里先安装一个 `sys.meta_path` 钩子，令任何 `import stable_baselines3` / `sb3_contrib` / `level_challenge.policy` / `level_challenge.env` 立即抛 `ImportError`，再 `import offpolicy`、构造 `LevelQNetwork`、跑一次 `forward`。全部成功才算"真的不依赖 PPO"。

第 2 条是真正的保证：只要有人偷偷加回一个 SB3 导入，测试立刻红。

### 1.3 不得复用 PVP

`Research/PVP/DoubleDQN/` 不 import、不复制、也不作设计参照。PVP 的每处设计都绑定"固定 6 步 / 12 候选 / 多 worker / 100k 回放"，而 Level 是变长回合、2–3 候选、单环境、观测 48.8 KiB/步，四条全不同。

### 1.4 与仓库既有契约的集成

两个必须处理的既有约束（已核实，不是推测）：

1. **冻结白名单。** `Prepare/finalize_suite_original.py` 的 `source_paths` 用显式目录元组
   `('', 'level_challenge', 'Train', 'Prepare', 'Audit', 'Evaluate', 'Verify', 'Calibration', 'Report')`
   收集源码。**不把 `'offpolicy'` 加进这个元组，冻结包里就不会包含 DQN 源码**，实验一旦冻结就无法复现。因此本规格允许**唯一一处对既有文件的改动**：在该元组里追加字符串 `'offpolicy'`。这是纯增量，不改变任何既有文件的行号语义或行为。
2. **根目录只允许 `challenge.py`。** `tests/test_script_layout.py:14` 断言 `ROOT.glob('*.py') == ['challenge.py']`。因此 `offpolicy` 必须是**目录**，不能是根目录下的 `.py`。
3. **`script_layout.json` 不改。** 该文件只登记"旧根路径 → 实现路径"的转发映射，`legacyRootEntrypoints: false`；`offpolicy` 是新功能而非迁移，无需登记。

其余原则：

| 原则 | 含义 |
|---|---|
| 不加依赖 | 只用现有 `torch` / `numpy` / `gymnasium`，`requirements.lock.txt` 一个字节不动 |
| 不碰 PPO 线 | `policy.py` / `env.py` / `Train/trainer.py` 保持原样 |
| 输出隔离 | 产物只写 `out/BattleLab/level_challenge/offpolicy/`，绝不写入既有 `results/_local/` |
| 不复用 SB3 | 不用 `stable_baselines3` 的 `DQN` / replay / callback |
| 自己适配 Level | 变长回合、单环境子进程 bridge、host 路由、技术异常不入池、`γ=1`、按字节预算的回放 |

## 2. 与 PPO 的共同契约（四算法共享）

| 契约 | 规定 | 来源 |
|---|---|---|
| 观测 | 唯一来源 `contracts.encoder_for(config, schema)`，与 PPO 逐字节同一 encoder | `contracts.py:11` |
| 动作 | `Discrete(3)` + 每步 `obs['mask']` | `env.py:15` |
| 有效候选取值 | 只用 `mask` 为真的候选；非法候选的数据不得影响 Q | `observation_minimal_events.py:50` |
| 折扣 | `γ = 1`（奖励契约强制，非可选） | `reward_progress.py:30-31` |
| 奖励 | `ProgressReward`，默认 `r0` | `reward_progress.py:57` |
| host 路由 | `DecisionRouter` 的 host 决策**不进入样本**（不是学习者动作） | `decision_router.py:33-37` |
| 终止 | `message['type'] == 'terminal'` 才算 `done`；**没有 truncation** | `env.py:41` |
| 技术异常 | 整局不入池、不伪装成战败 | 总纲约束 4 |
| 审计 | 算法不改观测契约，**复用既有 `signalAudit`** | 总纲 §5 |

## 3. 关键语义：r0 + γ=1 下，Q 就是 P(win)

这一条决定了整个设计的形状，必须先说清。

`r0` 奖励是稀疏终局奖励（通关 1、战败 0），`γ = 1` 被奖励契约强制。于是对任意状态-动作：

```
Q(s, a) = E[ Σ γ^t r_t | s, a ] = E[ 终局 winFlag | s, a ] = P(win | s, a)
```

**Double DQN 在 r0 下学的就是"选 a 之后通关的概率"，不是抽象的折扣回报。** 三个直接后果：

1. Q 有天然语义上界 `[0, 1]`，可用于诊断（Q > 1 或 < 0 说明实现有 bug）。
2. QR-DQN 的分位均值同样落在 `[0,1]`，它和 S19 的价值回归 `V̂(s) → P(win)` **是同一个数学目标**，只是条件不同（`Q(s,a)` vs `V(s)`）。蒸馏因此不需要额外桥接。
3. 若之后启用 `r1`/`r2`（非稀疏奖励），上述语义失效，**必须重新标定 Q 的期望范围**，不能沿用 `[0,1]` 断言。

## 4. 网络

### 4.1 结构

`LevelQNetwork`，从零定义，输入为 encoder 产出的 obs dict：

```
team      : 6×8 emb + 6×1 level   ─┐
                                    ├─► Linear(54, 128) → Tanh  = context_vec
context   : 36                    ─┘
banked    : (12, W)               ──► 池化 65 ──┘（并入 context 输入）

effects   : (3, 23, W)            ──► 共享 effect 编码 Linear(W,64) → Tanh → mask 池化 = 65
candidates: (3, 45)               ──┘

card      : Linear(45+65, 128) → Tanh                      = card_vec (3,128)
score     : Linear(128+128, 128) → Tanh → Linear(128, K)   = Q(s,·)     (3, K)
```

- `K = 1` 为 Double DQN，`K = 32` 为 QR-DQN。**两者只差最后一层宽度，其余逐层相同**，因此算法对照不受容量差异污染。
- 不需要 value 头（DQN 不用 critic；QR-DQN 的价值由分位均值给出）。
- 池化必须除以 mask 和，且非法候选的 effects 不得进入池化（沿用 `observation_minimal_events.py:50` 的约定）。

### 4.2 参数化

| 项 | Double DQN | QR-DQN |
|---|---|---|
| 最后一层 | `Linear(128, 1)` | `Linear(128, 32)` |
| 参数量 | 126,634 − 33,025（PPO value 头）= 93,609 | 93,609 + 3,999 = 97,608 |

QR-DQN 的增量 `3,999 = (128×32 + 32) − (128×1 + 1)`，即最后一层换宽度的净增（含偏置）。

PPO 臂 126,634 含 `value` 头 33,025。DQN 没有 critic，因此**参数量天然小于 PPO**。这是正确的比较：DQN 不需要值函数，不应该被要求付出同等容量。

### 4.3 等价性断言（单测）

`LevelQNetwork` 自行定义每一层，**不 import `MinimalEventsNetwork`**（见 §1.1）。但"结构等价"不能只靠肉眼，必须是可执行的断言。`offpolicy/tests/test_networks.py` 要求：

- **结构快照比对**：分别实例化 `LevelQNetwork(K=1)` 与 `MinimalEventsNetwork(space, 'minimal_events_embedding')`，把两者的 `named_parameters()` 收集成 `{name → shape}` 字典，断言**共享层逐名逐 shape 相等**（`team / effect / card / context / score[0]`）。
  - 这是**测试**里对 PPO 网络的唯一接触点，只读、只比对 shape，不参与任何训练或推理路径。
  - 命名差异用显式映射表处理，映射表本身写进测试文件，变更时必须人工复核。
- **前向形状**：同一 obs 输入，`LevelQNetwork(K=1)` 输出 `(B,3,1)`；`K=32` 输出 `(B,3,32)`。
- **不做数值相等断言**：初始化不同，数值必然不同；本测试只保证结构与容量对齐，避免"看起来一样"的错觉。
- **反证**：故意把 `card` 层宽度改成 129，断言测试失败 —— 证明这条测试真的有约束力，而不是恒真。

## 5. Masked Double DQN

### 5.1 目标

```
a* = argmax_{a : mask(s')_a = true} Q_online(s', a)
y  = r + γ · Q_target(s', a*) · (1 − done)
```

三条硬性规定（都是 Level 上真实会踩的坑）：

1. **`a*` 只在合法动作中取。** 非法动作的 Q 不参与 argmax。
2. **`Q_target(s', a*)` 也在合法动作上评估。** 若 `s'` 无合法动作 → 抛异常，不静默置 0。
3. **`done = true` 时不 bootstrap**，且**不得对终局空观测调用任何 `max`**。Level 终局时 `env.py:42` 返回 `encoder.empty()`，对全零观测做 max 会得到无意义的 Q。

### 5.2 损失与优化

| 项 | 值 | 说明 |
|---|---|---|
| 损失 | Huber (`smooth_l1`, β=1) | 对 Q∈[0,1] 的尺度合适 |
| batch | 256 | |
| 学习率 | 3e-4 | 与 PPO 臂同值，便于对照 |
| 梯度裁剪 | 10 | |
| 目标同步 | 硬同步，每 500 次更新 | 见 §8 的推导 |
| 预热 | ≥ 5,000 transitions 后才开始更新 | Level 单局 14–36 步，按 transition 计而非按局计 |
| 双网络 | `online` / `target` 两套完整参数，`target` 只在同步时从 `online` 复制 | |

## 6. QR-DQN

### 6.1 输出与分位

- `K = 32`，分位中心点 `τ_i = (i + 0.5) / N`，`i = 0..31`
- 输出 `(B, 3, 32)`

### 6.2 目标与损失

```
a*  = argmax_a mean_j θ_online(s', a)_j          # 选择用在线网络
ŷ_i = r + γ · θ_target(s', a*)_i · (1 − done)    # 评估用目标网络
```

保持 Double DQN 的解耦：**选择用在线、评估用目标**。

损失为 quantile Huber（Dabney 等 2018）：

```
δ_i       = ŷ_i − θ(s,a)_i
ρ_κ^τ(δ)  = |τ − 1{δ < 0}| · Huber_κ(δ) / κ,   κ = 1.0
L         = mean_i ρ_κ^{τ_i}(δ_i)
```

同样遵守 §5.1 的三条硬性规定。

### 6.3 价值导出

```
V̂(s) = mean_j θ(s, a*)_j
```

按 §3 的语义，这就是"在该状态按最优候选行动后的通关概率"，直接对接 S19。

## 7. 回放缓冲区（Level 原生，含内存硬约束）

### 7.1 先算内存，再定容量

这是原设计最容易踩死的地方。V4 观测 `rawScalars = 12,498`（审查 10.1 已逐项对齐：`effects` 3×23×152 = 10,488、`banked` 12×152 = 1,824、其余 186）。float32 下**单条 transition 的观测约 48.8 KiB**。

| 容量（transitions） | 只存 `obs` | 若同时存 `next_obs` |
|---:|---:|---:|
| 1,000 | 48.8 MiB | 97.6 MiB |
| 5,000 | 238 MiB | 477 MiB |
| 20,000（**默认**） | 953 MiB | 1.86 GiB |
| 50,000 | 2.33 GiB | 4.66 GiB |
| 200,000 | 9.31 GiB | 18.6 GiB |

因此三条设计决定：

1. **默认容量 20,000，按字节预算配置，不按条数拍脑袋。** 配置项为 `replayBytes`（默认 1 GiB），实际容量由 `floor(replayBytes / bytesPerTransition)` 推出并写入 manifest。
2. **绝不存 `next_obs`。** 一条轨迹顺序写入，第 `t` 条的下一状态就是第 `t+1` 条；`done` 时无下一状态。这样直接砍半。采样时若抽到 `t+1` 已被环形覆盖，该样本作废重抽。
3. **可选压缩（默认关，先不做）**：`effects` 的真实行数远小于容量 23，只存有效行可压到约 10%。列为后续优化，不在 V1 实施。

### 7.2 结构

| 项 | 规定 |
|---|---|
| 存储 | 单块预分配 `float32` tensor，按容量切片；不做 list-of-dict |
| 每条 | `obs`（拼接后的各块）、`action:int8`、`reward:float32`、`done:bool`、`mask:bool[3]`、`nextMask:bool[3]`、`episodeId:int32`、`t:int16` |
| 变长回合 | 一局 `n` 步顺序写入，最后一条 `done=True`；不同局长短混存 |
| 采样 | 均匀随机，batch 256；越界样本重抽 |
| 异常 | 技术失败 / 截断 / 不完整批次的轨迹**整局回滚**（写入前先缓存整局，确认正常终止才提交） |
| RNG | python / numpy / torch 三个状态随 checkpoint 存取 |

### 7.3 重复轨迹配额

Level 环境确定性：同一 `(team, seed)` 反复跑得到完全相同的轨迹。若直接反复采样，回放会被少数实例填满，DQN 会记住它们。

- 回放按 `(stageId, teamId, seed)` 记录实例键。
- 同一实例键的轨迹在回放中最多保留 `K=3` 条（可配置），超出时丢弃最旧。
- 每轮训练日程遍历完所有实例后**重新洗牌种子**，而不是重复同一批。

## 8. 采样与更新节奏

- 每次真实模拟产生 1 条 transition（host 路由步不计）。
- 预热满 5,000 条后，每新增 1 条 transition 做 1 次更新（batch 256）。
- 目标网络硬同步每 500 次更新：在默认 20,000 容量下，500 次更新 ≈ 见过 128,000 个样本 ≈ 6.4 遍池，与池规模匹配。
- 采样与更新串行（单进程 CPU），不做异步，避免引入不确定性。

## 9. 探索

- `ε`-greedy，**只在合法动作上**贪心或随机。
- `ε` 从 1.0 线性降到 0.05，跨度 50,000 个决策步（可配置），按**训练决策步**衰减，不按局数 —— Level 单局 14–36 步，按局会让长短关失衡。
- 评估一律 `ε = 0`。
- 探索用的随机数来自独立的 `numpy` RNG，与回放、网络初始化分离，三者状态分别保存。

## 10. Checkpoint

自带格式，与 SB3 zip 互不兼容（双向明确报错）：

```
<run>/checkpoints/step_<N>/
    online.pt          # state_dict
    target.pt          # state_dict
    optimizer.pt
    rng.json           # python / numpy / torch / explore 四个状态
    replay.npz         # obs / action / reward / done / mask / 键（可选，--no-replay 关闭）
    manifest.json
```

`manifest.json` 与 `Train/trainer.py:134` 同构校验，字段：`task / obsVersion / representation / schemaFingerprint / runtimeHash / snapshotManifestHash / configIdentities / seedSplits / algo / hyperparams / replayCapacity / replayBytes`。resume 前要求**全等**，否则拒绝。

保存点只在完整采样批次或梯度更新边界；`trainer.py:169-172` 的"绝不把部分收集的无效 rollout 存成可恢复检查点"同样适用。

## 11. 实验矩阵

每臂同一 runtime / data snapshot / case 列表 / 队伍集 / R0 奖励 / ≥5 model seed。**按同等真实模拟量（决策步）比较，不按更新次数**（「04计划」§7）。

| 臂 | 算法 | 观测 | 目的 | 前置 |
|---|---|---|---|---|
| A0 | PPO | V4 base | 现状基线 | 已有 |
| A1 | PPO | v9-RH | 观测收益 | S18 |
| B0 | Double DQN | V4 base | **先跑通** | 无 |
| B1 | Double DQN | v9-RH | 观测 × 算法 | S18 |
| C0 | QR-DQN (K=32) | V4 base | 分布价值 | 无 |
| C1 | QR-DQN (K=32) | v9-RH | 分布价值 × 观测 | S18 |
| D | CEM（线性打分器，≤500 参数） | v9-RH | **策略复杂度探针** | 无 |
| E | 启发式打分器 | 无 | **给出分母**，0 训练，400 局≈70 s | 已有技能库 |

D 与 E 可以先跑：它们的作用是给"PPO 的 31% 到底算好还是差"一个参照系。若 E 就接近 PPO，主矩阵的边际价值需要重新论证。

## 12. 预算

先实测再定预算（审查 §9：现有成本都是总秒数除以局数得到的平均值，没有区分"含战斗的局"与"开局即终局的局"）。

已知口径：一局 ≈ 0.17 s ≈ 21,000 局/小时/单进程；单步 ≈ 11 ms；V4 网络 CPU 单线程。

**前置动作**：实施第一步做 100 步实测（采样耗时、单次更新耗时、每步 transition 数、每条 transition 字节数），写进 `analysis/cost_probe.json`，再据此定各臂步数。不允许先定 100,000 步再倒推。

评估预算削减（针对审查 3.3 的"评估 3× 训练"）：只在 **0 / 50% / 100%** 三点评估；每点用固定 case 列表；测试集只在最终冻结后跑一次。

## 13. 验收

实现阶段（无真实战斗的单元测试优先）：

| 项 | 要求 |
|---|---|
| **隔离** | §1.2 两条全过：静态 AST 无禁止依赖，运行时阻断 `stable_baselines3`/`sb3_contrib`/`level_challenge.policy`/`level_challenge.env` 后 `import offpolicy` 仍可用 |
| 结构等价 | §4.3 全部断言（含反证） |
| mask 贯穿 | argmax、target 评估、探索三处都只用合法动作；构造"非法动作 Q 极大"的用例，断言不被选中 |
| 无合法动作 | 非终局全零 mask → 抛异常，不静默 |
| 终局 | `done=True` 时目标严格等于 `r`；对终局空观测调用 max 应不可达 |
| Q 值域 | r0 下 Q 与分位均值落在 `[0,1]`（允许数值误差 `1e-6`），越界即失败 |
| 变长 | 同一 batch 混 14 步局与 36 步局，采样/拼接/TD 计算正确 |
| 环形覆盖 | 写满后覆盖最旧；抽到被覆盖的 `t+1` 时正确作废重抽 |
| 重复配额 | 同一实例键超过 K 条时丢弃最旧 |
| 置换等变 | 打乱候选顺序，Q 值与分位随之等变 |
| 内存 | 实测 `replayBytes / 容量` 与 §7.1 的 48.8 KiB 相符（±5%） |
| checkpoint | 保存→加载→再跑 10 步，与不中断继续 10 步逐位一致（含四个 RNG 状态） |
| 互斥 | `MaskablePPO.load` 读不了 DQN 存档，反之亦然；两种失败都要明确报错 |
| 恒等性 | 每臂报告 0 步基线（≥5 seed），作为噪声地板 |

实验阶段（有真实战斗）：

| 项 | 要求 |
|---|---|
| 配对口径 | 同一 case 列表逐局差分 + cluster bootstrap，不并列总数 |
| 三划分 | 训练/验证/测试互斥；测试集不参与选择 |
| 指标齐全 | 通关率、配对差值、CI、技术失败率、截断率 |
| 成本可比 | 同等决策步下的成绩 + 各自达到该成绩所需墙钟 |
| 负向保留 | 任一算法若显著更差，记录为负向证据，不改判 |

## 14. 文件改动清单

### 14.1 新增（全部在 `offpolicy/` 内）

| 文件 | 内容 |
|---|---|
| `offpolicy/__init__.py` | 包声明；`ALGO_VERSIONS` 常量 |
| `offpolicy/config.py` | 路径（`OUT/offpolicy`）、预算、内存核算、hyperparam 默认值 |
| `offpolicy/networks.py` | `LevelQNetwork(K)`，§4 全部 |
| `offpolicy/replay.py` | 预分配环形回放、变长轨迹提交/回滚、实例配额、RNG 持久化 |
| `offpolicy/agents.py` | `DoubleDQN` / `QRDQN`：`select_action` / `update` / `predict_value` / `save` / `load` |
| `offpolicy/env_adapter.py` | 薄封装：不做自动 reset，返回终局观测 |
| `offpolicy/train.py` | 训练入口（`--algo double_dqn\|qr_dqn`，`--dry-run` 只做契约检查与内存核算） |
| `offpolicy/evaluate.py` | 独立评估，口径与 `trainer.evaluate_model` 一致（`ε=0` + mask） |
| `offpolicy/report.py` | 学习曲线、TD loss、ε、配对差值 |
| `offpolicy/tests/test_networks.py` | §4.3 结构等价 + 反证 |
| `offpolicy/tests/test_replay.py` | §13 环形覆盖、变长、配额、内存 |
| `offpolicy/tests/test_agents.py` | §13 其余断言（mask/终局/Q 值域/checkpoint/互斥） |
| `offpolicy/tests/test_isolation.py` | §1.2 静态 AST + 运行时 import 钩子 |

### 14.2 既有文件的唯一改动

| 文件 | 改动 | 理由 |
|---|---|---|
| `Prepare/finalize_suite_original.py` | `source_paths` 的目录元组追加 `'offpolicy'` | 否则冻结包不含 DQN 源码，实验无法复现（§1.4-1） |

这是纯增量改动：只往元组里加一个字符串，不改变任何既有文件的收集逻辑或行号语义。

### 14.3 不得改动

`level_challenge/policy.py`、`level_challenge/env.py`、`level_challenge/trainer.py`、`Train/*.py`、任何 `Harness/*.cs`、`requirements.lock.txt`、`configs/script_layout.json`、`challenge.py`、`Research/PVP/` 下任何文件。

### 14.4 回归要求

改完 `finalize_suite_original.py` 后必须跑：

```powershell
$env:PYTHONPATH='Research/Level/Script'
out/BattleLab/rl/.venv/Scripts/python.exe -B -m pytest Research/Level/Script/tests -q -p no:cacheprovider
```

`test_script_layout.py` 的三项必须全绿，特别是 `test_root_contains_only_unified_python_entrypoint`（根目录仍只有 `challenge.py`）与 `test_frozen_sources_resolve_without_falling_back_to_live_code`（冻结源码可解析）。

## 15. 与 S18 / S19 的接口

由于 S20 位于独立的 `offpolicy/` 包，跨模块接口**一律走数据契约，不走 Python import**，避免出现 `level_challenge ↔ offpolicy` 的循环依赖。

| 依赖 | 方向 | 传递方式 | 内容 |
|---|---|---|---|
| S18 → S20 | 输入 | import（允许清单内） | 通过 `contracts.encoder_for` 获取 `v9-RH` encoder；B1/C1 臂需要 |
| S20 → S19 | 输出 | **checkpoint 文件 + 函数签名** | `manifest.json` 声明 `algo` / `networkVersion` / `quantiles`；`offpolicy.agents.QRDQN.load_offline(path)` 返回可调用对象，`predict_value(obs) -> float = mean_j θ(s,a*)_j` |
| S19 → S20 | 输入 | **权重文件**（可选，默认关） | 用 `V̂` 的 `state_dict` 初始化 `score` 头最后一层；文件不存在则跳过，不报错 |
| 共同 | 数据 | 文件 | 总纲 §4 的紧凑决策日志，供离线诊断与冷启动 |

三条规定：

1. **S19 不得 import `offpolicy`。** 它只接收一个"路径 + 已加载的可调用对象"，以便 S19 在没有 `offpolicy` 的环境里仍能独立跑。
2. **`offpolicy` 不得 import S19 的模块。** 可选的 `V̂` 初始化通过路径注入完成。
3. **所有接口都是新增函数**，不允许改动既有签名。按 §3 的语义，S20 与 S19 在 r0 下估计的是同一个量，蒸馏不需要额外桥接层。

## 16. 实施顺序

已完成项（按依赖顺序）：

1. ✅ `offpolicy/config.py` + `networks.py` + `replay.py` + `agents.py`
2. ✅ `offpolicy/tests/` 四项全绿（`test_isolation.py` 一开始真的红过：它抓到 `DoubleDDNAgent` 拼写错误与 `_to_tensor` 缺 mask，证明有约束力）
3. ✅ `offpolicy/env_adapter.py` + `train.py`，`--dry-run` 通过
4. ⏸ 100 步成本实测 → `cost_probe.json`（尚未写；先用 60 步实跑验证了链路）
5. ✅ `evaluate.py`（`report.py` 未写）
6. ✅ `finalize_suite_original.py` 已加 `offpolicy` 并验证收集到 8 个模块
7. ✅ B0（double_dqn）与 C0（qr_dqn）均真实跑通

待办：`report.py`、成本实测、B1/C1（接 S18 的 v9-RH）、五臂对照矩阵。

## 17. 实现记录：与设计不符之处（必须保留）

实施中偏离或修正了设计，逐条记录，不允许静默：

### 17.1 `Q ∈ [0,1]` 不是初始不变量

第 3 节称"r0 + γ=1 下 Q 就是 P(win)，有天然值域 [0,1]"。**实测否证了把它当作网络输出不变量**：未训练的 `score` 头输出 −0.14 … 0.02（`double_dqn`）与 −0.013 … 0.0003（`qr_dqn`），TD 目标在初始化时也会越界。

`[0,1]` 是**Bellman 算子的不动点性质**，不是每步都成立的界。因此：

- 删除原 `test_predicted_value_stays_in_unit_interval_at_init`（它断言的东西是错的）。
- 改为 `test_q_converges_to_known_win_probability`：构造"全部即时终局、reward=1"的批次，训练 600 次更新后断言 Q 收敛到 ≈1。这才是对 TD 目标正确性的真实检验。两算法均通过。

### 17.2 `predict_value` 的语义

`predict_value(obs)` 返回**最优合法候选**的分位均值，即 `V(s) = max_a Q(s,a)`。这是 S19 需要的量（`P(win)` 的下界估计），与 PPO critic 的 `V(s)` 同义。

### 17.3 快照解析：不能用 `DataTables/current.json`

`current.json` 指向最新部署的 bytes（`20261204_113242_52f9fe7f`），其 `sha256` **不匹配** V4 registry 的 `dataFingerprint`，`validate_bridge` 会 fail-closed。

正确做法（已在 `train.resolve_snapshot` / `evaluate.resolve_snapshot` 实现）：按 registry 的 `dataFingerprint` 扫描 `results/_local/*/config/data_*` 的 `manifest.json` 找匹配项。这保证跑的就是 V4 契约冻结的那份数据。

### 17.4 Schema 由 `create_schema` 确定性重建

`stage66/schema.json` 是旧的 v2 schema（`level_structured_v2`），不含 `representation`。V4 schema 改为调用 `create_schema(representation)` 重建 —— 它对冻结 registry 做哈希，结果与训练时记录逐字节一致。

### 17.5 `_to_tensor` 与 mask

`ReplayBuffer` 把 `mask` 存独立列，因此解扁平化后的观测 dict **不含 `mask`**。`BaseAgent._to_tensor` 允许 `mask` 缺失；`update` 从 batch 的 `mask`/`next_mask` 列单独取。这是内存设计（不重复存 mask）带来的接口细节。

### 17.6 空 mask 在终局路径上不可达

`masked_argmax` 对空 mask 抛 `ValueError`。终局时 `done=True` 走不 bootstrap 分支，不会触碰空观测的 max —— 由 `test_update_rejects_empty_next_mask` 与 `test_terminal_target_equals_reward` 双向覆盖。

### 17.7 实测规模

| 算法 | 参数量 | 1 GiB 回放容量 | 单条 transition |
|---|---:|---:|---:|
| double_dqn | 93,609 | 21,478 | 49,992 B（48.8 KiB） |
| qr_dqn (K=32) | 97,608 | 同上 | 同上 |
| PPO 基线 | 126,634 | — | — |

与 §4.2、§7.1 的估算完全一致。

### 17.8 测试与实跑证据

- `offpolicy/tests` 共 **51 项通过**（isolation 4 / networks 8 / replay 16 / agents 23）。
- 真实战斗训练：`double_dqn` 与 `qr_dqn` 各跑 60 步预算，均 3 局 71 步、1 胜、0 中止，checkpoint 落盘。
- checkpoint 重载：两算法均能 `load_state_dict` 后前向，shape 分别为 `(2,3,1)` 与 `(2,3,32)`。
- 真实评估：`evaluate.py` 对未训练 checkpoint 跑 2 局，全链路（bridge→router→reward→terminal）无异常。
