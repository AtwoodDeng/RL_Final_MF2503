using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using System.Text.RegularExpressions;
using System;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10Ext 分块（partial）：战斗场景初始数据转换：局内外属性换算、英雄/怪物队伍构建、波次生成、奖励串解析、BattleSceneData 转 FsBattleStartData。
    /// 由 P10Ext.cs 按功能区拆分而来（原行 123 - 458），代码内容未做改动。
    /// </summary>
    public static partial class P10Ext
    {
        #region 战斗场景初始数据转换

        /// <summary>
        /// [Player] 从真实 HeroInfo 构造 FsUnitPropertyData，通过 CalculateTotalAttr 计算全部属性（含装备）。
        /// </summary>
        /// <param name="equipmentOverride">
        /// 非 null 时忽略 <see cref="HeroInfo.EquipEntityId"/>、直接按传入装备实例计算装备加成
        /// （编辑器跑测按装备配置Id 注入用；正常战斗传 null 走玩家库存）。
        /// </param>
        public static FsUnitPropertyData ParsePlayerProperty(HeroInfo hero, IReadOnlyList<EquipmentInfo> equipmentOverride = null,
            ResearchGrowthSnapshot researchOverride = null)
        {
#if UNITY_EDITOR
            const bool auditEquipment = true;
#else
            const bool auditEquipment = false;
#endif
            float GetAttr(int attr) => Uinfo.Ins.Hero.CalculateTotalAttr(hero, attr, true, auditEquipment, equipmentOverride, researchOverride);

            // 局外 → 局内：统一走 ToBattleValue（唯一换算入口），不再逐个手写 ToP1000Int
            int GetBattle(long attr) => ToBattleValue(attr, GetAttr((int)attr));

            var pd = new FsUnitPropertyData();
            pd.Level = hero.Lv;
            pd.HpMax = GetBattle(DataCfgHeroProperty.Hp);
            pd.MpMax = ResolveMpMax(GetAttr(DataCfgHeroProperty.Anger));
            pd.Attack = GetBattle(DataCfgHeroProperty.Atk);
            pd.MagicAttack = GetBattle(DataCfgHeroProperty.MoFaAtk);
            pd.Defend = GetBattle(DataCfgHeroProperty.Def);
            pd.MagicDefend = GetBattle(DataCfgHeroProperty.MoFaDef);

            pd.PhysicsDmgPct = GetBattle(DataCfgHeroProperty.AtkAddHurt);
            pd.PhysicsDefPct = GetBattle(DataCfgHeroProperty.AtkMinusHurt);
            pd.MagicDmgPct = GetBattle(DataCfgHeroProperty.MoFaAddHurt);
            pd.MagicDefPct = GetBattle(DataCfgHeroProperty.MoFaMinusHurt);
            pd.AllDmgPct = GetBattle(DataCfgHeroProperty.AllAddHurt);
            pd.AllDefPct = GetBattle(DataCfgHeroProperty.AllMinusHurt);
            pd.CauseHealPct = GetBattle(DataCfgHeroProperty.CauseHealPct);
            pd.GetHealPct = GetBattle(DataCfgHeroProperty.GetHealPct);

            //攻击间隔/距离 只有标准攻击手段才有
            pd.AttackInterval = GetBattle(DataCfgHeroProperty.AttackInterval);
            pd.HurtInterval = 1.0f;
            pd.AttackRange = 0;
            pd.MoveSpeed = 5;//移动速度没定义

            pd.CriticalPct = GetBattle(DataCfgHeroProperty.Crit);
            pd.AttackSpeed = GetBattle(DataCfgHeroProperty.AtkSpeed);
            pd.CriticalBonus = GetBattle(DataCfgHeroProperty.CritHurt);
            pd.CriticalPctDef = GetBattle(DataCfgHeroProperty.DefCrit);
            pd.Accurate = GetBattle(DataCfgHeroProperty.Hit);
            pd.Dodge = GetBattle(DataCfgHeroProperty.Dodge);
            pd.EffectAccuratePct = GetBattle(DataCfgHeroProperty.EffectAccuratePct);
            pd.EffectDefPct = GetBattle(DataCfgHeroProperty.EffectDefPct);
            // 充能效率(27)：消费端 FsMpUseInfo 用千分制 (1000 + rate) * 0.001f，换算倍率见 GetBattleScale
            pd.MpRecoverRate = GetBattle(DataCfgHeroProperty.MpRecoverRate);

            pd.Star = hero.StarLv;

            //TODO hero中还有各种增伤 减伤 要重新梳理
            return pd;
        }

        /// <summary>
        /// [Monster] 从 Hero 数据表直接构造 FsUnitPropertyData（不含装备、无 HeroInfo 依赖）。
        /// 内部构造最小 HeroInfo 仅为复用 CalculateTotalAttr 计算引擎。
        /// </summary>
        public static FsUnitPropertyData ParseMonsterProperty(int monsterId, int level, int starLv)
        {
            // 最小 HeroInfo 仅作为数据适配器，EquipEntityId 为空 → 装备计算自动跳过
            var hero = new HeroInfo
            {
                HeroId = monsterId,
                Lv = level,
                StarLv = starLv
            };

            float GetAttr(int attr) => Uinfo.Ins.Hero.CalculateTotalAttr(hero, attr, useHeroGrowthFormula: false);

            // 局外 → 局内：统一走 ToBattleValue（唯一换算入口），不再逐个手写 ToP1000Int
            int GetBattle(long attr) => ToBattleValue(attr, GetAttr((int)attr));

            var pd = new FsUnitPropertyData();
            pd.Level = level;
            pd.HpMax = GetBattle(DataCfgHeroProperty.Hp);
            pd.MpMax = ResolveMpMax(GetAttr(DataCfgHeroProperty.Anger));
            pd.Attack = GetBattle(DataCfgHeroProperty.Atk);
            pd.MagicAttack = GetBattle(DataCfgHeroProperty.MoFaAtk);
            pd.Defend = GetBattle(DataCfgHeroProperty.Def);
            pd.MagicDefend = GetBattle(DataCfgHeroProperty.MoFaDef);

            pd.PhysicsDmgPct = GetBattle(DataCfgHeroProperty.AtkAddHurt);
            pd.PhysicsDefPct = GetBattle(DataCfgHeroProperty.AtkMinusHurt);
            pd.MagicDmgPct = GetBattle(DataCfgHeroProperty.MoFaAddHurt);
            pd.MagicDefPct = GetBattle(DataCfgHeroProperty.MoFaMinusHurt);
            pd.AllDmgPct = GetBattle(DataCfgHeroProperty.AllAddHurt);
            pd.AllDefPct = GetBattle(DataCfgHeroProperty.AllMinusHurt);
            pd.CauseHealPct = GetBattle(DataCfgHeroProperty.CauseHealPct);
            pd.GetHealPct = GetBattle(DataCfgHeroProperty.GetHealPct);

            pd.AttackInterval = GetBattle(DataCfgHeroProperty.AttackInterval);
            pd.HurtInterval = 1.0f;
            pd.AttackRange = 0;
            pd.MoveSpeed = 5;

            pd.CriticalPct = GetBattle(DataCfgHeroProperty.Crit);
            pd.AttackSpeed = GetBattle(DataCfgHeroProperty.AtkSpeed);
            pd.CriticalBonus = GetBattle(DataCfgHeroProperty.CritHurt);
            pd.CriticalPctDef = GetBattle(DataCfgHeroProperty.DefCrit);
            pd.Accurate = GetBattle(DataCfgHeroProperty.Hit);
            pd.Dodge = GetBattle(DataCfgHeroProperty.Dodge);
            pd.EffectAccuratePct = GetBattle(DataCfgHeroProperty.EffectAccuratePct);
            pd.EffectDefPct = GetBattle(DataCfgHeroProperty.EffectDefPct);
            // 充能效率(27)：消费端 FsMpUseInfo 用千分制 (1000 + rate) * 0.001f，换算倍率见 GetBattleScale
            pd.MpRecoverRate = GetBattle(DataCfgHeroProperty.MpRecoverRate);

            pd.Star = starLv;

            return pd;
        }


        #region [EADD] 后续波次追加敌方单位（2026-11-25）

        /// <summary>追加怪可用的最小站位（含）。</summary>
        public const int EnemyAddSlotMin = 1;
        /// <summary>追加怪可用的最大站位（含）。<see cref="SlotIDToPositionID"/> 只认 1~6。</summary>
        public const int EnemyAddSlotMax = 6;

        /// <summary>
        /// 自动选位时的候选顺序：先中排（4/5/6，视觉在后排），再前排（2/3/1）。
        /// 需求只要求"填充到其他站位"，顺序可按手感调整。
        /// </summary>
        private static readonly int[] EnemyAddFallbackSlots = { 4, 5, 6, 2, 3, 1 };

        /// <summary>
        /// 把 Adventure [EADD] 登记的追加怪合并进本场出怪列表。
        ///
        /// 【规则】
        /// 1. **原怪顺序与站位一字不动**，追加怪一律排在列表末尾（不影响既有波次编号/表现）；
        /// 2. 每条追加怪优先用它配置的站位；该站位已被占用 → 按
        ///    <see cref="EnemyAddFallbackSlots"/> 找第一个空闲站位；
        /// 3. 1~6 全被占满 → 该只**不追加**（计入 <paramref name="droppedCount"/>），符合"数量溢出则溢出数不加"；
        /// 4. 原怪里 1~6 之外的站位（历史脏数据）不计入占用，避免把合法站位误判成已用。
        ///
        /// 纯函数：不读 Cfg / 不碰 battle，便于单测。
        /// </summary>
        /// <param name="baseMonsters">本场原有的怪物列表（LevelMonster 解析结果，可为 null）</param>
        /// <param name="adds">Adventure 累积的追加条目（可为 null）</param>
        /// <param name="droppedCount">输出：因无空位被丢弃的追加数量</param>
        public static List<Params> MergeEnemyAddMonsters(
            List<Params> baseMonsters,
            IReadOnlyList<P10EnemyAddEntry> adds,
            out int droppedCount)
        {
            var result = new List<Params>(baseMonsters != null ? baseMonsters.Count + (adds?.Count ?? 0) : (adds?.Count ?? 0));
            var usedSlots = new HashSet<int>();

            if (baseMonsters != null)
            {
                foreach (var monster in baseMonsters)
                {
                    if (monster == null) continue;
                    result.Add(monster);
                    if (monster.Param2 >= EnemyAddSlotMin && monster.Param2 <= EnemyAddSlotMax)
                        usedSlots.Add(monster.Param2);
                }
            }

            droppedCount = 0;
            if (adds == null || adds.Count == 0)
                return result;

            foreach (var add in adds)
            {
                if (add == null || add.MonsterId <= 0)
                    continue;

                int slot = 0;

                // 1) 优先用配置的站位
                if (add.Slot >= EnemyAddSlotMin && add.Slot <= EnemyAddSlotMax && !usedSlots.Contains(add.Slot))
                {
                    slot = add.Slot;
                }
                else
                {
                    // 2) 配置位被占 / 未指定 → 按候选顺序找空位
                    for (int i = 0; i < EnemyAddFallbackSlots.Length; i++)
                    {
                        int candidate = EnemyAddFallbackSlots[i];
                        if (!usedSlots.Contains(candidate))
                        {
                            slot = candidate;
                            break;
                        }
                    }
                }

                // 3) 无空位 → 溢出丢弃
                if (slot == 0)
                {
                    droppedCount++;
                    FsDebug.LogWarning($"[EADD] 站位已满({EnemyAddSlotMin}~{EnemyAddSlotMax})，追加怪 monster={add.MonsterId} 未加入本场");
                    continue;
                }

                usedSlots.Add(slot);
                result.Add(new Params { Param1 = add.MonsterId, Param2 = slot });
            }

            return result;
        }

        /// <summary>
        /// 怪物 ID 是否存在于 Hero 表（安全查询，不抛异常）。
        /// EADD 在登记/应用阶段用它提前拦截脏配置，避免战斗里 GetBaseStarLv 抛异常中断。
        /// </summary>
        public static bool IsHeroDataExist(int heroId)
        {
            if (heroId <= 0) return false;
            try
            {
                Cfg.Ins.HeroData.GetBaseStarLv(heroId);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 应用一个 Adventure [EADD] 槽：校验怪物 ID → 登记到 <see cref="FsBattleLogic.EnemyAddService"/>。
        /// 语义：**整局有效**，之后每一场 Fight 都追加；没有持续时间/场数概念。
        /// 供 P10BattleEvent 事件波（FsBattleWave_P10BattleEvent_Adventure_State）与
        /// 旧升级链（FsBattleWave_UpgradeAdventure_State）共用。
        /// </summary>
        public static void ApplyAdventureEnemyAdd(FsBattleLogic battle, P10EnemyAddConfig config, string adventureId, string slotName)
        {
            if (battle == null || config == null || config.IsNull())
                return;

            // 逐条剔除不存在的怪物 ID（GetBaseStarLv 对缺失 ID 会抛异常，必须提前拦）
            var validEntries = new List<P10EnemyAddEntry>();
            foreach (var entry in config.entries)
            {
                if (entry == null || entry.MonsterId <= 0)
                    continue;

                if (!IsHeroDataExist(entry.MonsterId))
                {
                    FsDebug.LogError($"[EADD] 怪物 ID 不存在于 Hero 表，已跳过：monster={entry.MonsterId} 来源={adventureId}/{slotName}");
                    continue;
                }

                validEntries.Add(entry);
            }

            if (validEntries.Count == 0)
                return;

            var validConfig = new P10EnemyAddConfig { entries = validEntries.ToArray() };
            battle.EnemyAddService?.Add(validConfig, adventureId, slotName);
        }

        #endregion

        public static BattlePositionID SlotIDToPositionID(int slotID)
        {
            // TODO : make the slot id more reasonable
            if (slotID == 1)
                return new BattlePositionID(BattlePositionRow.Front, 1);
            if (slotID == 2)
                return new BattlePositionID(BattlePositionRow.Front, 2);
            if (slotID == 3)
                return new BattlePositionID(BattlePositionRow.Front, 3);
            if (slotID == 4)
                return new BattlePositionID(BattlePositionRow.Mid, 1);
            if (slotID == 5)
                return new BattlePositionID(BattlePositionRow.Mid, 2);
            if (slotID == 6)
                return new BattlePositionID(BattlePositionRow.Mid, 3);

            return new BattlePositionID(BattlePositionRow.Front, 1);
        }


        // 【已删除】CreateUnitFormMapLevel(MapLevelID)：它读废弃列 MapLevel.MonsterGroupId，
        // 唯一调用点是 P10StageWaveBuilder 的 IncludeEnemyWave 调试开关（已一并移除）。
        // 出怪唯一来源 = P10BattleEventFight.MonsterGroupId（运行期由 Fight 事件插入）。


        /// <summary>
        /// 怪物等级合法区间（闭区间）。等于 `HeroLvUp` 表的 Lv 配置范围（1~80，见 `HeroStarUp.MaxLevel`）。
        ///
        /// 【为什么必须夹】`Uinfo.Ins.Hero.CalculateTotalAttr` 会走 `DataCfgHeroLvUp.GetExtraProperty(lv, qua, attr)`，
        /// 该函数用 `Get(GetId(lv, qua))` 取行，**取不到会抛异常**（`Get(0)` → "find not id:0"）。
        /// 所以越界的怪物等级（0 / 负数 / >80）会让单位初始化直接抛异常，必须在入口夹紧。
        ///
        /// 上限必须是 80：`HeroLvUp` 只配到 Lv80（Qua1~Qua3 均如此），Lv>80 时
        /// `DataCfgHeroLvUp.GetId(lv, qua)` 返回 0 → `Get(0)` 抛 "find not id:0"。
        /// （曾经误设为 9999，异常不是被夹住而是被放过，属于假的"兜底"。）
        /// </summary>
        public const int MonsterLevelMin = DataCfgBattle.FightMonsterLevelMin;
        public const int MonsterLevelMax = DataCfgBattle.FightMonsterLevelMax;

        /// <summary>把配表里的怪物等级夹到 `[MonsterLevelMin, MonsterLevelMax]`；≤0（未配置）按 1 处理。</summary>
        public static int ClampMonsterLevel(int level)
        {
            if (level > MonsterLevelMax)
                UnityEngine.Debug.LogWarning($"[P10Ext] MonsterLevel={level} 超出 HeroLvUp 配置范围，已夹到 {MonsterLevelMax}");

            return DataCfgBattle.ClampFightMonsterLevel(level);
        }

        /// <summary>
        /// 把 LevelMonster 的怪物串（`怪物id#站位|...`）转成战斗单位数据。
        /// </summary>
        /// <param name="level">怪物等级，来自 `P10BattleEventFight.MonsterLevel`；≤0 或越界时由 <see cref="ClampMonsterLevel"/> 修正。</param>
        /// <param name="lifeCoef">生命系数，来自 `P10BattleEventFight.LifeCoef`；≤0 由应用侧按 1 处理。</param>
        /// <param name="attackCoef">进攻系数，来自 `P10BattleEventFight.AttackCoef`；≤0 由应用侧按 1 处理。</param>
        public static List<FsBattleStartUnitData> CreateUnitFormMonsterList(List<Params> monsterList, int level = MonsterLevelMin, float lifeCoef = 1f, float attackCoef = 1f)
        {
            List<FsBattleStartUnitData> waveUnits = new List<FsBattleStartUnitData>();
            var unitLevel = ClampMonsterLevel(level);

            foreach (var monster in monsterList)
            {
                var monsterID = monster.Param1;
                var monsterSlot = monster.Param2;
                var monsterPosID = SlotIDToPositionID(monsterSlot);
                var starLv = Cfg.Ins.HeroData.GetBaseStarLv(monsterID);

                waveUnits.Add(new FsMonsterStartUnitData
                {
                    TypeId = monsterID.ToString(),
                    positionID = monsterPosID,
                    MonsterId = monsterID,
                    Level = unitLevel,
                    Star = starLv,
                    LifeCoef = lifeCoef,
                    AttackCoef = attackCoef,
                });
            }
            return waveUnits;
        }

        public static List<FsBattleStartUnitData> CreateUnitFormMonsterList(List<DefaultEnermyInfo> monsterList, int level = MonsterLevelMin, float lifeCoef = 1f, float attackCoef = 1f)
        {
            List<FsBattleStartUnitData> waveUnits = new List<FsBattleStartUnitData>();
            var unitLevel = ClampMonsterLevel(level);

            foreach (var monster in monsterList)
            {
                var monsterID = monster.Id;
                var monsterSlot = monster.Slot;
                var monsterPosID = SlotIDToPositionID(monsterSlot);
                var starLv = Cfg.Ins.HeroData.GetBaseStarLv(monsterID);

                waveUnits.Add(new FsMonsterStartUnitData
                {
                    TypeId = monsterID.ToString(),
                    positionID = monsterPosID,
                    MonsterId = monsterID,
                    Level = unitLevel,
                    Star = starLv,
                    LifeCoef = lifeCoef,
                    AttackCoef = attackCoef,
                });
            }
            return waveUnits;
        }



        /// <summary>
        /// 创建事件波次（每个 eventGroupId 创建一个波次）
        /// </summary>
        public static List<IWaveData> CreateEventWaves(MapLevelID mapLevelID)
        {
            var eventIds = BattleEventUtility.GetAllEventIds(mapLevelID.Value);
            var result = new List<IWaveData>();
            foreach (var eventId in eventIds)
            {
#pragma warning disable CS0618 // 旧事件波次流程仍使用废弃类 WaveData_Events
                var eventWave = new WaveData_Events()
                {
                    EventId = new BattleWaveEventID(eventId),
                    _MapLevelId = mapLevelID,
                    _RandSeed = P10WaveSeedProvider.Resolve(P10WaveSeedKind.EventGroup, mapLevelID, -1, eventId, () => System.DateTime.Now.Millisecond)
                };
#pragma warning restore CS0618
                result.Add(eventWave);
            }
            return result;
        }

        /// <summary>
        /// 创建 P10 战斗事件波次（两阶段选择）
        /// </summary>
        /// <param name="mapLevelID">关卡 ID（对应 DRP10BattleEvent.Id）</param>
        /// <param name="baseRandSeed">随机种子</param>
        /// <returns>事件波次列表</returns>
        public static List<IWaveData> CreateP10EventWaves(P10DataService p10DataService, MapLevelID mapLevelID, int waveIndex, int baseRandSeed = 0)
        {
            var eventGroupId = Cfg.Ins.Battle.GetEventGroupId(mapLevelID);

            var result = new List<IWaveData>();
            foreach (var groupId in eventGroupId)
            {
                var waves = GetP10BattleEventWave( p10DataService , mapLevelID, waveIndex, groupId, baseRandSeed);
                result.Add(waves);
            }
            
            return result.Cast<IWaveData>().ToList();
        }

        /// <summary>
        /// 创建基础升级波次（全参数，初始化时使用）
        /// </summary>
        public static IWaveData CreateDefaultUpgradeWave(MapLevelID mapLevelID , int waveIndex , int innerIndex )
        {
            var eventWave = WaveData_DefaultUpgrade.CreateByIndex(mapLevelID,waveIndex , innerIndex);
            return eventWave;
        }

        /// <summary>
        /// 从父 WaveData 创建基础升级波次（继承 MapLevelId、WaveIndex、RandSeed）
        /// </summary>
        public static IWaveData CreateDefaultUpgradeWave(IWaveData parentWave, int innerIndex)
        {
            var eventWave = WaveData_DefaultUpgrade.CreateByParent(parentWave, innerIndex);
            return eventWave;
        }

        /// <summary>
        /// 创建Debug升级波次 - 用于调试UI效果
        /// </summary>
        public static IWaveData CreateDebugUpgradeWave(MapLevelID mapLevelID , int waveIndex , int index )
        {
            var eventWave = WaveData_DebugUpgrade.CreateByIndex(mapLevelID, waveIndex, index);
            return eventWave;
        }

        /// <summary>
        /// 将 DRMapLevel 奖励字符串解析为 FsBattleItemConfig
        /// 格式: "DropTableId" / "DropTableId#PoolGroupId" / "A#B|C#D"
        /// </summary>
        public static FsBattleItemConfig ParseRewardToBattleItemConfig(string rewardStr, int randSeed = 0)
        {
            var config = new FsBattleItemConfig();
            if (string.IsNullOrEmpty(rewardStr))
                return config;

            var segments = rewardStr.Split('|');
            for (int i = 0; i < segments.Length; i++)
            {
                var segment = segments[i];
                var parts = segment.Split('#');
                if (parts.Length == 0) continue;

                var dropId = int.Parse(parts[0]);
                var poolId = parts.Length >= 2 ? int.Parse(parts[1]) : 1;

                var segmentSeed = randSeed != 0 ? randSeed + i * 7919 : 0;
                var dropResult = Uinfo.Ins.Drop.GetDropResult(dropId, poolId, segmentSeed);
                foreach (var item in dropResult)
                {
                    config.AddItem(new FsBattleItem(item.Id, item.Count));
                }
            }
            return config;
        }

        // /// <summary>
        // /// 创建事件波次（从多个事件组中随机选一个）- 保留向后兼容
        // /// </summary>
        // public static IWaveData CreateEventWave(MapLevelID mapLevelID)
        // {
        //     var eventID = BattleEventUtility.GetEventId(mapLevelID);
        //     var eventWave = new WaveData_Events() { EventId = eventID, _MapLevelId = mapLevelID , _RandSeed = System.DateTime.Now.Millisecond};
        //     return eventWave;
        // }

        public static FsBattleStartData Parse2FsBattleData(this BattleSceneData sceneData, P10DataService p10DataService, bool isDuelMode = false )
        {
            if (sceneData.BattleType == MapLevelBattleType.RetiredCrisisBattle)
            {
                Debug.LogWarning("旧危机挑战类型已停用，禁止构建战斗");
                return null;
            }
            if (sceneData.BattleType == MapLevelBattleType.RadarRaidBattle)
            {
                if (string.IsNullOrEmpty(sceneData.RadarRaidBattleId) || sceneData.RadarRaidEnemyHeroes == null || sceneData.RadarRaidEnemyHeroes.Count == 0)
                    throw new InvalidOperationException("雷达掠夺身份或敌方阵容快照无效");
                var raid=new FsBattleStartData();
                raid.Init(); raid.SceneName=Cfg.Ins.Constants.GetValue("RADAR_BATTLE_SCENE");raid.HealingRes=0;
                if (string.IsNullOrWhiteSpace(raid.SceneName))
                    throw new InvalidOperationException("雷达站掠夺战斗场景未配置，请检查Constants.xlsx中的RADAR_BATTLE_SCENE");
                raid.BigMapData=new BigMapData(0,0,MapLevelBattleType.RadarRaidBattle);
                sceneData.lTeamInfo.ForEachHeroByPositionID((pos,hero)=>raid.PlayerTeamUnits.Add(new FsPlayerStartUnitData
                { TypeId=hero.HeroId.ToString(),positionID=pos,HeroInfo=hero }));
                var enemies=new List<FsBattleStartUnitData>();
                var usedSlots=new HashSet<int>();
                foreach(var hero in sceneData.RadarRaidEnemyHeroes)
                {
                    if(hero.BaseHeroId<=0||hero.SlotId<1||hero.SlotId>6||!usedSlots.Add(hero.SlotId))
                        throw new InvalidOperationException("雷达防守英雄配置无效");
                    enemies.Add(FsMonsterStartUnitData.FromDefense(hero.SlotId, hero.BaseHeroId, hero.Level, hero.StarLevel, hero.Growth));
                }
                raid.AddEnemyWave(new MapLevelID(0),enemies,MapLevelBattleType.RadarRaidBattle,0,0);
                return raid;
            }
            if (sceneData.BattleType == MapLevelBattleType.ArenaBattle)
            {
                if (string.IsNullOrEmpty(sceneData.ArenaBattleId) || sceneData.ArenaEnemyHeroes == null || sceneData.ArenaEnemyHeroes.Count == 0)
                    throw new InvalidOperationException("竞技场战斗身份或防守英雄快照无效");
                var arena = new FsBattleStartData();
                arena.Init();
                arena.IsDuelMode = true;
                var arenaSceneName = Cfg.Ins.Constants.GetValue("ARENA_BATTLE_SCENE");
                if (string.IsNullOrWhiteSpace(arenaSceneName))
                    throw new InvalidOperationException("竞技场战斗场景未配置，请检查Constants.xlsx中的ARENA_BATTLE_SCENE");
                arena.SceneName = arenaSceneName;
                arena.HealingRes = 0;
                arena.BigMapData = new BigMapData(0, 0, MapLevelBattleType.ArenaBattle);
                sceneData.lTeamInfo.ForEachHeroByPositionID((pos, hero) => arena.PlayerTeamUnits.Add(new FsPlayerStartUnitData
                { TypeId = hero.HeroId.ToString(), positionID = pos, HeroInfo = hero }));
                var enemies = new List<FsBattleStartUnitData>();
                var usedSlots = new HashSet<int>();
                foreach (var hero in sceneData.ArenaEnemyHeroes)
                {
                    if (hero.BaseHeroId <= 0 || hero.SlotId < 1 || hero.SlotId > 6 || !usedSlots.Add(hero.SlotId))
                        throw new InvalidOperationException("竞技场防守阵容站位或英雄ID无效");
                    enemies.Add(FsMonsterStartUnitData.FromDefense(hero.SlotId, hero.BaseHeroId, hero.Level, hero.StarLevel, hero.Growth));
                }
                arena.AddEnemyWave(new MapLevelID(0), enemies, MapLevelBattleType.ArenaBattle, 0, 0);
                // 直接一场敌人波，结算由客户端上报服务器；不进入任何关卡事件或奖励。
                return arena;
            }

            // 正式流程唯一的关卡来源是 BattleSceneDataUtility.CreateBattleSceneDataByUnlockMapStage：
            // 它用 GetMapLevelWellenList(stage) 逐行 AddMapLevelID，并用 GetBigMapLevelByStage(stage) 设置 BigMapId/Stage，
            // 因此按 stageId 反查得到的关卡列表与原来 battleMapInfo.ForEachLevel 的逐行遍历同序同集合
            // （详见 docs/specs/2026-09-15_EditorJD_StageWaveList_Plan.md §3.2）。
            var stageId = Cfg.Ins.Battle.GetBigMapLevel(sceneData.battleMapInfo.BigMapLevelID)?.Stage ?? 0;

            // 波次构建统一走 P10StageWaveBuilder：
            // Init() / SceneName / HealingRes / SetupBigMap / 逐关波次 都在 builder 内按正式流程口径完成
            var data = sceneData.BattleType == MapLevelBattleType.TowerBattle || sceneData.BattleType == MapLevelBattleType.TalentTowerBattle
                ? P10StageWaveBuilder.BuildTowerFromStage(stageId, p10DataService, sceneData.BattleType)
                : P10StageWaveBuilder.BuildFromStage(stageId, p10DataService);
            if (data == null)
            {
                Debug.LogError($"[P10Ext] Parse2FsBattleData 构建失败：Stage={stageId}");
                return null;
            }

            // 英雄对决模式开关（Controller → StartData）：出怪阵容仍由关卡/事件表决定，这里只打标记。
            data.IsDuelMode = isDuelMode;

            // 保底：BuildFromStage 内部已分配「怪物波次 index」（Fight 事件波序号，0 起，经验表 P10BattleExp.ValueN 的取值下标）。
            // 这里再调一次是幂等的（logDetail:false 避免刷两条明细）；若将来出现绕过 builder 的构建路径，也不会漏编号。
            P10StageWaveBuilder.AssignMonsterWaveIndex(data, logDetail: false);

            // parse hero Info to Start Unit Data (Player)
            sceneData.lTeamInfo.ForEachHeroByPositionID((posID, hero) =>
            {
                data.PlayerTeamUnits.Add(new FsPlayerStartUnitData
                {
                    TypeId = hero.HeroId.ToString(),
                    positionID = posID,
                    HeroInfo = hero
                });
            });

            // 敌方波与事件波已由 P10StageWaveBuilder.AppendMapLevelWaves 构建（三段插入链同源）。
            // 旧实现：CreateUnitFormMapLevel + AddEnemyWave 的敌方波路径早已注释成死代码，
            // 事件波则在此逐关 ForEachLevel 手写一遍，与 EditorJD / BattleCommonUI 各存一份 —— 现已收敛。

            return data;
        }
        #endregion
    }
}
