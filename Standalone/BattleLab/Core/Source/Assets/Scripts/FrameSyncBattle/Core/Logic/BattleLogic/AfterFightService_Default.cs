using System.Collections.Generic;
using UnityEngine;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// 默认战斗后服务实现
    /// </summary>
    public class AfterFightService_Default : IAfterFightService
    {
        public AfterFightService_Default(FsBattleLogic battle)
        {
            RefBattle = battle;
        }

        public FsBattleLogic RefBattle { get; private set; }
        public FsBattleDataService DataService => RefBattle.DataService;

        /// <summary>
        /// 经验数据
        /// </summary>
        private BattleExpData ExpData;

        /// <summary>
        /// stage 级回退用的 ExpId（仅用于日志溯源，让"经验=0"能定位到具体是哪张经验表）
        /// </summary>
        private int _stageFallbackExpId = -1;

        /// <summary>
        /// 初始化经验数据
        /// stage 级回退 ExpId 取该 Stage 末波 Fight 代表行的 ExpId
        /// （原 GetExpIdByStage 读的是已废弃的 MapLevel.ExpId，列将删除；
        ///  两个 ExpId 体系不同，见 Docs/leveldesign/MapLevel删列改造清单.md §6.4）
        /// </summary>
        public void InitStartData(FsBattleStartData startData)
        {
            // 竞技场没有关卡Stage与P10BattleExp，不能把Stage=0解析成ExpId=-1后查询经验表。
            if (startData != null && startData.BigMapData != null && (startData.BigMapData.BattleType == MapLevelBattleType.ArenaBattle || startData.BigMapData.BattleType == MapLevelBattleType.RadarRaidBattle))
            {
                _stageFallbackExpId = -1;
                ExpData = null;
                return;
            }
            int expId = ResolveStageFallbackExpId(startData.BigMapData.Stage);
            _stageFallbackExpId = expId;

            // 从FsBattleDataService获取BattleExpData
            ExpData = DataService.GetBattleExpData(expId);
            if (ExpData != null)
            {
            }
            else
            {
                Debug.LogWarning($"[AfterFightService] BattleExpData for ExpId={expId} not found");
            }
        }

        /// <summary>
        /// stage 级经验回退口径：末波（否则倒推到最后一个有代表行的波）Fight 行的 ExpId。
        /// 取不到返回 -1（调用方会走 "not found" 分支，不会崩）。
        /// </summary>
        private static int ResolveStageFallbackExpId(int stage)
        {
            if (StageFightResolver.TryResolveLastFight(stage, out var entry, out var reason) && entry.Fight != null)
                return entry.Fight.ExpId;

            Debug.LogWarning($"[AfterFightService] Stage={stage} 取不到 Fight 代表行（{reason}），stage 级经验回退不可用");
            return -1;
        }

        /// <summary>
        /// 根据怪物波次 index 获取经验值（怪物波次 index = 本局第 N 场怪物战，0 起）
        /// </summary>
        public float GetExpByWaveIndex(int monsterWaveIndex)
        {
            return ExpData?.GetExpByWaveIndex(monsterWaveIndex) ?? 0f;
        }

        /// <summary>
        /// 根据本次战斗的 EventID 解析经验值
        /// 优先从 P10BattleEventFightData.ExpId 获取经验列表，取不到（非 P10 事件战斗）则回退到 stage 级 ExpData
        ///
        /// 【取值口径】经验按「怪物波次 index」取：exp = P10BattleExp[ExpId].GetExpByWaveIndex(MonsterWaveIndex)。
        /// MonsterWaveIndex 是 BattleStart 构建波次时给「Fight 类型事件波」编的序号（0 起，第 1 场怪物战 = Value0），
        /// 见 P10StageWaveBuilder.AssignMonsterWaveIndex；同轮事件产多条怪物波共用该值。
        /// 它**不再**等于 MapLevel.Wellen - 1：关卡行号与"第几场怪物战"在跳行/一行多战时会错位，
        /// 这也是旧实现取到 0 → 不升级 → 不插 ExpUpgrade 波的根因。
        /// 下面把「取的哪张表 / 哪个下标 / 取到多少」都打出来，便于直接对表。
        /// </summary>
        private float GetExpByEvent(FsBattleLogic battle, WaveData_Enemies waveData, int monsterWaveIndex, FsP10BattleEvent_FightData fightData)
        {
            if (fightData != null)
            {
                var expData = battle.DataService.GetBattleExpData(fightData.ExpId);
                if (expData != null)
                {
                    float exp = expData.GetExpByWaveIndex(monsterWaveIndex);
                    if (exp <= 0f)
                    {
                        Debug.LogWarning($"[AfterFightService] 本波经验=0：P10BattleExp[{fightData.ExpId}]({expData.Key}) 的 Value{monsterWaveIndex} 为空/0。" +
                                         $"该行是第 {monsterWaveIndex + 1} 场怪物战（0 起 index={monsterWaveIndex}，MapLevel={waveData._MapLevelId.Value}）；" +
                                         $"请核对该场是否本就该给经验，或经验表下标是否已与关卡的战斗场次错位");
                    }
                    return exp;
                }

                Debug.LogWarning($"[AfterFightService] 经验表缺失：Fight.ExpId={fightData.ExpId} 在 P10BattleExp 中不存在 → 回退 Stage 级经验表(ExpId={_stageFallbackExpId})");
            }
            else
            {
                Debug.LogWarning($"[AfterFightService] Fight 行缺失：EventIndex={waveData.EventIndex.Value} 在 P10BattleEventFight 中不存在 → 回退 Stage 级经验表(ExpId={_stageFallbackExpId})");
            }

            float fallbackExp = GetExpByWaveIndex(monsterWaveIndex);
            Debug.Log($"[AfterFightService] 经验来源 StageFallback, ExpId={_stageFallbackExpId}, monsterWaveIndex={monsterWaveIndex}(Value{monsterWaveIndex}), exp={fallbackExp}");
            return fallbackExp;
        }

        /// <summary>
        /// 战斗胜利后的处理
        /// </summary>
        public void OnAfterFight(FsBattleLogic battle, WaveData_Enemies waveData)
        {
            // PvP单场英雄战斗只需要胜负；不生成关卡经验、AfterBattleDrop或升级波次。
            if (battle != null && battle.StartData != null && battle.StartData.BigMapData != null && (battle.StartData.BigMapData.BattleType == MapLevelBattleType.ArenaBattle || battle.StartData.BigMapData.BattleType == MapLevelBattleType.RadarRaidBattle))
            {
                battle.ReleaseGambleResult();
                return;
            }
            if (waveData == null)
            {
                Debug.LogWarning("[AfterFightService] waveData is null");
                return;
            }

            var processorHelper = battle.ProcessorHelper;
            // 1. 根据怪物波次 index（本局第 N 场怪物战，0 起）获取经验值
            int enermyIndex = waveData.EnermyIndex;
            int monsterWaveIndex = waveData.MonsterWaveIndex;
            if (monsterWaveIndex < 0)
            {
                Debug.LogWarning($"[AfterFightService] 怪物波次 index 未被赋值（-1）：该怪物波未经 BattleStart 编号 " +
                                 $"(MapLevel={waveData._MapLevelId.Value}, WaveIndex(表行号-1)={waveData.WaveIndex}, EventIndex={waveData.EventIndex.Value})。" +
                                 $"按 index<0 → 经验=0 处理（不入账、不检查升级）；请检查该怪物波的来源路径是否漏了 MonsterWaveIndex 赋值");
            }

            var fightData = battle.DataService.GetBattleEventFightData(waveData.EventIndex);
            float exp = GetExpByEvent(battle, waveData, monsterWaveIndex, fightData);
            var mode = battle.StartData?.BigMapData?.BattleType;
            if (fightData != null && (mode == MapLevelBattleType.NormalBattle || mode == MapLevelBattleType.WorldMapBattle))
            {
                var settings = battle.P10DataService.GetBattleSetting();
                switch ((P10BattleEventFightType)fightData.EventFightType)
                {
                    case P10BattleEventFightType.Elite:
                        exp *= Mathf.Max(0f, settings.EliteFightExpMultiplier);
                        break;
                    case P10BattleEventFightType.Boss:
                        exp *= Mathf.Max(0f, settings.BossFightExpMultiplier);
                        break;
                }
            }


            int levelUpCount = 0;
            // 2. 调用battle.GainExp获取升级次数
            if (exp > 0)
            {
                levelUpCount = battle.GainExp((int)exp);

            }
            else
            {
                // 经验<=0 时连 GainExp 都不会调用，levelUpCount 恒为 0 —— 这是"战后不升级"的第一道门禁。
                // 单位化后为 0 的情况（0<exp<1）也在这里提示，避免被静默截断。
                Debug.LogWarning($"[AfterFightService] 本波经验 exp={exp} (截断后={(int)exp}) → 不入账、不检查升级，因此不会插 ExpUpgrade 波。" +
                                 $"monsterWaveIndex={monsterWaveIndex}, ExpId 见上一行日志");
            }

            // 3. 插入 AfterBattleDrop 波次（在升级波次之前）
            InsertAfterBattleDropWave(battle, waveData , enermyIndex , exp , levelUpCount);

            // 4. 插入升级波次（保留最后一个 P10BattleEvent 波次的跳过判断）
            bool isLastP10BattleEvent = processorHelper.IsLastP10BattleEvent(waveData);

            // 门禁总览：一行看清"升级波到底被哪一道门拦住了"
            var gateSetting = battle.P10DataService.GetBattleSetting();
            var gateBattleType = P10Ext.GetBattleType(battle);

            if ( ! isLastP10BattleEvent)
            {
                InsertUpgradeWaves(battle, waveData, levelUpCount , enermyIndex , monsterWaveIndex);
            }
            else
            {
                Debug.LogWarning($"[AfterFightService] InsertUpgradeWaves SKIPPED (last P10BattleEvent wave), monsterWaveIndex={monsterWaveIndex}");
            }

            processorHelper.ApplyAddWave();

            // 5. 释放战前赌博结果
            battle.ReleaseGambleResult();

            // 6. 【事件结算】Fight 结算摘要（胜负/掉落/经验/升级）
            //    必须放在以上全部结算之后：经验已 GainExp 入账、升级次数已算、掉落已入 cache、升级/掉落波已排队，
            //    这样行里的数值才是"已结算结果"，而不是预测值。
            //    仅对 P10 Fight 事件波（有 DRP10BattleEventFight 行）输出一行；普通敌波不属于 P10 事件，不输出。
            ReportFightSettle(battle, waveData, fightData, exp, levelUpCount);
        }

        /// <summary>
        /// 【事件结算】Fight（机制=Battle）一行摘要：胜负 + 实际掉落/隐藏掉落 + 经验/升级 + 怪物组/Boss。
        ///
        /// 取值口径（全部取"已结算结果"，不预测）：
        /// - 胜负：调用方是 <see cref="FsBattleWave_FinishWave_PlayerWin_State"/>（玩家胜波），仍以 <c>battle.WinTeam</c> 兜底；
        /// - 掉落/隐藏掉落：<c>battle.GetDropItems()</c> / <c>GetHiddenItems()</c>（本场已累积入 cache 的物品；
        ///   GetRewards/GetBossRewards 的展开由随后的 AfterBattleDrop 波负责，故原始配置串进"详情"）；
        /// - 经验：本场按表取到的 exp（&gt;0 时以 <c>(int)exp</c> 入账，见 GainExp 调用）；
        /// - 升级：<c>GainExp</c> 返回的升级次数 + 结算后的当前等级/经验；
        /// - 怪物组/Boss：DRP10BattleEventFight.MonsterGroupId / EventFightType。
        /// </summary>
        private void ReportFightSettle(FsBattleLogic battle, WaveData_Enemies waveData, FsP10BattleEvent_FightData fightData, float exp, int levelUpCount)
        {
            if (battle == null || waveData == null || fightData == null)
                return;

            // 胜负：本路径由"玩家胜"波次调用；若 WinTeam 已被判定为敌方则如实写敌方（防御性）
            string winText = battle.WinTeam == FsBattleLogic.EnemyTeam ? "敌人胜" : "玩家胜";

            // 掉落/隐藏掉落：只报 cache 里已存在的物品，拿不到就写 "-"
            var drops = ToItemList(battle.GetDropItems());
            var hidden = ToItemList(battle.GetHiddenItems());
            string dropText = drops.Count > 0
                ? P10EventSettleLog.DescribeItems("掉落", drops)
                : "掉落:-";
            string hiddenText = hidden.Count > 0
                ? P10EventSettleLog.DescribeItems("隐藏", hidden)
                : null;

            // exp 已应用战斗类型倍率。使用与 GainExp 相同的函数计算经验获取效率生效后的入账值。
            int grantedExp = exp > 0f
                ? P10Ext.ComputeExpGain((int)exp, battle.GlobalDynamicService.GetExpGainPct())
                : 0;
            string expText = $"经验:+{P10EventSettleLog.Int(grantedExp)}";
            string levelText = $"升级:+{P10EventSettleLog.Int(levelUpCount)}(等级={P10EventSettleLog.Int(battle.GlobalDynamicService.GetLevel())},经验={P10EventSettleLog.Int(battle.GlobalDynamicService.GetExp())})";

            bool isBoss = fightData.EventFightType == (int)P10BattleEventFightType.Boss;
            string detail = P10EventSettleLog.Truncate(P10EventSettleLog.Text(
                $"Rewards={OrDash(fightData.Rewards)}|BossRewards={OrDash(fightData.BossRewards)}|ExpId={P10EventSettleLog.Int(fightData.ExpId)}"),
                P10EventSettleLog.MaxEffectLength);

            P10EventSettleLog.ReportForWave(battle, waveData,
                P10EventSettleLog.MechanismOf(waveData, "Battle"),
                waveData.EventIndex.Value,
                fightData.Key,
                1, 1,
                "fight",
                P10EventSettleLog.Join(winText, dropText, hiddenText, expText, levelText),
                $"怪物组Id={P10EventSettleLog.Int(fightData.MonsterGroupId)}/Boss={(isBoss ? "是" : "否")}",
                detail);
        }

        /// <summary>物品配置 → 列表（null 安全）。</summary>
        private static List<FsBattleItem> ToItemList(FsBattleItemConfig config)
        {
            var list = new List<FsBattleItem>();
            var items = config != null ? config.items : null;
            if (items == null)
                return list;

            foreach (var kv in items)
                list.Add(kv.Value);

            return list;
        }

        /// <summary>空串 → "-"（保持日志字段可解析）。</summary>
        private static string OrDash(string text)
        {
            return string.IsNullOrEmpty(text) ? "-" : text;
        }

        /// <summary>
        /// 插入战后掉落波次（AfterBattleDrop）
        /// </summary>
        private void InsertAfterBattleDropWave(FsBattleLogic battle, WaveData_Enemies waveData , int enermyIndex , float exp , int levelUpCount )
        {
            var processorHelper = battle.ProcessorHelper;
            if (processorHelper == null)
                return;

            var afterBattleDropWave = WaveData_AfterBattleDrop.CreateByParent(
                parentWave: waveData,
                battleType: waveData.BattleType,
                innerIndex: enermyIndex,
                exp: exp,
                levelUpCount: levelUpCount
            );
            processorHelper.AddWave(afterBattleDropWave);
        }

        /// <summary>
        /// 插入升级波次（DefaultUpgrade + ExpUpgrade）
        /// </summary>
        private void InsertUpgradeWaves(FsBattleLogic battle, WaveData_Enemies waveData, int levelUpCount , int enermyIndex , int monsterWaveIndex)
        {
            // 1. 插入DefaultUpgrade波次
            InsertDefaultUpgradeWaves(battle, waveData , enermyIndex);

            // 2. 根据升级次数插入ExpUpgrade波次
            battle.QueueExpUpgradeWaves(waveData, levelUpCount, enermyIndex * 100);
        }

        /// <summary>
        /// 根据P10BattleSetting.DefaultUpgradeCount插入DefaultUpgrade波次
        /// </summary>
        private void InsertDefaultUpgradeWaves(FsBattleLogic battle, WaveData_Enemies waveData , int enermyIndex )
        {
            var setting = battle.P10DataService.GetBattleSetting();

            // Default 升级模式：None 不插入 Default 升级波次
            // 按战斗类型分流：ChallengeBattle 读 ChallengeDefaultUpgradeMode（默认 None = 不插入）
            var battleType = P10Ext.GetBattleType(battle);
            if (!setting.IsDefaultUpgradeEnabledFor(battleType))
            {
                Debug.LogWarning($"[AfterFight] 不插 DefaultUpgrade 波：BattleType={battleType} 对应的 Default 升级模式=None " +
                                 $"(Main={setting.DefaultUpgradeMode}, Challenge={setting.ChallengeDefaultUpgradeMode})");
                return;
            }

            int upgradeCount = setting.DefaultUpgradeCount;

            if (upgradeCount <= 0)
            {
                Debug.LogWarning($"[AfterFight] 不插 DefaultUpgrade 波：P10BattleSetting.DefaultUpgradeCount={upgradeCount}（<=0）");
                return;
            }

            var processorHelper = battle.ProcessorHelper;
            if (processorHelper == null)
            {
                Debug.LogWarning("[AfterFight] 不插 DefaultUpgrade 波：ProcessorHelper 为 null");
                return;
            }

            for (int i = 0; i < upgradeCount; i++)
            {
                var upgradeWave = P10Ext.CreateDefaultUpgradeWave(waveData, enermyIndex * 100 + i);
                processorHelper.AddWave(upgradeWave);
            }
        }

    }
}
