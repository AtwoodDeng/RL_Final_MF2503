# 关卡挑战：Python + BattleLab PPO 项目结构与实施方案（v2）

日期：2026-11-27。状态：v2 修订设计；复用已有 PVP RL 工程；关卡挑战桥接与奖励尚未实现。Adventure 应答修复已构建并完成4次针对性回归，尚未完成14关全量验证。

## 1 目标与范围

Python 负责实验配置、队伍生成、观测编码、PPO、评测和报告；现有 BattleLab 负责真实关卡生成、候选生成、动作执行和战斗结算。Python 不重写战斗规则、不解析一份不同的效果执行逻辑。

首版训练局内五类构筑选择，不训练组队与养成。组队战力是每个实验开始前确定的环境配置。沿用 [S 规格](../../Docs/specs/2026-11-27_PPO观测四项补充维度_Spec.md) 和 [A 定义](15_A动作空间定义与接口检查.md)：风险、即时伤害、延迟 BUFF、物品、新增战斗效果暂缓接管；普通基础战斗保留。混合事件由固定宿主策略执行并记录覆盖率，不能删除真实效果。刷新首版默认不使用，作为单独可扩展动作保留。

14 关暂按第一章 120101～120114 设计，等待用户对范围问题的回复；不得悄悄用第二章替补缺入口的关卡。每关独立开局，不继承上一关选卡、生命和资源；英雄等级是开局养成等级，不强制覆盖局内正常成长。

## 2 已有能力与必须补齐的边界

| 组件 | 现状 | 首版处理 |
|---|---|---|
| BattleJsonConfig | stage 模式、StageId、playerUnits、等级/星级/装备、seed、maxFrames | 复用真实 stage 模式，保留表内怪物系数 |
| Program --batch-stdin | 常驻进程接收整局配置，运行完整一局后返回结果 | 用于基线和整局评测；它不是逐决策 step 接口 |
| HarnessBattle | 规则策略及部分选卡路由，非策略块：配置 selectionPolicy 时 fallback=100；旧 legacy 原为1，已修正为101 | 增加明确的流程/阶段路由与外部动作策略 |
| FsSelectionContext | 部分状态、候选、合法性信息 | 按 S 规格补充真实快照与解析状态，不把现有日志冒充完整 S |
| 数据库 | out/BattleLab/DataTables 版本快照 | 整个实验固定一个版本，worker 禁止每局自动切换 |
| 批量 level 工具 | 已有队伍预设、关卡解析、整局执行 | 复用调用约定；不直接调用自动调怪闭环 |

现有 level/common.py 的关卡分析在某层有多个 Fight 时只取最高权重行，不能直接当成完整关卡等级目录。新目录导出应遍历所有可达且有效的 Fight 候选，并按 HeadLevel/NextId 验证波次链；与实际 seed 命中的战斗行另行对照。

## 3 现状与复用决定

已存在 `Tools/BattleLab/rl/p10_pvp_rl`、train.py、pyproject.toml、requirements.lock.txt 和 tests；trainer.py 使用 `sb3_contrib.MaskablePPO`。撤销新建第二个 pyproject、独立 PPO/buffer 的方案。

**采用现有 torch + gymnasium + stable-baselines3 + sb3-contrib 栈。** 关卡候选使用 MaskablePPO + 自定义候选 policy。PVP 保留固定槽位组队任务；关卡挑战使用局内多阶段选择任务，两者的环境、S/A/R、checkpoint 兼容标识与评测数据相互独立。

拟议结构：

```text
Tools/BattleLab/rl/
  pyproject.toml / requirements.lock.txt    # 沿用唯一依赖配置
  train.py                                # 保留 PVP 入口
  challenge.py                            # 新增关卡挑战入口
  p10_pvp_rl/
    checkpoint.py / metrics.py / cache.py  # 评估后提取/复用通用部分
    level_challenge/
      config.py / catalog.py / teams.py
      bridge.py / env.py / observation.py / actions.py
      rewards.py / boss_metrics.py / policy.py
      trainer.py / evaluation.py / replay.py
  configs/level_challenge/                 # main14、队伍、标定、Boss probe
  tests/level_challenge/                   # 共用原测试工程
Tools/BattleLab/P10Battle.Harness/Rl/
  RlHost.cs / ExternalSelectionPolicy.cs
  DecisionSnapshotBuilder.cs / CatalogExporter.cs
out/BattleLab/rl/level_challenge/            # 独立训练结果命名空间
out/BattleLab/level_challenge/
  实验记录.md
  results/_local/<run-id>/config,raw,logs   # 每次真实实验先登记
out/BattleLab/report/<日期>_<HHmm>_level_challenge.md
```

共享的是基础能力，不直接复用 PVP 特有的固定槽位环境、组队奖励和整局缓存语义。BattleClient 的进程启动/超时工具可抽取，但整局 batch 请求不能替代逐决策协议。Catalog 共用版本导出与校验，扩展关卡链/候选字段。CheckpointManager、MetricsWriter、评测统计/成对seed工具优先复用，消除其中的PVP专用假设后再共享；PVP原有测试必须继续通过。

manifest 和 cache key 增加 task=level_challenge、S/A/R版本、关卡/队伍/协议指纹、probe变换版本、策略版本及动作前缀；不能仅按 seed 缓存策略相关结果。训练中的 decision 不使用整局结果缓存。禁止关卡 checkpoint 误加载成 PVP checkpoint。

依赖版本沿用现有 lock，不新增自研 PPO。MaskablePPO 保留其 rollout/GAE/优化器实现，定制 policy 与环境；通过 action_masks 接口提供 mask，评估使用可传 mask 的适配器。产物仍全部落 out，工具目录不写缓存。

## 4 Python 与 BattleLab 协议

新增 `--rl-stdio` 模式，与旧 `--batch-stdin` 分开。一 worker 对应一个 Harness 进程，初期串行一 worker 跑通，再扩展至 2～4 worker。协议使用 UTF-8 单行 JSON，stdout 仅协议，日志走 stderr；Python 持续排空 stderr，防止管道写满死锁。

消息流程：

1. Harness 返回 `hello`：协议版本、S/A schema、数据指纹、支持能力。
2. Python 发送 `reset`：episodeId、stageId、队伍配置、seed、waveSeed、超时预算。
3. Harness 自动运行至受支持的选择点，返回 `decision`：episodeId、decisionId、phase、候选、mask、结构化状态、快照版本。
4. Python 发送 `action`：episodeId、decisionId、snapshotVersion、candidateIndex。
5. Harness 校验并映射实际 payload；继续至下一 decision 或返回 `terminal`。
6. `close` 正常结束；协议/进程失败返回 error 或由 Python 标记基础设施失败。

reset 可以直接遇到终局，例如全关没有可接管的选择。动作过期、mask 外、索引越界一律报错，不夹取、不替选后伪装策略样本；enum 用候选实际 payload。纯确认不产生 PPO step。若接入刷新，成功刷新返回新 decisionId。

失败进程中尚未完成的轨迹作废；最多一次相同配置与种子的诊断重试，保留两次 attempt，不选胜利结果替换失败。游戏失败、maxFrames 截断、协议超时、进程崩溃分别统计。若未来对时间截断做 value bootstrap，必须有真实截止观测；缺失时丢弃该训练轨迹，不能用上一个决策冒充。

## 5 首版 14 关及战力配置

以下为本次外部表静态读取：BigMapLevel + MapLevel + P10BattleEvent + 有效 Fight 候选。运行前须由固定 bytes 再导出核对。

| Stage | Fight 怪物等级 | HeroLimit | 首版人数 | 开局英雄等级基准 | 现有推荐战力记录（未验证指纹） |
|---|---:|---:|---:|---:|---:|
| 120101 | 1 | 0 | 2（实验约定） | 1 | 1400 |
| 120102 | 1 | 2 | 2 | 1 | 2000 |
| 120103 | 1 | 2 | 2 | 1 | 900 |
| 120104 | 3 | 2 | 2 | 3 | 2000 |
| 120105 | 3 | 2 | 2 | 3 | 800 |
| 120106 | 3 | 2 | 2 | 3 | 1800 |
| 120107 | 3 | 3 | 3 | 3 | 800 |
| 120108 | 6 | 3 | 3 | 6 | 2300 |
| 120109 | 8 | 3 | 3 | 8 | 850 |
| 120110 | 9 | 3 | 3 | 9 | 1300 |
| 120111 | 10 | 3 | 3 | 10 | 850 |
| 120112 | 11 | 3 | 3 | 11 | 无主线入口记录 |
| 120113 | 12 | 3 | 3 | 12 | 850 |
| 120114 | 10 | 4 | 4 | 10 | 2500 |

120112 在 BigMapLevel/MapLevel 中存在三波配置，但本次未出现在 MainScene 的主线入口集合。不能因此报告 14 关均为正式可进入主线；它作为待核实的显式测试 Stage 保留。120114 等级低于 120113 是当前表值，不擅自按序号改成递增。

### 5.1 人数、阵容与等级

- HeroLimit>0 必须恰好上阵该人数，匹配 DlgBattlePrepare；0 表示不限制，不表示零人。120101 默认两人以对齐后续前期关卡，此为实验选择。
- 每种人数预置两个合法阵容 A/B，分别包含前排承伤与输出，三/四人阵容再包含续航或第二输出。按真实英雄类型和位置规则配置，不直接截取现有六人队前 N 人。
- 每个关卡基准等级取可达 Fight 的最高有效 MonsterLevel；不存在 Fight 时停止自动配置并单独标记。此为首版实验口径，不声称等同游戏官方推荐等级。
- 初始星级固定合法的 0 星；装备从无装备/低阶装备开始，强化等级受装备 MaxLevel 等实际约束。禁止直接复制现有六人 Lv30、武器强化30的预设到前期关卡。
- 人数、英雄、等级、星级、装备、槽位和开局技能状态全部落 teams.json；不直接覆写攻击/血量来凑战力。

### 5.2 战力是结果，不是额外倍率

先确定人数和等级基准，再通过合法装备配置形成队伍。**不能仅按“关卡等级×人数”伪造战力**。由 Harness 复用游戏实际英雄属性与战力计算入口导出每人及队伍总战力；若独立包尚未覆盖该计算，先补齐并与客户端对拍，期间字段为 unavailable，不能把 Python 自定义评分命名为正式战力。

已有 MainStageRecommendation.json 只能在数据指纹匹配、标定人数/阵容口径可核实时用作参考。当前数值不单调，且本次未核验这些条件，不直接作为强制目标。人数是硬约束；等级是标准测试基准和可标定变量，推荐战力只是软参考；合法装备无法接近时报告实际差值，不改变人数或暗改怪物。

生成弱/基准/强三个配置档：先保持英雄与等级相同调整合法装备；无装备/0星仍全胜时，challenge 标定允许英雄等级在 [1, Lbase] 内下调，逐级搜索。人数与合法位置保持不变；Lbase=1 仍全胜时不再降级，转 Boss probe 或仅端到端验证，不伪造负装备或改属性倍率。先用基准档跑通全关，再以弱/强档检查模型是否只在某个强度成立。标准等级档保留作端到端对照，下调等级仅进入独立challenge配置。

可选训练校准仅使用独立 calibration seeds 与固定 seededRandom 策略：每关每队先 5 局，明显全胜/全败时在上述区间调整等级/合法装备并复测，最多三轮。校准用于发现没有学习信号的配置，不以小样本通过率宣称收敛。保留按等级生成的原始标准配置；校准出的 challenge 配置另名保存。最终测试不再校准，不调怪物，不按 PPO 胜率反向调整环境。

## 6 S/A/R 与 PPO

S 使用结构化队伍、候选效果、目标、五类语义、流程阶段、合法性和解析状态；编码维数从 schema 生成，不继续硬编码旧 282/490 预算。全零、空槽、未知、解析失败严格区分。仅使用当时可见信息，不读后续候选、随机种子和预生成结果。

A 为当前合法候选索引；统一 padded Kmax，在目录审计后确定容量。共享候选编码器 + 队伍/全局上下文 + 每候选标量 logit；mask 后采样，value head 对候选聚合后输出状态价值。候选置换时输出分布应随候选等变，验收比较按 key 对齐的概率；不要求两个独立随机采样结果逐次相同。

标准关保留真实通关 +1、战败0作为对照，同时增加独立 Boss 挑战任务提供连续信号（见下节）。不把技术失败作为战败学习；正常关奖励与 Boss probe 奖励分别版本化。GAE/PPO 按实际受控决策步计算，初版 episodic gamma=1，lambda=0.95；这使同一通关不因 Combo 多一步被额外折扣。二者均配置化并记录。

训练初始建议（映射到现有 MaskablePPO 配置）：learning_rate=3e-4、clip=0.2、epochs=4、rollout=1024 个有效决策、minibatch=128、entropy_coef=0.01、grad_clip=0.5。均为起始实验值，不是已验证最优参数。保存训练时 mask、旧 logp、value、policyVersion；整批 rollout 固定同一策略版本，更新后再采样，拒绝混用过期 PPO 数据。

## 6A 阶段0学习信号审计与Boss挑战

用户提供的实测（本轮未全量复跑）：120108/120111 在10种子下 first/random 全胜；120104/120114 多数 maxFrames 截断。它们不能直接支持原方案的稀疏胜负训练。先修复协议卡死，再区分真实长战斗与重复事件，不能靠下调难度掩盖接口缺陷。

每关每阵容 × first/random × 10～20个成对 audit seeds，报告胜率、截断率、胜率差绝对值、成对胜负分歧、有效选择数及Boss输出差。门禁初始为：正常胜负任务截断率≤5%、每局至少一个受控决策、胜率差≥10个百分点；不满足则只做端到端验证，排除于该任务的PPO采样与学习效果统计，完整列出排除原因。小样本的差异只是筛查，入选后用独立seed复核，不宣称统计显著。

Boss挑战使用独立信号门禁：合法正常结束、非零受控决策，以及两个策略的归一化Boss评分均值差≥0.05或成对差的平均绝对值≥0.05；10～20种子筛查后独立复核。阈值配置化并在看结果前冻结。胜率门禁不适用于无意让Boss死亡的probe，但其指标差异与非零方差必须成立。不能以门禁不通过为由隐藏该关结果。

### Boss探针（拟实现，不改正式关卡）

从选定关卡建立任务专属快照/内存配置，保留前置事件和选卡；只在最后一场、明确绑定的Boss实体初始化时将 HpMax 和当前HP 同乘999。不使用整波 LifeCoef 冒充Boss血量倍率，因为那会同时影响小怪。倍率不改变攻击、防御或全局成长；所有变换记录源表hash、Boss模板/实例身份及倍率。最后一战无Boss标识时必须显式指定目标，不猜最后存活单位。

Boss阶段设固定60逻辑秒，进入该阶段时重置计时和计量；队伍死亡或到达窗口为正常probe终点，提前击杀也正常结束。全局maxFrames仍是基础设施保护，不能把等到maxFrames的截断当probe完成。未到Boss即失败时Boss得分0并报告到达率。HP×999可能改变百分比血量、斩杀及吸血机制，应标记这种分布变化，probe结果不能替代真实关通关评测。

收集：对指定Boss造成的实际有效HP伤害D_out、Boss对原始上阵队员造成的实际HP伤害D_in、吸收/减免伤害（若引擎可提供）、治疗、存活秒数、剩余HP、到达/击杀状态。限定Boss阶段与source/target身份；召唤物输出按归属另记并明确是否并入，TEAM_HOST不算角色。当前BattleRunner已有Damage/DamageTaken累计，但它覆盖整局且FinalDamageList不必然等于截断过量后的有效HP损失，需要新增阶段和目标过滤及伤害口径核验。

用户提出的 `D_out × D_in` 作为原始诊断指标保留，但不直接当默认最大化奖励：承伤可能来自防御差、治疗循环，且Boss血量倍率会放大数值。建议主评分：

- O = clip(D_out / D_ref, 0, 1)，D_ref由独立标定集确定并冻结，不用999倍Boss总HP作分母。
- S = 存活时间 / 60，死亡后不再计时；末时刻存活用剩余有效生命作辅助指标。
- 默认连续奖励 `R_probe = 0.7*O + 0.3*O*S`，无输出不能仅靠存活获得高分。
- 承伤压力诊断 `P = clip(D_in / H_ref,0,1)`，H_ref为开局队伍总HP；另报 O*P 和原始乘积，暂不进入默认奖励。

到达窗口作为有限时域任务真实终止（terminated），时间进度需进入S。与标准通关奖励做分任务训练/评测，初版不把两个口径混成同一分数。若以后以承伤能力为训练目标，先验证该指标不会奖励裸防御或治疗刷伤，再增加单独消融。

## 7 首版测试矩阵与验收

| 阶段 | 范围 | 预算与产出 |
|---|---|---|
| 目录与队伍校验 | 14 关、两个阵容、基准档 | 28 个静态配置；关卡链、人数、等级、装备、数据一致性 |
| 最小冒烟 | 14关×1阵容×2种子×first/random | 56 局；先逐关确认有无真实受控决策，再扩展 |
| 基线评测 | 14关×2阵容×20种子×first/random/rarityFirst | 1680 局；策略使用同一协议、同一动作范围 |
| 训练试运行 | 通过信号门禁的关卡均匀抽样、仅训练 seed | 先 2万有效决策检查稳定性；再决定是否到 10万 |
| 检查点选择 | 每关每阵容独立 validation seeds | 只在验证集选模型，禁止看最终测试集挑 checkpoint |
| 最终比较 | PPO与3基线，同一28配置、各100个test seeds | 11200局；先完成小规模门禁后才执行 |

预算是设计，不代表本轮已执行。calibration/train/validation/test 种子集合互不重叠；每局 seed 与 waveSeed 都显式记录。仅通过阶段0门禁的关卡参与首版训练，最终结果只声称“已见关卡的新种子表现”，不声称跨关卡泛化。阵容 B 若用于训练，也不能声称未见阵容泛化。

报告按关卡给出通关率、置信区间、同种子胜负差、逐战斗波进度、平均有效决策数、五类覆盖率、fallback/未知比例、截断率、技术失败率、吞吐。平均分采用每关等权，不能让长关贡献更多训练步骤就主导评测。记录无策略决策的关卡：它们参与端到端验证但不提供 PPO 学习样本。

结构性门禁：非法执行动作=0；缺失状态不静默转0；同数据同种子同动作回放结果一致；Combo 两阶段及 enum 路由有专项用例；非接管事件不计为模型动作。若 first/random 在全部配置上均全胜或全败，先报告信号不足，不把 PPO 相同成绩当训练成功。

## 8 实施顺序

0. **信号审计**：修复应答后，按6A筛选胜负任务/Boss任务；不合格关卡仍做端到端验证。
1. **目录与队伍生成**：确认14关范围，导出版本化目录、合法阵容和战力；交付 prepare/validate。
2. **真实决策桥接**：新增 RlHost、完整路由、S快照；用 first/random 经过新协议跑56局，与旧结果对拍。未接管的Adventure/Scout/Pact/ExpUpgrade必须正常推进；不得依赖selectionPolicy存在才终止。
3. **观测与动作门禁**：按既有规格完成缺失标记、五类归一、目标/属性；完成属性专项验证后再训练。
4. **Python PPO**：先一关验证采样、梯度、checkpoint/replay，再混合通过门禁的关卡；不绕过未通过的前置门禁。
5. **固定评测**：冻结数据、队伍和模型，完成独立种子评测与报告；之后才扩展刷新、战力档和更多关卡。

主要源码依据：[Harness Program](../../Tools/BattleLab/P10Battle.Harness/Program.cs)、[配置模型](../../Tools/BattleLab/P10Battle.Harness/BattleJsonConfig.cs)、[关卡工具](../../Tools/BattleLab/batch/level/common.py)、[人数校验](../../Assets/Scripts/UI/DlgBattlePrepare.cs)、[主线推荐战力校验](../../Assets/Scripts/DataTableUtil/MainStageRecommendation.cs)、[BattleLab规范](../../Tools/BattleLab/CONVENTIONS.md)。

## 9 AdventureBlock修复与本轮验证

Harness LegacyChoose 原默认返回裸1，Adventure严格只认100/101/102，导致同一block反复弹出。修复位于 HarnessBattle.cs：默认legacy改为codec编码payload1得到101；fixed裸1～99编码为100+payload；已编码值及666保持原样。保留历史右侧选择，不把legacy默认悄悄改成左侧。RL新基线仍显式配置selectionPolicy，所有宿主应答走合法codec；不放宽Adventure业务校验来吞掉错误协议。

本轮构建0警告0错误，使用单独修复产物out/BattleLab/adventure_fix_build。120113、seed/waveSeed=12345、3人Lv12/0星/无装备、maxFrames=10800：旧legacy 10801帧截断；修复legacy与fixedCode=1均409帧通关；显式first 387帧通关。尚未证明全部14关、Scout/Pact/ExpUpgrade均通过。

实验记录：[登记与结果](../../out/BattleLab/level_challenge/实验记录.md)。修复产物尚未覆盖默认harness目录，后续使用标准构建发布或显式指定该DLL。
