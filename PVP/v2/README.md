# PVP v2：最终入场属性压缩实验

旧版 `Research/PVP/Script`、旧模型和实验结果保留。此目录包含独立 Python 包 `p10_pvp_v2`、账号模拟器副本、训练入口、缓存和实验产物；不修改 Unity、BattleLab 或配表。v2 的检查点与 v1 不兼容。

## 状态定义

我方12候选、对方6名上阵英雄，每名英雄输入：

- 英雄ID：独立16维可训练 embedding，不参与PCA、不作为连续数值。
- 最终入场属性：24项经 signed-log1p、训练集均值/标准差处理，再投影到8个PCA分量。
- 星级：额外保留 `star/5` 一个数值，因为星级还会影响技能版本，不能仅由属性替代。
- 全局保留6个已选槽位索引和当前步骤。合法动作掩码仍是12位，规则不变。

原始S：`18 × (1 ID + 8 PCA + 1 star) + 6 + 1 = 187`，v1为205，减少8.8%。每名英雄编码器输入 `16 + 8 + 1 = 25` 维，v1为54，减少53.7%。英雄编码器输出128维、上下文256维和PPO超参数不变，因此不应声称整个网络或运行时间同比例缩小。

24项属性：物攻、物防、魔防、生命、攻速、物理增伤/减伤、魔法增伤/减伤、全系增伤/减伤、暴击、抗暴、暴伤加成、命中、闪避、怒气上限、法攻、攻击间隔、治疗加成、受疗加成、效果命中、效果抵抗、充能效率。

## 计算与压缩口径

`attributes.py` 从既有bytes只读加载 Hero、HeroLvUp、HeroStarUp、Equipment、EquipmentEnhance。计算英雄基础与等级成长、当前等级突破属性、当前星级属性、四件装备主属性成长及强化词条，并使用float32中间运算和局内整型截断对齐现有HarnessHeroAttr与P10Ext。百分比、攻速、充能效率为千分制，攻击间隔为千分秒；暴伤是额外加成，不含全局基础暴伤。

这是**当前BattleLab口径的入场属性**：不含研究加成、战斗内Buff、技能触发或套装触发后的动态变化，不代表与现行Unity成长公式完全一致。装备ID不再输入，套装/攻击类型等非数值效果可能因此产生状态信息损失；这是本版需要评估的限制。

PCA仅使用另行生成的512个训练分区账号对局（9216个英雄样本、固定seed2026112901），不使用验证/测试账号或胜负。参数固定后用于全部数据，写入manifest和projection.json，续训必须完全匹配。24项属性的完整原值另存，不因压缩丢弃审计数据。PCA是有损压缩，保留方差不是战斗信息保留率。

## 运行

在项目根目录使用现有Python环境：

```powershell
.\out\BattleLab\rl\.venv\Scripts\python.exe -B Research/PVP/v2/Script/experiment_account_early.py
.\out\BattleLab\rl\.venv\Scripts\python.exe -B -m pytest Research/PVP/v2/Script/test_v2.py -q -p no:cacheprovider
```

实验入口先登记 `实验记录.md`，复制参数、Python源码、既有DLL及bytes快照，再在20/30/40档运行属性对拍，通过后训练10轮并比较初始/最终/固定/随机/高星等级策略。数据在 `results/_local/时间_stats_pca8_v2_early10/`。`raw/training/attribute_cases.jsonl` 保存固定案例的完整属性，`projection.json` 保存压缩参数，原始账号和战斗请求亦保留。

`raw/attribute_validation/comparison.json` 是现有DLL打印的9项入场属性对拍结果，其余15项由同一Python公式计算，但未得到DLL逐项打印的直接验证。
