# DQN 实验版本

[返回实验索引](../README.md)。PVP和LEVEL的状态、动作及奖励不同，不能共享checkpoint或跨任务直接排名。

## PVP Double DQN 两条实现

| 版本 | 入口 | 模块 |
| --- | --- | --- |
| 独立早期实现 | `Research/PVP/DoubleDQN/train.py` | `p10_pvp_dqn/` |
| 后续v2实现 | `Research/PVP/Script/double_dqn_v2/train.py` | `double_dqn_v2/` |
| 同输入PPO对照 | `Research/PVP/Script/ppo_attention/train.py` | `--architecture attention`或`mlp` |

```powershell
& $py -B Research/PVP/DoubleDQN/train.py validate --config Research/PVP/DoubleDQN/configs/food_account.json
& $py -B Research/PVP/DoubleDQN/train.py train --config Research/PVP/DoubleDQN/configs/food_account.json --max-episodes 5733 --budget-seconds 3600
& $py -B Research/PVP/Script/double_dqn_v2/train.py validate --config Research/PVP/Script/double_dqn_v2/configs/food_account.json
& $py -B Research/PVP/Script/double_dqn_v2/train.py train --config Research/PVP/Script/double_dqn_v2/configs/food_account.json --max-episodes 5733 --budget-seconds 3600
& $py -B Research/PVP/Script/double_dqn_v2/train.py evaluate --checkpoint '<v2 checkpoint>' --split test --policy best
```

5733只是明确预算示例；配置和案例需另行冻结。`--max-episodes`是包含恢复前训练的累计完整局数；时间预算可能先结束。续训用各自`resume --checkpoint ...`，不要混用版本。Attention/MLP比较的入口支持`train --config ... --architecture attention|mlp --max-updates ...`；默认配置路径应显式传入`Research/PVP/Script/ppo_attention/configs/default.json`。

## LEVEL Double DQN / QR-DQN

共用`Research/Level/Script/offpolicy/`，算法标识分别`double_dqn`和`qr_dqn`。QR-DQN固定32分位。默认gamma=1、batch256、warmup5000步、回放预算1GiB、目标网络每500次梯度更新硬同步；探索按决策步从1降至0.05。

```powershell
$snapshot = '<冻结游戏数据快照>'
$config = '<准备好的关卡JSON或案例配置列表JSON>'
$schema = '<匹配的冻结schema.json>'
& $py -B Research/Level/Script/offpolicy/train.py --algo double_dqn --snapshot $snapshot --config $config --schema $schema --stages 664111,664210 --steps 20000 --seed 73403 --reward-mode r0 --dry-run
# 核验后去掉 --dry-run；另一臂只改 --algo qr_dqn，并单独记录运行。
```

`--seeds`默认12000–12199，validation默认87654、test默认98765；正式对照应显式冻结并确认与教师/数据集无泄漏。使用`--reward-mode r3 --progress-input`可比较波次奖励；若启用`--state-tier v9-RH`，必须让PPO对照拥有相同输入。当前入口仅开放R0/R3，不支持直接传R1/R2/R4。

```powershell
& $py -B Research/Level/Script/offpolicy/evaluate.py --checkpoint '<本次checkpoint>' --split test
# 恢复训练时使用原algo和兼容配置，并添加 --resume <checkpoint>。
```

输出由已有实验记录器建立，不要自行复用旧run目录。历史S20短试跑是工程验证；S24修复后的代码不能冒充原S20源码。历史状态详见[S20记录](../../Report/1206/策略迭代01-22/S20_Double%20DQN%20与%20QR-DQN.md)与[S24规格](../../Level/Specs/24_DoubleDQN与QRDQN修复实施规格.md)。

比较时同时报告环境决策步、完整局数、优化更新数、预算和独立评估池。max合法Q并不是校准后的胜率，也不是PPO的V。
