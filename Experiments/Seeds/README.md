# 不同初始种子：Adventure 双初值实验

[返回实验索引](../README.md)。这是特定关卡、两个种子的历史对照，不是“所有种子训练后必然一致”的结论。

## 入口与参数

- 初始策略评估：`Research/Level/Script/Evaluate/evaluate_initial_seeds.py`。
- 双初值训练：`Research/Level/Script/Train/train_adventure_initial_pair.py`。
- 关卡 661301；种子 20922505 / 20922506；每臂固定10,000决策步。
- 50个队伍、500个配对评估案例；R0，技能价值输入及状态扩展关闭。

```powershell
$package = '<具有历史冻结源码与661301配置的准备包>'
# 会执行真实评估；主进程按脚本预设评估多个关卡，--worker 属内部子任务参数。
& $py -B Research/Level/Script/Evaluate/evaluate_initial_seeds.py --package $package

$initialRun = '<上一步生成且通过核验的初始策略运行目录>'
& $py -B Research/Level/Script/Train/train_adventure_initial_pair.py --package $package --initial-run $initialRun
```

`$initialRun/661301/` 必须含 `config/teams.json`、`config/cases.json`、两个初始模型及对应500行评估轨迹。训练器会验证初始胜场恰为249和4：它是**历史复现入口**，不是接受任意高低初值的通用训练器。数据/源码变化后若断言失败，应记录版本差异，不能删掉断言冒充复现。该初值评估脚本还依赖旧冻结包内根目录形式的 `train_reference_comparison` 导入。

## 比较与结论

原记录为初始49.8%与0.8%，训练后都54.8%，固定500场完整动作序列和胜负一致。来源见 [LEVEL经验总结第6节](../../Report/1206/LEVEL实验经验总结.md)。比较时同时检查逐案例胜负、动作序列、模型步数和checkpoint，不能只比较四舍五入后的通过率。

训练采样随机数也随种子变化，不能把差异全部归因于初始权重。评估行为一致不等于网络权重相同，也不证明新阵容泛化一致。初始模型、逐局记录及最终模型都不提交。
