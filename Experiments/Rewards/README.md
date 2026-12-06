# 奖励版本 R0–R4

[返回实验索引](../README.md)。权威实现是 [reward_progress.py](../../Level/Script/level_challenge/reward_progress.py)，实际运行以完整 `rewardConfig` 和指纹为准。

## PVP

PVP v1/v2 的 `TerminalReward.compute` 都返回真实战斗胜利1、失败0；六步选人之前的中间步奖励为0。执行错误抛异常。DQN 的同任务奖励见其环境适配器，不能把 LEVEL 的逐战奖励直接套到 PVP。

## LEVEL

令 `b` 为真实终局胜利指示，非终局为0；终局势函数一律归零。以下实现要求 gamma=1。

| 标识 | 实际 mode | 奖励 | 状态 |
| --- | --- | --- | --- |
| R0 | `r0` | 中间0，终局胜1败0 | 保留的对照 |
| R1 等权 | `r1_equal` | 本步新结算的主线获胜战斗数 + terminalBonus×b | 历史模式，已弃用 |
| R1 加权 | `r1_weighted` | 新结算主线胜利按 normal/elite/boss 权重累计 + terminalBonus×b | 历史模式，已弃用 |
| R2 | `r2` | b + Φ(next) − Φ(current)，Φ=alpha×累计加权主线胜利 | 历史模式，已弃用 |
| R3 | `r3` | b + Φ(next) − Φ(current)，Φ=alpha×p；p=clamp(waveIndex/totalWaves,0,1−1e−6) | 当前通用默认 |
| R4 | `r4_value` | b + Φ(next) − Φ(current)，Φ=alpha×冻结教师预测的通关概率 | 需要教师及数据划分证明 |

R3可选 `valueWeight`，非零时还需调用方注入价值函数；常用纯R3为0。R4使用 `alpha`，不接受 `valueWeight`。R4-0.5/1.0对应教师势函数系数，不是不同网络结构。

现有 R1 权重为1/3/10；`reward_weighted_div23.json`为1/23、3/23、10/23；部分长关的历史脚本按32归一化，不能统一写成除23。这些权重是配置意图，不保证末场BOSS实际进入ledger；当前源码明确记录旧加权模式末战权重不可达的缺陷。R2累计势不是当前观测的状态函数，也是弃用原因。

## 运行方式

```powershell
# 历史两关参考对照；依赖 HISTORIES 冻结输入，先检查。
& $py -B Research/Level/Script/Train/train_reference_comparison.py --reward-config Research/Level/Script/configs/reward_original.json --dry-run
& $py -B Research/Level/Script/Train/train_reference_comparison.py --reward-config Research/Level/Script/configs/reward_weighted_div23.json --dry-run

# R0 / R3 配对专用入口：两臂各5,000步。
$package = '<suite_original准备包>'
& $py -B Research/Level/Script/Train/train_r3_smoke.py --package $package --stage 664301 --steps 5000
```

前两条核验成功后去掉 `--dry-run` 才执行。R1等权/R2可按 `reward_progress.load_reward_config` 的完整字段要求建立本地配置，但只用于明确的历史消融；不要假装它们是当前推荐默认。R4必须通过 [价值教师四臂入口](../Value/README.md) 注入模型，单独传一个R4 JSON不足以工作。

势函数模式每局回报应满足 `G = b − Φ(s0)`，不能直接把训练回报当胜率。PPO的critic是在拟合对应reward回报；它不自动等于R0意义下的通关概率。S19离线教师以终局胜负为标签，是另一条训练链路。

严格终局检查会拒绝未完成/错误战斗；历史 `ComparisonReward` 另有明确的模拟时限视为失败约定，S19等严格入口则单列截断。跨入口比较时必须保留这种差别。
