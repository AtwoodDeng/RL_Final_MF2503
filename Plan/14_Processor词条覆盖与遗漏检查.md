# Processor 词条覆盖与遗漏检查

日期：2026-11-27。范围：FrameSyncBattle 波次 Processor 工厂、其状态类、事件配置解析与实际结算入口。采用静态代码核对，未扫描当前 xlsx 行的使用分布，未新增跑测，未修改游戏实现。因此“代码支持”不等于“当前配置正在使用”，下列待验证项不能当成已发生的运行故障。

结论：五大类可继续用于构筑内容，但不能覆盖所有事件后果。前版规格遗漏 PMOR、非构筑效果、奖券升级路径及解析／结算差异；PPMO 没有找到源码定义；SSEL 与 ExpUpgrade 的代码能力均比前版固定映射更广。

**后续范围裁定：用户明确风险、即时伤害、延迟 BUFF、物品、新增战斗暂时不考虑。** 本报告保留相关源码事实，但不要求当前阶段实现其观测或执行其专项测试；当前实施范围以 Spec v5 为准。

## 1 入口范围

[Processor 工厂](../../Assets/Scripts/FrameSyncBattle/Core/Logic/WaveProcessor/FsBattleWaveProcessor.cs) 当前分派到八个事件机制：Fight、Adventure、Stat、Loot、Scout、Pact、Mining、Combo，另有 Default/Exp/TicketBox 升级、战后掉落、赌博、默认事件和展示／流程控制。

检查不是把文件名都当成有效入口：Chest、旧 DropEvent/Buff/SkillSelection 等历史分派在工厂中已注释；其中共享 State 仍可能被有效 Processor 复用，必须按调用链判断。

| Processor 或路径 | 词条／数据入口 | 结算和分类 |
|---|---|---|
| Stat | SelType＋候选 SkillSelectionData；直接属性主副槽 PMO | 按五类分类；普通技能卡可间接包含技能层 tag，不只 PMO |
| Combo | Type 11/12/21/22/31/32；动态属性卡 PMO | 两阶段；技能走 ApplySkillSelection，属性走定向 ApplyComboPMOToUnits |
| Adventure 事件波 | 左右正负槽；PMO、DMG、BBUF、SSEL、EADD | 直接修改、当前伤害／治疗、缓存未来 Buff、获得技能、后续追加敌人 |
| Scout 奖励 | PMO、PMOR、ITM、SSEL | 成功轮次累计后结算；PMOR 每成功轮取对应项，超出取末项 |
| Scout 风险 | PMO、DMG、FIGHT、EMY | 属性代价、伤害／治疗、插入事件战斗、插入旧怪物组战斗 |
| Pact | NegConfig 直接按 PMO 解析；RewardSkill 是技能 key | 接受时先属性修改，再给存活玩家安装技能；不是 SSEL 卡获得 |
| Loot | Config 按 PMO／ITM／DMG 分派 | 定时结算属性、掉落、伤害／治疗；不能只把 Loot 看成固定物品 |
| Fight | 怪物组／事件数据；消费 EADD、战前 Buff 状态 | 本身不等于主动策略选择；必须保留此前选择造成的战斗状态 |
| Mining | MiningReward／MiningCritReward 奖励组与缓存物品 | 物品奖励链，不是通用事件 tag 分派 |
| ExpUpgrade | ResolveExpUpgradeMode → Class/Job/Mixed/SkillUnlock/CharacterUpgrade/AutoGenSkill/default | 仅 AutoGen 路径可直接对应角色属性；“当前方案只用角色属性”须限制配置，不是代码固有属性 |
| DefaultUpgrade | 同类模式分派 | 按真实模式和候选内容分类 |
| TicketBoxUpgrade | 先选择兑换类型，后进入技能／属性／Adventure 子状态 | 漏项：类别选择也是独立决策；旧 Adventure 结算与事件波不完全一致 |
| Debug | 可进入旧升级／Adventure 状态 | 仅测试路径，仍需正确标识，不能算普通生产覆盖 |
| AfterBattleDrop | 掉落数据和奖励字符串 | 经统一掉落工具应用，不默认产生五类内容选择 |
| ClickGambleBeforeBattle | UI 返回品质；对应配置 Buff key | 非通用 tag 分派；原任务排除赌博，不因“有 Buff”自动纳入 |
| DefaultEvent | 默认事件 UI／响应 | 未发现上述事件 tag 的独立结算分派，不假设全部支持 |
| AllBegin/AllFinish、WaitNext、RollNextEvent、DisplayRarity、TitleDisplay | 生命周期、抽事件或展示 | 不为纯确认／展示制造 PPO 决策 |
| 历史 SelectUpgrade/Chest/DropEvent/Buff/SkillSelection 文件 | 注释或旧入口、部分共用状态 | 不凭文件存在声称当前工厂覆盖；共享 State 按有效调用处审计 |

## 2 已确认的 tag 矩阵

下表指事件字段的顶层 tag，和技能内部 tag 分开。

| tag | 有效入口 | 实际语义 | 对 S 的影响 |
|---|---|---|---|
| PMO | Stat/Combo 直接属性；Adventure；Scout 奖励／风险；Loot；Pact NegConfig | 属性修改；团队资源与单位属性分别路由 | 五类中的角色／团队属性，另保留正负号、目标、时机 |
| PMOR | Scout RewardConfig | 按成功轮次取一条 PMO，超长轮次复用最后一条 | 团队属性；当前轮次、可见阶段收益必需，不能当作一次同时施加所有项 |
| SSEL | Adventure 正面槽、Scout 奖励；部分体系卡的 SkillObtain 模板 | 取决于 ObtainType 和参数，不只是阵营技能 | 3→阵营技能；2→角色技能；1 未实现不能当作成功属性升级 |
| DMG | Adventure 正负槽、Scout RiskConfig、Loot Config | 对存活玩家执行伤害／治疗 | 当前生命变化／代价，不等于永久面板属性升级 |
| BBUF | Adventure 正负槽 | 缓存 Buff，下一场开场施放，并受持续场数约束 | 待生效 Buff、目标范围、剩余使用信息；不能用选择后即时面板代替 |
| EADD | Adventure 正负槽；Fight 消费 | 整局后续战斗追加敌人，按空位填充；无空位可不追加 | 持续环境变化／风险，不等于立即插入战斗 |
| ITM | Scout RewardConfig、Loot Config | DropId 奖励组展开 | 物品／资源后果；只有解析其真实效果后才能进一步归类 |
| FIGHT | Scout RiskConfig | 从 Fight EventLayerId 池取战斗并插入 | 即时新增战斗风险；不能提前暴露隐藏抽样结果 |
| EMY | Scout RiskConfig | 旧怪物组战斗插入 | 与 FIGHT 的标识和构建方式不同；不得混成 EADD |
| PPMO | 本次 Assets/Scripts 与 BattleLab 源码检索未找到定义／分派 | 前版文档记录不是实现证据 | 标 Unknown；极可能要核对用户原意是否为 PMOR，不能注册成 PMO 别名 |

Pact 的 RewardSkill 不带上述 tag。技能安装、升级和事件奖励可能通过直接字段完成，不能只靠正则匹配 `[TAG]` 盘点内容。

## 3 必须修正的遗漏与差异

### 3.1 PPMO 与 PMOR

P10ConfigUtils 明确定义 P10RoundPropertyModifyConfigTag="PMOR"；Scout 奖励解析调用 ParseRoundConfigs，成功结算调用 GetRoundRewardConfig。Adventure 解析器支持列表中没有 PMOR，更没有 PPMO。

因此前版“Adventure／Scout 同时支持 PMO/PPMO”的表述不能作为代码事实。当前矩阵应为：两者支持 PMO；只有 Scout 奖励支持 PMOR；PPMO 待澄清。若未来要求 Adventure 也支持按轮效果，属于新增能力，而非漏写分类。

### 3.2 SSEL 的类别和扩展格式

FsSkillObtainConfig 的真实格式支持 `[SSEL]{类型#类别#数量#筛选}`，旧两字段继续有效：

- Type=3：团队／流派技能，映射 CampSkill；Category 0 表示不限流派。
- Type=2：个人技能，映射 HeroSkill；Category -1/0/1/2 表示全部／普通／基础／核心。
- Type=1：属性预留，当前没有生效实现，不能映射成一个已实现属性奖励。
- 特定扩展：个人＋基础技能＋正数量＋仅大招筛选，由 Adventure 批量解锁路径处理。多名角色各获不同技能不违反技能不可重复规则，不需要恢复次数账本。

用户前述“Scout/Adventure SSEL 是阵营技能”可作为选定测试配置的约束：必须检查 Type=3。对项目全部代码做盘点时不能忽略 Type=2。

### 3.3 同样解析 SSEL，Scout 与 Adventure 能力并不相同

Adventure 预抽检测 IsBatchUltimate 并调用专用多目标缓存／结算；Scout PrepareSkillReward 使用 GetSkillObtainCandidates，每轮缓存一个 BattleSkillSelectionItem，没看到对应 Count/SkillFilter 批量路径。

结论：不能因为共用 FsSkillObtainConfig.Parse，就宣称 Scout 支持 Adventure 的批量仅大招语义。若把扩展配置用于 Scout，需专门验证数量、过滤和实际发放；本轮未用真实表行复现。

### 3.4 SSEL 负面槽不会获得技能

Adventure 的 LeftNegConfig/RightNegConfig 虽通过同一解析函数，但 SSEL 输出传 `out _` 丢弃；结算只使用左侧或右正面技能奖励缓存。正负四槽的支持矩阵不能完全复制。负面槽放 SSEL 不应被观测编码为有效技能收益。

### 3.5 奖券升级中的 Adventure 结算缺口

TicketBoxUpgrade 与 Debug 注册 FsBattleWave_UpgradeAdventure_State。该旧状态通过 Parse2PropertyAdventureData 取得支持 PMO/DMG/BBUF/SSEL/EADD 的结构，但 AfterResponse 中可见的实际执行是 PMO、SSEL、EADD，未见 DMG 应用和 BBUF 入缓存。

普通 P10BattleEvent_Adventure_Processor 则执行五种路径。故应记录成“解析支持但该结算路径未覆盖”的静态风险，需定向用例确认；不能把普通 Adventure 的通过结果复用给奖券子流程，也不能宣称这条旧路径整体已下线。

### 3.6 Pact 不是另一种 SSEL

Pact 从 RewardSkill 读技能参数，向存活单位 AddSkillByData，并且先施加 NegConfig；其来源身份、目标和先后顺序不同于三选一卡。尚未能从配置证明其归属时，不能把“全体获得技能”直接判为阵营技能。应保留直接技能引用及 Unsupported 状态，或为当前 Pact 白名单定义明确的五类归属。

### 3.7 复合槽不等于任意拼接 tag

ParseAdventureEffectConfig 用 StartsWith 判定一种 tag 后 return；不是遍历一串混合 tag 的通用分派器。复合收益／代价来自不同效果槽，不代表同一字段可以任意拼接 `[PMO]...[SSEL]...`。FsSkillObtainConfig 也明确只读第一条，不能假定 `|` 分隔的多条 SSEL 全部生效。

外部 DataTranslator/SSEL配置.md 仍使用较旧两字段说明、文字类型示例与多条示例，和当前要求数字且只取第一条的解析器不完全一致。文档参考不能替代运行时解析事实；本轮未修改外部文档。

### 3.8 ExpUpgrade 的设计限制必须显式校验

当前 ResolveExpUpgradeMode 根据战斗类型和设置分流，包含 Class、Job、Mixed、SkillUnlock、CharacterUpgrade、AutoGenSkill 与默认技能分支。用户当前方案要求 ExpUpgrade 为角色属性升级，应在测试配置和观测适配中断言模式／候选满足该要求。检测到其他实际内容时报告冲突，不静默强编码 HeroProperty。

## 4 五类之外的后续参考 当前暂缓

继续维持五类构筑内容，不新增“第六种技能类别”。以下为未来扩展时可参考的信息，本阶段不实现风险、即时伤害、延迟 BUFF、物品及新增战斗的观测：

| 后果组 | 最少保留的信息 |
|---|---|
| 即时伤害／治疗 | DMG 类型、数值单位、目标、正负后果与时点 |
| 延迟 Buff | BBUF 引用、施放范围、持续场数、当前缓存是否已生效；只暴露玩家可见部分 |
| 战斗风险 | FIGHT/EMY/EADD 的类型、已公开约束、发生时点、是否持续；不泄漏预生成的隐藏结果 |
| 物品与资源 | ITM/奖励组的可见奖励描述、实际结算记录；不把所有掉落编码为属性加成 |
| Scout 决策过程 | 可见成功概率／风险增长、当前轮次、已累积可保留收益、退出／继续语义；不读取未来成功队列 |
| 多阶段决策 | Combo 第一／二阶段、TicketBox 类型选择与后续选择，不以 K=2 就认作相同内容 |

若首版模型没有这些后果特征，整组事件明确排除或回退，不能只保留“好处”而丢掉风险，也不能删掉不支持的候选来改变原动作集合。

## 5 技能内部 tag 与 Processor 顶层分派分开

项目还定义 DMO、TAR、TRI、TRU、BUF、BUFR、BMO、SBM、SKI、MPU、ARM、DIS、PCA、PCS、PCC 等技能／Buff／触发器词条。Processor 常通过 SkillSelectionData 或技能 key 间接安装它们，不需要在每个事件处理器里重复写分派。

这组词条属于后续技能效果解析覆盖，不表示可直接写入 Loot.Config 或 Scout.RewardConfig。特别是 SKI=施放技能，SSEL=获得技能；BUF=技能执行时施放 Buff，BBUF=跨战斗缓存机制。混淆这些层级会造成错误的生效时点和类别判断。

## 6 定向验收候选及暂缓项

范围更新：第 6、7、8 项涉及 DMG、BBUF、EADD、战斗风险和物品的部分全部暂缓；Pact 等带风险代价的完整决策也暂不纳入。其余仅保留五类构筑、属性解析与分类校验，不模拟 Scout 的风险决策来扩充本阶段任务。

1. Scout PMOR：首轮、第二轮、超出配置长度；按实际成功轮累计结算，而不是一次应用全数组。
2. Adventure PMOR/PPMO：作为不支持配置的负例，不编造成功奖励；Scout PPMO 同理。
3. SSEL Type=2/3 分别核对角色／阵营类别；Type=1 应记录未实现。
4. Adventure 批量仅大招与 Scout 同串配置对照，核对 Count 与 SkillFilter 的差异。
5. Adventure 正面／负面 SSEL 槽对照，确认被丢弃输出不会进入有效效果描述。
6. 普通 Adventure 与 TicketBox Adventure 各跑 DMG、BBUF，验证解析与结算差异。
7. BBUF 检查选择后、下场开场、有效场数消耗；EADD 检查连续战斗和满站位，不能只观察当前波。
8. Scout FIGHT/EMY、Loot/Scout ITM、Pact 直接 RewardSkill，验证非五类内容与间接字段覆盖。
9. ExpUpgrade 用角色属性目标模式作正例，用其他允许模式作分类冲突负例。

这些用例尚未运行，不能累计到前一轮 11 局已完成结果；先前规格的“41 局”也需要按本矩阵重新排期，不能继续假设 Adventure 支持 PPMO。

## 7 主要证据

- [P10ConfigUtils](../../Assets/Scripts/FrameSyncBattle/Core/Logic/P10/P10ConfigUtils.cs)：tag 常量、用途。
- [P10Ext](../../Assets/Scripts/FrameSyncBattle/Core/Logic/P10/P10Ext.cs)：Loot/Pact/Scout/Adventure 解析、SSEL 候选构造。
- [FsSkillObtainConfig](../../Assets/Scripts/FrameSyncBattle/Core/Logic/P10/Adventure/FsSkillObtainConfig.cs)、[AdventureSkillObtain](../../Assets/Scripts/FrameSyncBattle/Core/Logic/P10/P10Ext.AdventureSkillObtain.cs)：SSEL 参数和批量分支。
- [Scout Processor](../../Assets/Scripts/FrameSyncBattle/Core/Logic/WaveProcessor/FsBattleWave_P10BattleEvent_Scout_Processor.cs)、[Adventure Processor](../../Assets/Scripts/FrameSyncBattle/Core/Logic/WaveProcessor/FsBattleWave_P10BattleEvent_Adventure_Processor.cs)、[Pact Processor](../../Assets/Scripts/FrameSyncBattle/Core/Logic/WaveProcessor/FsBattleWave_P10BattleEvent_Pact_Processor.cs)。
- [TicketBoxUpgrade](../../Assets/Scripts/FrameSyncBattle/Core/Logic/WaveProcessor/FsBattleWave_TicketBoxUpgrade_Processor.cs)、[FsBattleWaveState](../../Assets/Scripts/FrameSyncBattle/Core/Logic/WaveProcessor/FsBattleWaveState.cs)：旧 Adventure 注册与结算。
- [ExpUpgrade](../../Assets/Scripts/FrameSyncBattle/Core/Logic/WaveProcessor/FsBattleWave_ExpUpgrade_Processor.cs)、[缓存 Buff 应用状态](../../Assets/Scripts/FrameSyncBattle/Core/Logic/WaveProcessor/FsBattleWave_ApplyCachedBuffs_State.cs)。
