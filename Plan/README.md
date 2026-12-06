# Research/Plan · RL 在 P10 的三条落地线（分析稿）

> 版本：v1（2026-11-15）｜作者：Lead｜范围：**只读分析 + 方案设计**，未修改任何项目代码/配置/表格
> 背景：`Docs/Proposal/` 的课程提案（RL + BattleLab）；本目录回答三个具体问题：
> **① 局内三选一怎么做 RL（PPO）并用到项目里；② PVP 的策略选择怎么做、能否用 VFA 拟合等级变化；③ 如何用 RL 的方式迭代技能数值。**
> 事实基线：`01_BattleLab接口现状.md`（含 2026-11-15 实测）；原始调研稿在 `_draft/`（带 `文件:行号`，供追溯）。

---

## 0. 一页结论

### 问题①：用 RL/PPO 做局内三选一

1. **BattleLab 已经能跑真关三选一**：`waveSourceMode=stage` + `selectionPolicy` + `decisions.ndjson` 已落地；Stage 9901 实测 8 波、4 次 Stat + 1 次 ExpUpgrade（共 5 个策略决策）、战斗循环 0.155 s、端到端约 0.5–0.9 s。
2. **缺的是环境层，不是战斗层**：没有常驻 stdio、没有定长观测/obsVersion、没有 step/reset、没有 reward；binary（Adventure/Pact/Scout）还没路由；`round/total` 恒 0/1。
3. **算法选 masked PPO + GAE + 候选集注意力**；动作是候选 slot（mask 后），身份是 `Key + candidateHash`；网络对候选顺序置换不变（换序测试必须 0 翻转）。
4. **样本效率靠 BC 热启动 + 奖励塑形 + 课程**；但 BC 是消融不是假设（近期卡牌实验里 imitation 不一定有用），强基线是“调参后的生产启发式”（现权重：解锁 280/核心 240/续接 350/英雄亲和 85/流派 180/稀有度 12 + 生存 500/450/180）。
5. **“学会机制”要用探针证明**：父卡链、阵营/职业门槛、稀有度/票券、候选换序、反事实换卡、跨关/跨阵容泛化；只报胜率无法区分“学会机制”与“记住关卡”。
6. **项目落地四级**：离线评估 → 影子 → 辅助高亮 → `UnityPolicyHost` 托管；`Policy=null` 时行为与改造前完全一致，是天然回退开关；Gamble 排除、有代价 Pact 默认不接管。
7. **课程口径与工程口径分开**：RQ1 主口径用 player-visible（候选 + 己方阵容），`obs-full`（含 HP/护甲/敌方存活）只做消融，避免“偷看战斗内部”的质疑。

### 问题②：PVP 策略选择 + VFA

8. **PVP 的决策在战斗之前**：竞技场服务器给 **4 个对手**，可见对手最多 6 人阵容 + 英雄等级/星级 + 玩家等级/排名/战力；玩家选对手、选进攻阵容（上限 6、至少 1）、设防守阵容；战斗内**零决策**（Arena/Radar 硬编码 `P10UpgradeMode.None`）。
9. **PVP 没有积分/段位/Elo**：只有整数 `Rank`；`ArenaFinish` 只上报 `AttackerWin/ElapsedMs`，`RankAfter` 由服务端算。所以“等级变化”要么指**英雄/玩家等级 → 胜率**（推荐），要么指 **RankBefore→RankAfter**（只能用线上战报监督），不能本地复算排名公式。
10. **VFA 做代理模型**：`V_φ(双方阵容, 等级/星级/装备) ≈ P(win)`；用 BattleLab manual 6v6 批量采样（已能跑，`isDuelMode=false` 对齐正式竞技场普通血量；Duel 的代码实际 ×6，文档写 ×5）。
11. **策略 = VFA + 搜索**：对手选择用 bandit/Thompson（4 选 1）；阵容用 VFA+beam search + top-k 模拟复核；防守用 CVaR/对手分布；PPO 逐槽位选人作为研究对照，不作为第一版。
12. **“等级等价物”是最有产品价值的输出**：用 VFA 偏依赖算“+1 星 ≈ +Δ 级”“+1 件装备 ≈ +Δ 级”，直接服务匹配/数值预算。

### 问题③：用 RL 迭代技能数值

13. **分三层说**：L0 策略即度量（用 PPO 的价值/选择率审计卡强度）→ L1 黑盒搜索（ES/BO/坐标下降在 BattleLab 上迭代 θ）→ L2 学习型设计 agent（研究扩展，不建议主线）。**RL 的直接价值在 L0，不在“直接改数”。**
14. **现有工具链能“改一个值→跑一轮→出判定”，但不能“自动搜索”**：`skillval` 有 5 道安全闸；`batch/hero|class|level` 能跑；`collect_metrics.py`/`judge.py` 有预算判定；缺参数空间、候选生成、统一 reward、事务回滚、in-memory 覆盖。
15. **关键工程杠杆是“参数覆盖层”**：Harness 加 `--skill-overrides`（按 locator 在内存改表），搜索时不写 xlsx/bytes，单候选从“分钟级”降到“秒级”；最终采纳再走 `skillval --apply → regen`。
16. **目标必须多目标 + 硬约束**：预算带（英雄 ×0.8–×1.40；阵营 ×0.9–×1.25）、整数/>10 被 4/5/6 整除/同簇同除数、副槽 1:2:4、四桶占比 ±0.5pp、关卡通过率带、规则违规 penalty；只最大化 DPS 一定出“玻璃大炮”。
17. **成本不是瓶颈**：单局 0.09 s 纯仿真 / 0.52 s 含进程；单角色 130 局 ≈ 68 s；全簇 76 局 ≈ 40 s；一轮 3D 搜索（48 候选 × 20 局）≈ 1.5 min（8 进程）。瓶颈是 Unity 重导断点与评估口径人工拼接。

---

## 0.5 最短路径（如果只看一件事）

1. **环境**：`waveSourceMode=stage` + `stageId` 跑真关；先不做 stdio，用进程池也能训（0.5–0.9 s/局）。
2. **接口**：把 `decisions.ndjson` 里 `options` 非空的行解析成 `(obs, mask, action)`；动作身份用 `chosenKey + candidateHash`，不要用 slot 当标签。
3. **观测**：先做 player-visible 的定长向量 + `obs_schema.json`；候选段用共享编码器 + mask；队伍段可后补。
4. **奖励**：Python 侧按 `win + 进度 + 生存 + 时长 - 无效动作` 算；先跑 sparse-only 对照。
5. **算法**：masked PPO + GAE；先 BC 热启动，再 PPO；baseline 必须包含生产启发式 + 调参启发式 + bandit。
6. **验证**：配对 seed + Wilson/McNemar；换序 0 翻转；test 关卡/阵容泛化；Unity 9901 回放。
7. **上线**：先影子/辅助，`UnityPolicyHost` 托管最后做；`candidateHash` 不符/低置信 → 回退启发式。

> 对应的详细章节：`01` §3–§7、`02` §3–§10。

---

## 1. 文档索引

| 文档 | 内容 | 适合谁看 |
|---|---|---|
| [`01_BattleLab接口现状.md`](01_BattleLab接口现状.md) | CLI/配置/决策协议/日志/summary/数据版本/吞吐/PVP 支持度/RL 就绪度/最小改造清单 | 要写代码/接环境的人 |
| [`02_三选一决策的RL方案.md`](02_三选一决策的RL方案.md) | 三选一机制拆解、MDP、obs/action/reward、候选集注意力、PPO 细节、基线/消融、机制探针、项目集成 | 做域 A / 课程主线的人 |
| [`03_PVP策略选择与VFA.md`](03_PVP策略选择与VFA.md) | PVP 现状（Arena/Radar/Duel）、4 选 1/阵容/防守建模、VFA 设计、等级变化的三种口径、数据管线、落地 | 做域 B / PVP 产品的人 |
| [`04_技能数值的RL迭代.md`](04_技能数值的RL迭代.md) | 三层做法、参数空间、目标函数、ES/BO/坐标下降、in-memory override、三个实验、防作弊 | 做平衡/数值的人 |
| [`05_落地路线图与实验矩阵.md`](05_落地路线图与实验矩阵.md) | 3 周排期、gate、实验矩阵、算力预算、风险与裁剪顺序、交付定义 | 排期/答辩/项目管理 |
| [`06_单一三选一_输入输出示例.md`](06_单一三选一_输入输出示例.md) | 一次真实三选一的输入 DTO、输出回码、日志、RL `step()` 映射、数据版本影响 | 要接 env/写策略的人 |
| [`07_随机策略实现.md`](07_随机策略实现.md) | `FsSeededRandomPolicy` 的代码、种子派生、装配入口、置换不变性与坑 | 要找随机策略/改基线的人 |
| [`08_PPO任务的SAR与搜索.md`](08_PPO任务的SAR与搜索.md) | S/A/R 的具体定义、PPO 目标、greedy/beam/MCTS/超参搜索、常见错误 | 要构造 PPO 任务/做搜索的人 |
| [`09_S维度评估.md`](09_S维度评估.md) | 282 维到底大不大、三档 obs-lite/mid/full、样本量与降维手段 | 担心维度/想过拟合的人 |
| [`10_S的282维拆解.md`](10_S的282维拆解.md) | 24+6×18+6×24+6 的逐维字段、归一化、来源与真实决策对照 | 要写 `FsObservationBuilder`/核对 schema 的人 |
| [`11_6V6_PVP挑战_RL策略训练框架.md`](11_6V6_PVP挑战_RL策略训练框架.md) | 6V6 PVP 的 RL 训练框架：逐槽位选人 MDP、角色/等级/装备/星级观测编码、自博弈 PPO + League、五级课程、等级等价物 | 做 6V6 PVP 挑战 / 域 B 主线的人 |
| [`12_S_v2_按队伍强度重构.md`](12_S_v2_按队伍强度重构.md) | 剔除票券/时间/layer/weight/父卡；细化角色/流派技能簇；加 trigger/dmg；无关维度清单 | 要重构 S/提特征的人 |
| `_draft/` | 原始只读调研稿（00 Proposal 要点、01 BattleLab、03 PVP、04 技能工具链），带 `文件:行号` | 追溯证据/写报告引用 |

---

## 2. 统一事实与口径（截至 2026-11-15）

> 这一节是为了防止不同文档/报告引用不同数字。**新文档出现以下数字时，以本表为准。**

| 项 | 统一口径 | 说明/冲突 |
|---|---|---|
| 模拟器 | BattleLab（`Tools/BattleLab/`，无头、确定性、真实 Core） | — |
| 单局成本 | **0.5–1.0 s/局端到端**（含进程启动 + 表加载）；`summary.realSeconds` 只是战斗循环（轻量 0.05–0.16 s，9912 关约 0.41 s） | 文档“纯逻辑 10–60 ms”只适用轻量局；不要拿 `realSeconds` 当吞吐 |
| 表规模 | **94 张 / 86,701 行**（2026-11-15 `--print-tables` 实测） | Proposal 的 92/58,830 已过时 |
| 关卡/决策 | 一局 **5–20 个决策点**（对外口径），每点 **1–5 候选**，`K_max=6` | 规格侧写 5–15 时注明“含 9901=5”；9901 实测 4 Stat + 1 ExpUpgrade = 5 |
| 9901 波次 | 8 波：Loot/Stat×4/Adventure/Fight×2（以实测 summary 为准） | 不同版本可能多插 ExpUpgrade；以 `summary.battleWaves` 为准 |
| 动作编码 | `wireCode = 100 + payload`；`Select: slot+100`；`EnumChoice: enum+100`；`Confirm: 100`；`AllBegin: 0→1`；**禁止返回 0** | 唯一出口 `FsSelectionCodec` |
| 动作身份 | `Key = eventId:layer:candidateKey[:charId]` + `candidateHash`（FNV-1a 32，排序无关） | slot 只用于复现 code |
| 观测边界 | 主口径 **player-visible**（候选 + 己方阵容），不含战斗内部/敌方/未来波/种子；`obs-full` 只做消融 | 变更必须升 `obsVersion` |
| 决策白名单 | Stat 三选一（含多轮）+ 升级三选一 + Adventure/Pact/Scout（k=2）+ EnumChoice；Confirm/AllBegin 不产生 step；Loot/Fight 不是决策点；Mining 伪决策；Gamble 排除 | Harness 目前 **binary 未路由**（固定 code=100）；Unity 已路由 |
| `first` 语义 | `selectionPolicy.name=first` = `FsFixedPolicy(0)` = code 100（第一张）；历史 `autoRespond.mode=firstOption` = code 1（中间卡） | 两者不同，逐字节对比前先确认 |
| 预算 | 英雄升级卡：个人 25/35、个人成长 35/50、团队 17/24、团队成长 25/36；判定带 ×0.8–×1.40 | 旧版 30/40 等已废；阵营 15/22/30、20/28/35（成长 ×1.5），容忍 ×0.9–×1.25 |
| PVP | 竞技场 4 对手；可见对手最多 6 人 + 等级/星级 + Rank/Power/Level；无积分/段位/Elo；`RankAfter` 服务端算 | 6v6 是“上限 6、至少 1”，不是强制 6 |
| Duel 倍率 | 代码默认 **6.0**，表内无 Key；设计文档/历史跑测写 **5.0**；治疗/护甲 ×2.5 | 引用“×5”结论要重跑；正式 Arena/Radar 不开 Duel |
| PVP 模拟 | BattleLab manual 6v6 可跑；`isDuelMode=false` 对齐正式竞技场（普通血量）；敌方无装备/科研（与 Arena 防守快照一致）；`BattleType` 不可配（走不到 Arena 原生星级技能） | 见 03 §6 |
| 等级成长 | `ExtraProperty×(Lv-1) + HeroLvUp[Lv,Qua] + HeroStarUp`；`0.25+0.75×Lv/MaxLevel` **只是装备主属性成长** | 不要混用 |
| 截止/预算 | 报告 2026-12-06；≤8 页；评分 5×20%；≤300 CPU-h/≤20 GPU-h（提交版） | 内部版写 ≤200 CPU-h，以提交版为准 |

---

## 3. 关于“等级变化”的口径（重要）

用户原话是“用 VFA 去拟合等级变化”。本目录把它拆成三种可落地口径（详见 `03` §5）：

| 口径 | 拟合目标 | 数据 | 适用 |
|---|---|---|---|
| **A（推荐）** | `P(win \| 双方英雄等级/星级/装备差, 阵容)` | BattleLab 6v6 / Duel 跑测 | 等级敏感度、等级等价物、阵容推荐 |
| **B（天梯）** | `E[ΔRank \| MyRankBefore, OpponentRank, win]` | 线上 `ArenaBattleReport` | 对手选择、匹配/机器人强度 |
| **C（成长）** | `P(win \| PlayerLevel, 阵容)` | 线上 + 模拟 | 新手/回归匹配、等级压制检测 |

**默认按 A 做主结果**；B 需要线上日志（客户端没有排名公式）；C 只作协变量。若你说的“等级变化”特指 B，请把 `03` §5.2 当主线，A 作为中间变量。

---

## 4. 与 `Docs/Proposal` 的一致性

- 本目录沿用 Proposal 的 **choice-MDP / masked PPO / 配对种子 / Wilson / McNemar / 六维泛化 / 负结果照报** 口径；
- 与 Proposal 的差异**显式标注**：
  1. Proposal 提交版把观测限定为“玩家可见”；`02` 主口径用 player-visible，`obs-full` 只做消融（内部 RL 框架稿的 obsV1 含战斗态，注意别混）。
  2. Proposal 的域 B 用“PvE 固定对手”做训练/评测；`03` 补充“BattleLab 6v6 可直接代理战斗层”，但明确不是 Arena 完整语义。
  3. Proposal 的域 C 是“策略即度量”；`04` 把它扩展成“L0 度量 + L1 搜索 + L2 设计 agent”，并明确 L2 不承诺。
- **裁剪顺序**：Proposal 内部有 4 套并存；`05` 统一为：**先砍 L2 设计 agent → 再砍 PVP 完整阵容搜索（保留对手选择/VFA）→ 再砍数值 L1 的 3D 搜索（保留 1D）→ 不砍域 A 基线/配对统计/换序测试/报告**。

---

## 5. 本目录没有做什么

- 没有修改任何项目代码/配置/表格；
- 没有训练 PPO/VFA，没有跑大规模实验；
- 没有接入 Unity，没有上线；
- 没有把 `_draft` 里的每条 `文件:行号` 都重新核对一遍（原始稿由只读子调研产出；关键结论已在 `01` 用实测复核）。

---

## 6. 建议阅读顺序

1. 只想看结论：本文件 §0；
2. 要接环境/写代码：`01` → `02` §3–§6；
3. 要做 PVP：`03` §1–§6；
4. 要做数值：`04` §1–§5；
5. 要排期/答辩：`05`；
6. 要追溯证据：`_draft/`。

---

## 7. 下一步（最小可执行）

1. **G2 前**：把 `stage 9901 + 2 个 8 波主线 + 2 个 20 波世界地图` 固化成套件；记录 `dataFingerprint`。
2. **G2**：常驻 stdio env 跑通 1 个 episode；obs 维度/mask/hash 断言；四基线 200 seed 出表。
3. **G3**：BC + PPO 在 val 上达到/超过生产启发式；完成换序测试 + 父卡链/门槛探针。
4. **G4**：test A/B/C 配对评估 + 关键度 + 卡偏好对照 + Unity 9901 回放 + PVP VFA/数值 L1 原型（按 `05` 的 gate）。
