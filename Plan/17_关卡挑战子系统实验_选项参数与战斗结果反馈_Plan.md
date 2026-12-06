# 关卡挑战子系统实验：选项参数与战斗结果反馈

日期：2026-11-27。状态：实验计划，未实施、未运行。

## 1 实验目标与边界

先验证一个最小闭环：**BattleLab 生成三选一 → Python 收到选项参数 → Python 指定选项 → Core 执行 → Python 收到战斗结果**。

拆成四个独立判定，不能用“有日志”替代全部通过：

1. 选项是否完整、准确地反馈到 Python。
2. 参数是否在提交动作前可用，而非战斗结束后才导出。
3. 指定动作是否确实执行，目标和属性/技能是否发生预期变化。
4. 战斗终局、伤害和承伤是否完整返回，并能关联到本局动作序列。

本轮不训练 PPO，不做14关胜率比较，不计算正式战力，不实施Boss血量×999。只使用固定队伍、固定版本和少量可解释用例。后续模型工程继续复用现有 MaskablePPO 栈，本实验不新增训练框架。

## 2 已核对的接口与缺口

| 来源 | 现有内容 | 本实验需验证/补充 |
|---|---|---|
| FsPolicyDecisionRecord / DecisionSink | 候选身份、slot、稀有度、合法性、选中项与回码等 | 复用日志；当前候选摘要不足以证明完整效果参数反馈 |
| FsSelectionContext | 部分队伍、HP、波次上下文 | 检查真实填充值；不接受恒定占位值作为有效进度 |
| BattleRunner.RunResult | Completed/TimedOut/ExitReason、胜方、帧数、耗时、逐波记录、单位统计 | 验证字段实际序列化到返回消息，并由Python接收 |
| UnitStatRecord | Damage、DamageTaken、Heal、ArmorGain、Dps/Hps等 | 校验统计阶段、归属和含义，不直接称为有效HP损失 |
| 现有 BattleLabProcess | --batch-stdin 整局请求/回复、stderr日志、超时/EOF处理 | 可复用进程工具；整局回复不满足动作前观测要求 |
| Adventure legacy修复 | 默认裸1改为101，已有单关回归 | 本实验显式使用合法codec；不能依赖旧默认DLL已更新 |

源码依据：[决策记录](../../Assets/Scripts/FrameSyncBattle/Core/Logic/Policy/FsPolicyDecisionRecord.cs)、[战斗结果](../../Tools/BattleLab/P10Battle.Harness/BattleRunner.cs)、[Python进程客户端](../../Tools/BattleLab/rl/p10_pvp_rl/battle_client.py)。

## 3 实验分两层，先数据再交互

### E1 离线反馈核验

先运行真实选卡与后续战斗，将候选快照、动作应用后快照、决策日志和summary导出，由Python解析并生成逐字段差异表。确认Core→序列化→Python没有丢字段、换单位或默认值污染。

这一步允许使用现有整局运行入口，但结果只能标为“离线反馈通过”，不能声称已经支持Python逐步控制。

### E2 动作前反馈与同步闭环

在 `AutoResponder.Choose → HeadlessEventBlock.CheckBlock → BattleRunner` 同步调用链的选择点输出decision，等待Python返回动作后继续。等待期间不推进战斗帧，不从另一个线程调用Core。

独立 `--rl-stdio` 入口：stdout只承载JSON，普通日志转stderr；保留原stdout引用作协议通道，不能沿用batch模式的TextWriter.Null设置吞掉decision。Python持续读取输出；Harness有动作等待超时和EOF退出，Python有进程超时与清理。后台读取线程如有需要只处理字节/队列，不操作战斗状态。

最小消息类型：`hello/reset/decision/action/applied/terminal/error/close`。所有消息带protocolVersion、episodeId；decision/action/applied带decisionId与snapshotVersion。旧动作、跨局动作、非法索引直接拒绝，不夹取或替选。复用DecisionSink持久化实际执行记录，扩展关联字段，不维护第二份互相矛盾的动作事实。

## 4 本次最小数据契约

### 4.1 决策前快照

| 分块 | 必需字段 |
|---|---|
| 身份与进度 | episodeId、decisionId、stageId、mapLevelId、waveIndex、总/剩余波数、frame、processor、blockKey、phase |
| 队伍与战场 | 原始队员实例身份、英雄ID、level/star、存活、当前/最大HP、当前相关属性、已拥有技能、可见资源；资源不适用须标识 |
| 每个候选 | candidateIndex、实际payload、key/raw引用、目标角色或范围、rarity、五类语义、主/副槽效果列表 |
| 效果参数 | property、opType、原始值、数值单位、等级缩放参数、解析后值及来源；技能候选保留技能引用和可解析效果，不能伪装成单一属性增量 |
| 状态与合法性 | present、hasReference、解析状态、selectable/mask；真实0、空槽、未知引用、解析失败分别表达 |

schema分为progress/team/candidates/status四块版本化。尚不能提取的必需字段明确记missing并判相应项未通过，不先填0再等待模型适应。种子仅写实验日志，不传入策略观测；不导出未来抽取结果。

### 4.2 动作与执行证据

记录Python请求的索引、候选key、实际payload、wireCode，以及Core接受结果。普通选卡编码100+slot；枚举分支按候选payload映射。

在效果实际应用完成之后、下一战斗帧之前采集after快照；如果效果延迟到后续明确的初始化节点才生效，记录该节点与应用时点，不在Choose返回时就假装已生效。

属性用例比较前后属性及目标mask；技能用例比较拥有记录和实际安装状态。主/副槽分别核对。HP上限变化可能连带当前HP变化，按Core规则给出预期，不能一律用“后值减前值=卡面值”。未选候选不得生效；下一次观测应能看到已完成的状态变化。

### 4.3 战斗结果

terminal至少返回：episodeId、结果schema、completed、timedOut、exitReason、winTeam、frames、logicSeconds、realSeconds、finalPlayState、errors、battleWaves、unitStats。支持的enemyStats也返回；缺失则显式声明能力。

每个单位统计绑定实例/队伍/角色及原始队员或召唤物身份，排除TEAM_HOST冒充英雄。死亡队员仍保留统计；多波同模板敌人不得无说明地混为单个Boss。单位级累计和全队累计使用同一口径。

数据文件与返回消息逐字段对比。completed=true且winTeam为己方才算通关；maxFrames、BlockDeadlock、协议超时、进程崩溃分别标记，不转成普通战败。无summary的早期异常也必须返回error。

## 5 用例与最小预算

先静态寻找现有可复现的候选，优先复用测试Stage；若无法保证三项同时出现，后续实施时使用任务镜像或Harness测试夹具固定候选。不得修改正式表或以伪造summary替代真实战斗。所有fixture在执行前保存原始引用与预期值。

| 用例 | 固定条件 | 核验重点 |
|---|---|---|
| F1 角色属性三选一 | 不同属性或不同目标的3张卡，固定短战斗 | 类型、增量/百分比、目标、主副槽、应用前后差异 |
| F2 团队属性三选一 | 效果覆盖范围可区分的3张卡 | 全队/子集目标，未命中队员不受影响 |
| F3 技能三选一 | 3个不同技能引用，后接真实战斗 | 引用与解析状态、拥有/安装变化、结果反馈 |

F1/F2/F3各从相同开局、相同seed独立运行slot0/1/2，共9局；每个fixture额外重复slot0一次，共3局，验证确定性；每个fixture增加一次“直接应用同一卡”的测试控制，共3局，比较走选择链与直接应用链的属性及战斗结果。直接应用控制仅测试夹具可用，不属于训练动作。

另外3局覆盖：明确可通关、明确会真实战败、故意低maxFrames截断，共18局作为E1预算。胜/败用例需静态设计并确认实际终止状态；若未命中预期，报告该项未覆盖，不把超时冒充战败。

E2复用F1的slot0/1/2三局，加一局“不发送动作→等待超时”的生命周期用例，共4局。暂停测试等待2秒墙钟时间，确认frame和候选快照不变，再提交合法动作。计划总计22次启动；异常诊断追加另记attempt，不混入计划样本数。

协议非法索引、过期decisionId、Python EOF、无合法候选、真实0/未知/解析失败等做小型接口测试，不必为每项跑完整战斗。五类语义全覆盖、Combo/ExpUpgrade/所有事件流程是后续扩展，不作为这22局已经验证的结论。

## 6 判定方法

1. **参数反馈**：必需字段覆盖率100%；整数/枚举/身份精确一致；浮点差异采用字段声明的绝对/相对容差，提前冻结，不用显示文本四舍五入值比对。
2. **执行反馈**：请求索引、执行key和目标一致；属性/技能变化与独立预期匹配。预期来自固定配置与已核对的执行规则，不复用被测Python解析器生成“正确答案”。
3. **结果反馈**：Python收到的字段与原始summary一致；伤害指标额外对照限定时段的原始伤害事件，避免仅验证同一错误汇总被复制两次。FinalDamage与有效HP损失分别命名。
4. **可重复**：相同数据、配置、seed和动作序列，除墙钟耗时、run ID等非确定字段外一致；所有排除字段列白名单。
5. **交互反馈**：decision先于action，action先于applied/terminal；未收到动作不得推进帧；所有响应关联正确且退出有界。

三种动作最终都获胜不算实验失败：本轮验证反馈链，不验证学习信号。应观察实际执行状态差异；伤害是否变化由技能触发和战斗情境决定，不强制每张卡都有更高伤害。无触发机会标记“效果执行/战斗影响未验证”，不因日志有技能名就判有效。

最终分别给出：离线参数反馈、动作前反馈、动作执行、终局反馈、伤害口径、异常终止六项PASS/FAIL/NOT_COVERED，不只给一个总成功标记。

## 7 实施顺序与产物

1. 冻结使用的修复版Harness及bytes指纹；核查fixture可达性、候选差异、队伍合法性与终止预算。战力字段unavailable，不阻塞。
2. 补齐最小快照与after证据，复用原决策/summary记录，实施E1的18局。
3. E1字段与执行核验通过后，实现最小同步桥接，实施E2的4局与接口异常测试。
4. 汇总缺失字段、错误归属、未覆盖流程和建议修复项；闭环通过后才开展学习信号/Boss探针实验。

实际运行前按experiment-run-records登记到 `out/BattleLab/level_challenge/实验记录.md`，每次独立实验建立 `results/_local/<时间>_choice_feedback/`，保存config、raw、logs、analysis。计划时限：每个短战斗fixture最大60逻辑秒，合法决策等待10墙钟秒，单次进程保护60墙钟秒；这些是实验保护预算，不是主线关卡训练时限。超预算时停止诊断，不自动无限延长。

保存内容：表与DLL指纹、实际命令、配置快照、fixture预期、原始decision/action/applied/terminal、decisions.ndjson、summary.json、原始伤害事件、Python接收JSON、字段差异表、执行顺序时间戳、失败日志。报告落 `out/BattleLab/report/<日期>_<HHmm>_choice_feedback.md`。

本计划不创建运行目录、不登记虚假运行、不修改正式表；本轮交付仅为计划文档。
