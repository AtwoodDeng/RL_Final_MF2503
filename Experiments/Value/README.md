# 价值回归、蒸馏与 R0/R3/R4 对照

[返回实验索引](../README.md)。R0–R4是奖励编号；监督价值模型的观测臂为 `v4 / v9-fix / v9-R / v9-RH / v9-RHC`。两组编号不可混写。

## 1. 离线通关概率回归

`train_value.py` 从已有protocol轨迹提取每个决策状态，以该局最终胜负为标签。队伍按固定种子拆成train/validation/test，支持BCE或MSE；默认200 epoch上限、patience=20、batch=256、学习率3e−4，使用validation logloss挑选checkpoint。

```powershell
$sources = '<本地原始protocol轨迹目录>'
$schema = '<与轨迹对应的冻结schema.json>'
$valueOut = 'Research/Level/results/_local/<本次运行>/value-v4-bce'
& $py -B Research/Level/Script/Train/train_value.py $sources --schema $schema --representation minimal_events_embedding --arm v4 --loss bce --seed 73403 --split-seed 0 --dry-run
& $py -B Research/Level/Script/Train/train_value.py $sources --schema $schema --representation minimal_events_embedding --arm v4 --loss bce --seed 73403 --split-seed 0 --output $valueOut
& $py -B Research/Level/Script/Evaluate/evaluate_value.py "$valueOut/value.pt" $sources --split test --output "$valueOut/test.json"
```

比较表示时只替换 `--arm`，每臂使用独立输出目录；比较损失时只替换 `--loss mse`。v9臂要求轨迹中真实存在相应状态字段。保持相同sources、split-seed、模型种子及预算，不用补零伪造未记录字段。报告Brier、logloss、校准和常数预测基线，不能只报训练loss。输出`value.pt`和`training.json`均仅本地保存。

## 2. BC / AWR 价值蒸馏

```powershell
& $py -B Research/Level/Script/Train/train_value_distill.py "$valueOut/value.pt" $sources --output 'Research/Level/results/_local/<本次运行>/distill' --epochs 20 --seed 73403 --beta-start 1 --beta-end 0.25
```

同一次命令训练bc和awr两臂，输出`bc.pt`/`awr.pt`与诊断。输入数据指纹必须等于教师冻结数据；训练/验证沿用教师队伍划分。它是离线策略学习，不等于在线R4奖励塑形。

## 3. 冻结教师的在线奖励对照

```powershell
$package = '<对应S19准备包>'
$manifest = '<已冻结且池互斥的S19案例manifest.json>'
$s19Out = 'Research/Level/results/_local/<本次运行>/s19'
& $py -B Research/Level/Script/Train/train_s19_reward_comparison.py --package $package --manifest $manifest --value-checkpoint "$valueOut/value.pt" --output $s19Out --arms r0 r3 r4_05 r4_10 --steps 5000 --eval-every 2500 --validation-cases 200 --test-cases 400 --dry-run
# 核验后去掉 --dry-run 运行同样参数。
```

现有runner固定关卡664111与模型种子73403，没有通用的stage/seed CLI；不能只改manifest来假装多种子。PPO测试队伍不得与教师train/validation/test任一池重叠。manifest需提供`stage/modelSeed/teams/teamSplits/trainSchedule/validationCases/testCases`；每个案例需`caseId/teamId/seed/waveSeed/actionSeed`，并满足入口的独立划分和教师校验。它是外部冻结实验输入，不在本仓库提交。不能用任意JSON或先看测试结果再重分池。

四臂分别是R0、纯R3、alpha=.5的R4和alpha=1的R4。R1/R2的历史奖励另见[Rewards](../Rewards/README.md)，现有四臂runner不接受`r1/r2`。`--resume`只支持代码声明的已完成臂及最终checkpoint评估恢复，中断训练不能假装无损续跑。

旧实验结论见[S19记录](../../Report/1206/策略迭代01-22/S19_价值回归与蒸馏四臂.md)。通关概率预测改善不保证策略改善；value输入、PPO critic、离线教师、BC/AWR、R4塑形应分别报告。
