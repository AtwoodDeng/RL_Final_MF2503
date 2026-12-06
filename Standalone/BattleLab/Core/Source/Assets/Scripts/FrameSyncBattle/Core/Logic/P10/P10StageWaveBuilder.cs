using System;
using System.Collections.Generic;
using Game.Hotfix;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// Stage → wave list 构建选项。
    /// Editor 与运行时共用；本类型不引用任何 Unity 编辑器 API。
    /// </summary>
    public class P10StageWaveBuildOptions
    {
        // 【已删除】IncludeEnemyWave：它读 MapLevel.MonsterGroupId（废弃列，将删除），
        // 且与运行期 [FIGHT] 出怪是两套不叠加的旧路径。出怪唯一来源 = P10BattleEventFight。

        /// <summary>
        /// 非空时只跑这些 EventGroupId（覆盖 MapLevel.EventGroupId），用于定点复现某个事件组。
        /// </summary>
        public List<int> EventGroupOverride;

        /// <summary>
        /// 随机种子提供者：(mapLevelID, levelIndex) => seed。
        /// 默认沿用正式流程公式（见 <see cref="ComputeRandSeed"/>），保证同一 Stage 构建口径一致；
        /// 注入固定种子可用于确定性比对。
        /// </summary>
        public Func<MapLevelID, int, int> RandSeedProvider;

        /// <summary>为 true 时逐条打印生成波次的结构化日志（供 Editor 预览）。</summary>
        public bool LogWavePreview = false;
    }

    /// <summary>
    /// Stage / MapLevel → wave list 的构建入口。
    /// 正式流程（<see cref="P10Ext.Parse2FsBattleData"/>）与 EditorJD 都走这里，避免规则分叉。
    ///
    /// 硬约束（来源：Docs/leveldesign/关卡结构说明.md）：
    /// 1. 波次顺序 = MapLevel 表行序（GetMapLevelWellenList 返回序），**不排序**；
    /// 2. waveIndex = Wellen - 1，每个 MapLevel 重算一次，同关所有事件组共用，不跨关累积；
    /// 3. EventGroupId 为 '|' 分隔多值，一行可产多条事件波；
    /// 4. null 事件波不得进入 WaveDataList（CreateP10EventWaves 会因配置错误产出 null）。
    /// </summary>
    public static class P10StageWaveBuilder
    {
        /// <summary>与正式流程同值（P10Ext.cs 的硬编码占位）。</summary>
        public const int DefaultHealingRes = 1000;

        private const string LogTag = "[P10StageWaveBuilder]";

        #region Gate 1：Stage 元信息反查

        /// <summary>
        /// Stage → MapLevel 行序 / BigMap / 场景名。
        /// GetBigMapLevelByStage 与 GetSceneName 在 Stage 不存在时会 throw，这里统一 try/catch → 返回 false，
        /// 不让 Editor 面板或调用方崩溃。
        /// </summary>
        public static bool TryResolveStage(int stageId, out List<DRMapLevel> waveLevels,
                                           out DRBigMapLevel bigMap, out string sceneName)
        {
            waveLevels = null;
            bigMap = null;
            sceneName = null;

            try
            {
                waveLevels = Cfg.Ins.Battle.GetMapLevelWellenList(stageId);
                if (waveLevels == null || waveLevels.Count == 0)
                {
                    Debug.LogError($"{LogTag} Stage={stageId} 在 MapLevel 表中没有任何关卡行");
                    waveLevels = null;
                    return false;
                }

                bigMap = Cfg.Ins.Battle.GetBigMapLevelByStage(stageId);
                // 场景名口径 = 同 Stage 第一行（与正式流程一致）
                sceneName = Cfg.Ins.Battle.GetSceneName(new BattleStageID(stageId));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"{LogTag} Stage={stageId} 解析失败：{e.Message}");
                waveLevels = null;
                bigMap = null;
                sceneName = null;
                return false;
            }
        }

        #endregion

        #region 主入口：Stage ID → 完整 wave list

        /// <summary>
        /// Stage ID → 完整 wave list。失败（Stage 无关卡 / 无 BigMap）返回 null 并已 LogError，
        /// 调用方自行决定后续（不触碰战斗生命周期）。
        /// </summary>
        public static FsBattleStartData BuildFromStage(int stageId, P10DataService p10DataService,
                                                      P10StageWaveBuildOptions options = null)
        {
            if (!TryResolveStage(stageId, out var levels, out var bigMap, out var sceneName))
                return null;

            if ((MapLevelBattleType)bigMap.BattleType == MapLevelBattleType.RetiredCrisisBattle)
            {
                Debug.LogWarning($"{LogTag} Stage={stageId} 属于已停用的旧危机挑战");
                return null;
            }
            var data = NewStartData((int)bigMap.Id, stageId, sceneName);

            for (int index = 0; index < levels.Count; index++)
                AppendMapLevelWaves(data, new MapLevelID(levels[index].Id), p10DataService, index, options);

            // 波次列表构建完成后一次性分配「怪物波次 index」（Fight 类型事件波的序号，0 起）。
            // 这是经验表 P10BattleExp.ValueN 的取值下标，必须在 BattleStart 阶段定格：
            // 之后运行期插入的升级/掉落波不具备 Fight 机制，不会影响该编号。
            AssignMonsterWaveIndex(data);

            return data;
        }

        /// <summary>
        /// 爬塔：复用 MapLevel → P10BattleEventFight → LevelMonster 的配置链，
        /// 但只组装真正的 Enemies 波次，不插 RollNext/WaitNext/品质仪式/成长/奇遇。
        /// 同一个 Stage 允许多场 Fight（按 MapLevel 原行序），但非 Fight 事件会被跳过。
        /// </summary>
        public static FsBattleStartData BuildTowerFromStage(int stageId, P10DataService p10DataService, MapLevelBattleType directMode = MapLevelBattleType.TowerBattle)
        {
            if (directMode == MapLevelBattleType.RetiredCrisisBattle)
            {
                Debug.LogWarning($"{LogTag} 已停用旧危机挑战，禁止构建 Stage={stageId}");
                return null;
            }
            if (!TryResolveStage(stageId, out var levels, out var bigMap, out var sceneName)) return null;
            if (p10DataService?.DataService == null)
            {
                Debug.LogError($"{LogTag} 爬塔构建失败：P10DataService 未初始化，Stage={stageId}");
                return null;
            }

            var data = NewStartData((int)bigMap.Id, stageId, sceneName);
            data.BigMapData.BattleType = directMode;
            int fightWaveIndex = 0;

            for (int levelIndex = 0; levelIndex < levels.Count; levelIndex++)
            {
                var row = levels[levelIndex];
                var mapLevelId = new MapLevelID(row.Id);
                var groupIds = Cfg.Ins.Battle.GetEventGroupId(mapLevelId);
                if (groupIds == null) continue;

                foreach (int groupId in groupIds)
                {
                    int seed = ComputeRandSeed(mapLevelId, levelIndex);
                    var eventWave = P10Ext.GetP10BattleEventWave(p10DataService, mapLevelId, row.Wellen - 1, groupId, seed);
                    if (eventWave == null || eventWave.MechanismType != P10BattleEventMechanismType.Battle) continue;

                    var fight = p10DataService.DataService.GetBattleEventFightData(eventWave.EventIndex);
                    if (fight == null || fight.MonsterGroupId <= 0)
                    {
                        Debug.LogError($"{LogTag} 爬塔 Fight 缺配置：Stage={stageId}, Event={eventWave.EventIndex.Value}");
                        return null;
                    }
                    var monsterList = Cfg.Ins.Battle.GetLevelMonsters(fight.MonsterGroupId);
                    if (monsterList == null || monsterList.Count == 0)
                    {
                        Debug.LogError($"{LogTag} 爬塔没有怪物：Stage={stageId}, MonsterGroup={fight.MonsterGroupId}");
                        return null;
                    }

                    // 只透传 Fight 行的生命/进攻系数；等级维持本路径既有行为（默认 Lv1，不在此处改动）
                    var enemies = P10Ext.CreateUnitFormMonsterList(monsterList, lifeCoef: fight.LifeCoef, attackCoef: fight.AttackCoef);
                    foreach (var enemy in enemies) enemy.ResearchBoss = fight.EventFightType == (int)P10BattleEventFightType.Boss;
                    var enemyWave = WaveData_Enemies.CreateByParent(eventWave, enemies, directMode, fight.MonsterGroupId);
                    enemyWave.MonsterWaveIndex = fightWaveIndex++;
                    data.AddWave(enemyWave);
                }
            }
            if (fightWaveIndex == 0)
            {
                Debug.LogError($"{LogTag} 爬塔 Stage={stageId} 未解析到任何 Fight 事件，禁止进入空战斗");
                return null;
            }
            Debug.Log($"{LogTag} 爬塔 Stage={stageId} 构建完成，直接怪物战波次数={fightWaveIndex}，不插入局内选择事件");
            return data;
        }

        /// <summary>
        /// 为 wave list 中所有「Fight 机制（MechanismType == Battle）的事件波」按出现顺序分配怪物波次 index（0 起）。
        ///
        /// 口径（与 P10BattleExp 表头「第1波…第31波」+ 设计口径一致）：
        /// - 只数 Fight 事件波，非战斗事件（Loot/Stat/Adventure/Scout…）不占号；
        /// - 从 0 开始，第 1 场怪物战 = index 0（对应 Value0）；
        /// - 一轮事件产多条怪物波（多 MonsterGroupId / Scout 风险插战）共用同一个 index；
        /// - 只在 BattleStart 调用一次，运行期不再动态计数（避免插波导致序号漂移）。
        ///
        /// 幂等：重复调用只会按当前 wave list 重算同一批编号。
        /// </summary>
        /// <param name="logDetail">true = 打印逐场明细（BuildFromStage 用）；false = 只打一行汇总（Parse2FsBattleData 的幂等兜底用，避免刷两条明细）。</param>
        public static void AssignMonsterWaveIndex(FsBattleStartData data, bool logDetail = true)
        {
            if (data?.WaveDataList == null)
                return;

            int monsterWaveIndex = 0;
            var log = new System.Text.StringBuilder();

            foreach (var wave in data.WaveDataList)
            {
                if (wave is not WaveData_P10BattleEvent p10Wave)
                    continue;
                if (p10Wave.MechanismType != P10BattleEventMechanismType.Battle)
                    continue;

                p10Wave.MonsterWaveIndex = monsterWaveIndex;

                if (logDetail)
                {
                    if (log.Length > 0)
                        log.Append(" | ");
                    log.Append($"[{monsterWaveIndex}]MapLevel={p10Wave.MapLevelId.Value} Wellen={p10Wave.WaveIndex + 1} EventId={p10Wave.EventIndex.Value}");
                }

                monsterWaveIndex++;
            }

            Debug.Log($"{LogTag} 怪物波次 index 分配完成：共 {monsterWaveIndex} 场怪物战（0 起，经验表 P10BattleExp.ValueN 即按此取值）" +
                      (log.Length > 0 ? $"\n{LogTag} {log}" : (monsterWaveIndex > 0 ? "" : "（本局无 Fight 事件波）")));
        }

        /// <summary>
        /// 与正式流程同序的初始化：Init() → SceneName → HealingRes → SetupBigMap。
        /// </summary>
        private static FsBattleStartData NewStartData(int bigMapId, int stageId, string sceneName)
        {
            var data = new FsBattleStartData();
            data.Init();                                        // BattleEventUtility.OnWaveClear()
            data.SceneName = sceneName;
            data.HealingRes = DefaultHealingRes;
            data.SetupBigMap(bigMapId, stageId);                // stageId 一并写入（原正式流程此处丢参）
            return data;
        }

        #endregion

        #region Gate 2：单关 → 波次

        /// <summary>
        /// 单个 MapLevel → 波次（可选的敌方波 + 每个 EventGroupId 一条事件波链）。
        /// waveIndex 在方法内部按 Wellen - 1 计算，同关共用。
        /// </summary>
        public static void AppendMapLevelWaves(FsBattleStartData data, MapLevelID mapLevelID,
                                               P10DataService p10DataService, int levelIndex,
                                               P10StageWaveBuildOptions options = null)
        {
            if (data == null)
                return;

            options ??= new P10StageWaveBuildOptions();

            var levelData = Cfg.Ins.Battle.GetMapLevel(mapLevelID);
            if (levelData == null)
            {
                Debug.LogError($"{LogTag} MapLevelID={mapLevelID.Value} 不在 MapLevel 表中，已跳过该关");
                return;
            }

            var waveIndex = levelData.Wellen - 1;
            var randSeed = ResolveRandSeed(mapLevelID, levelIndex, options);

            // 【已移除】IncludeEnemyWave / CreateUnitFormMapLevel 的旧 [EMY] 直拼路径：
            // 它读的是已废弃的 MapLevel.MonsterGroupId（列将删除），且与运行期 [FIGHT] 出怪不叠加。
            // 出怪唯一来源 = P10BattleEventFight（见 Docs/leveldesign/MapLevel删列改造清单.md §3.1）。

            var eventGroupIds = (options.EventGroupOverride != null && options.EventGroupOverride.Count > 0)
                ? options.EventGroupOverride
                : Cfg.Ins.Battle.GetEventGroupId(mapLevelID);

            // EventGroupId 为空的行不产生任何波次
            if (eventGroupIds == null || eventGroupIds.Count == 0)
                return;

            // 同一 MapLevel 行可配多个事件组（'|' 分隔）。若沿用同一个 randSeed，
            // 相同事件组的两次抽取会命中完全相同的子项（SelectP10BattleEventSubItem
            // 以 randSeed 作种子）→ 给每个组叠加一个稳定偏移，保证两次事件不同。
            for (int groupIndex = 0; groupIndex < eventGroupIds.Count; groupIndex++)
            {
                AppendP10EventWave(data, p10DataService, mapLevelID, waveIndex,
                    eventGroupIds[groupIndex], randSeed + groupIndex * 7919, options);
            }
        }

        /// <summary>
        /// 正式流程随机种子公式（与 P10Ext.Parse2FsBattleData 逐字一致）：
        /// (Now.Millisecond + Now.Second * 432 + mapLevelID * 1478 + index * 898) % 10000
        /// </summary>
        public static int ComputeRandSeed(MapLevelID mapLevelID, int levelIndex)
        {
            // 原实现分两次读 DateTime.Now（跨秒时会自相矛盾），这里取一次快照，公式不变
            return P10WaveSeedProvider.Resolve(P10WaveSeedKind.StageWave, mapLevelID, levelIndex, levelIndex,
                () =>
                {
                    var now = DateTime.Now;
                    return (int)((now.Millisecond + now.Second * 432L + mapLevelID.Value * 1478L + levelIndex * 898L) % 10000L);
                });
        }

        private static int ResolveRandSeed(MapLevelID mapLevelID, int levelIndex, P10StageWaveBuildOptions options)
        {
            if (options?.RandSeedProvider != null)
                return options.RandSeedProvider(mapLevelID, levelIndex);
            return ComputeRandSeed(mapLevelID, levelIndex);
        }

        #endregion

        #region Gate 3：WaitNext → DisplayRarity → P10Event 三段插入链

        /// <summary>
        /// 已有 p10Wave（Editor 手填事件 / 运行中动态插波）：按 waveIndex 组装并写入 data。
        /// 返回 false = 参数无效 / 事件波为 null（未写入任何波次）。
        /// </summary>
        public static bool AppendP10EventWave(FsBattleStartData data, P10DataService p10DataService,
                                             WaveData_P10BattleEvent p10Wave, int waveIndex)
        {
            if (p10Wave == null)
            {
                Debug.LogError($"{LogTag} AppendP10EventWave 收到 null 事件波，已跳过");
                return false;
            }

            return AppendSequence(data, BuildP10EventWaveSequence(p10DataService, p10Wave.MapLevelId, waveIndex, p10Wave), null);
        }

        /// <summary>
        /// 需要现抽 p10Wave（EventGroupId 两阶段随机）：组装并写入 data。
        /// 返回 false = P10DataService 未初始化或事件组抽不出有效事件（未写入任何波次）。
        /// </summary>
        public static bool AppendP10EventWave(FsBattleStartData data, P10DataService p10DataService,
                                             MapLevelID mapLevelID, int waveIndex,
                                             int eventGroupId, int randSeed)
        {
            return AppendP10EventWave(data, p10DataService, mapLevelID, waveIndex, eventGroupId, randSeed, null);
        }

        /// <summary>同上，额外接受 options（用于预览日志）。</summary>
        public static bool AppendP10EventWave(FsBattleStartData data, P10DataService p10DataService,
                                             MapLevelID mapLevelID, int waveIndex,
                                             int eventGroupId, int randSeed,
                                             P10StageWaveBuildOptions options)
        {
            if (p10DataService == null || p10DataService.DataService == null)
            {
                Debug.LogError($"{LogTag} P10DataService 未初始化，无法生成 EventGroup={eventGroupId} 的事件波");
                return false;
            }

            var p10Wave = P10Ext.GetP10BattleEventWave(p10DataService, mapLevelID, waveIndex, eventGroupId, randSeed);
            if (p10Wave == null)
            {
                // GetP10BattleEventWave 内部已 LogError；此处不再重复，也不允许 null 进入 WaveDataList
                return false;
            }

            return AppendSequence(data, BuildP10EventWaveSequence(p10DataService, mapLevelID, waveIndex, p10Wave), options);
        }

        /// <summary>
        /// 三段插入链的组装（只产波次序列，不写 data）。
        /// 供"构建 wave list"与"运行中动态插波"共用同一结构。
        /// </summary>
        public static List<IWaveData> BuildP10EventWaveSequence(P10DataService p10DataService,
                                                               MapLevelID mapLevelID, int waveIndex,
                                                               WaveData_P10BattleEvent p10Wave)
        {
            var drEventData = (p10DataService?.DataService != null && p10Wave != null)
                ? p10DataService.DataService.GetP10BattleEventData(p10Wave.MechanismType, p10Wave.EventIndex)
                : null;

            return BuildP10EventWaveSequence(mapLevelID, waveIndex, p10Wave, drEventData,
                p10DataService?.GetBattleSetting());
        }

        /// <summary>
        /// 三段插入链的组装（调用方已持有事件数据时用这个，避免二次查表）。
        /// </summary>
        public static List<IWaveData> BuildP10EventWaveSequence(MapLevelID mapLevelID, int waveIndex,
                                                               WaveData_P10BattleEvent p10Wave,
                                                               FsP10BattleEventData drEventData,
                                                               P10BattleSetting battleSetting = null)
        {
            var waves = new List<IWaveData>();
            if (p10Wave == null)
            {
                Debug.LogError($"{LogTag} 事件波为 null，未生成任何波次（请检查 EventGroup 配置）");
                return waves;
            }

            // ① 每个 P10Event 前：等玩家点"继续"
            waves.Add(WaveData_P10Battle_WaitNext.Create(mapLevelID, waveIndex, p10Wave));

            // ② 事件组「显示稀有度升级按钮」：0=强制关 / 1=自动(R3~R6) / 2=强制开；
            //    显示事件自身稀有度，不再抽 4/5/6，也不再写 HasLockedRarity。
            if (WaveData_DisplayRarity.ResolveInsert(p10Wave.DisplayRarityMode, drEventData))
            {
                waves.Add(WaveData_DisplayRarity.Create(mapLevelID, waveIndex, p10Wave, drEventData.Rarity));
            }

            // ③ 事件本体
            waves.Add(p10Wave);

            return waves;
        }

        private static bool AppendSequence(FsBattleStartData data, List<IWaveData> waves, P10StageWaveBuildOptions options)
        {
            if (data == null || waves == null)
                return false;

            foreach (var wave in waves)
                AddWave(data, wave, options);

            return true;
        }

        private static void AddWave(FsBattleStartData data, IWaveData wave, P10StageWaveBuildOptions options)
        {
            if (wave == null)
                return;     // null 波次条目不允许进入 WaveDataList

            data.AddWave(wave);

            if (options != null && options.LogWavePreview)
                Debug.Log($"{LogTag} #{data.WaveDataList.Count - 1,4} | {DescribeWave(wave)}");
        }

        #endregion

        #region 预览

        /// <summary>
        /// 单条波次的结构化描述（Editor 预览用）：
        /// Type / MapLevelId / WaveIndex / RandSeed / Mechanism / EventId / BattleType。
        /// </summary>
        public static string DescribeWave(IWaveData wave)
        {
            if (wave == null)
                return "<null>";

            var text = $"Type={wave.WaveType} MapLevelId={wave.MapLevelId.Value} " +
                       $"WaveIndex={wave.WaveIndex} RandSeed={wave.RandSeed}";

            switch (wave)
            {
                case WaveData_P10BattleEvent p10Event:
                    text += $" Mechanism={p10Event.MechanismType} EventId={p10Event.EventIndex.Value}" +
                            $" EventLayer={p10Event.EventLayerId} EventScope={p10Event.EventScope} MonsterWaveIndex={p10Event.MonsterWaveIndex}";
                    break;
                case WaveData_DisplayRarity dr:
                    text += $" Mechanism={dr.MechanismType} EventId={dr.EventIndex.Value} Rarity={dr.Rarity}" +
                            $" EventGroupId={dr.EventGroupId} DisplayRarityMode={(dr.P10EventData?.DisplayRarityMode ?? 0)}";
                    break;
                case WaveData_Enemies enemies:
                    text += $" BattleType={enemies.BattleType} Enemies={enemies.Enemies?.Count ?? 0}";
                    break;
            }

            if (wave.MapLevelId.Value > 0)
            {
                var level = Cfg.Ins.Battle.GetMapLevel(wave.MapLevelId.Value);
                if (level != null)
                    text += $" TableBattleType={level.BattleType} Wellen={level.Wellen}";
            }

            return text;
        }

        #endregion
    }
}
