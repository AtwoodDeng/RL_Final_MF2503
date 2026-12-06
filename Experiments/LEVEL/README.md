# LEVEL：原始表示、极简表示与技能价值

[返回实验索引](../README.md)。代码中的 `V` 编号属于不同表示分支，不能把实验阶段 S01–S28 当作模型版本。

## 已核实的映射

| 名称 | 实现 / 入口 | 状态 |
| --- | --- | --- |
| 早期原始 LEVEL v1 | `level_challenge/observation.py`、`policy.py`、`challenge.py train` | 历史观测；没有找到足以与后续版本直接配对的完整独立 v1 对照 |
| 结构化 A / B1 | `observation_v2.py`、`networks_v2.py` | A 与 embedding B1；需要各自 schema 和审计 |
| 极简 V3 | `observation_minimal.py`、`networks_minimal.py` | one-hot / embedding；与四事件 V4 不同 |
| 四事件极简 V4 / 后续“原版”基线 | `observation_minimal_events.py`、`networks_minimal_events.py` | 后续大多数 PPO 对照的基础；这里的“原版”不能重新标成历史 V1 |
| 技能价值输入 | `observation_skill_value.py`、`observation_gains.py` | 当前九指标输入；旧12指标版本不能直接替换 |
| 状态扩展 v9-fix/R/RH/RHC | `observation_state.py` | 依次补齐状态、资源、星级/前排位、额外属性；不是英雄维度削减版 |

用户所述“英雄维度削减版本”尚待确认唯一对应。现有极简方案保留英雄 ID，而非删除英雄身份。在明确脚本/日期前，不将其擅自等同 V3、PVP v2 或 v9-R。完整表示沿革见 [版本映射](../../Report/1206/策略迭代01-22/模型V版本映射与早期PVP.md)。

## 通用训练接口

```powershell
& $py -B Research/Level/Script/challenge.py --help
& $py -B Research/Level/Script/challenge.py train --config '<已准备并通过对应审计的experiment.json>' --snapshot '<冻结数据快照目录>'
```

`configs/cached/training.example.json`、`training.v2.A.template.json` 等是历史模板，含待替换路径，不是可直接运行的实验。`configs/training.minimal_events_*.template.json` 同样需要真实 schema、事件/信号审计和冻结案例。不能跳过准入校验，也不要只改 representation 字符串复用另一表示的 checkpoint。

## 四事件原版基线

```powershell
$package = '<已准备的suite_original冻结包绝对路径>'
& $py -B Research/Level/Script/Train/train_suite_original.py --package $package --stage 664301 --steps 5000 --eval-every 2500 --max-train-starts 5001 --validation-seeds 10 --dry-run
# 输入核验后，删除 --dry-run 才运行训练。
```

准备包包括 `config/schema.json`、各关卡 `config/stages/<stage>/training.json` 和种子/队伍、冻结运行时与源码。准备包工具为 `Prepare/prepare_suite_original.py`、`build_suite_original.py`、`finalize_suite_original.py`；它们依赖本地游戏输入并可能执行验证战斗，须按原准备记录运行，不能用空目录代替。当前目录的准备工具清单以 [源码说明](../../Level/Script/README.md) 为准。

另一个历史入口 `Train/train_original_100k.py` 固定两关各100,000步、每5,000步评估，依赖 `train_reference_comparison.py` 中的 `HISTORIES` 本地旧运行。它不是任意关卡/步数的通用命令；可先 `--dry-run`，缺失旧数据时停止，不伪造输入。

## 原版 A / 奖励 B / 技能价值 C

同一冻结包、初始策略与案例下：A = R0；B = 归一化逐战奖励；C = B + 九指标技能价值。比较 C−B 才较接近技能输入的单因素效应；C−A 同时改变奖励。

```powershell
# 先建立对应关卡 A 基线；该入口固定5,000步。
& $py -B Research/Level/Script/Train/train_serial_stage_base.py --package $package --stage 662301 --check-only
& $py -B Research/Level/Script/Train/train_serial_stage_base.py --package $package --stage 662301

# 15,000步对照依赖已完成的A索引与输入审计。
$audit = '<技能库覆盖审计JSON绝对路径>'
& $py -B Research/Level/Script/Train/train_abc_15000.py --package $package --stage 662301 --arm A --check-only
& $py -B Research/Level/Script/Train/train_abc_15000.py --package $package --stage 662301 --arm A
& $py -B Research/Level/Script/Train/train_abc_15000.py --package $package --stage 662301 --arm B
& $py -B Research/Level/Script/Train/train_abc_15000.py --package $package --stage 662301 --arm C --audit $audit
```

C 的审计至少提供 `source`、`sha256`、`stages[stage].eligible`，可包含冻结 overlay 目录及哈希。不可用空文件代替技能库。该脚本复用 `out/BattleLab/level_challenge/*_A_latest.json`，会核对来源包和初始模型。A 的5,000步准备与15,000步对照须分别记录，比较时统一最终预算。

五专场：661301 Adventure、662301 英雄、663301 属性、664301 阵营、665301 Combo。部分专场技能价值零覆盖；不得把这种 C−B 差异解释成技能信息有效。`train_abc_15000.py --check-only` 仍会读取既有 A 索引和审计。

“技能价值输入”不同于预测通关概率的价值教师；后者见 [Value](../Value/README.md)。奖励定义、归一化分母和已弃用模式见 [Rewards](../Rewards/README.md)。
