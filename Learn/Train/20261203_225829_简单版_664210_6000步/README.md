# 664210 简单版 6000 步实验

状态：PREPARED（20261203_225829 准备），沿用 20261203_001254_简单版_664210_10000步 的冻结数据、20 队与种子。

- 训练 6000 个模型决策，每 3000 步固定评估一次（[0, 2000, 4000, 6000]），每次 400 场，共 1600 场。
- 运行时：`frozen/runtime` 由当前 Harness 源码重建（含 artifacts=summary），评测局只写 summary.json。
- 脚本：`reference/` 为当前 `Research/Level/Script` 快照（transport.ndjson 默认关闭）。
