# 新模型共用模块

三个功能目录为`ppo_attention`、`double_dqn_v2`、`lineup_search`。此目录仅提供依赖定位、只读catalog与实验记录，不是第四种算法。

所有入口使用现有`out/BattleLab/rl/.venv`，不安装额外依赖。共用v2游戏逻辑和已测试的DQN回放/目标实现；包级`__path__`后备路径用于只读复用模块，不复制完整旧工程。Windows子进程由可导入的包路径恢复。

纯单元测试：

```powershell
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/model_common/test_models.py
```

覆盖候选置换等变性、空槽/终局、掩码、有限梯度、合成环境PPO更新及保存加载、Double DQN目标、合法探索、搜索去重与预算、完整阵容预测与上下文分组。测试使用临时文件夹和合成数据，不运行BattleLab，不产生研究训练结果。

后续正式实验仍需按计划检查实际账号序列一致性、真实战斗保真及多种子配对统计；本轮实现不提供自动宣告胜率提升的逻辑。

2026-12-04验证：10项单元测试通过；27个新增Python文件语法检查及训练/评估模块导入通过；PPO与DQN配置入口、预测器命令帮助检查通过。未运行真实BattleLab或正式研究训练，未生成results目录。Windows沙箱阻止本机Python DLL加载时，需在允许加载DLL的本地环境执行上述测试。
