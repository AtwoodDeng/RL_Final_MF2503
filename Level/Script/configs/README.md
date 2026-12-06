# 关卡研究配置目录

本目录实际名称为 `configs`。当前文件按功能命名；历史模板和已失效的样例集中保存在 `cached/`。文件名不带版本号，JSON 内的协议版本、观测版本和表示类型必须保留，否则会破坏兼容性校验。关卡 ID、队伍编号、归一化除数不是版本号。

## 当前配置用途

| 文件或目录 | 用途 |
| --- | --- |
| `schema.minimal_events_embedding.json` | 生成四事件极简 Embedding 观测 schema 的入口配置。 |
| `schema.minimal_events_onehot.json` | 生成四事件极简 One-hot 观测 schema 的入口配置；与 Embedding 是并列方案。 |
| `training.minimal_events_embedding.template.json` | 四事件 Embedding PPO 训练模板，需补齐真实 schema、事件验证、独立信号审计、关卡和种子。 |
| `training.minimal_events_onehot.template.json` | 四事件 One-hot PPO 训练模板，准入要求同上。 |
| `training.wide_mechanism.template.json` | 宽版机制图 PPO 训练模板；属于独立表示方案，不能仅因内部版本较旧就归档。当前模板尚未具备训练准入条件。 |
| `minimal_events_registry.json` | 四事件静态注册表，供极简事件编码构建词表与校验覆盖；由 `audit_minimal_events.py` 生成。 |
| `mechanism_fields.json` | 宽版机制图冻结字段 schema，定义节点、边、分组等编码契约。 |
| `mechanism_capacity.json` | 机制图容量的测量结果、上界及推导依据。 |
| `mechanism_pending.json` | 机制图尚待验证的准入检查项和证据要求。 |
| `stage_120105_six_hero_smoke.json` | 120105 关六人队工程验证开局配置。 |
| `stage_120110_six_hero_smoke.json` | 120110 关六人队工程验证开局配置。 |
| `stage_120113_six_hero_smoke.json` | 120113 关当前六人队工程验证开局配置。 |
| `stage_663111_six_hero_smoke.json` | 663111 测试关六人队工程验证配置，也供测试关配置生成脚本复用。 |
| `reward_original.json` | 通关 1、失败 0 的奖励基线；现有对照训练仍使用，保留为独立方案。 |
| `reward_weighted.json` | 逐战累计奖励：普通 1、精英 3、BOSS 10。 |
| `reward_weighted_div23.json` | 将逐战奖励除以 23 的归一化对照方案。 |
| `reward_README.md` | 奖励参数含义与加载规则。 |
| `strategy_switches.example.json` | 技能伤害参考输入、奖励开关的配置片段示例。 |
| `event_suite/index.json` | 11 个事件专场的索引、冻结快照路径及队伍配置清单。 |
| `event_suite/stage_*.json` | 各事件专场的默认开局配置。 |
| `event_suite/teams/<关卡ID>/T*.json` | 每关 20 支队伍的开局配置，共 220 份；这些是不同队伍，不是历史版本。 |
| `wide_664111_preparation/table_plan.json` | 664111 宽版机制所需的表格数据核验计划，不是直接执行的改表输入。 |
| `wide_664111_preparation/training_plan.json` | 664111 宽版训练及监测的声明式准备计划，`runnable=false`，不能直接交给 trainer。 |

## 历史归档

`cached/` 内保留原文件名，方便识别旧协议及查找历史记录：

- `schema.v3.minimal_*.json`：旧极简观测配置，采用 mixed 路由；当前四事件配置采用不同编码契约，不能混载检查点。
- `training.v2.A.template.json`、`training.v2.B1.template.json`：旧结构化观测训练模板。
- `training.v3.minimal_*.template.json`：旧极简观测训练模板。
- `training.example.json`：早期训练示例，仍指向归档的三人队配置，仅供历史参考。
- `stage_120113_smoke.json`：旧三人队样例，不适用于当前要求六人队的数据。
- `prepare_main14.json`：早期第一章 14 关 A/B 阵容生成配置，尚未补齐当前六人队要求。

原 `schema.v4.*`、`training.v4.*` 文件已分别改名为 `schema.*`、`training.*`；`training.v3.wide_mechanism.template.json` 改为 `training.wide_mechanism.template.json`。本次仅整理路径，没有调整训练参数或启动实验。
