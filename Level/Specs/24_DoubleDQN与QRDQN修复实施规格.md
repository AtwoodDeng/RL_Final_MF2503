# S20 Double DQN 与 QR-DQN 修复实施规格

日期 2026-12-06。状态 **F1–F5 已实施，B0/C0 已通过真实 Core 短训**。Level 全量回归仍有既有问题，见下方实施记录。本文优先适用于 S20 的训练正确性、产物隔离及验收条款。原有 71 个决策步的实跑和 51 项单测作为历史记录保留。[S20 原规格](20_DoubleDQN与QRDQN实现规格.md)

## 实施记录

- 关卡 664111，V4 embedding、R0、训练种子 `12345,23456,34567`，预热和 batch 均为 16，回放预算 8 MiB。两个算法各完成 3 局、108 个受控决策和 93 次梯度更新，技术失败 0。整局边界产生 8 步超量。每条回放 50,009 字节，167 槽数组合计 8,351,503 字节。[Double DQN 成本实测](../../../out/BattleLab/level_challenge/offpolicy/20261206_022210_734809_train_3fa6c460/analysis/cost_probe.json) · [QR-DQN 成本实测](../../../out/BattleLab/level_challenge/offpolicy/20261206_022218_491099_train_ded1c5e0/analysis/cost_probe.json)
- 两个 checkpoint 分别在验证种子 `87654` 上完成 1 局贪心评估。QR-DQN 从 108 步、93 次更新续跑到 129 步、114 次更新，与相同输入的不中断对照逐位比对通过。比对覆盖模型、优化器、回放、RNG 和日程。[续训结果](../../../out/BattleLab/level_challenge/offpolicy/20261206_022259_552054_train_bd6c62e2/analysis/result.json) · [不中断对照](../../../out/BattleLab/level_challenge/offpolicy/20261206_022409_184036_train_4608f78c/analysis/result.json)
- offpolicy 107 项通过。Level 合并回归共 426 项通过、2 项失败，另有 1 个标定测试文件因当前环境缺少 `openpyxl` 未收集。失败项为串行生成器漏掉 `663301`、V3 环境测试仍断言旧 R0 默认奖励（实值 `0.7`）。[入口布局测试](../Script/tests/test_script_layout.py#L17) · [V3 奖励测试](../Script/tests/test_v3.py#L74)

## 1. 实施范围

- 在 `Research/Level/Script/offpolicy/` 原地修复。该包与 `level_challenge/` 同级，Double DQN 与 QR-DQN 共用 offpolicy 的训练入口、回放和基础网络。训练与评估共用现有观测编码器、真实模拟桥、决策路由及奖励实现。
- 代码与测试的改动范围为 `offpolicy/`。隔离测试覆盖生产模块及训练、评估入口，PPO 网络的 shape 对照仅在测试中进行。沿用 S20 对 SB3、PPO 训练模块及 PVP 代码的依赖限制。冻结入口已有 offpolicy 目录项，可覆盖本批新增的顶层模块。[冻结入口](../Script/Prepare/finalize_suite_original.py#L79)
- 本批验收覆盖 B0/C0，使用 V4 base 观测、显式 `r0`、`γ=1`。项目默认奖励已切换为 R3，训练与评估须显式选择同一份 R0 契约并写入指纹。含 `state_extra`、`persistent_effects`、`skill_reference`、`progress_extra` 等额外块的观测配置在构建网络前报错。B1/C1、S19 离线价值接口、R3、PER 和正式对照矩阵按各自规格安排。[R3 规格](23_R3波次势函数奖励实现规格.md)

## 2. 修复项

| 编号 | 任务 | 主要改动 |
|---|---|---|
| F1 | 修正 QR 损失及 TD 边界 | [agents.py](../Script/offpolicy/agents.py)、[test_agents.py](../Script/offpolicy/tests/test_agents.py) |
| F2 | 修正回放淘汰、索引和字节预算 | [replay.py](../Script/offpolicy/replay.py)、[config.py](../Script/offpolicy/config.py)、[test_replay.py](../Script/offpolicy/tests/test_replay.py) |
| F3 | 有限更新、调度及异常处理 | [train.py](../Script/offpolicy/train.py)、[env_adapter.py](../Script/offpolicy/env_adapter.py)及训练循环测试 |
| F4 | 版本化 checkpoint、恢复及评估核验 | 训练、评估入口及 offpolicy 内的 checkpoint 模块与测试 |
| F5 | 运行产物隔离及观测准入 | offpolicy 内的记录器、配置与入口测试 |

### F1 分位损失与目标

对每条非终局样本，先在 `next_mask` 中用在线网络的分位均值选动作，再取目标网络该动作的全部分位。终局样本直接将奖励广播到全部目标分位。Double DQN 使用标量 Q 和现有 Huber（β=1）。终局样本跳过下一状态网络，两种算法对非终局空 mask 均报错。训练更新须校验当前动作在当前 mask 内。

QR-DQN 使用 32 个分位。对预测分位 `i` 与目标样本 `j` 全部配对，归约采用**对目标分位取均值、对预测分位求和、对 batch 取均值**，保留现有实现的归约尺度。

```text
τ_i = (i + 0.5) / K
δ[b,i,j] = target[b,j] - prediction[b,i]
ρ[b,i,j] = abs(τ_i - I(δ[b,i,j] < 0)) * Huber_κ(δ[b,i,j]) / κ
L = mean_b(sum_i(mean_j(ρ[b,i,j])))
```

`τ` 广播形状为 `(1, K, 1)`，默认 `κ=1`，配置要求 `κ>0`。手算例 `pred=[0,0]`、`target=[0,1]`、`τ=[.25,.75]` 在 `κ=1` 时损失为 `0.25`，在 `κ=0.5` 时为 `0.375`。

V4 效果池化沿用 PPO 网络的 `sum(effect * rowMask)`，并拼接有效行数。候选编码逐项独立，合法动作的 Q 对非法候选数据不敏感。R0 下真实策略价值的取值范围是 `[0,1]`，网络近似值的越界情况作为诊断，验收检查已知回报上的收敛与数值稳定性。`predict_value` 返回最大合法动作的估计 Q（QR 取分位均值），该估计没有概率下界保证。PPO critic 估计其策略的状态价值。[PPO 池化实现](../Script/level_challenge/networks_minimal_events.py#L49)

### F2 回放与容量

- 以 `(stageId, teamId, seed)` 标识实例。配置有稳定队伍 ID 时使用该 ID，否则对固定队伍输入计算稳定指纹。整局正常结束后提交，验证长度、形状、动作、终局标志及连续性，再改变缓冲区。空轨迹以及大于整个缓冲区容量的轨迹不提交。
- 同实例最多保留最新 K 条（默认 3）。新增第 K+1 条前使该实例最老轨迹的剩余槽位全部失效。环形写入覆盖槽位时同步回收轨迹引用，最后一个有效槽位消失时从配额索引移除。对其他轨迹的普通环形覆盖可保留仍连续的后缀。
- 仅存 `obs`，用 `episodeId` 与步序验证相邻槽的后继。只从有效槽和后继完整的非终局槽均匀采样。终局槽单独有效。预热和 batch 就绪检查按可采样条数计算。
- 根据实际 encoder 布局和定长列的 dtype 核算容量，计入动作、奖励、两个 mask、终局、轨迹及步序标识和有效位等列。预分配的回放数组总字节数须小于等于 `replayBytes`。另外报告可变索引、暂存整局及采样批次的内存开销。manifest 记录每条字节数、预算及容量。容量低于 `max(warmup, batchSize)` 时启动报错。

### F3 调度和技术失败

- 每局完整提交后更新。令 `T = max(warmup, batchSize)`，`n` 为本局新增且提交后可采样的条数，`m` 为提交后仍可采样的旧条数。若 `m+n < T`，更新 0 次。否则更新 `min(n, m+n-T+1)` 次，达到门槛的那条计 1 次。此口径也适用于淘汰后重新达到门槛的情况。训练入口按本局额度更新，结束后开下一局。目标网络每 500 次梯度更新硬同步。
- 用稳定阵容 ID 与波次种子组成明确训练 case 列表，完整遍历一轮后按独立日程 RNG 洗牌，保存当前顺序及游标。启动时输出单轮实例数、预热容量及预热可达性估算。为未达预热的运行报告 `updates=0`，并用有上限的总开局次数约束连续中止、无受控决策或长期零进展的情况。
- ε 以已完成的有效训练决策计数加本局受控决策索引计算。训练日程、探索、replay 各自使用独立 RNG。host 决策从样本与预算中排除。技术失败整局丢弃，记录原因和已消耗决策量。正常零受控决策局保留其真实输赢统计，入池条数为 0。超时、截断、技术失败按各自状态记录。
- 训练步预算按完整正常轨迹的受控决策数结算，达到预算时跑完当前局并记录实际步数及超量。checkpoint 仅写在整局处理与该局更新均完成的边界。比较阶段使用实际决策量并单列失败消耗与墙钟。

### F4 保存、恢复与评估

- 引入显式 `formatVersion`。同一 checkpoint 保存 online、target、optimizer、更新计数、replay 数据与实例配额索引、所有实际使用的 RNG 状态（包括 Torch、日程、探索和 replay RNG）、训练计数、开局序号、洗牌表及其游标。以同级临时目录写完后发布到新 checkpoint 路径，加载器验证清单与必要文件。常规训练 checkpoint 带 replay。省略 replay 的权重导出仅支持推理。
- `--resume <checkpoint>` 先校验算法与网络版本、分位数、完整超参、奖励与观测指纹、动作掩码契约、运行时、数据快照、冻结 case 列表、种子划分，以及 replay 容量和字节预算。恢复位置由保存的计数和游标确定。运行终点预算可延长，学习相关参数保持一致。
- 旧格式缺少精确恢复所需的状态，resume 应明确拒绝并说明缺失原因。若保留旧权重读取路径，将其标为历史推理入口。offpolicy 入口收到 SB3 zip 时给出格式错误，反向互斥由测试验证。
- 评估从 checkpoint 恢复编码与奖励配置，验证显式传入的 schema、runtime 和 snapshot 身份。基于固定评估 case 使用 epsilon=0，在配对所需的逐局行中保存 stage、队伍和种子以及真实终局、技术失败或截断状态。每次评估写独立子目录。

### F5 路径和准入

- 在 `offpolicy/` 内提供运行记录器，将配置、原始日志、源码归档、checkpoint、评估和报告统一写入 `out/BattleLab/level_challenge/offpolicy/<run>/`。现有 `Experiment` 的固定输出路径与该要求冲突。已有冻结输入和历史快照仍按原契约只读解析。[Experiment](../Script/level_challenge/records.py#L12)
- 训练、评估和 `--dry-run` 共用输入契约校验。对不受支持的观测版本、表示或额外特征块，在创建运行目录或启动模拟前报出对应字段。对 `--dry-run` 传入的显式输入执行同样的身份和路径检查。

## 3. 验收

| 覆盖项 | 必过用例 |
|---|---|
| QR 数值 | F1 两个手算值。目标样本置换后损失及预测梯度一致。非退化目标的各预测分位梯度按 `τ_i` 区分 |
| Mask 和终局 | 非法动作 Q 最大时仍选合法动作。在线和目标的候选排序相反时，目标估值取在线所选动作。混合 batch 中终局目标逐项等于奖励，并验证终局行未送入下一状态网络。非终局空 mask 抛错 |
| 回放 | 混合 14 步、36 步轨迹验证后继及 TD 样本。第 K+1 局淘汰最老局。全覆盖后同键可再次提交。同 episode 的错误步序不可抽中。无效整局提交前后池内容一致。核对实际数组 `nbytes` |
| 训练入口 | 用假 bridge 与可调小预热跑通真实训练控制流。覆盖预热前、跨门槛、回池不足以及正常退出。逐次断言更新额度、计数、目标同步，并确认还能开下一局和落盘。技术失败不提交，零进展开局上限生效 |
| 恢复 | 实际写盘后新进程加载，与不中断运行比较后续至少 10 个受控决策的 case 和动作。两路都在达到 10 步后的首个整局更新边界比较采样索引、更新次数与损失，逐位比较 CPU 模型和优化器张量。覆盖带配额淘汰的回放以及契约不匹配、旧格式、缺失 replay 的拒绝路径 |
| 隔离 | 禁用 SB3 与 PPO 模块后可加载训练与评估入口、构建网络并前向。运行测试只在独立 offpolicy 目录写产物，旧实验目录无新增。含 v9-RH 特征块的训练、评估配置在模拟启动前报错 |

先跑本包测试和 Level 既有回归。从仓库根执行，必要时将 pytest 的 `--basetemp` 设到工作区内本次运行专用的可写目录。

```powershell
$env:PYTHONPATH='Research/Level/Script'
& out/BattleLab/rl/.venv/Scripts/python.exe -B -m pytest Research/Level/Script/offpolicy/tests Research/Level/Script/tests -q -p no:cacheprovider
```

F1 与 F2 可并行。F3 依赖 F2，F4 依赖 F3 与 F5 的路径约定。离线验收通过后，以固定训练输入做 100 步采样与更新计时，分别记录实测采样墙钟、更新墙钟、每局有效 transition 和回放字节数。随后对 B0/C0 各做一次真实短训，记录跨过预热、有实际更新、checkpoint 重载和独立评估结果。可为短训显式设置更低预热门槛并写入 manifest。正式矩阵的预算、划分与配对报告沿用 S20/S21。[S21 采样与评估规格](21_训练采样轮换与三池评估实施规格.md)
