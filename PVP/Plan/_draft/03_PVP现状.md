> 专题整理：2026-11-27；来源为 Research/Plan/_draft/03_PVP现状.md。保留原文历史状态，当前规格与进度请先阅读 PVP计划汇总.md（草稿位于上一级）。

# 03 PVP 现状（竞技场 / 资源掠夺 / 英雄对决）

> 只读调研，未修改任何代码/配置/表。证据格式 `文件:行号`（相对仓库根）。
> 标注约定：**【已核实】** = 代码/表/文档可直接验证；**【推断】** = 由多处证据推导、未实际跑测。
> 本文只写“现状 + 可用接口 + 缺口”，方案设计见另一份文档。

---

## 0. 结论速览

1. 正式 PVP 只有两种：**竞技场**（`ArenaBattle=7`）与**雷达掠夺**（`RadarRaidBattle=8`）。两者都不走 `BigMapLevel/MapLevel` 关卡表，而是运行时用 `BattleSceneData` 构建「1 个敌人波」的单场战斗。【已核实】
2. **英雄对决（Duel）不是正式 PVP 模式**，只是编辑器/跑测开关（`IsDuelMode`），默认关闭；正式竞技场/雷达战斗不会开启它。【已核实】
3. PVP 的策略只发生在**战前**：6 槽阵容 + 位置、从 4 个对手里选 1、刷新/买次数。**战斗内零决策**（无三选一、无事件、无手动操作）。【已核实】
4. 客户端**没有 Elo/积分/段位**：只有排名（`Rank`）与服务端下发的新排名（`RankAfter`）；对手池、排名变化、奖励全在服务端。【已核实】
5. 可复用跑测：`CodexP10DuelTeamTestRunner`（Unity 批处理，逐单位统计）与 BattleLab（无头，6v6 + `isDuelMode` 已可跑）；缺口是“竞技场语义”（`battleType`、对手/刷新、排名/结算）与“敌方装备/科研”。【已核实 + 推断】

---

## 1. PVP 战斗类型与运行时构建

### 1.1 枚举与语义【已核实】

`Assets/Scripts/DataTableUtil/DataCfgBattle.cs:1012-1022`：

```csharp
public enum MapLevelBattleType {
    None = 0,
    NormalBattle = 1,      // 普通的开格子战斗
    ChallengeBattle = 2,   // 挑战副本
    RetiredCrisisBattle = 5,
    WorldMapBattle = 4,
    TowerBattle = 3,
    TalentTowerBattle = 6,
    ArenaBattle = 7,       // 竞技场：单场英雄对英雄战斗
    RadarRaidBattle = 8,   // 雷达掠夺：单场PVP，无局内奖励/升级波次
}
```

### 1.2 Arena 的 sceneData → `FsBattleStartData`【已核实】

`Assets/Scripts/FrameSyncBattle/Core/Logic/P10/P10Ext.BattleData.cs:386-408`：

- 校验 `ArenaBattleId` 非空、`ArenaEnemyHeroes` 非空（`:388-389`），否则抛 `InvalidOperationException("竞技场战斗身份或防守英雄快照无效")`。
- `SceneName = "Level_Factory"`、`HealingRes = 0`、`BigMapData(0,0,ArenaBattle)`（`:392-394`）——**不读任何关卡/场景表**。
- 我方：`sceneData.lTeamInfo.ForEachHeroByPositionID` → `FsPlayerStartUnitData`（`:395-396`）。
- 敌方：每个 `ArenaHeroView` → `FsMonsterStartUnitData { TypeId=BaseHeroId, positionID=FromSlotID(SlotId), MonsterId=BaseHeroId, Level, Star }`（`:399-404`）。
- **只加一个敌人波** `AddEnemyWave(...)`（`:405`），随后直接 `return arena`（`:407`）；注释写明“直接一场敌人波，结算由客户端上报服务器；不进入任何关卡事件或奖励”（`:406`）。

### 1.3 Radar 的 sceneData → `FsBattleStartData`【已核实】

同文件 `:365-384`：结构同上（`RadarRaidBattleId` + `RadarRaidEnemyHeroes`，敌方同样转 `FsMonsterStartUnitData`，单波，`HealingRes=0`）。
差异：雷达要求 `RadarRaidBattleId` 非空（`:367`），但**不要求玩家阵容非空**（至少 1 人的校验在 UI：`Assets/Scripts/UI/DlgBattlePrepare.cs:190`）。

### 1.4 “无事件波 / 无升级波”的三重保证【已核实】

1. sceneData 分支只加 1 个 `WaveData_Enemies`，不调用 `P10StageWaveBuilder`（`P10Ext.BattleData.cs:405-407`）。
2. 战后处理对 PVP 直接 return：`Assets/Scripts/FrameSyncBattle/Core/Logic/BattleLogic/AfterFightService_Default.cs:124-131`（“PvP单场英雄战斗只需要胜负；不生成关卡经验、AfterBattleDrop或升级波次”）。
3. 升级模式硬编码 `None`：`Assets/Scripts/FrameSyncBattle/Core/Logic/P10/P10BattleSetting.cs:335-348`，`ArenaBattle/RadarRaidBattle` 在 `ResolveDefaultUpgradeMode` / `ResolveExpUpgradeMode` 中**与表配置无关地**返回 `P10UpgradeMode.None`（`:337`、`:346`）；判定入口 `IsDefaultUpgradeEnabledFor/IsExpUpgradeEnabledFor`（`:351-360`）。
4. 经验表初始化也被跳过：`AfterFightService_Default.cs:36-44`（PVP 不解析 `Stage→ExpId`）。

> 因此 `BattleType` 与 `P10UpgradeMode.None` 的关系是**硬编码白名单**，不是表值：只要 BattleType 是 3/5/6/7/8，升级链就是不插。

### 1.5 “6v6”的实际约束：上限 6，不是强制 6【已核实】

- UI 槽位上限：`Assets/Scripts/UI/DlgBattlePrepare.cs:82` `PlayerUnitSlotMaxNum = 6`；左槽 1~6（`:133-142`），右侧敌人预览也按 1~6（`:167-171`、`:1361`）。
- 位置映射：`P10Ext.BattleData.cs:137-154`，slot 1/2/3 → `Front` 1/2/3，slot 4/5/6 → `Mid` 1/2/3（无 Back）。
- 竞技场准备数据：`HeroLimit = 0`（`Assets/Scripts/Procedure/BattlePrepareData.cs:86-101`）→ 不触发“恰好 N 人”校验（`DlgBattlePrepare.cs:296-300` 只对 `_heroLimit>0` 生效）。
- 开战只要求“至少 1 人”：`DlgBattlePrepare.cs:228`。
- 防守阵容保存无人数校验：`DlgBattlePrepare.cs:491-539` 只按当前槽位发 `ArenaDefenseSlot{SlotId,HeroEntityId}`。
- 结论：产品语义是 6v6，**代码允许 1~6 人**（`DlgArena.cs:723-730` 的 `CountHeroes` 也只统计有效槽位）。【已核实】
- 同一方 `HeroId` 不重复：玩家侧靠 UI 锁（`DlgBattlePrepare.cs:972-982` + `1874-1892` 的 `IsOtherHeroInBattleWithSameId`）；敌方只校验**槽位**唯一（`P10Ext.BattleData.cs:401` 的 `usedSlots`），**不校验敌方 HeroId 唯一**。【已核实】

### 1.6 时限与超时判负【已核实】

- 竞技场时限来自客户端常量，不读服务端：`Assets/Scripts/Procedure/BattleSceneData.cs:65` 注释“客户端Constants.xlsx读取的逻辑战斗时限（秒），不从服务端响应读取”；`Assets/GameRes/DataTables/Constants.bytes` 内 `ARENA_BATTLE_TIME_SEC = 180`（二进制表，无行号）。`RspArena.BattleTimeSec` 字段存在（`Assets/Scripts/Net/Proto/PBArena.cs:3340-3343`）但竞技场路径未使用；雷达则用服务端值（`DlgBattlePrepare.cs:208-215`）。
- 超时判防守方胜：`Assets/Scripts/FrameSyncBattle/Unity/BattleRuntime/P10BattleController.cs:194-200`（`BattleUnity.Battle.EndBattleForce(FsBattleLogic.EnemyTeam)`，日志“超时：防守方获胜”）。
- 正常胜负：一方单位全部移除即判负（`Assets/Scripts/FrameSyncBattle/Core/Logic/FsBattleLogic.cs:2712-2736` `GetWinTeamID`）。

---

## 2. 英雄对决（Duel）模式

### 2.1 开关与数据传递链路【已核实】

1. Controller 勾选：`Assets/Scripts/FrameSyncBattle/Unity/BattleRuntime/P10BattleController.cs:30-34`（正式）/ `P10BattleControllerEditorJD.cs:516-519`（编辑器）。
2. 进战斗时传入：`P10BattleController.cs:149` `lobbyData.Parse2FsBattleData(P10DataService, IsDuelMode)`；日志与倍率读取 `:151-157`。
3. 写入起始数据：`Assets/Scripts/FrameSyncBattle/Core/Data/FsBattleStartData.cs:330-336` `public bool IsDuelMode;`（注释说明进入 Replay 快照，回放同口径）。
4. 战斗内读取：`Assets/Scripts/FrameSyncBattle/Core/Logic/FsBattleLogic.cs:940-976`（`IsDuelMode`、`DuelHpScale`、`DuelHealArmorGainScale`）。
5. **注意**：`Parse2FsBattleData` 只在**关卡路径**写 `data.IsDuelMode = isDuelMode`（`P10Ext.BattleData.cs:427-428`）；Arena/Radar 分支在此之前就 `return`（`:384`、`:407`）。所以**用正式 sceneData 走竞技场时，即使把 Controller 的 `IsDuelMode` 勾上也不会生效**。【已核实】

### 2.2 数值口径（生效链路）【已核实】

| 环节 | 代码 | 行为 |
|---|---|---|
| 生命上限 | `FsBattleStartData.cs:72-76, 95-118` | `BuildInitData(... hpScale)` 先复制属性，再 `HpMax = max(1, round(HpMax × hpScale))` |
| 传入倍率 | `FsBattleLogic.cs:1184`、`FsBattleWaveProcessor.cs:1208`、`FsBattleWave_Fight_ProcessorV2.cs:210` | 单位初始化统一走 `GetInitData(dataService, DuelHpScale)` |
| 生命挂钩主值 | `P10Ext.SkillValue.cs:187-218` | `SelfHpMax/SelfHpCurrent/TargetHpMax/TargetHp/SelfArmorMax/TeamHpMaxSum` 的 baseValue ÷ `DuelHpScale` |
| 护甲上限 | `FsBattleGlobalDynamicService.cs:199-215` | `maxArmor = (HpMax / duelScale) × ArmorMaxPct‰` |
| 护甲条分母 | `FsUnitStatus.cs:149-181` | `ArmorPercent` 分母 = `HpMax / duelScale` |
| 生命型伤害封顶 | `FsDamageInfo.cs:1109-1133` | `cap = Source.HpMax / duelScale × TargetHpDmgCapRatio` |
| 治疗获得 | `FsDamageInfo.cs:1028-1053` | 算完最终治疗 `finalHeal × gainScale`（在 `ReceiveHeal` 夹 HP 上限之前） |
| 护甲获得 | `FsArmorInfo.cs:371-375` | `finalArmor > 0` 时 `× DuelHealArmorGainScale`（负值削甲不缩放） |

### 2.3 当前实际倍率：代码默认 **6.0**，不是文档写的 5.0【已核实（重要）】

- 字段默认值：`P10BattleSetting.cs:258` `public float DuelModeHpScale = 6.0f;`
  - 同文件 `:247` 的 XML 注释仍写“默认 5.0”，`:267` 也写“生命 ×5”——**注释与代码值不一致**。
- 表内没有该 Key：`Assets/GameRes/DataTables/P10BattleSetting.bytes` 全表字符串检索不到 `DuelModeHpScale` / `DuelModeHealArmorGainScale`；`UpdateSetting` 只有在 Key 命中时才覆盖（`P10BattleSetting.cs:1699-1704`）。→ 运行时取代码默认 **6.0**。
- 设计文档写 5.0：`Docs/Design/Skill/英雄对决模式规则.md:41-45`（“生命倍率 5.0”）与 `:140` 版本记录（生命 ×5）。
- 历史跑测实测比值 5.00：`Docs/playtest/2026-10-31_英雄对决随机配队跑测/README.md:48`（基础 HP ×5 vs 战斗内 HpMax，比值均 5.00）。
- 【推断】5.0 → 6.0 是后续改动但未同步文档/跑测；当前若再用 `isDuelMode` 跑测，实际是 ×6。**任何引用“×5”的历史结论都需要按 ×6 重跑或改回 5.0 才能对齐。**
- 治疗/护甲系数 `2.5`（`P10BattleSetting.cs:269`）与文档一致（`英雄对决模式规则.md:44`）。

### 2.4 设计文档规则要点【已核实（文档口径）】

`Docs/Design/Skill/英雄对决模式规则.md`：

- 模式定义：双方 6 人（英雄 + R 小黄人）、每方 ID 不重复、双方允许同 ID、位置 = Front 1-3 + Mid 1-3（`:9-14`）。
- 星级规则（2026-10-31 调整后）：UR(Qua4) 3★ / SSR(Qua3) 5★ / SR(Qua2) 10★ / R(Qua1) 10★（R 表内 MaxStar=5，名义 10★ 实际按 5★ 行）（`:21-35`）。
- 等级统一 Lv30；默认**不带装备、不带科研**（`:30-31`）。
- 技能口径：普攻/大招/被动 I/II 在 0★ 就初始安装（`IsLearnFinal=0`、`IsLearnPasv=0`，2026-11-06 起），三选一只出升级卡（`:82-94`）；单场对决无升级波，跑测器显式置 0 兜底（`:91`）。
- 生命/治疗/护甲缩放的含义与示例（`:37-80`）：百分比生命效果绝对量与原模式一致、占 5 倍血池比例变小；治疗/护甲有效获得约普通模式 2.5 倍。
- 已知限制：R 10★ 名义、UR/SP 命名、取整误差、单场测试不代表成型流派（`:127-134`）。

### 2.5 正式 PVP 不会开 Duel【已核实】

全仓库 `IsDuelMode = true` 只出现在 Editor 跑测器（`Assets/Editor/CodexP10DuelTeamTestRunner.cs:409`）与 BattleLab 配置/构建（`Tools/BattleLab/P10Battle.Harness/BattleBuilder.cs:23,66`）；正式 `P10BattleController` 的字段默认 `false`（`:34`）且无生产赋值。→ 竞技场/雷达按普通血量口径运行。

---

## 3. PVP 的“策略选择”到底指什么

### 3.1 赛前选阵容（唯一真正的玩家决策）【已核实】

- 6 槽 × Front/Mid（1~3），每槽一个英雄实例；开战前先把阵容写回服务器 TeamId=1：
  `DlgBattlePrepare.cs:237-243`（`CollectLeftSlotHeroes` → `ReqUpdateTeam`）。
- 再向服务端申请竞技场战斗：`DlgBattlePrepare.cs:244-257`（`ReqArena{ArenaOperation.ArenaStart, TargetActorId, TargetIsRobot}`），用响应里的 `BattleId`/`EnemyHeroes` 构造 `BattleSceneData`（`:251-257`）。
- 阵容编辑 UI：`Assets/Scripts/UI/DlgBattlePrepare.cs:972-982`（同 HeroId 锁定）、`:2103-2167`（上阵/下阵/换位由场上 `BtnSwap` 承担）。
- 位置交换：`:1129-1130` 起（`slot1/slot2` 交换），位置有效性由 slot→position 映射保证。

### 3.2 选对手 / 刷新对手【已核实】

- 对手数量固定 4：`Assets/Scripts/UI/DlgArena.cs:23` `OpponentCount = 4`；渲染 `:567-588`（名字、`Lv`、防守阵容数、`Rank`、`Power`、头像、6 个防守英雄）。
- 刷新：`DlgArena.cs:467-473` → `RequestArena(true)`（`:475-533`）发 `ArenaOperation.ArenaRefresh`（`:489`）。
- 刷新结果与冷却都由服务器给：`Refreshed`（`PBArena.cs:3321`）、`RefreshAvailableAtMs`（`:3310`）；`DlgArena.cs:506-510` 在 `!rsp.Refreshed` 时提示“刷新冷却中/本次未更换对手”；倒计时 `:658-672`。
- 挑战入口：`DlgArena.cs:624-656`，检查 `ActorId>0`、未完成旧战斗、剩余次数；不足则引导购买（`:640-651`）。
- 匹配规则（按什么分段、是否机器人、刷新池多大）**客户端没有实现**：只消费服务器 `Opponents`；唯一可见的是 `ArenaOpponentView.IsRobot`（`PBArena.cs:97`）。→ **未找到实现/由服务端下发**。【已核实（缺失）】

### 3.3 防守阵容【已核实】

- 编辑入口：`DlgArena.cs:460-465`（`BattlePrepareData.CreateArenaDefense(savedSlots)`）。
- 保存：`DlgBattlePrepare.cs:491-539`，`ReqArena{ArenaOperation.ArenaDefenseSave, DefenseSlots=[{SlotId,HeroEntityId}]}`；成功回包只回 `DefenseSlots/MyHeroes`，战力需下次查询（`:312-315` 注释）。
- 防守阵容是“服务器快照”：竞技场开始响应只给 `ArenaHeroView{SlotId,BaseHeroId,Level,StarLevel}`（`PBArena.cs:96`、`:869-902`），**不含装备/科研**。

### 3.4 战斗内是否有三选一 / 事件决策：没有【已核实】

- Arena/Radar 只构建 1 个敌人波（§1.2/1.3），不构建任何 `P10BattleEvent` 波。
- 升级模式硬编码 `None`（§1.4），战后直接 return（§1.4）。
- 战斗为自动 AI（`FsUnitLogic.cs:213-217` 创建 `FsUnitAI_V2` / StrategyAI），玩家无操作接口；PVP 场景也没有 `BattleCommonUI` 的事件交互页（事件波不存在）。
- 因此“PVP 策略”= **战前阵容/位置/对手选择**，不是局内决策。这一点对 VFA 建模很关键：episode 的 action 只在开局发生一次。

### 3.5 雷达掠夺的额外策略维度【已核实】

- 扫描模式 1=占领 / 2=掠夺（`Assets/Scripts/UI/RadarRoomPanel.cs:86-90`、`:444-449`）。
- 目标可见字段：`RadarTarget{Id, ScanMode, RuinId, RuinLevel, ResourceType, RuinSize, Rare, Robot, DefenseHeroes, RewardItemId, RewardCount, DefenseFightPower, ...}`（`Assets/Scripts/Net/Proto/PBRadar.cs:92`），地图按 `ResourceType` 分 4 种模板（`RadarRoomPanel.cs:458-470`）。
- 目标详情：`DlgRadarMatchIntoBattle.cs:54-77` 展示对方战力/奖励/6 个守军，`DefenseHeroes.Count>0 && RewardItemId>0 && RewardCount>0` 才可开战（`:77`）。
- 派遣人数上下限由服务器给：`RspRadar.MinDispatchHeroCount/MaxDispatchHeroCount`（`PBRadar.cs:96`）→ `BattlePrepareData.CreateRadarDispatch`（`BattlePrepareData.cs:65-71`）。
- 开战：先存 Team1，再 `RadarStartRaid{TargetId, RequestId, HeroEntityIds}`，时限用服务端 `rsp.BattleTimeSec`（`DlgBattlePrepare.cs:197-220`）。
- 结算：胜利走 `RadarFinish{AttackerWin=true}` 再查询 `RadarBattleResultQuery`，只有服务器 `RaidBattleState==2` 才显示胜利/发奖（`P10BattleController.cs:211-284`），注释明确“胜负仍为客户端结果，不可视为可信战斗复算”（`:231-232`）。

### 3.6 UI / 协议侧零散事实【已核实】

- `ArenaGameModeSummaryBinding` 只是游戏模式页入口的三项 UI 绑定（排名 `Ranking`、竞技币 `Money`、红点 `Red`），不含逻辑：`Assets/Scripts/MenuTabView/Page/ArenaGameModeSummaryBinding.cs:6-15`；数据由 `GameModePageView.RequestArenaSummary` 发 `ArenaQuery` 后写入（`GameModePageView.cs:381-415`，`SetArenaRank` 在 `:352-355`）。
- 竞技场战斗结束返回主界面后会自动重新打开 `DlgArena`（`Assets/Scripts/Procedure/ProcedureMain.cs:176-182`），雷达则回到雷达室的掠夺页签（`:184-189`）。
- 协议绑定：`ReqArena/RspArena` → `CmdType.ReqArenaId=285 / RspArenaId=286`（`Assets/Scripts/PacketReflect/BindProtoArenaHandler.cs:5-9`；`Assets/Scripts/Net/Proto/PBCmd.cs:349-350`）。

---

## 4. 等级 / 段位 / 积分变化机制

### 4.1 字段盘点：只有 Rank，没有 Score/段位【已核实】

竞技场协议（`Assets/Scripts/Net/Proto/PBArena.cs`）：

| 字段 | 行 | 用途 |
|---|---|---|
| `RspArena.MyRank` | `:3246` | 我的排名（0/负 = 未上榜） |
| `RspArena.RankAfter` | `:3375` | 结算后新排名 |
| `ArenaBattleReport.MyRankBefore/MyRankAfter` | `:1794/:1805` | 战报里的战前/战后排名 |
| `ArenaOpponentView.Rank/PlayerLevel/Power` | `:1224/:1210/:1235` | 对手展示 |
| `RspArena.DailyRemaining/DailyLimit` | `:3386/:3408` | 挑战次数 |
| `RspArena.TodayWins` | `:3450` | 当日胜场 |
| `ArenaHeroView.SlotId/BaseHeroId/Level/StarLevel` | `:869-902` | 防守快照 |

- 全客户端检索 `Score|Elo|Grade|Tier|Rating|Division|Segment|Point|段位|积分`：**Arena/Radar 代码里没有**。唯一 `Score` 在通用排行榜协议 `LeaderboardPlayer.Score`（`Assets/Scripts/Net/Proto/PBLeaderboard.cs:48`），但客户端从未读取（仅 proto 内部序列化，`PBLeaderboard.cs:577,776`）；竞技场排行榜展示的是 `Rank`/`CombatPower`（`RankingPageViewBase.cs:226-240`）。
- 排名区间奖励用 `ArenaRankingRewardEntry{RankMax,RankMin,DropId}`（`PBArena.cs:100`）表达，UI 显示为“第 N 名 / 第 X-Y 名”（`ArenaRankingRewardRowView.cs:59-79`、`:103-106`）——这是**排名段奖励**，不是可升降的“段位”。【已核实】

### 4.2 胜负 → 结算 → 排名变化链路【已核实】

1. 战斗结束回调 `P10BattleController.OnBattleEnd`（`P10BattleController.cs:207`）。
2. 竞技场分支：发 `ReqArena{ArenaOperation.ArenaFinish, BattleId, AttackerWin = winTeam==PlayerTeam, ElapsedMs}`（`:293-295`）。
3. 服务端回 `Settled / MyRank / RankAfter / BonusRewards`；客户端只做展示与入账（`:297-319`）。
4. 结算弹窗显示新排名与“+N / 首次上榜”（`DlgArenaEnd.cs:65-71`），差值只是 UI 计算，不是客户端排名算法。
5. 战报：`ArenaRecordRowView.cs:54-56, 69-80`（`MyRankBefore - MyRankAfter`、升降条）。
6. 失败重试：弹“结果未同步，是否重试提交？”并再次调用 `OnBattleEnd`（`:322-328`）。
7. **客户端不计算排名/积分**；服务端如何算（胜加分？掠夺排名？）不在本仓库。→ **未找到实现/由服务端下发**。

### 4.3 排名奖励 / 胜场奖励 / 次数【已核实】

- 胜场奖励按 `TodayWins >= bonus.Win` 判定可领：`DlgArena.cs:550-564`；档位来自 `WinningBonuses`（`PBArena.cs:99`）。
- 排名奖励：`DlgArenaRankingReward.cs:111`（`ArenaRankingRewardQuery`）、`:134`（`RankingRewardClaimedToday`）、`:139`（服务器未返回时提示检查 `base_arena_ranking_reward`）。
- 挑战次数：`DailyRemaining/DailyLimit`（`PBArena.cs:3386/3408`）+ 购买档位 `ArenaPurchaseTier{PurchaseIndex,CurrencyId,Cost,AddCount}`（`PBArena.cs:101`）；客户端常量 `ARENA_DAILY_FREE_COUNT = 5`（`Assets/GameRes/DataTables/Constants.bytes`）。
- 奖励本体在服务端表：`base_arena_battle_reward` / `base_drop`（`P10BattleController.cs:315` 的错误提示）。

### 4.4 匹配（对手怎么选、按什么分段）：客户端未找到【已核实（缺失）】

- 客户端只发 `ArenaQuery`/`ArenaRefresh`，接收 4 个 `Opponents`（`DlgArena.cs:23, 571`），不具备任何筛选/匹配/分段参数。
- 请求协议 `ReqArena` 只有 `Operation/TargetActorId/TargetIsRobot/BattleId/AttackerWin/ElapsedMs/DefenseSlots/BonusId/PurchaseCount/PurchaseRequestId`（`PBArena.cs:95`）——没有分数/段位输入。
- 因此：**匹配与排名变化规则 = 服务端**。客户端可见的只有结果（`MyRank/RankAfter/RefreshAvailableAtMs/Refreshed`）。

### 4.5 结论

- **没有“积分/段位”系统**；只有“排名（整数名次）+ 排名段奖励 + 每日挑战次数”。
- **没有客户端可复算的等级/段位变化公式**；可用的奖励信号只有服务端返回的 `RankAfter - MyRank`（以及胜负）。
- 若设计需要“Elo/积分/段位”，当前产品**没有现成接口**，必须服务端扩展或客户端离线模拟（后者不能改变线上排名）。

---

## 5. 可复用的 PVP 模拟 / 跑测

### 5.1 `CodexP10DuelTeamTestRunner`（Editor 跑测器）【已核实】

- 用途：读 `Library/CodexDuelTeamTest/request.json` → 打开战斗场景 → 复制测试 Controller → 按 `rounds` 依次开战 → 采集逐单位数据 → 写 `result.json`（`Assets/Editor/CodexP10DuelTeamTestRunner.cs:15-27`）。
- 请求模型：`DuelRequest{scenePath, controllerName, mapId=2003001, timeScale=6, roundTimeoutSeconds=180, rounds[]}`；每轮 `player[]/enemy[]` 每单位 `{heroId,name,qua,level,star,row,index}`（`:41-76`）。
- 每轮配置：`waveSourceMode=Manual`、`leftTestData=player`、`waveTestData=[1 个 enemy 波]`、`IsDuelMode=true`（`:400-410`）。
- 单位转换：`P10BattleUnitTestData`（`useTableProperty=true`、Level/Star、无 Extra Skills）→ `FsPlayerStartUnitData`（`Assets/Scripts/FrameSyncBattle/Unity/BattleRuntime/P10BattleUnitTestDataExt.cs:27-40`）。**敌我双方都走“玩家单位”路径**（与正式竞技场的敌方 `FsMonsterStartUnitData` 不同）。
- 显式关闭三选一学技能：每轮把 `duelSetting.IsLearnFinal = 0; IsLearnPasv = 0;`（`CodexP10DuelTeamTestRunner.cs:569-577`，注意它改的是共享的 `P10DataService` 战斗设置），依赖 `HeroStarSkill`/`P10BattleUnit` 初始技能。
- 结果字段（可直接做奖励/特征）：`winTeam/winTeamName/endReason/logicFrames/logicSeconds`、逐单位 `hp/hpMax/armor/alive/damageHp/damageArmor/healingHp/damageTakenHp/damageTakenArmor/hitCount/critCount/missCount/skills/installedSkills/buffs`、`sameHeroPairs`、双方总伤害/治疗（`:101-175`）。

### 5.2 历史跑测结论（可作基线，但注意规则已变）【已核实（文档）】

`Docs/playtest/2026-10-31_英雄对决随机配队跑测/README.md`：

- 3 场 6v6（旧星级规则：R10/SR6/SSR3/SP3；Lv30；无装备/科研），结果 1 负 2 胜，逻辑时长 42.5/53.9/51.5s（`:22-30`）。
- 胜负不只看总伤害：第 2 场我方总伤害更低却获胜（`:30`）→ 集火/减员效率是关键中间量。
- 同 ID 检查：6 对同 ID 无 buff/状态混淆（`:35-47`）。
- 血量倍率抽样比值 5.00（`:48`）→ 与当前代码 6.0 不一致（见 §2.3）。

### 5.3 BattleLab 对 PVP 的支持【已核实】

- 配置字段 `isDuelMode`：`Tools/BattleLab/P10Battle.Harness/BattleJsonConfig.cs:47-48`；构建时写入 `FsBattleStartData`（`BattleBuilder.cs:19-27, 66`）。
- `playerUnits[]` 支持 `posRow(Front/Mid/Back)/posIndex(1-3)`、`level/star`、`useTableProperty`、`equipSpecs`、`replaceDefaultSkills/extraInitSkills`（`BattleJsonConfig.cs:204-254`）。
- 敌人波：`waves[].type` 仅 `enemy`（manual 模式，`BattleJsonConfig.cs:124-128`）；敌方单位走 `FsMonsterStartUnitData`（`BattleBuilder.cs:155-166`）→ **敌方无装备/科研**，与正式竞技场防守方同路径。
- 已有 6v6 duel 配置：`out/BattleLab/configs/all12_rarity.json`、`battlejd_player.json`、`blue7_smoke.json` 均为 6 玩家 + 1 个 6 英雄敌波 + `isDuelMode=true`；`starlevel_validate.json` 为 4 玩家 + 6 敌（实测读取）。
- 输出：`summary.json` 含 `completed/exitReason/frames/logicSeconds/winTeam/playState/battleWaves[]/unitStats[]/errors[]`（`BattleRunner.cs:145-202`）；`unitStats` 只统计**玩家方**（`:205-219`），敌方需从战斗日志解析。
- 决策日志/策略注入：`selectionPolicy` + `--print-decisions`（README `Tools/BattleLab/README.md:41-59`），但只对含三选一的 stage 跑测有意义，PVP 单场用不到。
- 数据表来自 BattleLab 本地库（`out/BattleLab/DataTables`），禁止直读项目 bytes（README `:17-39`）。

### 5.4 结论：能否用 BattleLab 跑 PVP 代理环境？

**能，但只限“战斗层代理”，不能代理竞技场/雷达的元玩法。**【推断（基于代码路径）】

能跑的部分：

- 6v6 英雄对英雄、Front/Mid 1-3、Lv/Star、装备（仅我方）、`isDuelMode` 数值口径、确定性 seed、自动 AI、胜负/帧数/时长、玩家方逐单位 DPS/HPS。
- 敌方走 `FsMonsterStartUnitData`，与正式竞技场防守方**属性路径一致**（Hero 表算属性、无装备/科研、技能走 P10BattleUnit 组）。

不能跑/缺口：

1. **BattleType 不可配**：`BattleJsonConfig` 没有 battle type 字段；manual 模式用 `bigMapId=2003001` → `BigMapLevel.BattleType=2(ChallengeBattle)`（`Docs/leveldesign/关卡结构说明.md:769`），不填 bigMap 则 `NormalBattle`（`BattleBuilder.cs:43-44`）。因此**走不到 ArenaBattle 专属分支**：原生星级技能路径（`FsUnitLogic.cs:249-258`）、`SkillHandler` 的 Arena 例外（`SkillHandler.cs:292-297`）、升级模式 None（`P10BattleSetting.cs:337`）都不会按竞技场语义触发。
2. **没有竞技场对手/刷新/次数/排名/奖励**：这些只在 `ReqArena` + 服务端；BattleLab 无网络层。
3. **敌方装备/科研不可配**（`BattleBuilder.cs:155-166` + README `:143-151`），这恰好与正式防守方一致，但无法模拟“防守方也带装备”的假设局。
4. **unitStats 只统计玩家方**；敌方逐单位统计需另写日志解析（Duel 跑测器才有）。
5. **站位合法性不校验**：配置可写重复槽位/超过 6 人，需调用方自律。
6. **无 Arena 结算语义**：`AfterFight` 只在 `BigMapData.BattleType` 是 Arena/Radar 时直接 return（`AfterFightService_Default.cs:124-131`）；BattleLab 该字段是 Challenge/Normal，因此战后仍会走经验链路（是否真的涨经验取决于 stage ExpId 与波次 index）。这与竞技场“只判胜负”的语义不同。【推断】

---

## 6. 等级 / 成长数据（VFA 状态/动作特征来源）

### 6.1 表结构【已核实】

| 表 | 文件 | 关键字段 |
|---|---|---|
| `HeroLvUp` | `Assets/Scripts/DataTable/DRHeroLvUp.cs:33-67` | `Lv`, `Qua`, `CostRes`, `ExtraProperty`, `IsAdvance` |
| `HeroStarUp` | `Assets/Scripts/DataTable/DRHeroStarUp.cs:33-85` | `StarLv`, `Qua`, `ExtraProperty`, `MaxLevel`（该星级等级上限） |
| `HeroStarSkill` | `Assets/Scripts/DataTable/DRHeroStarSkill.cs:33-139` | `HeroID`, `StarLv`, `Skill1..Skill10`（按星级解锁的技能 Key） |
| `Hero` | `Assets/Scripts/DataTableUtil/DataCfgHero.cs:56-58` | `GetMaxStar(id)`（每英雄星级上限） |

- 等级上限：`HeroLvUp` 只配到 **Lv80**（Qua1~Qua3），代码注释与夹取常量在 `P10Ext.BattleData.cs:162-174`（`MonsterLevelMin=1 / MonsterLevelMax=80`；越界会抛 `find not id:0`）。
- 星级上限：设计文档给出的品质上限为 UR 20 / SSR 15 / SR 10 / R 5（`Docs/Design/Skill/英雄对决模式规则.md:23-28`），来自 `Hero.MaxStar`；R 小黄人 10★ 只生效到 5★ 行（同文档 `:28`）。【已核实（文档）；未逐行读 Hero 表】
- 技能按星级解析：`P10Ext.cs:7757-7790`（`HeroStarSkill.GetSkillView(heroId, star)`，`IsUnlocked` 才装）；`FsUnitLogic.cs:249-312`（Arena/爬塔/天赋塔用原生星级技能；其它模式走 `P10BattleUnit` 组 + `AddInitSkillGroup` 的星级解析）。

### 6.2 生产属性公式（`CalculateTotalAttr`）【已核实】

`Assets/Scripts/Info/HeroInfos.cs:1234-1349`：

```
基础/成长：
  flat/pct(base)  ← Hero.BaseProperty
  flat/pct(grow)  ← Hero.ExtraProperty × (Lv - 1)
  flat/pct(extra) ← HeroLvUp[Lv, Qua] + HeroStarUp[StarLv, Qua]
  flat/pct(equip) ← 装备主属性 × 强化成长 + 强化词条
  pct(research)   ← HeroResearchEffects.AttributeRate(hero, attr)
汇总：
  百分比类属性 = flatBase + flatExtra + pctBase + pctExtra
  固定值类属性 = (flatBase + flatExtra) × (1 + pctExtra) + pctBase
```

- 关键点：等级成长是 **`ExtraProperty × (Lv-1)` + `HeroLvUp[Lv,Qua]`** 的叠加，不是一条 `0.25+0.75*Lv/MaxLevel`。【已核实】
- **`0.25 + 0.75 × Lv / MaxLevel` 只用于装备主属性成长**：`Assets/Scripts/DataTableUtil/DataCfgEquipment.cs:114-144`（`GetMainPropertyGrowthFactor`），`HarnessHeroAttr.cs:134-146` 同公式复刻。不要把它当英雄等级曲线。【已核实（重要纠偏）】

### 6.3 装备 / 科研口径【已核实】

- 装备只对**玩家拥有的英雄实例**生效：`HeroInfos.cs:1257-1291`（`hero.EquipEntityId → Equip.GetEquipmentInfo`；编辑器/跑测可用 `equipmentOverride` 注入同公式）。
- 套装：`FsPlayerStartUnitData.CapturePlayerSnapshot` 里 `Cfg.Ins.Equipment.GetActiveSetEffects(equippedIds, heroId)`（`FsBattleStartData.cs:202-257`）；2 件/4 件节点由 `EquipmentSetRuntime` 生效。
- 科研：`HeroResearchEffects` 只对“本账号、有 HeroEntityId、且在玩家英雄列表里”的 `HeroInfo` 返回快照（`Assets/Scripts/Info/HeroResearchEffects.cs:6-13`）；否则 `ResearchGrowthSnapshot.Empty`。
  - `ResearchGrowthSnapshot.AttributeRate` = 匹配职业/属性节点的 `Value` 求和 ÷ 10000（`Assets/Scripts/Info/ResearchGrowthSnapshot.cs:24-25`）；`EquipmentRate` 分“装备基础/强化”两类（`:25`）。
- **防守方无装备/科研**：竞技场敌方用 `FsMonsterStartUnitData`（`P10Ext.BattleData.cs:403`）→ `ParseMonsterProperty` 只查 Hero 表、`HeroInfo.HeroEntityId=0`（`:82-92`）→ `CalculateTotalAttr` 的装备/科研项均为 0（`HeroInfos.cs:1288-1291`、`HeroResearchEffects.cs:8`）。这形成“进攻方带装备科研、防守方不带”的**结构性不对称**。【已核实（代码路径）；对胜率的影响为推断】

### 6.4 Harness 属性口径与生产差异【已核实】

- `Tools/BattleLab/P10Battle.Harness/HarnessHeroAttr.cs:9-16` 明确复刻 `Base/Extra + HeroLvUp + HeroStarUp + 装备`；`:56-76` 同公式；`:134-146` 装备成长因子。
- 科研在 BattleLab 恒为 0（同文件 `:15`；README `Tools/BattleLab/README.md:148`）。
- 因此 BattleLab 的属性可用于“进攻方带装备、防守方不带”的代理，但**不等于线上完整属性**（缺科研）。

### 6.5 用 VFA 拟合“等级变化”时可用的状态/动作特征【推断（基于以上事实）】

- 状态：`HeroId`、`Lv`（1~80）、`StarLv`（及 `MaxStar` 上限）、`Qua`、六维/百分比属性、技能 Key 组（`HeroStarSkill` 按星解析）、装备件数/强化等级/套装节点、科研职业/属性 rate、位置（Front/Mid × 1~3）。
- 动作：换英雄、换位置、换对手、刷新（消耗冷却）、购买次数、是否开战；**没有局内动作**。
- 结果：胜负、逻辑时长、存活数/剩余 HP、逐单位伤害/治疗/承伤（Duel 跑测器）；排名变化只有服务端给。

---

## 7. 现状结论

### 7.1 决策变量

| 维度 | 可选值 | 证据 |
|---|---|---|
| 进攻阵容 | 1~6 个英雄，槽位 1~6（Front1-3 / Mid1-3） | `DlgBattlePrepare.cs:82,228`；`P10Ext.BattleData.cs:137-154` |
| 位置 | 每英雄放哪个槽（决定前/中排与 1/2/3 号位） | 同上 + `DlgBattlePrepare.cs:1129-1130` |
| 对手 | 服务器给的 4 个候选之一（可见 Rank/Power/Level/防守 6 人） | `DlgArena.cs:23,567-588,624-656` |
| 刷新 | 是否在冷却结束后刷新对手 | `DlgArena.cs:467-510`；`PBArena.cs:3310,3321` |
| 次数 | 用免费次数或购买次数 | `PBArena.cs:3386/3408`；Constants `ARENA_DAILY_FREE_COUNT=5` |
| 防守阵容 | 6 槽保存，供他人挑战 | `DlgBattlePrepare.cs:491-539` |
| 雷达目标 | 扫描模式（占领/掠夺）+ 目标（资源/稀有/等级/奖励/守军/战力） | `RadarRoomPanel.cs:86-90,458-470`；`DlgRadarMatchIntoBattle.cs:54-77` |
| 局内 | **无** | §3.4 |

### 7.2 可观测状态

- 战前：双方 6 槽 `HeroId` + `Level` + `StarLevel`（`PBArena.cs:96`）、对手 `Rank/Power/PlayerLevel/IsRobot`（`:1210-1235`）、我方 `MyRank/MyPower`（`:3246-3260`）与 `DefensePower`（`:3478-3490`）、防守阵容槽位 `DefenseSlots`（`:3416-3424`）、挑战次数/胜场（`:3386/3450`）。
- 战中：单位 `Hp/HpMax/Armor/Mp`、buff、存活数、逻辑时间（`FsUnitStatus.cs`；`P10BattleAuditTrace.UnitSnapshot` `:43-57`，仅 Editor）。
- 战后：`WinTeam`（`FsBattleLogic.cs:2538`）、存活/伤害/治疗/承伤（Duel 结果模型 `CodexP10DuelTeamTestRunner.cs:101-128`）、`logicSeconds`、`RankAfter`（`PBArena.cs:3375`）。

### 7.3 可用奖励信号

| 信号 | 来源 | 可用性 |
|---|---|---|
| 胜负 | `FsBattleLogic.WinTeam` / `P10BattleController.OnBattleEnd` | 战斗内直接可得 |
| 排名变化 | 服务端 `RankAfter - MyRank` | 仅结算后 |
| 存活/剩余血量 | 战后单位状态 | 可得 |
| 伤害/治疗/承伤/DPS/HPS | Duel 跑测器 result；BattleLab `unitStats`（仅玩家方） | 跑测可得，线上不落地 |
| 战斗时长 | `logicSeconds` / `ElapsedMs` | 可得 |
| 雷达战利品 | 服务端 `RadarBattleResultQuery.Rewards` | 仅服务端确认后 |
| 每日胜场/排名奖励 | 服务端 `TodayWins/WinningBonuses/RankingReward*` | 仅服务端 |

### 7.4 服务端决定 / 客户端不可控

1. 对手池、机器人、刷新冷却、挑战次数（`Opponents/RefreshAvailableAtMs/Refreshed/DailyRemaining`）。
2. 排名变化与排名奖励（`RankAfter/RankingReward*`，服务端表 `base_arena_*`）。
3. 战斗奖励（`BonusRewards`；`base_arena_battle_reward`）。
4. 防守快照的 `Level/StarLevel` 与阵容（开始战斗回包 `RspArena.EnemyHeroes`，元素为 `ArenaHeroView`）。
5. 雷达目标、奖励、结算状态（`RadarTarget/RaidBattleState`）。
6. 胜负的可信性：竞技场结算使用客户端上报的 `AttackerWin`（`P10BattleController.cs:293-295`）；雷达注释也承认“胜负仍为客户端结果，不可视为可信战斗复算”（`:231-232`）。【已核实（现状）；是否为风险取决于服务端校验】

### 7.5 缺口（供方案文档引用）

1. **无积分/段位/Elo 实现**，无法在客户端做“等级/段位变化”的离线学习目标（只能代理“胜负/排名差”）。
2. **无匹配规则代码**，对手分布不可在本地复现（需服务端日志/接口）。
3. **正式 PVP 无法启用 Duel 数值**（`Parse2FsBattleData` 早退，§2.1），想用 ×6 血量做 PVP 模拟只能走 EditorJD/BattleLab。
4. **BattleLab 无法设置 BattleType=Arena**（§5.4），与正式竞技场的技能安装路径有差异。
5. **防守方无装备/科研**是结构性的（§6.3），任何“双方同配置”的模拟都会偏离线上。
6. **Duel 跑测器用“玩家单位”路径建敌方**（`P10BattleUnitTestDataExt.cs:27-40`），与正式竞技场敌方 `FsMonsterStartUnitData` 不同（属性同源但装备/科研快照路径不同）。
7. **DuelModeHpScale 代码 6.0 vs 文档 5.0**（§2.3），所有“×5”结论需重跑。
8. **竞技场时限来自客户端常量 180s**，服务端另回 `BattleTimeSec` 但未使用（§1.6）——两端不一致时会出现结算/判负口径风险。【推断】

---

## 8. 可直接用于设计的事实清单（20 条）

1. `MapLevelBattleType.ArenaBattle=7`、`RadarRaidBattle=8`；注释分别为“单场英雄对英雄战斗”“单场PVP，无局内奖励/升级波次”（`Assets/Scripts/DataTableUtil/DataCfgBattle.cs:1020-1021`）。
2. 竞技场/雷达不走关卡表：`P10Ext.Parse2FsBattleData` 用 `BattleSceneData` 直接构建单场战斗（`Assets/Scripts/FrameSyncBattle/Core/Logic/P10/P10Ext.BattleData.cs:365-408`）。
3. 两种 PVP 都只 `AddEnemyWave` 一次，不构建事件波（同上 `:383`、`:405`）。
4. 战后 PVP 直接 `return`，不产生经验/掉落/升级波（`Assets/Scripts/FrameSyncBattle/Core/Logic/BattleLogic/AfterFightService_Default.cs:124-131`）。
5. `ResolveDefaultUpgradeMode/ResolveExpUpgradeMode` 对 Arena/Radar 硬编码返回 `P10UpgradeMode.None`（`P10BattleSetting.cs:337,346`）。
6. PVP 阵容上限 6 槽（Front1-3 / Mid1-3），开战只要求 ≥1 人，不强制 6 人（`DlgBattlePrepare.cs:82,228`；`P10Ext.BattleData.cs:137-154`）。
7. 竞技场对手固定 4 个，刷新/冷却/结果由服务端下发（`DlgArena.cs:23,489,506-510`；`PBArena.cs:3310,3321`）。
8. 玩家侧同 `HeroId` 重复被 UI 锁定；敌方只校验槽位唯一（`DlgBattlePrepare.cs:972-982,1874-1892`；`P10Ext.BattleData.cs:401`）。
9. 竞技场时长 180s（客户端常量 `ARENA_BATTLE_TIME_SEC`），超时判防守方胜（`Constants.bytes`；`P10BattleController.cs:194-200`）。
10. 进攻方用真实 `HeroInfo`（含装备/科研），防守方用 `FsMonsterStartUnitData`（Hero 表属性，无装备/科研）（`P10Ext.BattleData.cs:395-404,82-92`；`HeroInfos.cs:1288-1291`）。
11. 竞技场走“原生星级技能”路径，雷达不走（`FsUnitLogic.cs:249-258`；`SkillHandler.cs:292-297`）。
12. 战斗内无任何决策：无事件波、升级模式 None、AI 自动战斗（§3.4）。
13. 胜负上报为客户端 `ArenaFinish{BattleId, AttackerWin, ElapsedMs}`，服务端回 `Settled/RankAfter/MyRank/BonusRewards`（`P10BattleController.cs:293-319`）。
14. 客户端无积分/段位/Elo 字段；`LeaderboardPlayer.Score` 存在但未使用（`PBLeaderboard.cs:48`；全仓库无读取）。
15. 排名奖励按 `RankMax~RankMin` 段发放，日领（`PBArena.cs:100`；`ArenaRankingRewardRowView.cs:66,106`；`DlgArenaRankingReward.cs:134`）。
16. 决斗模式只是编辑器/跑测开关，正式 PVP 不开（`P10BattleController.cs:34`；`CodexP10DuelTeamTestRunner.cs:409`；`BattleBuilder.cs:23`）。
17. `DuelModeHpScale` 代码默认 **6.0**、表内无 Key；文档/历史跑测写 ×5（`P10BattleSetting.cs:258`；`英雄对决模式规则.md:41-45`；`README.md:48`）。
18. 治疗/护甲获得 ×2.5，在最终值/上限夹紧前生效（`FsDamageInfo.cs:1042-1051`；`FsArmorInfo.cs:371-375`）。
19. 等级成长 = `ExtraProperty×(Lv-1) + HeroLvUp[Lv,Qua]`；`0.25+0.75*Lv/MaxLevel` 只用于装备主属性（`HeroInfos.cs:1234-1349`；`DataCfgEquipment.cs:114-144`）。
20. BattleLab 可跑 6v6 英雄对英雄 + `isDuelMode`（已有 `all12_rarity.json` / `battlejd_player.json` / `blue7_smoke.json` 三份 6v6 配置），但不能设置 `BattleType=Arena`、不能代理对手/排名/结算，且 `unitStats` 只统计玩家方（`BattleJsonConfig.cs:47-48`；`BattleBuilder.cs:17-48,155-166`；`BattleRunner.cs:187-195`；`out/BattleLab/configs/*.json`）。

---

## 附：本次调研用到的“可用接口”清单

| 接口 | 位置 | 用途 |
|---|---|---|
| `BattlePrepareData.CreateArenaBattle/CreateArenaDefense/CreateRadarRaid` | `Assets/Scripts/Procedure/BattlePrepareData.cs:53-101` | 构造竞技场/防守/雷达准备数据（`BattleType=None` + 专用布尔） |
| `ReqArena{ArenaOperation}` | `Assets/Scripts/Net/Proto/PBArena.cs:112-125` | Query/Refresh/Start/Finish/Abandon/DefenseSave/Reports/Bonus/Purchase/RankingReward |
| `P10Ext.Parse2FsBattleData(sceneData, p10DataService, isDuelMode)` | `P10Ext.BattleData.cs:358` | sceneData → `FsBattleStartData`（PVP 分支忽略 `isDuelMode`） |
| `FsBattleStartData.IsDuelMode` | `FsBattleStartData.cs:330-336` | 手动构建（EditorJD/BattleLab）开启对决数值 |
| `FsBattleLogic.WinTeam/OnBattleEnd` | `FsBattleLogic.cs:2538,2350` | 胜负信号 |
| `CodexP10DuelTeamTestRunner` 请求/结果 | `Assets/Editor/CodexP10DuelTeamTestRunner.cs:41-175` | 6v6 批量跑测 + 逐单位统计 |
| `BattleJsonConfig{isDuelMode,playerUnits,waves}` | `Tools/BattleLab/P10Battle.Harness/BattleJsonConfig.cs:47-51,204-263` | 无头 6v6 代理 |
| `LeaderboardPlayer/ReqGetLeaderboard` | `Assets/Scripts/Net/Proto/PBLeaderboard.cs:47-49` | 排名榜（RankType=2 = Arena，`DlgRanking.cs:10`、`ArenaRankingView.cs:5-10`） |
| `P10BattleAuditTrace` | `Assets/Scripts/FrameSyncBattle/Core/Logic/P10/P10BattleAuditTrace.cs:43-57` | Editor 逐事件快照（HP/MP/Armor/buff/skill），正式包不编入 |

---

### 备注（口径风险）

- 本文所有“表值”结论来自 `Assets/GameRes/DataTables/*.bytes`（二进制 DataTable，无行号）；`P10BattleSetting` 已按 Key 字符串检索，`DuelMode*` 确实不存在。
- 若后续给 `P10BattleSetting` 表补 `DuelModeHpScale=5.0`，§2.3 的结论会立即变成 ×5；设计文档与代码注释应以表值为准重写。
