using System.Collections.Generic;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10Ext 分块：职业技能选择（P10BattleJobSelection）。
    ///
    /// 与体系卡（ClassSelection）同构，但数据、入口、去重维度都是独立的：
    ///   · 表：P10BattleJobSelection（JobType 1 守望 / 5 赋能 / 6 利刃，与 Hero.BattleCareerId 对齐）
    ///   · 池：【Enable=1】→ 去 Default 前缀 → 去本局已拥有 → 前置 SS 满足 → **按编队职业人数定档**
    ///   · 定档：编队（<see cref="FsBattleStartData.PlayerTeamUnits"/>，**含本场阵亡英雄**）中
    ///           该卡 JobType 的不同 HeroId 人数决定可出档：
    ///             0–1 人 → 门槛档 0（RequireJobCount 0/1：r1 + 中期 Buff M01–M12）
    ///             2   人 → 门槛档 1（RequireJobCount 2：r3）
    ///             ≥3  人 → 门槛档 2（RequireJobCount ≥3：r4）
    ///           **只从命中档出卡**：人数达标后低档卡不再参与抽取（不是 `人数 >= 门槛` 的旧语义）。
    ///   · 抽取：Layer 两段/三级阶梯（本层 → 全层 → 全层允许同 JobType），前置 SS 三级都要求满足；
    ///           槽内按「卡的档位权重」加权，档位权重 = BattleSetting.JobSelectionTierWeights（默认 40/100/150）。
    ///   · 去重：同面板同 JobType 是否允许重复由 BattleSetting.JobSelectionTypeDedupe 控制
    ///   · 稀有度：不按 Level 筛选（与体系卡现状一致）
    /// </summary>
    public static partial class P10Ext
    {
        #region 职业门槛 / 定档

        /// <summary>职业技能卡的门槛档数量：0 = 0/1 人门槛档；1 = 2 人门槛档；2 = 3 人及以上门槛档。</summary>
        public const int JobTierCount = 3;

        /// <summary>默认档位权重（BattleSetting.JobSelectionTierWeights 缺失或非法时逐档兜底）：40 / 100 / 150。</summary>
        private static readonly int[] DefaultJobTierWeights = { 40, 100, 150 };

        /// <summary>
        /// 卡所属门槛档：RequireJobCount ≤1 → 0 档（r1 + 中期 Buff）；=2 → 1 档（r3）；≥3 → 2 档（r4）。
        /// 越界值夹到最后一档，避免表里填 4 后该卡静默不出。
        /// </summary>
        public static int ResolveJobTierByRequireJobCount(int requireJobCount)
        {
            if (requireJobCount <= 1) return 0;
            if (requireJobCount == 2) return 1;
            return JobTierCount - 1;
        }

        /// <summary>编队人数对应的可出档：0–1 人 → 0 档；2 人 → 1 档；≥3 人 → 2 档。</summary>
        public static int ResolveJobTierByTeamCount(int teamJobCount)
        {
            if (teamJobCount <= 1) return 0;
            if (teamJobCount == 2) return 1;
            return JobTierCount - 1;
        }

        /// <summary>
        /// 统计本局**编队**里各职业的不同 HeroId 人数，返回 JobType → 人数。
        ///
        /// 口径（2026-10-31 起）：
        ///   · 主口径 = <see cref="FsBattleStartData.PlayerTeamUnits"/>（**包含本场已阵亡英雄**），
        ///     同一 HeroId 只计 1 次，召唤物 / 事件单位 / 敌方不计入；
        ///   · 用 <see cref="P10SkillSourceClassifier.IsHeroId"/>（HeroStarSkill 建立的英雄索引）过滤，
        ///     避免 Hero 表查不到抛异常；
        ///   · 兜底：StartData 缺失 / EditorJD 手填属性单位（<see cref="FsOverrideStartUnitData"/> 无 HeroInfo）
        ///     导致编队拿不到英雄时，退回「场上玩家单位」口径（含阵亡，若有）。
        /// </summary>
        public static Dictionary<JobSelectionJobType, int> BuildJobCountMap(FsBattleLogic battle)
        {
            var counts = new Dictionary<JobSelectionJobType, int>();
            if (battle == null) return counts;

            // ① 编队口径（生产战斗）：StartData.PlayerTeamUnits，含阵亡
            var startData = battle.StartData;
            if (startData?.PlayerTeamUnits != null && startData.PlayerTeamUnits.Count > 0)
            {
                var countedHeroIds = new HashSet<int>();
                bool hasLineupHero = false;
                for (int i = 0; i < startData.PlayerTeamUnits.Count; i++)
                {
                    if (!(startData.PlayerTeamUnits[i] is FsPlayerStartUnitData playerUnit)) continue;

                    var heroInfo = playerUnit.HeroInfo;
                    if (heroInfo == null || heroInfo.HeroId <= 0) continue;

                    hasLineupHero = true;
                    AccumulateJobCount(counts, heroInfo.HeroId, countedHeroIds);
                }
                if (hasLineupHero) return counts;
            }

            // ② 兜底口径（StartData 缺失 / EditorJD 手填属性单位）：场上玩家单位（含阵亡，若有）
            if (battle.EntityService == null) return counts;

            var units = new List<FsUnitLogic>();
            battle.EntityService.CollectPlayerUnits(units);
            var countedFallbackHeroIds = new HashSet<int>();
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit == null || unit.Data == null) continue;
                AccumulateJobCount(counts, unit.HeroId, countedFallbackHeroIds);
            }
            return counts;
        }

        private static void AccumulateJobCount(
            Dictionary<JobSelectionJobType, int> counts,
            int heroId,
            HashSet<int> countedHeroIds)
        {
            if (heroId <= 0 || !countedHeroIds.Add(heroId)) return;
            // Hero 表查不到会抛异常：先用 HeroStarSkill 建立的英雄索引过滤（怪物 / 召唤物 / 事件单位跳过）
            if (!P10SkillSourceClassifier.IsHeroId(heroId.ToString())) return;

            var jobType = (JobSelectionJobType)DataUtility.GetCfg.HeroData.GetBattleCareerId(heroId);
            if (jobType == JobSelectionJobType.None) return;

            counts.TryGetValue(jobType, out int count);
            counts[jobType] = count + 1;
        }

        /// <summary>单个职业的编队人数（口径见 <see cref="BuildJobCountMap"/>）。</summary>
        public static int CountJobInTeam(FsBattleLogic battle, JobSelectionJobType jobType)
        {
            if (battle == null || jobType == JobSelectionJobType.None) return 0;
            return BuildJobCountMap(battle).TryGetValue(jobType, out int count) ? count : 0;
        }

        /// <summary>
        /// 该卡是否命中「当前编队人数 → 门槛档」：命中档的卡才进池，低档卡在人数达标后不再参与。
        /// </summary>
        private static bool MeetsJobRequirement(
            JobSelectionData jobData,
            IReadOnlyDictionary<JobSelectionJobType, int> jobCounts)
        {
            if (jobData == null) return false;

            int teamJobCount = 0;
            if (jobCounts != null) jobCounts.TryGetValue(jobData.JobType, out teamJobCount);

            return ResolveJobTierByRequireJobCount(jobData.RequireJobCount)
                   == ResolveJobTierByTeamCount(teamJobCount);
        }

        #endregion

        #region 档位权重

        /// <summary>
        /// 解析职业技能卡的档位抽卡权重：优先取 <see cref="P10BattleSetting.JobSelectionTierWeights"/>
        /// （0/2/3 人门槛档默认 40/100/150）；表行缺失 / 长度不足 / 非正数时逐档回退默认值。
        /// </summary>
        public static int[] ResolveJobTierWeights(FsBattleLogic battle)
        {
            var configured = battle?.P10DataService?.GetBattleSetting()?.JobSelectionTierWeights;
            var weights = new int[JobTierCount];
            for (int tier = 0; tier < JobTierCount; tier++)
            {
                int weight = configured != null && tier < configured.Length ? configured[tier] : 0;
                weights[tier] = weight > 0 ? weight : DefaultJobTierWeights[tier];
            }
            return weights;
        }

        /// <summary>
        /// 单张卡的抽取权重 = 其门槛档对应权重；<paramref name="tierWeights"/> 为 null / 空时按 1（均匀随机，
        /// 兼容纯函数调用与旧测试）。非正数一律保底 1，避免权重把候选清空导致面板少卡。
        /// </summary>
        public static int GetJobCardWeight(SkillSelectionData data, int[] tierWeights)
        {
            if (tierWeights == null || tierWeights.Length == 0) return 1;

            int tier = ResolveJobTierByRequireJobCount((data as JobSelectionData)?.RequireJobCount ?? 0);
            int weight = tier >= 0 && tier < tierWeights.Length ? tierWeights[tier] : 0;
            return weight > 0 ? weight : 1;
        }

        /// <summary>
        /// 纯函数：按卡的门槛档权重从候选里抽一张。
        /// 每张卡有效权重恒 ≥1 → totalWeight 恒 &gt; 0；每次调用**恰好消耗一次** `random.Next`，同种子随机流稳定。
        /// </summary>
        public static SkillSelectionData PickJobItemByWeight(
            List<SkillSelectionData> candidates,
            int[] tierWeights,
            System.Random random)
        {
            if (candidates == null || candidates.Count == 0) return null;

            int totalWeight = 0;
            for (int i = 0; i < candidates.Count; i++)
                totalWeight += GetJobCardWeight(candidates[i], tierWeights);

            if (totalWeight <= 0)
                return candidates[random.Next(candidates.Count)];   // 理论不可达（有效权重保底 1）

            int roll = random.Next(0, totalWeight);
            int cumulative = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                cumulative += GetJobCardWeight(candidates[i], tierWeights);
                if (roll < cumulative) return candidates[i];
            }

            return candidates[candidates.Count - 1];   // 理论不可达（roll < totalWeight）
        }

        #endregion

        #region 前置 SS（ParentSkill）判定

        /// <summary>
        /// 纯函数：前置 SS 是否已选（'|' 分隔 AND；空 / '§' = 根卡恒通过）。
        /// 判定源 = 全局 SS 缓存快照，与单位无关；不支持 SKI_*/SKIG_* 技能组解析（与体系卡同口径）。
        /// </summary>
        public static bool HasJobSelectionParentSsPicked(SkillSelectionData ssData, ICollection<string> selectedSsKeys)
        {
            var parents = ParseJobParentSsRefs(ssData?.parentSkill);
            if (parents.Count == 0) return true;
            if (selectedSsKeys == null || selectedSsKeys.Count == 0) return false;

            for (int i = 0; i < parents.Count; i++)
            {
                if (!ContainsJobSsKey(selectedSsKeys, parents[i])) return false;
            }
            return true;
        }

        /// <summary>battle 入口：判定源 = battle.GetSelectedSkillKeys()。</summary>
        public static bool HasJobSelectionParentSsPicked(FsBattleLogic battle, SkillSelectionData ssData)
        {
            if (battle == null || ssData == null) return true;
            return HasJobSelectionParentSsPicked(ssData, battle.GetSelectedSkillKeys());
        }

        private static List<string> ParseJobParentSsRefs(string raw)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(raw)) return result;

            var parts = raw.Split('|');
            for (int i = 0; i < parts.Length; i++)
            {
                var key = parts[i]?.Trim();
                if (string.IsNullOrEmpty(key) || key == "§") continue;
                result.Add(key);
            }
            return result;
        }

        private static bool ContainsJobSsKey(ICollection<string> selectedSsKeys, string token)
        {
            if (string.IsNullOrEmpty(token)) return false;
            if (selectedSsKeys.Contains(token)) return true;
            if (token.StartsWith("SS_") && token.Length > 3)
                return selectedSsKeys.Contains(token.Substring(3));
            return false;
        }

        #endregion

        #region 候选池 / 槽位抽取

        /// <summary>
        /// JobSelection 候选池过滤（battle 入口，内部按编队人数定档）：
        /// Enable 行（装载层已剔除 Enable=0）→ 去 Default 前缀 → 去本局已拥有 → 前置 SS 满足 → 命中当前门槛档。
        /// Layer / JobType 去重在槽位抽取时处理。
        /// </summary>
        public static List<SkillSelectionData> FilterJobSelectionPool(
            FsBattleLogic battle,
            List<SkillSelectionData> allRows,
            ICollection<string> selectedSsKeys)
        {
            return FilterJobSelectionPool(allRows, selectedSsKeys, BuildJobCountMap(battle));
        }

        /// <summary>
        /// 纯函数重载（不依赖 battle / Cfg，便于 EditMode 单测）：<paramref name="jobCounts"/> 按卡自己的 JobType 查人数。
        /// 过滤链：去 Default 前缀 → 去本局已拥有 → 前置 SS 满足 → 命中当前门槛档。
        /// </summary>
        public static List<SkillSelectionData> FilterJobSelectionPool(
            List<SkillSelectionData> allRows,
            ICollection<string> selectedSsKeys,
            IReadOnlyDictionary<JobSelectionJobType, int> jobCounts)
        {
            var pool = new List<SkillSelectionData>();
            if (allRows == null) return pool;

            for (int i = 0; i < allRows.Count; i++)
            {
                var row = allRows[i];
                if (row == null || !(row is JobSelectionData jobData)) continue;
                if (row.IsDefaultKey) continue;
                if (selectedSsKeys != null && selectedSsKeys.Contains(row.Key)) continue;
                if (!HasJobSelectionParentSsPicked(row, selectedSsKeys)) continue;
                if (!MeetsJobRequirement(jobData, jobCounts)) continue;
                pool.Add(row);
            }
            return pool;
        }

        /// <summary>单槽候选：① layer 命中（layer &lt; 0 = 不筛选）→ ② 不限层补足；两段都要求 JobType 本槽未使用。</summary>
        public static List<SkillSelectionData> SelectJobCandidatesForSlot(
            List<SkillSelectionData> pool,
            int layer,
            HashSet<JobSelectionJobType> usedTypes,
            bool ignoreTypeDedupe)
        {
            var result = new List<SkillSelectionData>();
            if (pool == null || pool.Count == 0) return result;

            bool TypeUnused(SkillSelectionData d)
            {
                if (ignoreTypeDedupe) return true;
                if (usedTypes == null) return true;
                var jobData = d as JobSelectionData;
                return jobData == null || !usedTypes.Contains(jobData.JobType);
            }

            for (int i = 0; i < pool.Count; i++)
            {
                var d = pool[i];
                if (layer >= 0 && d.Layer != layer) continue;
                if (!TypeUnused(d)) continue;
                result.Add(d);
            }
            if (result.Count > 0) return result;

            if (layer >= 0)
            {
                for (int i = 0; i < pool.Count; i++)
                {
                    var d = pool[i];
                    if (!TypeUnused(d)) continue;
                    result.Add(d);
                }
            }
            return result;
        }

        private static List<SkillSelectionData> ExcludeUsedJobKeys(
            List<SkillSelectionData> candidates, HashSet<string> usedKeys)
        {
            if (candidates == null || candidates.Count == 0) return candidates;
            if (usedKeys == null || usedKeys.Count == 0) return candidates;

            var result = new List<SkillSelectionData>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                var d = candidates[i];
                if (d == null || usedKeys.Contains(d.Key)) continue;
                result.Add(d);
            }
            return result;
        }

        /// <summary>槽内选卡：有档位权重时按「卡的门槛档权重」加权；无权重时均匀随机（兼容旧调用 / 单测）。</summary>
        private static SkillSelectionData PickJobItem(
            List<SkillSelectionData> candidates,
            int[] tierWeights,
            System.Random random)
        {
            if (candidates == null || candidates.Count == 0) return null;
            if (tierWeights == null || tierWeights.Length == 0)
                return candidates[random.Next(candidates.Count)];
            return PickJobItemByWeight(candidates, tierWeights, random);
        }

        /// <summary>
        /// 单槽三级阶梯（与 <see cref="SelectClassItemForSlotTiered"/> 同构）：
        ///   ① 本层 Job 卡（按开关做 JobType 去重）
        ///   ② 全层 Job 卡（仍做 JobType 去重）
        ///   ③ 全层 Job 卡（允许同 JobType 重复）
        /// 三级都要求命中门槛档与前置 SS；tier 回传实际命中级别（0/1/2）。
        /// 槽内选卡按 <paramref name="tierWeights"/> 逐卡加权（null = 均匀随机）。
        /// </summary>
        public static SkillSelectionData SelectJobItemForSlotTiered(
            List<SkillSelectionData> layerPool,
            List<SkillSelectionData> parentPool,
            int layer,
            HashSet<JobSelectionJobType> usedTypes,
            HashSet<string> usedKeys,
            System.Random random,
            out int tier,
            bool dedupeJobType = true,
            int[] tierWeights = null)
        {
            bool ignoreTypeDedupe = !dedupeJobType;

            var candidates = SelectJobCandidatesForSlot(layerPool, layer, usedTypes, ignoreTypeDedupe);
            candidates = ExcludeUsedJobKeys(candidates, usedKeys);
            tier = 0;
            if (candidates.Count > 0)
                return PickJobItem(candidates, tierWeights, random);

            candidates = SelectJobCandidatesForSlot(parentPool, -1, usedTypes, ignoreTypeDedupe);
            candidates = ExcludeUsedJobKeys(candidates, usedKeys);
            tier = 1;
            if (candidates.Count > 0)
                return PickJobItem(candidates, tierWeights, random);

            candidates = SelectJobCandidatesForSlot(parentPool, -1, usedTypes, true);
            candidates = ExcludeUsedJobKeys(candidates, usedKeys);
            tier = 2;
            if (candidates.Count > 0)
                return PickJobItem(candidates, tierWeights, random);

            return null;
        }

        #endregion

        #region 入口

        /// <summary>职业卡面板内是否按 JobType 去重：显式入参优先；否则取 BattleSetting.JobSelectionTypeDedupe（缺省关）。</summary>
        public static bool ResolveJobSelectionTypeDedupe(FsBattleLogic battle, bool? dedupeJobType)
        {
            if (dedupeJobType.HasValue) return dedupeJobType.Value;

            var setting = battle?.P10DataService?.GetBattleSetting();
            return setting != null && setting.IsJobSelectionTypeDedupe;
        }

        /// <summary>
        /// 构建候选池：parentPool = 全部行 → 去 Default → 去已拥有 → 前置 SS 满足 → **命中当前编队门槛档**；
        /// layerPool = parentPool 中 Layer 命中（layer &lt; 0 / 本层无命中时与 parentPool 相同）。
        /// </summary>
        internal static void BuildJobSelectionPools(
            FsBattleLogic battle,
            int layer,
            out List<SkillSelectionData> layerPool,
            out List<SkillSelectionData> parentPool)
        {
            layerPool = new List<SkillSelectionData>();
            parentPool = new List<SkillSelectionData>();
            if (battle == null || battle.DataService == null) return;

            var selectedSsKeys = battle.GetSelectedSkillKeys();
            var allJobRaw = battle.DataService.GetAllJobSelectionDatas();
            var jobCounts = BuildJobCountMap(battle);
            parentPool = FilterJobSelectionPool(allJobRaw, selectedSsKeys, jobCounts);

            if (layer >= 0)
            {
                for (int i = 0; i < parentPool.Count; i++)
                {
                    if (parentPool[i].Layer == layer) layerPool.Add(parentPool[i]);
                }
                if (layerPool.Count == 0)
                    layerPool.AddRange(parentPool);   // 本层无命中 = 不筛选
            }
            else
            {
                layerPool.AddRange(parentPool);
            }

            P10Log($"[JobSelection] 编队人数(含阵亡): 守望={GetJobTeamCount(jobCounts, JobSelectionJobType.Watch)}, 赋能={GetJobTeamCount(jobCounts, JobSelectionJobType.Support)}, 利刃={GetJobTeamCount(jobCounts, JobSelectionJobType.Blade)}, 全局已选SS数={(selectedSsKeys == null ? 0 : selectedSsKeys.Count)}, raw={allJobRaw.Count}, 可用池={parentPool.Count}, 本层(layer={layer})命中={layerPool.Count}");
        }

        private static int GetJobTeamCount(
            IReadOnlyDictionary<JobSelectionJobType, int> jobCounts,
            JobSelectionJobType jobType)
        {
            return jobCounts != null && jobCounts.TryGetValue(jobType, out int count) ? count : 0;
        }

        /// <summary>
        /// 职业技能三选一（P10BattleJobSelection）：抽取 optionCount 个职业卡选项。
        /// 不按稀有度筛选；前置 SS 必须满足（三级回退绝不放宽前置）；同面板同卡不重复。
        /// 门槛档由编队职业人数决定（0–1 人 → 0/1 档；2 人 → 2 人档；≥3 人 → 3 人档），
        /// 槽内按档位权重（BattleSetting.JobSelectionTierWeights，默认 40/100/150）加权。
        ///
        /// 【单职业过滤（2026-11-25 扩充）】`filterJobType` 非 null 时（Stat SelType 21-23 单个职业技能三选一）：
        /// 双池（本层 / 全层）先按 JobType 硬过滤再逐槽抽取，**与前置 SS 同级的硬约束，三级回退不放宽**；
        /// JobType 去重强制关闭（单类型池 + 去重 = 每面板最多 1 张）；编队职业人数定档照旧按该职业自身人数。
        /// 详见 Docs/specs/2026-11-25_StatProcess_SelType_单阵营单职业扩充_Plan.md。
        /// </summary>
        public static List<BattleSkillSelectionItem> GetJobSelectionItemsByParent(
            FsBattleLogic battle,
            int randSeed,
            int layer = -1,
            int optionCount = 3,
            bool? dedupeJobType = null,
            JobSelectionJobType? filterJobType = null)
        {
            var result = new List<BattleSkillSelectionItem>();
            if (battle == null)
            {
                UnityEngine.Debug.LogWarning("[JobSelection] battle 为空，返回空候选");
                return result;
            }

            bool dedupe = ResolveJobSelectionTypeDedupe(battle, dedupeJobType);
            // 单职业模式（Stat SelType 21-23）：池已硬过滤到单一 JobType，
            // 类型去重无意义（单类型池 + 去重 = 每面板最多 1 张）→ 无视开关强制关闭
            if (filterJobType.HasValue && dedupe)
            {
                dedupe = false;
                P10Log($"[JobSelection] 单职业模式 JobType={(int)filterJobType.Value}({filterJobType.Value})：JobType 去重强制关闭（单类型池 + 去重 = 每面板最多 1 张）");
            }
            int[] tierWeights = ResolveJobTierWeights(battle);
            var random = new System.Random(randSeed);
            var usedTypes = new HashSet<JobSelectionJobType>();
            var usedKeys = new HashSet<string>();

            BuildJobSelectionPools(battle, layer, out var layerPool, out var parentPool);

            // 单职业硬过滤（Stat SelType 21-23）：与前置 SS 同级——三级回退（本层→全层→允许同 JobType）不放宽职业过滤
            if (filterJobType.HasValue)
            {
                layerPool = FilterJobPoolByJobType(layerPool, filterJobType.Value);
                parentPool = FilterJobPoolByJobType(parentPool, filterJobType.Value);
                P10Log($"[JobSelection] 单职业过滤 JobType={(int)filterJobType.Value}({filterJobType.Value})：本层池={layerPool.Count}, 全层池={parentPool.Count}（前置 SS / 编队职业人数定档 / Layer 筛选照旧；该职业无可用卡时池为空 → 空面板跳过）");
            }

            if (parentPool.Count == 0)
            {
                UnityEngine.Debug.LogWarning($"[JobSelection] 候选池为空（全部已拥有 / 前置 SS 未满足 / 编队人数未命中门槛档{(filterJobType.HasValue ? $" / 职业 JobType={(int)filterJobType.Value}({filterJobType.Value}) 无可用卡" : "")}），layer={layer}");
                return result;
            }

            for (int slot = 0; slot < optionCount; slot++)
            {
                var pick = SelectJobItemForSlotTiered(
                    layerPool, parentPool, layer, usedTypes, usedKeys, random, out int tier, dedupe, tierWeights);
                if (pick == null)
                {
                    UnityEngine.Debug.LogWarning($"[JobSelection] slot={slot} 无候选，break，当前已出 {result.Count} 张");
                    break;
                }

                if (dedupe) usedTypes.Add(((JobSelectionData)pick).JobType);
                usedKeys.Add(pick.Key);

                result.Add(new BattleSkillSelectionItem
                {
                    Id = result.Count,
                    SkillSelectionKey = pick.Key,
                    characterId = SkillSelectionData.AllPlayer,
                    SkillLogicType = 0,
                    Weight = 1
                });

                var jobPick = (JobSelectionData)pick;
                P10Log($"[JobSelection] slot={slot} tier={tier} 档位权重=[{string.Join("/", tierWeights)}], 卡档={ResolveJobTierByRequireJobCount(jobPick.RequireJobCount)}, 卡权重={GetJobCardWeight(jobPick, tierWeights)}, JobType去重={(dedupe ? "开" : "关")}, 已用JobType=[{string.Join(",", usedTypes)}], 选中={pick.Key}(T{(int)jobPick.JobType},L{jobPick.Layer},门槛={jobPick.RequireJobCount},前置=[{pick.parentSkill}])");
            }

            return result;
        }

        /// <summary>
        /// 单职业硬过滤（纯函数，可单测）：只保留 JobType 命中的职业卡行（null 池 / 非 JobSelectionData 行剔除）。
        /// Stat SelType 21-23（单个职业技能三选一）用；详见 Docs/specs/2026-11-25_StatProcess_SelType_单阵营单职业扩充_Plan.md。
        /// </summary>
        public static List<SkillSelectionData> FilterJobPoolByJobType(
            List<SkillSelectionData> pool, JobSelectionJobType jobType)
        {
            var result = new List<SkillSelectionData>();
            if (pool == null) return result;
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i] is JobSelectionData jd && jd.JobType == jobType)
                    result.Add(pool[i]);
            }
            return result;
        }

        #endregion
    }
}
