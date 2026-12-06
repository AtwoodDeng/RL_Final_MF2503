# P10 PvP Masked Double DQN

独立实现，代码在 `Research/PVP/DoubleDQN`，所有训练、评估、配置快照、缓存、模型及日志在 `Research/PVP/DoubleDQNResults`。不修改原 `Research/PVP/Script` 的 PPO 文件，不向其 catalog、cache、runs 目录写入产物。

## 算法与任务

- 12 名候选，六步固定槽位，沿用近远程站位和禁止重复选人的规则。
- 沿用 `pvp_slim_v1` 观测、共享 HeroEncoder / DraftContextEncoder，新增逐候选 Q 输出。
- 在线网络在合法动作中选最大 Q，目标网络评估该动作；探索也只选合法动作。
- 均匀经验回放、默认 3 步回报、Huber loss、梯度裁剪、目标网络硬同步。
- 前五步奖励 0，第六步真实胜 1、负 0；没有奖励塑形。
- 每个 worker 的完整六步轨迹在真实战斗成功返回后提交。终局用 `terminal_observation`，不接上自动 reset 后的新局；技术失败、截断和不完整批次不作为败局写入回放。
- 目前是固定敌方选人规则下的响应策略，不是双边自博弈。

## 环境与依赖

使用现有 `out/BattleLab/rl/.venv` 和 `Research/PVP/Script/requirements.lock.txt`，无需安装新依赖。真实运行需要既有 BattleLab DLL、布局及 bytes 数据快照；程序只读取这些资源，不构建项目、不导表。

随机账号通过只读 Python catalog 导出复用当前成本／装备／星级规则；固定养成模式通过既有 Harness 导出 catalog，输出同样位于 DQN 单次运行目录。默认配置为随机账号。

继承现有 BattleLab 与正式客户端的保真边界，不能把训练验收当成客户端成长公式或 Unity 对拍验证。

## 使用（在仓库根目录执行）

```powershell
# 仅校验配置，不运行战斗；不代表资源或战斗接口已验证
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/DoubleDQN/train.py validate

# 默认随机账号训练：30 分钟总预算，4 workers
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/DoubleDQN/train.py train

# 小规模功能验收：8 场配队，小回放池和较短热身，不作强度评估
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/DoubleDQN/train.py train --config Research/PVP/DoubleDQN/configs/smoke.json

# 续训；max-episodes 是包含前次训练的累计场数上限
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/DoubleDQN/train.py resume --checkpoint "<RUN_DIR>/checkpoints/latest.json" --budget-seconds 600 --max-episodes 20000

# 默认评估当前存档里由验证集选出的 best；测试不参与挑选模型
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/DoubleDQN/train.py evaluate --checkpoint "<RUN_DIR>/checkpoints/latest.json" --split test

# 显式评估最后的在线网络，可用于尚未产生完整 best 验证的短跑
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/DoubleDQN/train.py evaluate --checkpoint "<RUN_DIR>/checkpoints/latest.json" --split validation --policy latest

& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/DoubleDQN/train.py plot --run-dir "<RUN_DIR>"

# 普通单元测试，无真实战斗
& out/BattleLab/rl/.venv/Scripts/python.exe -B -m unittest discover -s Research/PVP/DoubleDQN/tests -v

# 有真实战斗：8+8 续训与连续16场逐项一致性、独立测试和绘图
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/DoubleDQN/verify_integration.py
```

`RUN_DIR` 由命令结束时输出。`--config` 仅用于新建训练；resume / evaluate 读取存档配置。Windows 受限环境可能无法加载 Python / PyTorch DLL，需在允许本地子进程和 DLL 加载的环境执行。

## 默认参数与计数口径

| 项目 | 值 |
|---|---|
| 训练分布 | food_account，阶段20/30/40、随机星级与装备 |
| 并行／设备 | 4 workers / CPU / PyTorch 单线程 |
| 网络 | 沿用 PPO 编码维度：unit 128、context 256 |
| 回放容量／batch | 100,000 transitions / 128 |
| 热身 | 128 场完整配队，同时要求回放满足 batch |
| 更新频率 | 热身达到后每新增24条 transition，更新1次；不补做热身期间全部梯度 |
| γ／n-step | 1.0 / 3 |
| 学习率／梯度裁剪 | 0.0003 / 10 |
| 目标同步 | 每100次梯度更新 |
| 探索 | 按完整配队数，前2000场由1.0线性下降至0.1 |
| 验证／保存 | 每256场，在完整worker批次结束时检查；结束额外验证并保存 |
| 预算／收尾预留 | 1800秒 / 120秒 |

一场配队 = 六条环境 transition = 一次战斗请求（可能命中缓存）。一次梯度更新 = 一次回放 batch 的优化。以上计数不能和 PPO 的 rollout 更新数直接比较。

初始评估不额外执行；首次常规验证在256场。验证比较 DQN、随机合法、固定模板、账号培养主力四种策略，同案例同战斗 seed 配对。仅完整验证集严格提升才替换 best；平局保留旧 best。默认24个验证、24个测试上下文用于开发，正式比较应另建更大数据配置。

预算包含本次准备、采样、训练、验证、保存；进程退出和个别不可中断的系统操作可能使实际命令耗时超过目标。首轮保存空回放的初始存档。后续存档仅在完整采样批次／梯度更新边界写入；预算打断在途批次或发生技术异常时保留之前的安全存档，未保存的进度可能丢弃，不把它冒充已保存模型。

## 目录及模块

| 文件 | 责任 |
|---|---|
| `train.py` | 独立 train / resume / evaluate / validate / plot 入口 |
| `p10_pvp_dqn/config.py` | DQN 参数与独立校验，不受 PPO rollout 整除规则限制 |
| `network.py` | 候选 Q 网络、合法探索、Double DQN 目标、推理适配 |
| `replay.py` | 完整局校验、n-step 转换、均匀环形回放与随机状态 |
| `adapter.py` | 只读复用现有游戏接口，独立 catalog/cache/trajectory 输出 |
| `trainer.py` | 并行采样、更新、验证、预算与指标 |
| `checkpoint.py` | 在线／目标网络、优化器、完整回放、worker／RNG 恢复 |
| `records.py` | 实验前登记、源码归档、结束及错误记录 |
| `plotting.py` | 验证胜率、TD loss、ε、耗时曲线 |
| `verify_integration.py` | 小规模真实运行一致性验收 |

每次运行目录包含：

```text
config/       请求和实际参数、命令、源码快照、manifest、catalog、词表、案例
raw/          每worker选人及战斗结果；trajectory_cases保存去重的完整账号输入
logs/         生命周期、模拟器错误与异常
cache/        本次独立SQLite，保存完整真实战斗请求与成功返回结果
analysis/     train.jsonl、验证逐案例结果、运行摘要、可选曲线
checkpoints/  不可变存档目录和原子替换的latest.json指针
```

每个存档包括 `policy.pt`（最新在线网络）、可用时的 `best_policy.pt`（验证选优）、`training.pt`（完整续训状态）、配置和 manifest。没有 best 时默认评估会明确报错，不静默使用 latest。

回放用 NumPy 定长数组，存档只写已初始化的部分。回放容量较大时完整存档会占用较多内存、磁盘和保存时间；日志单列 checkpoint_seconds，按实际成本决定后续是否调低容量或保存频率。

## 续训约束

- 只加载可信的本地存档；`training.pt` 包含 Python / NumPy 对象。
- 必须匹配数据、DLL、布局、词表、数据集、模型维度、采样模式、worker数、DQN算法参数、依赖和源码指纹。
- 可以调整本次时间预算和累计场数上限；改变其他训练参数应新建训练，不复用旧回放。
- 默认不导入 PPO 数据或 PPO 存档。PPO旧轨迹后续可另做离线预热实验，不计入本版。
- 新建训练、续训、独立评估各用新目录及空缓存；续训恢复训练采样／优化状态，不复制上一次的战斗缓存。
- 本次 `elapsed_seconds` 从新进程开始；episodes、updates、worker调用数、细分累计训练耗时随续训恢复。不能把累计调用数除以单次续训时间当吞吐率。

## 验收与效果边界

单元测试覆盖 Double DQN 选值分离、终局不bootstrap、mask、探索、n-step尾部、非法／失败轨迹、换序等变、环形回放、下一次梯度更新恢复一致。

`verify_integration.py` 真实运行8场、续训8场，再独立连续运行16场，比较在线网络、目标网络、优化器、回放及其随机数、探索随机数、全局随机数、worker状态和best逐项一致，然后执行独立测试与绘图。小样本验收只证明实现闭环，不证明比 PPO 更强、更快。

正式算法对照尚需另行执行：相同环境与数据划分、相同硬件、独立空缓存、多个训练种子，比较达到预登记胜率门槛的总时间、同预算胜率、真实战斗量和波动。当前入口每个测试上下文一个战斗seed；多战斗seed分组置信区间和自动多种子对照套件不在本版中，不将普通Wilson区间用于相关重复样本。
