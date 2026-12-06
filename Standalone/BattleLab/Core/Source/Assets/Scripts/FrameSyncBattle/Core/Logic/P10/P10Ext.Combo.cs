using Game.Hotfix;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10Ext 分块：P10BattleEvent_Combo（二选一融合事件）核心逻辑。
    ///
    /// 本文件只**新增**内容，不改动既有 AutoGen / PMO / Stat 管线（规划 §4.0）。
    /// 内容：子表解析、事件筛选器解析、混池构建、稀有度（挑战关权重 + 人数下限）、单位收集。
    /// </summary>
    public static partial class P10Ext
    {
        // ==================== 类型常量（纯 int，不建枚举） ====================
        // 需求明确：选项类型只是事件筛选器列里的取值，不建枚举 / 不建常量类。
        // 这里只给「可读的名字」用于日志，仍然是 int 常量而非 enum。
        public const int ComboType_CharacterSkill = 11;   // 角色技能升级
        public const int ComboType_CharacterProperty = 12; // 角色属性升级
        public const int ComboType_CampSkill = 21;   // 阵营技能升级
        public const int ComboType_CampProperty = 22;   // 阵营属性升级
        public const int ComboType_JobSkill = 31;   // 职业（技能）升级
        public const int ComboType_JobProperty = 32;   // 职业属性升级

        /// <summary>全部合法 Type（事件筛选器值域）</summary>
        public static readonly int[] ComboAllTypes = { 11, 12, 21, 22, 31, 32 };

        /// <summary>阵营属性池覆盖的阵营（11–14；15 原住民不参与，见规划 §9 Q5）</summary>
        public static readonly int[] ComboCampIds = { 11, 12, 13, 14 };

        /// <summary>参与 Combo 的职业（1 守望 / 5 赋能 / 6 利刃，与 Hero.BattleCareerId 对齐）</summary>
        public static readonly JobSelectionJobType[] ComboJobTypes =
        {
            JobSelectionJobType.Watch,   // 1
            JobSelectionJobType.Support, // 5
            JobSelectionJobType.Blade,   // 6
        };

        /// <summary>职业属性权重行 Key 前缀（P10BattleHeroPropertyFilter）</summary>
        public const string ComboJobWeightKeyPrefix = "ComboJob_";

        /// <summary>阵营属性权重行 Key 前缀（P10BattleHeroPropertyFilter）</summary>
        public const string ComboCampWeightKeyPrefix = "ComboCamp_";

        // ==================== 子表解析 ====================

        /// <summary>
        /// DRP10BattleEventCombo → FsP10BattleEventComboData。
        /// 与 Stat 的解析同构，差别只有：SelType → EventFilter（string，按 # 拆分）。
        /// </summary>
        public static FsP10BattleEventComboData Parse2P10BattleEvent_ComboData(this DRP10BattleEventCombo cfg)
        {
            if (cfg == null)
                return null;

            var selectCount = Mathf.Max(1, GetOptionalInt(cfg, "Count", 1));
            var filter = ParseComboEventFilter(cfg.EventFilter);

            P10Log($"[P10BattleEvent_Combo][Debug] Parse cfg.Id={cfg.Id} Key={cfg.Key} " +
                   $"EventLayerId={cfg.EventLayerId} EventWeight={cfg.EventWeight} " +
                   $"Rarity={cfg.Rarity} RarityUsage={cfg.RarityUsage} Layer={cfg.Layer} " +
                   $"Count={selectCount} EventFilter={(cfg.EventFilter ?? "<null>")} → {filter.Length} 项");

            return new FsP10BattleEventComboData
            {
                Id = cfg.Id,
                Key = cfg.Key,
                EventLayerId = cfg.EventLayerId,
                EventWeight = cfg.EventWeight,
                EventScope = (P10EventScope)GetOptionalInt(cfg, "EventScope", 0),
                Info = cfg.Info,
                Icon = cfg.Icon,
                EventTitleId = cfg.EventTitle,
                Rarity = (BattleRarity)cfg.Rarity,
                EventTitle = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.EventTitle),
                EventIcon = cfg.EventIcon,
                Desc = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.Desc),
                EncounterDesc = GetOptionalLanguageText(cfg, "EncounterDesc"),
                ResultDesc = GetOptionalLanguageText(cfg, "ResultDesc"),
                Model = cfg.EventModel,
                ButtonDesc = DataUtility.GetCfg.LanguageData.GetStr(cfg.EventButtonDesc),
                ButtonRunning = DataUtility.GetCfg.LanguageData.GetStr(cfg.EventButtonRunning),
                EventDesc = DataUtility.GetCfg.LanguageData.GetStr(cfg.Desc),
                EventFilter = filter,
                Layer = cfg.Layer,
                RarityUsage = (RarityUsageType)cfg.RarityUsage,
                Count = selectCount,
            };
        }

        /// <summary>
        /// 解析事件筛选器："11#12" → [11,12]；空 / "0" / 非法 → 空数组（= 全部类型）。
        /// 非法值只打 Warning 不抛异常（导表已做校验，运行期容错优先）。
        /// </summary>
        public static int[] ParseComboEventFilter(string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return Array.Empty<int>();

            var trimmed = raw.Trim();
            if (trimmed.Length == 0 || trimmed == "0")
                return Array.Empty<int>();

            var parts = trimmed.Split('#');
            var result = new List<int>(parts.Length);
            for (int i = 0; i < parts.Length; i++)
            {
                var p = parts[i].Trim();
                if (p.Length == 0) continue;
                if (!int.TryParse(p, out int type))
                {
                    UnityEngine.Debug.LogWarning($"[P10BattleEvent_Combo] 事件筛选器含非法片段 '{p}'（原文='{raw}'）→ 忽略该片段");
                    continue;
                }
                if (Array.IndexOf(ComboAllTypes, type) < 0)
                {
                    UnityEngine.Debug.LogWarning($"[P10BattleEvent_Combo] 事件筛选器含未知 Type={type}（原文='{raw}'，合法值 11/12/21/22/31/32）→ 忽略");
                    continue;
                }
                if (!result.Contains(type))
                    result.Add(type);
            }
            return result.ToArray();
        }

        /// <summary>该 Type 是否被事件筛选器允许（空筛选器 = 全允许）</summary>
        public static bool IsComboTypeAllowed(int[] filter, int type)
        {
            if (filter == null || filter.Length == 0) return true;
            return Array.IndexOf(filter, type) >= 0;
        }

        // ==================== 稀有度：基础品质（挑战关权重表） ====================

        /// <summary>
        /// 基础品质：一次事件 roll 一次。
        ///   RarityUsage=System（默认）→ 走**挑战关**权重表（恒定，不按 battleType 分流）；
        ///   RarityUsage=Event          → 直接用事件行 Rarity。
        /// ⚠ 不叠加 GetBaseRarity（下限由「人数规则」独立决定，见规划 §2.6.1 / §4.6）。
        /// </summary>
        public static BattleRarity ResolveComboBaseRarity(FsBattleLogic battle, FsP10BattleEventComboData data, int seed)
        {
            if (battle == null || data == null)
                return BattleRarity.Common;

            if (data.RarityUsage != RarityUsageType.System)
                return (BattleRarity)Mathf.Clamp((int)data.Rarity, 1, (int)BattleRarity.Mythic);

            var setting = battle.P10DataService.GetBattleSetting();
            if (setting == null)
                return (BattleRarity)Mathf.Clamp((int)data.Rarity, 1, (int)BattleRarity.Mythic);

            int level = battle.GetLevel();                                        // 团队等级，初始 0
            var weights = setting.ChallengeUpgradeRarityWeightByLevel(level);      // level<1→Lv1，>=12→Lv12
            int index = WeightedRandomSelect(weights, seed);
            return RarityIndexToRarity(index);
        }

        // ==================== 稀有度：人数下限 ====================

        /// <summary>
        /// 人数 → 稀有度下限（已拍板，规划 §2.6.1）：
        ///   0 人 → Common(1)
        ///   1 人 → Good(2)
        ///   2 人 → Rare(3)
        ///   3+ 人 → Epic(4)
        /// 严格阶梯：每多 1 人抬一档，3 人封顶 Epic。
        /// </summary>
        public static BattleRarity ResolveComboCountRarityFloor(int count)
        {
            if (count >= 3) return BattleRarity.Epic;
            if (count == 2) return BattleRarity.Rare;
            if (count == 1) return BattleRarity.Good;
            return BattleRarity.Common;
        }

        /// <summary>
        /// 该条目的目标人数：21/22 取阵营编队人数、31/32 取职业编队人数、11/12 不参与（返回 -1）。
        /// 口径 = 编队（含已阵亡），复用既有 CountClassInTeam / CountJobInTeam。
        /// </summary>
        public static int ResolveComboTargetCount(FsBattleLogic battle, FsComboPoolEntry entry)
        {
            if (battle == null || entry == null) return -1;

            switch (entry.Type)
            {
                case ComboType_CampSkill:
                case ComboType_CampProperty:
                    {
                        var classType = ResolveClassTypeByHeroCamp(entry.TargetId);
                        return CountClassInTeam(battle, classType);
                    }
                case ComboType_JobSkill:
                case ComboType_JobProperty:
                    return CountJobInTeam(battle, (JobSelectionJobType)entry.TargetId);
                default:
                    return -1;   // 11 / 12 角色类不参与人数下限
            }
        }

        /// <summary>
        /// 条目最终品质：技能类 = max(基础品质, 该目标的人数下限)（只抬不降）；
        /// ⚠ 2026-11-26：属性提升类（12/22/32）**去掉人数下限保底**，直接使用 baseRarity。
        /// 角色类（11/12）不参与人数下限 → 原样返回 baseRarity。
        /// </summary>
        public static BattleRarity ResolveComboEntryRarity(FsBattleLogic battle, FsComboPoolEntry entry, BattleRarity baseRarity)
        {
            if (entry == null) return baseRarity;

            int count = ResolveComboTargetCount(battle, entry);
            entry.TargetCount = count;

            // 属性提升类条目：不吃人数下限保底，品质只由基础品质决定。
            if (IsComboPropertyType(entry.Type))
            {
                entry.Rarity = baseRarity;
                P10Log($"[P10BattleEvent_Combo] 属性提升保底已关闭: T{entry.Type}/target={entry.TargetId} " +
                       $"count={count}(编队) base={baseRarity}");
                return baseRarity;
            }

            if (count < 0)
            {
                entry.Rarity = baseRarity;
                return baseRarity;
            }

            var floor = ResolveComboCountRarityFloor(count);
            var final = floor > baseRarity ? floor : baseRarity;
            entry.Rarity = final;

            P10Log($"[P10BattleEvent_Combo] 人数下限: T{entry.Type}/target={entry.TargetId} " +
                   $"count={count}(编队) floor={floor} base={baseRarity} → final={final}");
            return final;
        }

        /// <summary>属性提升类条目：12 角色属性 / 22 阵营属性 / 32 职业属性。</summary>
        public static bool IsComboPropertyType(int type)
        {
            return type == ComboType_CharacterProperty
                || type == ComboType_CampProperty
                || type == ComboType_JobProperty;
        }

        // ==================== 单位收集（按目标过滤） ====================

        /// <summary>
        /// 收集**该阵营**的存活我方单位（排除怪物 / 召唤物）。
        /// 口径与 BuildClassCountMap 一致：HeroId → GetCamp。
        /// </summary>
        public static void CollectAlivePlayerUnitsOfCamp(FsBattleLogic battle, int campId, List<FsUnitLogic> result)
        {
            if (result == null) return;
            result.Clear();
            if (battle?.EntityService == null) return;

            var alive = new List<FsUnitLogic>();
            battle.EntityService.CollectAlivePlayerUnits(alive);
            for (int i = 0; i < alive.Count; i++)
            {
                var unit = alive[i];
                if (unit == null || unit.Data == null) continue;
                if (!P10SkillSourceClassifier.IsHeroId(unit.HeroId.ToString())) continue;

                int camp = DataUtility.GetCfg.HeroData.GetCamp(unit.HeroId);
                if (camp != campId) continue;
                result.Add(unit);
            }
        }

        /// <summary>
        /// 收集**该职业**的存活我方单位（`32` 职业属性升级用）。
        /// 口径与 BuildJobCountMap 一致：HeroId → GetBattleCareerId。
        /// </summary>
        public static void CollectAlivePlayerUnitsOfJob(FsBattleLogic battle, int jobType, List<FsUnitLogic> result)
        {
            if (result == null) return;
            result.Clear();
            if (battle?.EntityService == null) return;

            var alive = new List<FsUnitLogic>();
            battle.EntityService.CollectAlivePlayerUnits(alive);
            for (int i = 0; i < alive.Count; i++)
            {
                var unit = alive[i];
                if (unit == null || unit.Data == null) continue;
                if (!P10SkillSourceClassifier.IsHeroId(unit.HeroId.ToString())) continue;

                int career = DataUtility.GetCfg.HeroData.GetBattleCareerId(unit.HeroId);
                if (career != jobType) continue;
                result.Add(unit);
            }
        }

        /// <summary>收集**该角色**的存活单位（characterId 为字符串，与 Unit.Data.Id 同型）；11/12 用</summary>
        public static void CollectAlivePlayerUnitsOfCharacter(FsBattleLogic battle, string characterId, List<FsUnitLogic> result)
        {
            if (result == null) return;
            result.Clear();
            if (battle?.EntityService == null || string.IsNullOrEmpty(characterId)) return;

            var alive = new List<FsUnitLogic>();
            battle.EntityService.CollectAlivePlayerUnits(alive);
            for (int i = 0; i < alive.Count; i++)
            {
                var unit = alive[i];
                if (unit == null || unit.Data == null) continue;
                if (unit.Data.Id != characterId) continue;
                result.Add(unit);
            }
        }

        // ==================== 混池构建 ====================

        /// <summary>
        /// 构建混池：每条 = 「类型 + 目标」，带权重。
        ///   角色：每个场上角色 2 条（11/12，权重 ComboWeightCharacter）
        ///   阵营：每个可用阵营 2 条（21/22，权重 ComboWeightCampOrJob），要求该阵营编队人数 ≥ 2
        ///   职业：每个可用职业 2 条（31/32，权重 ComboWeightCampOrJob），要求该职业编队人数 ≥ 1
        /// 随后按事件筛选器过滤。
        /// </summary>
        public static List<FsComboPoolEntry> BuildComboPool(FsBattleLogic battle, FsP10BattleEventComboData data)
        {
            var pool = new List<FsComboPoolEntry>();
            if (battle == null || data == null) return pool;

            var setting = battle.P10DataService.GetBattleSetting();
            int wHero = setting != null ? setting.ComboWeightCharacter : 50;
            int wCamp = setting != null ? setting.ComboWeightCampOrJob : 100;
            if (wHero <= 0) wHero = 50;
            if (wCamp <= 0) wCamp = 100;

            // ① 场上存活我方「角色」（排除怪物 / 召唤物）
            var units = new List<FsUnitLogic>();
            battle.EntityService.CollectAlivePlayerUnits(units);
            units.RemoveAll(u => u == null || u.Data == null
                                 || !P10SkillSourceClassifier.IsHeroId(u.HeroId.ToString()));

            // ② 角色条目：每个单位 2 条（11 技能 / 12 属性）
            var seenCharacters = new HashSet<string>();
            for (int i = 0; i < units.Count; i++)
            {
                string cid = units[i].Data.Id;
                if (!seenCharacters.Add(cid)) continue;      // 同角色只出一次

                if (HasComboAutoGenPoolForHero(battle, cid, data))
                {
                    pool.Add(new FsComboPoolEntry
                    {
                        Type = ComboType_CharacterProperty,
                        TargetCharacterId = cid,
                        Weight = wHero,
                    });
                }
                // 11 技能类：不做可用性预检（既有 GetCharacterUpgradeItemsByCharacter 内部自行兜底），
                // 但若 12 与 11 都为 0 卡，阶段 2 会降级直接生效（见 ComboProperty_State）。
                pool.Add(new FsComboPoolEntry
                {
                    Type = ComboType_CharacterSkill,
                    TargetCharacterId = cid,
                    Weight = wHero,
                });
            }

            // ③ 阵营条目：编队人数 ≥ 2 才生成（需求硬门槛）
            var classCounts = BuildClassCountMap(battle);
            for (int i = 0; i < ComboCampIds.Length; i++)
            {
                int camp = ComboCampIds[i];
                var classType = ResolveClassTypeByHeroCamp(camp);
                int count = (classType != ClassSelectionClassType.None
                             && classCounts.TryGetValue(classType, out int c)) ? c : 0;
                if (count < 2) continue;                      // 不进池，不是置灰

                if (HasComboCampPropertyWeight(battle, camp))
                {
                    pool.Add(new FsComboPoolEntry
                    {
                        Type = ComboType_CampProperty,
                        TargetId = camp,
                        Weight = wCamp,
                    });
                }
                pool.Add(new FsComboPoolEntry
                {
                    Type = ComboType_CampSkill,
                    TargetId = camp,
                    Weight = wCamp,
                });
            }

            // ④ 职业条目：编队人数 ≥ 1 才生成
            var jobCounts = BuildJobCountMap(battle);
            for (int i = 0; i < ComboJobTypes.Length; i++)
            {
                var jobType = ComboJobTypes[i];
                if (!jobCounts.TryGetValue(jobType, out int count) || count < 1) continue;

                if (HasComboJobPropertyWeight(battle, (int)jobType))
                {
                    pool.Add(new FsComboPoolEntry
                    {
                        Type = ComboType_JobProperty,
                        TargetId = (int)jobType,
                        Weight = wCamp,
                    });
                }
                pool.Add(new FsComboPoolEntry
                {
                    Type = ComboType_JobSkill,
                    TargetId = (int)jobType,
                    Weight = wCamp,
                });
            }

            // ⑤ 事件筛选器过滤
            if (data.EventFilter != null && data.EventFilter.Length > 0)
                pool.RemoveAll(e => !IsComboTypeAllowed(data.EventFilter, e.Type));

            P10Log($"[P10BattleEvent_Combo] 混池: 条目={pool.Count} 角色={units.Count} " +
                   $"wHero={wHero} wCamp={wCamp} filter=[{(data.EventFilter == null ? "" : string.Join(",", data.EventFilter))}]");
            for (int i = 0; i < pool.Count; i++)
                P10Log($"[P10BattleEvent_Combo]   池[{i}] {pool[i]}");

            return pool;
        }

        /// <summary>
        /// 加权抽取 2 条不重复条目（用波次种子，保证帧同步可复现）。
        /// </summary>
        public static bool WeightedPickTwoComboEntries(
            List<FsComboPoolEntry> pool, int seed,
            out FsComboPoolEntry left, out FsComboPoolEntry right)
        {
            left = null;
            right = null;
            if (pool == null || pool.Count < 2) return false;

            var remaining = new List<FsComboPoolEntry>(pool);
            left = PickComboEntry(remaining, seed);
            if (left == null) return false;
            remaining.Remove(left);

            right = PickComboEntry(remaining, seed + 1);
            return right != null;
        }

        /// <summary>
        /// 加权抽取 1 条条目（用波次种子，保证帧同步可复现）。
        /// 供阶段 1 左右两侧各调一次（配不同 seed 偏移）。
        /// </summary>
        public static FsComboPoolEntry PickComboEntry(List<FsComboPoolEntry> candidates, int seed)
        {
            if (candidates == null || candidates.Count == 0) return null;

            double total = 0;
            for (int i = 0; i < candidates.Count; i++)
                total += Math.Max(1, candidates[i].Weight);
            if (total <= 0) return candidates[0];

            var random = new System.Random(seed);
            double roll = random.NextDouble() * total;
            double cumulative = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                cumulative += Math.Max(1, candidates[i].Weight);
                if (roll < cumulative) return candidates[i];
            }
            return candidates[candidates.Count - 1];
        }

        /// <summary>
        /// 供页面侧取英雄表行（既有 <c>GetHeroDataById</c> 是 private，不改可见性）。
        /// 只读查询，返回 null = 查不到。
        /// </summary>
        public static DRHero GetHeroDataByIdPublic(int heroId)
        {
            if (heroId <= 0) return null;
            var heroTable = GameEntry.DataTable.GetDataTable<DRHero>();
            if (heroTable == null) return null;
            return heroTable.GetAllDataRows().FirstOrDefault(x => x.Id == heroId);
        }

        /// <summary>
        /// 供页面侧取职业图标数组（P10BattleSetting.JobTypeIcons）。
        /// 下标 0/1/2 = 守望(1)/赋能(5)/利刃(6)；JobType 值是 1/5/6，**不可用 type-1 算下标**。
        /// </summary>
        public static string[] GetComboJobTypeIcons(FsBattleLogic battle)
        {
            var setting = battle?.P10DataService?.GetBattleSetting();
            return setting?.JobTypeIcons;
        }

        // ==================== 权重行可用性预检 ====================
        // 口径必须与 BuildComboPositivePool 一致（规划 §4.3）

        /// <summary>该角色是否有可用属性权重（英雄行 + 默认行里至少 1 项能进正向池）</summary>
        public static bool HasComboAutoGenPoolForHero(FsBattleLogic battle, string characterId, FsP10BattleEventComboData data)
        {
            if (battle?.DataService == null || string.IsNullOrEmpty(characterId)) return false;
            if (!battle.DataService.TryBuildEffectiveHeroPropertyWeights(characterId, out var weights)
                || weights == null || weights.Count == 0)
                return false;

            return HasAnyPositiveComboProperty(battle, weights);
        }

        /// <summary>该阵营是否有可用属性权重行</summary>
        public static bool HasComboCampPropertyWeight(FsBattleLogic battle, int campId)
        {
            var weights = GetComboWeightRow(battle, ComboCampWeightKeyPrefix + campId);
            return weights != null && HasAnyPositiveComboProperty(battle, weights);
        }

        /// <summary>该职业是否有可用属性权重行</summary>
        public static bool HasComboJobPropertyWeight(FsBattleLogic battle, int jobType)
        {
            var weights = GetComboWeightRow(battle, ComboJobWeightKeyPrefix + jobType);
            return weights != null && HasAnyPositiveComboProperty(battle, weights);
        }

        /// <summary>取权重行（AllWeights，含 0 列）——必须用 AllWeights，与 TryBuildEffectiveHeroPropertyWeights 同口径</summary>
        public static Dictionary<FsUnitPropertyType, int> GetComboWeightRow(FsBattleLogic battle, string key)
        {
            if (battle?.DataService == null || string.IsNullOrEmpty(key)) return null;
            var row = battle.DataService.GetBattleHeroPropertyFilterData(key);
            return row?.AllWeights;
        }

        /// <summary>
        /// 权重字典里是否存在「至少 1 项能进正向池（权重 > 阈值）且该档有数值反查」的属性。
        /// rarity 由调用方传入；预检时用该条目自己的最终品质（含人数下限）。
        /// </summary>
        private static bool HasAnyPositiveComboProperty(
            FsBattleLogic battle, Dictionary<FsUnitPropertyType, int> weights)
        {
            var setting = battle.P10DataService.GetBattleSetting();
            float threshold = setting != null ? setting.AutoGenSkillWeightThreshold : 4f;

            foreach (var kvp in weights)
            {
                if (kvp.Value - threshold <= 0f) continue;
                if (GetExcelIdFromPropertyType(kvp.Key) == 0) continue;
                // 任意稀有度命中即可（真正取卡时按实际品质再查一次）
                for (int r = (int)BattleRarity.Common; r <= (int)BattleRarity.Mythic; r++)
                {
                    if (battle.TryGetAutoGenPropertyValue(kvp.Key, (BattleRarity)r, out _, out _))
                        return true;
                }
            }
            return false;
        }
    }
}