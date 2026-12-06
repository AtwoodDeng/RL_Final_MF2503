> 专题整理：2026-11-27；来源为 Research/Plan/11_6V6_PVP挑战_RL策略训练框架.md。保留原文历史状态，当前规格与进度请先阅读 PVP计划汇总.md（草稿位于上一级）。

# 11 · 6V6 PVP 挑战的 RL 策略训练框架

> **当前首版规格（2026-11-27）**：采用 [6V6 PVP 精简 S v1](6V6_PVP_精简S_v1规格.md)。候选池完整养成＋己方槽位引用＋对手六槽＋填槽进度；固定槽序，每步只选英雄，mask 为 N。该规格替代本文旧 S 维数、英雄×槽位动作及联合 mask 描述；下文保留为设计沿革，发生冲突以精简 S v1 为准。仅更新规格，尚未实现训练。

> 版本：v4（2026-11-27）｜作者：Lead｜范围：**只读分析 + 方案设计**，未修改任何项目代码/表格
> v3 变更：新增 §6.6 算法选型（PPO 机制 + 替代算法对比与推荐：主臂 PPO，首推替代 masked Double-DQN，对照 REINFORCE/EA，不投入 AlphaZero 全量/IMPALA）。
> v2 变更（用户 2026-11-23 定口径）：
> ① **观测裁剪**：职业/阵营/定位/品质/星级技能开启位等描述性维度**对实际战力无影响，从 S 中删除**（§3.0 附战力影响排查表）；单槽位 ~34 维 → **~21 维**；
> ② **装备口径**：对战**默认双方都有装备**——采用 `enemyUnitSource="hero"`（本次核查确认已支持：敌波走 `HeroInfo + equipSpecs`，装备/套装双方生效，与 EditorJD 同口径）；
> ③ 事实修正：`BattleType` 在 manual 模式下**已可配**（`"Arena"` 启用双方 HeroStarSkill 星级技能并跳过经验波，见 `BattleJsonConfig.cs:38-48`），v1 的「不可配」缺口已失效。
> 事实基线：[01_BattleLab接口现状.md](../../Plan/01_BattleLab接口现状.md)（2026-11-15 实测）、[03_PVP策略选择与VFA.md](03_PVP策略选择与VFA.md)、[08_PPO任务的SAR与搜索.md](../../Plan/08_PPO任务的SAR与搜索.md)、[09_S维度评估.md](../../Plan/09_S维度评估.md)、[10_S的282维拆解.md](../../Plan/10_S的282维拆解.md)
> 代码核查：`Tools/BattleLab/P10Battle.Harness/BattleJsonConfig.cs`、`HarnessEquipSpec.cs`、`BattleBuilder.cs`；6v6 实测配置 `out/BattleLab/configs/all12_rarity.json`（2026-11-15 跑通，`winTeam=1`、战斗循环 0.09 s）
> 本文回答：**用 BattleLab 做一个 6V6 PVP 挑战的 RL 策略训练框架应该怎么设计；观测维度以「是否影响实际战力」为准入标准（v2），显式建模等级、装备、星级三个战力维度 + heroId 身份；对战默认双方都有装备。**

---


### 竞技场英雄排位约束（2026-11-27）

manual + `battleType="Arena"` 的双方 hero 单位按 `P10BattleUnit.Key == unitId` 查询 `ChaseType`，与 `DlgBattlePrepare` 一致：

- `Melee`：只能 `Front1–3`（槽位 1–3）。
- `Range`：只能 `Mid1–3`（槽位 4–6）；界面“后排”不是 `Back`。
- 缺失单位配置或未知类型报 `CFG-031`；错排报 `CFG-032`，开战前拒绝，不自动移动。
- 普通运行、`--batch-stdin` 和 `--validate-only` 均生效；`--validate-only` 现在需要本地表快照。
- disabled 单位不参与；stage 模式、非 Arena、monster/override 单位不套用这项英雄配队规则；重复槽位仍由 CFG-024 拦截。
- `isDuelMode` 不豁免规则。旧 PvP 模板或随机生成器若生成错排，会被拒绝，不能再将“可运行”视为合法。
- RL mask 必须同时检查候选未选、槽位未占、ChaseType 匹配；固定六人时须 3 近战+3 远程，候选不足应拒绝 episode 或显式使用可变人数任务。
- 站位消融只做同排换位，不再前后排互换。类型查表决定，不以物攻/法攻或职业猜测。

## 0. 一页结论

1. **6V6 PVP 的 RL 不是把域 A 的三选一 PPO 搬过来**。正式竞技场（`ArenaBattle=7`）战斗内零决策（`P10UpgradeMode.None`），策略全部发生在**战斗之前**：选对手（4 选 1）、选进攻阵容（上限 6、至少 1）、设防守阵容。因此 6V6 RL 的正确形态是：**「逐槽位选人 MDP（自博弈 PPO）+ VFA 胜率代理模型 + 搜索/复核」三层结构**，BattleLab manual 6v6 作为战斗层环境。
2. **等级/装备/星级三个战力维度在 BattleLab 里全部可配、可复现**：`playerUnits[]` 直接支持 `unitId + level + star + equipSpecs（装备Id#强化等级，最多 4 件、含套装）+ posRow/posIndex`；`enemyUnitSource="hero"` 让敌波也走 `HeroInfo + equipSpecs`（装备/套装双方生效，与 EditorJD 同口径）——**对战默认双方都有装备**。观测只编码进战力链路的维度（v2 排查后每槽 ~21 维，见 §3.0），职业/阵营/定位/品质等描述性字段不进 obs。
3. **训练主线 = 自博弈（self-play）**：己方 agent 逐槽位选人/站位，对手阵容从「对手池 + 历史 checkpoint」采样；奖励 = 终局胜负 + 伤害差/生存 shaping。因为一局只有 6 步、终局一次奖励，**必须配 VFA（critic 兼胜率代理）** 提供稠密信号与样本效率。
4. **观测 12 × ~21 维/槽**（双方各 6 槽：heroId embedding + level + star + 装备摘要 + 站位；属性摘要为可选消融段），全局段 ~16 维；网络 0.3–0.5M 参数，DeepSets/Set Transformer 共享编码器，**置换不变**（站位单独编码）。战力无关维度（职业/阵营/定位/品质/星级技能开启位）已按 §3.0 排查删除。
5. **等级/星级/装备非线性交互**（`Hero.ExtraProperty×(Lv-1) + HeroLvUp[Lv,Qua] + HeroStarUp` 再叠装备乘区），VFA 必须能表达交互；推荐输出「等级等价物」（+1 星 ≈ +Δ 级、+1 件装备 ≈ +Δ 级）作为最有产品价值的副产品。
6. **成本可负担但口径要对**：单局端到端 0.5–0.9 s（进程启动 + 94 表加载占 ~0.4–0.5 s），8 进程 10^5 局 ≈ 1.5–3 h；常驻 env（`01` §10 C1/C3）可到 20–80 eps/s。**训练一律 `isDuelMode=false`**（对齐正式竞技场普通血量；Duel 代码实际 ×6、文档写 ×5，只用于平衡实验）。
7. **保真度口径（写任何结论必须注明）**：`battleType="Arena"`（启用双方 HeroStarSkill 星级技能）+ `enemyUnitSource="hero"`（双方带装备）+ `isDuelMode=false`（普通血量）三开关对齐正式竞技场主口径；剩余差异是无对手池/刷新/排名元玩法、科研不加成。上线前仍须与 Unity `CodexP10DuelTeamTestRunner`/竞技场小样本对拍。

---

## 1. 6V6 在 BattleLab 上的现状核查（本框架的地基）

### 1.1 能直接用的

| 能力 | 证据 | 对 RL 框架的意义 |
|---|---|---|
| manual 6v6 英雄对英雄 | `BattleBuilder.BuildManual`；`enemyUnitSource="hero"` 时敌波走 `FsPlayerStartUnitData`（HeroInfo 口径）；`all12_rarity.json` 双方各 6 英雄实测跑通 | **环境本体**：reset = 换 config/seed |
| 等级/星级 | `playerUnits[].level/star`；敌方 units 同样支持 `level/star`；属性走 `Hero.Base+Extra + HeroLvUp[Lv,Qua] + HeroStarUp` | 状态维度可直接扫参 |
| 装备 | `playerUnits[].equipSpecs = "装备Id#强化等级\|…"`（`HarnessEquipSpec.cs`：4 部位、先填为准、套装校验、强化夹取）；`enemyUnitSource="hero"` 后**敌波同样支持 equipSpecs**（装备/套装双方生效，CFG-026 只拦 monster/override 口径） | **双方都有装备**（v2 主口径）；`monster` 口径（无装备）保留作防守快照消融 |
| battleType | `BattleType = Normal/Arena/Tower/TalentTower`（`BattleJsonConfig.cs:38-48`）：**`"Arena"` 启用双方 HeroStarSkill 原生星级技能、双方均装大招、跳过经验/升级波** | 星级维度完整建模的前提 |
| 站位 | `posRow(Front/Mid/Back) + posIndex(1–3)`；同队重复槽已校验；Arena hero 另强制近战 Front、远程 Mid | 离散动作的一部分 |
| 确定性 | 同 config+seed 双跑对拍（除 `realSeconds`）；`summary.dataTables` 表指纹 | 配对 seed 评估、可复现 |
| 结果信号 | `summary.json`：`winTeam / unitStats(damage/heal/damageTaken/dps/hps) / battleWaves / logicSeconds` | reward 原料（注意 `unitStats` 只统计玩家方） |
| 表版本治理 | `datatable.py sync/status/mirror`；本地表库 94 张 | 数据漂移控制 |

### 1.2 缺口（继承 `01` §10，标注 6V6 优先级）

| 缺口 | 对 6V6 RL 的影响 | 优先级 | 补法 |
|---|---|---|---|
| 无常驻 env（每局一个进程 ~0.5 s 固定成本） | 自博弈 PPO 需要 10^5+ 局，进程池可跑但慢 5–10× | P0 | `--serve-stdio` + reset 不重启（C1/C3） |
| 无逐单位敌方统计 | 敌方伤害/生存特征与 reward 只有胜负可用的部分要靠日志解析 | P1 | 扩 `BattleRunner` 双方统计（C7） |
| 科研（研究加成）不参与属性 | 高科研账号场景无法模拟 | 接受 | 属性摘要可选段以「同基准比值」吸收部分差异；注明口径 |
| 无状态克隆 | beam/MCTS 只能 `(seed, action prefix)` 重放 | P2 | 先用 VFA 前缀打分 + top-k 模拟复核 |

> v1 表中的「`BattleType` 不可配」「敌方无装备/科研」两条已失效：前者由 `battleType="Arena"` 解决；后者由 `enemyUnitSource="hero"` 解决（科研除外，见上表）。

---

## 2. 任务形式化：三层决策，一个 MDP

```
6V6 PVP 挑战 = 外层元决策（选对手/防守） + 内层阵容构建（本框架主线）

内层 MDP（逐槽位 pick，自博弈）：
  s_0 = (对手 6 槽完整信息, 我方候选池, 已选槽位)     # 槽位特征 = heroId/level/star/equipSpecs/站位（§3.0 战力维度）
  a_t = (hero ∈ 候选池未被选者, posRow, posIndex)        # t = 0..5
  s_6 → BattleLab 6v6 模拟（N_seed 局）→ 终局 reward      # battleType=Arena + enemyUnitSource=hero + isDuelMode=false
```

- **为什么逐槽位而不是一次性组合动作**：组合空间 `P(12,6) × 站位` 不可枚举；逐槽位把动作压到 `≤(候选数 × 6 槽位)，按 ChaseType 每英雄最多 3 个合法站位`，天然支持自博弈课程与 beam search；一次组合动作作为消融对照。
- **外层（对手选择 4 选 1 / 防守阵容）不在本框架训练，而是消费本框架的产物**：VFA 对 4 个对手算 `E[ΔRank]` + Thompson/bandit（`03` §2.1/§7.1）；防守阵容用同一 VFA 交换攻防输入做 CVaR（`03` §2.3）。

### 2.1 与「6 人」口径

本框架训练限制 1–6 人，正式竞技场「上限 6、至少 1」。**训练按固定 6 人（3 近战+3 远程）建模**（动作空间稳定、对齐主流 6V6）；评测时单独记录「agent 学到的最优人数 < 6」的分布作为诊断（若开放可变人数，加一个 `done` 动作即可）。

---

## 3. S：观测编码 —— 只保留影响战力的维度

> 设计原则继承 `10` 的 282 维方法论：**每槽位定长 + 共享编码器 + 置换不变 + 扩维必须升 `obsVersion`**。
> v2 口径：**先做「战力影响排查」，再定特征**——凡不进属性/技能/站位计算链路的字段一律不进 obs。

### 3.0 战力影响维度排查（依据 `HarnessHeroAttr.CalculateTotalAttr` + `BattleBuilder` 技能安装链路）

战斗模拟中的战力只由三样东西决定：**①面板属性**（`Hero.Base+Extra×(Lv−1) + HeroLvUp[Lv,Qua] + HeroStarUp[StarLv,Qua] + 装备(主属性+强化词条+套装)`，即 heroId+level+star+equipSpecs 完全决定）；**②技能组**（由 heroId 决定；`BattleType="Arena"` 时追加 HeroStarSkill 星级技能）；**③站位**（目标选择/受击序）。

| 观测维度 | 进战力计算链路？ | 判定 |
|---|---|---|
| `heroId` | ✅ 属性与技能组的查表根键 | **保留**（战力主体，embedding） |
| `level` | ✅ `Extra×(Lv−1)` + `HeroLvUp` | **保留**（1 维） |
| `star` | ✅ `HeroStarUp` + Arena 口径星级技能 | **保留**（1 维） |
| `equipSpecs` | ✅ 装备属性 + 套装结算 | **保留**（双方都有装备，见 3.4 装备口径） |
| `posRow/posIndex` | ✅ 目标选择/受击序 | **保留**（one-hot + index） |
| 职业/阵营/定位 one-hot（不含 ChaseType） | ❌ 战斗逻辑不读；阵营/羁绊效果已体现在技能表配置 → 技能组里 | **删除**（留作跨英雄泛化的消融特征，见 §7.2） |
| 品质 Qua | ❌ 对给定 heroId 是常量（信息量 0），查表作用已并入 level/star 计算 | **删除** |
| 星级技能开启位 | ❌ 效果已体现在技能组与战斗结果 | **删除** |
| `hasEquip` | ❌ 新口径下双方恒有装备，无方差 | **删除** |
| 属性摘要（HP/攻/防…） | 派生量（上四项算出） | **可选**：帮网络免学查表函数；做工程加速/消融 |

`ChaseType` 是动作合法性必需的查表元数据，不属于可随意删除的职业描述；mask 和采样器必须使用它，是否作为网络显式特征另做消融。

### 3.1 单槽位特征（每槽 ~21 维，双方同构）

| # | 字段 | 维度 | 归一化/编码 | 来源 |
|---:|---|---:|---|---|
| 1 | `present` | 1 | 0/1 | 我方已选 / 敌方可见 |
| 2–4 | `posRow` (Front/Mid/Back) | 3 | one-hot | `posRow` |
| 5 | `posIndex` | 1 | /3 | `posIndex` |
| 6–9 | `heroId` embedding | 4 | id 表 + OOV hash bucket | `unitId`（承载技能组/属性/战斗行为的全部身份信息） |
| 10 | **等级 level** | 1 | /80 | `playerUnits[].level` |
| 11 | **星级 star** | 1 | /maxStar（实测有 star=15，勿假设 5 封顶） | `playerUnits[].star` |
| 12–14 | **装备摘要** | 3 | 件数/4、强化等级总和/4×MaxLevel、主要套装 SetID hash bucket | `equipSpecs` 解析（双方都走 `HarnessEquipSpec`，同口径） |
| 15–20 | 属性摘要（可选段） | ~6 | HP/物攻/法攻/物防/攻速/暴击，相对同 level/star 裸装基准的比值 clip[-1,1] | 表计算缓存；默认关，作消融 |
| 21 | `skillCount`（含星级技能数） | 1 | /10 | 技能安装路径差异的软标记 |
| 22+ | 预留（科研/克制标记） | — | — | **只增不改，增则升 obsVersion** |

### 3.2 全局段（~16 维）

双方 `PlayerLevel/Rank/Power`（外层可见信息）；阵容聚合：总 HP、总 DPS 估算、总 HPS、**交互特征**：同英雄对位数、双方等级差均值 `Δlevel`、星级差均值 `Δstar`、装备强化差、套装匹配差；场景 one-hot（Arena/Radar）；`dataFingerprint` 派生的版本位（只用于审计，不进网络）。~~职业计数差/阵营加成匹配数~~（v2 删除：战力无关）。

### 3.3 obs 形状与网络

```
obs = ( G(16), U_own(6×21), U_opp(6×21), M_valid(N_candidate×6) )
h_i  = MLP_θ(unit_i)                      # 双方共享
H_o  = pool(h_own_1..6);  H_p = pool(h_opp_1..6)   # sum/mean/DeepSets
z    = concat(G, H_o, H_p, H_o−H_p, H_o⊙H_p)      # 差/积显式表达等级/星级/装备差
V_φ  = sigmoid(MLP_v(z))                  # critic 兼胜率代理
π_θ  = masked softmax over (候选英雄 × 站位)       # actor
```

- **置换不变**：除站位 one-hot 外槽位顺序无语义；换序测试必须 0 翻转（继承 `02`）。
- 参数 ~0.3–0.5M；CPU 前向 <1 ms，使 VFA 能在 beam search 里当代理模型（`03` §4.2）。
- 维度评估：12×21+16 ≈ **268 维**，按 `09` 的论证，这个量级不是瓶颈；裁剪后有效维度占比更高。

### 3.4 装备口径（v2 更新：双方都有装备）

- **配置层**：`enemyUnitSource="hero"` —— 敌波单位走 `HeroInfo + equipSpecs`（与 EditorJD 手填敌波同口径），`HarnessHeroAttr.CalculateTotalAttr(..., equipmentOverride)` 对敌我**同一属性链路**结算装备主属性、强化词条与套装（`BattleBuilder.ToUnit` 的 `HarnessUnitKind.Hero` 分支）。
- **语义**：双方阵容以「英雄+等级+星级+装备」的完整战力形态对战，对齐「默认双方都有装备」的挑战口径；`enemyUnitSource="monster"`（无装备）只作为防守快照的消融口径保留。
- **观测一致性**：双方槽位装备摘要同构编码（件数/强化/套装），无 `hasEquip` 区分位——信息边界对称。
- **配套**：`battleType="Arena"`（启用双方 HeroStarSkill 星级技能 + 跳过经验波，`BattleJsonConfig.cs:38-48`）+ `isDuelMode=false`（普通血量，对齐正式竞技场）。

### 3.5 两个口径

| 口径 | 内容 | 用途 |
|---|---|---|
| **obs-pre（主口径）** | 赛前可见：双方 6 槽（heroId/等级/星级/装备摘要/站位） | 对齐挑战模式信息边界（双方都有装备且对手阵容可侦察） |
| obs-full（消融） | 再加属性摘要段/战斗内部 | 工程口径，测「信息边界对策略的影响」 |

> 注意：`ArenaOpponentView.Heroes` 只下发 `SlotId/BaseHeroId/Level/StarLevel`，线上**对手装备明细不可见**。obs-pre 里对手装备摘要取「侦察/快照近似值」或置 0+标记位（二选一，训练前定死并写进 obs_schema）；BattleLab 侧敌我全量可见属于 obs-full 口径。

---

## 4. A：动作空间

```
a_t = (hero ∈ 未选候选, posRow = Front(近战) / Mid(远程), posIndex ∈ {1,2,3})
动作输出数 = |候选池| × 6；mask 禁止已选英雄、已占槽位和 ChaseType 不匹配的槽位
```

- 候选池 = 我方英雄池（12+ 英雄 × 各自可用等级/星级/装备配置）；**等级/星级/装备在 episode 内固定**（选人不换装，继承 Proposal Non-goal），只作为槽位特征进入 obs；
- env 侧必须按 ChaseType 加联合 mask；Harness 校验同队重复槽（CFG-024）及 Arena hero 排位（CFG-031/032），非法配置直接拒绝；
- 站位可以合并成「6 个格位 × hero（每英雄只开放所属排的 3 格）」的笛卡尔积，或拆成先选人后选位的两段动作（消融项）。

---

## 5. R：奖励

### 5.1 终局（每 episode 一次）

| 项 | 值 | 说明 |
|---|---|---|
| 胜负 | 胜 +1.0 / 负 −0.5 / 超时 −0.5 | 主信号；超时按 Arena 规则可加「判防守胜」标记 |
| 伤害差 | +0.3 × (myDamage − takenDamage)/maxHpPool | 稠密诊断信号；`unitStats` 敌方部分需 C7 补全或日志解析 |
| 生存 | +0.2 × 终局己方存活 HP% | 防全换惨胜 |
| 时长 | −0.001 × logicSeconds | 防拖时间 |

### 5.2 Shaping（消融，不做主结论）

`r_t = γV_φ(s_{t+1}) − V_φ(s_t)`（potential-based，用 VFA 当 Φ）。**禁止**给「选了某个英雄」直接正奖励。多 seed：每个 matchup 跑 `N_seed=3–5` 局取均值作为终局信号，能显著降方差（`03` §6.3 成本可负担）。

### 5.3 GAE

`γ=1.0`（仅 6 步 + 终局奖励）、`λ=0.95`；与 `08` §3.3 相同。

---

## 6. 训练框架：自博弈 PPO + VFA + 对手池

### 6.1 总体结构

```
┌──────────────────────────────────────────────────────┐
│  进程池：N 路 BattleLab 常驻 env（C1/C3 后）或进程重启 │
│  ──────────────────────────────────────────────────  │
│  League：对手池 = 真实阵容分布快照 + 历史 checkpoint   │
│          + 模板阵容（阵营搭配 §4.1–4.6）+ 随机组合     │
│  ──────────────────────────────────────────────────  │
│  Episode：sample opp lineup → agent 逐槽位选人 6 步    │
│          → 6v6 模拟 N_seed 局 → reward → PPO update    │
│  ──────────────────────────────────────────────────  │
│  VFA：同一批 (obs, win) 样本监督训练（BCE），双重身份： │
│       ① PPO critic 初始化/shaping ② beam search 代理  │
└──────────────────────────────────────────────────────┘
```

### 6.2 自博弈与 League 设计（防「自我抄袭」塌缩）

| 组件 | 规则 |
|---|---|
| 主 agent π_θ | 当前策略，逐槽位 pick |
| pfsp（prioritized fictitious play） | 80% 对手来自「历史 checkpoint 按胜率差距加权」（AlphaStar 式 20–80% 胜率区间的旧版本优先），20% 当前版本镜像 |
| 真实分布对手 | 线上/测试环境阵容快照（含等级/星级真实分布）——这是**等级/装备/星级不匹配场景**的主要来源 |
| 模板对手 | `Docs/Design/Skill/阵营搭配.md` 的 6 套体系模板 + 随机扰动 |
| 留出对手 | 20% 对手阵容 test-opponent，训练永不出现（`03` §4.5） |

> 6V6 尤其要防塌缩：如果只打镜像，策略会收敛到「一套最优阵容+一套克制自己的阵容」的循环；真实分布 + pfsp + 等级差采样（下条）是解药。

### 6.3 课程（Curriculum）：按「角色/等级/装备/星级」四维分层

| 阶段 | 对手配置 | 目标 |
|---|---|---|
| C-1 均势 | 双方同 level/star/装备模板，只学**阵容组合与站位** | 学会 6V6 组合学 |
| C-2 等级差 | `Δlevel ∈ {−10,−5,0,+5,+10}` 均匀采样 | 学会「等级落后时保生存/换目标」 |
| C-3 星级差 | `Δstar ∈ {−2,…,+2}`（含星级技能开启差，`battleType="Arena"`） | 学会星级技能窗口期的策略差异 |
| C-4 装备差 | 双方都带装备：`equipSpecs ∈ {散件/满强化4件套/混搭}` 独立采样 | 学会装备维度不对称下的取舍 |
| C-5 混合 | 三维全空间 + 真实分布 | 最终策略 |
| 温度 | 每阶段内先易（对手用低配阵容弱化——PVP 无 `waveCoefOverrides` 系数，改用阵容弱化）后难 | 稳定训练 |

> 阶段间不是串行硬切换，而是**混合采样概率迁移**（C-1 100% → 逐步引入 C-5），避免灾难遗忘。

### 6.4 PPO 细节

- masked categorical（非法 hero/站位 `−1e9`），不手动乘 mask softmax（`08` §2.2）；
- batch 2048–4096 个 pick 决策（每局 6 步 → ~300–700 局/batch），4 epoch；
- `clip 0.2`、entropy 0.01→0.001 退火、lr 3e-4；
- **critic 用监督 VFA 预训练热启动**（`03` §4.2 的 BCE 样本可先行采集），RL 阶段联合微调；
- 探索：前期对 pick 加「候选均匀混合」的熵正则（防开局就锁死单一阵容）。

### 6.5 样本量与算力预算

| 项 | 估计 |
|---|---|
| 单局端到端 | 0.5–0.9 s（进程池 8 路）；常驻 env 后 0.1–0.05 s/局 |
| VFA 监督预训练 | 5k–1w 局 ≈ 10–20 min（8 进程） |
| PPO 主训练 | 5×10^4–10^5 局（每局 6 步 → 3–6×10^5 决策）；进程池 1.5–3 h，常驻 20–80 min |
| 评估 | 每版本 200–500 seed 配对局 vs 基线 |
| 网格/消融 | 8–12 组超参 × 3 seeds（`08` §5.3） |
| 预算 | 对齐 `05`：≤300 CPU-h 提交版；本框架单期 ≤60 CPU-h 可出第一版结论 |

### 6.6 算法选型：PPO 机制与替代算法推荐（v2 新增）

#### 6.6.1 PPO 在本题的具体形态

```
① 采样：π_θold 自博弈跑 N 局，每局 6 步 pick → (s_t, a_t, r_t)，mask 掉已选英雄/非法站位
② 优势：GAE（γ=1.0, λ=0.95）；终局一次奖励 → A_t ≈ R − V_φ(s_t)，critic 即 baseline
③ 目标：L = E[min(r·A, clip(r,1±0.2)·A)] + c_v·MSE(V,R) + c_e·H(π)，r = π_θ/π_θold
④ 更新：同 batch 3–4 epoch；数据用完即弃（on-policy）
```

PPO 的适配性好（离散动作+mask、超参少、对噪声终局奖励稳），但**代价具体**：每局 0.5 s 真实模拟，数据用完即弃 → 10^5 局全是新采样。

#### 6.6.2 本题的一个关键结构性质（决定算法上限）

**reward 只依赖最终联合阵容，不依赖 pick 顺序**：`(己方 6 人阵容, 对手阵容, seed) → 战斗结果`，且环境**确定性可复算**。两个推论：

- **replay buffer 永不过期**：对手阵容在 obs 内、reward 是真实模拟结果，旧 transition 对新策略依然有效——off-policy Q-learning 在这里没有常规自博弈的非平稳失效问题，样本效率潜力 3–5×；
- **6 步 MDP 是「构造过程」而非「控制过程」**：可以塌缩成单步 contextual bandit（动作=完整阵容），顺序形式只是为了 mask/beam 的实现便利，不是信用分配的必要。

#### 6.6.3 候选算法对比

| 算法 | 类型 | 与本题的契合点 | 风险 | 建议角色 |
|---|---|---|---|---|
| **masked PPO + GAE**（§6.4） | on-policy AC | 稳定、标准、可复现；mask/熵/GAE 生态成熟 | 样本效率低（on-policy 用完即弃） | **主臂（提交版默认）** |
| **masked Double-DQN**（+ n-step + replay） | off-policy Q | ①§6.6.2 的 replay 永不过期；样本效率 3–5×；评估确定 env 下无 target 网络抖动 | Q 过估计（用 Double 缓解）；对未见对手泛化依赖 VFA 同样的泛化能力 | **并列对照臂（首推替代）** |
| **REINFORCE + VFA baseline** | on-policy PG | 6 步终局奖励，PPO 的 clip/多 epoch 复杂度可能不必要；实现最薄 | 方差大，需多 seed 均值（本来就要做） | 最小对照臂 |
| **单步 contextual bandit 化**（§6.6.2 推论） | one-step PG | 塌缩后就是「阵容→胜负」回归问题，与 VFA 监督训练**同一套数据同一套网络** | 失去逐步 mask 的实现便利 | 与 VFA 监督预训练合并，作消融 |
| **AlphaZero-lite**（beam/MCTS + 真实模拟 oracle + policy-value net） | 搜索+学习 | 确定性模拟器就是完美 oracle；质量上限最高 | 每局 ~10² 次模拟，成本 ×100；本题 6 步深度浅，搜索已由 VFA+beam（`03`）低成本实现大半 | **不做全量**；只在 W3 用限量 oracle 复核 top-k |
| **进化算法（遗传/CMA-ES）** | 免梯度 | 组合优化强项； embarrassingly parallel；与战斗模拟天然适配（种群=阵容批） | 收敛后缺乏策略网络（不能泛化到新对手/新等级段） | 并行基线臂（无学习上界） |
| **离线 RL（IQL/CQL）** | off-policy、纯数据 | 第二阶段吃线上对战日志/VFA 数据集，不动模拟器 | 分布偏移需保守估计 | Phase 2（线上日志），首版不做 |
| **IMPALA/V-trace** | 分布式 off-policy AC | 大规模吞吐 | 本题瓶颈在模拟器而非 learner，无收益 | 不推荐（无吞吐瓶颈） |
| **PBT（population-based training）** | 训练调度 | 与 League 天然组合（超参+种群共演化） | 工程复杂度 | 可选增强，W3 后 |

#### 6.6.4 推荐结论

1. **主臂不变：masked PPO + GAE + VFA critic**——稳定性与可复现优先，`08` 的工程经验直接复用；
2. **首推的替代对照：masked Double-DQN + replay**——本题确定性环境使 replay 完全有效（§6.6.2），若 PPO 样本预算吃紧（>3×10^5 决策仍不收敛），切 DQN 臂而非堆机器；
3. **消融臂：REINFORCE 最小对照 + EA 并行基线**——REINFORCE 验证「PPO 复杂度是否必要」；EA 给出「免学习组合搜索」的参照线，防止把 RL 的收益错记给搜索；
4. **产品主线不变**：VFA+beam（`03`）仍是上线推荐引擎；RL 三臂都是研究增强，胜率打平即可不替换产品路线；
5. **不投入**：AlphaZero 全量、IMPALA、Decision Transformer（本题无序列建模红利）、PBT（首版）。

> 判据：三臂在同一对手池/同一评估协议（§7）下比 val 胜率与样本数；PPO vs DQN 样本效率差 <2× 则保持 PPO（工程简单优先），≥2× 则切 DQN 主臂。

---

## 7. 评估协议

### 7.1 指标

| 维度 | 指标 | 门槛 |
|---|---|---|
| 主指标 | 配对 seed 胜率 vs 各基线（Wilson CI + McNemar） | vs greedy-by-power ≥ +5pp（`03` §6.4） |
| 泛化 | test-opponent / test-hero / test-composition 上 log loss 与胜率下降 | ≤5pp |
| 等级外推 | test-level（训练 Lv30–40，测 Lv45+） | 偏差 ≤5pp |
| 搜索增益 | greedy vs beam-8/32 vs top-k 模拟复核 的胜率-成本曲线 | 报告全部曲线 |
| 校准 | VFA ECE ≤0.03、Brier 优于 GBDT 基线 | — |
| 多样性 | 输出阵容熵 / 首选英雄分布 | 防「唯一答案」 |
| 换序不变 | 槽位重排 0 翻转 | 硬断言 |
| 裁剪维度消融 | 加回职业/阵营 one-hot 后胜率无显著提升（证明 v2 删除正确）；若提升 >2pp 则恢复为泛化特征 | ≤2pp |

### 7.2 基线（Arm 列表，继承 `03` §7.4）

Random valid / Greedy by power / Greedy by marginal contribution（逐个选边际胜率提升最大，VFA 驱动）/ VFA+beam（无 RL）/ **PPO+VFA（本框架）** / 小候选池模拟 oracle（上界）/ 消融（去掉等级特征、去掉星级特征、去掉装备特征——证明三个战力维度各有贡献；加回职业/阵营特征——验证 §3.0 裁剪无战力损失）。

### 7.3 保真度对拍（G-B gate）

1. BattleLab 6v6（`battleType="Arena" + enemyUnitSource="hero" + isDuelMode=false` 三开关主口径）× Unity `CodexP10DuelTeamTestRunner`：同阵容（含双方 equipSpecs）同 seed 20 组对拍 `winTeam`/存活/伤害量级；
2. 差异写进报告（`03` §6.5 的表逐项核对：星级技能路径、时限 180 s、人数）；
3. 对拍不过 → 降级路线：Unity PlayMode 采 2k–5k 局做 VFA，PPO 只在 BattleLab 上做、结论标注「战斗层代理」。

---

## 8. 副产品：等级/星级/装备等价物（产品价值最高的输出）

训练完成后的 VFA 天然支持偏依赖分析（`03` §5.1）：

```
ΔL* = argmin_ΔL | V_φ(own(level+ΔL), opp) − V_φ(own(star+1), opp) |
```

- 输出「+1 星 ≈ +ΔL 级」「+1 件满强化装备 ≈ +ΔL 级」「4 件套 ≈ +ΔL 级」，按阵容原型/等级段分层报告均值±bootstrap CI；
- 直接服务：匹配分段、数值预算（与 `04` 的技能预算闭环互证）、回归玩家追赶曲线；
- 注意 `star` 上限不是 5（实测配置出现 star=15），等价物计算要在真实星级值域上做。

---

## 9. 风险与对策

| 风险 | 影响 | 对策 |
|---|---|---|
| Arena 口径残余差异（排名元玩法/结算规则不在模拟内） | 策略在真实 Arena 失效 | Unity 对拍 + 差异量化；结论分级标注 |
| 自博弈塌缩（一套阵容通吃训练分布） | 泛化差 | League/pfsp + 真实分布 + 多样性正则 + test-composition |
| 科研加成缺失 → 高科研账号场景模拟偏 | 上线策略偏弱 | 明确适用域；属性摘要比值特征吸收部分差异；高科研场景单独校准 |
| obs 删除职业/阵营后跨新英雄泛化下降 | 新英雄上线策略冷启动差 | 泛化消融兜底（§7.1 裁剪维度消融行）；必要时以「泛化特征」身份加回 |
| 客户端上报胜负可作弊 | 线上标签污染 | 本框架只用模拟；线上数据只做校准/漂移检测 |
| 0.5 s/局固定成本 | 训练慢 | 进程池起步 → C1/C3 常驻 env；先 VFA 后 RL 的顺序天然缓解 |
| 小候选池 oracle 偏乐观 | 上界虚高 | oracle 只在小池报，注明不可比 |

---

## 10. 落地排期（对齐 `05` 三周框架，可裁剪）

| 周 | 交付 | Gate |
|---|---|---|
| W1 | 6v6 数据管线（config 生成器：阵容/等级/星级/装备采样器）；VFA 监督版（GBDT + DeepSets）；obs_schema v1 定稿 | G1：100 组 `(own,opp)` 跑通；VFA ECE ≤0.05 |
| W2 | 自博弈 PPO（进程池）+ C-1→C-3 课程；换序/消融断言 | G2：val 胜率 ≥ greedy-by-power；换序 0 翻转 |
| W3 | beam search + top-k 复核；test 四件套评估；等级/星级/装备等价物报告；Unity 对拍 | G3：未见对手 ≥ greedy+5pp（或负结果照报）；等价物曲线可解释 |

**裁剪顺序**：先砍 beam-32/128 rollout 曲线（保留 greedy+VFA）→ 再砍 C-4/C-5 课程（保留 C-1~C-3）→ 不砍基线/配对统计/消融/负结果。

---

## 11. 与本目录其他文档的关系

- `01`：环境事实与 C1–C8 改造清单（本框架的工程前置）；
- `02`/`08`/`09`/`10`：obs 编码、SAR、masked PPO 细节（本框架复用其方法论，候选段换成对手段）；
- `03`：外层对手选择/防守/ΔRank 口径（本框架的 VFA 直接被它消费）；**若只做赛前推荐、不做 RL，`03` 的 VFA+beam 路线已够用，本框架的 PPO 是研究增强**；
- `04`：技能数值迭代（VFA 的等级/星级偏依赖与其共享范式）；
- `05`：总排期与算力预算。

## 12. 一句话总结

**6V6 PVP 的 RL 训练框架 = BattleLab manual 6v6（`battleType="Arena" + enemyUnitSource="hero" + isDuelMode=false`）做环境（双方都带装备、星级技能生效）+ 逐槽位选人 MDP（动作 = 英雄×6 槽位（近战 Front、远程 Mid），mask 掉非法）+ 观测只编码战力维度（双方 12 槽的 heroId/等级/星级/装备各 ~21 维，职业/阵营/品质等描述维度经 §3.0 排查删除；共享编码器、置换不变）+ 自博弈 PPO（League 防塌缩、五级课程扫等级/星级/装备差）+ VFA 兼 critic 与搜索代理 + 配对 seed 严格评估；产品上先吃 VFA 的「等级等价物」，RL 策略作为研究对照。**
