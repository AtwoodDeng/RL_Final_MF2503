# 完整阵容胜率预测与搜索

使用v2英雄ID、8维PCA和星级，完整我方6人及对方6人按站位编码，训练二元胜率预测器。搜索始终评价完整合法阵容：32个随机初始点，同排替换与站位交换，最多5轮或4096个不同阵容，输出预测最优阵容。

## 数据准备

导入已有v2运行的`raw/training`目录，要求包含manifest、resolved_config、projection、catalog、vocabulary、trajectories及trajectory_cases。可以指定多个来源，必须具有相同资源和投影指纹。

```powershell
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/lineup_search/train.py prepare --source-runs "<v2运行/raw/training>"
```

只读取来源的train上下文，不导入旧validation/test；按基础双方上下文做约90/10的训练/内部验证分组，忽略候选列表顺序、case ID和战斗seed，避免同一上下文跨分区。重复cache_key去重，冲突结果和技术失败报错。不能把同上下文多套阵容当作彼此独立的验证样本。来源需仍能访问当时的属性表快照。

准备结果在本次`raw/dataset.npz`与`raw/dataset.json`，后者包含输入哈希和资源口径。历史数据形成的预测器属于额外数据路线，不应直接宣称与新PPO等采样预算。

## 训练与真实评估

```powershell
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/lineup_search/train.py train --dataset "<准备运行/raw>" --epochs 30
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/lineup_search/evaluate.py --checkpoint "<训练运行/analysis/best.pt>" --config "<相同资源口径的环境配置.json>" --split test
```

训练仅做离线监督学习，保存验证log loss最佳的`best.pt`、Brier score、校准分箱和逐样本预测。该预测器训练入口暂不提供断点续训；训练轮数可配置。不会在训练中访问真实测试胜负。

真实评估先严格核对属性表、DLL、布局、词表和PCA，再调用既有配对评估器，对比搜索、随机和固定模板。搜索过程中不调用战斗，只在选完阵容后执行计分战斗。`raw/search.jsonl`保存预测分数、选定阵容和候选评价次数；`raw/evaluation.json`保存真实结果和决策耗时。

本目录`results/_local`保存各次输出，`实验记录.md`登记生命周期。训练只归档一份压缩输入与一个最佳模型。8次真实查询辅助搜索不在首版实现中，避免混淆离线策略与在线查询预算。
