# 00 · Proposal 与既有设计要点（可直接引用摘编）

> **性质**：只读调研的摘要稿，不含新方案、不含建议性设计，只做「既有设计的可引用摘要 + 缺口清单」。
> **生成时间**：2026-11-15（Asia/Shanghai）。
> **调研范围**：`Docs/Proposal/`（10 份 md） + `Docs/specs/2026-11-05_交互自动化_*.md`（4 份）+ 为核对"仓库现状"而查阅的代码/产物（只读）。
> **只读声明**：本次未修改任何工程代码、未改任何表格/bytes、未运行 harness 或 Unity；仅新建本文件。
> **证据口径**：`路径 §小节` 指原文小节号；`路径:行号` 指当前工作区代码/配置。行号以 2026-11-15 工作区为准。
> **标记约定**
> - 【约定】= 提案/规格已写死的口径，可直接引用；
> - 【实测】= 仓库内有代码或产物证据；
> - 【计划】= 文档里写明但仓库中**未见实现**；
> - 【冲突】= 同一事实存在两套以上口径，引用时必须择一并注明出处。

---

## 1. 项目背景与事实口径

### 1.1 项目是什么（可直接引用的背景三句）

| 事实 | 原文出处 |
|---|---|
| 开发中的 **六人对战 + 肉鸽（roguelike run-building）** 手游；设计数据（数值/卡牌/阵容）**几乎每个版本都在变**，一次性模型几周就过期 | `Docs/Proposal/2026-11-08_RL_BattleLab_Proposal_提交版.md` §1；`2026-11-08_RL_BattleLab_Proposal_一页版.md` Background |
| 两个工程目标：① 局内/局前的**自动决策器**；② 策划侧工具（"这样平衡吗 / 哪些决策真的决定胜负 / 这版该重训什么"） | 提交版 §1；`2026-11-08_课程期末项目要求.md` §7 |
| 研究底座 = **BattleLab**：无头、确定性、可复现，跑的是真实战斗逻辑 + 真实配置表（不是为作业重写的简化仿真） | 内部技术版 §3.1；`2026-11-08_团队分工与周计划.md` §7 |
| 课程/身份：RL Methods and Research Applications 期末项目（占总评 50%），**个人项目**（邓佳迪 260010177） | `2026-11-08_课程期末项目要求.md` §1；提交版 表头 |

> 可引用的"决策面"事实：整个战斗核心只有**一个**物理阻塞点 `IFsBattleGameBlock` / `PopEventBlock`，阻塞到返回码为止；其余（战斗时序、放技能、选目标、伤害）都是游戏自身确定性逻辑 → **动作空间天然离散、同步、帧内、已定义**。
> 出处：内部技术版 §1.1；`Docs/specs/2026-11-05_交互自动化_BattleLab交互协议与策略层调研.md`（下称 **t1**）§2.1。

### 1.2 关卡波次构成（Battle / Stat / Adventure / Pact / Scout / Loot 占比）

两套原始统计（同一份数据、不同切片），百分比为本文按原始计数计算：

| 机制 | 世界地图 BT4（489 关）计数 | 占比 | 主线 BT1（80 关）计数 | 占比 | 内部版口径 | 是否决策点 |
|---|---:|---:|---:|---:|---|---|
| `Battle`（Fight） | 3650 | **33.3%** | 100 | 22.4% | ~34% | 否（确定性战斗） |
| `Stat`（技能/属性/体系/职业三选一） | 3591 | **32.8%** | 256 | **57.4%** | ~33%（主线 ~57%） | **是**（1–3 候选） |
| `Loot`（定时奖励） | 1842 | **16.8%** | 10 | 2.2% | ~17% | 否（定时状态机，**从不 `PopEventBlock`**） |
| `Adventure`（二选一风险） | 1644 | 15.0% | 80 | 17.9% | Adventure+Pact+Scout ~19% | **是**（k=2） |
| `Pact`（契约） | 237 | 2.2% | 0 | 0% | 同上 | **是**（k=2） |
| `Scout`（探索，多轮） | 0 | 0% | 0 | 0% | 同上 | **是**（k=2，多轮） |
| 合计 | 10964 | 100% | 446 | 100% | — | — |

- 计数来源：`Docs/specs/2026-11-06_关卡类型盘点与节奏分析.md` §2.1（主线机制总量 `Stat 256 / Adventure 80 / Battle 100 / Loot 10`）、§2.2（世界地图 `Stat 3591 / Battle 3650 / Loot 1842 / Adventure 1644 / Pact 237`）。
- 内部版口径来源：`Docs/Proposal/2026-11-08_RL_BattleLab_Proposal.md` §1.1 表（Battle ~34% / Stat ~33%（主线 ~57%）/ Adventure+Pact+Scout ~19% / Loot ~17%）。
- 【冲突】Adventure 族占比：内部版 ~19%，按 BT4 实算 (1644+237)/10964 = **17.2%**，关卡分析文档写 **18%**。引用时建议写"约 17–19%（含 Adventure/Pact/Scout）"并注明两处出处。
- 【约定】30 波世界地图的典型节拍：`Stat ×2 → Battle → Loot → Adventure → Battle → Loot → Stat → Battle …`，约每 2.5–3 波 1 战；30 波约 10 战、20 波约 7 战、10 波约 4 战（`2026-11-06_关卡类型盘点与节奏分析.md` §2.2）。

### 1.3 每局"三选一"决策点数量

| 口径 | 数值 | 出处 | 备注 |
|---|---|---|---|
| 提案统一口径 | **5–20 个决策点/局**，每点 1–5 个候选 | 提交版 §2（RQ1）；`2026-11-08_RL_BattleLab_Proposal_一页版.md`；`2026-11-08_Proposal_Final.md` §2 | 对外提交件用这个 |
| 规格侧口径 | **5–15**（Stage 9901 = **5**：4×Stat + Adventure） | t3（`Docs/specs/2026-11-05_交互自动化_RL框架调研与架构建议.md`）§1.3；`Docs/specs/2026-11-05_交互自动化_总体方案.md` §1.5 | 【冲突】与 5–20 不一致 |
| 内部技术版 | 5（Stage 9901）～ ~20（30 波世界地图） | 内部技术版 §1.2 | 与提交件一致 |
| 由机制序列直接数出（抽卡类） | 9901 = 5、9903 = 4、9904 = 7 | 本文按 `2026-11-06_三关卡跑测与数值分析.md` §1 的机制序列逐波计数 | 推导，未含战后升级三选一 |
| 实测（harness，9901） | blockCount = 24，其中真决策 **6**（4×Stat + 1×Adventure + 1×战后 `ExpUpgrade`） | `out/BattleLab/batch/level/9901_batch_probe/runs/r01_s12345/summary.json` | 【实测】说明"每局决策数"是否含战后升级三选一必须写明 |

【约定】决策步数只数**白名单**决策；`Confirm`/`AllBegin` 由 Router 内部应答、**不产生 step**（t3 §4.1、§5.1；总体方案 §1.3）。

### 1.4 单局成本 vs 真实游戏时长

| 指标 | 值 | 出处 / 性质 |
|---|---|---|
| BattleLab 单场（含 `dotnet` 进程启动 + 92/94 张表加载 + battleLog 开，manual 6 木桩） | **0.515 s / 0.516 s**（120 场/61.82 s；1320 场/680.78 s） | `out/BattleLab/report/timing_history_all.md`（2026-11-02/03）【实测】 |
| 纯战斗逻辑（扣掉启动与表加载） | **10–60 ms**（估算，待 G1 实测） | t3 §1.3；内部技术版 §3.1【计划】 |
| Stage 模式单局（9901，8 波含事件波，battleLog 关） | `frames=1676`、`logicSeconds=55.866`、**`realSeconds=0.167`**、`completed=true`、`winTeam=1` | `out/BattleLab/batch/level/9901_batch_probe/runs/r01_s12345/summary.json`【实测】 |
| Unity 单场（PlayMode + 场景 + 资源） | **1–3 分钟/场**；9901 实跑 **246.40 s 墙钟 / 74.73 s 逻辑 / 1121 逻辑帧** | t3 §1.3；`Docs/specs/2026-11-05_最小可行关卡9901_说明.md` §4【实测】 |
| 真实游戏一局 | **3–15 分钟** | 内部技术版 §3.1；提交版 §1.2【约定】 |
| 倍率 | **180–1800×（2–3 个数量级）** | 内部技术版摘要；一页版 Background【约定】 |

【冲突/口径澄清】"0.515 s"与"0.167 s"不是同一口径：前者是**子进程 wall-clock**（含进程启动、表加载、文件日志），后者是 `BattleRunner` 内部 `Stopwatch`（`Tools/BattleLab/P10Battle.Harness/BattleRunner.cs:60/134` 起止），**只覆盖战斗循环**、且该 run 关了 `battleLog`。引用吞吐时必须说明是哪一种，否则会与 Proposal 的 0.5–1.0 s 打架。

### 1.5 数据规模（表数 / 行数）

| 版本 | 数字 | 出处 | 性质 |
|---|---|---|---|
| Proposal 内部技术版 | **92 张表 / 58,830 行**（`Assets/GameRes/DataTables/*.bytes`） | 内部技术版 §3.1 | 【约定】对外提交件**禁止**写这两个数字（`2026-11-08_Proposal写作要求.md` §3.2） |
| 团队文档复述 | 92 张表（58,830 行） | `2026-11-08_团队分工与周计划.md` §7 | 同上 |
| 当前实际（README） | **94 张 / 86,701 行** | `Tools/BattleLab/README.md` §2（`--print-tables` 注释行） | 【实测】口径 |
| 当前实际（表库 manifest） | `fileCount = 94`，`totalBytes = 7,549,250`，version `20261110_183352_7f36b98d` | `out/BattleLab/DataTables/current.json` | 【实测】 |
| 目录物理文件 | `Assets/GameRes/DataTables/*.bytes` = **95** 个文件 | 本次目录清点 | 【实测】 |

【冲突】**行数**两套（58,830 vs 86,701）差异过大，**表数**两套（92 vs 94）。新文档必须二选一并注明口径：建议写"当前 94 张表（本地表库 `fileCount=94`），行数以 `--print-tables` 实测为准"，不要沿用未复核的 58,830。

### 1.6 其他 load-bearing 事实（引用前先知道）

| 事实 | 出处 |
|---|---|
| 关卡总量：主线 80 关（5/7/8 波）、世界地图 489 关（122 副本 × 4 难度，WaveCount 10/15/20/25/30）、挑战 15 关（多为 30 波/10 战）→ 文档写"≈580 个抽卡关卡"（实际 80+489+15 = **584**） | 内部技术版 §3.5；`2026-11-06_关卡类型盘点与节奏分析.md` §1、§2 |
| 七类关卡都有实现，但"世界地图普通/精英/BOSS"实为 **4 档难度**（普通/困难/精英/炼狱），**没有单独 BOSS 档**；竞技场（`ArenaBattle=7`）与资源掠夺（`RadarRaidBattle=8`）**不走关卡表**，运行时 `sceneData` 构建单场 6v6 | `2026-11-06_关卡类型盘点与节奏分析.md` §1 |
| 唯一权威口径是 Unity（浮点/表现/结算）；BattleLab 只做口径验证与批量采样 | t3 §5.5；t2 §7 |
| `Loot` **不是决策点**（定时状态机，从不 `PopEventBlock`）；`Mining` 是**伪决策**（预生成成功序列，点哪格结果相同）；`ClickGambleBeforeBattle` **排除**（UI 内 `Random.InitState(DateTime.Now.Millisecond)`，无头不可复现） | t1 §3.2(e)(f)、§3.3；总体方案 §1.3 |

---

## 2. 4 条 RQ 与假设（H1–H4）、评测协议

### 2.1 RQ 编号体系有三套（必须先择一，否则新文档自相矛盾）

| 体系 | 内容 | 出处 |
|---|---|---|
| **A. 内部技术版：RQ1–RQ4 + H1–H4** | RQ1 能否打过量产启发式；RQ2 哪些学习要素有用；RQ3 是否泛化/记忆；RQ4 是否真是序贯（老虎机对照） | 内部技术版 §2 |
| **B. 提交版：RQ1–RQ3（分层交付）** | RQ1 局内三选一（Base）；RQ2 组队（Advanced）；RQ3 平衡审计（Advanced）；Tier3 = A1 改动学习 / A2 评估预算 / A3a 搜索 / A3b Shapley / A4 LLM | 提交版 §2 |
| **C. 一页版/最终版：4 条 RQ 的功能名写法** | 不写内部编号，只写 Base / Advanced / Further 三层与功能名 | `2026-11-08_RL_BattleLab_Proposal_一页版.md`；`2026-11-08_Proposal_Final.md` §2–§4 |

> README 的一致性要求：一页版是删减版，**RQ、方法、数字必须与长版一致**（`Docs/Proposal/README.md` 文件表下方注）。

### 2.2 H1–H4（内部技术版原文口径，可直接引用）

| ID | 假设（可证伪） | 出处 |
|---|---|---|
| **H1** | PPO 与**调参后启发式**差距 ≤ 3 pp，且比**量产启发式**高 **≥ 5 pp**（95% CI，配对种子） | 内部技术版 §2；提交版 §2 RQ1 |
| **H2** | reward shaping + BC 热启动 在 **≤ 50% 环境步数**内达到启发式胜率 | 内部技术版 §2 |
| **H3** | 未见关卡/阵容胜率差 **≤ 10 pp**；候选顺序置换下动作翻转 **= 0**（构造性不变） | 内部技术版 §2 |
| **H4** | 上下文老虎机只回收 PPO 相对量产启发式增益的 **< 80%**；若 ≥ 80%，**如实报告负结论**并分析原因（短视界、解锁链弱） | 内部技术版 §2；提交版 §2 |

补充假设（提交版 Tier2/Tier3，编号 H2/H3 在提交版被复用为组队/审计，引用时注意歧义）：

| 项 | 目标 | 出处 |
|---|---|---|
| 组队 RQ2 | 未见对手上比 greedy-by-strength 与 bandit **≥ 5 pp**；代理胜率模型在 **≤ 30%** 的模拟评估量下复现排序 | 提交版 §2 RQ2 |
| 审计 RQ3 | 注入 ±10/20/30% 时 **≥ 80% recall**、**≤ 10% 假阳**（控 tie-break 后）；嫌疑清单与手填估值 **ρ ≥ 0.6**；补丁后重审 **≥ 70%** 嫌疑稳定 | 提交版 §2 RQ3 |
| A1 改动学习 | 恢复到 scratch 的 **90%** 性能，用 **≤ 30%** 的 episodes；漂移信号 **≤ 1 次误报/10 次改动** | 提交版 §2 A1 |
| A2 评估预算 | 主动分配使主指标 CI 每模拟局收窄 **≥ 30%** | 提交版 §2 A2 |
| A3a 搜索 | 预算–胜率曲线（**0/8/32/128** rollouts per decision）+ 交叉点 | 提交版 §2 A3a |
| A3b Shapley | 6 槽 MC Shapley + bootstrap 区间，跨 seed 稳定 | 提交版 §2 A3b |

### 2.3 评测协议（可逐条引用）

| 组件 | 约定 | 出处 |
|---|---|---|
| 配对种子 | 同 seed ⇒ 同一套卡牌 offering；所有 arm 用同一 seed 集配对比较 | 内部技术版 §3.5；提交版 §3.10 |
| 样本量 | **≥ 200 局/配置** 才能在 p=0.5 时分辨 **±5 pp**；规格侧另写"200 做趋势、1000 做结论（±3 pp）"【冲突：±5pp vs ±3pp】 | 内部技术版 §3.5；t3 §5.4 |
| 区间 | 胜率用 **Wilson 区间**；连续指标（终局 HP%、通过波数）用 **bootstrap CI** | 同上 |
| 显著性 | 配对胜负用 **McNemar 检验**；补充文档建议加 paired bootstrap + Holm 校正 | 内部技术版 §3.5；`2026-11-08_相关工作检索_RL与游戏.md` §3.2 |
| 泛化矩阵（六维） | 未见种子 / 未见关卡 / 未见阵容（提交版改为未见**对手**）/ 未见难度档（提交版改为**属性配置**）/ **候选顺序置换**（正确性测试，必须逐位一致）/ 表版本漂移 | 内部技术版 §3.5；提交版 §3.10【冲突：两个版本第 2、4 轴不同】 |
| 切分 | `train`（5 波主线）/ `val`（7–8 波主线）/ `test A`（未见主线）/ `test B`（20–30 波世界地图）/ `test C`（未见阵容）；**G2 冻结并写 `dataFingerprint`** | 内部技术版 §3.5；团队分工 §3 W10 |
| 老虎机零假设 | LinUCB（忽略历史）必须作为预注册对照臂；< 80% 回收 → 报告"是序贯" | 内部技术版 §2 |
| theory-lite | 推导 horizon-T 的 MC 梯度方差随 T 的缩放，**预测**分辨 5 pp 需要多少配对种子，再用实测方差校验（不主张新定理） | 内部技术版 §2、§3.5 |
| 负结果 | 未达标/打不过基线/课程有害，都要有专节与解释，不得删除 | 内部技术版 §3.5；课程要求 §6 |
| sim-real 一致性 | 最优策略在 Unity（`UnityPolicyHost` + 9901/9902 测试菜单）复算，决策日志 diff；已知差异（研究效果为 0、`【伤害结算】` 日志被裁）**明确记录而非掩盖** | 内部技术版 §3.5；`Tools/BattleLab/README.md` §6 |

---

## 3. choice-MDP 抽象与契约

### 3.1 域无关抽象（提交版原文口径）

一个 domain adapter 只需提供四样（`2026-11-08_项目想法与扩展方向.md` §1.2；提交版 §3.1）：

```
observe()  -> (context, options[K], mask[K], contextId)
step(a)    -> (next observation, 是否终局)
terminal() -> (outcome: 胜/负, 资源, 进度, 时长)
hash()     -> 候选集合指纹（漂移检测）
```

- 决策点 = 上下文 + **带有效性掩码的候选集** + **稳定的候选集指纹**；adapter 推进模拟器并返回终局结果；policy 返回选择；router 负责编码/校验/落日志（提交版 §3.1）。
- **版本指纹** = 设计参数 hash + 候选集 hash + 观测 schema 版本；这是"改动感知学习"与"漂移安全回放"的前提（提交版 §3.1）。
- 学习目标 `max_π E[Σ γ^t r_t]`，**主奖励只在终局**；策略对选项集合做**置换不变**打分（想法文档 §1.2）。

### 3.2 episode / state / action / transition / reward（内部技术版 §3.2 逐条）

| 要素 | 既有定义 | 出处 |
|---|---|---|
| **Episode** | 一个 stage id × 一套英雄阵容 × 一个全局 seed；horizon `T` = 白名单决策数（5–20） | 内部技术版 §3.2 |
| **State** `s_t` | 三段：① **global block**（波次 index/total、波机制 one-hot、usedRarity、存活数、队伍 HP/MP/护甲%、票券数、决策序号、归一化逻辑时间）；② **unit block**（6 槽 × {present, alive, position, hero id, HP/MP/护甲%, 物攻, 法攻, buff 计数, 技能数}）；③ **candidate block**（K 槽 × {rarity, layer, skill-logic type, scope, target-hero slot, card family one-hot, `continuesBuild`, 英雄/体系亲和, 重复标记, weight, 有效性掩码}）+ `candidateHash` | 内部技术版 §3.2（维度细则见 t3 §4.3） |
| **Action** `a_t` | `a_t ∈ {0..K-1}`，须满足 mask；`Confirm` 类块由 router 应答且**不产生 step**；`Gamble` 块**排除**（结果由墙钟 UI seed 决定，不可学） | 内部技术版 §3.2 |
| **Transition** | 确定性战斗核心 + 卡池采样；同 seed + 同动作序列可**精确复现**轨迹（由回放验证） | 内部技术版 §3.2 |
| **Reward** | 在 **Python 侧**由 episode 记录计算（可离线重算），`rewardVersion` 写入每份报告 | 内部技术版 §3.2；t3 §4.4 |

### 3.3 Reward 表（逐项数值，默认集 = 前 6 项）

| 项 | 数值 | 目的 | 出处 |
|---|---|---|---|
| 结果 | **+1.0 胜 / −0.5 负 / −0.5 超时** | 主信号 | 内部技术版 §3.2；t3 §4.4 |
| 波次推进 | **+0.02 × 已清敌波数**，**+0.05 × 已过事件波数** | 防"刷第一波" | 同上 |
| Boss | **+0.10** | 关卡高潮 | 同上 |
| 存活 | **+0.30 × 终局队伍 HP 比例** | 唯一稠密、与结果相关的信号 | 同上 |
| 时长 | **−0.001 × 逻辑秒** | 反拖延，刻意给小 | 同上 |
| 无效动作 | **−0.05 / 次**（掩码外或 `stale`） | 防策略退化 | 同上 |
| （补充项）掉落/资源 | **+0.005 × 收集物品数**、**+0.002 × 票券** | 仅塑形 | t3 §4.4（内部技术版未列） |
| （补充项，**默认关**）伤害塑形 | **+0.1 × 造成伤害 / 敌方总血量池** | 极易被"只堆伤害不推进"刷分 | t3 §4.4 |

- 消融三档：① 稀疏（仅结果）；② 稀疏 + 存活；③ potential-based shaping，`Φ` = 逻辑回归预测的胜率（检验 Ng et al. 1999 的策略不变性，且 Φ 是**学出来的**，不是给定的）。
  出处：内部技术版 §3.2。
- 【冲突】早期 P5d 草案写 **`lose −1`、每过敌波 `+0.1`**（`Docs/specs/2026-11-03_BattleLab事件波与策略系统_Plan.md` §6），与后来定稿（−0.5 / +0.02 / +0.05）不同。**以定稿为准**，旧值只在追溯早期规划时引用。

### 3.4 `obsVersion = 1` 草案字段（t3 §4.3）

- 形态：定长 `float32` 向量，全维归一化到 `[-1,1]` 或 `[0,1]`；缺失 = 0 + mask 位；**特征字典（角色/职业/卡 key → 编号）导出为 `obs_schema.json`，训练与推理共用一份**。
- **A. 全局段（约 20 维）**：`waveIndex/totalWave`、`waveType` one-hot（Enemy/Fight/Stat/Loot/Adventure/Pact/Scout/Mining…）、决策序号/上限、`roundIndex/totalCount`、`usedRarity`（**一律取 GE 的 `UsedRarity`，不自己重算**）、逻辑时间/上限、队伍存活数、队伍 HP/MP/护甲%、票券数/是否满、已选卡/体系/职业数、敌人存活数。
- **B. 单位段（≤6 槽 × 约 16 维）**：present/alive/dead(mask)、站位 one-hot + 槽位、角色身份（schema 编号，未知走 hash bucket）、职业/流派、HP%/MP%/护甲%、攻/法攻/防/法防（按表基准归一）、攻速/攻击间隔/移速、已获技能数、关键 buff 数（好/坏）。
- **C. 候选段（K ≤ 6 槽 × 约 14 维，不足补 0 + mask=0）**：slot / valid、rarity / luckLevel / ticket / layer、`skillLogicType` one-hot（Default/Base/Core）、作用域 one-hot（ALL_PLAYER / TEAM / 具体英雄 / 空）、目标单位 one-hot（6 槽）、卡类别 one-hot、**`continuesBuild`（父卡已选）**、`heroAffinity` / `classAffinity`、`dupPicked`、`isSurvival`、`weight`。
- **观测禁止项（泄漏防线，缺一不可）**：① 波次表里**未来波**的敌人/事件配置；② 随机种子 / `P10WaveSeedProvider` 状态；③ 候选池**全量**（只能看已出现的候选）；④ `BattleEventUtility` 里下一轮缓存；⑤ 任何 `#if UNITY_EDITOR` 调试字段（`P10BattleAuditTrace` 只用于奖励计算，不进观测）。
  出处：t3 §4.3；t1 §5.3；总体方案 §7 R16。
- 提交件对应写法（读者中立版）：state = 候选集（属性、可用性、与既往选择的关系）+ **玩家自己的队伍阵容**（含已装备配置）；"没有战斗内部状态、没有敌方阵容、没有隐藏信息"（提交版 §3.2；一页版 Base 段落）。
- 【实测】代码里 Builder 的注释已声明同一排除项：`Assets/Scripts/FrameSyncBattle/Core/Logic/Policy/FsSelectionContextBuilder.cs:12`（"不采集 Mining 预生成成功序列、Scout 成功队列、随机种子等未来信息"）。但 **`FsObservationBuilder` / `obs_schema.json` 在仓库中不存在**（本次全仓检索无匹配）→ obs 定长向量仍是【计划】。

### 3.5 动作掩码、candidateHash、置换不变编码器

| 概念 | 既有裁决 | 出处 |
|---|---|---|
| 动作掩码 | Index 族 `mask[i] = o.Selectable`；Binary 族 `[true,true]`；EnumChoice 族的 mask **必须由 GE 的 `LeftUpgradeType/RightUpgradeType` 派生**（按 1..7 全开会落到 `_finishState` 静默跳过整轮升级）；越界动作 clamp + warning，**绝不直接 `items[idx]`** | t1 §8.2；t3 §4.2；总体方案 §2.3 规则 3 |
| 候选 key | `Key = eventId + ":" + layer + ":" + candidateKey[: + ":" + charId]`；`candidateKey` = `BattleSkillSelectionItem.SkillSelectionKey`，或 `"side:left"/"side:right"`（Adventure/Pact）、`"scout:cancel"/"scout:confirm"` | 总体方案 §2.4；t3 §4.2 |
| candidateHash | `FNV1a32( join(sorted(Key), "\n") )`，**与顺序无关**；日志同时记 `slot`（复现 code）与 `key`（跨表版本可追溯）；hash 不符 → 判"候选漂移"，**拒绝策略动作并回退 Fixed** + warning | 总体方案 §2.4；t3 §4.2 |
| 置换不变编码器 | 共享候选编码器 + **对候选集做掩码自注意力**（pointer-network 式打分头），条件于 global/team 上下文 → 构造性置换不变 + 干净 masked categorical + 可解释注意力权重；消融：平铺拼接编码器（暴露位置偏置）、两级头（卡族→候选） | 内部技术版 §3.3；提交版 §3.1；想法文档 §1.2 |
| 为什么必须置换不变 | 候选顺序会随表/权重/幸运/种子变化；平铺拼接会**学到展示顺序**，候选顺序漂移时静默选错 | 内部技术版 §1.2；t3 §0.2 D6 |

### 3.6 决策日志 `decisions.ndjson`（真源）

- **定位**：每次决策 append + flush 一行；`summary.json` 只放聚合与指针（保留原 `blocks[]`）；"崩溃也留轨迹"（t1 §7.2；总体方案 §2.5）。
- **必填字段**（Phase 1 冻结）：`schemaVersion/runId/episode/seq/frame/drive/policy/policySeed/decisionSeed/mechanism/processor/state/blockKey/kind/binary/round{index,total}/context{mapId,waveIndex,totalWave,eventId,eventLayerId,rarity,waveSeed,lucky,usedRarity}/candidates{count,hash,items[slot,key,characterId,logicType,rarity,luck,ticket,selectable]}/mask/action{slot,code,key,fallback,reason}/snapshot{alivePlayers,aliveEnemies,hpPct,mpPct,tickets,lucky,level,exp}`。
- **规则**：`seq` 全局自增是轨迹主键，`round.index/total` 只描述"同波第几轮"；**空候选也要写一行**（`count=0, action.skipped=true`），否则"决策点静默消失"无法统计；`drive ∈ {host, autoAnswer}`，**两种数据集不得混训**；Phase 2 追加 `obsVersion/obs[]/mask[]/rewardVersion`，raw 字段不变。
  出处：t1 §7.1；总体方案 §2.5。
- 【实测】`FsPolicyDecisionRecord` 已实现（`schemaVersion=1` + `ComputeCandidateHash`，`Assets/Scripts/FrameSyncBattle/Core/Logic/Policy/FsPolicyDecisionRecord.cs:19/61`）；Harness 侧由 `Program.cs:206` 写 `decisions.ndjson`（`--print-decisions` / `logDecisions`）。

---

## 4. 训练与基线

### 4.1 主算法（提交件原样口径）

**masked PPO + GAE**，含：advantage/value 归一化、熵正则、clip 调参、可选 **BC 热启动**、**课程学习**；策略网络 = 候选编码器 + 掩码注意力（置换不变）；规模刻意小：MLP torso **2×256**，`≤ 10⁵–10⁶` env steps，**CPU 训练足够**（GPU 是 bonus）。
出处：内部技术版 §3.4；提交版 §3.2；一页版 Base 段落。

- **BC 定位是消融而非假设**：受 Gold-Standard 2026 与 masked-PPO 研究的证据影响，"克隆"写成 ablation，不写成"必然提效"。
  出处：内部技术版 §3.4；提交版 §3.2；`2026-11-08_相关工作检索_RL与游戏.md` §3.1。
- 实现路线：CleanRL 风格单文件（`Categorical(logits.masked_fill(~mask, -1e9))`）或 SB3 `MaskablePPO`；**RLlib 太重、SB3 原生 PPO 不支持 mask、ML-Agents 不适用**（t3 §3、§0.2 D4）。
- 并行：**8–16 / 8–12 个 harness 进程**（一进程一 env），因为 Core 全是进程级静态单例（`P10WaveSeedProvider.Custom`、`BattleEventUtility`、`P10BattleAuditTrace`、`FsBattleLog.Sink`、`Cfg.Ins`）。
  出处：t3 §8 R4、§5.1；团队分工 §4。

### 4.2 训练/对照 arm（表里 9 行，文本口径 8 arms）

| # | Arm | 内容 | 为什么要 |
|---|---|---|---|
| 1 | Random over valid slots | 掩码内均匀 | sanity floor，检测掩码/解码是否坏 |
| 2 | First option | BattleLab 现状行为 | 环境默认行为 |
| 3 | Rarity-first / hero-first | Core 已有两个平凡内置策略 | 弱脚本参照 |
| 4 | **Production heuristic** | 把 `BattleAutoDecision` 打分下沉为 Core `HeuristicPolicy` | 真正要打的基线 |
| 5 | **Tuned heuristic** | 在验证集上对启发式的 **6 个权重**做网格/随机搜索 | **强基线**；没有它"打赢启发式"不成立 |
| 6 | Contextual bandit | 对候选特征做 LinUCB，**忽略历史** | 序贯 vs 老虎机的零假设（RQ4） |
| 7 | **Masked PPO**（主） | PPO-clip + GAE + masked logits + 熵 + 2×256 MLP | 主臂 |
| 8 | PPO + BC warm start | 克隆量产启发式动作后微调 | 样本效率臂（RQ2/H2） |
| 9 | PPO + curriculum | 难度排序关卡套件（胜率↑ ⇒ 更难） | 泛化臂（RQ3/H3） |

- 出处：内部技术版 §3.4。
- 【冲突】表里 **9 行**，正文与团队文档按 **8 臂**算（"≈ 8 arms × 3 seeds × 600 episodes ≈ 14k episodes"）；G2 只要求 **7 条基线**（random/first/rarity-first/hero-first/量产启发式/调参启发式/LinUCB）跑通。引用时写"8 个 arm（其中 rarity/hero 两条平凡策略合并计 1 个 arm）"最安全。
- 基线口径细节：量产启发式权重 = `unlock 280 / core 240 / continuesBuild 350 / heroAffinity 85 / archetype 180 / rarity 12`，另含 `survival && lowHp ? 500`、`Preference==Survival && survival ? 450`、`Preference==Offense && !survival ? 180`；同分按 `Key:hero` 字典序（避免固定位置偏差）。
  出处：内部技术版 §1.1；t2（`Docs/specs/2026-11-05_交互自动化_Unity侧现状与改造点.md`）§1.3 打分式。
- 【缺口】`FsHeuristicPolicy` **在 Core 中不存在**（Policy 目录只有 `FsFixedPolicy / FsSeededRandomPolicy / FsRarityFirstPolicy / FsHeroFirstPolicy`）。量产启发式目前仍只在 Unity 的 `BattleAutoDecision`（`Assets/Scripts/FrameSyncBattle/Unity/BattleRuntime/FsBattleAutoInteractionUnity.cs:753-856`）。

### 4.3 吞吐估算与工人数

| 项 | 值 | 出处 |
|---|---|---|
| 单进程目标 | 常驻 stdio 后 **~10–20 episodes/s/core** | 内部技术版 §3.4 |
| G1 门槛 | **≥ 5 episodes/s/core** | 内部技术版 §7（W9 G1）；团队分工 §3 W9 |
| 工人数 | **8–12**（机器 ~20 逻辑核）；t3 写 `N = min(核数−2, 8~16)` | 内部技术版 §3.4；团队分工 §4；t3 §5.1 |
| 内存 | 每 env 进程约 **80–150 MB**（表常驻）→ 8 进程约 1–2.5 GB | t3 §2.2(c)、§5.1；总体方案 §8② |
| 训练规模 | `10⁵–10⁶` env steps；消融矩阵 8 臂 × 3 seed × 600 局 ≈ **1.4 万局**（≈0.5–1 h 采样） | 内部技术版 §3.4；团队分工 §4 |
| 总算力 | **≤ 300 CPU-hours，≤ 20 GPU-hours**（内部技术版写 **≤ 200**）【冲突】 | 提交版 §6；一页版 Resources；内部技术版 §6 |

---

## 5. 分阶段路线图、验收标准与仓库现状

### 5.1 Phase 0–3（总体方案的"最终架构"版本）

| 阶段 | 目标 | 验收（可执行判据） | 估算 | 出处 |
|---|---|---|---|---|
| **Phase 0** 跑道修复 | 构建绿 + BattleLab 能跑**事件波**（否则三选一在无头里"一次都跑不到"） | ① `build.ps1` + `check-gates.ps1` 绿；② `event_stat_smoke.json`（敌波+Stat+敌波）`completed=true` 且日志有 `[P10BattleEvent_Stat][Trace]` ①~⑧；③ Stage 9901（或等价 8 波）跑通、波序与 Unity 一致 | 3–5 人日 | 总体方案 §0.2 |
| **Phase 1** 随机策略 + 决策日志 | 每类交互被带种子的随机应答；同 seed 可复现；决策可审计 | V1 逐字节回归 → V2 随机一致/分布/对账 → V3 Stat → V4 Adventure/Pact/Scout → V5 契约冻结 | 5–8 人日 | 总体方案 §0.2、§4.1 |
| **Phase 2** 策略外接 + Python env | Python 把 BattleLab 当 gym 式 env，批量采样 + 四基线 + 吞吐实测 | ① 200 局吞吐实测（单进程 + 8 进程扩展比 **≥6×**）；② 多决策 episode 跑通且 obs/mask/hash 双侧断言一致；③ 四基线报告落 `report/`；④ 同 seed 轨迹逐行一致；⑤ 超时/非法动作只回退不中断 | 5–8 人日 | 总体方案 §0.2、§4.3；t3 §6 Phase 2 |
| **Phase 3** RL 训练闭环 | 训练出显著优于随机的策略，且可确定性回放/评估 | ① 过拟合 sanity：单 config `winrate ≥ random+20pp`（或给出不可学证据）；② 泛化：未见 seed 集 `≥ random+10pp`；③ 确定性逐位一致；④ ONNX（若做）与 Python 侧胜率差 ≤1pp；⑤ Unity 里程碑对拍 `winTeam` 一致 | 10–15 人日 | 总体方案 §0.2；t3 §6 Phase 3 |
| 依赖 | Phase 0 → Phase 1 →（Phase 2 只依赖 V2/V5，可与 Phase 1 后半并行）→ Phase 3 | | | 总体方案 §0.2 表下注 |

### 5.2 P5a–P5d（2026-11-03 原始规划，被上面吸收）

| 阶段 | 内容 | 验收锚点 | 出处 |
|---|---|---|---|
| **P5a** | Harness 事件波接入（仅 Stat）：放宽 `[CFG-010]`、新增 `type=p10Event`、`BattleBuilder` 造事件波、种子走 `P10WaveSeedProvider.Resolve` | `event_stat_smoke` 跑通 + 同 seed 双跑一致 + `[Trace]` ①~⑧ + 9901 波序一致 | `Docs/specs/2026-11-03_BattleLab事件波与策略系统_Plan.md` §3.4 |
| **P5b** | 策略抽象 + Random/First/Fixed + 决策记录（`trajectory.ndjson`） | `first` 与现状逐字节一致；`random` 同 seed 双跑一致 + N=200 局选择分布卡方（总体方案 V2 写 500 局、p>0.01）；轨迹行数 == 决策数 | 同上 §4.5 |
| **P5c** | ObsEncoder（`obsVersion` 版本化）+ StdioPolicy（训练期）+ OnnxPolicy（部署/回放） | echo-policy 驱动跑通整局；同模型 ONNX 与 stdio 选择序列一致；掩码外动作只 warning | 同上 §5.4 |
| **P5d** | RL 训练体系（`Tools/BattleLab/rl/`：env/obs/train_ppo/eval/export_onnx） | 过拟合 `≥random+20pp` 或给出不可学证据；未见 seed `≥random+10pp`；ONNX 回放与 Python 差 ≤1pp | 同上 §6.1 |

P5 的 4 个"本期不支持"边界（引用时别越界）：只控制三选一、**战斗内单位 AI 不介入**；Adventure/Scout/Pact/Loot/Mining/Fight 机制本期不支持（Router 已留位）；一局 = 一个 episode；评估 seed 集与训练**不相交**（同上 §8）。

### 5.3 G1–G4（提案 gate）

内部技术版（5 人版写法）：

| Gate | 定义 | 出处 |
|---|---|---|
| **G1** | Stage 9901 无头跑通 8/8 波、决策被记录、同 seed 一致、吞吐 **≥5 eps/s/core** | 内部技术版 §7 |
| **G2** | 7 条基线在 train/val/test A 有配对种子结果、无 CFG/构建错误、`dataFingerprint` 入库；表格冻结 | 同上 |
| **G3** | PPO 在 val 上达到量产启发式胜率（任意 seed 数）；ablation 表 v1 | 同上 |
| **G4** | 报告+代码+日志冻结；每个数字可追溯到 config + seed 集 | 同上 |

提交版（个人项目版）把 G2 改为"域 A 基线 + **域 B 端到端评估通路** + 评估记账"，G3 改为"RQ1 达量产启发式 + RQ2 首张对照表 + 审计指标实现"（提交版 §7）。**红线**表述在团队文档里：域 B 在 G2 仍未跑通评估通路 → 按提案预注册红线降级为"可行性研究 + 失败分析"，**不把半成品写成结论**（`2026-11-08_团队分工与周计划.md` §5 第 2 条；`2026-11-08_项目想法与扩展方向.md` §9.2）。

### 5.4 仓库现状对照（逐项，带证据）

> 判定标准：✅ 有代码/产物可查；🟡 有实现但与规格有偏差；⛔ 未见实现；❓ 未能核对（本次未运行）。

| 能力 | 状态 | 证据 |
|---|---|---|
| Core 策略层（`Core/Logic/Policy/`） | ✅ | **11 个 .cs**：`FsSelectionKind / FsSelectionOption / FsSelectionContext / FsSelectionContextBuilder / FsSelectionCodec / ISelectionPolicy / FsPolicyDecisionRecord` + `Policies/{FsFixedPolicy, FsSeededRandomPolicy, FsRarityFirstPolicy, FsHeroFirstPolicy}` |
| Core 内置策略 4 个 | 🟡 | 名称 `first/fixed/rarityFirst/heroFirst/seededRandom`（`HarnessBattle.cs:407-431`）；**无 `FsHeuristicPolicy`（量产启发式）**、**无 `FsLegacyFirstPolicy`（历史 payload=1 复现）** |
| Harness `selectionPolicy` 配置 | ✅ | `BattleJsonConfig.SelectionPolicy`（`BattleJsonConfig.cs:37/299-311`）；`logDecisions`（`:45`） |
| Harness **stage 模式**（按 stageId 展开全波次） | ✅ | `waveSourceMode` / `stageId`（`BattleJsonConfig.cs:20-26/152-155`）；`BattleBuilder.cs:14/59` 直接调 `P10StageWaveBuilder.BuildFromStage` |
| Harness **事件波**（Stat/Adventure/Fight 等） | ✅（仅 stage 模式） | 实测 9901：8 波全跑，`blocks[]` 含 4×Stat + Adventure + 2×Fight + ExpUpgrade（`out/BattleLab/batch/level/9901_batch_probe/runs/r01_s12345/summary.json`） |
| manual 模式的事件波 | ⛔ | `[CFG-010]` 仍拒绝非 `enemy`（`BattleJsonConfig.cs:124-125`）；README §6 亦写"event/eventGroup 未接入（P5）" |
| `decisions.ndjson` 落盘 | ✅ | `Program.cs:206-218`；字段来自 `FsPolicyDecisionRecord`（`schemaVersion=1`、`ComputeCandidateHash`） |
| 策略路由范围 | 🟡 | 只路由 `Stat / Upgrade / SkillSelection / SelectUpgrade` 四类文本匹配（`HarnessBattle.cs:445-452`）；**Adventure/Pact/Scout 等 binary 块回退 `code=100`**（`HarnessBattle.cs:190-198`；README §2.1 明文） |
| `round/total` | 🟡 | Harness 固定 `roundIndex=0, totalCount=1`（`HarnessBattle.cs:401-403` → `FromCandidates(..., 0, 1, ...)`；README §2.1）；Unity 页面传真实轮次 |
| 历史行为复现（firstOption=payload 1=中间卡） | 🟡 | 现 `first` 映射为 `FsFixedPolicy(0)`（=100，第一张），**不是**历史的 `code=1`；V1"逐字节回归"锚点未成立 |
| Unity 侧策略宿主 | ✅ | `Assets/Scripts/FrameSyncBattle/Unity/BattleRuntime/UnityPolicyHost.cs`（34.5 KB）+ `Assets/Editor/P10PolicyTestBootstrap.cs`；`PolicyScope{Off, ManagedChoice, AllDecisions}` 三档、**代码默认 `Off`**（编辑器菜单默认写 `all`，见实现记录 §2.1/§2.3）；`Off` 时逐处短路（实现记录 §3） |
| Unity 侧 binary 页（Adventure/Scout/Pact） | ✅（与 Harness 不一致） | 实现记录 §5.3：9902 的 Scout 走 `side:right/101`、Pact 走 `side:left/100`；9901 五组跑测中出现过 1 次 Adventure 转人工（`manualFixtures=1`，见 `2026-11-06_Policy与BattleAutoPlay兼容改造_跑测结果.md` 组 1 判读段） |
| `FsObservationBuilder` / `obs_schema.json` / `obsVersion` | ⛔ | 全仓检索无匹配；obs 仍是 t3 §4.3 草案 |
| stdio 协议 `p10policy/1`（`--serve-stdio`） | ⛔ | 无 `PolicyStdioServer`；`Program.cs` 参数只有 `--print-decisions` 等 |
| Python env / Gymnasium / masked PPO / BC / 课程 | ⛔ | 无 `Tools/BattleLab/rl/`、无 `env.py/ppo.py/reward.py`（本次检索） |
| ONNX 导出 / OnnxPolicy | ⛔ | 无相关符号 |
| 关卡套件切分（train/val/testA/B/C）+ `dataFingerprint` | ⛔ | 文档要求（团队分工 W10），仓库无 `configs/stages/` 或指纹清单；实际可用关卡为 9901/9902/9903/9904/9905/9912 等手工关卡 |
| 确定性/吞吐的正式实测报告 | ❓ | 只有 `out/.../timing_history_all.md`（manual 口径 0.515 s）与 9901 单局 `realSeconds=0.167`；**未见"≥5 eps/s/core"的实测结论** |

### 5.5 实现级差异清单（写新方案时最容易踩的五个坑）

1. **binary 不路由**：Harness 里 Adventure/Pact/Scout 一律 `code=100`（左/取消/拒绝），日志 `policy=fallback`；规格里它们本应是 `Select(k=2), binary=true` 的真决策（总体方案 §1.2、§4.1 V4）。Unity 侧已路由 → **双端行为分叉**。
2. **round/total 恒 0/1**：多轮 Stat/Scout 的轮次在 Harness 不可观测（t1 §8.4 G-RL-5 已有同一缺口记录）。
3. **`first` 语义改变**：历史 `autoRespond.mode=firstOption` 回 `code=1`（= payload 1 = 中间卡）；新 `first` 回 `100`（slot 0）。任何"与历史跑测对比"的结论都要先确认这一点。
4. **无 heuristic 基线**：`FsHeuristicPolicy` 未落地，而它是 H1 的**主对手**。
5. **无吞吐实测**：Phase 2 的"第一件事"（吞吐实测 + 8 进程扩展比 ≥6×）尚未有产物，因此"10⁵ episodes 半小时到一小时"仍是**估算**。

---

## 6. 三份"交互自动化"specs + 汇总案的关键裁决

> 三份调研：t1 = `2026-11-05_交互自动化_BattleLab交互协议与策略层调研.md`（675 行）、t2 = `..._Unity侧现状与改造点.md`（482 行）、t3 = `..._RL框架调研与架构建议.md`（790 行）；汇总裁决 = `2026-11-05_交互自动化_总体方案.md`（566 行，**取代三份的"计划/裁量"部分，三份仍是证据源**，见其文件头）。

### 6.1 策略层位置：**放 Core**（`Assets/Scripts/FrameSyncBattle/Core/Logic/Policy/`）

- 一句话职责边界：**"选什么"归 Core；"什么时候能选、选完怎么演"归 Unity；"没有 UI 怎么跑、跑多少局怎么汇总"归 BattleLab**（t2 §7 末句）。
- 决定性证据（不是偏好，是编译事实）：`P10Battle.Standalone.csproj` 用 `EnableDefaultCompileItems=false` + **227 条显式 `Compile Include`**，**0 条**指向 `Assets/Scripts/FrameSyncBattle/Unity/**`（唯一"UI"文件是纯结构体 `Assets/Scripts/UI/ViewItemStruct.cs`）→ Unity 唯一真实打分器 `BattleAutoDecision` 在 BattleLab 侧**物理不可复用**，私有实现必然双份 → 漂移。
  出处：t1 §5.1；t2 §3.4；t3 §1.2；总体方案 §0.1 约束 1。
- 三条不可动摇约束（总体方案 §0.1）：① 策略不能放 BattleLab 私有；② 回码是"100+payload"单通道、payload 分族；③ 动作的持久化身份是 key 不是下标。
- Core 本期**不拆 asmdef**：`FrameSyncBattle.asmdef` 仍 `noEngineReferences:false`，Core 里 109/210 文件 `using UnityEngine`；拆包需动 HybridCLR 热更注册/link.xml/引用 GUID。过渡 = 目录约定 + `FrameSyncBattle.Policy` 命名空间 + `check-gates` 扫禁用符号（t3 §7.3；总体方案 §3.2 末段）。

### 6.2 `code = 100 + slot` 编码（唯一出口 `FsSelectionCodec`）

```
wireCode = 100 + payload            // 策略/UI 侧构造
payload  = wireCode % 100           // Core 一律按 %100 解码
0        = 未响应哨兵（不是合法 payload）
```

| 族 | payload 语义 | 决策点 | 最终 `FsSelectionKind` | 编码 |
|---|---|---|---|---|
| A 索引 | 0 基候选下标 | Stat 三选一、技能/属性/体系/职业/混池/解锁/角色升级 | `Select` | `slot+100` |
| B 左右动作 | 0=左/取消，1=右/确认 | Adventure、Pact、Scout | `Select`（k=2，`binary=true`） | `slot+100`（=100/101） |
| C 枚举值 | `BattleUpgradeType`(1..7)，**不是下标** | SelectUpgradeType（Debug 链路） | `EnumChoice` | `enumValue+100` |
| D 稀有度 | `BattleRarity` | ClickGamble（**排除**） | —（未来 `Rarity`） | — |
| E 纯确认 | 忽略 payload | NextWave/WaitNext/DisplayRarity/TicketBox/AllBegin 等 | `Confirm` / `AllBegin` | `100` / `0→1` |

- **禁止返回 0**：`FsGameBlockCallbackResult.GetBlockReturnValue()` 会把 0 夹成 1（`Core/Logic/WaveProcessor/FsBattleWaveEventInteract.cs:29-34`）→ 静默错选。
- **策略不返回 wireCode**，只表态"选第几个 / 哪个枚举值"，**编码是 Codec 的唯一职责**（否则 `EnumChoice` 与 `Select` 串味）。
- 越界/非法/策略抛错/`TryChoose=false` → `warning` + 回退 `FsFixedPolicy(slot:0)`（=100），**绝不抛异常**。
- Unity 侧 UI 发码本该走同一 Codec；Phase 1 只**新增**策略路径，**不改 UI 手写 `+100` 点**（E-05 再统一）。
  出处：总体方案 §1.2、§2.3、§0.1 约束 2；t1 §2.2–2.3；t3 §4.1。
- 命名裁决：单层 `FsSelectionKind{AllBegin, Confirm, Select, EnumChoice}`（采纳 t3，驳回 t1 的双层 `FsPayloadKind`；`BinaryAction` 降级为 `Select(k=2)` 的**子类标注**，wire 编码与 Index 完全一致；`Rarity` 随 Gamble 排除）；`FsSelectionOption.Index` → **改名 `Slot`**。出处：总体方案 §0.4、§2.1。

### 6.3 binary 不路由（三处状态必须分清）

| 层 | 状态 | 出处 |
|---|---|---|
| **规格层** | 二选一是**真决策**：`Select(k=2)`、`binary=true`、`slot+100`（100/101），V4 要求"100/101 均能改变结算" | 总体方案 §1.2 表、§2.2 `FsSelectionContext.Binary`、§4.1 V4；t1 §8.2 |
| **Harness 实现** | **不交给策略**：`LooksLikeSelectBlock` 只认 Stat/Upgrade/SkillSelection/SelectUpgrade，其余回 `code=100`；README 明文"`binary`（Adventure/Pact/Scout）块当前**不交给策略**（保持历史行为，日志里 `policy=fallback code=100`）" | `Tools/BattleLab/P10Battle.Harness/HarnessBattle.cs:190-198/445-452`；`Tools/BattleLab/README.md` §2.1 |
| **Unity 实现** | **已路由**（Scout `side:right/101`、Pact `side:left/100`；Pact 有代价契约时按 `AllowPaidPact=false` 转人工） | `2026-11-06_Policy与BattleAutoPlay兼容改造_实现记录.md` §5.2、§5.3 |

> 结论（引用时必须分层的说法）：**规格要求 binary 是真决策；Unity 已接；Harness 未接**。任何"二选一已可训练"的说法目前都不成立；任何"二选一不是决策点"的说法与规格冲突。

### 6.4 round / total（多轮决策）

- 规格：`FsSelectionContext` 带 `RoundIndex / TotalCount`；日志 `round{index,total}`；`seq` 是轨迹主键、`round` 只描述"同波第几轮"；Stat 多轮由 `SetRepeatTime(statData.Count)` 控制，第 2 轮起种子 `baseSeed + index*7919`；**每轮是独立决策点，轨迹与奖励塑形要按轮记录，不能按波聚合**。
  出处：总体方案 §2.2、§2.5；t1 §3.2(a)；`2026-11-03_BattleLab事件波与策略系统_Plan.md` §8-4。
- Scout 多轮：GE **缺 `TotalCount`**（只有 `RoundIndex`），属已知缺口 `G-RL-5`（t1 §8.4）。
- 【实测】Harness 当前写死 `roundIndex=0 / totalCount=1`（`HarnessBattle.cs:401-403`；README §2.1 明确"要按轮次区分请以日志中多次 block/eventId 的先后顺序为准"）。Unity 侧 `FromBinary` 同样固定 0/1，已在宿主侧补写 `ctx.RoundIndex`（实现记录 §8.4）。

### 6.5 观测不采未来信息（白名单 getter）

- 明确排除：**Mining 的 `successList`**、**Scout 的 `successQueue`**（两者都预先全量生成并缓存，属"偷看未来随机"）；Scout 只暴露"本轮风险概率"（UI 本就展示）。
  出处：t1 §5.3 末段；t2 §6 R4；t3 §4.3 禁止项；总体方案 §7 R16。
- 观测装配优先级（Core `FsSelectionContextBuilder`）：① `BattleEventUtility` 静态缓存（**时序安全**：缓存在 `BeforePopGameBlock` 写好，`PopEventBlock` 在其之后）；② processor/state 的 public/反射字段（块键、轮次）；③ GE 订阅（Unity 首选，可取 `RoundIndex/TotalCount/UsedRarity/EventId`）；④ **payload 族判定表按 BlockKey + StateName，不按"候选数"猜**。
- `usedRarity` 一律取 GE 的 `UsedRarity`，**不自己重算**（`DisplayRarity` 上锁链会覆盖 Stat_State 的稀有度解析）。
  出处：t1 §5.3；t3 §4.3 注；`2026-11-03_BattleLab事件波与策略系统_Plan.md` §8-3。
- 变更纪律：**观测字段变更必须升 `obsVersion` 并评审**；`obs_schema` diff 评审 + "打乱未来信息"消融（把该特征置 0 看胜率是否骤降）。
  出处：t3 §4.3、§8 R3；总体方案 §7 R16、§8。

### 6.6 职责矩阵（Core / Unity / BattleLab / Python）

| 事项 | Core | BattleLab | Unity | Python |
|---|---|---|---|---|
| 决策点定义（状态机/候选生成/结算） | **R** | I | I | I |
| 观测 DTO + Builder + mask | **R** | C（验证维度） | I | C（schema 消费） |
| 策略接口 + 内置策略 | **R** | C（装配） | C（复用） | I |
| 编码/解码 `FsSelectionCodec` | **R** | C（测试） | C（UI 必须同源） | I |
| 决策日志 `decisions.ndjson` | I（DTO/接口） | **R**（写盘/采样率） | C（关键打点） | C（消费） |
| 何时可决策（层级/接管/冷却/兜底） | ✗ | ✗ | **R**（`BattleAutoPlay` 不动） | ✗ |
| 无 UI 驱动 / 批量循环 / summary | ✗ | **R** | ✗ | C（进程池） |
| `PolicyAutoAnswer` 开关与防护 | **R**（虚属性+断言） | **R**（唯一允许打开方） | I（永不打开） | ✗ |
| 奖励计算 | I（只提供原始信号 getter） | C（summary 字段） | I | **R**（`reward.py`） |
| 训练 / 评估 / 导出 | ✗ | ✗ | ✗ | **R** |
| 最终口径验证（PlayMode 全流程） | I | ✗ | **R**（`CodexP10RuntimeReplayRunner`） | I |
| 门禁（Core 纯度/构建/确定性） | I | **R**（`check-gates.ps1`、`gen-project.ps1 -Check`） | C（编译绿） | C（评估门禁） |

出处：总体方案 §0.3（定稿版，取代 t3 §7.1）；其中"奖励计算"一行按 t3 §7.1 补全，"门禁"一行两处均有（表述按总体方案）。
"R=负责 / C=协作 / I=知会"。

### 6.7 其他已拍板的裁决（引用清单）

| 裁决 | 内容 | 出处 |
|---|---|---|
| L1 | 策略层放 Core | 总体方案 §0.4；t3 §0.1 |
| L2 | `PolicyAutoAnswer` **允许但默认关**；只在 `#if UNITY_EDITOR || P10_BATTLE_LOG` 编入；只在 `HarnessBattle` 覆写 `AllowPolicyAutoAnswer`；Core 内有 UI 驱动者时断言不生效 | t3 §0.1、§7.2-5；总体方案 §0.3、§7 R2 |
| L3 | **Gamble 排除**（UI 内 `Random.InitState(DateTime.Now.Millisecond)`）；未来若要，先把掷骰下沉 Core 并处理公平性 | t3 §0.1；t1 §3.2(f)；总体方案 §1.3 |
| — | `decisions.ndjson` 是**真源**，summary 只放聚合+指针；`trajectory.ndjson` 合并进同一份 | 总体方案 §0.4 |
| — | 命名：`FsSelectionKind{AllBegin,Confirm,Select,EnumChoice}`、`Slot`、`TryChoose(in ctx, out value, out reason)`、`FsSelectionCodec`、复合 key | 总体方案 §2.1 |
| — | **帧时序勘误**：`PolicyAutoAnswer` 不改逻辑帧数，"每块少 1 tick"说的是**阻塞轮询次数**；差异在 `blockCount/blocks[]/FlowTime` | 总体方案 §1.6②（重要：不要把"帧数不同"写进验收判据） |
| — | **Stat 块键**是 `P10BattleEvent_Stat_Block`（processor 构造后被覆盖），不是 `P10BattleEvent_Stat` | 总体方案 §1.6①（与 t1 §3.2(a) 相反，**以总体方案为准，落地前用 `[FlowTime]` 日志复核**） |
| — | 确定性：`waveSeed ≠ 0`；策略用独立种子（`P10WaveSeedProvider.DeriveSeed`），**不用 `battle.RandomGen`**；每局 `OnBattleClear` + `Reset`；**一进程一局** | t1 §5.4；t3 §8 R4；总体方案 §5 |
| — | 表版本：**冻结快照 + 记 `tableHash`**；表更新 → 重训 + 按新 hash 建新基线；哈希不符标 `stale` | 总体方案 §8③、§2.4；t3 §4.5 |
| — | 产品边界：本期**不替换**产品 `BattleAutoDecision` 托管内核（"策略替换托管"另立需求） | 总体方案 §3.3 末注、§8⑤ |

---

## 7. 与三个新问题相关的既有素材

### 7.1 问题①：三选一 RL（局内序贯抽卡）

| 维度 | 内容 |
|---|---|
| **已有结论** | ① 框架层**没有学术空白**：AutoTavern 2026 已在自建 auto-battler 仿真上做 PPO，Big 2 2026 做了"变长动作 + 延迟奖励"的受控比较，MTG-Causal-RL 2026 用 masked PPO + 预注册统计——所以我们的新颖性必须挂到"真实未改仿真 + 版本化 + 注入式审计 + 跨域对照"（`2026-11-08_相关工作检索_RL与游戏.md` §1.1、§3.1）。② **BC/DAgger 在卡牌实验里没帮上忙**，因此 BC 必须写成消融而非假设（同上 §3.1；内部技术版 §3.4）。③ **规则启发式可能极强**（Dhumbal 2026：88% 胜率 > ISMCTS/PPO），所以"调参启发式"是必须准备的强基线（同上 §1.1）。④ "是不是序贯"本身是**预注册的可证伪问题**，负结论被明确接受（内部技术版 §1.2、§2 H4）。 |
| **已有设计** | choice-MDP（§3.1）；episode/state/action/transition/reward 定义（§3.2–3.3）；reward 6 项数值（§3.3）；obsVersion=1 草案 A/B/C 三段 + 禁止项（§3.4）；mask + key + candidateHash（§3.5）；置换不变编码器 + 两条消融（内部技术版 §3.3）；8/9 arm 与强基线（§4.2）；评测协议（§2.3）；Phase 0–3 + P5a–P5d + G1–G4（§5.1–5.3）；decisions.ndjson schema（§3.6）；决策关键度/失败分类/策略诊断三项分析（内部技术版 §3.6）。 |
| **缺口** | ① `FsObservationBuilder` + `obs_schema.json` + `obsVersion` **未实现**；② stdio env / Python 侧 `env.py/obs.py/reward.py/eval.py` **未实现**；③ masked PPO / BC / 课程**未实现**；④ **`FsHeuristicPolicy`（量产启发式）与 tuned heuristic 搜索都未实现** → H1 的主对手缺失；⑤ Harness 的 binary 块不路由、round/total 固定 0/1 → 动作面与观测面都比规格窄；⑥ 关卡套件切分与 `dataFingerprint` **未落地**（只有 9901/9902/9903/9904/9905 等手工关卡）；⑦ 吞吐正式实测（≥5 eps/s/core、8 进程 ≥6×）**未见**；⑧ 六维泛化矩阵里"未见阵容/难度档"两个轴缺可用的阵容/难度清单。 |

### 7.2 问题②：PVP / 阵容选择（提交版"域 B"）

| 维度 | 内容 |
|---|---|
| **已有结论** | ① 组合选人 + 未见对手泛化**已有人做过**（BERTeam 2024；Fantasy Sports 2024），但"**已知对手 + 固定属性（等级/星级/装备）+ 昂贵模拟评估 + 代理降本**"这套组合没见到 → 仍可立（相关工作检索 §1.2）。② 队伍成分变动会让信用分配失效（Credit Assignment in Open Agent Systems 2025）——提醒"阵容 = 组合信用分配"（同上）。③ 产品场景已确认：**训练/评测用固定 PVE 关卡对手，产品应用是单局 PVP 且选人时可见对手阵容**（想法文档 §9.1 第 1 条）。④ 动作**不含换装**（每个候选自带等级/星级/装备，是状态的一部分）；换装是后续扩展（同上 §9.1 第 2 条；提交版 §1.5 Non-goals）。 |
| **已有设计** | ① 问题设定：**设定 A（对手已知，单智能体）优先**，设定 B（双方交替 draft / minimax）作 outlook（想法文档 §2.2）。② 动作空间三选一：**逐槽位选择（sequential pick）+ 共享候选编码器**（与局内抽卡共用 adapter/encoder，作为"通用框架第二域"验证）（同上 §2.3）。③ 复用 choice-MDP，仅三处改动：学习型代理提议候选 + 仅对 top 候选做少量配对模拟确认；状态含**对手条件化**；竞争基线为**贪心边际贡献 / bandit / 搜索（子集穷举或 BO）**（提交版 §3.3）。④ 昂贵评估的三种降本：代理胜率模型、少 seed + 配对（3–5 个 seed）、分解评估（先单局粗筛，再多 seed 校准前 N）（想法文档 §2.4）。⑤ 指标：未见对手上比 greedy-by-strength / bandit **≥5 pp**；代理在 **≤30%** 模拟量下复现排序（提交版 §2 RQ2）。⑥ 评测轴：held-out 对手切分（提交版 §3.10）。 |
| **缺口** | ① **域 B 端到端评估通路未实现**（"我方阵容 + 对手阵容 → K 个配对 seed → 胜率"这条管线在仓库中未见；G2 红线就是它）；② 代理胜率模型（v0 都没有）；③ 对手池/对手分布**未定义**（现有 PVP 载体是竞技场 `ArenaBattle=7` 与资源掠夺 `RadarRaidBattle=8`，都**不走关卡表**、运行时 `sceneData` 构建单场 6v6 → 无法从表里直接采样对手阵容）；④ "未见属性配置"这一评测轴的配置清单未定；⑤ 组合动作（12P6 ≈ 66 万）与逐槽位两种建模**只做了推荐，未落地**；⑥ 与域 A 共用的 encoder 复用**未验证**（域 A 的 encoder 本身都还没有）。 |

> 补充可引用素材（不在本次指定目录内，但同仓库）：`Research/游戏RL与博弈策略研究综述_2023-2026.md` §4 提到 PTCG-Bench / VGC-Bench 的"队伍构建 × 对手适应"评测协议可迁移（VGC 约 10^139 组队空间），以及"从战斗日志离线学习"的参考管线（2504.04395）。引用时注明这是综述层素材，不是本项目已裁决口径。

### 7.3 问题③：技能数值迭代（平衡审计 / skillval / 预算）

| 维度 | 内容 |
|---|---|
| **已有结论** | ① **"用策略/agent 做平衡诊断"已有明确前身**（Meta Discovery 2024、UBCL 2026、Simulation-Driven Balancing 2024/2025）→ 不能主张"首次用 RL 做平衡"（相关工作检索 §1.3）。② 差异点：**不做自动改数值**，产出"嫌疑清单 + 证据"，并用**注入已知失衡**给审计本身做 ground truth（同上 §1.3 结论）。③ 直接看 pick-rate 会被三个混淆骗到：**可获得性 / 策略偏差 / 阵容-关卡适配**（想法文档 §3.1）。④ "多个等价最优解"会让 dominance 高的卡只是 tie-break 运气（E7；提交版 §3.4 显式把 tie-break 当 nuisance variable）。⑤ 现有数值侧已有**成文预算**，可当审计对照：升级卡预算 = 个人 `+30/++40`、个人成长 `+45/++60`、团队 `+20/++30`、团队成长 `+30/++40`（`Docs/Design/Skill/技能升级伤害提升预算.md`，转引于 `Docs/specs/2026-10-27_升级卡簇跑测v3_预算比对.md` 表头）。⑥ DPS 口径需归一化后才可比（如整对抗组 AOE 的普攻/大招 ×2.2、挂暴击 +50% 测试件的 DPS ÷1.3）——该归一化口径来自仓库既有的英雄平衡技能工作流（`p10-balance-hero` / `p10-balance-class` 技能说明，**非 Docs 文档**），实际跑测已按此出数（参见 `2026-10-27_升级卡簇跑测v3_预算比对.md` §1–§2 的"基准 DPS / 预算 / 判定"三列）。⑦ 现有跑测样例已给出"通过率/伤害/承伤"三层口径（9903/9904/9905 三关全胜，玩家总伤害被怪物总 HP 截断）——`Docs/specs/2026-11-06_三关卡跑测与数值分析.md` §2、§4。 |
| **已有设计** | ① **四指标审计**（每个 option 在 held-out 上下文分布上）：**条件选择率**（chosen when offered）、**统治度**（value-function argmax 的上下文占比）、**价值差**（对最强替代品的 advantage + bootstrap 区间）、**反事实敏感度**（已知扰动下的胜率变化）（提交版 §3.4；想法文档 §3.2 同四指标，另加第五个 Diversity=选择熵）。② **预注册判据**：`dom(e) > 0.8` 且 `Δ(e)` 的 95% CI 下界 > 0 → 疑似过强；`dom(e) < 0.1` 且在 ≥N 个上下文出现过 → 疑似过弱/无意义；与策划边际预算不一致 → 提交人工复核，**不自动改数**（想法文档 §3.2 判据块）。③ **注入验证**：±10/20/30% 扰动 → recall ≥80%、FP ≤10%、与手填估值 ρ ≥0.6、补丁后重审 ≥70% 稳定（提交版 §2 RQ3）。④ **E6-lite**：补丁后**重审 + 漂移检查**（作为"改动感知学习"的轻量版），写进团队文档的 Advanced 层（`2026-11-08_团队分工与周计划.md` 文件头；提交版 §3.4 末段）。⑤ **策略即度量**的定位：策略/价值函数当"廉价估计器"，但必须控混淆 + 用已知扰动验证仪器（提交版 §1.3 第 2 条、§3.4）。⑥ **Shapley 归因**（E8/A3b）：6 槽蒙特卡洛 Shapley + bootstrap 区间，回答"谁真的在扛"（提交版 §3.7 A3b；相关工作检索 E8 行）。⑦ 决策规则前置：高 dominance + 正的价值差下界 ⇒ 过强嫌疑（预注册，避免事后解释）。⑧ **`skillval` CLI 已存在**（`Tools/BattleLab/skillval.py`：`char` 按角色读全部技能树（只读，可直接吃 JSON）、`show` 打印可改 locator、`set`/`patch` 改值；默认 dry-run、默认不重导；`--apply` 落盘前备份 + 回读断言 + 非目标格 0 差异断言、失败回滚；`--regen` 才动 `.bytes`）——数值迭代已有可脚本化的改表通道（`Tools/BattleLab/README.md` §7；`Tools/BattleLab/tools/README.md`）。 |
| **缺口** | ① **审计本身未实现**（四指标无代码）；② **没有价值函数**（PPO 都没有）→ dominance/value gap 无从计算；③ **没有注入扰动的参数机械**（"改 2 个参数 → 重跑"的补丁/评估链未落地；现只有 `Tools/BattleLab/patches/*.json` 这类手工补丁 + `skillval.py` 改表）；④ **"未见上下文分布 D" 未定义**（没有 held-out 关卡套件）；⑤ tie-break 随机化**未实现**；⑥ 与策划预算的**自动对照表**未做（预算是 md 文档 + 人工判定，不是可比数据的结构化清单）；⑦ **E6-lite 的漂移信号/重训决策规则**只有目标（≤1 误报/10 次改动），无实现；⑧ Shapley 工具未实现；⑨ "策略偏好 vs 人工预算"的统计口径（Spearman ρ、样本量）只在提案里出现，无落地脚本。 |

---

## 8. 课程要求与交付物

### 8.1 截止与提交物（课程公告原文口径）

| 提交物 | 要求 | 截止 | 出处 |
|---|---|---|---|
| **Proposal** | 覆盖 6 项：团队成员 / 研究问题 / 计划方法 / 相关工作 / 所需资源 / 分工；邮件发 `guiliangliu@slai.edu.cn` | **2026-11-08（Week 8 前）** | `2026-11-08_课程期末项目要求.md` §5.1 |
| **Final report** | 方法 / 改动或理论贡献 / 结果 / **局限性** / **每位成员贡献**；附代码与材料链接；篇幅 **≤ 8 页**（我方承诺，见内部技术版 §5；课程未规定页数） | **2026-12-06（Week 12 前）** | 同上 §5.2；内部技术版 §5；一页版 Deliverables |
| **Final in-person presentation** | 现场汇报 + **全员参与答疑** | **Week 13–14**（安排待公布） | 同上 §5.3 |
| 代码/产物 | 私有仓库（只读权限给老师）或压缩包；产物进 `out/BattleLab/rl/`、报告进 `Docs/Reports/`（**目录目前不存在**） | — | 团队分工 §6；内部技术版 §5 末段 |
| 一页纸硬指标 | **1 页 A4、≤600 词、英文**；无图；表格 ≤1 个且 ≤5 行；不单列参考文献表 | — | `2026-11-08_Proposal写作要求.md` §0 |

### 8.2 评分（5 × 20%）

| 评分项 | 权重 | 我们的落点（已写在提案里） | 出处 |
|---|---|---|---|
| 问题定义与动机清晰 | 20% | §1–§2：显式 MDP + 分层 RQ + 可证伪假设 + 真实生产基线 | 提交版 §10；内部技术版 §10 |
| 技术正确性与深度 | 20% | 真实仿真、掩码变长/组合动作、置换不变策略、协议/版本治理、确定性 + 指纹 | 同上 |
| 严谨评测或理论分析 | 20% | 冻结切分、配对种子、McNemar/Wilson、六维泛化矩阵、注入 ground truth、方差分析 | 同上 |
| 报告/答辩/支撑材料质量 | 20% | 环境 + 日志 + 代码 + 图 + 仓库内文档；demo-ready 无头 env；报告 ≤8 页 | 同上 |
| 个人贡献与理解 | 20% | 单人多工作流 + 脚本化自检 + §9 优先级表 + 预演 | 同上 |

课程明确：**"不需要昂贵硬件/大算力/正面结果；分析充分的负结果同样有价值"**（`2026-11-08_课程期末项目要求.md` §6 评分说明）。

### 8.3 算力与预算

| 项 | 量级 | 出处 |
|---|---|---|
| 硬件 | 1 台工作站，**~20 逻辑核**；**可选 8 GB GPU**（非必需） | 提交版 §6；一页版 Resources |
| 上限 | **≤300 CPU-hours，≤20 GPU-hours**（内部技术版写 ≤200 CPU-hours）【冲突】 | 提交版 §6；内部技术版 §6 |
| 训练规模 | `10⁵–10⁶` env steps；2×256 MLP；CPU 足够 | 团队分工 §4 |
| 采样预算拆分 | 域 A：8 臂 × 3 seed × 600 局 ≈ **1.4 万局**（≈10–20 分钟纯采样）；域 D：10 改动 × 4 策略 × 3 seed × 300 局 ≈ **3.6 万局**（≈30–60 分钟）；域 B 靠代理 + 只确认 top 候选；搜索 wrapper 只在小 episode 集 | 团队分工 §4 |
| 存储 | 50–200 GB（轨迹 + 日志）；轨迹默认只存 `decisions.ndjson` + summary | 同上 |
| 成本 | ~0（无云、无付费服务、无机器人、无人体数据/玩家数据） | 提交版 §6 |

### 8.4 风险表（两套，按用途引用）

提交版风险表（R1–R9，面向个人项目）摘录：

| # | 风险 | 严重度 | 缓解 |
|---|---|---|---|
| R1 | 决策接口比预期难暴露 | high | 从"覆盖全部决策类型的单关"起步；精选回退套件；决策-only 降级 |
| R2 | 每局决策太少 ⇒ 方差 | high | 更长关卡；配对种子；GAE；区间 |
| R3 | 强调参启发式/搜索胜出 | medium | 当结果报告；重心移到泛化、审计、改动研究 |
| R4 | 域 B 评估太贵 | high | 代理 + 只确认 top；G2 硬门 |
| R5 | 改动研究太"合成" | medium | 扰动真实设计参数；显式写扰动幅度；只声称"在此幅度下" |
| R6 | 搜索 wrapper 太慢 | medium | 固定小 episode 集；每决策 rollout 上限 8–128；把算力曲线当结果 |
| R7 | 审计被混淆/tie-break 假象污染 | medium | 四指标 + tie-break 随机化 + 注入 ground truth + 预注册规则 |
| R8 | 无头与引擎分叉 | medium | 小规模 replay + 日志 diff + 记录已知差异 |
| R9 | 四周单人排期 | high | 分层承诺；预注册裁剪（见 8.5） |

出处：提交版 §8。

内部/规格侧风险表（更细，19 条）：`2026-11-05_交互自动化_总体方案.md` §7（R1 双套策略漂移、R2 `PolicyAutoAnswer` 误开、R3 回码语义串味、R4 越界崩溃、R5 确定性、R6 事件波不可达、R7 事件波 headless 崩溃、R8 静态缓存、R9 决策点消失、R10 Unity 验证脆弱、R11 异常丢 summary、R12 gen-audit 漏编、R13 Gamble 不可复现、R14 伪决策污染、R15 奖励刷分、R16 观测泄漏、R17 表版本漂移、R18 吞吐未知、R19 许可/依赖）。

### 8.5 降级/裁剪顺序（**四套口径并存**，引用前必须择一）

| 出处 | 裁剪顺序 |
|---|---|
| 内部技术版 §8 R6 | drop curriculum → drop Unity replay → drop encoder ablation |
| 提交版 §7、§8 R9 | outlook → A3 → A2 → A1 |
| 一页版/最终版 | Further 按 "test-time search → Shapley → evaluation-budget → change-aware" 顺序先砍（`2026-11-08_RL_BattleLab_Proposal_一页版.md` 末段）；`2026-11-08_Proposal_Final.md` §5 写"按顺序尝试、**砍最后一项优先**"，其列出的顺序是 change-aware / budget allocation / LLM |
| 团队分工 §5 | outlook 原型 → 归因/看板（E-B/E-C）→ 主动分配（RQ6）→ 适配器臂（RQ5 条件部分）→ 域 B 完整对照；**不砍**：域 A 基线表、配对统计、泛化矩阵、审计注入验证、改动研究最小形式（scratch vs warm）、报告 |

其他"降级触发"（团队分工 §5）：事件波无头化卡住 → 只跑 9901 → 再不行用"只有抽卡、战斗用桩"的降级环境；域 B 在 G2 未跑通 → 降为"可行性研究 + 失败分析"；单局决策太少（5）→ 主实验切到 20–30 波世界地图（15–20 决策）；调参启发式压不住 → 当结果报告。

---

## 9. 问题 → 既有设计 → 缺口（三列表）

| 问题 | 既有设计（可引用） | 缺口 |
|---|---|---|
| **P1** 局内三选一能否被学会并超过启发式 | choice-MDP + mask + key/hash（§3.1–3.5）；masked PPO + GAE + BC/课程（§4.1）；8/9 arm 与强基线（§4.2）；H1–H4（§2.2）；Phase 0–3（§5.1） | obs builder/obs_schema/obsVersion；stdio env；Python 训练链；`FsHeuristicPolicy`；tuned heuristic 搜索；关卡套件 + 指纹 |
| **P2** 它到底是不是序贯问题 | bandit 零假设 H4（<80% 回收即判序贯）；决策关键度（反事实替换）；theory-lite 方差预测（§2.3） | LinUCB 基线未实现；关键度分析脚本未实现；方差预测未验证 |
| **P3** 能否泛化到未见关卡/阵容 | 六维泛化矩阵（含候选置换正确性测试）；冻结切分 + `dataFingerprint`（§2.3） | `train/val/testA/B/C` 套件未建；未见阵容/难度档清单缺失；候选置换测试无脚本 |
| **P4** PVP 阵容选择（已知对手） | 域 B 问题设定 + 逐槽位动作 + 代理胜率模型 + greedy/bandit/搜索基线（§7.2）；装备不换的 Non-goal；产品场景确认 | 域 B 评估通路（G2 红线）；代理模型 v0；对手池/对手分布；PVP 载体不走关卡表（竞技场/掠夺为运行时构建） |
| **P5** 技能/卡牌数值迭代是否平衡 | 四指标审计 + 预注册判据 + 注入验证 + tie-break 随机化（§7.3）；成文预算（个人 30/40、个人成长 45/60、团队 20/30、团队成长 30/40）；DPS 归一化口径；E6-lite 重审；Shapley 归因目标 | 四指标代码；价值函数；注入扰动的参数机械；held-out 上下文分布 D；与预算的结构化对照；漂移信号/重训规则；Shapley 工具 |
| **P6** 改一版数值后策略是否失效、要不要重训 | 版本指纹（设计参数 hash + 候选 hash + obsVersion）；A1 四策略（scratch/warm/adapter/change-conditioned）+ 恢复成本/遗忘/旧数据价值/漂移检测 | 改动序列生成器；四策略实现；漂移统计量；"重训决策规则"的落地形式 |
| **P7** 训练与评测成本能否压住 | 单局 0.5–1.0 s（180–1800×）；一进程一 env；8–12 worker；≤300 CPU-h；1.4 万局 ≈1 h 的预算拆分 | 常驻 stdio + 吞吐正式实测（≥5 eps/s/core、8 进程 ≥6×）；decision-only 渲染开销/内存实测 |
| **P8** 双端（Unity ↔ BattleLab）口径是否一致 | 双端对拍协议（种子/波次来源/策略/决策序列/结果/回放/表版本）+ 失败排查顺序；Unity 只做里程碑验证 | Harness 的 binary 不路由、round/total 固定、`first` 语义改变 → 与 Unity 行为分叉；`replayMatched=false` 已知不可用（实现记录 §5.7），对拍只能比 `result.json` 字段 |
| **P9** 观测是否泄漏未来信息 | 白名单 getter + 禁止项清单 + `obsVersion` 升版规则（§6.5） | 无自动化泄漏测试（"打乱未来信息"消融）；obs 未实现 → 无法验证 |
| **P10** 负结果/降级如何交代 | 预注册负结果口径；四套裁剪顺序；G2 域 B 红线；"不接受无证据的正面结论" | 裁剪顺序四套冲突，需收敛为唯一版本；否则报告口径自相矛盾 |

---

## 10. 写新方案时必须保持一致的 10 条既有口径/数字

> 用法：新文档里出现下列任一项时，必须与条目里的口径逐字对齐；括号内是该口径的出处。

1. **速度对比**：BattleLab **0.5–1.0 s/局** ↔ 真实 **3–15 分钟/局** = **180–1800×（2–3 个数量级）**；且必须注明计时口径（0.515 s 含进程启动+表加载+日志；9901 单局 `realSeconds=0.167 s` 只算战斗循环）。（内部技术版摘要/§3.1；`timing_history_all.md`；9901 batch summary）
2. **决策规模**：每局 **5–20 个决策点**、每点 **1–5 个候选**（对外提交件口径）；规格侧写 5–15 时须注明"含 9901=5"；候选槽上限 **K ≤ 6**（obs 槽位 padding、hello `maxOptions=6`），现网实际候选 1–3。**不要写"固定三选一"**。（提交版 §2；内部技术版 §1.2/§3.2/§3.5；t3 §4.3、§5.6）
3. **编码契约**：`wireCode = 100 + payload`、`payload = wireCode % 100`、**禁止返回 0**（会被夹成 1）；`Select → slot+100`、`EnumChoice → enumValue+100`、`Confirm → 100`、`AllBegin → 0`；编码只由 `FsSelectionCodec` 一处产生。（总体方案 §0.1 约束 2、§1.2、§2.3）
4. **动作身份**：持久身份是 **`Key = eventId:layer:candidateKey[:charId]`**，不是下标；日志同时记 `slot`（复现 code）与 `key`（跨版本追溯）；漂移校验用 **`candidateHash = FNV1a32(sorted keys)`**，不符则拒绝动作并回退 Fixed。（总体方案 §2.4；t3 §4.2）
5. **观测边界**：只给"玩家可见信息"——**候选集 + 己方阵容（含装备配置）**；禁止未来波次、随机种子、全量候选池、Mining `successList`、Scout `successQueue`、编辑器调试字段；**观测字段变更必须升 `obsVersion`**。（t3 §4.3；t1 §5.3；提交版 §3.2；总体方案 §7 R16）
6. **决策点白/黑名单**：白名单 = Stat 三选一（技能/属性/体系/职业/混池/解锁/角色升级，含多轮）+ 升级三选一 + Adventure/Pact/Scout（k=2, `binary=true`）+ EnumChoice；`Confirm`/`AllBegin` 由 Router 内部应答、**不产生 step**；**Loot/Fight 不是决策点**；**Mining 是伪决策**（不接策略）；**Gamble 排除**且不可复现。（总体方案 §1.3；t3 §4.1；t1 §3.3）
7. **奖励默认集**：`+1.0 胜 / −0.5 负 / −0.5 超时`、`+0.02×敌波 + 0.05×事件波`、`+0.10 Boss`、`+0.30×终局 HP%`、`−0.001×逻辑秒`、`−0.05×无效动作`；伤害塑形**默认关**；全部系数集中在 Python `reward.py` 一处并把 `rewardVersion` 写进报告。（内部技术版 §3.2；t3 §4.4）
8. **评测协议**：配对种子 + **≥200 局/配置（p=0.5 时 ±5 pp）** + **Wilson 区间** + **McNemar** + 连续指标 bootstrap；**六维泛化矩阵**（未见种子/关卡/阵容或对手/难度档或属性配置/**候选置换（必须零翻转）**/表版本漂移）；**LinUCB 回收 <80% 才判"是序贯"**；切分在 G2 冻结并写 `dataFingerprint`。（内部技术版 §2/§3.5；提交版 §3.10）
9. **并行与确定性**：Core 全是进程级静态单例 → **一进程一 env、禁止同进程并行**；worker **8–12**（~20 逻辑核）；确定性要求 `waveSeed ≠ 0` + 策略独立种子（不用 `battle.RandomGen`）+ 每局 `OnBattleClear/Reset`；吞吐门槛 **≥5 eps/s/core**（尚未正式实测）。（t3 §5.1/§8 R4；t1 §5.4；内部技术版 §7 G1）
10. **版本治理与交付承诺**：一律"**冻结表快照 + `tableHash`/`dataFingerprint` + 版本指纹（设计参数 hash + 候选集 hash + obsVersion）**"，哈希不符标 `stale`、不猜；交付分三层（**Base 必做 / Advanced 基础通过后承诺 / Further best-effort**），**负结果照报**，报告 **≤8 页、2026-12-06 截止**、评分 **5×20%**、算力 **≤300 CPU-h / ≤20 GPU-h**。（总体方案 §8③；提交版 §7/§8；一页版；课程要求 §5–§6）

---

## 附录 A · 引用文件清单（含本次实际读到的小节）

**Docs/Proposal/**
- `README.md` — 文件表、30 秒读懂、事实来源、发信前 checklist
- `2026-11-08_RL_BattleLab_Proposal.md`（内部技术版）— 摘要、§1.1/§1.2、§2、§3.1–§3.6、§5–§10
- `2026-11-08_RL_BattleLab_Proposal_提交版.md` — 中文摘要/Abstract、§1、§2、§3.1–§3.11、§5–§10
- `2026-11-08_RL_BattleLab_Proposal_一页版.md` — 全文（23 行）
- `2026-11-08_Proposal_Final.md` — 全文（提交件英文终版）
- `2026-11-08_Proposal写作要求.md` — §0–§8（含信息边界与禁用词）
- `2026-11-08_课程期末项目要求.md` — §1–§7
- `2026-11-08_团队分工与周计划.md` — §1–§7
- `2026-11-08_项目想法与扩展方向.md` — §1.2–§4.4、§6、§7、§9、§11.2–§11.7
- `2026-11-08_相关工作检索_RL与游戏.md` — §1.1–§1.5、§3.1–§3.3
- `2026-11-08_参考文献_RL与游戏.md`（未逐条核对，仅据 README 说明其为 76 条总表）

**Docs/specs/（交互自动化四份）**
- `2026-11-05_交互自动化_总体方案.md` — §0.1–§0.4、§1.1–§1.6、§2.1–§2.7、§3、§4.1–§4.3、§5、§6.3、§7、§8
- `2026-11-05_交互自动化_BattleLab交互协议与策略层调研.md`（t1）— §0、§2.1–§2.3、§3.1–§3.3、§4.1–§4.3、§5.1–§5.6、§7.1–§7.3、§8.1–§8.4
- `2026-11-05_交互自动化_Unity侧现状与改造点.md`（t2）— §1.1–§1.5、§2.1–§2.2、§3.4、§6、§7、§8、§9
- `2026-11-05_交互自动化_RL框架调研与架构建议.md`（t3）— §0.1/§0.2、§1.1–§1.4、§2.1–§2.3、§3、§4.1–§4.5、§5.1–§5.6、§6（Phase 0–3）、§7.1–§7.4、§8

**Docs/specs/（关联背景）**
- `2026-11-03_BattleLab事件波与策略系统_Plan.md` — §3.4、§4.5、§5.4、§6.1、§7、§8
- `2026-11-05_最小可行关卡9901_说明.md` — §1、§4、§5
- `2026-11-06_关卡类型盘点与节奏分析.md` — §1、§2.1、§2.2、§4
- `2026-11-06_三关卡跑测与数值分析.md` — §1、§2、§4
- `2026-11-06_Policy与BattleAutoPlay兼容改造_实现记录.md` — §2.1、§3、§5.1–§5.8、§8.4
- `2026-10-27_升级卡簇跑测v3_预算比对.md` — 表头预算 + §1/§2 判定

**代码/产物（只读核对）**
- `Assets/Scripts/FrameSyncBattle/Core/Logic/Policy/`（11 个 .cs）
- `Tools/BattleLab/P10Battle.Harness/{BattleJsonConfig,BattleBuilder,HarnessBattle,BattleRunner,Program}.cs`
- `Tools/BattleLab/README.md` — §2.1（策略注入与决策日志）、§6（已知限制）
- `out/BattleLab/report/timing_history_all.md`；`out/BattleLab/DataTables/current.json`
- `out/BattleLab/batch/level/9901_batch_probe/runs/r01_s12345/{config.json,summary.json}`
- `Assets/Scripts/FrameSyncBattle/Unity/BattleRuntime/UnityPolicyHost.cs`（存在性）、`Assets/Editor/P10PolicyTestBootstrap.cs`（存在性）

**补充（非指定目录，仅作素材提示）**
- `Research/游戏RL与博弈策略研究综述_2023-2026.md` §3（八个趋势判断）、§4（对 P10 的可迁移点）

---

## 附录 B · 本次未能核对 / 需后续确认的项

| # | 项 | 影响 | 建议动作 |
|---|---|---|---|
| 1 | 未运行 harness / Unity | 所有"实测"均为**读取既有产物**，不是本次复跑 | 若要写"当前吞吐"，需实跑一次常驻进程基准（stdio 实现前可用 `batch/level` 的进程池循环近似） |
| 2 | 行数 86,701 未复核 | 表规模数字两套并存 | 用 `--print-tables` 打印一次并固化到新文档 |
| 3 | `≥5 eps/s/core`、`8 进程 ≥6×` 无产物 | 吞吐预算仍是估算 | Phase 2 首项验收必须补 |
| 4 | `Docs/Reports/`、`Tools/BattleLab/rl/`、`configs/stages/` 不存在 | 交付路径与套件切分仍是纸面 | 创建时同步更新 README/团队文档 |
| 5 | Unity 侧 `PolicyScope` 的实际默认值与菜单口径 | 影响"是否默认接管"的表述 | 以 `2026-11-06_..._实现记录.md` §2.1 为准，实机再确认 |
| 6 | Stat 块键 `P10BattleEvent_Stat_Block` vs `..._Stat` | 影响路由表与日志统计 | 总体方案 §8⑥ 要求"实现前用 `[FlowTime]` 日志复核一次" |
| 7 | 9901 实测 6 次真决策 vs 文档"5" | 影响 horizon/奖励塑形/轨迹长度口径 | 新文档必须写明"是否含战后升级三选一" |
| 8 | 四套裁剪顺序并存 | 影响"承诺了什么"的表述 | 收敛为一套并写进新方案 |

---

*本文件为只读调研摘要，未修改任何工程代码/表格；引用请以「文件名 + §小节」为准，数字冲突处已标【冲突】。*
