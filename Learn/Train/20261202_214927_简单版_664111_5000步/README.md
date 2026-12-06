# 简单版训练准备包

**已初始化材料，未启动训练。** 阅读 [训练内容](训练内容.md) 查看完整方案和待处理项。

- `config/experiment.json`：5000步单策略配置，readyToLaunch=false。
- `config/teams/`：664111的20队配置；`rosters.json`保留来源。
- `config/seeds.json`：100个训练种子、20个评估种子，集合隔离。
- `config/evaluation_cases.json`：每轮复用的400个评估场景。
- `config/training_schedule.json`：训练队伍和种子的均衡轮换顺序。
- `config/schema.json`：上轮V4实际使用的完整schema。
- `config/preparation_checks.json`：静态检查结果，不代表真实战斗验证。
- `frozen/data/`、`frozen/runtime/`：数据及运行时副本。
- `reference/`：已有实现参考，不是本次可启动的训练入口。
- `initialization_manifest.json`：冻结材料SHA-256清单。
- `prepare.py`：材料初始化脚本；已执行，重复执行会拒绝覆盖。

下一步是适配运行器并解决长评估期间的训练等待超时，随后校验20队真实观测。当前没有生成模型权重、loss或通过率结果。
