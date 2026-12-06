# 08 · PPO 任务的 S / A / R 与“搜索”怎么做

> 版本：v1（2026-11-16）｜作者：Lead｜对应问题：**构造一个 PPO 的三选一 RL 任务，State/Action/Reward 分别是什么；“搜索”怎么做**
> 前置：`02_三选一决策的RL方案.md`（MDP/网络/PPO 细节）、`06_单一三选一_输入输出示例.md`（一条真实决策）、`01_BattleLab接口现状.md`（环境能力）。

---

## 0. 一页答案

| 要素 | 定义（三选一任务） | 一句话 |
|---|---|---|
| **S（State / Observation）** | `obs_t`：全局段 + 6 人队伍段 + K 个候选段 + mask + candidateHash；由 `FsSelectionContext` 白名单编码 | “玩家此刻看得见的：波次/稀有度/己方队伍/这 K 张卡” |
| **A（Action）** | `a_t = slot ∈ {0..K-1}`，且 `mask[slot]=1`；K 逐决策变化（1–5，`K_max=6`） | “从这次出现的 K 张卡里选一张” |
| **R（Reward）** | 终局 reward（胜负/进度/生存/时长/无效动作）+ 可选 potential shaping；中间 step 通常 0 | “一局结束才算总账；中间步只有塑形项” |
| **搜索** | 训练时=PPO 随机 rollout；推理时=greedy/beam/MCTS/rollout 预算曲线；设计时=超参/特征/奖励的消融搜索 | “训练不搜索，推理才搜索；搜索要用 policy+value 当先验” |

> 关键区分：**环境状态 `s_t`（模拟器内部，含种子/候选池）≠ 智能体观测 `o_t`（玩家可见）**。PPO 用的是 `o_t`；不要把敌方/未来波/种子喂进去。

---

## 1. S：State / Observation

### 1.1 形式

```
o_t = ( g_t , U_t , C_t , m_t , h_t )

g_t : 全局段（~24 维）
U_t : 队伍段（6 × ~18 维）
C_t : 候选段（K × ~24 维，K≤6）
m_t : mask（K_max 维，0/1）
h_t : candidateHash（标量，对拍/漂移检测）
```

- `g_t`：waveIndex/total、wave 机制 one-hot、决策序号、usedRarity、ticket、已选卡计数（技能/属性/体系/职业）、已选阵营/职业计数；
- `U_t`：present/alive/pos/heroId/level/star/HP%/MP%/护甲%/攻/法攻/buff 计数/技能数；
- `C_t`：rarity/layer/logicType/scope/targetHero/卡家族/`continuesBuild`/英雄亲和/阵营亲和/重复/weight/selectable + `cardKey` 嵌入；
- `m_t`：`Selectable` 直接映射；训练时 assert 至少一个 1。

### 1.2 用一条真实决策举例

`06` 里的第 1 个 Stat（frame 246）：

```
g_t: wave=1, total≈8, type=Stat, decision=0, usedRarity=1, tickets=?, selectedCounts=0
U_t: 6 人全 alive, HP%=1.0, heroIds=1011005/1011004/1012003/1012001/1012002/1013002, Lv30
C_t: [
  {key: TeamDef1,       rarity:1, layer:0, scope:ALL_PLAYER, sel:1},
  {key: TeamAttack2,    rarity:2, layer:0, scope:ALL_PLAYER, sel:1},
  {key: TeamPhysicPct1, rarity:1, layer:0, scope:ALL_PLAYER, sel:1}
]
m_t: [1,1,1]
h_t: 915380945
```

> 这里 `skillLogicType/luckLevel/ticket/weight` 在现有日志里没打印；训练时要从 Core 补字段，或先置 0 + mask 位。

### 1.3 两个口径

| 口径 | 包含 | 用途 |
|---|---|---|
| `obs-V`（player-visible，主口径） | 候选 + 己方阵容 + 波次/稀有度/已选卡；**不含**敌方/未来波/种子/战斗内部 | 课程 RQ1；避免“偷看” |
| `obs-F`（full，消融） | 再加 HP/MP/护甲%/存活数/攻防/时间/敌方存活 | 工程/产品；只做消融，不做主结论 |

### 1.4 不是 S 的东西

- 随机种子、候选池全量、未来波配置、敌方阵容/血量（obs-V）、Mining 预生成序列、Scout 成功队列；
- 这些属于环境内部状态，不是玩家可见观测；喂进去会泄漏。

---

## 2. A：Action

### 2.1 形式

```
K = 本次候选数（1..5，K_max=6）
mask[k] = 1 if option.Selectable else 0
a_t ∈ {0..K-1}，且 mask[a_t]=1
wireCode = 100 + a_t        // FsSelectionCodec
```

- 动作是**这次候选列表里的位置**；候选列表由环境给出；
- 身份是 `(kind, key, candidateHash)`，slot 只用于编码；
- `Confirm/AllBegin` 不产生 PPO step；`EnumChoice` 可复用同一套 masked categorical（payload 是枚举值）。

### 2.2 策略输出

```python
logits = policy(obs)                 # [B, K_max]
logits = logits.masked_fill(~mask, -1e9)
dist = Categorical(logits=logits)
a = dist.sample()                    # 训练：采样；评估：argmax
logp = dist.log_prob(a)
```

- 训练必须采样（PPO 需要 `π_old`），评估用 `argmax`；
- 不要用 `softmax` 后再手动乘 mask（会破坏归一化）；直接 mask logits。

### 2.3 动作不是“卡 id”

- 不要用 `cardKey` 做输出维度：卡池会变、新卡会 OOV；
- 输出维度固定 `K_max=6`，用 mask 处理 K<6；
- 训练日志同时记 `slot + key + candidateHash`，评估先比 hash 再比动作。

---

## 3. R：Reward

### 3.1 终局奖励（episode 结束）

| 项 | 值 | 说明 |
|---|---|---|
| 胜负 | 胜 +1.0 / 负 −0.5 / 超时 −0.5 | 主信号 |
| 波次推进 | +0.02 × 通过敌波数；+0.05 × 通过事件波数 | 防“刷第一波” |
| Boss | +0.10 | 关卡高潮 |
| 存活 | +0.30 × 终局 HP% | 唯一稠密的结果相关信号 |
| 时长 | −0.001 × 逻辑秒 | 防拖时间 |
| 无效动作 | −0.05 / 次 | mask 外/hash 不符 |

### 3.2 中间 step 的 reward

- **默认**：中间 step `r_t = 0`，终局一次性给 `R_terminal`；
- **shaping**：`r_t = γΦ(s_{t+1}) - Φ(s_t)`，`Φ` = 逻辑回归/价值模型预测的胜率；
- 不要把“选到某张卡”直接给正奖励（会教策略刷卡，不是赢）；
- shaping 必须做消融（sparse vs shaped），报告里分开。

### 3.3 回报与 GAE

```
R_t = Σ_{l≥0} γ^l r_{t+l}
A_t = Σ_{l≥0} (γλ)^l δ_{t+l},  δ_t = r_t + γV(s_{t+1}) - V(s_t)
```

- `γ=1.0`（episodic，奖励在终局）；shaping 时可用 `γ=0.99`；
- `λ=0.95`；
- 终局 reward 只加在最后一个 transition，GAE 会自动向前传播。

---

## 4. PPO 训练目标（与 S/A/R 对应）

```
L_CLIP = E[ min(ρ_t Â_t, clip(ρ_t,1-ε,1+ε) Â_t) ]
ρ_t = π_θ(a_t|o_t) / π_old(a_t|o_t)
L = L_CLIP + 0.5·L_V - 0.01·H[π_θ(·|o_t)]
```

- `π_θ` 只在 mask 内归一化；
- `L_V` 用 `R_t`（或 `Â_t + V`）做回归；
- `H` 熵退火 0.01→0.001；
- 详见 `02` §6。

---

## 5. “搜索”怎么做

“搜索”在这个任务里有三种不同含义，不要混：

### 5.1 训练时的“搜索”= PPO rollout（不是搜索）

- 用当前随机策略在环境里采样轨迹：`o_t → a_t ~ π_θ(·|o_t) → o_{t+1}`；
- 探索来自**策略分布 + 熵**，不是 MCTS/beam；
- 每个 batch 4096 个决策，4 epoch 更新；
- 这是“采样”，不是“搜索”。

### 5.2 推理时的“搜索”= 在策略之上做 test-time search

三种可选，按成本从低到高：

| 方法 | 做法 | 成本 | 何时用 |
|---|---|---|---|
| **Greedy** | `argmax π_θ` | 1 次前向/决策 | 基线/线上 |
| **Beam search** | 保留 top-B 候选序列，用 `V(s)` 打分；top-k 用真实模拟复核 | B×T 次前向 + 少量模拟 | 离线评估/关键决策 |
| **MCTS / rollout** | 以 policy 为先验、value 为叶值，做 N 次模拟 | N×0.5 s/决策 | 研究/小规模评估 |

**Beam search 伪代码**（推荐先做）：

```python
def beam_search(env, policy, value, B=8, T=20):
    beams = [{"state": env.reset(), "logp": 0.0, "seq": []}]
    for t in range(T):
        cand = []
        for b in beams:
            obs, mask = b["state"].obs, b["state"].mask
            logits = policy(obs).masked_fill(~mask, -1e9)
            logp = log_softmax(logits)
            topk = logp.topk(B)
            for a, lp in zip(topk.indices, topk.values):
                nxt = env.clone_and_step(b["state"], a)  # 需要可克隆/重放
                score = b["logp"] + lp + value(nxt.obs)
                cand.append({"state": nxt, "logp": b["logp"]+lp,
                             "seq": b["seq"]+[a], "score": score})
        beams = top_B(cand, B, key=lambda x: x["score"])
    return max(beams, key=lambda x: x["score"])["seq"]
```

**现实约束**：BattleLab 目前**没有状态克隆**；`env.clone_and_step` 需要：
- 要么从 `(seed, action prefix)` 重放（成本 = 前缀长度 × 0.5 s）；
- 要么只用 `V(s_t)` 做“前缀打分”，不真正展开，最后 top-k 用模拟复核；
- 要么后续加 `--serve-stdio` + reset/replay（见 `01` §10）。

**推荐做法**：
1. 用 PPO policy 的 `argmax` 做基线；
2. 对关键决策（`09` 的 criticality 高）做 **top-k 重放**：对每个候选 `a`，从当前 seed 重放到该决策，强制选 `a`，跑完剩余局，比较终局胜率；
3. 预算曲线：0/8/32/128 rollouts/决策（Proposal A3a），报告“搜索带来的胜率 vs 成本”；
4. 不要在全量评估上用 MCTS（0.5 s/rollout 太贵）。

### 5.3 设计/超参的“搜索”= 消融 + 小网格

| 搜索对象 | 候选 | 方法 |
|---|---|---|
| S | obs-V vs obs-F；去掉候选家族/亲和/父卡链 | 消融矩阵 |
| A | slot vs key；是否纳入 binary/EnumChoice | 消融 |
| R | sparse vs shaped；生存/时长权重 | 消融 |
| PPO 超参 | lr 1e-4/3e-4/1e-3；clip 0.1/0.2；entropy 0.01/0.001；batch 2048/4096 | 小网格/随机搜索（8–12 组） |
| 网络 | flat vs attention；d=64/128；1/2 层 | 消融 |
| 课程 | 固定关 vs 5→8→12→20 波 | 对照 |

- 每组 3 seeds；用 val win rate + 训练稳定性（KL/clipfrac）选；
- 不要用 test 调参；test 只在 G4 用；
- 超参搜索的“搜索成本”远小于 PPO 训练成本，优先做 8–12 组，不要大规模 NAS。

### 5.4 搜索的评估协议

- 同一组 seed、同一组候选（`candidateHash` 相同）比较；
- 配对 McNemar；Wilson CI；
- 搜索带来的增益要减去模拟成本（每局 0.5 s）；
- 报告“greedy / beam-8 / beam-32 / 128-rollout”四条曲线，不要只报最好看的一条。

---

## 6. 端到端示例：一次决策 + 一次搜索

```
1. env.reset(stage=9901, roster, seed=12345)
2. 到 frame 246，返回 obs/mask/hash
3. greedy: argmax π -> slot 2 -> code 102 -> 继续
4. beam-8:
   - 对 [TeamDef1, TeamAttack2, TeamPhysicPct1] 各算 logp + V(next)
   - 保留 top-8 前缀；后续每步展开
5. 终局：winTeam=1 -> R=+1 + 进度 + 生存 - 时长
6. 记录：seq、每步 logp/value、candidateHash、dataFingerprint
```

---

## 7. 与现有接口的对应

| 概念 | 现有接口 | 备注 |
|---|---|---|
| `o_t` | `FsSelectionContext` + `FsObservationBuilder`（待实现） | 现在只有 DTO，没有定长编码 |
| `a_t` | `ISelectionPolicy.TryChoose` → `code=100+slot` | PPO 的 `slot` 必须走 codec |
| `r_t` | Python 侧从 `summary.json`/`decisions.ndjson` 计算 | C# 不写 reward |
| episode | Harness 一进程一局 | 常驻 env 待实现 |
| 搜索 | Python 侧调用 env 重放 | 没有 clone，只能重放 |

---

## 8. 常见错误

| 错误 | 后果 | 正确做法 |
|---|---|---|
| 把环境全状态当 S | 泄漏/过拟合 | 只用 obs-V；obs-F 做消融 |
| 用裸 slot 当动作身份 | 换序/换表后动作错位 | `key + candidateHash` |
| 中间 step 给“选卡奖励” | 策略刷卡不赢 | 终局 reward + potential shaping |
| 训练时也做 beam/MCTS | 采样非 on-policy，PPO 假设破坏 | 训练用采样；搜索只在推理/评估 |
| 用 test 调超参 | 过拟合 test | val 调参，test 只最终用 |
| 忽略数据版本 | 同 seed 结果不可复现 | 固定 `dataFingerprint` |

---

## 9. 一句话总结

- **S** = 玩家可见的 `obs_t`（全局 + 队伍 + 候选 + mask + hash）；
- **A** = 候选 slot（mask 后，K 可变，code=100+slot）；
- **R** = 终局胜负/进度/生存/时长/无效动作（中间步默认 0，可加 potential shaping）；
- **搜索** = 训练时 PPO 采样；推理时 greedy/beam/top-k 重放；设计时消融/超参小网格。不要训练时做搜索，也不要把搜索成本藏起来。
