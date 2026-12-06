using System.Collections.Generic;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10Ext 分块：阵营人口门槛（P10BattleClassSelection.RequireClassCount）。
    ///
    /// 口径（2026-11-09 起）：
    ///   · 卡.RequireClassCount = 最低进池门槛；本局**编队**中该卡阵营的不同 HeroId 人数 ≥ 门槛，卡才进候选池。
    ///   · 阵营映射：ClassType n ↔ HeroCamp 10+n（1 红暴击/擎 11、2 蓝大招/奥米 12、3 绿恢复/和之南 13、4 黄被动/罗迈 14）。
    ///   · 0 = 无门槛（根卡恒可出）；不做档位互斥，不排斥低档卡（与职业卡的 RequireJobCount「定档」语义不同）。
    ///   · 人数来源与职业卡一致：StartData.PlayerTeamUnits（含阵亡，同 HeroId 只计 1 次），
    ///     StartData 缺失时兜底场上玩家单位。
    /// </summary>
    public static partial class P10Ext
    {
        /// <summary>ClassType → HeroCamp 的固定偏移：Camp = ClassType + 10。</summary>
        public const int ClassTypeToHeroCampOffset = 10;

        /// <summary>
        /// 统计本局**编队**中各阵营（ClassType）的不同 HeroId 人数。
        /// 主口径 = <see cref="FsBattleStartData.PlayerTeamUnits"/>（含本场已阵亡英雄）；
        /// 兜底口径 = 场上玩家单位（EditorJD 手填属性单位 / StartData 缺失）。
        /// 怪物 / 召唤物 / 事件单位经 <see cref="P10SkillSourceClassifier.IsHeroId"/> 过滤；
        /// Camp ≤ 0 的单位不计。返回空字典 = 没有可统计的英雄（门槛判定按 0 人处理）。
        /// </summary>
        public static Dictionary<ClassSelectionClassType, int> BuildClassCountMap(FsBattleLogic battle)
        {
            var counts = new Dictionary<ClassSelectionClassType, int>();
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
                    AccumulateClassCount(counts, heroInfo.HeroId, countedHeroIds);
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
                AccumulateClassCount(counts, unit.HeroId, countedFallbackHeroIds);
            }
            return counts;
        }

        private static void AccumulateClassCount(
            Dictionary<ClassSelectionClassType, int> counts,
            int heroId,
            HashSet<int> countedHeroIds)
        {
            if (heroId <= 0 || !countedHeroIds.Add(heroId)) return;
            // Hero 表查不到会抛异常：先用 HeroStarSkill 建立的英雄索引过滤（怪物 / 召唤物 / 事件单位跳过）
            if (!P10SkillSourceClassifier.IsHeroId(heroId.ToString())) return;

            int camp = DataUtility.GetCfg.HeroData.GetCamp(heroId);
            var classType = ResolveClassTypeByHeroCamp(camp);
            if (classType == ClassSelectionClassType.None) return;

            counts.TryGetValue(classType, out int count);
            counts[classType] = count + 1;
        }

        /// <summary>HeroCamp → ClassType（11→1 … 15→5）；未定义阵营 / 0 返回 None。</summary>
        public static ClassSelectionClassType ResolveClassTypeByHeroCamp(int camp)
        {
            int classType = camp - ClassTypeToHeroCampOffset;
            if (classType < 1) return ClassSelectionClassType.None;
            return (ClassSelectionClassType)classType;
        }

        /// <summary>单个阵营的编队人数（口径见 <see cref="BuildClassCountMap"/>）。</summary>
        public static int CountClassInTeam(FsBattleLogic battle, ClassSelectionClassType classType)
        {
            if (battle == null || classType == ClassSelectionClassType.None) return 0;
            return BuildClassCountMap(battle).TryGetValue(classType, out int count) ? count : 0;
        }

        /// <summary>
        /// 该卡是否满足阵营人口门槛：RequireClassCount ≤ 0 恒满足；否则编队该阵营人数 ≥ 门槛。
        /// <paramref name="classCounts"/> 为 null（旧调用方 / 纯函数单测默认）时不做门槛过滤。
        /// </summary>
        public static bool MeetsClassRequirement(
            SkillSelectionData data,
            IReadOnlyDictionary<ClassSelectionClassType, int> classCounts)
        {
            if (data == null) return false;
            var classData = data as ClassSelectionData;
            if (classData == null) return true;                 // 非体系卡不参与门槛
            if (classData.RequireClassCount <= 0) return true;  // 0 = 无门槛
            if (classCounts == null) return true;               // 未提供人数 = 不做门槛过滤

            classCounts.TryGetValue(classData.ClassType, out int teamCount);
            return teamCount >= classData.RequireClassCount;
        }

        #region 阵营卡抽取权重（2026-11-20：SelectWeight 优先 / 门槛档兜底）

        /// <summary>阵营门槛档位数：RequireClassCount 0 / 1 / 2 / 3 各一档（仅用于 SelectWeight 未配置时的兜底）。</summary>
        public const int ClassSelectionTierCount = 4;

        /// <summary>兜底档位权重（BattleSetting.ClassSelectionTierWeights 缺失 / 非法时逐档兜底）：25 / 75 / 150 / 300。</summary>
        private static readonly int[] DefaultClassSelectionTierWeights = { 25, 75, 150, 300 };

        /// <summary>门槛 → 档位下标（0..3）；&lt;0 归 0，&gt;3 归最后一档。</summary>
        public static int ResolveClassTierIndex(int requireClassCount)
        {
            if (requireClassCount < 0) return 0;
            if (requireClassCount >= ClassSelectionTierCount) return ClassSelectionTierCount - 1;
            return requireClassCount;
        }

        /// <summary>
        /// 解析体系卡的**兜底**档位抽卡权重（仅卡面 <see cref="ClassSelectionData.SelectWeight"/> &lt;= 0 时使用）：
        /// 优先取 <see cref="P10BattleSetting.ClassSelectionTierWeights"/>（默认 25/75/150/300）；
        /// 表行缺失 / 长度不足 / 非正数时逐档回退默认值。
        /// </summary>
        public static int[] ResolveClassSelectionTierWeights(FsBattleLogic battle)
        {
            var configured = battle?.P10DataService?.GetBattleSetting()?.ClassSelectionTierWeights;
            var weights = new int[ClassSelectionTierCount];
            for (int tier = 0; tier < ClassSelectionTierCount; tier++)
            {
                int weight = configured != null && tier < configured.Length ? configured[tier] : 0;
                weights[tier] = weight > 0 ? weight : DefaultClassSelectionTierWeights[tier];
            }
            return weights;
        }

        /// <summary>
        /// 单张体系卡的抽取权重（2026-11-20 起按稀有度重排）：
        ///   ① 表列 <c>SelectWeight &gt; 0</c> 直接使用（当前按稀有度 1..6 填 25 / 100 / 200 / 400 / 800 / 1200）；
        ///   ② 未配置时回退旧的「阵营人口门槛档位权重」（RequireClassCount → 25/75/150/300），兼容旧数据 / 纯函数测试；
        ///   ③ 仍非法时保底 1，避免权重把候选清空导致面板少卡。
        /// </summary>
        public static int GetClassCardWeight(SkillSelectionData data, int[] tierWeights)
        {
            var classData = data as ClassSelectionData;

            // ① 卡面 SelectWeight 优先（2026-11-20 按稀有度重排）。
            if (classData != null && classData.SelectWeight > 0)
                return classData.SelectWeight;

            // ② 未配置 → 回退旧门槛档权重；null / 空 → 均匀（每张 1）。
            if (tierWeights == null || tierWeights.Length == 0) return 1;

            int require = classData?.RequireClassCount ?? 0;
            int tier = ResolveClassTierIndex(require);
            int weight = tier < tierWeights.Length ? tierWeights[tier] : 0;
            return weight > 0 ? weight : 1;
        }

        /// <summary>
        /// 纯函数：按卡的抽取权重（<see cref="GetClassCardWeight"/>：SelectWeight 优先，未配置走门槛档兜底）
        /// 从候选里抽一张（替代已废弃的 HeroProperty 派系加权）。
        /// 每张卡有效权重恒 ≥1 → totalWeight 恒 &gt; 0；每次调用**恰好消耗一次** `random.Next`，同种子随机流稳定。
        /// </summary>
        public static SkillSelectionData PickClassItemByTierWeight(
            List<SkillSelectionData> candidates,
            int[] tierWeights,
            System.Random random)
        {
            if (candidates == null || candidates.Count == 0) return null;

            // 无档位配置：保持旧的均匀随机分支（同一种子可复现，且仍只采一次样）
            if (tierWeights == null || tierWeights.Length == 0)
                return candidates[random.Next(candidates.Count)];

            int totalWeight = 0;
            for (int i = 0; i < candidates.Count; i++)
                totalWeight += GetClassCardWeight(candidates[i], tierWeights);

            if (totalWeight <= 0)
                return candidates[random.Next(candidates.Count)];   // 理论不可达（有效权重保底 1）

            int roll = random.Next(0, totalWeight);
            int cumulative = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                cumulative += GetClassCardWeight(candidates[i], tierWeights);
                if (roll < cumulative) return candidates[i];
            }

            return candidates[candidates.Count - 1];   // 理论不可达（roll < totalWeight）
        }

        #endregion
    }
}
