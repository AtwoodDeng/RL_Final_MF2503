# Double DQN v2

使用v2最终属性PCA观测，英雄编码及上下文结构与PPO v2 MLP一致，逐候选输出Q值。复用旧Double DQN的回放、3步回报、合法探索、Double DQN目标与恢复逻辑，旧实现不修改。

```powershell
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/double_dqn_v2/train.py validate
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/double_dqn_v2/train.py train --max-episodes 1280
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/double_dqn_v2/train.py resume --checkpoint "<latest.json>" --max-episodes 6400
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/double_dqn_v2/train.py evaluate --checkpoint "<latest.json>" --policy best --split test
```

`max-episodes`是累计完整局数，与PPO的新增轮数不同。默认6400局、4 workers、64验证和256测试上下文；初始及每1280局验证。默认账号和数据种子与Attention配置一致，但改变配置后应重新检查对照口径。

检查点现在由 `checkpoint_every_steps=512` 控制，step 指累计选人动作数（每局 6 步），不是局数或梯度更新数。跨过 512 的整数倍后在完整 worker 批次末保存；单 worker 的前三次周期保存为 516、1026、1536 步。初始、验证及正常结束也会保存。旧 `checkpoint_every_episodes` 字段仅保留读取兼容性，不再决定保存频率。修改后的源码及配置指纹与旧检查点不同，旧运行不能直接续训。

`../dqn_rerun/run.py` 使用已发布历史数据集的 5733 个训练上下文做新策略在线采样，单模型、单采样 worker；验证期间本轮最多驻留两个战斗进程，测试在训练进程关闭后独立执行。这是本轮限制，不是跨任务的全局调度器；不会停止其他任务的战斗进程。

输出及实验记录均在本目录。每次运行只保留最新完整检查点，其中含在线网络、目标网络、优化器、回放、随机状态和验证最佳权重；因此可以恢复并评估best。旧完整检查点只在本次新检查点成功写入且latest指针替换后精简。该策略不支持事后回到任意中间轮次；若要保留关键节点，应在独立运行边界续训。

训练/评估默认60秒战斗超时、零重试。失败不转换成负样本。模型、资源、PCA、数据与源码指纹需匹配，不能加载旧v1检查点。当前验证包括纯单元测试；真实战斗闭环和强度结果需后续运行确认。
