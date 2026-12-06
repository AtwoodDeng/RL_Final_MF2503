# 随机账号模拟器 v1

独立生成可复现的 12 人账号，不调用战斗、不启动训练。所有账号生成实现位于 `Research/PVP/Script`，不修改项目 C#、数据表或战斗公式。入口 `simulate_accounts.py`；核心为 `p10_pvp_rl/account_simulator.py`，只读 bytes 解析器为 `p10_pvp_rl/account_catalog.py`。Python 3.10+；Excel 输入需要 openpyxl，bytes 快照或已有 catalog 输入仅需标准库。

## 生成规则

- 使用现有 PVP 的 12 英雄名单，每人独立均匀随机 0～5 星；配置缺星级行或英雄 MaxStar 不支持时直接报错。
- 随机阶段 20/30/40，也可指定阶段。近战、远程分别挑最高星的三人为培养主力，同星随机排序；其他六人为替补。培养主力是账号的投入倾向，不限制 RL 最终选人。
- 未指定食物预算时，用六名主力到目标阶段、六名替补到前一档（最低 20）的真实累计食物成本作为参考预算。参考预算不代表最终一定能到达这些等级。
- 预算默认上下浮动 10%；主力分配 80%，替补 20%。两组独立记账，不自动转移剩余预算。
- 所有人从 1 级起步。主力逐轮推进 20→30→40，替补最多前一档，每轮按星级降序培养。只购买买得起的完整档位，不超星级等级上限；不足则保留食物。低预算时允许英雄仍为 1 级。
- 升级严格扣除当前等级行费用，例如 20→30 收取 20～29 行，30→31 才跨下一次突破。完整逐级账本保存 IsAdvance，不用整十规则猜测突破状态。
- 食物（物品 1）是唯一受限资源。纯水（物品 4）及其他升级资源按实际成本计为外部供应，不假装升级只消耗食物。升星、装备取得和强化成本不占食物预算。
- 四槽全部装备：按武器、衣服、头盔、鞋顺序，在各部位合法 ID 中均匀随机；独立配装，可自然形成套装。默认强化 9～11，与装备上限取交集；无合法强化区间或套装引用无效的装备排除并记录。
- 等级不再独立浮动 10%；波动已迁移到账户食物预算。星级与等级不会强制一一对应。

## 命令

在项目根目录执行，使用已安装 openpyxl 的 Python：

```powershell
python -B Research/PVP/Script/simulate_accounts.py --stage 30 --count 2 --seed 20261127 --output Research/PVP/Data/accounts/example1
```

指定食物基数并关闭波动：

```powershell
python -B Research/PVP/Script/simulate_accounts.py --stage 30 --food-budget 473820 --budget-variation 0 --count 2 --output Research/PVP/Data/accounts/exact_budget
```

从已保存的配置快照复现（不依赖 Excel 或 openpyxl）：

```powershell
python -B Research/PVP/Script/simulate_accounts.py --catalog Research/PVP/Data/accounts/example1/catalog.json --stage 30 --count 2 --seed 20261127 --output Research/PVP/Data/accounts/replay1
```

同一版本、配置、catalog 与 seed 产生相同账号。批量账号种子为 seed+i。默认输出为 `Research/PVP/Data/accounts/<时间戳>`，自定义输出也限制在 `Research/PVP` 内，且目录必须不存在。自定义外部表目录用 `--table-dir`；只读已有运行数据快照用 `--snapshot <bytes目录>`，Python 根据生成的 DR 读取定义解析字段，并严格核对行长度，不调用 DLL。

## 输出与接入

- `report.md`：可阅读的星级、等级、装备、食物和纯水报告。
- `accounts.jsonl`：完整账号，含候选列表、培养主力、优先顺序、分组预算、逐级账本、未使用预算、种子和账号指纹。
- `catalog.json`：所需表字段及源文件 SHA256（Excel 六表；bytes 七表，额外包含竞技场时限）。
- `config.json` / `summary.json`：实际参数及预算摘要。

`candidates` 与现有 `HeroSpec` 序列化结构一致。训练集成已提供 `food_account` 模式：双方分别生成完整账号，敌方培养主力组成三近战、三远程并随机同排位置。每局重新生成训练账号，验证/测试账号由 dataset_seed 固定生成。按敌方英雄组合（忽略同排站位）哈希划分 80%/10%/10% 的训练/验证/测试集合；双方养成独立、阶段一致。完整双方账号、账本和采样随机状态进入轨迹及断点。train_cases 仅控制保存的训练预览样本数，不限制动态训练样本量。

训练配置从现有 bytes 快照中用 Python 读取同源费用、星级、装备和竞技场时限，不依赖新增 C# 导出接口，也不自动同步或导表。之前为本任务添加的 C# 成长公式、目录扩展和自检入口已撤回。现有 BattleLab 与客户端成长公式差异仍存在，本模块只生成等级/星级/装备数据，不宣称修复或验证了战斗属性一致性。

## 随机账号训练

使用新配置显式启用，原 `pvp_slim_v1.json` 仍保留固定分布供对照。新旧环境版本不同，旧断点会被拒绝恢复，应新建模型。

```powershell
# 只调用现有 BattleLab；账号配置全部由 Research 下的 Python 读取和生成。
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/train.py train --config Research/PVP/Script/configs/pvp_food_account_v1.json
```

无需为账号生成修改或编译项目。随机账号模式的 catalog、缓存、轨迹、模型和报告均位于 `Research/PVP`；旧固定训练模式的输出位置保持不变。新配置使用现有 `out/BattleLab/harness/P10Battle.Harness.dll`，不使用已撤回修改对应的 `harness-food-account` 实验运行文件。

`experiment_account_smoke.py` 提供独立归档的真实战斗验收，结果位于 `Research/PVP/results/_local`，记录位于 `Research/PVP/实验记录.md`。它只复用现有运行文件，不修改或编译项目。上一轮 C# 修改版本的实验保留为历史记录，不能作为本次 Python-only 版本的战斗对拍证据。本次调整仅做 Python 测试和账号生成验证，没有重跑训练。

## 测试

```powershell
$env:PYTHONPATH='Research/PVP/Script'
python -B -m unittest discover -s Research/PVP/Script/tests -p test_account_simulator.py -v
```

测试覆盖费用行边界、100 个种子的预算守恒与装备范围、高星主力选择、可复现性、零预算、星级上限和非法配置拒绝。
