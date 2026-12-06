# S 字段校验、去重与 Embedding 两版规划

后续版本已拆分为两份独立文档：[S 技能机制数值编码规划 V3](2026-12-02_S技能机制数值编码规划_V3.md)限定 12 Hero，采用机制数值编码较宽版（编码后 1,974 维）；[S 极简百分比编码规划 V3](2026-12-02_S极简百分比编码规划_V3.md)仅保留英雄 ID/属性等级、属性百分比/稀有度及动作 mask（独热 189 维、Embedding 展开 165 维）。两份均含参数对应关系，V3 尚未实施；本文保留原字段审查、小样例预算及四事件扩展的历史依据。

日期：2026-12-02。状态：字段审查与设计，未修改模型、编码器、协议或正式配置，未运行训练。

## 1. 范围与结论

先建立保留字段契约，再比较两版：

- A 版：字段去重与精简，保留类别独热/多热表示，作为可解释基线。
- B 版：使用与 A 相同的语义字段，对英雄身份、属性类型、操作类型做可训练 Embedding；技能集合 Embedding 另作 B2 消融。

删除 key 指的是从模型输入中排除无决策意义的身份串，不删除协议、执行校验与回放日志所需的 key。多数动态 key 现有模型本来就没有使用，不能将其再次排除计算为新增降维收益。

两版共用候选动作、合法 mask、真实终局奖励和评测分布。新增缺失语义需同时进入 A/B，不能让 B 获得更多信息后把收益归因于 Embedding。

## 2. 本次校验依据与边界

静态检查了 `observation.py`、`DecisionSnapshot.cs`、`LevelSession.cs`、`FsUnitProperty.cs`、`FsUnitStatus.cs`、属性枚举和全局资源服务。只读检查已有审计 `20261127_151058_choice_audit_f1454e` 的六份协议日志，共十二个 decision、三十六条角色记录，没有启动或续跑实验。

| 检查 | 结果 | 结论边界 |
|---|---|---|
| `hpMax` 与 `properties.HpMax` | 36/36 相同；源码 `HpMax => Property.Get(HpMax)` | 可确认同源重复，保留一份 |
| `level` 与 `properties.Level` | 36/36 相同 | 前者来自 Data.PropertyData，后者是运行时属性；不能据此证明所有状态等价 |
| `star` 与 `properties.Star` | 36/36 相同 | 同上，暂保留两种口径并显式命名 |
| `properties.None` | 样例全为 0；枚举哨兵，效果解析拒绝 None | 删除模型中的 None 槽；错误效果仍拒绝 |
| `AutoGen` 安装技能 | 样例共有四种不同动态 ID | 不编码动态 ID，但不能推导其持久效果已被完整表示 |
| Combo 第一阶段 | 导出 `targetGroup`，现编码器未读取；key 含方向类型/目标信息 | 先提取稳定方向语义，不能把 key 的语义一起丢掉 |
| 枚举升级分支 | 当前导出 `Unsupported`，严格编码会拒绝 | 先补分支语义与执行验证，不改成零向量通过 |

当前 schema 为：属性 36 种、英雄 3 种、技能 10 种、模板 2 种、阶段 1 种、候选容量 3、每槽修改容量 2。现版输入为 `team[6,65] + candidates[3,264] + context[10] + mask[3] = 1195` 个数值。该规模只代表此样例，不是全关卡规格。

小样例中的零值、恒定值和相等值不构成通用删除依据。本次未验证全部技能族、关卡和异常状态，也未证明新表示达到完全可观测。

## 3. Key 与审计字段处置

| 字段 | 新方案处置 | 原因 |
|---|---|---|
| episodeId、decisionId、snapshotVersion、schemaVersion、fingerprint | 仅协议/审计 | 用于身份、过期动作和版本校验，不表示玩法 |
| candidateHash、候选 key、rawCardKey、动态 skillKey | 不进入网络；保留原始日志与动作映射 | 可能含随机种子、临时身份；多数本来未输入 |
| seed、waveSeed | 仅配置/审计 | 防止隐藏随机信息进入策略 |
| entityId | 仅归属和审计 | 保留角色槽位映射，不学习实例编号 |
| candidateIndex、payload、wireCode | 仅动作执行映射 | 索引不是候选语义；枚举 payload 必须先解析为稳定分支类型 |
| unitId | 保留为 `hero_type` 类别 | 英雄身份决定技能机制，不能当无意义 key 删除；B 版做 Embedding |
| 稳定技能引用 | 保留语义类别，词表映射 | 不使用字符串数值大小；自动生成技能需解析到稳定模板及参数 |
| property/propertyId、opType/opId | 各保留一个规范类型 | 字符串和枚举 ID 双份仅供校验；网络用同一词表索引 |
| target、unitRef、targetSlots、affectRange | 规范化为目标槽位与作用范围 | 不能只删重复字符串而丢失团队/阵营/职业/后续生成目标语义 |
| phase、processor | phase 保留为稳定阶段类别；processor 留审计 | 不以 C# 类名字符串本身作为数值 |
| stageId、mapLevelId、frame | 原始字段留审计，单关精简基线不新增输入 | 多关时应另定义可见关卡上下文，不默认用内部 ID 记忆关卡 |
| rawConfig、error、resolvedDeltaStatus | 留解析校验/审计 | 网络接收校验后的效果参数，不把解析失败当零效果 |

## 4. 去重与保留原则

1. 删除角色的六维解析状态：有效角色必须先通过校验，保留 `unit_present` 区分补齐空槽，保留 `alive` 区分死亡。
2. 删除角色属性表中的 `HpMax` 与 `None`，保留顶层 `hpMax`。等级/星级暂保留 `base_level/base_star` 与 `effective_level/effective_star`，待跨场景证明等价再合并。
3. 删除候选六维解析状态：输入前验证；保留 `candidate_present` 与 `action_mask`，不能把“存在但不可选”误作不存在。
4. 删除效果的六维解析状态、六维引用状态和现编码中的恒定 1；删除可从规范引用集合推导的 `hasReference`。保留效果存在标记，空效果与未知效果必须区别处理，未知仍拒绝。
5. 每条修改删除 `isTeamProperty` 的独立输入：它由属性类型的固定规则决定；规则与数据版本绑定。删除 None 属性类别，不删除合法团队属性类别。
6. 保留修改的 `level` 与 `rawValue`，不可因为当前解析常为 Lv1 就删除层级；加算、百分比、覆盖、计数、等级缩放不能混为同一增量。
7. 保留 `round_valid`，不让“不适用轮次”和真实第零轮混同。真实零、补齐槽、未知类别分别处理。
8. 暂不删除 AttackRange、MoveSpeed、魔攻等样例中可能为零的合法属性，不凭低方差推断其不影响其他角色。

团队属性另有来源问题：单位属性导出遍历全部枚举，包含七个团队资源项；实际团队效果由全局资源服务处理。不能把单位上的零槽当成真实全局值，也不能未经核验直接与 `resources` 合并。A 初版保守保留这些旧槽用于对照；正式迁移须从全局服务取得一致时点的真实值，再删除逐角色重复槽。`ExpGainPct`、`LuckyUpOptionCount`、`LuckyUpMaxLevel` 当前不在五个 resources 字段中，必须先补来源，不能在去重时消失。

## 5. 留下来的字段契约

### 5.1 角色

角色输入范围补充（2026-12-02）：不增加任何装备专属特征，不输入装备 ID、装备槽位、品质、等级、强化等级、套装 ID、装备词条清单或装备 Embedding。角色的数值部分只读取当前角色快照中的基础战斗数值（生命、攻击、防御、攻速等），不按装备来源拆分。

这里“基本数值”按当前角色属性理解，不另算裸装属性：装备若已通过 Core 影响实际数值，该结果仍保留，不从攻击/防御中人为扣除装备贡献。实验开局的装备配置仍可保存在环境配置与审计中，但不直接送入策略。角色身份、位置、已获构筑技能等既定语义字段仍按本节保留；不得借技能集合额外注入装备身份或套装标签。

| 规范字段 | 来源/表示 | 状态 |
|---|---|---|
| unit_present | 角色槽位是否占用 | 保留 |
| hero_type | unitId 的稳定类别 | A 独热，B Embedding |
| alive | 当前生存状态 | 保留 |
| base_level、base_star | 原顶层 level/star，Data.PropertyData 口径 | 暂保留，不能冒充运行时属性 |
| hp、hp_max | HpCurrent、HpMax | 保留绝对量；不另加重复 HP 比例 |
| front、position_index | posRow、posIndex | 保留，槽位与候选目标同步映射 |
| effective_properties | 下列 34 个属性 | 保留，团队项待规范迁移 |
| installed_skill_types | 稳定安装技能集合 | A/B1 保留多热；B2 集合 Embedding |

保守版的 34 个属性：

`AccuratePct, AllDefPct, AllDmgPct, Attack, AttackInterval, AttackRange, AttackSpdPct, CauseHealPct, CriticalBonusPct, CriticalPct, CriticalPctDef, Defend, DodgePct, EffectAccuratePct, EffectDefPct, ExpGainPct, GetHealPct, Level, LuckyUpMaxLevel, LuckyUpOptionCount, MagicAttack, MagicDefPct, MagicDefend, MagicDmgPct, MoveSpeed, MpMax, MpRecoverRate, PhysicsDefPct, PhysicsDmgPct, Star, TeamExperience, TeamLevel, TeamLucky, TeamRefreshCount`。

其中 Level/Star 是 effective 口径；七个团队项为迁移待办。缺失有效状态不能补零通过。

### 5.2 候选与效果

| 规范字段 | 表示 | 状态 |
|---|---|---|
| candidate_present | 一个标记 | 保留 |
| category | 阵营/职业/角色技能、角色/团队属性、升级分支 | 保留 |
| rarity | 稀有度数值 | 保留 |
| target_slots | 六个目标角色标记 | 保留 |
| is_branch | 方向选择或普通效果选择 | 保留 |
| main / secondary | 两个有身份区别的效果槽 | 保留 |
| effect_present | 槽是否存在 | 保留；template=None 的已知空效果可规范化，但与缺失解析不同 |
| template_type | 稳定效果模板 | A/B1 暂用独热，词表很小时无需扩成更大向量 |
| reference_skill_types | 已解析的稳定技能引用集合 | 保留 |
| modifier_present | 实际修改与补齐修改的区别 | 保留 |
| property_type | 35 种合法属性，不含 None，含 HpMax 和团队属性 | A 独热；B Embedding |
| operation_type | 六种 NumericOperation | A 独热；B Embedding |
| modifier_level、raw_value | Core 层级和原始值 | 保留；缩放与单位规则固定 |
| action_mask | 是否可执行 | 必须保留，与候选打分一致 |

`valueUnit` 由规范属性/操作的版本化规则解释，不再独立编码；主副槽、修改顺序、引用归属不能在去重中打乱。

### 5.3 上下文

保留 `phase_type, wave_index, round_index, round_valid, team_level, lucky, exp, refresh_count, tickets`。按样例独热展开为十维。保留固定的数值缩放用于 A/B 公平对照，不同时改奖励或缩放方式。

### 5.4 多流程完整方案必须补齐的字段

以下不在后文保守样例维度内；补齐后要重新生成 schema，A/B 同时增加：

- Combo 的方向类型、目标阵营/职业类型、目标角色槽位；使用显式字段，不靠拆随机 key 猜测。当前 `targetGroup` 未编码可能让不同方向在网络中变成同一个输入。
- 枚举升级的稳定分支类型；当前 Unsupported 路径先通过独立验证再纳入。
- 已获动态技能的稳定模板、参数、等级/层数及作用范围；`selectedSkills` 需与安装技能按来源关联，不直接重复拼接，也不以过滤 AutoGen 代替效果解析。
- 全局资源服务中的经验效率、幸运升级上限等真实状态，补齐后迁移单位团队属性槽。
- 多关任务所需的合法可见关卡上下文。`totalWaves` 当前含“已安排波次，后续可能增加”的含义，不能当成确定的最终总波数；可见性和适用标记需明确。

因此，保守精简版可以先在已覆盖的属性选择范围比较，不能以通过该范围证明全部技能和 Combo 已完整支持。

## 6. A 版：精简字段、保留独热/多热

以当前样例词表与容量算预算：

| 分块 | 原版 | A 版 | 变更 |
|---|---:|---:|---|
| 单角色 | 65 | 57 | 去六维状态、重复 HpMax、None |
| 单条修改 | 46 | 44 | 去 None 类别、isTeamProperty |
| 单效果槽 | 121 | 103 | 去十四维校验/冗余信息，两个修改各减二维 |
| 单候选 | 264 | 222 | 去六维状态，主副槽各减十八维 |
| context | 10 | 10 | 保留 |
| mask | 3 | 3 | 保留 |
| 总数 | 1195 | **1021** | 约减少 14.6% |

公式：`6×57 + 3×222 + 10 + 3 = 1021`。六个角色槽保留，不因当前只有三人就把通用容量改成三人。1021 是规划计算，不是已运行生成的 tensor。

先保持现有共享候选评分网络的主体，避免将结构大改与字段去重混为一次实验。字段表冻结后，再检查同一决策是否仍保留区分不同候选所需的信息。

## 7. B 版：相同字段，类别 Embedding

### 7.1 B1 首次对照

| 类别 | A 版样例宽度 | B1 初始宽度 | 说明 |
|---|---:|---:|---|
| hero_type | 3+UNK=4 | 8 | 三英雄小词表反而增加宽度；用于后续扩英雄的结构对照，不能称该项降维 |
| property_type | 35 | 8 | 所有候选修改共享一张属性 embedding 表 |
| operation_type | 6 | 4 | 保留六种类别，不对枚举值做连续数值缩放 |
| installed/reference skills | 10+UNK=11 | 11 | 首次对照仍用多热，避免集合压缩丢失技能组合 |
| template、category、phase | 小词表独热 | 保持 | 不强行 embedding 所有类别 |

英雄类别索引只用于查表，没有大小、距离含义。PAD 与 UNK 独立；PAD 不参与聚合，未知英雄明确标识。词表与模型一同保存，测试阶段不重建索引、不扩表。关键技能/效果不支持时仍拒绝，而不是用 UNK 掩盖解析失败。

按同一样例计算 Embedding 后展开宽度：单角色 61，单修改 `1+8+4+2=15`，单效果槽 45，单候选 106；合计 `6×61 + 3×106 + 10 + 3 = 697`，相对原版约减少 41.7%。这是嵌入后的表示预算，不是离散 token 原始存储维度，也不等于参数量或算力减少 41.7%。属性词表增加时参数量仍会变化。

### 7.2 B2 可选：技能集合 Embedding

当技能词表明显扩大后，分别对角色已安装技能集合、效果引用集合使用共享稳定技能 Embedding，并用带 mask 的聚合得到十六维摘要，另保留一个数量标量，共十七维。保留角色/效果归属与主副槽身份，不把全队技能全部平均成一个无归属向量。

以当前样例将十一维多热替换为十七维，角色为 67、效果槽为 51、候选为 118，总计 769。比 B1 更宽，当前小词表没有直接降维优势；其意义在于避免未来宽度随技能种类线性增长。池化不是无损压缩，要用包含关键组合差异的用例检验；技能等级/层数等新增数值需另计，不能用 count 代替。

### 7.3 后续结构优化不混入首次比较

角色共享编码到 32 维、队伍聚合到 64 维、候选效果编码到 32 维可以另设实验。对某候选打分时同时保留其目标角色编码，不能仅用全队平均。B1 优先只替换类别表示，A/B 的评分网络容量尽量对齐，并报告参数量。

## 8. 实施及验收顺序

1. 按本字段契约实现独立规范化层，保留原始协议和审计字段；不直接修改旧日志。
2. 先核验 HpMax 等价、重复类型映射、团队属性归属；对未证明重复的等级/星级保留双口径。
3. 构造同类别但不同属性值、目标、阵营/职业方向、技能组合的成对输入，确认规范化没有错误合并可区分状态；缺失/未知/补齐/真实零分别验证。
4. 保存 A 的字段清单、顺序、词表、容量、单位和版本；实现 B1 的 embedding 表及 PAD/UNK 规则，单独输出 raw schema 与嵌入后 shape。
5. 验证候选换序等变、角色槽位和目标同步映射、非法动作屏蔽、保存加载后索引一致。任一容量溢出明确拒绝，不能截断候选或效果。
6. 通过已有协议与学习信号前置条件后，再登记独立实验比较原版、A、B1；B2 与角色聚合结构作为后续消融。

训练与验证使用相同任务、种子划分和预算；比较通关率、采样/训练耗时、参数量及种子间波动，不以维度更小宣称更强。新 schema 不兼容旧 checkpoint；正式多流程维度待缺失语义补齐后冻结。

## 9. Combo 两阶段关联专项检查

2026-12-02 补充：检查当前源码，未重跑真实战斗。结论为动作执行链支持两阶段关联，但现有 S 与 A 精简版的完整 Combo 支持仍需补齐下列字段并修正目标导出。

### 9.1 动作 A 无需改为组合动作

第一阶段输出方向候选索引，Core 在同一 Processor 实例保存 `Phase1Entry`、`Phase1Rarity`；第二阶段读取它们生成并缓存 `Phase2Items`，外部再次选择候选索引，结算消费同一缓存。因此可以保持 `Discrete(Kmax)`，逐决策刷新 mask：Kmax=3 时第一阶段通常 `[1,1,0]`，第二阶段按真实候选数给出 mask。不能提前生成或展示尚不可见的第二阶段候选。

两次选择是同一 episode 的两个连续 transition，第一步不结束 episode；没有即时效果不表示第一步无价值。终局回报可通过 PPO 的价值估计与 GAE 影响前面的方向选择。无须把两次动作合并成六个固定组合，也不因存在关联就必须采用循环网络；前提是观测充分表达当前有效上下文。

实际流程是“选一次方向＋按 Count 选择一至多轮具体卡”，不是永远恰好两步。Processor 使用 `max(1, Count)` 配置第二阶段重复次数；第二阶段可能生成一至三张，零张时跳过，无需伪造选择。原生流程支持第二阶段刷新，但当前 RL 动作范围未纳入刷新。

### 9.2 当前缺口

1. 第一阶段 `targetGroup` 已导出但未编码，Type 22/32 均简化为 TeamProperty；方向类型与阵营/职业目标可能丢失，甚至不同方向编码相同。
2. 第二阶段没有明确编码已选方向类型、目标类别、方向品质与本 Combo 剩余轮次；部分信息体现于具体卡，但未证明足够描述后续多轮收益。不能只加“上一动作是左/右”，那不是稳定语义。
3. **Type 32 目标导出与结算不一致**：`DecisionSnapshot.Candidates` 用 `CollectAlivePlayerUnitsOfJob` 标记目标；当前 `ComboProperty_State.ApplySelectedCard` 对 Type 32 用 `CollectAlivePlayerUnits`，实际为全体存活我方。职业决定属性池，不等于效果只给该职业。应按真实结算统一快照，修正后重新审计，不能沿用旧目标标签训练。
4. 120113 的现有 schema 仅有 Stat 阶段；Combo 两阶段会落入同一个未知阶段类别，不能直接作为完整 Combo 训练 schema。
5. 非 PMO 技能效果仍受严格解析边界限制。历史 9962 跑通不能证明所有方向的效果、观测和训练均已完整支持。

### 9.3 两版必须共同增加的语义

| 字段 | 第一阶段 | 第二阶段 |
|---|---|---|
| selection_phase | ComboDirection | ComboCard |
| direction_type | 每个候选的 11/12/21/22/31/32 稳定类别 | 已选方向类别 |
| target_kind / target_type | 角色、阵营或职业及其稳定类别 | 已选目标类别；不与实际受益范围混淆 |
| target_slots / effect_scope | 可确定的目标或范围语义 | 按真实结算导出的受益槽位，Type 32 为全体存活队员 |
| direction_rarity | 各方向真实品质 | 已选方向品质，与具体卡最终品质分别保留 |
| combo_round / combo_total | 方向阶段与真实计划次数 | 当前轮次和总轮次，明确零基/一基口径 |

`comboInstanceId`、`parentDecisionId` 可供协议与日志关联，不进入网络。字段若可严格从其他保留字段推导，可以只保留一个规范表示，但不能以“通常相同”作为删除依据。新增字段计入新 schema，前述 1021/697/769 预算不包含这部分。

### 9.4 实施后需验证

- 同一初始配置分别选择左右方向，检查第二阶段候选类型、目标与品质遵循各自方向；不要求随机候选逐项相同。
- 验证 Type 11/12/21/22/31/32，特别是混职业队伍中 Type 32 的快照目标与实际全体生效一致。
- 覆盖 Count=1 与 Count>1、少于三候选、零候选跳过，以及阶段变化后的过期动作拒绝。
- 两阶段属于同一条轨迹，第二阶段更新后下一轮状态可见；语义不同的方向不得因 key 去除而编码相同。
- 新 schema 显式区分两个阶段；动作范围内不自动加入刷新。

## 10. Adventure / Stat / Combo / Scout 统一训练范围

2026-12-02 补充规划：四类事件均可纳入同一个关卡策略，按真实决策点连续采样，不拆为四个互不相关的 episode。当前 Stat/Combo 已有外部动作接入，Adventure/Scout 尚未被 LevelSession 显式接管；宿主自动执行不算 PPO 学会了这些事件。本节是扩展目标，不表示已完成实现。

| 事件 | 学习动作 | 必要观测与边界 |
|---|---|---|
| Stat | 选择当前具体候选 | 效果、目标、主副槽、重复轮次；复杂技能仍需解析覆盖 |
| Combo | 先方向，再具体候选，可多轮 | 按第 9 节补关联上下文并修正 Type 32 目标 |
| Adventure | 选择当前可用左/右方案 | 两侧完整收益与代价、即时/延迟效果、可见技能奖励、后续追加敌人；不能把右侧一概视为随机失败 |
| Scout | 每轮继续探索或停止并结算 | 当前轮次/上限、已累计待结算收益、当前可见收益信息、逐轮风险概率与风险后果 |

动作统一为“当前合法选项索引”，候选增加 `action_kind`（选卡/方向/冒险方案/继续/停止）与事件阶段语义；不是输出四种事件类型供模型自由切换。Adventure 两侧均不可用时按 Core 契约自动执行 102 离开，不伪造可学习选择；纯确认、展示、无候选跳过不计模型 step。容量仍由覆盖审计决定，不能保证所有流程都仅有三项。

### 10.1 必须扩展的 S

当前两个 PMO 效果槽不能完整描述四类事件。建议在共用角色/资源上下文外，用有 mask 的类型化效果列表描述每个选项：效果类型、目标、参数、作用时机、持续范围及条件；正面/负面效果均保留，不擅自压成一个“收益分”。先显式支持 PMO/PMOR、技能获得、即时伤害、延迟 Buff、追加敌人和风险插战，未知模板继续拒绝。

Adventure 已发生的延迟 Buff、后续追加敌人，以及 Scout 已累计但未发放的奖励，应成为可见持续状态。它们未必立即反映在角色面板里，不能用“当前属性没变化”判断没有效果。事件类型/动作类型可用小独热，英雄等类别沿用 B 版 Embedding；A/B 必须共享相同扩展语义。旧 1021/697/769 预算不代表四事件完整版维度。

### 10.2 Scout 特别约束

源码先生成 successQueue，再逐轮等待选择；该队列是隐藏随机结果，不能进入策略。风险概率用真实 `GetRiskProbability(round)` 口径；禁止把随机 seed、预生成成功位或未来抽牌作为输入。

尤其不能直接把事件消息中的 `SkillReward != null` 当成可见收益标记：当前赋值受本轮预生成成功结果影响，可能间接泄露成功与否。应核验按钮点击前真实 UI 可见内容，独立构建无泄漏的收益描述；已结算成功历史与待结算奖励则按实际可见信息保留。

当前 Scout 失败会先结算此前成功轮奖励再执行风险，并非默认全部奖励清空。停止探索是结束此事件，不是结束整关；风险插战也应继续由真实 Core 执行，正常战败与技术失败仍分开。

### 10.3 R 与接入顺序

首个公平对照仍采用整关通关 1、正常失败 0，中间事件奖励为 0；获得属性、技能或选择继续本身不额外加分，避免刷事件或偏好冒险的奖励漏洞。需要奖励塑形时另立对照，不随事件接入一起更改目标。

实施顺序：修正 Stat/Combo 状态契约 → Adventure 方案解析、合法性与完整效果执行验证 → Scout 多轮状态、结算和无泄漏检查 → 四类混合关卡。每类先专项验收，再使用同一策略混合训练，报告每类决策覆盖率、回退比例、异常率及最终通关表现。未支持路径保留宿主完整执行并明确标记；不得宣称四类全覆盖。

专项验收包括 Adventure 左右收益与代价同时生效、无可用选项离开、延迟效果持续；Scout 停止/成功/失败/末轮、累计奖励不重发、风险插战；以及 Combo 第 9 节用例。训练计划和 schema 在这些检查通过后再冻结。

## 11. 四类事件的 S 扩展字段契约

本节将第 10 节落实为待实现的输入规格。字段名为拟议规范名，不表示当前协议已提供。现有字段继续按第 3～5 节校验去重；新增部分同时用于 A 字段精简版和 B Embedding 版。

### 11.1 总体结构与取样时点

```text
S = {
  team,                 # 角色状态、稳定技能与作用归属
  context,              # 当前事件阶段、进度、资源
  event_state,          # 当前事件的连续决策状态
  persistent_effects,   # 已承诺/已生效且尚未结束的持续影响
  candidates,           # 当前实际可选动作的语义及效果列表
  action_mask           # 当前合法动作，独立于是否存在
}
```

每次动作前，从同一逻辑边界构建快照。字段只能来自决策时允许玩家掌握的信息；原始审计快照可以更丰富，必须由白名单投影为模型输入，不能将整个消息直接送入网络。属性、待发奖励、延迟效果是不同状态，不相互替代。

### 11.2 共用上下文 context

| 字段 | 类型/单位 | 来源与用途 | 缺失/去重规则 |
|---|---|---|---|
| event_phase | 类别 | 至少区分 StatChoice、ComboDirection、ComboCard、AdventureChoice、ScoutDecision | 替换旧 phase，不再同时输入可推导的 event_type；受控阶段不能落到同一个 Unknown |
| wave_index | 整数 | 当前真实波次 | 沿用，不读取未展示的未来事件 |
| total_wave | 整数＋可用标记 | 当前快照 `progress.totalWaves`，即目前已安排的波数；替代本节原拟名 scheduled_wave_count | 不称为最终总波数；动态插战后更新；先核验可见性，不读取隐藏未来队列 |
| wave_process | 浮点比例＋有效标记 | `wave_index / total_wave`，表示相对于当前已安排波数的进程 | 与 wave_index 同时保留；分子分母来自同一快照；处理规则见下文 |
| round_index | 零基整数＋适用标记 | 当前事件正在决策的轮次 | 替换原轮次字段，不再重复添加 combo_round/scout_round |
| round_limit | 整数＋适用标记 | 当前事件真实计划次数 | Stat/Combo/Scout 从实际状态取得；Adventure 单次可明确为 1 |
| team_level、lucky、exp、refresh_count、tickets | 数值 | 当前团队资源，沿用真实服务值 | 保留现有五项；不由角色上的团队属性槽代替 |
| exp_gain_pct | 千分比 | 全局经验获取效率 | 新增来源适配和可见性核验；不把未导出当作 0 |
| lucky_option_count_bonus、lucky_max_level_bonus | 整数 | 全局幸运升级上限加成 | 与 getter 的“加成”口径一致，不误称最终上限；缺失时禁止假装没有加成 |

`wave_process` 按用户要求作为显式派生特征保留，A/B 两版都增加，不因可由其他字段计算而去重：

```text
wave_process_valid = wave_index 和 total_wave 均有效且允许作为输入，且 total_wave > 0
wave_process = float(wave_index) / float(total_wave)  # valid 时
wave_process = 0.0                                  # invalid 时仅作占位，valid=false
```

保留当前 wave_index 的真实编号口径，不擅自加 1；若为零基索引，最后一波的比例可能小于 1，这是本公式的定义，并不代表未通关。比例直接输入，不再做 log1p 缩放，也不静默裁剪到 [0,1]；异常范围另行核对波次口径。动态插战导致 total_wave 增加时，比例可能下降，应按真实快照重算，不能强制单调或假设它是固定总长度任务的完成百分比。

缺失、未确认可见或 total_wave≤0 时不除法、不伪造分母；占位值与真实零进度由 wave_process_valid 区分。字段验收要求补齐分母来源与可见性；在此之前不宣称该特征已经可用于正式训练。扩展版维度表显式计入 wave_process 一维及其有效标记一维，total_wave 与对应标记单独按上下文规范计数，旧样例预算不变。

`remaining_rounds` 可以从 round_index/round_limit 推导，默认不重复输入。阵营/职业等角色稳定标签可由固定目录映射；若用于解释方向目标，应保留其语义而非仅依赖英雄数字 ID。新增全局资源和总波数先完成可见性核验，确认无法对玩家公开的内部信息只能留审计，不强行纳入 S。

### 11.3 共用候选 candidates

每个选项使用同一外层结构；即使只显示“继续/停止”，也应有动作语义与相应后果描述，不制造虚假的技能卡。

| 字段 | 表示 | 用途 |
|---|---|---|
| candidate_present | bool | 区分实际候选与补齐槽 |
| action_kind | 类别 | ChooseCard、ChooseDirection、ChooseAdventure、ContinueScout、StopScout；不使用左右位置充当语义 |
| category | 类别＋适用标记 | 原构筑类别仅在有意义时保留；能由方向类型严格推导时不重复编码 |
| rarity | 数值＋适用标记 | 卡/方向真实品质；无品质的停止动作不写成最低品质 |
| target_spec | 结构 | 目标种类、稳定阵营/职业类别、角色槽位、作用范围与动态目标规则 |
| effect_list | 有序可变长列表＋mask | 全部收益、代价、即时及延迟效果；容量冻结后补齐 |
| outcome_conditions | 类别/数值＋可用标记 | 无条件、成功触发、失败触发等；概率仅使用可见规则 |

`candidateIndex/payload/key` 仍留在动作适配层。`action_mask` 单独保存，不与 candidate_present 合并。可精确推导的 branch 标记由 action_kind 得到，不再额外输入。

### 11.4 类型化效果 effect_list

扩展版用类型化列表替代固定的“主槽 PMO＋副槽 PMO”表示；两套表示不能同时重复拼接。保留 `source_slot` 与原应用顺序，方便验证主副槽及正负配置映射。正面/负面标签只说明配置来源，不预设其策略价值。

| 共用字段 | 约定 |
|---|---|
| effect_present、effect_type | 存在标记；PropertyModify、SkillGrant、Damage、DeferredBuff、EnemyAdd、FightInsert 等规范类别 |
| source_slot | Main/Secondary、AdventurePositive/Negative、ScoutReward/Risk 等来源身份 |
| target_spec | 受益/受损对象与作用范围；不能把“决定属性池的职业”当成实际受益目标 |
| apply_timing | Immediate、OnEventSettlement、NextFight、FutureFights 等适用时点 |
| condition | 选择即生效、探索成功、探索失败等已知条件；不携带实际未发生的随机结果 |
| duration_spec | 持续场数/轮数/时长及对应单位；区分永久、下一场、有限次数与不适用 |
| typed_parameters | 按 effect_type 编码，保留参数适用标记；不是所有类型共用一个未经解释的数值 |

类型参数最低要求：

| 类型 | 需保留的语义参数 |
|---|---|
| PMO / PMOR | 属性、操作、修改层级、原值、单位规则、目标；PMOR 按真实轮次解析，公开的后续轮规则可另描述，隐藏抽样不输入 |
| SkillGrant | 稳定模板/技能类型、目标、已知等级或层数、效果摘要；只有选择前实际公开的预抽卡才能提供具体身份 |
| Damage | 真实伤害配置的基准、倍率/数值、类型、目标与结算规则；不伪造尚未计算的最终 HP 损失 |
| DeferredBuff | 稳定 Buff 类型、参数、目标、触发时机与持续范围；未解析机制不能只用图标或 key 代替 |
| EnemyAdd | 可见的敌人模板/机制、数量、位置、作用于哪些后续战斗；隐藏具体敌人时只提供公开描述 |
| FightInsert | 风险插战的公开类型/强度信息与发生时机；不暴露未公布的抽取结果或内部战斗层 ID |

逐项解析须与 Core 同源。配置存在但解析不完整为 Unsupported，不能被归为“没有效果”。新增模板改变参数容量时必须升级 schema。

### 11.5 Stat 专属状态

保留当前重复轮次/次数、候选真实主副槽效果、目标、技能前置与已获构筑状态。当前卡已包含的幸运调整数值不再次乘幸运系数；若幸运等级会影响选择触发器且玩家可见，则作为独立语义字段保留。刷新次数属于资源，但刷新尚不属于本轮训练动作；不要因新增 S 自动扩大 A。

### 11.6 Combo 专属状态

第一阶段每个候选提供 `direction_type`、方向目标与方向品质；第二阶段在 event_state 提供 `selected_direction_type`、`selected_direction_target`、`selected_direction_rarity`。这些是已发生选择的可见历史，不是隐藏未来。

当前轮次/总次数统一由 context 提供；第二阶段具体卡的 target_spec 按实际结算生成。Type 32 的属性池职业与“全体存活队员受益”分别表达。第一阶段不能读取未展示的第二阶段候选，第二阶段也不能靠“上次选了索引 0”代替已选方向语义。

### 11.7 Adventure 专属状态

左右两侧各构造一个完整方案，effect_list 同时包含所选侧全部正面与负面配置：PMO、即时伤害、延迟 Buff、技能获得、敌人追加等。与第 10 节一致，当前普通 Adventure 的收益与代价一起应用，不能凭“冒险”名称人为添加成功概率。

合法性由真实选项可用性计算；公开的不可用原因可编码为规范类别，内部错误留审计。两侧都不可用时宿主按 Core 契约离开，不生成全零 mask 的学习决策。一次性消费状态仅用于防止重复执行，不作为常规输入捷径。

选择产生的已知延迟效果随后移入 persistent_effects，后续 Stat/Combo/Scout 也能看到其未结束影响。已即时兑现到角色属性的效果不另存一份“永久属性加成列表”重复输入，除非仍有未体现在面板里的触发机制。

### 11.8 Scout 专属状态与无泄漏要求

| 字段 | 来源/含义 | 可见性与结算要求 |
|---|---|---|
| banked_rewards | 前面成功轮已承诺、尚未发放的奖励列表 | 与已入账属性/技能分开；统一结算后清空；仅保存已公开内容 |
| current_risk_probability | GetRiskProbability(round) 的公开风险口径，0～1000 再统一缩放 | 不用本轮 successQueue 值；成功概率可推导，不重复存储 |
| next_reward_offer | 继续且成功时的公开奖励规则/描述 | 未公开的具体技能用公开类别描述，不填预抽结果 |
| risk_effects | 继续且失败后的真实公开后果 | 属性、伤害或插战等结构化效果；不简化成“丢失全部奖励” |
| settle_on_stop / settle_on_failure | 已有奖励如何结算的规则 | 固定版本下可由规则推导，不重复展开；若事件间有差异需编码 |

继续/停止两个动作共享 banked_rewards 状态，不把整份累计奖励复制两遍。停止兑现已有奖励并退出事件；失败兑现先前成功轮奖励后执行风险；末轮成功兑现含当前轮的累计奖励。所有状态更新必须与实际发放顺序一致。

特别禁止：successQueue、未揭示本轮/未来成功位、随机种子，以及受隐藏成功位控制的“SkillReward 是否为空”标记。已知存在一个未公开奖励应使用基于公开规则的 `details_visible=false`，不能根据隐藏抽取结果改变该标记。若随机结果变化而公开历史与规则相同，动作前的模型输入应相同。

### 11.9 persistent_effects 持续状态

记录已知且未来仍会影响决策的效果：待触发 Buff、已承诺的后续敌人追加、公开的待发生风险战斗，以及尚未兑现的其他事件奖励。每条保留效果类型、参数、目标、剩余持续范围与兑现状态；Scout banked_rewards 在 event_state 维护，不重复复制。

不输入隐藏未来波次队列；“已知某次选择会追加敌人”和“偷看下一场随机刷出的具体敌人”必须区分。内部缓存 key/实例 ID 用于核对与归属，不进入网络。剩余时长或场数若无法可靠导出，标记为来源缺口，不填写猜测值。

### 11.10 A/B 编码、容量与维度

两版使用相同规范字段：A 对类别独热/集合多热；B1 对 hero_type、property_type、operation_type 做 Embedding，其余小类别先保留独热；B2 再单独比较稳定技能集合聚合。不能把未解析效果交给 Embedding 后声称已经支持该机制。

维护三个不同概念：原始字段数、展开/嵌入后的表示宽度、网络隐层宽度。类型化效果列表和持续状态都需要经过覆盖审计确定容量，不预设“三候选×两条属性修改”足够。

```text
D = Umax × D_unit
  + D_context + D_event_state
  + Kmax × (D_candidate_base + Emax × D_effect)
  + Pmax × D_persistent
  + D_masks
```

其中 Umax 为角色容量，Kmax 为候选容量，Emax 为每候选效果容量，Pmax 为持续状态容量；D_event_state 包括已选方向和 Scout 待结算奖励的固定容量表示。所有子列表的 mask 与适用位需列入维度表，公式使用“各项宽度均不含独立 mask，再统一计入 D_masks”的口径，避免重复计数。不同类型参数可采用固定联合结构加适用 mask；具体编码选择冻结后再计算精确维度。

第 6～7 节的 1021/697/769 仍仅是旧样例字段的对照预算，不能直接加一个估算常数作为四类完整版维度。实现前须输出字段顺序、词表、容量、单位、适用标记、原始 shape 和 Embedding 后 shape；总维度暂标“待全流程 schema 审计”，不报未经验证的精确数。

### 11.11 实现验收

1. 候选效果清单逐项对照 Core，收益与代价均完整；没有解析成功却遗漏执行效果的路径。
2. 改变方向目标、风险概率、已累计奖励或延迟效果时，规范 S 能表达对应差异；修改审计 key/随机种子且公开状态不变时，S 不变化。
3. Combo 两阶段、多轮 Scout、Adventure 延迟效果跨事件持续，均按同一条关卡轨迹更新。
4. 所有不适用、补齐、真实零、未公开详情和解析错误有明确不同处理；关键字段 Unsupported 时阻止该路径训练，不静默省略代价。
5. A/B 共用白名单和语义校验，仅编码方法不同；新 schema/可见性版本写入 checkpoint 兼容标识，旧检查点不能直接加载。

## 12. 证据入口

- [当前编码器](../Script/level_challenge/observation.py)、[候选策略](../Script/level_challenge/policy.py)。
- [原始快照构造](../Script/Harness/DecisionSnapshot.cs)、[流程与分支导出](../Script/Harness/LevelSession.cs)。
- [历史样例 schema](../../../out/BattleLab/level_challenge/results/_local/20261127_151058_choice_audit_f1454e/analysis/schema.json)、[原始协议目录](../../../out/BattleLab/level_challenge/results/_local/20261127_151058_choice_audit_f1454e/raw/)。
- [HpMax 来源](../../../Assets/Scripts/FrameSyncBattle/Core/Logic/Unit/FsUnitStatus.cs)、[属性与团队属性判定](../../../Assets/Scripts/FrameSyncBattle/Core/Logic/Unit/FsUnitProperty.cs)、[全局资源服务](../../../Assets/Scripts/FrameSyncBattle/Core/Logic/FsBattleGlobalDynamicService.cs)。
- [后续算法扩展计划](04_PPO后续方法扩展与对照计划.md)。
