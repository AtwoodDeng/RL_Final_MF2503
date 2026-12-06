# PVP v1 与 v2

[返回实验索引](../README.md)。以下路径相对主游戏工程；先设置 `$py`。

## 版本与共同奖励

| 项目 | v1 | v2 |
| --- | --- | --- |
| 源码 | `Research/PVP/Script/p10_pvp_rl/` | `Research/PVP/v2/Script/p10_pvp_v2/` |
| 表示 | 英雄身份及养成字段 | 实际战斗属性压缩，保留英雄 ID embedding、8维属性 PCA 和星级；历史配置 S=187 |
| 算法 | MaskablePPO，六步选六人 | MaskablePPO，六步选六人 |
| 奖励 | 完成选人后真实战斗胜利 1、失败 0，中间步 0 | 相同 |

非法执行结果不是训练奖励。v2 不是“删去英雄 ID”；PCA 拟合应只使用训练侧输入，不能拟合最终测试数据。

## 当前代码启动

v2 的 `train.py` 是与 v1 一致的薄入口，调用已有 CLI，不改变训练实现。

```powershell
& $py -B Research/PVP/Script/train.py validate --config Research/Experiments/PVP/configs/v1_paired50.json
& $py -B Research/PVP/v2/Script/train.py validate --config Research/Experiments/PVP/configs/v2_paired50.json

& $py -B Research/PVP/Script/train.py train --config Research/Experiments/PVP/configs/v1_paired50.json --max-updates 50 --budget-seconds 3600
& $py -B Research/PVP/v2/Script/train.py train --config Research/Experiments/PVP/configs/v2_paired50.json --max-updates 50 --budget-seconds 3600
```

本目录提供两份同参数的配对配置模板（v1_paired50 / v2_paired50），仅用于当前源码的新运行，不是历史 50 轮对照的逐字复现。时间预算可能使运行提前停止；完成后核对实际更新数，不能因指定 50 就声称完成 50。默认四个 worker，每个 rollout 192 步，因此 50 个完整 rollout 是 38,400 动作步、6,400 个六步选人回合。

公平对照需在两份本地配置中对齐 `seed`、`dataset_seed`、`workers`、`train_cases/validation_cases/test_cases`、`ppo`、`battle` 和预算，保存完整配置。历史 50 轮协议使用训练种子 20261127、数据种子 2026112816、64/64/128 案例；本目录的配对模板已明确设置这些字段；模块原默认配置不同。底层运行时与数据仍需本地冻结，不能直接拿新运行与旧结果排名。

```powershell
# 将路径替换为本次 RUN_DIR 中的真实检查点指针。
$checkpoint = '<本次运行>/checkpoints/best.json'
& $py -B Research/PVP/Script/train.py evaluate --checkpoint $checkpoint --split test
# v2 检查点必须交给 v2 入口。
$checkpointV2 = '<v2本次运行>/checkpoints/best.json'
& $py -B Research/PVP/v2/Script/train.py evaluate --checkpoint $checkpointV2 --split test
```

续训使用对应入口的 `resume --checkpoint <latest.json> --max-updates <本次追加更新上限>`。训练输出以控制台 `RUN_DIR` 为准；food_account 模式默认位于各版本 `runs/`，评估位于 `checks/`，全部属于本地产物。

## 历史专用脚本

两版的 `experiment_account_early.py` 为固定10轮诊断入口；`experiment_resume50.py` / `experiment_recovery50.py` 用于历史续跑。`PVP/v2/Script/compare50.py` 硬编码了旧运行目录，且只分析已有结果；不要把它当成通用训练器或对新目录直接执行。

历史结论和边界见 [版本映射](../../Report/1206/策略迭代01-22/模型V版本映射与早期PVP.md)。历史 v1/v2 的对照支持整套表示差异，不能拆成单独 PCA 或英雄 ID 的因果效应。
