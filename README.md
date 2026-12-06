# RL_Final_MF2503

强化学习课程项目：基于 P10 游戏与 BattleLab 战斗模拟环境，研究关卡决策、PVP 阵容策略与价值函数近似。

## 代码入口

| 路径 | 内容 |
| --- | --- |
| [Level/Script](Level/Script/README.md) | 关卡研究主代码：环境与观测、PPO、离策略学习、训练、评估与标定工具 |
| `Level/Script/Harness/` | C# 战斗决策和 stdio 协议扩展 |
| `Level/Script/general_policy/`、`Level/Script/offpolicy/` | 通用策略、价值回归、蒸馏及 DQN 相关实现 |
| [PVP/Script](PVP/Script/README.md) | PVP 环境、账号采样、PPO、Attention、Double DQN、数据集与阵容搜索工具 |
| [PVP/DoubleDQN](PVP/DoubleDQN/README.md) | 独立 Double DQN 实现与验证脚本 |
| `PVP/v2/Script/` | PVP v2 环境、模型与实验入口 |
| `Learn/Train/` | 历史训练入口、评估和报告生成脚本；不包含运行数据与冻结源码副本 |

各代码目录中的 `tests/` 保留单元测试及契约测试。训练、评估与报告生成脚本属于源码，执行后产生的文件不纳入版本管理。

## 文档

- `Docs/`：课程要求、项目提案与研究方向。
- [Plan/](Plan/README.md)、`Level/Plan/`、`PVP/Plan/`：方案与实施计划。
- [Level/Specs/](Level/Specs/README.md)：关卡策略实现规格。
- `Report/`：报告提纲、实现说明与文字总结。
- [Paper/README.md](Paper/README.md)：参考文献索引；论文 PDF 与文献 CSV 保留在本地。

文字报告和实验记录作为文档保留；其中指向本地实验产物的链接，在 GitHub 上可能不可用。

## 环境与依赖

当前代码沿用主游戏工程的 `Research/` 目录布局，部分脚本通过相对路径定位工程根目录。将本仓库用于主工程时，应保持该目录关系。

PVP 项目声明 Python 3.12，依赖见 [pyproject.toml](PVP/Script/pyproject.toml) 和 [requirements.lock.txt](PVP/Script/requirements.lock.txt)。关卡 Harness 使用 .NET 10，并引用主工程中的 `Tools/BattleLab/` 共享源码，以及 `out/BattleLab/lib/` 下的战斗程序集。

本仓库只保存研究代码、文档和审核过的配置模板。运行需要另行准备主游戏工程、BattleLab、布局和游戏数据快照；某些历史脚本还需要对应的本地冻结输入。克隆本仓库本身不能直接完成训练，具体入口和配置要求见各模块 README。

## 提交范围

`.gitignore` 默认忽略未列入允许范围的文件，仅开放源码、项目文件、Markdown、课程提案 PDF，以及指定位置的配置 JSON。

以下内容仅保留本地，不提交：

- 实验结果目录、逐局记录、指标数据、日志、图表和数据集。
- 模型权重、检查点、战斗数据库、缓存与测试输出。
- `Milestone/` 里程碑副本、输入备份、标定队伍和实测容量结果。
- 编译产物、虚拟环境、第三方依赖和历史冻结源码副本。

新增文件类型或配置目录时，先审核内容，再调整允许规则。不要使用强制添加绕过实验数据排除规则。

## 分实验运行说明

见 [实验运行索引](Experiments/README.md)：PVP v1/v2、LEVEL表示与技能价值、双初值种子、R0–R4奖励、价值回归/蒸馏、DQN及C0–C3课表与更新粒度。各说明区分当前入口和依赖本地冻结输入的历史复现。

## 独立战斗运行器

[Standalone/BattleLab](Standalone/BattleLab/README.md) 提供可脱离主游戏工程构建的 Framework、Core 与 Harness 源码子集和启动脚本。不需要 Unity；真实战斗仍需另行准备同版本游戏数据快照、布局及战斗配置。Python 训练流程的外部依赖仍按上述说明准备。
