# Reward 参数文件

- `reward_weighted.json`：新版逐战累计奖励，普通胜利 1、精英胜利 3、BOSS 胜利 10；失败保留已获得奖励，额外通关奖励 0。
- `reward_original.json`：旧版基线，关闭逐战奖励，通关 1、失败 0。

训练启动时读取 JSON，严格校验字段和数值；该次运行使用固定配置，并归档到实验目录，运行中修改文件只影响下次启动。

`train_reference_comparison.py` 默认读取新版文件；可用 `--reward-config <path>` 指定其他文件。显式 `--options` 内的 reward 仍兼容，`--reward-config` 优先。`train_original_100k.py` 读取旧版文件。

`weights` 控制三类主线胜利得分；`terminalBonus` 仅 R1 生效。`alpha` 仅 R2 势函数模式生效，R1 不使用它。`gamma` 当前必须为 1；`enabled=false` 切换为旧版 R0。
