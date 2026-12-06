# C0–C3：训练课表轮换 × 更新粒度

[返回实验索引](../README.md)。入口是`Research/Level/Script/Train/train_rotation.py`。C0–C3是训练条件，四臂应共享同一初始化；它们不是四种不同初始策略。不同初始模型的实验见[Seeds](../Seeds/README.md)。

| 臂 | 训练课表 | PPO更新设置 |
| --- | --- | --- |
| C0 | 历史确定性轮转 | 冻结包`shared.json`中的ppo |
| C1 | 每轮无放回置换 | 与C0相同 |
| C2 | 历史确定性轮转 | n_steps=400、batch_size=200、n_epochs=4、ent_coef=.01 |
| C3 | 每轮无放回置换 | 与C2相同 |

C0并非“不换阵容”：它每局换队伍，每遍历完一组队伍再换环境种子。C1/C3改变的是队伍×环境种子组合的课表。新粒度同时改上述四个参数，不能把C2差异只归因于batch大小。

## 输入

`$package`是Mixed30冻结包，需`config/shared.json`、`schema.json`、`teams_667301.json`、`teams_668301.json`、`layout.json`、`frozen_hashes.json`；还需`config/runtime/`、`config/data/`和`skill_references.json`（当前代码会对该文件取指纹，即使技能开关关闭也不能省略）。`$suite`是独立suite准备包，提供`config/stages/667601/test/`及`668601/test/`的新阵容。

```powershell
$package = '<Mixed30冻结包绝对路径>'
$suite = '<suite准备包绝对路径>'
$rotationOut = 'Research/Level/results/_local/<本次运行>/rotation-667301'
& $py -B Research/Level/Script/Train/train_rotation.py --package $package --suite $suite --output $rotationOut --stage 667301 --arm C0 C1 C2 C3 --initSeed 73403 --dataSeed 390271 --actionSeed 918217 --steps 8000 --eval-every 4000 --train-seeds 20 --select-teams 4 --report-teams 8 --eval-seeds 2 --check-only
# 核验后删除 --check-only。668301使用独立output目录。
```

该示例为8,000步、16个report案例的小评估配置，**不是**历史300案例协议。默认只有800训练步，不能误写成正式长训；正式规模通过显式参数设置。评估节点必须同时对齐各臂rollout边界。增加`--initSeed`后可列多个种子，每个种子下保持四臂配对。

`initSeed`控制初始化，`dataSeed`控制置换，`actionSeed`参与动作/案例随机数。默认训练环境种子从4100000开始，select从5100000开始，report从6100000开始。select使用训练队伍的保留种子，report使用独立队伍；不能把select叫作新阵容泛化。

```powershell
& $py -B Research/Level/Script/Report/report_rotation.py $rotationOut
```

本入口从冻结包读取共享观测与PPO配置，开启progressInput，并在训练环境中固定使用纯R3（alpha=1、valueWeight=0）；不是通过修改shared.json就能切换奖励。`--skip-baselines`只能用于学习曲线，不支持基线优越性结论。续跑用`--resume`；中断恢复另有`--recover-from`核验，先查看入口帮助。

结果应给C1−C0（课表）、C2−C0（更新设置）、C3−C0（组合）、C3−C1（新课表下更新设置）的配对比较，同时记录更新覆盖局数。历史结论见[S21](../../Report/1206/策略迭代01-22/S21_采样轮换与更新粒度.md)，不能声称组合在所有关卡都更优。
