# Part 1 · Motivation

> 正文草稿 v1，英文（按既定决定：正文英文、内部文档中文）。目标长度 ≈1,700 词 / 2.5 页。
> 待确认：① 游戏正式英文名（暂用 *Silent Zone* 作 working title）；② 若需对外匿名，把"首轮试玩 36 份"改为"an internal playtest round"。

---

## 1.1 A game whose battles are automatic but whose decisions are not

*Silent Zone* is a six-hero squad battler with roguelike progression, in development and in its first external playtest round (36 respondents, October 2026). The unusual structural fact about it is where player agency lives: **combat is not one of those places**. Once an engagement starts it resolves automatically, and in the competitive mode the client takes no input during combat at all. Decisions concentrate in two moments:

- **Before a PvP match.** The arena offers four opponents. The player picks one, composes an attacking lineup of up to six heroes (at least one) from the unlocked roster, and separately maintains a defensive lineup. Opponent information is partial — hero identities, levels, star ratings. The outcome updates an integer rank maintained server-side, with no Elo-style rating and no local formula a client could evaluate.
- **Between PvE battles.** A main-line stage is a sequence of waves — loot, stat upgrades, fights, adventure events, combo drafts, scouting, pacts — during which the player resolves roughly **14–36 discrete choices per run** (measured: 35.5 on stage 664111, 14.6 on 664210), each offering one to three candidates drawn from the run's own pool.

This shape is what makes the project tractable and, we think, interesting. The game is a chain of **choice problems wrapped around an automated battle**. A learned policy therefore does not replace execution skill; it addresses the part of the game that is already cognitive — reading a lineup, weighing a card against the run so far, deciding whether the next fight is affordable.

## 1.2 Two product needs, one instrument

The work serves two audiences with a single technical substrate.

**For players: an auto-decision layer.** The intended product surface is a recommendation: given the four visible opponents, which lineup; given the three offered cards, which one. This is deliberately framed as decision support rather than autopilot. It lowers the entry cost for players who do not want to compute a matchup, and it gives experienced players a second opinion they can override. Two constraints follow from that framing and shape the whole study: the policy may only see what the player can see, and every recommendation must be accompanied by a fallback so that a missing or low-confidence answer degrades to the existing rule-based picker instead of blocking the run.

**For designers: a balance instrument.** The team retunes attributes, cards and stage coefficients continuously. In the two weeks covered by this project the level coefficients of 11 stages were re-fitted and written back to the data tables (123 fight rows), a suite of 11 purpose-built test stages covering 450 waves was added, and the measured skill-value library grew from 22 to 232 cards. Each such change invalidates a hand-maintained spreadsheet model, and each invalidates arguments of the form "this card feels strong". What designers need is not another opinion but a **re-runnable measurement**: the marginal contribution of each upgrade category, which cards actually move outcomes, which choices the policy cannot distinguish from each other. That is a different deliverable from the player-facing one, and it turns out to be the easier one to make rigorous — a measurement only has to be reproducible and correctly scoped, whereas a recommendation must also be better than the human alternative.

## 1.3 Why reinforcement learning, and why it became feasible now

Three properties of the problem push away from hand-written rules.

**The state is combinatorial.** A mid-run state is a candidate set crossed with team composition, accumulated attribute levels, wave index, and persistent effects. Any rule that scores a candidate must implicitly weigh all of that; the existing production picker is a weighted sum over a handful of such factors (unlock, core, continuation, hero affinity, archetype, rarity, survivability), and its weights are hand-tuned. Extending it means adding terms by hand for every mechanic the designers introduce.

**The target moves.** Balance changes are frequent enough that a fitted model, whether a rule set or a supervised predictor, is stale within weeks. A learning procedure that consumes the simulator directly can be re-run after each patch, and — more usefully — can report *what changed* between two patches under a fixed protocol.

**The evidence requirement is quantitative.** For the design-side deliverable, an argument that ends in "this card is strong" has no value; the useful form is a paired comparison over a fixed case set with an interval attached. That requirement, more than the modelling, is what drove the engineering in this project.

What made the work feasible is the simulator. `BattleLab` runs the real combat core headlessly and deterministically: a game costs **≈0.17 s of pure simulation**, i.e. **≈21,000 games per hour per process** and ≈170,000 per hour with eight workers, against 3–15 minutes per game in the full client — a **180–1,800×** speed-up. It loads the production data tables unmodified (94 tables, 86,701 rows at the time of measurement) and speaks a stdio protocol, so the Python side never re-implements a combat rule; every outcome in this report came out of the same core that ships. That single property is what makes paired-seed experiments at the 10⁴-game scale affordable, and it is the reason the rest of this report can talk about intervals instead of anecdotes.

## 1.4 Research questions

We deliberately posed questions that the evidence could settle, and recorded in advance what an unfavourable answer would look like.

| ID | Question | Answer in this report |
|---|---|---|
| **RQ1** | Does a masked PPO policy beat non-learning decision rules on cases it was not selected on? | **Yes, but by less than it first appears** — and not against a hand-written production heuristic, which was never implemented (§3.9, §6) |
| **RQ2** | Does the *size* of the observation matter, or its *density*? | **Density.** Adding 78 state dimensions: −3.75 pp / +0.00 pp. Compressing 24 attributes to 8 PCA components: +21.09 pp (§2.3, §3.4) |
| **RQ3** | Does densifying the reward improve final performance at a fixed budget? | **No.** Four shaping modes, none a stable winner, each failing for a reason that can be stated in advance (§3.7) |
| **RQ4** | Does a policy trained on a pre-battle decision domain exploit opponent information, or collapse to a fixed answer? | **It collapses.** Only 6.25 % of drafted answers change when the opponent changes (§2.8) |

Two things are conspicuously absent from that table, and their absence is a finding rather than an omission. There is **no question about which algorithm is best**: the one same-protocol comparison between an on-policy and an off-policy learner that we could run has a resolution of ±8.2 pp and returned 74 vs 72 wins, so an algorithm ranking is not something this study can support (§2.5). And there is **no comparison against the shipped heuristic**, because implementing it as an evaluable policy was not done; the honest statement is that the policy beats random and constant rules by a quantified margin and that its relation to the hand-written rule remains unmeasured (§6).

## 1.5 Contributions

**C1 — A reproducible choice-MDP harness and evaluation protocol over a live simulator.** Deterministic replay with three independent fingerprints (data, reward, source), first-write-frozen budget accounting, case-paired comparison with lineup-clustered bootstrap, and a select/report pool separation designed so that a report pool is used exactly once.

**C2 — A permutation-equivariant candidate encoder with semantic action identity.** The policy scores each candidate through a shared encoder and pools with masked sum/mean reductions, so order-invariance is a property of the architecture rather than something learned; actions are identified by a semantic key plus an order-independent hash, never by slot index. Verified structurally across five network variants.

**C3 — The representation bracket.** Two opposed manipulations on the same task family: expanding the observation with 78 state dimensions produced no gain, while compressing 24 redundant attributes into 8 components produced the largest representation-side gain we measured. The conclusion is about information density and optimisation difficulty, not about information volume.

**C4 — A measured-value skill prior, and the reversal that explains an earlier negative result.** Feeding per-card measured gains through a single switch (232 cards, 82 dimensions) is the only intervention in this project whose effect exceeds the paired resolution: **+8.00 ± 2.62 pp** and **+3.00 ± 2.29 pp** on two stages. The same mechanism had previously produced −10.75 pp when only 22 of 232 cards passed the (then) ten eligibility gates — the sign flipped when coverage went from 2.29 % to 26.29 % of candidates.

**C5 — A reward-design ledger with a machine-checkable contract.** Six reward modes behind one typed contract that rejects illegal combinations and emits each mode's status (default, control, retired). No densification mode wins; each failure has a decidable reason — structural degeneracy (the boss weight can never fire), a potential that is not a function of state, or a value model at AUC 0.51.

**C6 — A quantified resolution floor for the evaluation itself.** Initialisation alone moves step-0 performance by SD 11.4–19.6 pp across five seeds; at n = 400 the absolute minimum detectable effect is 9.5–10.9 pp, falling to 4.6 pp when cases are paired; re-evaluating one checkpoint on a different held-out set moves it by −7.4 pp and +15.8 pp in two instances. Every claim in this report is graded against those numbers.

## 1.6 What this report does not claim

Stated up front, because each of these is a place where a reader might reasonably expect more.

1. **No algorithm ranking.** Our only same-protocol comparison between learning algorithms is inconclusive at its own resolution; the off-policy family in the level domain stopped at smoke level (108 controlled decisions, no performance figures).
2. **No claim of beating a human-written rule.** The production picker was never implemented as an evaluable baseline. The policy is compared against random, constant-position and fixed-template rules only.
3. **No claim about live players.** Every number here is offline, from the simulator and from fixed case sets. How a recommendation affects retention or win rate in the shipped game is not measured.
4. **No automatic rebalancing.** Outputs are evidence, not edits. No attribute, card or stage coefficient in this report was changed by the policy.
5. **No claim of convergence.** Under the present update granularity the policy's action distribution stays close to uniform while its argmax ordering changes; we report pass rates and action-flip rates, and we do not describe the runs as converged (§3.8).

## 1.7 Roadmap

§2 covers the pre-battle domain (PVP lineup drafting): the MDP, the attention encoder, two representation-level improvements, the learned lineup, and a diagnostic probe showing why the task supplies almost no opponent-conditional signal. §3 covers the in-run domain (level three-choice): the harness, the base algorithm, the two representation interventions, initialisation variance, the reward ledger, training-loop work, and the evaluation resolution. §4 turns both lines into statements a designer can act on — which upgrade categories are imbalanced, where attribute dimensionality is redundant, and how far the tool can be trusted. §5 is related work; §6 states limitations and the experiments that would settle what this one could not.
