# PPO Attention 与 MLP 对照

独立入口，默认使用v2的187项观测。英雄编码25→128→128，2层4头Attention，前馈256维；保留阵营、已选槽位、对方站位和步骤。Actor共享候选评分头，Critic输出状态价值。`--architecture mlp`在同一环境和训练流程下运行原v2网络基线。

在项目根目录执行：

```powershell
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/ppo_attention/train.py validate
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/ppo_attention/train.py train --max-updates 10
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/ppo_attention/train.py train --architecture mlp --max-updates 10
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/ppo_attention/train.py resume --checkpoint "<latest.json>" --max-updates 40
& out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/ppo_attention/train.py evaluate --checkpoint "<best.json>" --split test
```

`max-updates`是本次新增轮数。每轮768步、128局；默认50轮最多6400局，1800秒含180秒收尾。时间不足会提前保存，不能把实际未完成的运行算作50轮。初始、每10轮及结束时验证；默认64验证上下文和256测试上下文。正式多种子、不同战斗seed的联合统计尚需按计划单独运行。

输出在本目录`results/_local/<时间_目的>/`，训练产物位于`raw/training/`。根目录`实验记录.md`记录启动、完成和失败。缓存按运行隔离。检查点保留第0轮、每10轮、最佳和最新；只精简本次运行内部的其余检查点，不触碰历史目录。跨运行最佳指针可能引用父运行，应保留续训链。

未改动旧PPO入口。通过包搜索路径只读复用v2游戏模块，新增配置、网络、训练编排及环境工厂在本目录。检查点记录结构和源码哈希，旧v1/v2存档不能直接在此续训。训练采样错误立即停止，不重置采样器后偷偷继续。

配置校验不执行战斗；实际训练/评估需要已有BattleLab资源。单元测试覆盖合成六步环境中的PPO优化与保存加载，不等于真实战斗或胜率验收。

2026-12-04 的 `../attention_rerun/run.py` 专用对照配置：单环境，546 步（91 局）/批，mini-batch 91，4 epochs，共 63 批，恰好 5733 局；64 验证、128 测试，复用 DQN 的训练上下文顺序与冻结资源。它改变了默认采样批次，不应称为与历史 PPO 完全相同的超参数实验。

当前训练器在每批保存后及验证前关闭自己拥有的战斗进程，保留环境状态与缓存，下次按需重建。单环境专用运行器因此将本轮战斗进程限制为一个；默认多环境入口仍非全局限流。验证/测试增加严格 `account_main` 基线，缺少主力名单时明确报错。每 10 批和结束时验证选模；测试只评估验证最佳模型。
