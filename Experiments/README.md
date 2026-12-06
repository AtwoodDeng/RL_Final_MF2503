# 实验运行索引

本目录把实验按问题组织，源码仍放在原模块，避免复制出多套会漂移的训练实现。本文记录当前源码的运行契约，不承诺当前源码逐字复现历史冻结版本。本文整理期间未启动训练、战斗或离线拟合。

| 实验 | 运行说明 | 主要入口 |
| --- | --- | --- |
| PVP v1 / v2 表示对照 | [PVP](PVP/README.md) | `PVP/Script/train.py`、`PVP/v2/Script/train.py` |
| LEVEL 原始、极简与技能价值输入 | [LEVEL](LEVEL/README.md) | `challenge.py`、`Train/train_suite_original.py`、`Train/train_abc_15000.py` |
| 不同初始种子，初始成绩不同、最终行为一致 | [Seeds](Seeds/README.md) | `Evaluate/evaluate_initial_seeds.py`、`Train/train_adventure_initial_pair.py` |
| 各版本奖励 R0–R4 | [Rewards](Rewards/README.md) | `level_challenge/reward_progress.py` |
| 价值回归、BC/AWR 蒸馏、冻结教师塑形 | [Value](Value/README.md) | `Train/train_value.py`、`train_value_distill.py`、`train_s19_reward_comparison.py` |
| PVP 与 LEVEL 的 DQN | [DQN](DQN/README.md) | 两套 PVP Double DQN；LEVEL Double DQN / QR-DQN |
| C0–C3 课表轮换 × 更新粒度 | [Rotation](Rotation/README.md) | `Train/train_rotation.py` |

## 目录与环境

以下命令均在**主游戏工程根目录**执行，目录关系为 `<游戏工程>/Research/Experiments/`。在 `Research/` 中可先执行 `Set-Location ..`。不要把仅有本仓库的目录误当完整游戏工程：现有脚本通过父目录查找 `Tools/BattleLab/`、`out/BattleLab/` 和游戏数据。

```powershell
$py = (Resolve-Path 'out/BattleLab/rl/.venv/Scripts/python.exe').Path
```

新机器需 Python 3.12、.NET 10、已构建 BattleLab、导出的游戏数据及布局。Python 依赖锁在 `Research/PVP/Script/requirements.lock.txt`。在已准备主工程的机器上可创建环境：

```powershell
python -m venv out/BattleLab/rl/.venv
$py = (Resolve-Path 'out/BattleLab/rl/.venv/Scripts/python.exe').Path
& $py -m pip install -r Research/PVP/Script/requirements.lock.txt
```

各说明中的 `$package`、`$schema`、`$sources` 等都必须替换成真实本地路径；它们不是仓库自带数据。`--help` 只核验接口；部分历史脚本会在解析前导入依赖。`validate`、`--dry-run`、`--check-only` 也可能读取冻结包、生成检查文件，不应一概理解为纯静态检查。

## 每次运行必须记录

在所属实验目录的 `results/_local/<日期时间-实验名>/` 建立独立记录，保存实际命令、源码提交号、完整参数、输入与模型哈希、预算和停止原因，并维护对应的 `实验记录.md`。历史脚本自身记录的输出位置见各说明；不要覆盖旧运行。

区分模型初始化种子、训练数据/课表种子、动作采样种子和评估环境种子。比较时冻结相同队伍、案例、运行时与奖励；单列决策步、完整局数、优化更新数和墙钟时间。最终报告池不能用于挑选模型。技术失败、超时和截断按各入口的实际契约记录，不能随意改成失败样本。

## Git 边界

只提交代码、配置模板和文档。冻结包、训练/测试案例、协议轨迹、技能测量库、模型、评估结果、图表、缓存和数据库均留在本地。新配置 JSON 默认也被忽略，审核后才加入允许规则。文档内保留历史结论及其适用范围，不包含原始结果数据。
