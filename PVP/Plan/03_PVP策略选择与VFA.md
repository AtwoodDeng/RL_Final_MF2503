> 专题整理：2026-11-27；来源为 Research/Plan/03_PVP策略选择与VFA.md。保留原文历史状态，当前规格与进度请先阅读 PVP计划汇总.md（草稿位于上一级）。

# 03 · PVP 策略选择与 VFA：用价值函数拟合“等级/名次变化”

> 版本：v1（2026-11-15）｜作者：Lead（分析稿）｜对应问题：**PVP 的策略选择应该怎么做；能否用 VFA 拟合等级变化；如何在项目中使用**
> 事实基线：`Research/Plan/01_BattleLab接口现状.md`；既有设计：`Docs/Proposal/2026-11-08_RL_BattleLab_Proposal.md` 域 B、`Docs/Proposal/2026-11-08_项目想法与扩展方向.md` §2；PVP 代码：`Assets/Scripts/UI/DlgArena.cs`、`Assets/Scripts/Net/Proto/PBArena.cs`、`Assets/Scripts/FrameSyncBattle/Core/Logic/P10/P10Ext.BattleData.cs`。
> 约束：只做分析与方案，不改项目代码。

---

## 0. 结论与口径

1. **本项目的 PVP 不是“局内三选一”，而是三层赛前决策**：① 从服务器给的 **4 个对手**里选一个（可见对手最多 6 人阵容、英雄等级/星级、玩家等级/排名/战力）；② 选我方进攻阵容与站位（**上限 6 人、至少 1 人**，不是强制 6 人）；③ 设置防守阵容。战斗本身是客户端自动战斗、上报胜负、服务器结算名次（`PBArena.cs` 的 `ArenaOperation` / `RspArena`）。**局内没有三选一/事件波**（`P10UpgradeMode.None`）。
2. **所以 PVP 的策略选择应该按“赛前组合选择 + 对手选择”建模，而不是把域 A 的 PPO 直接搬过来。** 域 A 的“逐决策抽卡”是序贯 MDP；PVP 更接近**组合优化 + 上下文 bandit/最优停止**：选对手是 4 选 1 的 bandit，选阵容是从 12+ 英雄池里选 6 个并排位的组合动作，评估昂贵（要跑模拟）。
3. **VFA（价值函数近似）在 PVP 里应做“代理模型”，不是主策略。** 目标：`V_φ(我方阵容, 对手阵容, 等级/星级/装备) ≈ P(win)` 或 `E[伤害差/名次变化]`。它把“跑一局 0.5 s 的模拟”换成“一次前向 <1 ms”，从而让搜索/RL 能在组合空间里跑起来；最终 top-k 仍要用真实模拟复核。
4. **“用 VFA 拟合等级变化”有三种可落地口径，建议同时支持**：
   - **A（推荐，最贴 PVP）**：拟合 `P(win | 双方英雄等级/星级/装备差, 阵容)`，输出**等级敏感度/等级等价物**（+1 星 ≈ +Δ 级、+1 件装备 ≈ +Δ 级）；
   - **B（贴天梯）**：拟合 `E[名次变化 ΔRank | 我方 Rank、对手 Rank、胜负概率]`，用 `ArenaBattleReport.MyRankBefore/After` 做标签；这是“名次变化”的直接拟合；
   - **C（贴成长）**：把 `PlayerLevel/英雄 Level` 作为协变量，拟合“等级 → 战力 → 胜率”的曲线，用于匹配/机器人强度校准。
   本稿默认 **A 为主、B 为辅、C 作协变量**；若你说的“等级变化”是 B，请直接看 §5.2。
5. **PVP 的“战斗层”已经能代理，缺的是“元玩法”**：BattleLab 的 manual 模式可以 6v6 英雄对英雄（敌方走 `FsMonsterStartUnitData`，`MonsterId` 填英雄 Id；仓库已有 `all12_rarity.json` 等配置，2026-11-15 实测跑通，0.09 s）。但 `BattleType` 不可配（只能 Normal/Challenge）、没有对手池/刷新/排名/结算、敌方不能带装备/科研；`isDuelMode=true` 是“对决数值”（代码实际 ×6，文档写 ×5），正式竞技场并不开 Duel。**做 VFA 时用 `isDuelMode=false` 对齐正式竞技场（普通血量），`isDuelMode=true` 只用于平衡实验。**
6. **样本量不是瓶颈，标注成本才是**：纯仿真 0.16–0.4 s/局、端到端 0.5–0.9 s/局；10^4–10^5 局可负担。真正贵的是“组合空间采样”和“对手分布定义”。建议先用 **VFA + 搜索** 拿到可用的阵容推荐，再考虑 PPO 逐槽位选人。
7. **产品落地优先级**：对手选择推荐（4 选 1，风险最低、收益直接）→ 阵容推荐/克制提示（赛前）→ 防守阵容推荐 → 匹配/机器人强度校准。**不要**直接把“预测胜率”展示给玩家（体验/公平风险），用“推荐/难度标签”替代。

---

## 1. PVP 现状（代码事实）

### 1.1 竞技场（ArenaBattle = 7）

| 事实 | 证据 | 含义 |
|---|---|---|
| 服务器给 4 个对手 | `DlgArena.OpponentCount = 4`、`mHead1..4` | 决策 = 4 选 1（不是 3 选 1） |
| 对手可见信息：`ActorId/IsRobot/Name/AvatarHeroId/PlayerLevel/Rank/Power/PowerAvailable/Heroes[6]` | `PBArena.cs` `ArenaOpponentView` | 状态足够做上下文 bandit/VFA |
| 对手英雄可见：`SlotId/BaseHeroId/Level/StarLevel` | `ArenaHeroView` | 可做“等级/星级差”特征 |
| 我方英雄同样有 Slot/Level/Star | `RspArena.MyHeroes` | 双方对称特征 |
| 开战：`ArenaStart(TargetActorId, TargetIsRobot)` → 服务器返回 `BattleId/BattleStartTimeMs/EnemyHeroes` | `DlgBattlePrepare` 竞技场分支 | 客户端拿真实敌方阵容后构建 `sceneData` |
| 战斗：客户端自动战斗，上报 `AttackerWin/ElapsedMs` | `ArenaOperation.ArenaFinish`、`ReqArena.AttackerWin` | 战斗结果由客户端上报；模拟器可预测，但不能替代服务器结算 |
| 结算：`MyRankBefore/MyRankAfter`、`RankAfter` | `ArenaBattleReport`、`RspArena.RankAfter`、`DlgArenaEnd` | **名次变化标签现成**，可拟合 `ΔRank` |
| 刷新：`ArenaRefresh` + `RefreshAvailableAtMs` + `DailyRemaining/DailyLimit` | `DlgArena.RequestArena(refresh)`、`ReqArena` | 对手选择有“刷新成本/次数” → 最优停止问题 |
| 防守：`DefenseSlots[6]` + `DefensePower/DefenseExplicit` | `ReqArena.DefenseSlots`、`ArenaDefenseSlot` | 防守阵容是另一层组合决策 |
| 战斗内无三选一 | `P10BattleSetting.ResolveDefaultUpgradeMode` 对 `ArenaBattle` 返回 `None`；`2026-11-06_关卡类型盘点` §2.4 | 不要给 PVP 套域 A 的局内动作 |

### 1.2 资源掠夺（RadarRaidBattle = 8）

| 事实 | 证据 | 含义 |
|---|---|---|
| 单场 6v6 PVP | `P10Ext.Parse2FsBattleData` 的 `RadarRaidBattle` 分支 | 与 Arena 类似的赛前选择 |
| 敌方英雄来自 `RadarRaidEnemyHeroes` | 同上 | 可见/半可见取决于 UI |
| 目标来自雷达 `RadarTarget`（`ScanMode=2`） | `BattlePrepareData.CreateRadarRaid` | 选目标 = 选对手 |

### 1.3 英雄对决（Duel，测试模式）

- `P10BattleController.IsDuelMode` / `FsBattleStartData.IsDuelMode`；生命倍率、生命挂钩数值 ÷倍率、治疗/护甲×2.5；
- **代码实际生命倍率是 6.0**（`P10BattleSetting.DuelModeHpScale` 默认 6.0，表内无 Key），设计文档写 5.0；历史跑测比值 5.00 → 引用“×5”的历史结论要按当前代码重跑；
- 规则见 `Docs/Design/Skill/英雄对决模式规则.md`：双方 6 人、每方 HeroId 不重复、Lv30、星级按品质、无装备/科研；
- 用途：**平衡性/阵容强度的受控实验**，不是线上 PVP；可作为 VFA 的补充数据源，但不能替代 Arena 的“普通血量”口径。

### 1.4 关键结论

- **PVP 的“策略”发生在战斗之前**：选对手、选进攻阵容、选防守阵容；战斗内没有决策。
- **服务器掌握名次结算**：客户端只能拟合/预测，不能决定 `RankAfter`。
- **对手阵容可见**：这让“克制选人”成为可学习问题（Proposal 域 B 的产品场景）。
- **PVP 的“元玩法”没有模拟环境**：Arena/Radar 走运行时 `sceneData`，不从 `BigMapLevel/MapLevel` 表构建；对手池/刷新/排名/结算都在服务端。**但“战斗层”可用 BattleLab manual 6v6 代理**（见 §6）。

---

## 2. 决策建模：三层赛前选择

### 2.1 对手选择（4 选 1 / 可刷新）

**形式**：上下文 bandit / 最优停止。

- 状态 `s`：我方阵容摘要、我方 `Rank/PlayerLevel/Power`、4 个对手的 `Heroes/Level/Star/Rank/Power/IsRobot`、刷新剩余次数/冷却、当日剩余次数；
- 动作：选第 i 个对手（i=1..4）或“刷新”；
- 奖励：`win`（即时）+ `ΔRank`（延迟，服务器结算）+ 资源成本（刷新消耗/次数）；
- 目标：最大化期望名次提升/胜率，受刷新资源约束。

**为什么不是普通监督学习**：选哪个对手会改变你遇到的分布（bandit 反馈只来自被选中的对手）；需要探索（Thompson sampling / UCB）或离线反事实评估（IPS/doubly robust）。

**最小可行方案**：先做 **VFA 排序 + ε-greedy/Thompson**：对每个对手算 `p_win` 和 `E[ΔRank]`，选 `argmax`；小流量探索；用日志做离线评估。

### 2.2 进攻阵容选择（组合 pick）

**形式**：有限时域 pick MDP（Proposal 域 B）。

- 状态：对手 6 人（英雄/等级/星级/装备/站位）、我方候选池（每个英雄 × 可用等级/星级/装备配置）、已选槽位、可用位置（Front/Mid/Back）；
- 动作：选一个英雄 + 位置；共 6 步（或一次组合动作）；
- 奖励：终局胜率（多 seed 平均）或 VFA 预测值；
- 约束：每方 HeroId 不重复；位置 1–3；选人时装备不换（Proposal Non-goal）。

**动作空间**：12 英雄（外加小黄人）× 等级/星级/装备组合 × 6 槽 × 位置；全组合约 `12P6 × 位置` 量级，不能穷举 → 需要 VFA 代理 + 搜索/RL。目标 6 步；代码允许 1–6 人（不是强制 6），建模时按“固定 6 人”做，评测时另记“少于 6 人”的分布。

### 2.3 防守阵容选择

**形式**：鲁棒组合优化。

- 目标不是“对某个对手胜率最大”，而是“对对手分布的平均失分最小/排名损失最小”；
- 由于防守方不可见攻击者，使用 **CVaR/最坏情况** 或“对手分布采样”；
- 可与进攻阵容共享 VFA（交换双方输入），做攻防一体的阵容推荐。

### 2.4 刷新/开战时机

- 刷新有冷却/次数，开战有时限；这是一个**最优停止**问题：现在打 vs 刷新再打；
- 可用动态规划/阈值策略：当 `max_i E[ΔRank_i] < 刷新后的期望值 - 成本` 时刷新；
- 数据不足时先用启发式阈值，再用日志校准。

### 2.5 如果未来 PVP 加入局内三选一

复用 `02_三选一决策的RL方案.md` 的 choice-MDP/PPO；PVP 只是“赛前 adapter + 局内 adapter”的组合。当前不做。

---

## 3. 目标函数

### 3.1 单场目标

| 目标 | 定义 | 用途 |
|---|---|---|
| 胜率 | `P(win)` | 最直观；训练/评估主指标 |
| 名次变化 | `ΔRank = RankBefore - RankAfter`（正=进步） | 产品目标；与胜率非线性 |
| 伤害差/时长 | `(myDamage - takenDamage)/totalHp`、`logicSeconds` | 连续信号、诊断 |
| 资源成本 | 刷新消耗、门票、时间 | 约束 |

### 3.2 长期目标

- 期望名次提升（赛季末排名/奖励档位）；
- 胜率稳定性（方差/CVaR，避免“遇强必输”）；
- 阵容多样性（防止所有玩家同一套）；
- 体验（战斗时长、被克制挫败感）。

### 3.3 建议的优化目标

```
max_π  E[ ΔRank ]  - λ1·Var(ΔRank) - λ2·RefreshCost
s.t.   hero uniqueness / position constraints / 等级星级装备固定
```

离线阶段用 `P(win)` 做主指标（标签更密），线上用 `ΔRank` 做最终校准。

---

## 4. VFA 设计

### 4.1 输入特征

**双方各 6 槽**（共享英雄编码器）：

| 特征 | 说明 |
|---|---|
| `heroId` embedding | 12 英雄 + 小黄人；OOV 用 hash bucket |
| `level` / `star` | 归一化；`level` 连续，`star` 离散 |
| `equip` 摘要 | 套装 id/件数/强化等级总和（若选人时装备固定，可作为静态特征） |
| `posRow/posIndex` | 前/中/后 + 1–3 |
| 属性摘要 | HP/攻/法攻/防/法防/攻速/暴击（由表计算或缓存） |
| 标签/阵营/职业 | one-hot / embedding |

**全局特征**：

- 我方/对手 `PlayerLevel/Rank/Power`；
- 双方阵容的聚合：总 HP、总 DPS、总 HPS、护甲、职业/阵营计数、克制关系计数；
- 交互特征：同英雄对位、职业克制、阵营加成匹配、等级差/星级差；
- 场景：Arena/Radar/Duel；版本指纹。

### 4.2 模型

**先明确 VFA 的训练方式**（三者选一，不要混着说）：

| 方式 | 目标 | 数据 | 何时用 |
|---|---|---|---|
| **监督式胜率模型（推荐）** | `p = P(win)`，BCE | BattleLab/Duel 模拟 + 线上标签 | 离线、评估昂贵、需要校准 |
| **PPO critic** | `V(s)` 拟合 return-to-go | 在线/离线轨迹 | 逐槽位 pick 的 RL 训练；与策略共享 encoder |
| **TD/actor-critic（天梯）** | `E[ΔRank]` 或 `V(rank)` | 线上连续对局 | 有连续在线数据、要优化长期名次 |

> PVP 是“开局一次动作、终局一次奖励”，**监督式胜率模型最简单、最容易校准**；PPO critic 只在你要做逐槽位 RL 时才有优势。不要为了“用 RL”而强行上 critic。

**基线（必须做）**：逻辑回归 / GBDT（XGBoost/LightGBM）在手工聚合特征上；可解释、快、稳。

**主模型**：DeepSets/Set Transformer：

```
h_i = MLP(hero_features_i)          # 6 个己方 + 6 个敌方共享
H_own = pool(h_own_1..6), H_opp = pool(h_opp_1..6)
z = concat(H_own, H_opp, H_own - H_opp, H_own * H_opp, global)
p = sigmoid(MLP(z))                  # 或输出 ΔRank/伤害差
```

- 参数量 ~0.3M；CPU 推理 <1 ms；
- 置换不变（槽位顺序无语义，除位置特征）；
- 可选 pairwise interaction（对位矩阵）增强克制表达。

### 4.3 标签

| 标签 | 来源 | 用途 |
|---|---|---|
| `win` | BattleLab/Duel 模拟；线上 `AttackerWin` | 主标签（BCE） |
| `damage margin` | `summary.unitStats` 汇总 | 辅助回归（更稠密） |
| `ΔRank` | `ArenaBattleReport.MyRankBefore/After` | 名次模型（仅线上日志；模拟无） |
| `duration` | `summary.logicSeconds` | 体验约束 |

### 4.4 校准与不确定性

- 概率校准：isotonic/Platt；报告 **Brier/ECE/可靠性图**；
- 不确定性：5 个 ensemble / MC dropout；选择时用 **LCB**（保守）或 Thompson；
- 分布外检测：对手英雄组合/等级区间超出训练分布 → 降权/回退模拟。

### 4.5 数据划分（关键）

| Split | 划分方式 | 测试什么 |
|---|---|---|
| train | 随机阵容对 | 拟合能力 |
| val | 随机阵容对 | 调参/校准 |
| test-opponent | **按对手阵容**留出 | 未见对手泛化（Proposal RQ2） |
| test-hero | 按英雄留出 | 未见英雄泛化 |
| test-level | 按等级段留出（如 Lv30–40 训练，Lv45 测试） | 等级外推 |
| test-composition | 按阵容原型留出 | 组合泛化 |

> 不能按“局”随机划分：同一对阵容的多 seed 会泄漏。

---

## 5. “用 VFA 拟合等级变化”的三种做法

### 5.1 口径 A：等级 → 胜率（推荐）

**问题**：给定双方阵容，英雄等级/星级/装备变化如何改变胜率？

**做法**：

1. 采一批 `(own lineup, opp lineup)`，对每个组合扫 `level ∈ {30,35,40,45,50}`、`star ∈ {0,1,2,...}`；
2. 用 BattleLab/Duel 跑 N 个 seed，得到 `p_win`；
3. 拟合 `p = σ(f(level_own, level_opp, star, equip, lineup features))`；
4. 输出：
   - **偏依赖曲线**：固定阵容，`p_win` 随 `Δlevel = level_own - level_opp` 的变化；
   - **等级等价物**：`ΔL*` 使得 `p(level+ΔL*) = p(star+1)` 或 `p(equip+1)`；即“1 星 ≈ 几级”“1 件装备 ≈ 几级”；
   - **敏感度**：`∂p/∂level`，用于匹配/奖励/难度校准。

**等级等价物的形式化**（在固定阵容对、固定其他变量的条件下）：

```
ΔL* = argmin_{ΔL ∈ ℤ, 1 ≤ level+ΔL ≤ 80} | V_φ(own(level+ΔL), opp) - V_φ(own(star+1), opp) |
```

- 对每个阵容对算一个 `ΔL*`，报告均值/中位数 + bootstrap CI；
- 可分别对“加 1 星”“加 1 件装备”“加 1 级科研”求等价；
- 若 `V_φ` 对 level 单调（加约束），`ΔL*` 可用二分/查表求；
- 产品用途：等级/星级/装备预算换算、匹配分段、回归玩家追赶。

**样本量**：每个阵容对 5 个等级 × 3 个星级 × 3 个装备档 × 5 seeds = 225 局；20 个阵容对 = 4500 局 ≈ 0.5 s × 4500 ≈ 37 min 串行，8 进程 ≈ 5 min。可负担。

**注意**：等级对属性的影响是非线性的（生产公式是 `Hero.ExtraProperty×(Lv-1) + HeroLvUp[Lv,Qua] + HeroStarUp[StarLv,Qua]`，再叠加装备/科研；`0.25+0.75×Lv/MaxLevel` **只是装备主属性成长**，不要当英雄等级曲线），且星级/装备是乘区；VFA 要能表达交互，不能只用线性 `Δlevel`。

### 5.2 口径 B：名次变化（天梯）

**问题**：给定当前 `Rank`、对手 `Rank`、胜负，名次会怎么变？

**做法**：

1. 从 `ArenaBattleReport` 收集 `(MyRankBefore, OpponentRank, Won, MyRankAfter)`；
2. 拟合 `E[ΔRank | rank_self, rank_opp, p_win]`（线性/单调 GBDT/有序回归）；
3. 用 VFA 的 `p_win` 作为中间变量：`E[ΔRank] = p·g_win(rank_self, rank_opp) + (1-p)·g_loss(...)`；
4. 如果服务器公式是 Elo 类，可直接估计 K 因子；如果不是，用非参数拟合 + 单调约束。

**用途**：

- 对手选择：选 `argmax E[ΔRank]` 而不是 `argmax p_win`（打强敌赢了升得多，输了掉得少/多？取决于规则）；
- 匹配/机器人：控制期望名次变化，避免“送分/被送分”；
- 赛季目标：给定当前 rank，推荐“打谁最划算”。

**数据要求**：线上日志（`ArenaBattleReport` 已有字段）；没有线上数据时，用假设的 Elo 公式做合成实验，明确标注“合成”。

> **产品事实**：客户端**没有积分/段位/Elo**，只有整数 `Rank`（越小越前）；`ArenaFinish` 只上报 `AttackerWin/ElapsedMs`，`RankAfter` 由服务端算；`LeaderboardPlayer.Score` 存在但从未读取。所以 B 口径只能用线上 `MyRankBefore/After` 做监督，不能在本地复算排名公式；匹配规则（按什么分段、是否机器人）也不在客户端。

### 5.3 口径 C：玩家等级/成长曲线

- `PlayerLevel` 影响匹配池与战力展示；用 VFA 拟合 `p_win` 对 `PlayerLevel` 的偏依赖；
- 用于“新玩家/回归玩家”的对手强度校准，避免等级压制；
- 与 A 共享模型，只多一个全局特征。

### 5.4 三者的关系

```
英雄等级/星级/装备 ──(A)──> p_win ──(B)──> E[ΔRank]
        │                              │
        └────(C) 玩家等级/成长 ─────────┘
```

- A 是“战斗层”的价值函数；
- B 是“天梯层”的价值函数；
- C 是“匹配层”的协变量；
- 最终推荐 = `argmax` 组合目标（可配置权重）。

---

## 6. 训练数据与仿真管线

### 6.1 数据源优先级

| 优先级 | 数据源 | 优点 | 缺点 |
|---|---|---|---|
| P0 | 线上 `ArenaBattleReport` + `RspArena` | 真实分布、含 ΔRank | 量少、有偏（只记录打过的）、隐私/权限；**没有积分/Elo，只有 Rank** |
| P1 | BattleLab manual 6v6（`isDuelMode=false`） | 快、可复现、可控阵容；已有 6v6 配置 | 不能设 `BattleType=Arena`（技能路径略不同）、无元玩法、敌方无装备/科研 |
| P2 | Unity Duel 跑测器 `CodexP10DuelTeamTestRunner` | 真实规则、逐单位统计 | 慢（PlayMode）、批量成本高 |
| P3 | 纯 PvE 固定对手 | 现成 | 不是 PVP 分布，只能做预训练 |

**建议**：P1 做主力（先确认 `isDuelMode=false` 与正式竞技场的血量口径一致；技能路径差异用 Unity 小样本对拍）；P2 做对拍；P0 做线上校准。
> 注意：P1 的敌方走 `FsMonsterStartUnitData`（Hero 表属性、`HeroEntityId=0`、无装备/科研），这恰好与正式竞技场“防守方无装备/科研”的快照路径一致；但不能模拟“双方都带装备”的假设局。

### 6.2 对手池

- 从线上/测试环境采样真实阵容分布（Proposal E17）；
- 手工构造 6 套“阵营搭配”模板（`Docs/Design/Skill/阵营搭配.md` §4.1–§4.6）；
- 随机组合 + 难度分层；
- 留出 20% 对手阵容做 test-opponent。

### 6.3 成本

- 单局 0.5 s（含进程）/0.16 s（纯战斗）；
- 10^4 局 ≈ 1.4 h（串行）/10–20 min（8 进程）；
- 10^5 局 ≈ 14 h（串行）/1.5–3 h（8 进程）；
- VFA 训练 CPU 分钟级；搜索/PPO 需要更多。

### 6.4 评估

| 指标 | 目标 |
|---|---|
| 校准 | ECE ≤ 0.03；Brier 优于基线 |
| 排序 | top-1 阵容与模拟 oracle 的一致率；top-3 召回 |
| 泛化 | test-opponent 上 log loss/AUC 下降 ≤ 5% |
| 等级外推 | test-level 上偏差 ≤ 5pp |
| 决策收益 | VFA+搜索 vs greedy-by-power 的胜率提升（Proposal RQ2 ≥5pp） |
| 成本 | 代理替代 ≥70% 模拟（Proposal ≤30% 模拟量） |

### 6.5 BattleLab 6v6 与正式 Arena 的保真度差异（写结论时必须注明）

| 差异 | BattleLab manual 6v6 | 正式 Arena/Radar | 影响 |
|---|---|---|---|
| `BattleType` | 只能 Normal/Challenge（由 `bigMapId` 间接决定） | `ArenaBattle=7` / `RadarRaidBattle=8` | 原生 `HeroStarSkill` 只在 Arena/Tower/TalentTower 生效；manual 6v6 走 `P10Unit`/`InitSkills`，**技能安装路径不同** |
| 敌方装备/科研 | 无（`FsMonsterStartUnitData`，`HeroEntityId=0`） | 防守快照也无装备/科研 | 战斗层一致；不能模拟“双方都带装备” |
| 我方装备/科研 | 装备可配；科研恒 0 | 真实 HeroInfo 带装备+科研 | 我方属性略低；高科研账号的结论要打折 |
| 对手池/刷新/排名 | 无 | 服务端 | 只能做战斗层代理，不能代理元玩法 |
| 时限 | `maxFrames` | 客户端常量 180 s；超时判防守胜 | 长局/超时结论要单独校准 |
| 人数 | 配置可写 1–6（不校验） | 上限 6、至少 1 | 评测时记录实际人数 |
| Duel 数值 | `isDuelMode=true` 时 ×6（代码）/×5（文档） | 正式 PVP 不开 Duel | **做 VFA 用 `isDuelMode=false`** |

> 建议：先用 `isDuelMode=false` + `all12_rarity.json` 同款配置跑 100–200 局，与 Unity Duel/竞技场小样本对拍 `winTeam`/存活/伤害量级；把差异写进报告，而不是假设“完全一致”。

---

## 7. 策略选择算法

### 7.1 对手选择（先做）

```
for each opponent i:
    p_i = VFA(own_lineup, opp_lineup_i, levels)
    er_i = RankModel(p_i, my_rank, opp_rank_i)
choose argmax_i (er_i - λ·cost_i)   # 或 Thompson sampling
```

- 4 个动作，样本效率高；可先用规则（战力差/等级差）+ VFA 混合；
- 探索：小概率随机选，或用 Thompson 采样；
- 评估：离线 IPS/DR + 小流量 A/B。

**探索的两种写法**：

```
# UCB（乐观）
score_i = er_i + c * sqrt(log(N) / (n_i + 1))
choose argmax_i score_i

# Thompson（Beta-Bernoulli 近似）
sample p_i ~ Beta(α_i + wins_i, β_i + losses_i)
choose argmax_i  E[ΔRank | p_i, ranks]
```

- `n_i` 是第 i 个对手位被选次数；`c` 控制探索强度；
- 线上流量小的时候，先 ε-greedy（ε=0.1）跑 1–2 周，再上 Thompson；
- 离线评估用 IPS/DR 校正“只记录被选对手”的选择偏差。

### 7.2 阵容选择

| 方法 | 适用 | 成本 | 说明 |
|---|---|---|---|
| Greedy by power | 基线 | 低 | 现成；必须打败 |
| VFA + beam search | 主力 | 中 | 每步用 VFA 打分，保留 top-B；最后 top-k 用模拟复核 |
| VFA + 局部搜索/模拟退火 | 中等 | 中 | 从模板阵容出发换人/换位 |
| PPO 逐槽位 pick | 研究 | 高 | 复用域 A 框架；奖励 = VFA 预测或模拟胜率 |
| 穷举（小候选集） | 上界 | 高 | 只在 6–8 人池上做 |

**推荐**：先做 **VFA + beam search + top-k 模拟复核**，再考虑 PPO。理由：组合空间大、评估昂贵；VFA 是瓶颈，搜索比 RL 更容易拿到可用结果，也更容易解释。

### 7.3 防守阵容

- 目标：`min E_{opp~D}[p_win(opp, defense)]` 或 `min CVaR_α`；
- 用同一 VFA 交换攻防输入；
- 输出 top-k 防守方案 + 对主要对手的胜率矩阵。

### 7.4 基线与消融

| Arm | 说明 |
|---|---|
| Random valid | 随机 6 人 |
| Greedy by power | 战力最高 |
| Greedy by marginal contribution | 逐个选“边际胜率提升最大” |
| Bandit (LinUCB) | 忽略组合交互 |
| VFA + beam | 主力 |
| VFA + PPO | 研究 |
| Simulator oracle（小池） | 上界 |
| 无等级特征 / 无对手特征 | 消融，证明“等级/克制”有用 |

---

## 8. 如何在项目中使用

### 8.1 产品形态

| 场景 | 做法 | 风险 |
|---|---|---|
| 对手选择推荐 | 4 个对手上标“推荐/难度”；不显示精确胜率 | 低 |
| 阵容推荐 | 赛前“推荐阵容/克制提示”；玩家可改 | 低 |
| 防守阵容推荐 | 一键推荐 6 人防守 | 低 |
| 匹配/机器人 | 用 VFA 校准机器人强度，控制目标胜率 | 中（公平/体验） |
| 平衡监控 | 按英雄/等级/星级统计胜率，发现异常 | 低 |
| 数值预算 | 等级↔星级↔装备等价物，辅助设计 | 低 |

### 8.2 技术挂点

- **离线**：Python 训练 VFA；导出 ONNX 或查表；
- **客户端**：赛前 UI 读推荐结果；不参与战斗结算；
- **服务端**：匹配/机器人可用 VFA 的轻量版本（或离线表）；
- **数据**：`ArenaBattleReport` 落库；脱敏；只用于统计/训练；
- **版本**：VFA 模型版本 + 特征 schema + 数据版本；与 `dataFingerprint` 对齐。

### 8.3 安全与公平

- 战斗结果由客户端上报（`AttackerWin`），存在作弊面；VFA 只做推荐/匹配，不做结算；
- 不在客户端暴露“精确胜率/对手隐藏信息”；
- 对手阵容是服务器下发的可见信息，推荐只使用这些信息；
- 遵守隐私/数据使用规范。

### 8.4 与域 A/域 C 的关系

- 与域 A 共享“候选编码器/置换不变”思想，但 PVP 是组合 pick，不是局内序贯；
- 与域 C（平衡审计）共享 VFA：`p_win` 对英雄/等级的偏依赖就是平衡信号；
- 与 `04_技能数值的RL迭代.md` 共享“代理模型 + 真实模拟复核”的范式。

---

## 9. 风险

| 风险 | 影响 | 对策 |
|---|---|---|
| 服务器结算公式未知 | ΔRank 模型不可迁移 | 用线上日志拟合；标注“合成/真实” |
| 客户端上报胜负可作弊 | 数据污染 | 异常检测；只用可信日志；不参与结算 |
| 对手分布非平稳（版本/赛季） | VFA 漂移 | 版本指纹 + 定期重训 + 漂移检测 |
| 组合空间大、评估贵 | 搜索慢 | VFA 代理 + top-k 复核 + 缓存 |
| 等级外推 | 高等级预测失真 | 分层建模/单调约束/外推告警 |
| 展示胜率影响体验 | 玩家焦虑/规避 | 用推荐标签，不展示数字 |
| PVP 模拟环境缺口 | 无法代理元玩法/敌方装备 | 战斗层用 BattleLab；元玩法用线上日志；明确“不是 Arena 完整语义” |
| 小样本过拟合 | 推荐同质化 | 正则/ensemble/多样性约束 |

---

## 10. 三周落地计划（与 05 对齐）

| 周 | 工作 | Gate |
|---|---|---|
| W10（11/16–11/22） | 确认 PVP 决策口径；导出 4 对手/阵容/等级字段；定义对手池；BattleLab 6v6 数据管线（`isDuelMode=false`） | G2-B：能生成 100 组 `(own, opp)` 并跑通 1 局 6v6；VFA 数据 schema 定稿 |
| W11（11/23–11/29） | 采 5k–1w 局；训练 VFA（LR/GBDT/MLP）；校准；test-opponent 评估 | G3-B：VFA 校准 ECE ≤0.05；top-3 召回 ≥70%；对手选择离线收益 > greedy |
| W12（11/30–12/06） | VFA+beam 阵容推荐；top-k 模拟复核；等级等价物；报告 | G4-B：未见对手胜率 ≥ greedy+5pp（或负结果）；等级曲线可解释 |

**降级**：若 BattleLab 6v6 的 `BattleType` 差异导致对拍不通过，用 Unity Duel 跑测器采 2k–5k 局 + PvE 固定对手；VFA 只做“对手选择/等级敏感度”，不做完整阵容搜索。

---

## 11. 参考

- 内部：`Docs/Proposal/2026-11-08_RL_BattleLab_Proposal_提交版.md` §3.3（域 B）；`Docs/Proposal/2026-11-08_项目想法与扩展方向.md` §2；`Docs/Design/Skill/英雄对决模式规则.md`；`Docs/specs/2026-11-06_关卡类型盘点与节奏分析.md` §2.4。
- 代码：`Assets/Scripts/UI/DlgArena.cs`、`Assets/Scripts/UI/DlgBattlePrepare.cs`、`Assets/Scripts/UI/DlgArenaEnd.cs`、`Assets/Scripts/Net/Proto/PBArena.cs`、`Assets/Scripts/FrameSyncBattle/Core/Logic/P10/P10Ext.BattleData.cs`。
- 近期工作：`VGC-Bench`（arXiv:2506.10326，队伍构建×对手适应）；`PTCG-Bench`（arXiv:2605.29653）；`BERTeam`（组合选队 + 未见对手泛化，见相关工作检索）；`RuleSmith`（arXiv:2602.06232，代理模型 + 贝叶斯优化，用于数值迭代）。
