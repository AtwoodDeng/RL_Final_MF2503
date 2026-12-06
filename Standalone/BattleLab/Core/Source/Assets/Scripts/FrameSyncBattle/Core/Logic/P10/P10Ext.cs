using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using System.Text.RegularExpressions;
using System;
using Game.Hotfix;

namespace FrameSyncBattle
{

    public class P10MissileData
    {
        /**攻击弹道模型*/
        public string AttackModel;
        /**攻击弹道模型缩放*/
        public float AttackModelScale = 1f;
        /**攻击弹道速度*/
        public float AttackFlySpeed;
        /**攻击弹道曲率*/
        public float AttackFlyArc;
        /**攻击弹道侧旋角度*/
        public float AttackFlySideSpin;
        /**攻击弹道起始X(相对于角色坐标系)*/
        public float AttackOffsetX;
        /**攻击弹道起始Y(相对于角色坐标系)*/
        public float AttackOffsetY;
        /**攻击弹道起始Z(相对于角色坐标系)*/
        public float AttackOffsetZ;


    }

    /// <summary>
    /// 掉落物品场景生成配置
    /// </summary>
    public class FsBattleDropSpawnConfig
    {
        /// <summary>起始位置 ID（用于 BattlePositionID 查找），默认 Front row position 1</summary>
        public BattlePositionID StartPositionId = new BattlePositionID(BattlePositionRow.Front, 1);

        /// <summary>物品间距（按 positionId 递增）</summary>
        public int PositionIdStep = 1;

        /// <summary>是否为 Boss/隐藏物品（影响占位图选择）</summary>
        public bool IsBoss = false;
    }

    /// <summary>
    /// ApplyAndSpawnDropItems 的返回结果
    /// </summary>
    public class FsBattleDropSceneResult
    {
        /// <summary>解析出的物品列表</summary>
        public List<FsBattleItem> Items;

        /// <summary>生成的场景实体列表</summary>
        public List<FsBattleItemLogic> SpawnedEntities;

        /// <summary>展示标题</summary>
        public string Title;

        /// <summary>展示描述</summary>
        public string Desc;
    }

    public static partial class P10Ext
    {
        /// <summary>
        /// 仅编辑器生效的技能选择/掉落调试日志：发布包中调用点会被整体剔除（参数表达式也不执行），
        /// 避免热路径上拼接大字符串带来的分配与日志 IO。
        /// </summary>
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        private static void P10Log(string message)
        {
            UnityEngine.Debug.Log(message);
        }

        public static int ToP1000Int(this float value)
        {
            return (int)(value * 1000);
        }
        public static int ToP100Int(this float value)
        {
            return (int)(value * 100);
        }

        /// <summary>
        /// 怒气(19) 未配置时的兜底法力上限。原实现对所有单位硬编码 100，这里保留同样的兜底值，
        /// 但优先读表（表里怒气=19），使改表能够生效。
        /// </summary>
        private const int DefaultMpMax = 100;

        /// <summary>
        /// 法力上限 = 表里怒气(19)；未配置该属性（例如 1101xxx 段怪物只写了 1/2/3/4/5/18）时退回 DefaultMpMax。
        /// </summary>
        private static int ResolveMpMax(float angerFromTable)
        {
            var mpMax = (int)angerFromTable;
            return mpMax > 0 ? mpMax : DefaultMpMax;
        }

        /// <summary>
        /// 局外 → 局内 的属性换算倍率（**唯一入口**，见 `Docs/specs/百分比属性链路修复方案对比.md` 2.5 节）。
        ///
        /// 局外（表内）单位：
        ///  - 百分比类属性（暴击/暴伤/抗暴/命中/闪避/效果命中/效果抵抗/增伤/减伤/治疗/受疗）= **小数比例**（0.05 = 5%）
        ///  - 攻速(6) / 充能效率(27) = 小数比例
        ///  - 攻击间隔(21) = **秒**（如 1.8）
        ///  - 生命/物攻/法攻/物防/法防/怒气 = 原值
        /// 局内单位：千分制（1000 = 100%）；攻击间隔为千分秒（`0.001 × 值` = 秒）。
        /// </summary>
        public static int GetBattleScale(long attr)
        {
            switch (attr)
            {
                case DataCfgHeroProperty.AttackInterval:
                case DataCfgHeroProperty.AtkSpeed:
                case DataCfgHeroProperty.MpRecoverRate:
                    return 1000;
                default:
                    return DataCfgHeroProperty.IsPercentProperty(attr) ? 1000 : 1;
            }
        }

        /// <summary>把一个局外属性值换算成局内值（生命/攻防为原值，百分比类与攻速/攻击间隔为千分制）。</summary>
        public static int ToBattleValue(long attr, float outOfBattleValue)
        {
            return (int)(outOfBattleValue * GetBattleScale(attr));
        }



        #region P10Ext 分块
        public static List<BattleSkillSelectionItem> GetSkillSelectionItemByLevel( 
            FsBattleLogic battle, 
            List<BattleSkillSelectionLevelItem> skillSelectionLevelItems ,
            int randSeed,
            bool IsBuff = false )
        {
            var selectCount = Cfg.Ins.Battle.GetSkillSelectionCount();
            var skillSelectionItems = new List<BattleSkillSelectionItem>();
            var allAvailableSkillSelectionDatas = IsBuff? battle.DataService.GetAvailableSkillSelectionBuffDatas(battle) 
            : battle.DataService.GetAvailableSkillSelectionDatas(battle);

            // 使用传入的 randSeed 初始化随机数生成器，保证可复现
            var random = new System.Random(randSeed);
            
            // 已选中的 SkillSelectionData 的唯一标识集合（防止重复）
            var selectedKeys = new HashSet<string>();

            // 收集所有需要的等级
            var requiredLevels = skillSelectionLevelItems.Select(item => item.Level).Distinct().ToList();

            // 构建候选技能池，包含所有需要等级的可用技能
            var allCandidates = new List<(SkillSelectionDataWithUnit Data, int Weight)>();
            foreach (var levelItem in skillSelectionLevelItems)
            {
                var level = levelItem.Level;
                var weight = levelItem.Weight;
                
                // 筛选出当前等级、且未被选过的技能
                var levelCandidates = allAvailableSkillSelectionDatas
                    .Where(data => (int)data.SSData.Level == level && !selectedKeys.Contains(data.SSData.Key))
                    .ToList();

                // 将当前等级的技能添加到总候选池
                foreach (var data in levelCandidates)
                {
                    allCandidates.Add((data, weight));
                }
            }

            int id = 1;

            // 如果没有候选技能，返回空列表
            if (allCandidates.Count == 0)
            {
                return skillSelectionItems;
            }

            // 根据权重选择技能
            // 计算总权重
            int totalWeight = allCandidates.Sum(item => item.Weight);
            if (totalWeight <= 0)
            {
                // 如果总权重为0，随机选择与需要等级数量相同的技能
                var shuffledCandidates = allCandidates.OrderBy(x => random.Next()).ToList();
                
                for (int i = 0; i < selectCount; i++)
                {
                    var (data, weight) = shuffledCandidates[i];
                    if (!selectedKeys.Contains(data.SSData.Key))
                    {
                        selectedKeys.Add(data.SSData.Key);
                        var item = new BattleSkillSelectionItem
                        {
                            Id = id++,
                            SkillSelectionKey = data.SSData.Key,
                            characterId = data.unitId,
                            Weight = weight
                        };
                        skillSelectionItems.Add(item);
                    }
                }
            }
            else
            {
                
                for (int i = 0; i < selectCount; i++)
                {
                    if (allCandidates.Count == 0)
                        break;
                    
                    // 计算当前总权重
                    totalWeight = allCandidates.Sum(item => item.Weight);
                    if (totalWeight <= 0)
                        break;
                    
                    // 根据权重随机选择
                    int randomValue = random.Next(totalWeight);
                   
                    int currentWeight = 0;
                    int selectedIndex = -1;
                    
                    for (int j = 0; j < allCandidates.Count; j++)
                    {
                        currentWeight += allCandidates[j].Weight;
                        if (randomValue < currentWeight)
                        {
                            selectedIndex = j;
                            break;
                        }
                    }
                    
                    if (selectedIndex >= 0)
                    {
                        var (selectedData, weight) = allCandidates[selectedIndex];
                        
                        // 记录已选
                        selectedKeys.Add(selectedData.SSData.Key);
                        
                        // 构造 BattleSkillSelectionItem
                        var item = new BattleSkillSelectionItem
                        {
                            Id = id++,
                            SkillSelectionKey = selectedData.SSData.Key,
                            characterId = selectedData.unitId,
                            Weight = weight
                        };
                        
                        skillSelectionItems.Add(item);
                        
                        // 从候选池中移除已选择的技能
                        allCandidates.RemoveAt(selectedIndex);
                    }
                }
            }

            return skillSelectionItems;
        }


         /// <summary>
        /// 统计本局每个英雄已经被玩家选择了多少次。
        /// </summary>
        private static Dictionary<string, int> CalculateCharacterSelectionCounts(FsBattleLogic battle)
        {
            var counts = new Dictionary<string, int>();
            var aliveUnits = new List<FsUnitLogic>();
            battle.EntityService.CollectAlivePlayerUnits(aliveUnits);

            foreach (var unit in aliveUnits)
            {
                if (unit.IsLive()) counts[unit.Data.Id] = 0;
            }

            var selectedSkillKeys = battle.GetSelectedSkillKeys();
            if (selectedSkillKeys == null) return counts;

            foreach (var skillKey in selectedSkillKeys)
            {
                var ssData = battle.DataService.GetSkillSelectionData(skillKey);
                if (ssData == null || string.IsNullOrEmpty(ssData.UnitRef) || !counts.ContainsKey(ssData.UnitRef)) continue;

                counts[ssData.UnitRef]++;
            }

            return counts;
        }

        /// <summary>
        /// 英雄培养权重。
        /// 0次仍然保留转向机会；1~3次快速提高；后续逐渐封顶，防止单英雄无限滚雪球。
        /// </summary>
        private static int GetCharacterWeightBySelectionCount(int selectedCount)
        {
            if (selectedCount <= 0) return 70;
            if (selectedCount == 1) return 130;
            if (selectedCount == 2) return 170;
            if (selectedCount == 3) return 195;
            return 210;
        }

        /// <summary>
        /// 根据玩家本局选择行为计算英雄权重。
        /// 不再按卡牌稀有度累计，避免“只是因为红卡强”被误判为玩家特别想养这个英雄。
        /// </summary>
        private static Dictionary<string, int> CalculateCharacterWeights(FsBattleLogic battle)
        {
            var weights = new Dictionary<string, int>();
            var selectionCounts = CalculateCharacterSelectionCounts(battle);
            var aliveUnits = new List<FsUnitLogic>();
            battle.EntityService.CollectAlivePlayerUnits(aliveUnits);

            foreach (var unit in aliveUnits)
            {
                if (!unit.IsLive()) continue;

                // 新版：不再只看“选了几次”。
                // 意图分数同时考虑主动偏好、展示后选择率、最近选择；曝光债避免重点英雄长期消失。
                int intentScore = battle.GetSkillSelectionIntentScore(unit.Data.Id);
                int offerDebt = battle.GetSkillSelectionOfferDebtScore(unit.Data.Id);
                weights[unit.Data.Id] = Mathf.Max(1, intentScore + offerDebt);
            }

            return weights;
        }

        /// <summary>
        /// 判断某英雄本局是否已经拿到过一个核心NEW。
        /// </summary>
        private static bool HasSelectedCoreSkillForCharacter(FsBattleLogic battle, string characterId)
        {
            if (battle == null || string.IsNullOrEmpty(characterId)) return false;

            var selectedSkillKeys = battle.GetSelectedSkillKeys();
            if (selectedSkillKeys == null) return false;

            foreach (var skillKey in selectedSkillKeys)
            {
                var ssData = battle.DataService.GetSkillSelectionData(skillKey);
                if (ssData == null) continue;

                if (ssData.UnitRef == characterId && ssData.IsBaseSkill) return true;
            }

            return false;
        }

        /// <summary>
        /// 判断是否为大招/被动NEW这种核心能力。
        /// </summary>
        private static bool IsCoreBaseSkillSelection(FsBattleLogic battle, FsUnitLogic unit, SkillSelectionData ssData)
        {
            if (battle == null || unit == null || ssData == null || !ssData.IsBaseSkill) return false;

            var skillKey = ResolveSkillSelectionSkillKey(battle, unit.Data.Id, ssData);
            if (string.IsNullOrEmpty(skillKey)) return false;

            var skillCfg = DataUtility.GetCfg.P10BattleSkillParameterData.Get(skillKey);
            if (skillCfg == null) return false;

            var skillType = (P10BattleSkillType)skillCfg.SkillType;
            return skillType == P10BattleSkillType.Final || P10SkillSourceClassifier.IsPassiveSkillType(skillType);
        }

        /// <summary>
        /// 首轮英雄介绍只认“大招解锁”，不把被动NEW混进首轮。
        /// </summary>
        private static bool IsUltimateBaseSkillSelection(FsBattleLogic battle, FsUnitLogic unit, SkillSelectionData ssData)
        {
            if (battle == null || unit == null || ssData == null || !ssData.IsBaseSkill) return false;

            var skillKey = ResolveSkillSelectionSkillKey(battle, unit.Data.Id, ssData);
            if (string.IsNullOrEmpty(skillKey)) return false;

            var skillCfg = DataUtility.GetCfg.P10BattleSkillParameterData.Get(skillKey);
            if (skillCfg == null) return false;

            return (P10BattleSkillType)skillCfg.SkillType == P10BattleSkillType.Final;
        }

        /// <summary>判断是否为被动NEW。</summary>
        private static bool IsPassiveBaseSkillSelection(FsBattleLogic battle, FsUnitLogic unit, SkillSelectionData ssData)
        {
            if (battle == null || unit == null || ssData == null || !ssData.IsBaseSkill) return false;

            var skillKey = ResolveSkillSelectionSkillKey(battle, unit.Data.Id, ssData);
            if (string.IsNullOrEmpty(skillKey)) return false;

            var skillCfg = DataUtility.GetCfg.P10BattleSkillParameterData.Get(skillKey);
            if (skillCfg == null) return false;

            var type = (P10BattleSkillType)skillCfg.SkillType;
            return P10SkillSourceClassifier.IsPassiveSkillType(type);
        }

        /// <summary>这个英雄本局是否已经真正获得大招。</summary>
        private static bool HasSelectedUltimateForCharacter(FsBattleLogic battle, FsUnitLogic unit)
        {
            if (battle == null || unit == null) return false;
            var selected = battle.GetSelectedSkillKeys();
            if (selected == null) return false;

            foreach (var key in selected)
            {
                var data = battle.DataService.GetSkillSelectionData(key);
                if (data == null || data.UnitRef != unit.Data.Id) continue;
                if (IsUltimateBaseSkillSelection(battle, unit, data)) return true;
            }
            return false;
        }

        /// <summary>
        /// 成长预算过滤：
        /// 1) 刚拿到一个NEW后，优先验证已有能力，正常情况下暂时不再开第二个NEW；
        /// 2) 被动NEW需要给后续强化留出预算，短局末段会自动收束；
        /// 3) 濒危战局下，真正能救命的NEW允许越过预算限制一次。
        /// </summary>
        private static List<SkillSelectionData> FilterSkillCandidatesByGrowthBudget(
            FsBattleLogic battle,
            FsUnitLogic unit,
            string characterId,
            List<SkillSelectionData> candidates,
            SkillSelectionNeedContext needContext)
        {
            if (candidates == null || candidates.Count == 0)
                return new List<SkillSelectionData>();

            bool awaitingValidation = battle.IsSkillSelectionAwaitingNewAbilityValidation(characterId);
            int heroBudget = battle.GetEstimatedHeroGrowthBudget(characterId, needContext);

            var result = new List<SkillSelectionData>();
            foreach (var candidate in candidates)
            {
                if (!candidate.IsBaseSkill)
                {
                    result.Add(candidate);
                    continue;
                }

                int needScore = SkillSelectionDirectorRules.GetNeedMatchScore(candidate, needContext);
                bool emergencyOverride = needContext != null
                    && needContext.SurvivalPressure >= 3
                    && needScore >= 180;

                // 刚拿到一个新的大招/被动后，至少先完成一次真实强化，再积极推荐下一个NEW。
                if (awaitingValidation && !emergencyOverride)
                    continue;

                if (IsPassiveBaseSkillSelection(battle, unit, candidate))
                {
                    // 预计只剩0~1次该英雄成长机会时，正常情况下不再新开被动。
                    if (heroBudget <= 1 && !emergencyOverride)
                        continue;
                }

                result.Add(candidate);
            }

            return result;
        }

        /// <summary>
        /// 判断英雄当前是否至少还有1张真正合法的技能卡。
        /// 如果技能全部选完，该英雄直接退出随机池。
        /// </summary>
        private static bool HasAnyAvailableSkillForCharacter(FsBattleLogic battle, FsUnitLogic unit, List<SkillSelectionData> unitSkills, List<BattleSkillSelectionItem> selectedThisRound, bool ultimateOnly)
        {
            if (battle == null || unit == null || unitSkills == null || unitSkills.Count == 0) return false;

            foreach (var ssData in unitSkills)
            {
                if (ultimateOnly && !IsUltimateBaseSkillSelection(battle, unit, ssData)) continue;
                if (!IsCardLegalForUnit(battle, unit, ssData, selectedThisRound)) continue;

                return true;
            }

            return false;
        }
        private static bool HasAvailableSkillAtRarity(FsBattleLogic battle, FsUnitLogic unit, List<SkillSelectionData> unitSkills, List<BattleSkillSelectionItem> selectedThisRound, BattleRarity targetRarity)
        {
            if (battle == null || unit == null || unitSkills == null || unitSkills.Count == 0) return false;

            foreach (var ssData in unitSkills)
            {
                if (ssData.IsBaseSkill) continue;
                if (ssData.Rarity != targetRarity) continue;
                if (!IsCardLegalForUnit(battle, unit, ssData, selectedThisRound)) continue;

                return true;
            }

            return false;
        }
        /// <summary>
        /// 收集某张已选卡真正给予角色的技能Key/GroupKey/SS技能Key，用于判断下一张是不是其直接成长后续。
        /// </summary>
        private static void CollectGrantedSkillRefs(FsBattleLogic battle, string characterId, SkillSelectionData selectedData, HashSet<string> refs)
        {
            if (selectedData == null) return;

            if (!string.IsNullOrEmpty(selectedData.Key)) refs.Add(selectedData.Key);

            if (!string.IsNullOrEmpty(selectedData.skillData.SkillKey)) refs.Add(selectedData.skillData.SkillKey);
            if (!string.IsNullOrEmpty(selectedData.skillData.skillRef)) refs.Add(selectedData.skillData.skillRef);

            var resolvedMain = ResolveSkillSelectionSkillKey(battle, characterId, selectedData);
            if (!string.IsNullOrEmpty(resolvedMain)) refs.Add(resolvedMain);

            if (!string.IsNullOrEmpty(selectedData.skillDataSec.SkillKey)) refs.Add(selectedData.skillDataSec.SkillKey);
            if (!string.IsNullOrEmpty(selectedData.skillDataSec.skillRef)) refs.Add(selectedData.skillDataSec.skillRef);

            var resolvedSec = ResolveSkillSelectionSkillKeySec(battle, characterId, selectedData);
            if (!string.IsNullOrEmpty(resolvedSec)) refs.Add(resolvedSec);
        }

        /// <summary>
        /// 当前候选是否直接承接玩家已经选择过的某张卡。
        /// 这就是Build链加权的核心。
        /// </summary>
        private static bool IsBuildChainFollowUp(FsBattleLogic battle, string characterId, SkillSelectionData candidate)
        {
            if (battle == null || candidate == null) return false;

            if (!string.IsNullOrWhiteSpace(candidate.parentSelection) && candidate.parentSelection != "§")
            {
                var parentSelections = candidate.parentSelection.Split('|');

                foreach (var rawKey in parentSelections)
                {
                    var parentKey = rawKey.Trim();
                    if (string.IsNullOrEmpty(parentKey) || parentKey == "§") continue;
                    // 首轮强制大招只代表英雄选择，不把它当成“大招Build”倾向。
                    if (battle.IsSkillSelectionIntroPick(parentKey)) continue;
                    if (battle.HasSelectedSkill(parentKey)) return true;
                }
            }

            if (string.IsNullOrEmpty(candidate.parentSkill)) return false;

            var parents = candidate.parentSkill.Split('|');
            var selectedSkillKeys = battle.GetSelectedSkillKeys();
            if (selectedSkillKeys == null) return false;

            foreach (var selectedKey in selectedSkillKeys)
            {
                // 同上：首轮强制大招不参与技能方向跟随判断。
                if (battle.IsSkillSelectionIntroPick(selectedKey)) continue;

                var selectedData = battle.DataService.GetSkillSelectionData(selectedKey);
                if (selectedData == null || selectedData.UnitRef != characterId) continue;

                var grantedRefs = new HashSet<string>();
                CollectGrantedSkillRefs(battle, characterId, selectedData, grantedRefs);

                foreach (var parent in parents)
                {
                    if (grantedRefs.Contains(parent)) return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 技能不再等概率随机：
        /// 直接承接已有Build的技能明显提高；
        /// 英雄还没建立核心时，NEW有一定优先级；
        /// 但不会强制锁死路线。
        ///
        /// <paramref name="enableUltimatePriority"/>（是否"指定先解锁大招"）：
        ///   true  —— 保留"已投资英雄未拿大招 → 75%优先 / 2次保底"短路，以及大招卡权重倾斜、被动给大招让位。
        ///            默认 true：V1（GetSkillSelectionItemByRarity）路径与 V2 的常规技能池（pool=All）走这条。
        ///   false —— 不再指定大招：大招卡退化为普通 BaseSkill 权重基准，与池内其它可选卡一起参与加权随机，
        ///            即"从所有可以选择解锁的技能里选一个"。V2 的技能解锁池（BaseSkillOnly）/ 角色升级池（SkillAndCoreOnly）走这条。
        /// <paramref name="applyGrowthBudget"/>（是否套用"成长预算"收束）：
        ///   true（默认）—— 常规 Build 节奏：刚拿 NEW 时先验证、被动 NEW 在剩余成长机会不足时剔除、被动权重按预算压制。
        ///   false —— 事件池不做预算收束：否则 3 张解锁卡会被砍到只剩大招那 1 张，导致"永远同一张"。
        /// </summary>
        private static SkillSelectionData WeightedRandomSelectSkill(FsBattleLogic battle, FsUnitLogic unit, string characterId, List<SkillSelectionData> candidates, System.Random random, SkillSelectionNeedContext needContext, bool enableUltimatePriority = true, bool applyGrowthBudget = true)
        {
            if (candidates == null || candidates.Count == 0) return null;

            // [Debug] 入参：进入加权随机前的候选（含成长预算过滤前后数量），用于确认"是不是只有1张牌可选"
            int candidateCountBeforeBudget = candidates.Count;
            string candidateKeysBeforeBudget = string.Join(",", candidates.Select(c => c.Key));

            if (applyGrowthBudget)
            {
                candidates = FilterSkillCandidatesByGrowthBudget(battle, unit, characterId, candidates, needContext);
                if (candidates.Count == 0) return null;
            }
            P10Log($"[SkillSelection][Pick] hero={characterId}, 候选={candidateCountBeforeBudget}张(成长预算过滤前)=[{candidateKeysBeforeBudget}] → {candidates.Count}张(过滤后)=[{string.Join(",", candidates.Select(c => c.Key))}], 大招偏好={enableUltimatePriority}, 成长预算={applyGrowthBudget}");
            if (candidates.Count == 1) return candidates[0];

            bool hasCoreSkill = HasSelectedCoreSkillForCharacter(battle, characterId);
            bool heroEverPicked = battle.HasSkillSelectionHeroEverBeenPicked(characterId);
            bool hasUltimate = HasSelectedUltimateForCharacter(battle, unit);
            bool awaitingValidation = battle.IsSkillSelectionAwaitingNewAbilityValidation(characterId);
            int heroBudget = battle.GetEstimatedHeroGrowthBudget(characterId, needContext);
            var heroStat = battle.GetSkillSelectionHeroStat(characterId);

            // 玩家已经开始投资这个英雄但仍没拿到大招：
            // 第1次投资后，下次该英雄出现大招约75%优先；
            // 累计投资2次仍没大招，则直接保底。
            // [V2] enableUltimatePriority=false 时整段跳过 —— 不再"指定先解锁大招"。
            if (enableUltimatePriority && heroEverPicked && !hasUltimate && !awaitingValidation && heroStat != null)
            {
                var ultimateCandidate = candidates.FirstOrDefault(c => IsUltimateBaseSkillSelection(battle, unit, c));
                if (ultimateCandidate != null)
                {
                    if (heroStat.SelectCount >= 2)
                    {
                        P10Log($"[SkillSelection][UltimateGuarantee] hero={characterId}, picks={heroStat.SelectCount}, skill={ultimateCandidate.Key}");
                        P10Log($"[SkillSelection][Pick] hero={characterId}, 命中【大招保底】(已选{heroStat.SelectCount}次未拿大招) → 直接返回 key={ultimateCandidate.Key}（此分支不经过随机，必然同张）");
                        return ultimateCandidate;
                    }

                    if (heroStat.SelectCount == 1 && random.Next(100) < 75)
                    {
                        P10Log($"[SkillSelection][UltimatePriority] hero={characterId}, picks=1, skill={ultimateCandidate.Key}");
                        P10Log($"[SkillSelection][Pick] hero={characterId}, 命中【大招75%优先】→ 返回 key={ultimateCandidate.Key}（不走加权随机）");
                        return ultimateCandidate;
                    }
                }
            }

            var weightedCandidates = new List<(SkillSelectionData Data, int Weight)>();
            int totalWeight = 0;

            foreach (var candidate in candidates)
            {
                int weight = 100;
                int needScore = SkillSelectionDirectorRules.GetNeedMatchScore(candidate, needContext);

                // 玩家已经沿这条技能链投入越多，后续越应该“顺着给”，但不锁死其它方向。
                if (IsBuildChainFollowUp(battle, characterId, candidate))
                {
                    int depthBonus = heroStat == null ? 0 : Mathf.Clamp(heroStat.BuildPickCount, 0, 4) * 28;
                    weight += 95 + depthBonus;
                }

                // NEW与已有强化分开看：
                // - 大招负责英雄完整性；
                // - 被动负责Build扩展，必须给后续强化留预算；
                // - 刚拿NEW后等待验证时，NEW已经在前面的预算过滤里被压掉。
                // [V2] enableUltimatePriority=false 时"大招"退化为普通 BaseSkill：
                //   既不给大招加权，也不让被动给大招让位 —— 池内所有可选卡回到同一权重基准，纯靠加权随机挑一张。
                if (candidate.IsBaseSkill)
                {
                    bool isUltimateCandidate = IsUltimateBaseSkillSelection(battle, unit, candidate);

                    if (isUltimateCandidate && !enableUltimatePriority)
                    {
                        P10Log($"[SkillSelection][Pick] hero={characterId}, 大招卡按普通权重处理(不再指定大招): key={candidate.Key}");
                        weight += hasCoreSkill ? 10 : 30;
                    }
                    else if (isUltimateCandidate)
                    {
                        if (heroEverPicked && !hasUltimate)
                        {
                            // 已经开始养这个英雄但没大招：第一次投资后大招高优先，第二次投资后上面直接保底。
                            weight += heroStat != null && heroStat.SelectCount >= 1 ? 150 : 70;
                        }
                        else if (!heroEverPicked)
                        {
                            // 陌生英雄的大招只是“探索介绍”的高价值入口，不再100%强制。
                            int offerCount = battle.GetSkillSelectionOfferCount(candidate.Key);
                            if (offerCount <= 0) weight += 55;
                            else weight -= Mathf.Min(70, offerCount * 35);
                        }
                    }
                    else if (IsPassiveBaseSkillSelection(battle, unit, candidate))
                    {
                        // 只在仍保留大招偏好时，被动才让位给大招完整性（V2 事件池取消该让位）。
                        if (enableUltimatePriority && !hasUltimate && heroEverPicked)
                            weight -= 70;

                        // 被动NEW需要留出“解锁后还能再强化”的空间。
                        // [V2] 事件池（applyGrowthBudget=false）不做预算压制：否则被动解锁卡权重被压到 5，
                        //      与"从所有可以选择解锁的技能里选一个"相矛盾。
                        if (applyGrowthBudget)
                        {
                            if (heroBudget <= 1)
                                weight -= 120;
                            else if (heroBudget == 2)
                                weight -= 60;
                            else if (heroBudget == 3)
                                weight -= 20;
                            else
                                weight += 10;
                        }
                    }
                    else
                    {
                        weight += hasCoreSkill ? 10 : 30;
                    }
                }
                else
                {
                    if (!string.IsNullOrEmpty(candidate.parentSkill))
                        weight += 10;

                    // 刚拿一个NEW后的下一次英雄出现，优先给真实强化做验证。
                    if (awaitingValidation)
                        weight += 90;
                }

                // 还没真正选择过这个英雄时，系统处于“认识英雄”的探索阶段：
                // 没展示过的内容加权；已经展示但没选的内容逐渐降权，避免重复塞同一张。
                if (!heroEverPicked)
                {
                    int offerCount = battle.GetSkillSelectionOfferCount(candidate.Key);
                    if (offerCount <= 0)
                        weight += 70;
                    else
                        weight -= Mathf.Min(75, offerCount * 40);
                }

                // 收束期：陌生英雄的新能力降权；已有Build/立即收益优先。
                if (needContext != null && needContext.EstimatedRemainingSkillChoices <= 2)
                {
                    if (!heroEverPicked && candidate.IsBaseSkill)
                        weight -= 90;
                    else if (!candidate.IsBaseSkill)
                        weight += 25;
                }

                // 当前战局需求只做修正，不取代玩家Build。
                weight += needScore;

                weight = Mathf.Max(5, weight);
                weightedCandidates.Add((candidate, weight));
                totalWeight += weight;
            }

            if (totalWeight <= 0) return candidates[random.Next(candidates.Count)];

            int roll = random.Next(totalWeight);
            int cumulative = 0;

            // [Debug] 加权随机决策：权重明细 + roll + 命中项（权重差距过大时，同一张卡会长期胜出，看起来"永远一样"）
            P10Log($"[SkillSelection][Pick] hero={characterId}, 走加权随机: totalWeight={totalWeight}, roll={roll}, 权重=[{string.Join(", ", weightedCandidates.Select(w => $"{w.Data.Key}:{w.Weight}"))}]");

            foreach (var item in weightedCandidates)
            {
                cumulative += item.Weight;
                if (roll < cumulative)
                    return item.Data;
            }

            return weightedCandidates[weightedCandidates.Count - 1].Data;
        }

        /// <summary>
        /// 加权随机选择角色
        /// </summary>
        /// <param name="weights">角色权重字典</param>
        /// <param name="random">随机数生成器</param>
        /// <returns>选中的角色 ID</returns>
        private static string WeightedRandomSelectCharacter(
            Dictionary<string, int> weights,
            System.Random random)
        {
            if (weights.Count == 0)
                return null;

            // 计算总权重
            int totalWeight = 0;
            foreach (var w in weights.Values)
            {
                totalWeight += w;
            }

            if (totalWeight <= 0)
            {
                // 降级：随机返回一个存活角色
                var keys = weights.Keys.ToList();
                return keys.Count > 0 ? keys[random.Next(keys.Count)] : null;
            }

            // 加权随机选择
            int roll = random.Next(totalWeight);
            int cumulative = 0;
            foreach (var kvp in weights)
            {
                cumulative += kvp.Value;
                if (roll < cumulative)
                {
                    return kvp.Key;
                }
            }

            // 兜底返回第一个
            return weights.Keys.First();
        }


        /// <summary>
        /// 一张卡对某单位是否合法：已选过 / 本轮已出 / 前置技能 / 前置选择 / 与已有技能重复 / 星级解锁 / 冲突技能。
        /// 所有"按单位出卡"的路径都应走这里，避免新增规则漏接线。
        /// </summary>
        private static bool IsCardLegalForUnit(
            FsBattleLogic battle,
            FsUnitLogic unit,
            SkillSelectionData ssData,
            List<BattleSkillSelectionItem> selectedThisRound)
        {
            if (battle == null || unit == null || ssData == null) return false;
            if (battle.HasSelectedSkill(ssData.Key)) return false;
            if (selectedThisRound != null && selectedThisRound.Any(x => x.SkillSelectionKey == ssData.Key)) return false;
            if (!unit.HasParentSkill(battle, ssData)) return false;
            if (!HasParentSelection(battle, ssData)) return false;
            if (unit.HasDuplicatedSkill(battle, ssData)) return false;
            if (!IsSkillSelectionUnlockedByStar(battle, unit, ssData)) return false;
            if (HasConflictSkillPicked(battle, unit, ssData)) return false;
            return true;
        }

        /// <summary>
        /// 冲突技能判定：该卡 ConflitSkill（表列）中任一条已被"本卡归属单位"挑选过 → 该卡不可选。
        /// 匹配口径兼容两类 Key（表里两种都可能填）：
        ///   1) SkillSelection 表 Key（SEL_/SEL2_/SEL3_*）—— 与已选卡 Key 直接比对；
        ///   2) 技能 Key / GroupKey（SKI_*）—— 与已选卡"实际授予的引用"比对（复用 CollectGrantedSkillRefs）。
        /// 未配置 ConflitSkill 时恒 false（当前表内该列全空 ⇒ 行为与改动前一致）。
        /// </summary>
        private static bool HasConflictSkillPicked(FsBattleLogic battle, FsUnitLogic unit, SkillSelectionData ssData)
        {
            if (battle == null || unit == null || ssData == null) return false;

            var conflitRefs = ssData.ConflitSkillRefs;
            if (conflitRefs == null || conflitRefs.Length == 0) return false;

            // 注意：不要用 battle.HasSelectedSkill 判断"是否已选"——它在集合为 null 时返回 true（FsBattleLogic.cs 的 ?? true 兜底），
            // 会把初始化前的所有卡都判成冲突。这里统一用空安全的 GetSelectedSkillKeys()。
            var selectedKeys = battle.GetSelectedSkillKeys();
            if (selectedKeys == null || selectedKeys.Count == 0) return false;

            var characterId = unit.Data != null ? unit.Data.Id : null;

            // 候选 token 归一化：表 Key 不带 SS_ 前缀，SS_ 前缀只存在于 SS_SkillData.SkillKey，故做双向容错。
            var tokens = new HashSet<string>();
            for (int i = 0; i < conflitRefs.Length; i++)
            {
                var token = conflitRefs[i];
                if (string.IsNullOrEmpty(token)) continue;

                tokens.Add(token);
                tokens.Add(SS_SkillData.ParseToSkillSelectionKey(token));
                if (token.StartsWith("SS_"))
                {
                    var stripped = token.Substring(3);
                    if (!string.IsNullOrEmpty(stripped)) tokens.Add(stripped);
                }
            }
            if (tokens.Count == 0) return false;

            var grantedRefs = new HashSet<string>();

            foreach (var pickedKey in selectedKeys)
            {
                if (string.IsNullOrEmpty(pickedKey)) continue;

                var pickedData = battle.DataService.GetSkillSelectionData(pickedKey);

                // 作用域收敛：只看该单位自己的卡；全队 / 团队卡（ALL_PLAYER / TEAM）也算在它身上。
                if (pickedData != null && !string.IsNullOrEmpty(pickedData.UnitRef)
                    && pickedData.UnitRef != characterId
                    && pickedData.UnitRef != SkillSelectionData.AllPlayer
                    && pickedData.UnitRef != SkillSelectionData.Team)
                    continue;

                if (tokens.Contains(pickedKey))
                {
                    LogConflictSkillHit(unit, ssData, pickedKey, pickedKey, pickedData);
                    return true;
                }

                grantedRefs.Clear();
                CollectGrantedSkillRefs(battle, characterId, pickedData, grantedRefs);

                foreach (var granted in grantedRefs)
                {
                    if (string.IsNullOrEmpty(granted)) continue;
                    if (!tokens.Contains(granted) && !tokens.Contains(SS_SkillData.ParseToSkillSelectionKey(granted))) continue;

                    LogConflictSkillHit(unit, ssData, granted, pickedKey, pickedData);
                    return true;
                }
            }

            return false;
        }

        private static void LogConflictSkillHit(
            FsUnitLogic unit, SkillSelectionData ssData, string token, string pickedKey, SkillSelectionData pickedData)
        {
            var owner = pickedData != null && !string.IsNullOrEmpty(pickedData.UnitRef) ? pickedData.UnitRef : "<未知>";
            P10Log(
                $"[SkillSelection][Conflict] hero={unit.Data?.Id}, card={ssData.Key}, token={token}, " +
                $"已被 picked={pickedKey}(UnitRef={owner}) 占据 → 本卡不可选");
        }

        /// <summary>
        /// 按缓存顺序保留合法的个人技能卡，供英雄规划和两个出卡入口复用。
        /// 传入需求快照时额外检查成长预算；稀有度和首轮规则仍由调用方决定。
        /// </summary>
        private static List<SkillSelectionData> GetLegalSkillCandidatesForCharacter(
            FsBattleLogic battle,
            FsUnitLogic unit,
            List<SkillSelectionData> unitSkills,
            List<BattleSkillSelectionItem> selectedThisRound,
            SkillSelectionNeedContext needContext = null)
        {
            if (battle == null || unit == null || unitSkills == null)
                return new List<SkillSelectionData>();

            var legal = unitSkills.Where(ssData => IsCardLegalForUnit(battle, unit, ssData, selectedThisRound)).ToList();

            if (needContext != null)
                legal = FilterSkillCandidatesByGrowthBudget(battle, unit, unit.Data.Id, legal, needContext);

            return legal;
        }

        private static int GetHeroNeedMatchScore(
            FsBattleLogic battle,
            string characterId,
            Dictionary<string, List<SkillSelectionData>> cacheByUnitId,
            List<BattleSkillSelectionItem> selectedThisRound,
            SkillSelectionNeedContext needContext)
        {
            var unit = battle.EntityService.FindUnitByCharacterId(characterId);
            if (unit == null || !cacheByUnitId.TryGetValue(characterId, out var unitSkills)) return 0;

            var legal = GetLegalSkillCandidatesForCharacter(battle, unit, unitSkills, selectedThisRound, needContext);
            if (legal.Count == 0) return 0;

            int best = 0;
            foreach (var skill in legal)
                best = Mathf.Max(best, SkillSelectionDirectorRules.GetNeedMatchScore(skill, needContext));
            return best;
        }

        private static string WeightedPickCharacterFromScores(
            Dictionary<string, int> scores,
            System.Random random)
        {
            if (scores == null || scores.Count == 0) return null;
            int total = scores.Values.Sum(v => Mathf.Max(1, v));
            int roll = random.Next(total);
            int acc = 0;
            foreach (var kv in scores)
            {
                acc += Mathf.Max(1, kv.Value);
                if (roll < acc) return kv.Key;
            }
            return scores.Keys.First();
        }

        /// <summary>
        /// 非首轮先一次性规划本轮3个不同英雄，再分别从每个英雄内部选1张技能。
        /// 这样才能完整处理 2/2/2、3/3/3、4人并列、双核、均养等情况，
        /// 而不是“选一个Option再随机一次英雄”导致重点英雄互相挤掉。
        /// </summary>
        private static List<string> PlanSkillSelectionCharacters(
            FsBattleLogic battle,
            Dictionary<string, List<SkillSelectionData>> cacheByUnitId,
            List<BattleSkillSelectionItem> alreadySelectedThisRound,
            int needCount,
            System.Random random,
            SkillSelectionNeedContext needContext,
            out Dictionary<string, SkillSelectionOfferReason> reasonByCharacter)
        {
            reasonByCharacter = new Dictionary<string, SkillSelectionOfferReason>();
            var result = new List<string>();
            if (needCount <= 0) return result;

            var used = new HashSet<string>(alreadySelectedThisRound
                .Where(x => !string.IsNullOrEmpty(x.characterId) && x.characterId != SkillSelectionData.AllPlayer)
                .Select(x => x.characterId));

            var alive = new List<FsUnitLogic>();
            battle.EntityService.CollectAlivePlayerUnits(alive);

            var validIds = new List<string>();
            foreach (var unit in alive)
            {
                var id = unit.Data.Id;
                if (used.Contains(id)) continue;
                if (!cacheByUnitId.TryGetValue(id, out var unitSkills) || unitSkills.Count == 0) continue;
                if (GetLegalSkillCandidatesForCharacter(battle, unit, unitSkills, alreadySelectedThisRound, needContext).Count == 0) continue;
                validIds.Add(id);
            }

            if (validIds.Count == 0) return result;

            // 第一优先级：回应玩家上一轮刚做出的选择。
            // 只要这个英雄还有合法成长牌，下一轮至少给它一个继续成长的机会。
            var recentPicked = battle.GetRecentSkillSelectionPickedHeroes();
            if (recentPicked != null)
            {
                for (int i = recentPicked.Count - 1; i >= 0; i--)
                {
                    var recentId = recentPicked[i];
                    if (!validIds.Contains(recentId)) continue;

                    result.Add(recentId);
                    reasonByCharacter[recentId] = SkillSelectionOfferReason.Focus;
                    break;
                }
            }

            var focusIds = battle.GetSkillSelectionFocusHeroIds(validIds)
                .Where(id => !result.Contains(id))
                .ToList();

            // 重点组<=剩余槽位：全部保护；重点组更多时按“曝光债优先、意图其次”公平轮换。
            if (focusIds.Count > 0)
            {
                IEnumerable<string> orderedFocus;
                if (focusIds.Count <= needCount)
                {
                    orderedFocus = focusIds.OrderBy(_ => random.Next());
                }
                else
                {
                    orderedFocus = focusIds
                        .OrderByDescending(id => battle.GetSkillSelectionOfferDebtScore(id))
                        .ThenByDescending(id => battle.GetSkillSelectionIntentScore(id))
                        .ThenBy(_ => random.Next())
                        .Take(needCount);
                }

                foreach (var id in orderedFocus)
                {
                    if (result.Count >= needCount) break;
                    result.Add(id);
                    reasonByCharacter[id] = SkillSelectionOfferReason.Focus;
                }
            }

            // 剩余开放位：玩家意图 + 曝光债 + 当前战局需求共同竞争。
            while (result.Count < needCount)
            {
                var pool = validIds.Where(id => !result.Contains(id)).ToList();
                if (pool.Count == 0) break;

                var scores = new Dictionary<string, int>();
                foreach (var id in pool)
                {
                    int intent = battle.GetSkillSelectionIntentScore(id);
                    int debt = battle.GetSkillSelectionOfferDebtScore(id);
                    int need = GetHeroNeedMatchScore(battle, id, cacheByUnitId, alreadySelectedThisRound, needContext);
                    int stage = battle.GetSkillSelectionStageHeroScoreAdjustment(id, needContext);
                    scores[id] = Mathf.Max(1, intent + debt + need + stage);
                }

                var pick = WeightedPickCharacterFromScores(scores, random);
                if (string.IsNullOrEmpty(pick)) break;
                result.Add(pick);

                int needScore = GetHeroNeedMatchScore(battle, pick, cacheByUnitId, alreadySelectedThisRound, needContext);
                reasonByCharacter[pick] = needContext.SurvivalPressure >= 2 && needScore >= 90
                    ? SkillSelectionOfferReason.Need
                    : SkillSelectionOfferReason.Explore;
            }

            // 濒危时允许“战局需求”最多改写1个位置。
            // 前提：当前3人都没有靠谱的生存解，而外部英雄确实有强生存解。
            if (needContext.SurvivalPressure >= 3 && result.Count > 0)
            {
                int currentBestNeed = result.Max(id => GetHeroNeedMatchScore(battle, id, cacheByUnitId, alreadySelectedThisRound, needContext));
                if (currentBestNeed < 90)
                {
                    var emergencyCandidates = validIds
                        .Where(id => !result.Contains(id))
                        .Select(id => new
                        {
                            Id = id,
                            Need = GetHeroNeedMatchScore(battle, id, cacheByUnitId, alreadySelectedThisRound, needContext)
                        })
                        .Where(x => x.Need >= 180)
                        .OrderByDescending(x => x.Need)
                        .ThenByDescending(x => battle.GetSkillSelectionIntentScore(x.Id))
                        .ToList();

                    if (emergencyCandidates.Count > 0)
                    {
                        string emergencyId = emergencyCandidates[0].Id;
                        // 替换当前计划里“意图最弱且战局价值最低”的一个位置。
                        string replaceId = result
                            .OrderBy(id => battle.GetSkillSelectionIntentScore(id) +
                                           GetHeroNeedMatchScore(battle, id, cacheByUnitId, alreadySelectedThisRound, needContext))
                            .First();

                        int idx = result.IndexOf(replaceId);
                        if (idx >= 0)
                        {
                            result[idx] = emergencyId;
                            reasonByCharacter.Remove(replaceId);
                            reasonByCharacter[emergencyId] = SkillSelectionOfferReason.EmergencyNeed;
                        }
                    }
                }
            }

            return result.Distinct().Take(needCount).ToList();
        }

        /// <summary>
        /// EditorJD 自定义 SSKey 解析：查数据表，未配置则 Warning 跳过。
        /// 注意：DataTable 的 SkillSelectionData.Key 不带 SS_ 前缀（如 SEL_green_atk_4 / CSL_Crit_LuckyFavor），
        /// SS_ 前缀只属于 SS_SkillData.SkillKey 内部技能 key；用户误填 SS_ 前缀时去掉前缀再查一次。
        /// </summary>
        private static SkillSelectionData TryResolveCustomSelectionData(FsBattleLogic battle, string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            var data = battle.DataService.GetSkillSelectionData(key);
            if (data == null && key.StartsWith("SS_"))
                data = battle.DataService.GetSkillSelectionData(key.Substring(3));
            if (data == null)
                UnityEngine.Debug.LogWarning($"[EditorJD-CustomSS] 未找到自定义SSKey: {key}");
            return data;
        }

        /// <summary>
        /// EditorJD 自定义 SkillSelection key 的目标单位：
        /// Team/TeamProperty 型 → 全员；UnitRef 指向存活单位 → 该单位；兜底全员
        /// </summary>
        private static string ResolveCustomSkillCharacterId(FsBattleLogic battle, SkillSelectionData data)
        {
            if (data.SSType == SkillSelectionType.TeamPropertySkill
                || data.SSType == SkillSelectionType.TeamPropertyUpgrade)
                return SkillSelectionData.AllPlayer;
            if (!string.IsNullOrEmpty(data.UnitRef)
                && battle.EntityService.FindUnitByCharacterId(data.UnitRef) != null)
                return data.UnitRef;
            return SkillSelectionData.AllPlayer;
        }


        public static List<BattleSkillSelectionItem> GetSkillSelectionItemByRarity(FsBattleLogic battle,int rarityLevel,int randSeed,int[] luckUpgrade,int layer = -1)
        {
            var selectCount = Cfg.Ins.Battle.GetSkillSelectionCount();

            if (selectCount != luckUpgrade.Length)
            {
                UnityEngine.Debug.LogError($"[SkillSelection] selectCount {selectCount} != luckUpgrade.Length {luckUpgrade.Length}");
                return new List<BattleSkillSelectionItem>();
            }

            var skillSelectionItems = new List<BattleSkillSelectionItem>();
            var random = new System.Random(randSeed);
            var id = 0;

            var selectedCharacterCountThisRound = new Dictionary<string, int>();
            var offerReasonByCharacter = new Dictionary<string, SkillSelectionOfferReason>();

            var selectedSkillKeysBeforeThisRound = battle.GetSelectedSkillKeys();
            bool isFirstSkillSelectionRound = selectedSkillKeysBeforeThisRound == null || !selectedSkillKeysBeforeThisRound.Any();

            // 产品规则：第一次技能三选一是“选英雄入口”。
            // 正常流程下3个位置全部必须来自3个不同英雄的大招解锁NEW。
            // 首轮大招被选中只记英雄偏好，不记作“大招Build方向”。

            // EditorJD自定义配置保持原Debug语义。
            var customKeys = battle.StartData?.CustomSkillSelectionKeys;
            int optionIdx = 0;

            if (customKeys != null)
            {
                foreach (var rawKey in customKeys)
                {
                    if (optionIdx >= selectCount) break;

                    var data = TryResolveCustomSelectionData(battle, rawKey);
                    if (data == null) continue;

                    var customCharacterId = ResolveCustomSkillCharacterId(battle, data);

                    skillSelectionItems.Add(new BattleSkillSelectionItem
                    {
                        Id = id++,
                        SkillSelectionKey = data.Key,
                        characterId = customCharacterId,
                        Weight = 1,
                        SkillLogicType = (int)data.LogicType,
                    });

                    if (!string.IsNullOrEmpty(customCharacterId) && customCharacterId != SkillSelectionData.AllPlayer)
                    {
                        if (!selectedCharacterCountThisRound.ContainsKey(customCharacterId)) selectedCharacterCountThisRound[customCharacterId] = 0;
                        selectedCharacterCountThisRound[customCharacterId]++;
                        offerReasonByCharacter[customCharacterId] = SkillSelectionOfferReason.DebugCustom;
                    }

                    optionIdx++;
                }
            }

            var cacheByUnitId = battle.GetSkillSelectionCacheByUnitId();

            // 按层筛选：layer != -1 时每单位只保留选项行 Layer 相等的技能（-1 = 不筛选）
            if (layer != -1)
            {
                cacheByUnitId = cacheByUnitId.ToDictionary(
                    kv => kv.Key,
                    kv => kv.Value.Where(s => s.Layer == layer).ToList());
            }

            // 每轮只计算一次战局需求。非首轮先规划3个不同英雄，再各自抽1张技能。
            var needContext = battle.BuildSkillSelectionNeedContext(updateSnapshot: false);
            int directorPlanStartOptionIdx = optionIdx;
            List<string> plannedCharacterIds = null;
            if (!isFirstSkillSelectionRound && optionIdx < selectCount)
            {
                plannedCharacterIds = PlanSkillSelectionCharacters(
                    battle,
                    cacheByUnitId,
                    skillSelectionItems,
                    selectCount - optionIdx,
                    random,
                    needContext,
                    out var plannedReasons);

                foreach (var kv in plannedReasons)
                    offerReasonByCharacter[kv.Key] = kv.Value;

                P10Log($"[SkillSelectionDirector] Need={needContext}, Planned={string.Join(",", plannedCharacterIds)}");
            }

            for (; optionIdx < luckUpgrade.Length; optionIdx++)
            {
                var upgradeLevel = luckUpgrade[optionIdx];
                var actualRarity = Mathf.Clamp(rarityLevel + upgradeLevel, 1, (int)BattleRarity.Mythic);
                var targetRarity = (BattleRarity)actualRarity;

                bool requireUltimateForThisOption = isFirstSkillSelectionRound;
                bool ultimateRequirementRelaxed = false;

                BattleSkillSelectionItem selectedItem = null;

                // 注意：这里必须每一个Option重新创建。
                // 某英雄第一张位置暂时不可用，不代表下一张位置也永远不能出现。
                var excludedCharacters = new HashSet<string>();

                while (selectedItem == null)
                {
                    bool ultimateOnly = requireUltimateForThisOption && !ultimateRequirementRelaxed;
                    bool hasLuckUpgrade = upgradeLevel > 0;

                    string forcedPlannedCharacterId = null;
                    if (!isFirstSkillSelectionRound && plannedCharacterIds != null)
                    {
                        int planIndex = optionIdx - directorPlanStartOptionIdx;
                        if (planIndex >= 0 && planIndex < plannedCharacterIds.Count)
                            forcedPlannedCharacterId = plannedCharacterIds[planIndex];
                    }

                    var allCharacterWeights = CalculateCharacterWeights(battle);
                    var characterWeights = new Dictionary<string, int>();

                    foreach (var kv in allCharacterWeights)
                    {
                        if (!string.IsNullOrEmpty(forcedPlannedCharacterId) && kv.Key != forcedPlannedCharacterId) continue;
                        if (excludedCharacters.Contains(kv.Key)) continue;

                        var unit = battle.EntityService.FindUnitByCharacterId(kv.Key);
                        if (unit == null) continue;

                        if (!cacheByUnitId.TryGetValue(kv.Key, out var unitSkills) || unitSkills.Count == 0) continue;

                        // 技能已经全部选完的英雄，直接不进入英雄随机池。
                        if (!HasAnyAvailableSkillForCharacter(battle, unit, unitSkills, skillSelectionItems, ultimateOnly)) continue;

                        int appearedCount = selectedCharacterCountThisRound.TryGetValue(kv.Key, out var count) ? count : 0;

                        // 产品规则：技能三选一始终是3个不同英雄。
                        if (appearedCount >= 1) continue;

                        int weight = kv.Value;

                        // 首轮没有历史意图，仍走基础权重；非首轮若是Director规划英雄，这里只保留该英雄。
                        characterWeights[kv.Key] = weight;
                    }
                    if (hasLuckUpgrade && !ultimateOnly && characterWeights.Count > 0 && string.IsNullOrEmpty(forcedPlannedCharacterId))
                    {
                        var luckyCharacterWeights = characterWeights.Where(kv =>
                        {
                            var unit = battle.EntityService.FindUnitByCharacterId(kv.Key);
                            if (unit == null) return false;

                            if (!cacheByUnitId.TryGetValue(kv.Key, out var unitSkills) || unitSkills.Count == 0) return false;

                            return HasAvailableSkillAtRarity(battle, unit, unitSkills, skillSelectionItems, targetRarity);
                        }).ToDictionary(kv => kv.Key, kv => kv.Value);

                        if (luckyCharacterWeights.Count > 0)
                        {
                            characterWeights = luckyCharacterWeights;
                            P10Log($"[SkillSelection] Lucky rarity {targetRarity} available characters={string.Join(",", characterWeights.Keys)}");
                        }
                    }
                    // 首轮正常应该能凑出3个不同英雄的大招NEW。
                    // 如果配置/星级前置导致确实不足，保留软降级，避免界面直接少卡，并打印明确日志排查配置。
                    if (characterWeights.Count == 0 && ultimateOnly)
                    {
                        ultimateRequirementRelaxed = true;
                        excludedCharacters.Clear();
                        UnityEngine.Debug.LogWarning($"[SkillSelection][FirstRoundUltimate] Ultimate requirement relaxed for option {optionIdx}. 请检查当前上阵英雄的大招解锁Selection/星级前置。");
                        continue;
                    }

                    // 不再放宽到同英雄重复。若合法英雄不足3个，后面走Default兜底；
                    // 正式产品如果要求“任何情况下都必须3个英雄头像”，建议给每个英雄增加一张可重复的通用成长兜底卡。

                    // 所有英雄真的没有合法技能后才走default。
                    if (characterWeights.Count == 0)
                    {
                        UnityEngine.Debug.LogWarning($"[SkillSelection] No hero skills available, falling back to default for option {optionIdx}");

                        // 降级池同样按层过滤（层内无 Default 卡则不跨层硬凑，保持既有少卡语义）
                        var defaultSkills = battle.GetDefaultSkillsByRarity(targetRarity)
                            .Where(s => layer == -1 || s.Layer == layer)
                            .ToList();

                        if (defaultSkills.Count > 0)
                        {
                            var selectedDefaultSkillData = defaultSkills[random.Next(defaultSkills.Count)];

                            selectedItem = new BattleSkillSelectionItem
                            {
                                Id = id++,
                                SkillSelectionKey = selectedDefaultSkillData.Key,
                                characterId = "",
                                Weight = 1,
                                SkillLogicType = 0,
                            };
                        }

                        break;
                    }

                    var selectedCharacterId = !string.IsNullOrEmpty(forcedPlannedCharacterId)
                        ? forcedPlannedCharacterId
                        : WeightedRandomSelectCharacter(characterWeights, random);
                    var selectedUnit = battle.EntityService.FindUnitByCharacterId(selectedCharacterId);

                    if (selectedUnit == null)
                    {
                        excludedCharacters.Add(selectedCharacterId);
                        continue;
                    }

                    P10Log($"[SkillSelection] CharacterWeights={string.Join(",", characterWeights.Select(kv => $"{kv.Key}:{kv.Value}"))}, Selected={selectedCharacterId}");

                    if (!cacheByUnitId.TryGetValue(selectedCharacterId, out var selectedUnitSkills) || selectedUnitSkills.Count == 0)
                    {
                        excludedCharacters.Add(selectedCharacterId);
                        continue;
                    }

                    var withParentSkills = GetLegalSkillCandidatesForCharacter(battle, selectedUnit, selectedUnitSkills, skillSelectionItems);

                    // 第一轮三个位置全部只允许“大招解锁NEW”，被动NEW和普通强化都不能混入。
                    if (requireUltimateForThisOption && !ultimateRequirementRelaxed)
                        withParentSkills = withParentSkills.Where(ssData => IsUltimateBaseSkillSelection(battle, selectedUnit, ssData)).ToList();

                    // 第二轮开始才启用成长预算：
                    // NEW之后先验证；被动NEW必须给后续强化留出空间。
                    if (!isFirstSkillSelectionRound)
                        withParentSkills = FilterSkillCandidatesByGrowthBudget(
                            battle, selectedUnit, selectedCharacterId, withParentSkills, needContext);

                    if (withParentSkills.Count == 0)
                    {
                        excludedCharacters.Add(selectedCharacterId);
                        continue;
                    }

                    SkillSelectionData selectedSkillData = null;

                    // 后续不再强制“陌生英雄第一次出现=大招NEW”。
                    // 大招只是探索中的高价值入口；一旦玩家开始投资但仍没大招，才会被明显升权/最终保底。
                    var rarityFiltered = withParentSkills.Where(ssData =>
                    {
                        if (upgradeLevel > 0)
                            return !ssData.IsBaseSkill && ssData.Rarity == targetRarity;

                        bool isBaseSkill = ssData.IsBaseSkill;
                        bool isCorrectRarity = ssData.Rarity == targetRarity;
                        return isBaseSkill || isCorrectRarity;
                    }).ToList();

                    if (rarityFiltered.Count > 0)
                    {
                        selectedSkillData = WeightedRandomSelectSkill(battle, selectedUnit, selectedCharacterId, rarityFiltered, random, needContext);
                    }
                    else
                    {
                        selectedSkillData = WeightedRandomSelectSkill(battle, selectedUnit, selectedCharacterId, withParentSkills, random, needContext);

                        // Lucky不能跨越合法前置。当前英雄没有该目标品质的合法牌时，
                        // 仍然顺着Build给牌，但清掉这个位置的Lucky升级，避免UI显示“幸运却给了低阶/错误方向”。
                        if (upgradeLevel > 0)
                            luckUpgrade[optionIdx] = 0;

                        P10Log($"[SkillSelection] No exact rarity {targetRarity}, fallback weighted skill={selectedSkillData?.name}, luckyCleared={upgradeLevel > 0}");
                    }

                    if (selectedSkillData == null)
                    {
                        excludedCharacters.Add(selectedCharacterId);
                        continue;
                    }

                    selectedItem = new BattleSkillSelectionItem
                    {
                        Id = id++,
                        SkillSelectionKey = selectedSkillData.Key,
                        characterId = selectedCharacterId,
                        Weight = 1,
                        SkillLogicType = (int)selectedSkillData.LogicType,
                    };

                    if (isFirstSkillSelectionRound && IsUltimateBaseSkillSelection(battle, selectedUnit, selectedSkillData))
                        offerReasonByCharacter[selectedCharacterId] = SkillSelectionOfferReason.IntroUltimate;

                    P10Log($"[SkillSelection] Selected character={selectedCharacterId}, skill={selectedSkillData.Key}, buildFollowUp={IsBuildChainFollowUp(battle, selectedCharacterId, selectedSkillData)}");
                }

                if (selectedItem != null)
                {
                    skillSelectionItems.Add(selectedItem);

                    if (!string.IsNullOrEmpty(selectedItem.characterId))
                    {
                        if (!selectedCharacterCountThisRound.ContainsKey(selectedItem.characterId)) selectedCharacterCountThisRound[selectedItem.characterId] = 0;
                        selectedCharacterCountThisRound[selectedItem.characterId]++;
                    }
                }
            }

            // 统一记录真正展示给玩家的英雄/技能，供下一轮“懂我”逻辑使用。
            battle.RecordSkillSelectionOffer(skillSelectionItems, offerReasonByCharacter);

            return skillSelectionItems;
        }

        /// <summary>
        /// 【公用接口 V2 · 升级模式侧与 Stat 事件侧共用】技能三选一候选生成（按角色维度 + 候选池过滤）。
        ///
        /// 与 GetSkillSelectionItemByRarity 共用基础合法性筛选，保留以下入口差异：
        ///  D1. 新增 pool / ignoreRarity 入参；
        ///  D2. cacheByUnitId 增加候选池过滤（与既有 layer 筛选合并为一次拷贝）；
        ///  D3. 去掉「首轮必须大招」硬筛（首轮同样允许池内任意合法卡，含被动 NEW）；
        ///  D4. ignoreRarity 时稀有度不再约束候选（跳过「幸运降稀有度收窄英雄池」、
        ///      rarityFiltered 直接取 withParentSkills、Default 兜底池跨稀有度取）。
        /// 事件池还会关闭成长预算及大招优先权重；选卡入口分别控制这些规则。
        /// </summary>
        public static List<BattleSkillSelectionItem> GetSkillSelectionByCharacterV2(
            FsBattleLogic battle,
            int rarityLevel,
            int randSeed,
            int[] luckUpgrade,
            P10SkillSelectionPool pool,
            bool ignoreRarity,
            int layer = -1,
            string onlyCharacterId = null)
        {
            var selectCount = Cfg.Ins.Battle.GetSkillSelectionCount();

            if (selectCount != luckUpgrade.Length)
            {
                UnityEngine.Debug.LogError($"[SkillSelection] selectCount {selectCount} != luckUpgrade.Length {luckUpgrade.Length}");
                return new List<BattleSkillSelectionItem>();
            }

            // 单角色模式（Combo 11「角色技能升级」）：只从该角色的技能池里出多张卡，
            // 并且允许同一角色连续占多个槽位（否则按“不同英雄”策略最多只能出 1 张）。
            bool singleCharacterMode = !string.IsNullOrEmpty(onlyCharacterId);

            var skillSelectionItems = new List<BattleSkillSelectionItem>();
            var random = new System.Random(randSeed);
            var id = 0;

            var selectedCharacterCountThisRound = new Dictionary<string, int>();
            var offerReasonByCharacter = new Dictionary<string, SkillSelectionOfferReason>();

            var selectedSkillKeysBeforeThisRound = battle.GetSelectedSkillKeys();
            bool isFirstSkillSelectionRound = selectedSkillKeysBeforeThisRound == null || !selectedSkillKeysBeforeThisRound.Any();

            // 产品规则：第一次技能三选一是“选英雄入口”。
            // [V2 差异 D3] 本副本不再要求首轮必为大招NEW：首轮同样允许池内任意合法卡（含被动NEW）；
            // 首轮大招被选中只记英雄偏好，不记作“大招Build方向”。

            // EditorJD自定义配置保持原Debug语义（本副本按既定决策不参与候选池过滤，保持 debug 直通）。
            var customKeys = battle.StartData?.CustomSkillSelectionKeys;
            int optionIdx = 0;

            if (customKeys != null)
            {
                foreach (var rawKey in customKeys)
                {
                    if (optionIdx >= selectCount) break;

                    var data = TryResolveCustomSelectionData(battle, rawKey);
                    if (data == null) continue;

                    var customCharacterId = ResolveCustomSkillCharacterId(battle, data);

                    // 单角色模式只接受该角色的 Debug 自定义卡，避免混入其他角色。
                    if (singleCharacterMode && customCharacterId != onlyCharacterId) continue;

                    skillSelectionItems.Add(new BattleSkillSelectionItem
                    {
                        Id = id++,
                        SkillSelectionKey = data.Key,
                        characterId = customCharacterId,
                        Weight = 1,
                        SkillLogicType = (int)data.LogicType,
                    });

                    if (!string.IsNullOrEmpty(customCharacterId) && customCharacterId != SkillSelectionData.AllPlayer)
                    {
                        if (!selectedCharacterCountThisRound.ContainsKey(customCharacterId)) selectedCharacterCountThisRound[customCharacterId] = 0;
                        selectedCharacterCountThisRound[customCharacterId]++;
                        offerReasonByCharacter[customCharacterId] = SkillSelectionOfferReason.DebugCustom;
                    }

                    optionIdx++;
                }
            }

            var cacheByUnitId = battle.GetSkillSelectionCacheByUnitId();

            // [V2 差异 D2] 按层筛选 + 按候选池筛选（SkillLogicType 语义），合并为一次拷贝：
            // - layer != -1 时每单位只保留选项行 Layer 相等的技能（-1 = 不筛选）
            // - pool != All 时每单位只保留 SkillLogicType 语义匹配的技能（技能解锁 / 角色升级）
            if (layer != -1 || pool != P10SkillSelectionPool.All)
            {
                cacheByUnitId = cacheByUnitId.ToDictionary(
                    kv => kv.Key,
                    kv => kv.Value.Where(s => (layer == -1 || s.Layer == layer)
                                              && MatchesSkillSelectionPool(s, pool)).ToList());
            }
            P10Log($"[SkillSelection][V2] pool={pool}, ignoreRarity={ignoreRarity}, layer={layer}, 过滤后英雄数={cacheByUnitId.Count}, 可用卡数={cacheByUnitId.Sum(kv => kv.Value.Count)}");

            // [V2] 事件池开关（按池判定），两者都是"常规三选一的 Build 节奏"规则，在事件池里会把候选砍到只剩 1 张：
            //   pool == All（常规技能池 / 升级模式三选一）→ 全部保留；
            //   pool == BaseSkillOnly（技能解锁）/ SkillAndCoreOnly（角色升级）→ 不指定大招、不做成长预算收束，
            //      池内所有可选择解锁的卡一起参与加权随机（"所有可以选择的解锁技能里选一个"）。
            bool isEventPool = pool != P10SkillSelectionPool.All;
            bool enableUltimatePriority = !isEventPool;
            bool applyGrowthBudget = !isEventPool;
            P10Log($"[SkillSelection][V2] 事件池={isEventPool}, 大招偏好(enableUltimatePriority)={enableUltimatePriority}, 成长预算(applyGrowthBudget)={applyGrowthBudget}（pool={pool}）");

            // 每轮只计算一次战局需求。非首轮先规划3个不同英雄，再各自抽1张技能。
            var needContext = battle.BuildSkillSelectionNeedContext(updateSnapshot: false);
            int directorPlanStartOptionIdx = optionIdx;
            List<string> plannedCharacterIds = null;
            if (!isFirstSkillSelectionRound && optionIdx < selectCount && !singleCharacterMode)
            {
                plannedCharacterIds = PlanSkillSelectionCharacters(
                    battle,
                    cacheByUnitId,
                    skillSelectionItems,
                    selectCount - optionIdx,
                    random,
                    needContext,
                    out var plannedReasons);

                foreach (var kv in plannedReasons)
                    offerReasonByCharacter[kv.Key] = kv.Value;

                P10Log($"[SkillSelectionDirector] Need={needContext}, Planned={string.Join(",", plannedCharacterIds)}");
            }

            for (; optionIdx < luckUpgrade.Length; optionIdx++)
            {
                var upgradeLevel = luckUpgrade[optionIdx];
                var actualRarity = Mathf.Clamp(rarityLevel + upgradeLevel, 1, (int)BattleRarity.Mythic);
                var targetRarity = (BattleRarity)actualRarity;

                // 逐位日志：确认本位置的稀有度基数/幸运/目标品质与候选池过滤是否按调用方入参生效
                // （Stat 侧 CharacterUpgrade：rarityLevel 来自 RarityUsage 解析结果，luck 通常为全 0）
                P10Log($"[SkillSelection][V2] option{optionIdx}: pool={pool}, baseRarity={(BattleRarity)rarityLevel}({rarityLevel}), luck={upgradeLevel}, targetRarity={targetRarity}, ignoreRarity={ignoreRarity}, layer={layer}, 池内可用英雄数={cacheByUnitId.Count}, 池内可用卡数={cacheByUnitId.Sum(kv => kv.Value.Count)}");

                // [V2 差异 D3] 原 requireUltimateForThisOption / ultimateRequirementRelaxed 已移除，
                // 不再有「首轮必须大招」硬筛及其放宽分支。

                BattleSkillSelectionItem selectedItem = null;

                // 注意：这里必须每一个Option重新创建。
                // 某英雄第一张位置暂时不可用，不代表下一张位置也永远不能出现。
                var excludedCharacters = new HashSet<string>();
                bool allowRepeatedCharacter = singleCharacterMode;

                while (selectedItem == null)
                {
                    bool hasLuckUpgrade = upgradeLevel > 0;

                    string forcedPlannedCharacterId = null;
                    if (!allowRepeatedCharacter && !isFirstSkillSelectionRound && plannedCharacterIds != null)
                    {
                        int planIndex = optionIdx - directorPlanStartOptionIdx;
                        if (planIndex >= 0 && planIndex < plannedCharacterIds.Count)
                            forcedPlannedCharacterId = plannedCharacterIds[planIndex];
                    }

                    var allCharacterWeights = CalculateCharacterWeights(battle);
                    var characterWeights = new Dictionary<string, int>();

                    foreach (var kv in allCharacterWeights)
                    {
                        if (!string.IsNullOrEmpty(forcedPlannedCharacterId) && kv.Key != forcedPlannedCharacterId) continue;
                        if (excludedCharacters.Contains(kv.Key)) continue;

                        // 单角色模式：只从目标角色的技能池里出卡，并允许同角色占多个槽位。
                        if (singleCharacterMode && kv.Key != onlyCharacterId) continue;

                        var unit = battle.EntityService.FindUnitByCharacterId(kv.Key);
                        if (unit == null) continue;

                        if (!cacheByUnitId.TryGetValue(kv.Key, out var unitSkills) || unitSkills.Count == 0) continue;

                        // 技能已经全部选完的英雄，直接不进入英雄随机池。
                        // [V2 差异 D3] 不再限定大招：ultimateOnly 恒为 false。
                        if (!HasAnyAvailableSkillForCharacter(battle, unit, unitSkills, skillSelectionItems, false)) continue;

                        int appearedCount = selectedCharacterCountThisRound.TryGetValue(kv.Key, out var count) ? count : 0;

                        // 优先展示不同英雄；人数不足时允许同英雄提供另一张合法技能。
                        if (!allowRepeatedCharacter && appearedCount >= 1) continue;

                        int weight = kv.Value;

                        // 首轮没有历史意图，仍走基础权重；非首轮若是Director规划英雄，这里只保留该英雄。
                        characterWeights[kv.Key] = weight;
                    }

                    // [Debug] 候选不足定位：逐英雄给出"本轮未进入候选池"的首个原因（只读，不影响选择结果）。
                    // 若三选一少卡（count < selectCount），看这两行即可知道是英雄不够、还是被层/池/星级过滤掉了。
                    var rawCacheByUnitId = battle.GetSkillSelectionCacheByUnitId();
                    P10Log($"[SkillSelection][V2] option{optionIdx} 英雄池核对: 存活英雄={allCharacterWeights.Count}, 本轮可选={characterWeights.Count}, layer={layer}, pool={pool}, 已出卡英雄={string.Join(",", selectedCharacterCountThisRound.Keys)}");
                    P10Log($"[SkillSelection][V2] option{optionIdx} 原始缓存(表内启用行, 未过滤)=[{DescribeCacheByUnitId(rawCacheByUnitId)}]");
                    P10Log($"[SkillSelection][V2] option{optionIdx} 逐英雄明细=[{DescribeHeroRejectReasons(battle, allCharacterWeights, rawCacheByUnitId, cacheByUnitId, skillSelectionItems, selectedCharacterCountThisRound, excludedCharacters, forcedPlannedCharacterId, layer, pool)}]");

                    // [Debug] 逐卡核对：把每个合法英雄的候选卡逐张列出，给出"未进入加权随机"的首个原因
                    // （成长预算会在 WeightedRandomSelectSkill 内再过滤一次，见 [SkillSelection][Pick] 日志）
                    // 候选池为空时，扩大到全部存活英雄逐卡输出，便于定位"全员无候选"的具体过滤原因。
                    var cardDebugHeroes = characterWeights.Count > 0 ? characterWeights.Keys : allCharacterWeights.Keys;
                    foreach (var heroId in cardDebugHeroes)
                    {
                        if (!cacheByUnitId.TryGetValue(heroId, out var heroSkills) || heroSkills.Count == 0) continue;
                        var heroUnit = battle.EntityService.FindUnitByCharacterId(heroId);
                        if (heroUnit == null) continue;

                        P10Log($"[SkillSelection][V2] option{optionIdx} 逐卡核对 hero={heroId}: [{DescribeCardRejectReasons(battle, heroUnit, heroSkills, skillSelectionItems, rarityLevel, upgradeLevel, ignoreRarity)}]");
                    }

                    // [V2 差异 D4] 无视稀有度时，幸运升级不再收窄英雄池（它已不参与筛选）。
                    if (!ignoreRarity && hasLuckUpgrade && characterWeights.Count > 0 && string.IsNullOrEmpty(forcedPlannedCharacterId))
                    {
                        var luckyCharacterWeights = characterWeights.Where(kv =>
                        {
                            var unit = battle.EntityService.FindUnitByCharacterId(kv.Key);
                            if (unit == null) return false;

                            if (!cacheByUnitId.TryGetValue(kv.Key, out var unitSkills) || unitSkills.Count == 0) return false;

                            return HasAvailableSkillAtRarity(battle, unit, unitSkills, skillSelectionItems, targetRarity);
                        }).ToDictionary(kv => kv.Key, kv => kv.Value);

                        if (luckyCharacterWeights.Count > 0)
                        {
                            characterWeights = luckyCharacterWeights;
                            P10Log($"[SkillSelection] Lucky rarity {targetRarity} available characters={string.Join(",", characterWeights.Keys)}");
                        }
                    }

                    // 所有存活英雄都没有合法技能时保留少卡结果，不生成没有目标的空效果卡。
                    if (characterWeights.Count == 0)
                    {
                        if (!allowRepeatedCharacter && selectedCharacterCountThisRound.Count > 0)
                        {
                            allowRepeatedCharacter = true;
                            P10Log($"[SkillSelection][V2] option{optionIdx} 不同英雄候选不足，尝试同英雄的其他合法技能");
                            continue;
                        }

                        UnityEngine.Debug.LogWarning($"[SkillSelection][V2] option{optionIdx} 无合法英雄技能: pool={pool}, targetRarity={targetRarity}, layer={layer}, ignoreRarity={ignoreRarity}，仅展示已生成的有效选项");
                        break;
                    }

                    var selectedCharacterId = !string.IsNullOrEmpty(forcedPlannedCharacterId)
                        ? forcedPlannedCharacterId
                        : WeightedRandomSelectCharacter(characterWeights, random);
                    var selectedUnit = battle.EntityService.FindUnitByCharacterId(selectedCharacterId);

                    if (selectedUnit == null)
                    {
                        excludedCharacters.Add(selectedCharacterId);
                        continue;
                    }

                    P10Log($"[SkillSelection] CharacterWeights={string.Join(",", characterWeights.Select(kv => $"{kv.Key}:{kv.Value}"))}, Selected={selectedCharacterId}");

                    if (!cacheByUnitId.TryGetValue(selectedCharacterId, out var selectedUnitSkills) || selectedUnitSkills.Count == 0)
                    {
                        excludedCharacters.Add(selectedCharacterId);
                        continue;
                    }

                    var withParentSkills = GetLegalSkillCandidatesForCharacter(battle, selectedUnit, selectedUnitSkills, skillSelectionItems);

                    // [V2 差异 D3] 原「第一轮三个位置全部只允许大招解锁NEW」的过滤已移除。

                    // 第二轮开始才启用成长预算：
                    // NEW之后先验证；被动NEW必须给后续强化留出空间。
                    // [V2] 事件池跳过该收束（否则 3 张解锁卡会被"预算"砍到只剩大招那 1 张，等于没有随机）。
                    if (applyGrowthBudget && !isFirstSkillSelectionRound)
                        withParentSkills = FilterSkillCandidatesByGrowthBudget(
                            battle, selectedUnit, selectedCharacterId, withParentSkills, needContext);

                    if (withParentSkills.Count == 0)
                    {
                        excludedCharacters.Add(selectedCharacterId);
                        continue;
                    }

                    SkillSelectionData selectedSkillData = null;

                    // 后续不再强制“陌生英雄第一次出现=大招NEW”。
                    // 大招只是探索中的高价值入口；一旦玩家开始投资但仍没大招，才会被明显升权/最终保底。
                    // [V2 差异 D4] ignoreRarity 时稀有度不参与筛选：池内候选全部直接进入加权随机。
                    // [V2] 大招偏好按池决定（见方法开头的 enableUltimatePriority）：
                    //      pool=All 保留大招保底/优先；pool=BaseSkillOnly / SkillAndCoreOnly 不再指定大招，
                    //      大招与池内其它可选卡同权重基准，由加权随机决定（"所有可以选择的解锁技能里选一个"）。
                    List<SkillSelectionData> rarityFiltered;
                    if (ignoreRarity)
                    {
                        rarityFiltered = withParentSkills;
                    }
                    else
                    {
                        rarityFiltered = withParentSkills.Where(ssData =>
                        {
                            if (upgradeLevel > 0)
                                return !ssData.IsBaseSkill && ssData.Rarity == targetRarity;

                            bool isBaseSkill = ssData.IsBaseSkill;
                            bool isCorrectRarity = ssData.Rarity == targetRarity;
                            return isBaseSkill || isCorrectRarity;
                        }).ToList();
                    }

                    if (rarityFiltered.Count > 0)
                    {
                        selectedSkillData = WeightedRandomSelectSkill(battle, selectedUnit, selectedCharacterId, rarityFiltered, random, needContext, enableUltimatePriority: enableUltimatePriority, applyGrowthBudget: applyGrowthBudget);
                    }
                    else
                    {
                        selectedSkillData = WeightedRandomSelectSkill(battle, selectedUnit, selectedCharacterId, withParentSkills, random, needContext, enableUltimatePriority: enableUltimatePriority, applyGrowthBudget: applyGrowthBudget);

                        // Lucky不能跨越合法前置。当前英雄没有该目标品质的合法牌时，
                        // 仍然顺着Build给牌，但清掉这个位置的Lucky升级，避免UI显示“幸运却给了低阶/错误方向”。
                        if (upgradeLevel > 0)
                            luckUpgrade[optionIdx] = 0;

                        P10Log($"[SkillSelection] No exact rarity {targetRarity}, fallback weighted skill={selectedSkillData?.name}, luckyCleared={upgradeLevel > 0}");
                    }

                    if (selectedSkillData == null)
                    {
                        excludedCharacters.Add(selectedCharacterId);
                        continue;
                    }

                    selectedItem = new BattleSkillSelectionItem
                    {
                        Id = id++,
                        SkillSelectionKey = selectedSkillData.Key,
                        characterId = selectedCharacterId,
                        Weight = 1,
                        SkillLogicType = (int)selectedSkillData.LogicType,
                    };

                    if (isFirstSkillSelectionRound && IsUltimateBaseSkillSelection(battle, selectedUnit, selectedSkillData))
                        offerReasonByCharacter[selectedCharacterId] = SkillSelectionOfferReason.IntroUltimate;

                    P10Log($"[SkillSelection] Selected character={selectedCharacterId}, skill={selectedSkillData.Key}, buildFollowUp={IsBuildChainFollowUp(battle, selectedCharacterId, selectedSkillData)}");
                }

                if (selectedItem != null)
                {
                    skillSelectionItems.Add(selectedItem);

                    if (!string.IsNullOrEmpty(selectedItem.characterId))
                    {
                        if (!selectedCharacterCountThisRound.ContainsKey(selectedItem.characterId)) selectedCharacterCountThisRound[selectedItem.characterId] = 0;
                        selectedCharacterCountThisRound[selectedItem.characterId]++;
                    }
                }
            }

            // 统一记录真正展示给玩家的英雄/技能，供下一轮“懂我”逻辑使用。
            battle.RecordSkillSelectionOffer(skillSelectionItems, offerReasonByCharacter);

            return skillSelectionItems;
        }

        /// <summary>
        /// 候选池技能逻辑类型语义过滤（All 恒真）：
        /// 技能解锁池只收 SkillLogicType == 1（基础技能解锁卡）；
        /// 角色升级池只收 SkillLogicType == 1 或 2（基础技能解锁卡 + 核心技能卡，普通强化卡 0 不入池）。
        /// </summary>
        internal static bool MatchesSkillSelectionPool(SkillSelectionData data, P10SkillSelectionPool pool)
        {
            if (data == null) return false;

            switch (pool)
            {
                case P10SkillSelectionPool.BaseSkillOnly:
                    return data.IsBaseSkill;
                case P10SkillSelectionPool.NonBaseSkillOnly:
                    return !data.IsBaseSkill;
                case P10SkillSelectionPool.SkillAndCoreOnly:
                    return data.LogicType == P10SkillLogicType.BaseSkill
                        || data.LogicType == P10SkillLogicType.CoreSkill;
                default:
                    return true;
            }
        }

        /// <summary>
        /// 【技能解锁 · Default / Exp / Stat 三条链路共用 P10UpgradeMode.SkillUnlock】
        /// 候选池仅取 SkillSelection.SkillLogicType == 1（基础技能解锁卡）的技能；遵循英雄选择；无视稀有度筛选。
        /// </summary>
        public static List<BattleSkillSelectionItem> GetSkillUnlockItemsByCharacter(
            FsBattleLogic battle, int rarityLevel, int randSeed, int[] luckUpgrade, int layer = -1)
        {
            // 入参日志：与 Stat/升级模式两侧共用，便于确认调用方传参是否按预期（ignoreRarity=true → 稀有度不参与筛选）
            P10Log($"[SkillUnlock] 入参: rarityLevel={rarityLevel}({(BattleRarity)rarityLevel}), layer={layer}, randSeed={randSeed}, pool={P10SkillSelectionPool.BaseSkillOnly}, ignoreRarity=True, luckUpgrade=[{(luckUpgrade == null ? "<null>" : string.Join(",", luckUpgrade))}], SelectCount={Cfg.Ins.Battle.GetSkillSelectionCount()}");

            var result = GetSkillSelectionByCharacterV2(
                battle, rarityLevel, randSeed, luckUpgrade,
                P10SkillSelectionPool.BaseSkillOnly, ignoreRarity: true, layer: layer);

            P10Log($"[SkillUnlock] 结果: count={result.Count}, items=[{DescribeSelectionItems(result)}]（ignoreRarity=true → 稀有度仅作入参透传，不参与候选筛选）");
            if (result.Count <= 0)
            {
                UnityEngine.Debug.LogWarning($"[SkillUnlock] 无候选: rarityLevel={rarityLevel}, layer={layer}；请检查角色是否有 SkillLogicType==1 的可用技能行（未选过/层筛选/星级解锁/冲突技能）");
            }

            // 与角色升级同等的候选自检：池语义（必须为解锁卡）、技能数据存在性、characterId 是否可结算
            VerifySelectionItems(battle, result, "[SkillUnlock]", P10SkillSelectionPool.BaseSkillOnly, rarityLevel, ignoreRarity: true, luckUpgrade: luckUpgrade);
            return result;
        }

        /// <summary>
        /// 【角色升级 · Default / Exp / Stat 三条链路共用 P10UpgradeMode.CharacterUpgrade】
        /// 候选池仅取 SkillSelection.SkillLogicType **== 1 或 == 2**（基础技能解锁卡 + 核心技能卡；普通强化卡 0 不入池）；
        /// 遵循英雄选择；**无视稀有度**（与技能解锁同口径：稀有度仅作入参透传，不参与候选筛选，幸运升级随之失效）。
        /// </summary>
        public static List<BattleSkillSelectionItem> GetCharacterUpgradeItemsByCharacter(
            FsBattleLogic battle, int rarityLevel, int randSeed, int[] luckUpgrade, int layer = -1)
        {
            // 入参日志：确认稀有度来源（Stat 侧由 RarityUsage 决定 0=事件稀有度 / 1=系统稀有度）与层/幸运是否按预期传入
            // （ignoreRarity=True → 稀有度与幸运都不参与筛选，仅作日志/UI 透传）
            P10Log($"[CharacterUpgrade] 入参: rarityLevel={rarityLevel}({(BattleRarity)rarityLevel}), layer={layer}, randSeed={randSeed}, pool={P10SkillSelectionPool.SkillAndCoreOnly}(SkillLogicType==1||==2), ignoreRarity=True, luckUpgrade=[{(luckUpgrade == null ? "<null>" : string.Join(",", luckUpgrade))}], SelectCount={Cfg.Ins.Battle.GetSkillSelectionCount()}");

            var result = GetSkillSelectionByCharacterV2(
                battle, rarityLevel, randSeed, luckUpgrade,
                P10SkillSelectionPool.SkillAndCoreOnly, ignoreRarity: true, layer: layer);

            P10Log($"[CharacterUpgrade] 结果: count={result.Count}, items=[{DescribeSelectionItems(result)}]（ignoreRarity=true → 稀有度仅作入参透传，不参与候选筛选）");
            if (result.Count <= 0)
            {
                UnityEngine.Debug.LogWarning($"[CharacterUpgrade] 无候选: rarityLevel={rarityLevel}, layer={layer}, luck=[{(luckUpgrade == null ? "<null>" : string.Join(",", luckUpgrade))}]；请检查各英雄是否有 SkillLogicType==1 或 ==2 的可用技能行（未选过/层筛选/前置/星级解锁/冲突技能）；本模式已不再按稀有度筛选");
            }

            // 与技能解锁同等的候选自检：池语义（必须为解锁卡或核心卡）、技能数据存在性、characterId 是否可结算
            // （ignoreRarity=true → 跳过稀有度一致性检查）
            VerifySelectionItems(battle, result, "[CharacterUpgrade]", P10SkillSelectionPool.SkillAndCoreOnly, rarityLevel, ignoreRarity: true, luckUpgrade: luckUpgrade);
            return result;
        }

        /// <summary>
        /// 【Combo 11 · 角色技能升级】只为**指定角色**生成最多 selectCount 张技能卡。
        ///
        /// 与 <see cref="GetCharacterUpgradeItemsByCharacter"/> 的差异：
        ///   · 只从目标角色的技能池里抽卡；
        ///   · 允许同一角色占多个槽位（否则按“不同英雄”策略最多只能出 1 张）。
        /// </summary>
        public static List<BattleSkillSelectionItem> GetCharacterUpgradeItemsForCharacter(
            FsBattleLogic battle,
            string characterId,
            int rarityLevel,
            int randSeed,
            int[] luckUpgrade,
            int layer = -1)
        {
            var result = new List<BattleSkillSelectionItem>();
            if (battle == null || string.IsNullOrEmpty(characterId)) return result;

            int selectCount = Cfg.Ins.Battle.GetSkillSelectionCount();
            if (luckUpgrade == null || luckUpgrade.Length != selectCount)
                luckUpgrade = new int[selectCount];

            result = GetSkillSelectionByCharacterV2(
                battle, rarityLevel, randSeed, luckUpgrade,
                P10SkillSelectionPool.SkillAndCoreOnly, ignoreRarity: true, layer: layer,
                onlyCharacterId: characterId);

            P10Log($"[CharacterUpgrade][Single] character={characterId} rarityLevel={rarityLevel} layer={layer} seed={randSeed} → count={result.Count}/{selectCount} items=[{DescribeSelectionItems(result)}]");
            if (result.Count <= 0)
            {
                UnityEngine.Debug.LogWarning($"[CharacterUpgrade][Single] 角色 {characterId} 无可用技能卡（检查 SkillLogicType==1/2 的未选技能、前置/星级/冲突）");
            }

            VerifySelectionItems(battle, result, "[CharacterUpgrade][Single]",
                P10SkillSelectionPool.SkillAndCoreOnly, rarityLevel, ignoreRarity: true, luckUpgrade: luckUpgrade);
            return result;
        }

        /// <summary>
        /// 【[SSEL] 技能获得 · Adventure 专用】
        /// 按 <see cref="FsSkillObtainConfig"/> 取候选卡：
        ///   团队(3)：BuildClassSelectionPools 取派系池（不按稀有度筛选，按 ParentSkill=SS 前置 + 未拥有 + 非 Default_），
        ///           再按 ClassType 过滤（0 = 不限）后**全量返回**，由调用方随机选 1；
        ///           —— 不走 GetClassSelectionItemsByParent 的固定 optionCount 抽取，与三选一面板/ClassType 去重开关解耦
        ///           （去重开关关闭后，固定抽取可能漏掉目标流派 → 0 候选 → 空面板）；
        ///   个人(2)：GetSkillSelectionByCharacterV2(pool: All, **ignoreRarity: true**, layer)，
        ///           再按 item.SkillLogicType == 类别 二次过滤（-1 = 不过滤）。
        ///           —— D8 裁决：**无视稀有度、只看 parent 前置情况，与 Unlock skill 链同口径**；
        ///   属性(1)：本期留接口、实现为空，返回空列表（仅告警）。
        ///
        /// ⚠️ 副作用：个人分支复用的 V2 接口内部会调用 battle.RecordSkillSelectionOffer(...)，
        /// 会推进三选一 DDA（OfferCount / ConsecutiveNotOfferedRounds）。Adventure 预抽会多记 offer，
        /// 见 `Docs/specs/2026-09-23_Adventure结果面板分流_Plan.md` §6.2 技术债 T1。
        /// </summary>
        public static List<BattleSkillSelectionItem> GetSkillObtainCandidates(
            FsBattleLogic battle, FsSkillObtainConfig config, int rarityLevel, int randSeed, int layer = -1)
        {
            var result = new List<BattleSkillSelectionItem>();
            if (battle == null || config == null || config.IsNull())
                return result;

            switch (config.ObtainType)
            {
                case P10SkillObtainType.Team:
                    {
                        // 团队(3)：取「前置 SS 满足 + 未拥有 + 非 Default_」的派系池（全层）→ **先按类别过滤** → 全量返回候选，
                        // 由 DrawSkillObtainOnce 在其中随机选 1 张（= 该流派的一个随机团队技能，全队生效）。
                        //
                        // ⚠ 为什么不再复用 GetClassSelectionItemsByParent 的固定 optionCount 抽取：
                        //   那是"三选一面板"语义（逐槽抽 N 张后按类别过滤）；旧实现传 optionCount=4 之所以能出卡，
                        //   是因为当时「每个流派最多 1 张」（ClassSelectionTypeDedupe=1）保证 4 个流派各出 1 张。
                        //   去重开关默认关闭（=0）后，随机抽的 N 张可能一张目标类别都没有 → 过滤后 0 候选 → 空面板。
                        //   因此这里改为"先过滤再随机"，与三选一面板、与去重开关彻底解耦。
                        // 2026-11-20：预抽与三选一面板同口径——卡面 SelectWeight（按稀有度 25/100/200/400/800/1200）
                        // 优先，未配置时回退门槛档 25/75/150/300；DrawSkillObtainOnce 对 Team 类型按 item.Weight 抽取。
                        BuildClassSelectionPools(battle, layer, out _, out var teamPool);
                        var teamTierWeights = ResolveClassSelectionTierWeights(battle);
                        for (int i = 0; i < teamPool.Count; i++)
                        {
                            var csd = teamPool[i] as ClassSelectionData;
                            if (csd == null) continue;
                            if (config.Category > 0 && (int)csd.ClassType != config.Category) continue;
                            result.Add(new BattleSkillSelectionItem
                            {
                                Id = result.Count,
                                SkillSelectionKey = csd.Key,
                                characterId = SkillSelectionData.AllPlayer,
                                SkillLogicType = 0,
                                Weight = GetClassCardWeight(csd, teamTierWeights),
                            });
                        }

                        if (result.Count == 0)
                        {
                            UnityEngine.Debug.LogWarning($"[SSEL] 团队类型无候选: ClassType={config.Category}, layer={layer}, " +
                                $"派系池={teamPool.Count}；请检查 P10BattleClassSelection 是否还有该流派的可用行（未拥有 / 前置 SS 已满足 / Enable=1）");
                        }
                        else
                        {
                            P10Log($"[SSEL] 团队候选: ClassType={config.Category}(0=不限), layer={layer}, " +
                                $"派系池={teamPool.Count}, 过滤后={result.Count}, keys=[{string.Join(",", result.Select(x => x.SkillSelectionKey))}]");
                        }
                        break;
                    }

                case P10SkillObtainType.Personal:
                    {
                        var selectCount = Cfg.Ins.Battle.GetSkillSelectionCount();
                        var luckUpgrade = new int[selectCount];

                        // ignoreRarity: true —— 与 GetSkillUnlockItemsByCharacter 完全同口径
                        var items = GetSkillSelectionByCharacterV2(
                            battle, rarityLevel, randSeed, luckUpgrade,
                            P10SkillSelectionPool.All, ignoreRarity: true, layer: layer);

                        for (int i = 0; i < items.Count; i++)
                        {
                            if (config.Category != FsSkillObtainConfig.CategoryAll
                                && items[i].SkillLogicType != config.Category)
                                continue;
                            result.Add(items[i]);
                        }

                        if (result.Count == 0)
                        {
                            UnityEngine.Debug.LogWarning($"[SSEL] 个人类型无候选: rarityLevel={rarityLevel}(ignoreRarity=true), " +
                                $"category={config.Category}, layer={layer}, seed={randSeed}");
                        }
                        break;
                    }

                case P10SkillObtainType.Property:
                    UnityEngine.Debug.LogWarning($"[SSEL] 属性技能获得（类型=1）本期未实现（接口留空），返回空候选");
                    break;
            }

            return result;
        }

        /// <summary>
        /// 候选列表摘要（Debug 用）：Key / characterId / SkillLogicType / 权重
        /// </summary>
        private static string DescribeSelectionItems(List<BattleSkillSelectionItem> items)
        {
            if (items == null || items.Count == 0)
                return string.Empty;

            var parts = new List<string>(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null)
                {
                    parts.Add($"[{i}]null");
                    continue;
                }

                parts.Add($"[{i}]Key={item.SkillSelectionKey}, char={(string.IsNullOrEmpty(item.characterId) ? "<空(Default兜底)>" : item.characterId)}, Logic={item.SkillLogicType}, Weight={item.Weight}");
            }
            return string.Join(" | ", parts);
        }

        /// <summary>
        /// 【Debug 用】原始按英雄缓存摘要：heroId:行数（未做 layer/pool 过滤）
        /// </summary>
        private static string DescribeCacheByUnitId(Dictionary<string, List<SkillSelectionData>> cacheByUnitId)
        {
            if (cacheByUnitId == null || cacheByUnitId.Count == 0)
                return "<空：表内无任何启用行匹配存活英雄 UnitRef>";

            return string.Join(" | ", cacheByUnitId.Select(kv => $"{kv.Key}:{kv.Value.Count}行"));
        }

        /// <summary>
        /// 【Debug 用 · 逐卡核对】对本英雄池内每张卡给出"未进入加权随机"的首个原因，
        /// 顺序与主循环的逐卡过滤一致：已选过 → 本轮已展示 → 前置技能 → 前置选择 → 重复 → 星级未解锁 → 冲突技能 → 稀有度。
        /// 注意：成长预算（FilterSkillCandidatesByGrowthBudget）在 WeightedRandomSelectSkill 内再过滤一次，不在本方法内。
        /// 只读，不改变任何结果。
        /// </summary>
        private static string DescribeCardRejectReasons(
            FsBattleLogic battle,
            FsUnitLogic unit,
            List<SkillSelectionData> unitSkills,
            List<BattleSkillSelectionItem> skillSelectionItems,
            int rarityLevel,
            int upgradeLevel,
            bool ignoreRarity)
        {
            if (battle == null || unit == null || unitSkills == null || unitSkills.Count == 0)
                return "<无卡>";

            var targetRarity = (BattleRarity)Mathf.Clamp(rarityLevel + upgradeLevel, (int)BattleRarity.Common, (int)BattleRarity.Mythic);
            var parts = new List<string>();

            foreach (var ssData in unitSkills)
            {
                if (ssData == null) continue;

                string reason;
                if (battle.HasSelectedSkill(ssData.Key))
                    reason = "已选过";
                else if (skillSelectionItems != null && skillSelectionItems.Any(x => x.SkillSelectionKey == ssData.Key))
                    reason = "本轮已展示过";
                else if (!unit.HasParentSkill(battle, ssData))
                    reason = "前置技能未满足";
                else if (!HasParentSelection(battle, ssData))
                    reason = "前置选择未满足";
                else if (unit.HasDuplicatedSkill(battle, ssData))
                    reason = "与已有技能重复";
                else if (!IsSkillSelectionUnlockedByStar(battle, unit, ssData))
                    reason = "星级未解锁";
                else if (HasConflictSkillPicked(battle, unit, ssData))
                    reason = "冲突技能已选";
                else if (!ignoreRarity && upgradeLevel > 0 && (ssData.IsBaseSkill || ssData.Rarity != targetRarity))
                    reason = $"幸运位要求非基础技能且Rarity={targetRarity}";
                else if (!ignoreRarity && upgradeLevel <= 0 && !ssData.IsBaseSkill && ssData.Rarity != targetRarity)
                    reason = $"稀有度≠{targetRarity}(基础技能不受限)";
                else
                    reason = "★合法(进入加权随机)";

                parts.Add($"{ssData.Key}(Logic={(int)ssData.LogicType},R={(int)ssData.Rarity},L={ssData.Layer})→{reason}");
            }
            return string.Join(" | ", parts);
        }

        /// <summary>
        /// 【Debug 用】逐英雄给出"本轮未进入候选池"的首个原因，并给出各过滤阶段的存活卡数：
        /// 原始行数 → SkillLogicType==1 行数 → layer 命中行数 → layer∩pool 最终卡数。
        /// 检查顺序与 GetSkillSelectionByCharacterV2 主循环逐行一致：
        /// Director 指定 → excluded → 场上无单位 → 过滤后无技能行 → 无任何合法卡(已选过/前置/重复/星级未解锁/冲突技能/本轮已展示)
        /// → 本轮已出过卡(三选一要求不同英雄)。只读，不改变任何选择结果。
        /// </summary>
        private static string DescribeHeroRejectReasons(
            FsBattleLogic battle,
            Dictionary<string, int> allCharacterWeights,
            Dictionary<string, List<SkillSelectionData>> rawCacheByUnitId,
            Dictionary<string, List<SkillSelectionData>> filteredCacheByUnitId,
            List<BattleSkillSelectionItem> skillSelectionItems,
            Dictionary<string, int> selectedCharacterCountThisRound,
            HashSet<string> excludedCharacters,
            string forcedPlannedCharacterId,
            int layer,
            P10SkillSelectionPool pool)
        {
            if (allCharacterWeights == null || allCharacterWeights.Count == 0)
                return "<无可用英雄(CalculateCharacterWeights 为空)>";

            var parts = new List<string>();
            foreach (var kv in allCharacterWeights)
            {
                var unit = battle != null ? battle.EntityService.FindUnitByCharacterId(kv.Key) : null;

                // 阶段一：表内启用行（未过滤）
                List<SkillSelectionData> rawSkills = null;
                if (rawCacheByUnitId != null)
                    rawCacheByUnitId.TryGetValue(kv.Key, out rawSkills);
                int rawCount = rawSkills != null ? rawSkills.Count : 0;
                int logicCount = rawSkills != null ? rawSkills.Count(s => s != null && s.IsBaseSkill) : 0;
                int layerCount = rawSkills != null ? rawSkills.Count(s => s != null && (layer == -1 || s.Layer == layer)) : 0;

                // 阶段二：layer ∩ pool 之后的最终卡数（= V2 实际用于出卡的集合）
                List<SkillSelectionData> unitSkills = null;
                if (filteredCacheByUnitId != null)
                    filteredCacheByUnitId.TryGetValue(kv.Key, out unitSkills);
                int cardCount = unitSkills != null ? unitSkills.Count : 0;

                string stageDesc = $"原始{rawCount}行(启用)→其中解锁行(SkillLogicType==1)={logicCount}行→layer={layer}命中={layerCount}行→layer∩pool({pool})={cardCount}张";

                string reason;
                if (!string.IsNullOrEmpty(forcedPlannedCharacterId) && kv.Key != forcedPlannedCharacterId)
                    reason = "非Director指定英雄";
                else if (excludedCharacters != null && excludedCharacters.Contains(kv.Key))
                    reason = "本轮试过已被excluded";
                else if (unit == null)
                    reason = "场上无该英雄单位";
                else if (rawCount == 0)
                    reason = "SkillSelection 表内无该英雄(UnitRef)的启用非Default行";
                else if (logicCount == 0)
                    reason = "该英雄无 SkillLogicType==1 的解锁行(本池只收解锁卡)";
                else if (layer != -1 && layerCount == 0)
                    reason = $"解锁行均不在本次 layer={layer} 白名单内(Stat 事件行 Layer 配置)";
                else if (cardCount == 0)
                    reason = "layer∩pool 后为空(候选池语义与层组合后无卡)";
                else if (!HasAnyAvailableSkillForCharacter(battle, unit, unitSkills, skillSelectionItems, false))
                    reason = "无任何合法卡(已选过/前置未满足/重复/星级未解锁/冲突技能已选/本轮已展示)";
                else if (selectedCharacterCountThisRound != null && selectedCharacterCountThisRound.TryGetValue(kv.Key, out var appeared) && appeared >= 1)
                    reason = $"本轮已出过卡({appeared})，三选一要求不同英雄";
                else
                    reason = "入选";

                parts.Add($"{kv.Key}→{reason} [{stageDesc}]");
            }
            return string.Join(" | ", parts);
        }

        /// <summary>
        /// 【技能解锁 / 角色升级 共用的候选自检（Debug 用）】
        /// 逐项核对：候选池语义是否串池 / SkillSelectionData 是否存在 / item.SkillLogicType 与配置是否一致 /
        /// 稀有度是否符合本次入参（ignoreRarity=true 时跳过）/ characterId 为空（Default 兜底 → 结算 0 目标）。
        /// 只打日志，不改变任何选择结果。
        /// </summary>
        private static void VerifySelectionItems(
            FsBattleLogic battle,
            List<BattleSkillSelectionItem> items,
            string logTag,
            P10SkillSelectionPool pool,
            int rarityLevel,
            bool ignoreRarity,
            int[] luckUpgrade)
        {
            if (items == null || items.Count == 0)
                return;

            P10Log($"{logTag} 自检: count={items.Count}, pool={pool}, ignoreRarity={ignoreRarity}, rarityLevel={rarityLevel}({(BattleRarity)rarityLevel}), luck=[{(luckUpgrade == null ? "<null>" : string.Join(",", luckUpgrade))}]");

            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null)
                {
                    UnityEngine.Debug.LogError($"{logTag} 自检[{i}] 候选为 null → 该位置会被跳过");
                    continue;
                }

                var ssData = battle != null ? battle.DataService.GetSkillSelectionData(item) : null;
                int optionLuck = luckUpgrade != null && i < luckUpgrade.Length ? luckUpgrade[i] : 0;
                var expectedRarity = (BattleRarity)Mathf.Clamp(rarityLevel + optionLuck, (int)BattleRarity.Common, (int)BattleRarity.Mythic);

                string ssDesc = ssData == null
                    ? "SkillSelectionData=缺失!"
                    : $"ssRarity={(int)ssData.Rarity}({ssData.Rarity}), ssLayer={ssData.Layer}, ssType={ssData.SSType}, ssLogicType={(int)ssData.LogicType}({ssData.LogicType}), ssConflitSkill={(string.IsNullOrEmpty(ssData.conflitSkill) ? "<空>" : ssData.conflitSkill)}";

                P10Log($"{logTag} 自检[{i}]: Key={item.SkillSelectionKey}, characterId={(string.IsNullOrEmpty(item.characterId) ? "<空(Default兜底)>" : item.characterId)}, itemLogicType={item.SkillLogicType}, {ssDesc}, 期望稀有度={(int)expectedRarity}({expectedRarity})(基数{rarityLevel}+幸运{optionLuck})");

                if (ssData == null)
                {
                    UnityEngine.Debug.LogError($"{logTag} 自检[{i}] SkillSelectionData 缺失: key={item.SkillSelectionKey} → 选中后不会产生任何效果，请检查技能选择配置");
                    continue;
                }

                // 候选池语义：技能解锁池只允许 SkillLogicType==1，角色升级池只允许 1 或 2（由 MatchesSkillSelectionPool 判定）
                if (!MatchesSkillSelectionPool(ssData, pool))
                {
                    UnityEngine.Debug.LogError($"{logTag} 自检[{i}] 候选串池: pool={pool}, 但 ssData.LogicType={(int)ssData.LogicType}({ssData.LogicType}), key={item.SkillSelectionKey} → 该卡不属于本池语义");
                }

                // item.SkillLogicType 由 V2 生成时赋值；Default 兜底卡恒填 0，可能与配置不符（仅影响展示/日志判断）
                if (item.SkillLogicType != (int)ssData.LogicType)
                {
                    UnityEngine.Debug.LogWarning($"{logTag} 自检[{i}] item.SkillLogicType={item.SkillLogicType} 与配置 SkillLogicType={(int)ssData.LogicType}({ssData.LogicType}) 不一致（Default 兜底卡恒填 0），key={item.SkillSelectionKey}");
                }

                if (!ignoreRarity && (int)ssData.Rarity != (int)expectedRarity)
                {
                    UnityEngine.Debug.LogWarning($"{logTag} 自检[{i}] 稀有度与期望不一致: 实际={(int)ssData.Rarity}({ssData.Rarity}), 期望={(int)expectedRarity}({expectedRarity})（层筛选/兜底池可能命中其它稀有度，确认是否符合预期）");
                }

                if (string.IsNullOrEmpty(item.characterId))
                {
                    UnityEngine.Debug.LogWarning($"{logTag} 自检[{i}] characterId 为空（Default 兜底卡）: key={item.SkillSelectionKey} → 结算侧按 characterId 收集目标单位为 0 个，选中后技能不会生效");
                }
            }
        }

        private static bool HasParentSelection(FsBattleLogic battle, SkillSelectionData ssData)
        {
            if (battle == null || ssData == null) return false;

            var parentSelection = ssData.parentSelection;
            if (string.IsNullOrWhiteSpace(parentSelection) || parentSelection == "§") return true;

            var parentKeys = parentSelection.Split('|');

            foreach (var rawKey in parentKeys)
            {
                var parentKey = rawKey.Trim();
                if (string.IsNullOrEmpty(parentKey) || parentKey == "§") continue;
                if (!battle.HasSelectedSkill(parentKey)) return false;
            }

            return true;
        }
        private static bool IsSkillSelectionUnlockedByStar(FsBattleLogic battle, FsUnitLogic unit, SkillSelectionData ssData)
        {
            if (ssData == null) return false;
            if (!ssData.IsBaseSkill) return true;   // 只有基础技能解锁卡受星级解锁限制
            if (unit == null) return false;

            var skillRef = ssData.skillData.skillRef;
            if (string.IsNullOrEmpty(skillRef)) return true;

            var heroId = unit.HeroId;
            var star = unit.Property.Get(FsUnitPropertyType.Star);
            var skillViews = DataUtility.GetCfg.HeroStarSkillData.GetSkillView(heroId, star);

            if (skillViews == null || skillViews.Count == 0) return false;

            foreach (var view in skillViews)
            {
                if (!view.IsUnlocked || string.IsNullOrEmpty(view.SkillKey)) continue;

                if (view.SkillKey == skillRef) return true;

                var skillCfg = DataUtility.GetCfg.P10BattleSkillParameterData.Get(view.SkillKey);
                if (skillCfg != null && skillCfg.GroupKey == skillRef) return true;
            }

            return false;
        }
        /// <summary>
        /// 根据稀有度获取 Adventure 选项（用于 DefaultUpgrade 流程）
        /// </summary>
        public static P10PropertyAdventureData GetAdventureDataByRarity(
            FsBattleLogic battle,
            int rarityLevel,
            int randSeed)
        {
            var random = new System.Random(randSeed);
            var allAdventureDatas = battle.DataService.GetAllAdventureDatasByRarity(rarityLevel);

            // 随机选择一个
            int index = random.Next(allAdventureDatas.Count);
            var selectedData = allAdventureDatas[index];
            P10Log($"[Adventure] Selected adventure data: {selectedData.Id}, rarity={rarityLevel}");
            return selectedData;
        }

        #region BuffSelection 加权选择
        

        /// <summary>
        /// 根据权重池加权随机选择 Buff 选项列表（用于 DefaultUpgrade 流程的 BuffSelection）
        /// 加权选择流程：
        /// 1. 根据幸运升级数组计算每个选项的实际稀有度
        /// 2. 对每个选项，从权重池加权随机选择属性
        /// 3. 从候选技能中筛选匹配该属性的技能
        /// 4. 从匹配到的技能中随机选择
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="rarityLevel">基础稀有度等级</param>
        /// <param name="randSeed">随机种子</param>
        /// <param name="luckUpgrade">幸运升级数组，每个元素表示该选项的升级等级</param>
        /// <param name="selectCount">最大选择数量</param>
        /// <returns>加权选择后的 Buff 选项列表</returns>
        public static List<BattleSkillSelectionItem> GetWeightedTeamPropertyItemsByRarity(
            FsBattleLogic battle,
            int rarityLevel,
            int randSeed,
            int[] luckUpgrade,
            int layer = -1)
        {
            var skillSelectionItems = new List<BattleSkillSelectionItem>();
            var random = new System.Random(randSeed);

            // 已选中属性集合，用于去重
            var selectedProperties = new HashSet<FsUnitPropertyType>();

            // 遍历幸运升级选项
            for (int optionIdx = 0; optionIdx < luckUpgrade.Length; optionIdx++)
            {
                var upgradeLevel = luckUpgrade[optionIdx];
                var actualRarity = rarityLevel + upgradeLevel;
                actualRarity = Mathf.Clamp(actualRarity, 1, (int)BattleRarity.Mythic);
                var rarity = (BattleRarity)actualRarity;

                P10Log($"[BuffSelection] Option {optionIdx} upgrade level {upgradeLevel} actual rarity {actualRarity}");

                // 1. 获取指定稀有度的 TeamProperty 技能列表（layer != -1 时只保留选项行 Layer 相等的卡）
                var cachedSkills = battle.GetCachedTeamPropertySkills(rarity)
                    .Where(s => layer == -1 || s.Layer == layer)
                    .ToList();
                if (cachedSkills.Count == 0)
                {
                    UnityEngine.Debug.LogWarning($"[BuffSelection] No cached skills for rarity {rarity}, falling back to default buff");
                    var defaultBuffItem = PickRandomDefaultBuffItem(battle, rarity, random, layer);
                    if (defaultBuffItem != null)
                    {
                        defaultBuffItem.Id = skillSelectionItems.Count;
                        skillSelectionItems.Add(defaultBuffItem);
                    }
                    continue;
                }

                // 2. 获取权重池和总权重（排除已选属性）
                var weightPool = battle.GetFriendPropertyWeightPool();
                var availableWeightPool = weightPool
                    .Where(kvp => !selectedProperties.Contains(kvp.Key))
                    .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);

                var totalWeight = 0;
                foreach (var kvp in availableWeightPool)
                {
                    totalWeight += kvp.Value;
                }

                P10Log($"[BuffSelection] Rarity={rarity}, Available Pool: {FormatWeightPool(availableWeightPool)}, total={totalWeight}, selectedProperties={string.Join(",", selectedProperties)}");

                // 3. 权重池为空或没有可用属性时降级为从已选属性以外的技能中纯随机选择
                if (totalWeight <= 0)
                {
                    UnityEngine.Debug.LogWarning("[BuffSelection] No available properties for selection, falling back to random (excluding selected properties)");
                    var (fallbackItem, fallbackProperty) = GetFallbackSingleBuffItemExcluding(cachedSkills, selectedProperties, random);
                    if (fallbackItem != null)
                    {
                        fallbackItem.Id = skillSelectionItems.Count;
                        skillSelectionItems.Add(fallbackItem);
                        selectedProperties.Add(fallbackProperty);
                    }
                    else
                    {
                        // 降级到 default buff
                        UnityEngine.Debug.LogWarning($"[BuffSelection] No skills in cachedSkills, falling back to default buff for rarity {rarity}");
                        var defaultBuffItem = PickRandomDefaultBuffItem(battle, rarity, random, layer);
                        if (defaultBuffItem != null)
                        {
                            defaultBuffItem.Id = skillSelectionItems.Count;
                            skillSelectionItems.Add(defaultBuffItem);
                        }
                    }
                    continue;
                }

                // 4. 加权随机选择属性（从可用属性中选）
                int roll = random.Next(0, totalWeight);
                int cumulative = 0;
                FsUnitPropertyType selectedProperty = FsUnitPropertyType.None;

                foreach (var kvp in availableWeightPool)
                {
                    cumulative += kvp.Value;
                    if (roll < cumulative)
                    {
                        selectedProperty = kvp.Key;
                        break;
                    }
                }

                // 如果加权选择失败（边界情况），从可用属性中随机选一个
                if (selectedProperty == FsUnitPropertyType.None && availableWeightPool.Count > 0)
                {
                    var keys = availableWeightPool.Keys.ToList();
                    selectedProperty = keys[random.Next(keys.Count)];
                }

                P10Log($"[BuffSelection] Random roll={roll}, selected property={selectedProperty}");
                
                // 5. 从候选技能中匹配选中属性的技能
                var matchedSkills = cachedSkills
                    .Where(s => s.PropertyRef == selectedProperty)
                    .ToList();

                // 6. 如果没有匹配技能，降级为从已选属性以外的技能中随机选择
                if (matchedSkills.Count == 0)
                {
                    UnityEngine.Debug.LogWarning($"[BuffSelection] No skills match property {selectedProperty}, falling back to random (excluding selected properties)");
                    var (fallbackItem, fallbackProperty) = GetFallbackSingleBuffItemExcluding(cachedSkills, selectedProperties, random);
                    if (fallbackItem != null)
                    {
                        fallbackItem.Id = skillSelectionItems.Count;
                        skillSelectionItems.Add(fallbackItem);
                        selectedProperties.Add(fallbackProperty);
                    }
                    else
                    {
                        // 降级到 default buff
                        UnityEngine.Debug.LogWarning($"[BuffSelection] No skills in cachedSkills, falling back to default buff for rarity {rarity}");
                        var defaultBuffItem = PickRandomDefaultBuffItem(battle, rarity, random, layer);
                        if (defaultBuffItem != null)
                        {
                            defaultBuffItem.Id = skillSelectionItems.Count;
                            skillSelectionItems.Add(defaultBuffItem);
                        }
                    }
                    continue;
                }

                P10Log($"[BuffSelection] Matched skills count={matchedSkills.Count}, skill keys: [{string.Join(", ", matchedSkills.Select(s => s.Key))}]");

                // 7. 从匹配到的技能中随机选择一个
                int selectedIdx = random.Next(matchedSkills.Count);
                var selectedSkill = matchedSkills[selectedIdx];

                P10Log($"[BuffSelection] Final selected skill={selectedSkill.Key}");

                var characterId = GetBuffCharacterId(selectedSkill);

                skillSelectionItems.Add(new BattleSkillSelectionItem
                {
                    Id = skillSelectionItems.Count,
                    SkillSelectionKey = selectedSkill.Key,
                    characterId = characterId,
                    Weight = 1
                });

                // 8. 记录已选中的属性
                selectedProperties.Add(selectedProperty);
            }

            return skillSelectionItems;
        }

        /// <summary>
        /// ClassSelection（团队卡）前置判定 —— ParentSkill 列填的是 **SS 的 id**
        ///（SkillSelection 表 Key，如 CSL_Crit_Claw），'|' 分隔多个时要求**全部**已选过（AND）。
        ///
        /// 判定源 = 全局 SS 缓存快照（<paramref name="selectedSsKeys"/>，取自 battle.GetSelectedSkillKeys()），
        /// **与任何单位无关**：不使用 FsUnitLogic.HasParentSkill —— 那只反映单个单位此刻的技能表
        /// （团队卡 UnitRef=AllPlayer、团队属性卡甚至不产生单位技能，且后续上场/召唤的单位没有历史授予）。
        /// 不支持 SKI_*/SKIG_*：不做技能组（groupKey）解析、不做授予引用展开。
        /// 未配置 / 全为 '§' 占位 → 恒通过（根卡）。
        /// </summary>
        public static bool HasClassSelectionParentSsPicked(SkillSelectionData ssData, ICollection<string> selectedSsKeys)
        {
            var parents = ParseClassParentSsRefs(ssData?.parentSkill);
            if (parents.Count == 0) return true;                                    // 根卡：无前置约束
            if (selectedSsKeys == null || selectedSsKeys.Count == 0) return false;   // 一局都没选过 → 前置必未满足

            for (int i = 0; i < parents.Count; i++)
            {
                if (!ContainsSsKey(selectedSsKeys, parents[i])) return false;        // AND：任一未选过即不满足
            }
            return true;
        }

        /// <summary>
        /// battle 入口：判定源 = 全局 SS 缓存（battle.GetSelectedSkillKeys()）。
        /// 注意不要用 battle.HasSelectedSkill —— 它在缓存为 null 时 `?? true` 兜底，
        /// 会把"未拥有"判成"已拥有"（同 HasConflictSkillPicked 处的注释）。
        /// </summary>
        public static bool HasClassSelectionParentSsPicked(FsBattleLogic battle, SkillSelectionData ssData)
        {
            if (battle == null || ssData == null) return true;
            return HasClassSelectionParentSsPicked(ssData, battle.GetSelectedSkillKeys());
        }

        /// <summary>ParentSkill 拆分：'|' 分隔 + Trim + 去空 + 去 '§' 占位。</summary>
        private static List<string> ParseClassParentSsRefs(string raw)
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

        /// <summary>SS 缓存命中判定：精确匹配，并兼容配置侧写成 "SS_xxx" 的形式（缓存里存的是表 Key，无 SS_ 前缀）。</summary>
        private static bool ContainsSsKey(ICollection<string> selectedSsKeys, string token)
        {
            if (string.IsNullOrEmpty(token)) return false;
            if (selectedSsKeys.Contains(token)) return true;
            if (token.StartsWith("SS_") && token.Length > 3)
                return selectedSsKeys.Contains(token.Substring(3));
            return false;
        }

        /// <summary>
        /// 纯函数：ClassSelection 候选池过滤（不依赖 battle / Cfg，便于 EditMode 单测）。
        /// 过滤链：去 Default 前缀（不进随机池）→ 去本局已拥有 → 前置 SS 未满足。
        /// Layer 阶梯与 ClassType 去重在槽位抽取时处理（见 SelectClassCandidatesForSlot）。
        /// </summary>
        public static List<SkillSelectionData> FilterClassSelectionPool(
            List<SkillSelectionData> allRows,
            ICollection<string> selectedSsKeys)
        {
            return FilterClassSelectionPool(allRows, selectedSsKeys, null);
        }

        /// <summary>
        /// 纯函数：ClassSelection 候选池过滤（不依赖 battle / Cfg，便于 EditMode 单测）。
        /// 过滤链：去 Default 前缀（不进随机池）→ 去本局已拥有 → 前置 SS 未满足 → **阵营人口门槛未满足**。
        /// Layer 阶梯与 ClassType 去重在槽位抽取时处理（见 SelectClassCandidatesForSlot）。
        /// </summary>
        /// <param name="teamClassCounts">
        /// 编队各阵营（ClassType）人数；null/空 = 不做门槛过滤（旧调用方 / 单测默认）。
        /// 只有 <see cref="ClassSelectionData.RequireClassCount"/> &gt; 0 且人数不足的卡才被剔除；
        /// 根卡（门槛 0）恒进池。人数口径见 <see cref="BuildClassCountMap"/>。
        /// </param>
        public static List<SkillSelectionData> FilterClassSelectionPool(
            List<SkillSelectionData> allRows,
            ICollection<string> selectedSsKeys,
            IReadOnlyDictionary<ClassSelectionClassType, int> teamClassCounts)
        {
            var pool = new List<SkillSelectionData>();
            if (allRows == null) return pool;

            for (int i = 0; i < allRows.Count; i++)
            {
                var row = allRows[i];
                if (row == null) continue;
                if (row.IsDefaultKey) continue;                                            // Default 前缀默认配置不进池
                if (selectedSsKeys != null && selectedSsKeys.Contains(row.Key)) continue;  // 本局已拥有
                if (!HasClassSelectionParentSsPicked(row, selectedSsKeys)) continue;       // 前置 SS 未满足
                if (!MeetsClassRequirement(row, teamClassCounts)) continue;                 // 阵营人口门槛未满足
                pool.Add(row);
            }
            return pool;
        }

        // 2026-11-09：原「派系（流派）权重」链路（P10BattleHeroPropertyFilter 的 Crit/Ulta/Heal/Pasv +
        // SumClassWeights / GetEffectiveClassWeight / PickClassItemByWeight）已废弃，
        // 2026-11-20 起槽内选卡优先按卡面 SelectWeight（稀有度 25/100/200/400/800/1200）抽取，
        // 未配置时回退门槛档 25/75/150/300，见 P10Ext.ClassRequirement.cs 的
        // GetClassCardWeight / ResolveClassSelectionTierWeights / PickClassItemByTierWeight。

        /// <summary>
        /// 纯函数：单个选项位的候选（Layer 两段阶梯 + ClassType 去重）：
        /// ① layer 命中（layer &lt; 0 视为不筛选，等价于"不限层"）→ ② 不限层补足。
        /// 两段都要求该行的 ClassType 本槽尚未使用。
        /// </summary>
        public static List<SkillSelectionData> SelectClassCandidatesForSlot(
            List<SkillSelectionData> pool,
            int layer,
            HashSet<ClassSelectionClassType> usedTypes)
        {
            return SelectClassCandidatesForSlot(pool, layer, usedTypes, ignoreClassTypeDedupe: false);
        }

        /// <summary>
        /// 纯函数：单个选项位的候选（Layer 两段阶梯 + 可选 ClassType 去重）：
        /// ① layer 命中（layer &lt; 0 视为不筛选，等价于"不限层"）→ ② 不限层补足。
        ///
        /// <paramref name="ignoreClassTypeDedupe"/> = true 时不再要求 ClassType 本槽未使用
        /// （回退到"全部派系技能·不限层"时允许同类型重复，保证面板尽量满 3 张）；
        /// 「同一张卡不重复出现」由调用方的 usedKeys / 已拥有过滤保证，不在此处处理。
        /// </summary>
        public static List<SkillSelectionData> SelectClassCandidatesForSlot(
            List<SkillSelectionData> pool,
            int layer,
            HashSet<ClassSelectionClassType> usedTypes,
            bool ignoreClassTypeDedupe)
        {
            var result = new List<SkillSelectionData>();
            if (pool == null || pool.Count == 0) return result;

            bool TypeUnused(SkillSelectionData d)
            {
                if (ignoreClassTypeDedupe) return true;
                if (usedTypes == null) return true;
                var classData = d as ClassSelectionData;
                return classData == null || !usedTypes.Contains(classData.ClassType);
            }

            // ① 层命中
            for (int i = 0; i < pool.Count; i++)
            {
                var d = pool[i];
                if (layer >= 0 && d.Layer != layer) continue;
                if (!TypeUnused(d)) continue;
                result.Add(d);
            }
            if (result.Count > 0) return result;

            // ② 不限层补足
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

        /// <summary>
        /// 纯函数：单个选项位的**三级阶梯**选择（ClassSelection 本层/本类型凑不满时回退到"全部派系技能"）。
        ///
        /// ⚠ 口径：**三级都要求前置 SS 满足**（回退只放宽 layer / ClassType，绝不放宽前置链）。
        ///   `layerPool` = 本层可选的派系卡（layer 命中且前置 SS 满足）；
        ///   `parentPool` = **全部 layer** 中前置 SS 满足的派系卡，即"所有派系技能"。
        ///
        /// 阶梯（第一个非空即用）：
        ///   ① layerPool + ClassType 去重（由 `dedupeClassType` 决定） —— 本层语义，引导 build 且锁层
        ///   ② parentPool + **不限层** + ClassType 去重（同上） —— 本层凑不满时跨层补位，先保"类型不重复"
        ///   ③ parentPool + **不限层** + 允许同 ClassType —— 仍不够则允许同类型重复，尽量给满选项
        ///
        /// `dedupeClassType = false`（BattleSetting `ClassSelectionTypeDedupe = 0`，当前默认）时 ①② 不再按类型去重，
        /// 此时 ② 的候选集已等于 ③，③ 自然不可达（阶梯结构不变，只是不再需要第三级）。
        ///
        /// 三级都必须满足 `usedKeys`（本面板已出过的卡）；池自身已排除"本局已拥有 / Default 前缀"。
        /// 返回 null = 三级都没有可用卡（调用方应停止补位）。
        /// </summary>
        /// <param name="tier">命中级别：0 = 本层派系卡；1 = 全部派系技能（不限层）；2 = 全部派系技能（不限层 + 允许同 ClassType）</param>
        /// <param name="dedupeClassType">是否按 ClassType 去重（false = 同一流派可出多张）</param>
        /// <param name="tierWeights">
        /// 兜底门槛档位权重（仅卡面 SelectWeight &lt;= 0 时使用；索引 = RequireClassCount 0..3，默认 25/75/150/300，见
        /// <see cref="ResolveClassSelectionTierWeights"/>）。
        /// 卡面 SelectWeight &gt; 0 时优先按卡面权重（2026-11-20 按稀有度 25/100/200/400/800/1200）。
        /// **只在每一级的候选内部决定"哪张胜出"**：不改变 tier 优先级、不改变 Layer / ClassType 去重 / 前置 SS 等筛选。
        /// null 或空 = 均匀随机。
        /// </param>
        public static SkillSelectionData SelectClassItemForSlotTiered(
            List<SkillSelectionData> layerPool,
            List<SkillSelectionData> parentPool,
            int layer,
            HashSet<ClassSelectionClassType> usedTypes,
            HashSet<string> usedKeys,
            System.Random random,
            out int tier,
            bool dedupeClassType = true,
            int[] tierWeights = null)
        {
            bool ignoreTypeDedupe = !dedupeClassType;

            // ① 本层派系卡（按开关决定是否 ClassType 去重）
            var candidates = SelectClassCandidatesForSlot(layerPool, layer, usedTypes, ignoreTypeDedupe);
            candidates = ExcludeUsedKeys(candidates, usedKeys);
            tier = 0;
            if (candidates.Count > 0)
                return PickClassItemByTierWeight(candidates, tierWeights, random);

            // ② 全部派系技能（仍要求前置 SS 满足）：不限层（按开关决定是否 ClassType 去重）
            candidates = SelectClassCandidatesForSlot(parentPool, -1, usedTypes, ignoreTypeDedupe);
            candidates = ExcludeUsedKeys(candidates, usedKeys);
            tier = 1;
            if (candidates.Count > 0)
                return PickClassItemByTierWeight(candidates, tierWeights, random);

            // ③ 全部派系技能（仍要求前置 SS 满足）：不限层 + 允许同 ClassType 重复
            //    （dedupeClassType = false 时 ② 已无类型约束，候选集与 ③ 相同 → 不会走到这里）
            candidates = SelectClassCandidatesForSlot(parentPool, -1, usedTypes, ignoreClassTypeDedupe: true);
            candidates = ExcludeUsedKeys(candidates, usedKeys);
            tier = 2;
            if (candidates.Count > 0)
                return PickClassItemByTierWeight(candidates, tierWeights, random);

            return null;
        }

        /// <summary>纯函数：剔除本面板已出过的卡（usedKeys 为空 / null 时原样返回）。</summary>
        private static List<SkillSelectionData> ExcludeUsedKeys(
            List<SkillSelectionData> candidates, HashSet<string> usedKeys)
        {
            if (candidates == null || candidates.Count == 0) return candidates;
            if (usedKeys == null || usedKeys.Count == 0) return candidates;

            var result = new List<SkillSelectionData>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                var d = candidates[i];
                if (d == null) continue;
                if (usedKeys.Contains(d.Key)) continue;
                result.Add(d);
            }
            return result;
        }

        /// <summary>
        /// 解析「体系卡面板内是否按 ClassType 去重」：
        /// 显式入参优先；否则取 BattleSetting `ClassSelectionTypeDedupe`
        /// （1 = 同一流派最多 1 张；0 / 缺省 / 取不到 setting = 不去重）。
        /// </summary>
        public static bool ResolveClassSelectionTypeDedupe(FsBattleLogic battle, bool? dedupeClassType)
        {
            if (dedupeClassType.HasValue) return dedupeClassType.Value;

            var setting = battle?.P10DataService?.GetBattleSetting();
            return setting != null && setting.IsClassSelectionTypeDedupe;
        }

        /// <summary>
        /// 纯构造（不抽取、不看去重开关）：ClassSelection 两套候选池，供三选一面板与 Adventure SSEL 团队分支共用。
        ///   parentPool = 全部启用行 → 去 Default 前缀 → 去本局已拥有 → **前置 SS 满足**（"所有派系技能"）
        ///   layerPool  = parentPool 中 layer 命中的卡（layer &lt; 0 / 本层无命中 = 与 parentPool 同集合）
        /// 诊断日志在此打印（剔除数量 / 池内容 / 前置未满足明细）。
        /// ⚠ 池构造**不含** ClassType 去重，也**不含**"同一面板同卡不重复"，更**不含档位权重**：
        /// 前两者在槽位抽取阶段处理（`usedTypes` / `usedKeys`），档位权重只在槽内选卡时生效
        /// （`PickClassItemByTierWeight`）。
        /// </summary>
        internal static void BuildClassSelectionPools(
            FsBattleLogic battle,
            int layer,
            out List<SkillSelectionData> layerPool,
            out List<SkillSelectionData> parentPool)
        {
            layerPool = new List<SkillSelectionData>();
            parentPool = new List<SkillSelectionData>();
            if (battle == null || battle.DataService == null) return;

            // 候选池 = 全部启用行 → 去 Default 前缀 → 去本局已拥有 → **前置 SS 满足（必须）** → **阵营人口门槛满足**
            // （判定源是全局 SS 缓存 + 本局编队阵营人数，不依赖任何单位存活；门槛不足的行任何一级都不会入选）
            var selectedSsKeys = battle.GetSelectedSkillKeys();
            var allClassRaw = battle.DataService.GetAllClassSelectionDatas();
            var classCounts = BuildClassCountMap(battle);
            parentPool = FilterClassSelectionPool(allClassRaw, selectedSsKeys, classCounts);
            parentPool.RemoveAll(row => !HasAvailableSkillObtainSelection(battle, row));
            layerPool = SelectClassCandidatesForSlot(parentPool, layer, null);

            // 诊断：逐类给出剔除数量 —— Default 前缀 / 已拥有 / 前置 SS 未满足 / 阵营人口不足
            int defaultCount = 0, ownedCount = 0, parentBlockedCount = 0, classBlockedCount = 0;
            var parentBlockedDesc = new List<string>();
            var classBlockedDesc = new List<string>();
            for (int i = 0; i < allClassRaw.Count; i++)
            {
                var row = allClassRaw[i];
                if (row == null) continue;
                if (row.IsDefaultKey) { defaultCount++; continue; }
                if (selectedSsKeys != null && selectedSsKeys.Contains(row.Key)) { ownedCount++; continue; }
                if (!HasClassSelectionParentSsPicked(row, selectedSsKeys))
                {
                    parentBlockedCount++;
                    parentBlockedDesc.Add($"{row.Key}←前置[{row.parentSkill}]");
                    continue;
                }
                if (!MeetsClassRequirement(row, classCounts))
                {
                    var cd = row as ClassSelectionData;
                    classBlockedCount++;
                    if (cd != null)
                    {
                        classCounts.TryGetValue(cd.ClassType, out int teamCount);
                        classBlockedDesc.Add($"{row.Key}(T{(int)cd.ClassType},需{cd.RequireClassCount},队{teamCount})");
                    }
                    else classBlockedDesc.Add(row.Key);
                }
            }

            P10Log($"[ClassSelection] 全局已选SS数={(selectedSsKeys == null ? 0 : selectedSsKeys.Count)}, raw={allClassRaw.Count}, 剔除: Default={defaultCount}, 已拥有={ownedCount}, 前置未满足={parentBlockedCount}, 阵营人口不足={classBlockedCount}, 派系池(全层,前置+门槛满足)={parentPool.Count}, 本层(layer={layer})命中={layerPool.Count}");
            if (classCounts != null && classCounts.Count > 0)
                P10Log($"[ClassSelection] 编队阵营人数: {string.Join(", ", classCounts.Select(kv => $"T{(int)kv.Key}={kv.Value}"))}");
            if (parentPool.Count > 0)
                P10Log($"[ClassSelection] 派系池 rows: {string.Join(", ", parentPool.Select(d => $"{d.Key}(T{(int)((ClassSelectionData)d).ClassType},L{d.Layer},门槛={((ClassSelectionData)d).RequireClassCount},前置=[{d.parentSkill}])"))}");
            if (parentBlockedDesc.Count > 0)
                P10Log($"[ClassSelection] 前置未满足 rows（不会入选）: {string.Join(", ", parentBlockedDesc)}");
            if (classBlockedDesc.Count > 0)
                P10Log($"[ClassSelection] 阵营人口不足 rows（不会入选）: {string.Join(", ", classBlockedDesc)}");
        }

        /// <summary>
        /// 职业/体系三选一（ClassSelection）：抽取 optionCount 个职业选项。
        ///
        /// 【筛选口径】**不再按稀有度筛选**（Level 列仅作展示/工具用），只按**前置 SS** 筛选：
        ///   去 Default 前缀 → 去本局已拥有 → HasClassSelectionParentSsPicked（ParentSkill = SS 的 id，AND）
        ///   → Layer 两段阶梯（① layer 命中 ② 不限层）→ ClassType 去重（**受开关控制**，见下）。
        /// 判定源是全局 SS 缓存，不依赖任何单位；每个选项统一作用全体 Player Unit。
        ///
        /// 【ClassType 去重开关】`dedupeClassType` 为 null 时取 BattleSetting `ClassSelectionTypeDedupe`
        /// （1 = 同一流派最多 1 张；0 = 不去重、同流派可出多张；**代码默认 0**，表行缺失即不去重）。
        /// 显式传 true / false 可覆盖（测试 / Editor 调试工具用）。
        /// ⚠ 该开关**只**影响"同一面板内同 ClassType 是否可重复出现"，不改变「已拥有 / Default_ / 前置 SS」三条硬约束，
        /// 也不改变"同一张卡不重复出现"（usedKeys）。
        ///
        /// 【本层/本类型不够时的回退】逐槽走三级阶梯（见 <see cref="SelectClassItemForSlotTiered"/>）：
        ///   ① 本层派系卡 → ② **全部派系技能（不限层，前置 SS 仍须满足）** → ③ 全部派系技能（不限层）+ 允许同 ClassType 重复。
        /// 即"本层/本类型凑不满时，回退到从**所有派系技能**中补位"，保证面板尽量满 optionCount 张；
        /// 去重开关关闭时 ③ 与 ② 候选集相同、自然不可达。
        /// ⚠ 回退**只放宽 Layer / ClassType，绝不放宽前置 SS**：前置未满足的卡任何一级都不会入选。
        /// 回退级命中会在日志打 `[全部派系技能·不限层]` / `[全部派系技能·不限层·允许同类型]`。
        /// 不变量：已拥有的卡与 Default 行绝不入选；前置 SS 必须满足；同一面板同一张卡不重复出现。
        ///
        /// 【权重】槽内选卡优先按卡面 `SelectWeight`（2026-11-20 按稀有度 1..6 → 25/100/200/400/800/1200）；
        /// 卡面未配置（<=0）时回退旧的「阵营人口门槛档」权重（`RequireClassCount` 0/1/2/3 → 25/75/150/300，
        /// 见 <see cref="GetClassCardWeight"/> / <see cref="ResolveClassSelectionTierWeights"/> / <see cref="PickClassItemByTierWeight"/>）。
        /// 旧 HeroProperty 派系加权已于 2026-11-09 废弃。
        /// ⚠ 权重**只**决定"同级候选里哪张胜出"：不改变上面任何一条筛选 / 阶梯 / 去重口径，
        /// 也不影响"面板抽满 optionCount 张"（每个候选保底权重 1，池不会被权重清空）。
        /// ⚠ EditorJD 自定义 SSKey（<see cref="FsBattleStartData.CustomClassSelectionKeys"/>）**不加权**，
        /// 按配置顺序直填（debug 语义）。
        ///
        /// 【单阵营过滤（2026-11-25 扩充）】`filterClassType` 非 null 时（Stat SelType 11-15 单个阵营技能三选一）：
        /// 双池（本层 / 全层）先按 ClassType 硬过滤再逐槽抽取，**与前置 SS 同级的硬约束，三级回退不放宽**；
        /// ClassType 去重强制关闭；CustomClassSelectionKeys 不受过滤（debug 语义，与绕过前置 SS 同口径）。
        /// 详见 Docs/specs/2026-11-25_StatProcess_SelType_单阵营单职业扩充_Plan.md。
        /// </summary>
        public static List<BattleSkillSelectionItem> GetClassSelectionItemsByParent(
            FsBattleLogic battle,
            int randSeed,
            int layer = -1,
            int optionCount = 3,
            bool? dedupeClassType = null,
            ClassSelectionClassType? filterClassType = null)
        {
            var result = new List<BattleSkillSelectionItem>();
            if (battle == null)
            {
                UnityEngine.Debug.LogWarning("[ClassSelection] battle 为空，返回空候选");
                return result;
            }

            bool dedupe = ResolveClassSelectionTypeDedupe(battle, dedupeClassType);
            // 单阵营模式（Stat SelType 11-15，单个阵营技能三选一）：池已硬过滤到单一 ClassType，
            // 类型去重无意义（单类型池 + 去重 = 每面板最多 1 张）→ 无视开关强制关闭
            if (filterClassType.HasValue && dedupe)
            {
                dedupe = false;
                P10Log($"[ClassSelection] 单阵营模式 ClassType={(int)filterClassType.Value}({filterClassType.Value})：ClassType 去重强制关闭（单类型池 + 去重 = 每面板最多 1 张）");
            }

            // 兜底档位权重（默认 25/75/150/300；仅卡面 SelectWeight <= 0 时使用；null / 空 = 均匀随机，供纯函数测试）
            var tierWeights = ResolveClassSelectionTierWeights(battle);

            var random = new System.Random(randSeed);
            var usedTypes = new HashSet<ClassSelectionClassType>();
            var usedKeys = new HashSet<string>();

            P10Log($"[ClassSelection] GetClassSelectionItemsByParent randSeed={randSeed} layer={layer} optionCount={optionCount} ClassType去重={(dedupe ? "开" : "关")} 档位权重=[{(tierWeights == null ? "" : string.Join("/", tierWeights))}]（不按稀有度筛选；前置 SS + 阵营人口门槛必须满足，本层不够时回退到全部派系技能·不限层）");

            // ① 先填 EditorJD 自定义 SSKey（绕过前置 SS / Layer，debug 语义；ClassType 去重按开关；**不加档位权重**）
            var customKeys = battle.StartData?.CustomClassSelectionKeys;
            int optionIdx = 0;
            if (customKeys != null)
            {
                foreach (var rawKey in customKeys)
                {
                    if (optionIdx >= optionCount) break;   // 超过 N 只取前 N
                    var data = TryResolveCustomSelectionData(battle, rawKey);
                    if (data == null) continue;
                    var classData = data as ClassSelectionData;
                    if (classData == null) continue;       // 非 ClassSelection 类型跳过
                    if (usedKeys.Contains(data.Key)) continue;  // 自定义项也按"同卡不重复"排重
                    result.Add(new BattleSkillSelectionItem
                    {
                        Id = result.Count,
                        SkillSelectionKey = data.Key,
                        characterId = SkillSelectionData.AllPlayer,
                        SkillLogicType = 0,
                        Weight = 1,
                    });
                    if (dedupe) usedTypes.Add(classData.ClassType);    // 开启去重时：防止默认池再选同类
                    usedKeys.Add(data.Key);
                    optionIdx++;
                }
            }

            // 候选池 = 全部启用行 → 去 Default 前缀 → 去本局已拥有 → **前置 SS 满足（必须）**
            // 回退只放宽 Layer / ClassType：layerPool = 本层派系卡；parentPool = 全层派系卡（"所有派系技能"）
            // （池构造与诊断日志见 BuildClassSelectionPools；判定源是全局 SS 缓存，不依赖任何单位）
            BuildClassSelectionPools(battle, layer, out var allClassLayerPool, out var allClassParentPool);

            // 单阵营硬过滤（Stat SelType 11-15）：与前置 SS 同级——三级回退（本层→全层→允许同 ClassType）不放宽阵营过滤
            //（三级都在过滤后的池内进行）；EditorJD CustomClassSelectionKeys 不受此过滤约束（debug 语义，与绕过前置 SS 同口径）
            if (filterClassType.HasValue)
            {
                allClassLayerPool = FilterClassPoolByClassType(allClassLayerPool, filterClassType.Value);
                allClassParentPool = FilterClassPoolByClassType(allClassParentPool, filterClassType.Value);
                P10Log($"[ClassSelection] 单阵营过滤 ClassType={(int)filterClassType.Value}({filterClassType.Value})：本层池={allClassLayerPool.Count}, 全层池={allClassParentPool.Count}（前置 SS / 阵营人口门槛 / Layer 筛选照旧；该阵营无可用卡时池为空 → 空面板跳过）");
            }

            if (allClassParentPool.Count == 0)
            {
                // 派系池为空（全部已拥有 / 前置全未满足 / 无数据 / 单阵营过滤后无卡）：已有 custom 填充则直接返回，否则保持原 Warning 语义
                if (result.Count > 0) return result;
                UnityEngine.Debug.LogWarning($"[ClassSelection] 候选池为空（全部已拥有或前置 SS 未满足{(filterClassType.HasValue ? $"，或阵营 ClassType={(int)filterClassType.Value}({filterClassType.Value}) 无可用卡" : "")}），layer={layer}");
                return result;
            }

            // 逐槽抽取：三级阶梯（本层派系卡 → 全层派系技能 → 全层派系技能允许同 ClassType），前置 SS 三级都要求满足
            // 槽内选卡按派系权重加权（classWeights 为 null / 空 = 均匀随机，与改造前一致）
            for (; optionIdx < optionCount; optionIdx++)
            {
                var pick = SelectClassItemForSlotTiered(
                    allClassLayerPool, allClassParentPool, layer, usedTypes, usedKeys, random, out int tier,
                    dedupeClassType: dedupe, tierWeights: tierWeights);
                if (pick == null)
                {
                    UnityEngine.Debug.LogWarning($"[ClassSelection] slot={optionIdx} 无候选（本层派系卡与全层派系技能均已用尽），break，当前已出 {result.Count} 张");
                    break; // 没有更多可用卡了（同槽同卡不重复）
                }

                if (dedupe) usedTypes.Add(((ClassSelectionData)pick).ClassType);
                usedKeys.Add(pick.Key);

                var pickClass = (ClassSelectionData)pick;
                result.Add(new BattleSkillSelectionItem
                {
                    Id = result.Count,
                    SkillSelectionKey = pick.Key,
                    characterId = SkillSelectionData.AllPlayer,
                    SkillLogicType = 0,
                    Weight = GetClassCardWeight(pickClass, tierWeights)
                });

                string tierDesc = tier == 2 ? "[全部派系技能·不限层·允许同类型]"
                                : tier == 1 ? "[全部派系技能·不限层]"
                                : "[本层派系卡]";
                P10Log($"[ClassSelection] slot={optionIdx} tier={tier}{tierDesc} ClassType去重={(dedupe ? "开" : "关")}, 已用ClassType=[{string.Join(",", usedTypes)}], 选中={pick.Key}(T{(int)pickClass.ClassType},L{pick.Layer},门槛={pickClass.RequireClassCount},卡权重={GetClassCardWeight(pickClass, tierWeights)},前置=[{pick.parentSkill}])");
            }

            return result;
        }

        /// <summary>
        /// 单阵营硬过滤（纯函数，可单测）：只保留 ClassType 命中的体系卡行（null 池 / 非 ClassSelectionData 行剔除）。
        /// Stat SelType 11-15（单个阵营技能三选一）用；详见 Docs/specs/2026-11-25_StatProcess_SelType_单阵营单职业扩充_Plan.md。
        /// </summary>
        public static List<SkillSelectionData> FilterClassPoolByClassType(
            List<SkillSelectionData> pool, ClassSelectionClassType classType)
        {
            var result = new List<SkillSelectionData>();
            if (pool == null) return result;
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i] is ClassSelectionData cd && cd.ClassType == classType)
                    result.Add(pool[i]);
            }
            return result;
        }

        /// <summary>
        /// 从已生成的技能/体系列表中构建混池三选一（纯函数，不依赖 battle/Cfg，可单测）。
        /// 50/50 掷骰决定 [技能,技能,体系] 或 [体系,体系,技能]。
        /// 槽位 i 取对应列表索引 i 的项 —— 两个生成器槽位 i 均用 luckUpgrade[i]，
        /// 因此该索引映射天然保持「槽位幸运对齐」（展示用 luck 数组无需重组）。
        /// 某槽位缺失时用另一类最后可用项补齐；仍缺则从同类未用项补齐；全程去重；
        /// 最后统一重排 Id = 0..n-1（注意会改写传入项）。
        /// </summary>
        public static List<BattleSkillSelectionItem> BuildMixedItemsFromLists(
            List<BattleSkillSelectionItem> skills,
            List<BattleSkillSelectionItem> classes,
            int randSeed,
            out bool twoSkillFirst)
        {
            twoSkillFirst = new System.Random(randSeed).Next(2) == 0;
            var result = new List<BattleSkillSelectionItem>();
            var usedKeys = new HashSet<string>();

            void TryAdd(List<BattleSkillSelectionItem> src, int idx, List<BattleSkillSelectionItem> other)
            {
                BattleSkillSelectionItem item = null;
                if (idx < src.Count && !usedKeys.Contains(src[idx].SkillSelectionKey))
                    item = src[idx];
                if (item == null && other != null)
                    for (int i = other.Count - 1; i >= 0; i--)
                        if (!usedKeys.Contains(other[i].SkillSelectionKey)) { item = other[i]; break; }
                if (item == null)
                    for (int i = src.Count - 1; i >= 0; i--)
                        if (!usedKeys.Contains(src[i].SkillSelectionKey)) { item = src[i]; break; }
                if (item == null) return;
                usedKeys.Add(item.SkillSelectionKey);
                result.Add(item);
            }

            if (twoSkillFirst)
            {
                TryAdd(skills, 0, classes);
                TryAdd(skills, 1, classes);
                TryAdd(classes, 2, skills);
            }
            else
            {
                TryAdd(classes, 0, skills);
                TryAdd(classes, 1, skills);
                TryAdd(skills, 2, classes);
            }

            for (int i = 0; i < result.Count; i++)
                result[i].Id = i;
            return result;
        }

        /// <summary>
        /// 混池升级（Mixed Upgrade）：混合 SkillSelection 与 ClassSelection 的三选一。
        /// 分别用技能/体系生成器各出一份 3 槽列表（槽位 i 均用 luckUpgrade[i]），
        /// 再经 BuildMixedItemsFromLists 做 50/50 混配（2技能+1体系 或 2体系+1技能）。
        /// 注意（有意为之的不对称）：技能侧仍按稀有度筛选，**体系侧不按稀有度**（只按 ParentSkill=SS 前置；
        /// 本层凑不满时同样回退到"全部派系技能·不限层"补位，是否按 ClassType 去重取
        /// BattleSetting `ClassSelectionTypeDedupe`，见 GetClassSelectionItemsByParent）。
        /// </summary>
        public static List<BattleSkillSelectionItem> GetMixedSelectionItemsByRarity(
            FsBattleLogic battle,
            int rarityLevel,
            int randSeed,
            int[] luckUpgrade)
        {
            var skills = GetSkillSelectionItemByRarity(battle, rarityLevel, randSeed, luckUpgrade);
            // 体系侧：不按稀有度，按 ParentSkill=SS 前置；ClassType 去重开关走 BattleSetting（dedupeClassType 传 null）
            var classes = GetClassSelectionItemsByParent(battle, randSeed);
            return BuildMixedItemsFromLists(skills, classes, randSeed, out _);
        }

        public static string GetBuffCharacterId( SkillSelectionData skillSelectionData)
        {
            if (skillSelectionData.SSType == SkillSelectionType.TeamPropertySkill)
            {
                return SkillSelectionData.AllPlayer;
            }else if ( skillSelectionData.SSType == SkillSelectionType.TeamPropertyUpgrade)
            {
                return SkillSelectionData.Team;
            }
            return SkillSelectionData.None;
        }

        /// <summary>
        /// 从 GetDefaultBuffByRarity 中随机选一个 default buff
        /// </summary>
        private static BattleSkillSelectionItem PickRandomDefaultBuffItem(
            FsBattleLogic battle,
            BattleRarity rarity,
            System.Random random,
            int layer = -1)
        {
            // 默认 Buff 池同样按层过滤（layer = -1 不筛选），层内无默认卡时返回 null（既有少卡语义）
            var defaultBuffs = battle.GetDefaultBuffByRarity(rarity)
                .Where(s => layer == -1 || s.Layer == layer)
                .ToList();
            if (defaultBuffs.Count == 0)
                return null;

            int idx = random.Next(defaultBuffs.Count);
            var skill = defaultBuffs[idx];
            var characterId = GetBuffCharacterId(skill);
            return new BattleSkillSelectionItem
            {
                Id = 0,
                SkillSelectionKey = skill.Key,
                characterId = characterId,
                Weight = 1
            };
        }

        /// <summary>
        /// 降级方案：从所有符合稀有度的技能中随机选择单个
        /// </summary>
        private static BattleSkillSelectionItem GetFallbackSingleBuffItem(
            List<SkillSelectionData> skills,
            System.Random random)
        {
            if (skills.Count == 0)
                return null;

            int idx = random.Next(skills.Count);
            var skill = skills[idx];

            return new BattleSkillSelectionItem
            {
                Id = 0,
                SkillSelectionKey = skill.Key,
                characterId = SkillSelectionData.AllPlayer,
                Weight = 1
            };
        }

        /// <summary>
        /// 降级方案：从符合稀有度且不包含指定属性的技能中随机选择单个
        /// </summary>
        private static (BattleSkillSelectionItem, FsUnitPropertyType) GetFallbackSingleBuffItemExcluding(
            List<SkillSelectionData> skills,
            HashSet<FsUnitPropertyType> excludedProperties,
            System.Random random)
        {
            if (skills.Count == 0)
                return (null, FsUnitPropertyType.None);

            // 过滤掉匹配已选属性的技能
            var availableSkills = skills
                .Where(s => !excludedProperties.Contains(s.PropertyRef))
                .ToList();

            // 如果过滤后没有技能了，使用所有技能
            if (availableSkills.Count == 0)
            {
                availableSkills = skills;
            }

            int idx = random.Next(availableSkills.Count);
            var skill = availableSkills[idx];
            var characterId = GetBuffCharacterId(skill);
            return (new BattleSkillSelectionItem
            {
                Id = 0,
                SkillSelectionKey = skill.Key,
                characterId = characterId,
                Weight = 1
            }, skill.PropertyRef);
        }

        /// <summary>
        /// 格式化权重池为字符串（重载，支持 Dictionary）
        /// </summary>
        private static string FormatWeightPool(Dictionary<FsUnitPropertyType, int> weightPool)
        {
            var parts = new List<string>();
            foreach (var kvp in weightPool)
            {
                parts.Add($"{kvp.Key}:{kvp.Value}");
            }
            return "{" + string.Join(", ", parts) + "}";
        }
        #endregion

        #endregion

        #region PMO 自动生成技能（AutoGenSkill）
        // 详见 Docs/Daily/2026-09-01-PMO自动生成技能.md
        // 自动生成卡 = 属性池（英雄行权重 + 默认基础行权重 - AutoGenSkillWeightThreshold：正值进正向池并按该权重
        //              加权抽取，非正值进负向池等概率随机） × 稀有度模版索引（b） ×
        //              效果模版系数（a） × PropertySelection 数值反查（FsSkillSelectionService.AutoGenPropertyValueIndex）。

        /// <summary>自动生成技能 Key 前缀（不含 "Default" / "SS_" 前缀，避免命中兜底卡与自定义 Key 解析）</summary>
        public const string AutoGenSkillKeyPrefix = "AutoGenSkill_";

        /// <summary>出现率掷骰的种子偏移（独立随机序列，不扰动既有抽卡结果）</summary>
        private const int AutoGenAppearRateSeedOffset = 104729;

        /// <summary>纯自动生成模式的种子偏移</summary>
        private const int AutoGenRoundSeedOffset = 15485863;

        /// <summary>单角色随机属性模式（Stat SelType=9）的选角种子偏移</summary>
        private const int SingleCharacterPropertySeedOffset = 32452843;

        /// <summary>单角色随机属性：同槽换种子重试次数（用于凑齐"标题不同"的卡；保证张数）</summary>
        private const int SingleCharacterPropertyRetryCount = 8;

        /// <summary>卡面数值颜色：正向 #ff8a00</summary>
        private static readonly Color AutoGenPositiveColor = new Color32(0xff, 0x8a, 0x00, 0xff);
        /// <summary>卡面数值颜色：负向 #A14BD9</summary>
        private static readonly Color AutoGenNegativeColor = new Color32(0xA1, 0x4B, 0xD9, 0xff);

        /// <summary>负向属性排除列表（需求方指定）：暴击抵抗 / 命中 / 闪避 / 效果抵抗
        /// （「所有团队属性」因 PropertySelection 无数值，会被数值反查自然剔除）</summary>
        private static readonly HashSet<FsUnitPropertyType> AutoGenNegativeExcluded = new HashSet<FsUnitPropertyType>
        {
            FsUnitPropertyType.CriticalPctDef,
            FsUnitPropertyType.AccuratePct,
            FsUnitPropertyType.DodgePct,
            FsUnitPropertyType.EffectDefPct,
        };

        /// <summary>自动生成技能的一个词条（Value 已含符号：负向词条为负值）</summary>
        public struct AutoGenSkillEntry
        {
            public FsUnitPropertyType Property;
            public NumericOperation Op;
            public int Value;
            public float Coeff;
        }

        /// <summary>
        /// 正向池的一个候选：属性 + **局内权重**。
        /// 局内权重 = 英雄行权重 + 默认（基础）行权重 - <see cref="P10BattleSetting.AutoGenSkillWeightThreshold"/>，恒 &gt; 0。
        /// 正向属性按该权重加权抽取；负向池不用权重（等概率随机）。
        /// </summary>
        public struct AutoGenPropertyCandidate
        {
            public FsUnitPropertyType Property;
            public float Weight;
        }

        /// <summary>属性数值查询委托：(属性, 稀有度) → 加成方式 + 千分制数值</summary>
        public delegate bool AutoGenPropertyValueProvider(FsUnitPropertyType property, out NumericOperation op, out int value);

        /// <summary>
        /// 纯函数：稀有度索引行 → 随机取 1 个有效模版下标（非 -1 的候选里随机）。
        /// 无有效候选返回 -1。
        /// </summary>
        public static int PickAutoGenTemplateIndex(int[] templateIndexRow, System.Random random)
        {
            if (templateIndexRow == null || templateIndexRow.Length == 0)
                return -1;

            int validCount = 0;
            for (int i = 0; i < templateIndexRow.Length; i++)
            {
                if (templateIndexRow[i] >= 0) validCount++;
            }
            if (validCount == 0) return -1;

            int pick = random != null ? random.Next(validCount) : 0;
            for (int i = 0; i < templateIndexRow.Length; i++)
            {
                if (templateIndexRow[i] < 0) continue;
                if (pick == 0) return templateIndexRow[i];
                pick--;
            }
            return -1;
        }

        /// <summary>
        /// 纯函数：效果模版 × 正向/负向属性池 → 词条列表。
        /// - 系数 == 0 → 空槽跳过；&gt; 0 → 正向池；&lt; 0 → 负向池；
        /// - **正向槽按候选的局内权重（<see cref="AutoGenPropertyCandidate.Weight"/>）加权抽取**；
        ///   负向槽在负向池内**等概率随机**抽取；
        /// - 池内只保留「未被本卡使用 + 该稀有度数值反查命中 + ExcelId 有效」的属性；
        /// - 槽位无可用属性（池空 / 全被本卡用过 / 该稀有度无数值 / 值×系数=0）时丢弃该槽；
        ///   系数&lt;0 的负向槽丢弃计入 droppedNegativeSlots。
        /// </summary>
        public static List<AutoGenSkillEntry> BuildAutoGenSkillEntries(
            float[] template,
            IList<AutoGenPropertyCandidate> positivePool,
            List<FsUnitPropertyType> negativePool,
            System.Random random,
            AutoGenPropertyValueProvider getValue,
            out int droppedNegativeSlots)
        {
            var entries = new List<AutoGenSkillEntry>();
            droppedNegativeSlots = 0;

            if (template == null || getValue == null) return entries;

            var used = new HashSet<FsUnitPropertyType>();
            var candidates = new List<(FsUnitPropertyType prop, NumericOperation op, int baseValue, float weight)>();

            for (int i = 0; i < template.Length; i++)
            {
                float coeff = template[i];
                bool wantPositive = coeff > 0f;
                if (!wantPositive && coeff >= 0f) continue;     // 系数 == 0 → 空槽

                candidates.Clear();
                if (wantPositive)
                {
                    if (positivePool != null)
                    {
                        for (int p = 0; p < positivePool.Count; p++)
                        {
                            var candidate = positivePool[p];
                            var prop = candidate.Property;
                            if (candidate.Weight <= 0f) continue;       // 防御：正向候选权重必须 > 0
                            if (used.Contains(prop)) continue;
                            if (GetExcelIdFromPropertyType(prop) == 0) continue;
                            if (!getValue(prop, out var op, out var baseValue)) continue;
                            candidates.Add((prop, op, baseValue, candidate.Weight));
                        }
                    }
                }
                else if (negativePool != null)
                {
                    for (int p = 0; p < negativePool.Count; p++)
                    {
                        var prop = negativePool[p];
                        if (used.Contains(prop)) continue;
                        if (GetExcelIdFromPropertyType(prop) == 0) continue;
                        if (!getValue(prop, out var op, out var baseValue)) continue;
                        candidates.Add((prop, op, baseValue, 1f));      // 负向不参与权重
                    }
                }

                if (candidates.Count == 0)
                {
                    if (!wantPositive) droppedNegativeSlots++;
                    continue;
                }

                int pickIndex = wantPositive
                    ? PickWeightedCandidateIndex(candidates, random)
                    : random.Next(candidates.Count);
                var pick = candidates[pickIndex];

                int value = Mathf.RoundToInt(pick.baseValue * coeff);
                if (value == 0)
                {
                    if (!wantPositive) droppedNegativeSlots++;
                    continue;
                }

                used.Add(pick.prop);
                entries.Add(new AutoGenSkillEntry
                {
                    Property = pick.prop,
                    Op = pick.op,
                    Value = value,
                    Coeff = coeff,
                });
            }

            return entries;
        }

        /// <summary>
        /// 纯函数：按局内权重加权随机取候选下标（权重累积法）。
        /// 权重合计 ≤ 0（不应发生）时退化为等概率，保证始终返回合法下标。
        /// </summary>
        private static int PickWeightedCandidateIndex(
            List<(FsUnitPropertyType prop, NumericOperation op, int baseValue, float weight)> candidates,
            System.Random random)
        {
            float total = 0f;
            for (int i = 0; i < candidates.Count; i++)
                total += Mathf.Max(0f, candidates[i].weight);

            if (total <= 0f) return random.Next(candidates.Count);

            double roll = random.NextDouble() * total;
            float cumulative = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                cumulative += Mathf.Max(0f, candidates[i].weight);
                if (roll < cumulative) return i;
            }

            return candidates.Count - 1;
        }

        /// <summary>纯函数：词条列表 → [PMO]{属性ID#加成类型#数值|...}（无有效词条返回空串）</summary>
        public static string BuildAutoGenPmoConfig(List<AutoGenSkillEntry> entries)
        {
            if (entries == null || entries.Count == 0) return string.Empty;

            var parts = new List<string>();
            for (int i = 0; i < entries.Count; i++)
            {
                int excelId = GetExcelIdFromPropertyType(entries[i].Property);
                if (excelId == 0) continue;
                parts.Add($"{excelId}#{(int)entries[i].Op}#{entries[i].Value}");
            }

            if (parts.Count == 0) return string.Empty;
            return "[PMO]{" + string.Join("|", parts) + "}";
        }

        /// <summary>
        /// 简化属性名的 Language 表 id 偏移：**属性 id + 39 → Language 40..66**（卡面短名）。
        /// 1→40 物攻 / 2→41 物防 / 3→42 法防 / 4→43 生命 / 6→45 攻速 / 7→46 物增 / 8→47 物减 /
        /// 9→48 法增 / 10→49 法减 / 11→50 全增 / 12→51 全减 / 13→52 暴击 / 14→53 抗暴 / 15→54 暴伤 /
        /// 16→55 命中 / 17→56 闪避 / 20→59 法攻 / 21→60 间隔 / 22→61 治疗 / 23→62 受疗 /
        /// 24→63 效命 / 25→64 效抵 / 27→66 回能（= 属性27「充能效率」的卡面短名，全名见 Language 27「能量恢复效率」；
        /// 18/19/26 无对应行 → 逐级回退）。
        /// </summary>
        private const int ShortPropertyLanguageIdOffset = 39;

        /// <summary>
        /// **简化属性名**（逐级回退）：
        /// 1) Language 表 `属性 id + 39`（40..66，卡面短名：物攻/法攻/暴击…）；
        /// 2) `HeroProperty.ShortName`（`DataCfgHeroProperty.GetShortName`，其内部未配置时回退全长名）；
        /// 3) `BattleText` 完整属性名；
        /// 4) 枚举名。
        /// 用途：AutoGen 卡标题，以及「简化描述」模式下 `{prop}/{propN}/{propSec}` 的取值（见 <see cref="GetPropertyDisplayName"/>）。
        /// </summary>
        public static string GetPropertyShortName(FsUnitPropertyType property)
        {
            int heroPropertyId = GetExcelIdFromPropertyType(property);

            if (heroPropertyId > 0)
            {
                // ① Language 表 40..66（需求指定的简化属性名来源）；
                //    仅属性 id 1..27 才有对应行（+39 落 40..66），团队属性 77/80/81/82 不查（否则会命中无关文案）
                if (heroPropertyId <= 27)
                {
                    try
                    {
                        var cfg = DataUtility.GetCfg;
                        if (cfg != null && cfg.LanguageData != null)
                        {
                            var shortName = cfg.LanguageData.GetStr((long)(heroPropertyId + ShortPropertyLanguageIdOffset));
                            if (!string.IsNullOrEmpty(shortName)) return shortName;
                        }
                    }
                    catch (Exception e)
                    {
                        UnityEngine.Debug.LogWarning($"[P10Ext] 读取 Language 简化属性名失败（id={heroPropertyId + ShortPropertyLanguageIdOffset}）：{e.Message}");
                    }
                }

                // ② HeroProperty.ShortName（表里配的「属性简写名称」）
                try
                {
                    var cfg = DataUtility.GetCfg;
                    if (cfg != null && cfg.HeroPropertyData != null)
                    {
                        var shortName = cfg.HeroPropertyData.GetShortName(heroPropertyId);
                        if (!string.IsNullOrEmpty(shortName)) return shortName;
                    }
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogWarning($"[P10Ext] 读取 HeroProperty.ShortName 失败（属性id={heroPropertyId}）：{e.Message}");
                }
            }

            // ③ 完整属性名 → ④ 枚举名
            var fullName = Cfg.Ins.Battle.BattleText.GetPropertyNameByType(property);
            return string.IsNullOrEmpty(fullName) ? property.ToString() : fullName;
        }

        /// <summary>
        /// **`{prop}` 家族的属性显示名（按描述模式双形态）**：
        /// Full  → `BattleText` 完整属性名（历史口径，未改动）；
        /// Brief → <see cref="GetPropertyShortName"/> 简化属性名（Language 属性id+39 → HeroProperty.ShortName → 全名 → 枚举名）。
        /// 被 `ParseDescSkillSelection` 的 `{prop}` / `{propN}` / `{propSec}` 替换统一调用，
        /// 使"简化描述"开关对属性名同样生效（简名 / 全名）。
        /// </summary>
        public static string GetPropertyDisplayName(FsUnitPropertyType property, P10SkillDescMode descMode = P10SkillDescMode.Full)
        {
            if (descMode != P10SkillDescMode.Full)
            {
                var shortName = GetPropertyShortName(property);
                if (!string.IsNullOrEmpty(shortName)) return shortName;
            }

            return Cfg.Ins.Battle.BattleText.GetPropertyNameByType(property);
        }

        /// <summary>
        /// 卡面标题所用的属性 = **第 1 项正向词条**（`Coeff &gt; 0`）的属性；
        /// 全部为负向词条时回退第 1 项；无词条返回 `None`。纯函数，便于单测。
        /// </summary>
        public static FsUnitPropertyType GetAutoGenTitleProperty(List<AutoGenSkillEntry> entries)
        {
            if (entries == null || entries.Count == 0) return FsUnitPropertyType.None;

            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Coeff > 0f) return entries[i].Property;
            }

            return entries[0].Property;
        }

        /// <summary>
        /// 纯函数：词条列表 → 卡面描述**模板** "{name}的{prop1}增加{数值%}，{prop2}降低{数值%}"。
        /// 属性名一律写成 <c>{propN}</c> 占位符（**1-based**，与 <see cref="BuildAutoGenPmoConfig"/> 的 modifier 顺序一一对应，
        /// 无 Excel 属性 id 的词条与 PMO 同步跳过），由 <see cref="ParseDescSkillSelection"/> 按
        /// <see cref="P10SkillDescMode"/> 解析：完整 → 属性全名；简化 → 属性简名。
        /// 因此 AutoGen 卡**不需要**单独的 BriefDesc 列，同一份模板在「简化/完整」开关下自动切换属性名。
        /// 数值仍在此处烘焙（自带颜色与「增加/降低」方向），两种模式数值/颜色一致。
        /// {name} 保留给 ParseDescSkillSelection 按 characterId 解析（英雄名）。
        /// </summary>
        public static string BuildAutoGenSkillDesc(List<AutoGenSkillEntry> entries)
        {
            if (entries == null || entries.Count == 0) return string.Empty;

            string fragments = BuildAutoGenPropertyFragments(entries);
            if (string.IsNullOrEmpty(fragments)) return string.Empty;
            return "{name}的" + fragments;
        }

        /// <summary>
        /// 纯函数：词条列表 → 属性片段 "{prop1}增加X%，{prop2}降低Y%"（**不含** {name} 前缀）。
        /// 供「全队属性提升：...」这类需要自定义前缀的卡面复用；占位符/颜色口径与
        /// <see cref="BuildAutoGenSkillDesc"/> 完全一致。
        /// </summary>
        public static string BuildAutoGenPropertyFragments(List<AutoGenSkillEntry> entries)
        {
            if (entries == null || entries.Count == 0) return string.Empty;

            var fragments = new List<string>();
            int pmoIndex = 0;   // 与 BuildAutoGenPmoConfig 的 parts 下标同口径（跳过无 Excel 属性 id 的词条）
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (GetExcelIdFromPropertyType(entry.Property) == 0) continue;

                pmoIndex++;
                bool positive = entry.Coeff > 0f;
                string number = Mathf.RoundToInt(Mathf.Abs(entry.Value) * 0.1f) + "%";
                string colored = GetStrWithColor(number, positive ? AutoGenPositiveColor : AutoGenNegativeColor);
                fragments.Add($"{{prop{pmoIndex}}}{(positive ? "增加" : "降低")}{colored}");
            }

            return fragments.Count == 0 ? string.Empty : string.Join("，", fragments);
        }

        /// <summary>
        /// 负向属性的「被排除」原因；返回 null 表示该属性可以作为负向候选。
        /// 规则：需求方指定的 4 个属性不进负向池；团队属性（77/80/81/82）也不进（且它们本就无 PropertySelection 数值）。
        /// </summary>
        private static string GetAutoGenNegativeExcludeReason(FsUnitPropertyType property)
        {
            // 团队属性：本身也没有 PropertySelection 数值，单独给文案便于排查
            if (property == FsUnitPropertyType.TeamLucky)      return "团队属性(77 幸运)";
            if (property == FsUnitPropertyType.TeamExperience) return "团队属性(80 经验)";
            if (property == FsUnitPropertyType.TeamLevel)      return "团队属性(81 等级)";
            if (property == FsUnitPropertyType.ExpGainPct)     return "团队属性(82 效率)";

            // 需求方指定的负向排除列表（AutoGenNegativeExcluded 为唯一来源）
            if (!AutoGenNegativeExcluded.Contains(property)) return null;

            switch (property)
            {
                case FsUnitPropertyType.CriticalPctDef: return "负向排除列表(暴击抵抗)";
                case FsUnitPropertyType.AccuratePct:    return "负向排除列表(命中)";
                case FsUnitPropertyType.DodgePct:       return "负向排除列表(闪避)";
                case FsUnitPropertyType.EffectDefPct:   return "负向排除列表(效果抵抗)";
                default:                                return $"负向排除列表({property})";
            }
        }

        /// <summary>
        /// 物理 / 法术互斥（需求方规则）：根据**正向池内容**算出应从负向池剔除的属性集合。
        /// - 正向池含 物理攻击力(Attack) 或 物理增伤(PhysicsDmgPct) → 负向池剔除 法术攻击力(MagicAttack) + 法术增伤(MagicDmgPct)；
        /// - 正向池含 法术攻击力(MagicAttack) 或 法术增伤(MagicDmgPct) → 负向池剔除 物理攻击力(Attack) + 物理增伤(PhysicsDmgPct)；
        /// - 两者都满足（物理+法术双修英雄）→ 四个属性全部剔除。
        /// 纯函数，便于单测。
        /// </summary>
        public static HashSet<FsUnitPropertyType> GetAutoGenCrossExcludedNegativeProperties(
            ICollection<FsUnitPropertyType> positivePool)
        {
            var excluded = new HashSet<FsUnitPropertyType>();
            if (positivePool == null) return excluded;

            bool positiveHasPhysical = positivePool.Contains(FsUnitPropertyType.Attack)
                                       || positivePool.Contains(FsUnitPropertyType.PhysicsDmgPct);
            bool positiveHasMagic = positivePool.Contains(FsUnitPropertyType.MagicAttack)
                                    || positivePool.Contains(FsUnitPropertyType.MagicDmgPct);

            if (positiveHasPhysical)
            {
                excluded.Add(FsUnitPropertyType.MagicAttack);
                excluded.Add(FsUnitPropertyType.MagicDmgPct);
            }
            if (positiveHasMagic)
            {
                excluded.Add(FsUnitPropertyType.Attack);
                excluded.Add(FsUnitPropertyType.PhysicsDmgPct);
            }

            return excluded;
        }

        /// <summary>
        /// 正常 SkillSelection 流程的「出现率替换」：逐槽独立掷骰，命中则把该槽换成同一英雄的自动生成卡。
        /// 使用独立随机序列（randSeed + 固定偏移），因此不改动既有抽卡结果。
        /// 生成失败（未配置模版 / 无可用池）时保留原卡。
        /// </summary>
        public static List<BattleSkillSelectionItem> ApplyAutoGenSkillAppearRate(
            FsBattleLogic battle,
            List<BattleSkillSelectionItem> items,
            int rarityLevel,
            int[] luckUpgrade,
            int randSeed)
        {
            if (battle == null || items == null || items.Count == 0) return items;

            var setting = battle.P10DataService.GetBattleSetting();
            float rate = setting != null ? setting.AutoGenSkillAppearRate : 0f;
            if (rate <= 0f) return items;

            var random = new System.Random(randSeed + AutoGenAppearRateSeedOffset);
            for (int i = 0; i < items.Count; i++)
            {
                if (random.NextDouble() >= rate) continue;

                var item = items[i];
                if (item == null || string.IsNullOrEmpty(item.characterId)) continue;

                var unit = battle.EntityService.FindUnitByCharacterId(item.characterId);
                if (unit == null) continue;

                var card = GenerateAutoGenSkillCard(battle, unit, ResolveSlotRarity(rarityLevel, luckUpgrade, i), randSeed, i);
                if (card == null) continue;

                items[i] = card;
            }

            return items;
        }

        /// <summary>
        /// 「只出自动生成卡」的候选生成（P10UpgradeMode.AutoGenSkill，Default / Exp / Stat 三条链路共用）。
        /// 英雄独立规划：与技能池是否还有合法牌无关，保证技能出完后期仍能出卡。
        /// </summary>
        public static List<BattleSkillSelectionItem> GetAutoGenSelectionItemsByRarity(
            FsBattleLogic battle,
            int rarityLevel,
            int randSeed,
            int[] luckUpgrade,
            int layer = -1)
        {
            var result = new List<BattleSkillSelectionItem>();
            if (battle == null) return result;

            int selectCount = Cfg.Ins.Battle.GetSkillSelectionCount();
            var random = new System.Random(randSeed + AutoGenRoundSeedOffset);
            var characterIds = PlanAutoGenSkillCharacters(battle, selectCount, random);

            for (int i = 0; i < characterIds.Count && i < selectCount; i++)
            {
                var unit = battle.EntityService.FindUnitByCharacterId(characterIds[i]);
                if (unit == null) continue;

                var card = GenerateAutoGenSkillCard(battle, unit, ResolveSlotRarity(rarityLevel, luckUpgrade, i), randSeed, i);
                if (card == null) continue;

                result.Add(card);
            }

            for (int i = 0; i < result.Count; i++)
                result[i].Id = i;

            return result;
        }

        /// <summary>
        /// 【单角色随机属性 · Stat SelType=9】AutoGen 路线：
        /// 先随机选 1 个存活我方角色（按 Data.Id 去重 + 英雄属性过滤行可用），再为该角色生成 selectCount 张 AutoGen 属性卡。
        /// 与 AutoGenSkill=6 的差别只有选角：这里多张卡都属于**同一个角色**（characterId 相同），结算也只作用于该角色。
        /// 保证张数（需求方要求"卡不应该不足"）：
        ///   ① 同一角色内换种子重试，优先凑齐"标题属性不同"的卡；
        ///   ② 仍不足 → 按确定序换下一个角色重试整组（种子与顺序均确定，回放可复现）；
        ///   ③ 全部角色都不足 → 返回张数最多的那一组并告警（正常配置下恒为 selectCount 张）。
        /// layer 参数仅为与其它 Get* 接口对齐，本模式与 AutoGen 一样不参与层筛选。
        /// </summary>
        public static List<BattleSkillSelectionItem> GetSingleCharacterAutoGenItems(
            FsBattleLogic battle,
            int rarityLevel,
            int randSeed,
            int[] luckUpgrade = null,
            int layer = -1)
        {
            return GetSingleCharacterAutoGenItemsEx(battle, rarityLevel, randSeed, luckUpgrade, layer,
                null, null, out _);
        }

        /// <summary>
        /// 【单角色随机属性 · Stat SelType=9】Count 多轮轮换扩展：
        /// - excludedCharacterIds：本事件此前轮次已出过卡的角色（优先从剩余角色里选；剔除后为空则回退全池 = 允许重复）；
        /// - forcedCharacterId：刷新重抽时锁定本轮已选角色（只重抽该角色的 selectCount 张卡，不换人）；
        /// - pickedCharacterId：输出本轮最终选中的角色 Id。
        /// 不传新参数时与旧接口行为完全一致。
        /// </summary>
        public static List<BattleSkillSelectionItem> GetSingleCharacterAutoGenItemsEx(
            FsBattleLogic battle,
            int rarityLevel,
            int randSeed,
            int[] luckUpgrade,
            int layer,
            ICollection<string> excludedCharacterIds,
            string forcedCharacterId,
            out string pickedCharacterId)
        {
            pickedCharacterId = null;
            var result = new List<BattleSkillSelectionItem>();
            if (battle == null) return result;

            int selectCount = Cfg.Ins.Battle.GetSkillSelectionCount();
            var random = new System.Random(randSeed + SingleCharacterPropertySeedOffset);
            var candidates = PlanSingleCharacterAutoGenCandidates(battle);
            if (candidates.Count == 0)
            {
                UnityEngine.Debug.LogWarning("[SingleCharacterProperty] 无候选角色（无存活我方单位 / 均无英雄属性过滤行）→ 空候选");
                return result;
            }

            // 本轮候选池：锁定角色 > 排除已选角色 > 全池（允许重复）
            List<FsUnitLogic> pool = candidates;
            bool isForced = false;
            if (!string.IsNullOrEmpty(forcedCharacterId))
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (candidates[i] != null && candidates[i].Data != null
                        && candidates[i].Data.Id == forcedCharacterId)
                    {
                        pool = new List<FsUnitLogic> { candidates[i] };
                        isForced = true;
                        break;
                    }
                }
            }
            if (!isForced && excludedCharacterIds != null && excludedCharacterIds.Count > 0)
            {
                var filtered = new List<FsUnitLogic>();
                for (int i = 0; i < candidates.Count; i++)
                {
                    var unit = candidates[i];
                    if (unit == null || unit.Data == null) continue;
                    if (!excludedCharacterIds.Contains(unit.Data.Id)) filtered.Add(unit);
                }
                if (filtered.Count > 0) pool = filtered;
            }

            FsUnitLogic pickedUnit;
            result = PickSingleCharacterCardsFromPool(battle, pool, random, rarityLevel, randSeed,
                luckUpgrade, selectCount, out pickedUnit);

            // 不同角色凑不齐卡时，回退全池（允许重复）保证张数
            if (result.Count < selectCount && !isForced && pool != candidates)
            {
                FsUnitLogic fullUnit;
                var fullCards = PickSingleCharacterCardsFromPool(battle, candidates, random, rarityLevel,
                    randSeed, luckUpgrade, selectCount, out fullUnit);
                if (fullCards.Count > result.Count)
                {
                    result = fullCards;
                    pickedUnit = fullUnit;
                }
            }

            pickedCharacterId = pickedUnit != null && pickedUnit.Data != null ? pickedUnit.Data.Id : null;

            P10Log($"[SingleCharacterProperty] 选中角色={(pickedCharacterId ?? "<none>")} randSeed={randSeed} rarity={rarityLevel} luck=[{(luckUpgrade == null ? "" : string.Join(",", luckUpgrade))}] excluded={(excludedCharacterIds == null ? 0 : excludedCharacterIds.Count)} forced={(string.IsNullOrEmpty(forcedCharacterId) ? "-" : forcedCharacterId)} → 生成 {result.Count}/{selectCount} 张（同角色 {selectCount} 张属性卡）");

            if (result.Count < selectCount)
            {
                UnityEngine.Debug.LogWarning($"[SingleCharacterProperty] 仅生成 {result.Count}/{selectCount} 张卡（角色={(pickedCharacterId ?? "<none>")}，rarity={rarityLevel}）→ 面板会少卡；请检查该角色在 AutoGen 属性池/模版中是否有足够可用属性");
            }

            return result;
        }

        /// <summary>从给定角色池里按确定序挑一个能出满 selectCount 张卡的角色；都不满则取张数最多的。</summary>
        private static List<BattleSkillSelectionItem> PickSingleCharacterCardsFromPool(
            FsBattleLogic battle,
            List<FsUnitLogic> pool,
            System.Random random,
            int rarityLevel,
            int randSeed,
            int[] luckUpgrade,
            int selectCount,
            out FsUnitLogic pickedUnit)
        {
            pickedUnit = null;
            if (pool == null || pool.Count == 0) return new List<BattleSkillSelectionItem>();

            List<BattleSkillSelectionItem> best = null;
            FsUnitLogic bestUnit = null;
            int start = random.Next(pool.Count);
            for (int attempt = 0; attempt < pool.Count; attempt++)
            {
                var unit = pool[(start + attempt) % pool.Count];
                var cards = BuildAutoGenItemsForSingleCharacter(battle, unit, rarityLevel, randSeed, luckUpgrade, selectCount);
                if (cards.Count >= selectCount)
                {
                    pickedUnit = unit;
                    return cards;
                }
                if (best == null || cards.Count > best.Count)
                {
                    best = cards;
                    bestUnit = unit;
                }
            }

            pickedUnit = bestUnit;
            return best ?? new List<BattleSkillSelectionItem>();
        }

        /// <summary>单角色随机属性：候选角色 = 存活我方单位（按 Data.Id 去重 + 英雄属性过滤行可用），按 Id 排序保证确定序。</summary>
        private static List<FsUnitLogic> PlanSingleCharacterAutoGenCandidates(FsBattleLogic battle)
        {
            var result = new List<FsUnitLogic>();
            if (battle == null) return result;

            var alive = new List<FsUnitLogic>();
            battle.EntityService.CollectAlivePlayerUnits(alive);
            var seen = new HashSet<string>();
            for (int i = 0; i < alive.Count; i++)
            {
                var unit = alive[i];
                if (unit == null || unit.Data == null || string.IsNullOrEmpty(unit.Data.Id)) continue;
                if (!seen.Add(unit.Data.Id)) continue;
                if (!battle.DataService.HasBattleHeroPropertyFilter(unit.Data.Id)) continue;
                result.Add(unit);
            }
            result.Sort((a, b) => string.CompareOrdinal(a.Data.Id, b.Data.Id));
            return result;
        }

        /// <summary>
        /// 为指定角色生成 count 张 AutoGen 属性卡（与 AutoGenSkill=6 的生成完全同构）：
        /// 逐槽换种子重试以拿到"标题不同"的卡；重试仍重复时用最后一张兜底（允许同标题不同数值），保证张数。
        /// 注：重试会额外生成一些未入选的运行时卡（Key 含 seedIndex，不会污染面板），数量很小可接受。
        /// </summary>
        private static List<BattleSkillSelectionItem> BuildAutoGenItemsForSingleCharacter(
            FsBattleLogic battle,
            FsUnitLogic unit,
            int rarityLevel,
            int randSeed,
            int[] luckUpgrade,
            int count)
        {
            var cards = new List<BattleSkillSelectionItem>();
            if (unit == null) return cards;

            var usedNames = new HashSet<string>();
            for (int slot = 0; slot < count; slot++)
            {
                BattleSkillSelectionItem picked = null;
                BattleSkillSelectionItem duplicateFallback = null;
                var slotRarity = ResolveSlotRarity(rarityLevel, luckUpgrade, slot);

                // 同槽换种子重试：优先取"标题（卡名）不同"的卡；slotIndex 参与模板/词条随机
                for (int retry = 0; retry < SingleCharacterPropertyRetryCount; retry++)
                {
                    int seedIndex = slot * 13 + retry;
                    var card = GenerateAutoGenSkillCard(battle, unit, slotRarity, randSeed, seedIndex);
                    if (card == null) continue;
                    duplicateFallback = card;
                    // BattleSkillSelectionItem 本身不带 name：卡名在注册的 SkillSelectionData 里。
                    var cardData = battle.DataService.GetSkillSelectionData(card);
                    string cardName = (cardData != null && !string.IsNullOrEmpty(cardData.name))
                        ? cardData.name
                        : (card.SkillSelectionKey ?? string.Empty);
                    if (usedNames.Add(cardName))
                    {
                        picked = card;
                        break;
                    }
                }

                if (picked == null) picked = duplicateFallback;   // 兜底：允许同标题不同数值，保证张数
                if (picked == null) break;                         // 该角色在该品质下确实无卡可出

                picked.Id = cards.Count;
                cards.Add(picked);
            }

            return cards;
        }

        /// <summary>槽位稀有度：clamp(基础稀有度 + 该槽幸运升级, 1..6)，与既有技能卡口径一致</summary>
        private static BattleRarity ResolveSlotRarity(int rarityLevel, int[] luckUpgrade, int slotIndex)
        {
            int luck = (luckUpgrade != null && slotIndex < luckUpgrade.Length) ? luckUpgrade[slotIndex] : 0;
            return (BattleRarity)Mathf.Clamp(rarityLevel + luck, (int)BattleRarity.Common, (int)BattleRarity.Mythic);
        }

        /// <summary>
        /// 自动生成模式的英雄独立规划：存活我方单位 + 英雄 filter 可用性过滤，
        /// 优先级 = 最近选择的英雄 → 重点英雄组（曝光债降序）→ 意图+曝光债权重竞争。
        /// </summary>
        private static List<string> PlanAutoGenSkillCharacters(FsBattleLogic battle, int needCount, System.Random random)
        {
            var result = new List<string>();
            if (battle == null || needCount <= 0) return result;

            var alive = new List<FsUnitLogic>();
            battle.EntityService.CollectAlivePlayerUnits(alive);

            var validIds = new List<string>();
            foreach (var unit in alive)
            {
                if (unit == null || unit.Data == null || string.IsNullOrEmpty(unit.Data.Id)) continue;
                if (validIds.Contains(unit.Data.Id)) continue;
                if (!HasAutoGenHeroFilter(battle, unit.Data.Id)) continue;
                validIds.Add(unit.Data.Id);
            }
            if (validIds.Count == 0) return result;

            // 1) 回应玩家上一轮刚做出的选择
            var recentPicked = battle.GetRecentSkillSelectionPickedHeroes();
            if (recentPicked != null)
            {
                for (int i = recentPicked.Count - 1; i >= 0; i--)
                {
                    var recentId = recentPicked[i];
                    if (string.IsNullOrEmpty(recentId) || !validIds.Contains(recentId) || result.Contains(recentId)) continue;
                    result.Add(recentId);
                    break;
                }
            }

            // 2) 重点英雄组：曝光债高的优先
            var focusIds = battle.GetSkillSelectionFocusHeroIds(validIds)
                .Where(id => !result.Contains(id))
                .OrderByDescending(id => battle.GetSkillSelectionOfferDebtScore(id))
                .ThenBy(_ => random.Next())
                .ToList();
            foreach (var id in focusIds)
            {
                if (result.Count >= needCount) break;
                result.Add(id);
            }

            // 3) 剩余开放位：意图 + 曝光债 加权竞争
            while (result.Count < needCount)
            {
                var pool = validIds.Where(id => !result.Contains(id)).ToList();
                if (pool.Count == 0) break;

                var scores = new Dictionary<string, int>();
                foreach (var id in pool)
                {
                    scores[id] = Mathf.Max(1, battle.GetSkillSelectionIntentScore(id) + battle.GetSkillSelectionOfferDebtScore(id));
                }

                var pick = WeightedPickCharacterFromScores(scores, random);
                if (string.IsNullOrEmpty(pick)) break;
                result.Add(pick);
            }

            return result.Distinct().Take(needCount).ToList();
        }

        /// <summary>
        /// 该单位是否存在可用的英雄属性过滤数据（英雄行 / 默认基础行合并后非空）。
        /// 判定统一走 <see cref="FsBattleDataService.HasBattleHeroPropertyFilter"/>，不再各处硬编码默认行 Key。
        /// </summary>
        private static bool HasAutoGenHeroFilter(FsBattleLogic battle, string unitId)
        {
            return battle.DataService.HasBattleHeroPropertyFilter(unitId);
        }

        /// <summary>
        /// 构建自动生成卡的正向 / 负向属性池：
        /// 1) **有效权重** = 英雄行权重 + 默认（基础）行权重（统一入口 <see cref="FsBattleDataService.TryBuildEffectiveHeroPropertyWeights"/>，
        ///    两行缺失均按 0；英雄行取不到时只剩基础行）；
        /// 2) 局内权重 = 有效权重 - <see cref="P10BattleSetting.AutoGenSkillWeightThreshold"/>：
        ///    &gt; 0 → 正向候选（携带该权重，供加权抽取）；&lt;= 0 → 负向候选（等概率随机）；
        /// 3) 两个池都要求「该稀有度 PropertySelection 数值反查命中」且「ExcelId 可反查」；
        /// 4) 负向候选再剔除：负向排除列表（暴击抵抗/命中/闪避/效果抵抗）+ 团队属性（77/80/81/82）；
        /// 5) **物理/法术互斥**：正向池含物理(攻击力/增伤) → 负向池剔除法术(攻击力/增伤)；反向同理（两者都含则四个全剔除）；
        /// 6) 按枚举值排序，保证同种子结果可复现。
        /// </summary>
        private static void BuildAutoGenPropertyPools(
            FsBattleLogic battle,
            FsUnitLogic unit,
            BattleRarity rarity,
            P10BattleSetting setting,
            out List<AutoGenPropertyCandidate> positivePool,
            out List<FsUnitPropertyType> negativePool)
        {
            positivePool = new List<AutoGenPropertyCandidate>();
            negativePool = new List<FsUnitPropertyType>();

            float threshold = setting != null ? setting.AutoGenSkillWeightThreshold : 5f;

            if (!battle.DataService.TryBuildEffectiveHeroPropertyWeights(unit.Data.Id, out var effectiveWeights)
                || effectiveWeights.Count == 0)
            {
                UnityEngine.Debug.LogWarning($"[AutoGenSkill] 单位 {unit.Data.Id} 取不到英雄属性过滤行（英雄行与默认行都为空）→ 正向/负向池均为空，本次不生成");
                return;
            }

            // 按枚举值升序遍历，保证同种子下池内容与顺序稳定
            var orderedColumns = new List<KeyValuePair<FsUnitPropertyType, int>>(effectiveWeights);
            orderedColumns.Sort((a, b) => ((int)a.Key).CompareTo((int)b.Key));

            foreach (var kvp in orderedColumns)
            {
                var prop = kvp.Key;

                // 两个池都要求数值反查命中 + ExcelId 有效（否则出不了数值/PMO）
                if (!battle.TryGetAutoGenPropertyValue(prop, rarity, out _, out _)) continue;
                if (GetExcelIdFromPropertyType(prop) == 0) continue;

                float inBattleWeight = kvp.Value - threshold;    // 局内权重
                if (inBattleWeight > 0f)
                {
                    positivePool.Add(new AutoGenPropertyCandidate { Property = prop, Weight = inBattleWeight });
                }
                else if (GetAutoGenNegativeExcludeReason(prop) == null)
                {
                    negativePool.Add(prop);
                }
            }

            // —— 物理 / 法术互斥（需求方规则）——
            // 正向池已含物理攻击力/物理增伤 → 负向池剔除法术攻击力/法术增伤；反向同理。
            var crossExcluded = GetAutoGenCrossExcludedNegativeProperties(
                positivePool.Select(c => c.Property).ToList());
            if (crossExcluded.Count > 0)
            {
                negativePool.RemoveAll(p => crossExcluded.Contains(p));
            }

            positivePool.Sort((a, b) => ((int)a.Property).CompareTo((int)b.Property));
            negativePool.Sort((a, b) => ((int)a).CompareTo((int)b));
        }

        /// <summary>
        /// 生成一张 PMO 自动生成技能卡（含运行时注册三件套）。
        /// 返回 null 表示本次无法生成（调用方降级：出现率替换保留原卡 / 纯模式少一张）。
        /// </summary>
        private static BattleSkillSelectionItem GenerateAutoGenSkillCard(
            FsBattleLogic battle,
            FsUnitLogic unit,
            BattleRarity rarity,
            int randSeed,
            int slotIndex)
        {
            if (battle == null || unit == null || unit.Data == null) return null;

            var setting = battle.P10DataService.GetBattleSetting();

            // ① 稀有度索引行 → 随机取 1 套效果模版
            var indexTable = setting.AutoGenSkillRarityTemplateIndex;
            if (indexTable == null || indexTable.Length == 0)
            {
                UnityEngine.Debug.LogWarning("[AutoGenSkill] 未配置 AutoGenSkillRarityTemplateIndex，本次不生成自动生成卡");
                return null;
            }

            int rarityIndex = Mathf.Clamp(RarityToIndex(rarity), 0, (int)BattleRarity.Mythic - 1);
            int rowIndex = Mathf.Min(rarityIndex, indexTable.Length - 1);   // 行数不足 6 时按最后一行兜底
            var templateRandom = new System.Random(randSeed + slotIndex * 1000 + 17);
            int templateIndex = PickAutoGenTemplateIndex(indexTable[rowIndex], templateRandom);

            var templates = setting.AutoGenSkillEffectTemplates;
            if (templateIndex < 0 || templates == null || templateIndex >= templates.Length)
            {
                UnityEngine.Debug.LogWarning($"[AutoGenSkill] 稀有度 {rarity}(row={rowIndex}) 无有效效果模版候选（templateIndex={templateIndex}, 模版数={(templates == null ? 0 : templates.Length)}），本次不生成");
                return null;
            }
            var template = templates[templateIndex];

            // ② 正向 / 负向属性池（局内权重 = 英雄行权重 + 默认基础行权重 - AutoGenSkillWeightThreshold）
            BuildAutoGenPropertyPools(battle, unit, rarity, setting, out var positivePool, out var negativePool);
            if (positivePool.Count == 0)
            {
                UnityEngine.Debug.LogWarning($"[AutoGenSkill] 英雄 {unit.Data.Id} 稀有度 {rarity} 无可用正向属性池（英雄+基础权重均未超过阈值 {setting.AutoGenSkillWeightThreshold}、无数值或全被排除），本次不生成");
                return null;
            }

            // ③ 词条合成
            var entryRandom = new System.Random(randSeed + slotIndex * 1000 + 31);
            AutoGenPropertyValueProvider provider = (FsUnitPropertyType property, out NumericOperation op, out int value) =>
                battle.TryGetAutoGenPropertyValue(property, rarity, out op, out value);

            var entries = BuildAutoGenSkillEntries(template, positivePool, negativePool, entryRandom, provider,
                out int droppedNegativeSlots);

            if (entries.Count == 0)
            {
                UnityEngine.Debug.LogWarning($"[AutoGenSkill] 英雄 {unit.Data.Id} 稀有度 {rarity} 模版[{templateIndex}] 未合成出任何词条（负向槽丢弃 {droppedNegativeSlots}），本次不生成");
                return null;
            }

            string pmoConfig = BuildAutoGenPmoConfig(entries);
            if (string.IsNullOrEmpty(pmoConfig))
            {
                UnityEngine.Debug.LogWarning($"[AutoGenSkill] 英雄 {unit.Data.Id} 稀有度 {rarity} 词条无法构成有效 PMO，本次不生成");
                return null;
            }

            // ④ 构卡（desc 为**模板**：{name} → 英雄名；{propN} → 属性名（完整/简化随描述模式），
            //    两者都由 ParseDescSkillSelection 按 characterId + descMode 解析）
            string key = $"{AutoGenSkillKeyPrefix}{unit.Data.Id}_{(int)rarity}_{randSeed}_{slotIndex}";
            string desc = BuildAutoGenSkillDesc(entries);
            // 卡面标题按「第 1 项**正向**属性」变化（无正向词条时回退第 1 项）：
            // BattleText 专属名优先，否则「简化属性名 + 强化」（可在 P10BattleText 配 AutoGenSkillName_{属性}）
            var titleProperty = GetAutoGenTitleProperty(entries);
            string cardName = Cfg.Ins.Battle.BattleText.GetAutoGenSkillName(titleProperty, GetPropertyShortName(titleProperty));
            string icon = ResolveHeroNormalAttackIcon(battle, unit);

            var ssData = new SkillSelectionData
            {
                Key = key,
                Enable = true,
                icon = icon,
                name = cardName,
                desc = desc,
                Rarity = rarity,
                // AutoGen 卡是**单个英雄**的加强（characterId = 该英雄单位，结算也只作用于该单位），
                // 因此 affectRange 必须是 Self。此前误填 AllFriendUnit → BCU 播报「全队获得了技能…」，
                // 与实际只加强单个角色不符（ParseSkillGainDesc 以 affectRange 判定全队语境）。
                affectRange = SkillSelectionAffectRange.Self,
                SSType = SkillSelectionType.TeamPropertySkill,
                parentSkill = "",
                parentSelection = "",
                UnitRef = unit.Data.Id,
                PropertyRef = entries[0].Property,
                LogicType = P10SkillLogicType.Default,
                Layer = -1,
                skillData = SS_SkillData.Create(key, false, "tmpl_prop", null, pmoConfig),
                skillDataSec = SS_SkillData.Create(key, true, null, null, null),
            };

            // ⑤ 运行时注册三件套：Selection 覆盖层 + 派生技能参数 + 工厂类型
            battle.DataService.RecordRuntimeSkillSelectionData(ssData);

            var param = Parse2SkillParameterData_Property(ssData.skillData, ssData);
            battle.DataService.RecordSkillParameterData(param, true);
            if (!battle.DataService.HasFactoryType(param.Key))
            {
                battle.DataService.RecordFactoryType(param.Key, typeof(SkillProperty));
            }

            return new BattleSkillSelectionItem
            {
                Id = slotIndex,
                SkillSelectionKey = key,
                characterId = unit.Data.Id,
                SkillLogicType = 0,
                Weight = 1,
            };
        }

        /// <summary>
        /// 自动生成卡的图标：英雄「普攻」技能图标（P10BattleSkillParameter.Icon）；
        /// 解析不到时回退英雄技能头像（DRHero.Icon_SkillHead，与卡面小头像同源）；再空返回空串。
        /// </summary>
        private static string ResolveHeroNormalAttackIcon(FsBattleLogic battle, FsUnitLogic unit)
        {
            if (battle == null || unit == null || unit.Data == null) return string.Empty;

            int heroId = unit.HeroId;
            string icon = null;
            string atkKey = null;
            string atkIcon = null;

            try
            {
                var unitData = battle.P10DataService.DataService.GeUnitTypeData(unit.Data.Id);
                ResolveHeroSkillSlots(battle, unit, unitData, heroId, unit.Property.Get(FsUnitPropertyType.Star),
                    out var atkSkill, out _, out _, out _);

                if (atkSkill != null)
                {
                    atkKey = atkSkill.Key;
                    atkIcon = atkSkill.Icon;
                    icon = atkSkill.Icon;
                    if (string.IsNullOrEmpty(icon))
                    {
                        var cfg = DataUtility.GetCfg;
                        if (cfg != null && cfg.P10BattleSkillParameterData != null)
                            icon = cfg.P10BattleSkillParameterData.GetIcon(atkSkill.Key);
                    }
                }
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning($"[AutoGenSkill] 解析英雄 {heroId} 普攻图标异常（回退英雄技能头像）: {e.Message}");
            }

            // 回退：HeroStarSkill 槽位解析不到普攻时，直接从 P10BattleSkillParameter 全表找该英雄的普攻行。
            // 只接受 SkillType==Attack，或 SKI_ 开头且含 _atk 的行（避免误取 SEL* 技能选择卡图标）。
            if (string.IsNullOrEmpty(icon) && battle.DataService != null)
            {
                try
                {
                    foreach (var p in battle.DataService.GetAllSkillParameterData())
                    {
                        if (p == null || string.IsNullOrEmpty(p.Icon)) continue;
                        if (!int.TryParse(p.HeroId, out int pHeroId) || pHeroId != heroId) continue;
                        bool isAtk = p.SkillType == P10BattleSkillType.Attack
                            || (!string.IsNullOrEmpty(p.Key) && p.Key.StartsWith("SKI_") && p.Key.Contains("_atk"));
                        if (!isAtk) continue;
                        icon = p.Icon;
                        break;
                    }
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogWarning($"[AutoGenSkill] 英雄 {heroId} 普攻图标全表回退异常: {e.Message}");
                }
            }

            P10Log($"[AutoGenSkill][Icon] hero={heroId} atkKey={atkKey ?? "<null>"} atkIcon={atkIcon ?? "<null>"} → icon={icon ?? "<null>"}");

            if (!string.IsNullOrEmpty(icon)) return icon;

            var heroData = GetHeroDataById(heroId);
            if (heroData != null && !string.IsNullOrEmpty(heroData.Icon_SkillHead))
                return heroData.Icon_SkillHead;

            return string.Empty;
        }

        /// <summary>按 HeroId 取 DRHero 表行（<=0 或查不到返回 null）</summary>
        private static DRHero GetHeroDataById(int heroId)
        {
            if (heroId <= 0) return null;
            var heroTable = GameEntry.DataTable.GetDataTable<DRHero>();
            if (heroTable == null) return null;
            return heroTable.GetAllDataRows().FirstOrDefault(x => x.Id == heroId);
        }

        /// <summary>按 HeroId 取英雄名称（查不到返回 null，供 {name} 兜底解析）</summary>
        private static string GetHeroNameById(int heroId)
        {
            var heroData = GetHeroDataById(heroId);
            return heroData != null ? heroData.Name : null;
        }
        #endregion

        #region  Upgrade 相关
        /// <summary>
        /// 升级波次 TitleDisplay 标题：按 P10UpgradeMode 取文案（Default / Exp 两条链路共用同一套模式语义）。
        /// BattleText 属 Game.Hotfix 程序集，无法引用 P10UpgradeMode，故映射放在此处。
        /// None / 异常值回退 UpgradeName。
        /// </summary>
        static public string GetUpgradeModeTitle(P10UpgradeMode mode)
        {
            var text = Cfg.Ins.Battle.BattleText;
            switch (mode)
            {
                case P10UpgradeMode.Skill:            return PickTitle(text.SkillUpgradeTitle, text.UpgradeName);
                case P10UpgradeMode.Class:            return PickTitle(text.ClassUpgradeTitle, text.UpgradeName);
                case P10UpgradeMode.Mixed:            return PickTitle(text.MixedUpgradeTitle, text.UpgradeName);
                case P10UpgradeMode.SkillUnlock:      return PickTitle(text.SkillUnlockTitle, text.UpgradeName);
                case P10UpgradeMode.CharacterUpgrade: return PickTitle(text.CharacterUpgradeTitle, text.UpgradeName);
                case P10UpgradeMode.AutoGenSkill:     return PickTitle(text.AutoGenSkillUpgradeTitle, text.UpgradeName);
                case P10UpgradeMode.Job:              return PickTitle(text.JobUpgradeTitle, text.UpgradeName);
                default:                              return text.UpgradeName;
            }
        }

        /// <summary>标题为空串时回退兜底名（保留既有 IsNullOrEmpty fallback 语义）。</summary>
        static private string PickTitle(string title, string fallback)
        {
            return string.IsNullOrEmpty(title) ? fallback : title;
        }

        static public BattleRarity RarityIndexToRarity(int index)
        {
            if ( index < 1 )
                return BattleRarity.Common;
            if ( index >= 6 )
                return BattleRarity.Mythic;
            return (BattleRarity)(index + 1);
        }

        static public int RarityToIndex(BattleRarity rarity)
        {
            if ( rarity < BattleRarity.Common )
                return 0;
            if ( rarity > BattleRarity.Mythic )
                return 5;
;
            return (int)rarity - 1;
        }

    
        /// <summary>
        /// 根据稀有度随机选择两个不同的升级类型选项
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="rarity">稀有度</param>
        /// <param name="randSeed">随机种子</param>
        /// <returns>两个升级类型的元组 (leftOption, rightOption)</returns>
        public static (BattleUpgradeType, BattleUpgradeType) SelectTwoUpgradeTypes(
            FsBattleLogic battle,
            BattleRarity rarity,
            bool isDefaultUpgrade,
            int randSeed)
        {
            var setting = battle.P10DataService.GetBattleSetting();
            var upgradeTypeWeights = isDefaultUpgrade ? setting.DefaultUpgradeTypeByRarity : setting.ExpUpgradeTypeByRarity;

            // rarity 是 1-based (Common=1), array index 是 0-based
            int rarityIndex = RarityToIndex(rarity);
            if (rarityIndex < 0 || rarityIndex >= upgradeTypeWeights.Length)
            {
                rarityIndex = 0;
            }

            var weights = upgradeTypeWeights[rarityIndex];
            var random = new System.Random(randSeed);

            P10Log($"[SelectTwoUpgradeTypes] rarity={rarity}, UpgradeTypeWeights {string.Join(",",weights)}");

            // 收集所有可用的升级类型及其权重
            // 【升级挖矿已下线】跳过 index 2 = Mining(3)（见 MiningWeightIndex 注释）
            var availableTypes = new List<(int index, BattleUpgradeType type, float weight)>();
            for (int i = 0; i < weights.Length; i++) 
            {
                if (i == MiningWeightIndex)
                    continue;

                if (weights[i] > 0)
                {
                    availableTypes.Add((i, (BattleUpgradeType)(i+1), weights[i]));
                }
            }

            // 如果可用类型少于2个，返回默认值
            if (availableTypes.Count < 2)
            {
                return (BattleUpgradeType.SkillSelection, BattleUpgradeType.StatusUpgrade);
            }

            // 计算总权重
            float totalWeight = availableTypes.Sum(x => x.weight);
            if (totalWeight <= 0)
            {
                return (BattleUpgradeType.SkillSelection, BattleUpgradeType.StatusUpgrade);
            }

            // 第一次选择
            int firstIndex = WeightedRandomSelectIndex(availableTypes, totalWeight, random);
            var firstType = availableTypes[firstIndex].type;

            // 第二次选择（排除第一个）
            var secondOptions = availableTypes.Where((_, idx) => idx != firstIndex).ToList();
            float remainingWeight = secondOptions.Sum(x => x.weight);
            int secondIndex = WeightedRandomSelectIndex(secondOptions, remainingWeight, random);
            var secondType = secondOptions[secondIndex].type;

            return (firstType, secondType);
        }

        private static int WeightedRandomSelectIndex(
            List<(int index, BattleUpgradeType type, float weight)> options,
            float totalWeight,
            System.Random random)
        {
            float roll = (float)(random.NextDouble() * totalWeight);
            float cumulative = 0;

            for (int i = 0; i < options.Count; i++)
            {
                cumulative += options[i].weight;
                if (roll < cumulative)
                {
                    return i;
                }
            }
            return 0;
        }

        /// <summary>
        /// 取当前战斗的战斗类型（MapLevelBattleType）。
        /// 判定顺序：优先用波次层 BattleType（首个敌人波次携带，帧同步/回放同样可得），
        /// 取不到（无敌人波次或 waveDatas 为空）时回退到 StartData.BigMapData.BattleType；
        /// 两者都不可用 → None。
        /// 供按战斗类型分流的配置读取（P10BattleSetting.Resolve*UpgradeMode / Is*UpgradeEnabledFor）。
        /// </summary>
        public static MapLevelBattleType GetBattleType(FsBattleLogic battle)
        {
            if (battle == null) return MapLevelBattleType.None;

            var helper = battle.ProcessorHelper;
            if (helper != null && helper.BattleType != MapLevelBattleType.None)
                return helper.BattleType;

            var bigMapData = battle.StartData?.BigMapData;
            return bigMapData != null ? bigMapData.BattleType : MapLevelBattleType.None;
        }

        /// <summary>当前战斗是否为挑战关卡（MapLevelBattleType.ChallengeBattle）。</summary>
        public static bool IsChallengeBattle(FsBattleLogic battle)
        {
            return GetBattleType(battle) == MapLevelBattleType.ChallengeBattle;
        }

        /// <summary>
        /// 当前战斗是否为主线（MapLevelBattleType.NormalBattle）。
        /// 主线幸运升级的实际 roll 不吃 LuckyUpgradeMaxRate 上限；其他模式仍按上限。
        /// </summary>
        public static bool IsMainlineBattle(FsBattleLogic battle)
        {
            return GetBattleType(battle) == MapLevelBattleType.NormalBattle;
        }

        static public BattleRarity SelectUpgradeRarity(FsBattleLogic battle, bool isDefaultUpgrade, int randSeed)
        {
            var setting = battle.P10DataService.GetBattleSetting();
            int level = battle.GetLevel();

            // 按战斗类型分流：挑战关卡（ChallengeBattle）走挑战关专用稀有度权重表，其余走主线表
            // （注：isDefaultUpgrade 目前不参与权重选择，仅用于日志溯源）
            var battleType = GetBattleType(battle);
            bool useChallengeTable = P10BattleSetting.UseChallengeUpgradeSetting(battleType);
            var rarityWeights = setting.ResolveUpgradeRarityWeight(battleType, level);

            int rarityIndex = P10Ext.WeightedRandomSelect(rarityWeights, randSeed);
            var rarity = RarityIndexToRarity(rarityIndex);

            P10Log($"[UpgradeRarity] battleType={battleType}, source={(useChallengeTable ? "Challenge" : "Main")}, isDefaultUpgrade={isDefaultUpgrade}, level={level}, weights=[{(rarityWeights == null ? "" : string.Join(",", rarityWeights))}], index={rarityIndex}, rarity={rarity}, randSeed={randSeed}");

            // 漏配保护：仅告警，不改变判定结果（空数组/全 0 权重会静默落到 index 0 = Common）
            if (rarityWeights == null || rarityWeights.Length == 0 || rarityWeights.Sum(w => w) <= 0)
            {
                int cfgLevel = Mathf.Clamp(level, 1, 12);
                UnityEngine.Debug.LogWarning($"[UpgradeRarity] 稀有度权重为空或全 0：source={(useChallengeTable ? "Challenge" : "Main")}, level={level} → 本次恒为 {rarity}。请检查 DRP10BattleSetting 的 {(useChallengeTable ? "ChallengeUpgradeRarityWeightLv" : "UpgradeRarityWeightLv")}{cfgLevel} 配置");
            }

            return rarity;
        }

        /// <summary>
        /// 根据 ticketBoxRarityWeight 随机选择 TicketBox 稀有度
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="randSeed">随机种子</param>
        /// <returns>选中的稀有度</returns>
        static public BattleRarity SelectTicketBoxRarity(FsBattleLogic battle, int randSeed)
        {
            var setting = battle.P10DataService.GetBattleSetting();
            var rarityWeights = setting.ticketBoxRarityWeight;
            int rarityIndex = WeightedRandomSelectInt(rarityWeights, randSeed);
            P10Log($"[TicketBox] SelectRarity , weights {string.Join(",",rarityWeights)} , RarityIndex={rarityIndex} , randSeed={randSeed}");
            return RarityIndexToRarity(rarityIndex);
        }

        /// <summary>
        /// 升级类型权重数组里 Mining 的下标。
        /// 两处配置（ticketBoxTypeWeight_LvX / DefaultUpgradeTypeByRarity|ExpUpgradeTypeByRarity）都是
        /// "下标 i → BattleUpgradeType(i+1)"的位置映射，故 Mining(3) 恒为 index 2。
        /// 【升级挖矿已下线】两处选择函数都跳过该下标，避免选中已移除的状态。
        /// </summary>
        private const int MiningWeightIndex = 2;

        /// <summary>
        /// 根据稀有度从 ticketBoxTypeWeight_LvX 选择 TicketBox 事件类型
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="rarity">稀有度</param>
        /// <param name="randSeed">随机种子</param>
        /// <returns>选中的升级类型 (SkillSelection/StatusUpgrade/Mining/Adventure)</returns>
        static public BattleUpgradeType SelectTicketBoxType(FsBattleLogic battle, BattleRarity rarity, int randSeed)
        {
            var setting = battle.P10DataService.GetBattleSetting();
            int rarityIndex = RarityToIndex(rarity);

            // 获取对应等级的 type weight 数组
            int[] typeWeights = rarityIndex switch
            {
                0 => setting.ticketBoxTypeWeight_Lv1,
                1 => setting.ticketBoxTypeWeight_Lv2,
                2 => setting.ticketBoxTypeWeight_Lv3,
                3 => setting.ticketBoxTypeWeight_Lv4,
                4 => setting.ticketBoxTypeWeight_Lv5,
                5 => setting.ticketBoxTypeWeight_Lv6,
                _ => setting.ticketBoxTypeWeight_Lv1
            };

            var random = new System.Random(randSeed);

            // 收集可用类型: SkillSelection(1), StatusUpgrade(2), Adventure(4)
            // 【升级挖矿已下线】index 2 = Mining(3) 被跳过：其状态已从两个 Processor 的状态表移除，
            // 若仍允许抽到 Mining 会路由失败并卡住该波。权重是否补给其他类型由策划后续决定。
            // 详见 Docs/leveldesign/MapLevel删列改造清单.md §3.5 / §9。
            var availableTypes = new List<(int index, BattleUpgradeType type, int weight)>();
            for (int i = 0; i < typeWeights.Length && i < 4; i++)
            {
                if (i == MiningWeightIndex)
                    continue;

                if (typeWeights[i] > 0)
                {
                    availableTypes.Add((i, (BattleUpgradeType)(i + 1), typeWeights[i]));
                }
            }

            if (availableTypes.Count == 0)
            {
                return BattleUpgradeType.SkillSelection;
            }

            int totalWeight = availableTypes.Sum(x => x.weight);
            if (totalWeight <= 0)
            {
                return BattleUpgradeType.SkillSelection;
            }

            int roll = random.Next(totalWeight);
            int cumulative = 0;
            for (int i = 0; i < availableTypes.Count; i++)
            {
                cumulative += availableTypes[i].weight;
                if (roll < cumulative)
                {
                    P10Log($"[TicketBox] SelectType , weights {string.Join(",",typeWeights)} , Roll={roll} , Cumulative={cumulative} , Index={i} , Type={availableTypes[i].type}");

                    return availableTypes[i].type;
                }
            }

            return availableTypes[0].type;
        }

        /// <summary>
        /// 根据稀有度随机生成奖券数量
        /// 使用 ticketCountWeight_LvX 配置进行加权随机
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="rarity">稀有度</param>
        /// <param name="randSeed">随机种子</param>
        /// <returns>随机生成的奖券数量 (0 ~ ticketInSingleOptionMax)</returns>
        static public int RandomTicketCountByRarity(FsBattleLogic battle, BattleRarity rarity, int randSeed)
        {
            var setting = battle.P10DataService.GetBattleSetting();
            int rarityIndex = RarityToIndex(rarity);

            // 根据稀有度获取对应的权重数组
            int[] weightArray = rarityIndex switch
            {
                1 => setting.ticketCountWeight_Lv1,
                2 => setting.ticketCountWeight_Lv2,
                3 => setting.ticketCountWeight_Lv3,
                4 => setting.ticketCountWeight_Lv4,
                5 => setting.ticketCountWeight_Lv5,
                6 => setting.ticketCountWeight_Lv6,
                _ => setting.ticketCountWeight_Lv1,
            };

            // 加权随机选择奖券数量 (0, 1, 2, 3)
            int selectedIndex = WeightedRandomSelectInt(weightArray, randSeed);

            // 限制最大奖券数量
            int maxTickets = Mathf.Min(selectedIndex, setting.ticketInSingleOptionMax);

            return maxTickets;
        }

        /// <summary>
        /// 为升级选项列表生成对应的奖券数量列表
        /// 根据 ticketOptionCountMax 限制有多少选项附带奖券
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="rarity">稀有度</param>
        /// <param name="optionCount">选项数量</param>
        /// <param name="randSeed">随机种子</param>
        /// <param name="upgradeMode">当前升级/三选一模式（用于忽略列表判定）</param>
        /// <returns>每个选项对应的奖券数量数组</returns>
        static public int[] GenerateTicketsForOptions(FsBattleLogic battle, BattleRarity rarity, int optionCount, int randSeed, P10UpgradeMode upgradeMode)
        {
            var setting = battle.P10DataService.GetBattleSetting();

            // 奖券开关（TicketEnable）关闭时：Process 阶段直接不生成 tickets 信息（全部为 0），
            // 下游 UI 收到 0 后不会显示 Tickets 提示，AddTicket(0) 也不会改变奖券数量
            if (!setting.IsTicketEnable)
            {
                return new int[optionCount];
            }

            // 允许列表（与全局开关叠加）：该模式不在 TicketAllowUpgradeModes 内时同样不发奖券
            if (!IsTicketAllowedForUpgradeMode(battle, upgradeMode))
            {
                P10Log($"[Ticket] 模式={(int)upgradeMode}({upgradeMode}) 不在允许列表内 → 本次不生成奖券（全 0）");
                return new int[optionCount];
            }

            int maxOptionsWithTickets = Mathf.Min(setting.ticketOptionCountMax, optionCount);

            var random = new System.Random(randSeed);
            var tickets = new int[optionCount];

            // 随机决定哪些选项有奖券
            var optionIndices = Enumerable.Range(0, optionCount).ToList();
            Shuffle(optionIndices, random);

            for (int i = 0; i < maxOptionsWithTickets; i++)
            {
                int optionIndex = optionIndices[i];
                // 使用不同的子种子生成每个选项的奖券数量
                int ticketSeed = randSeed + optionIndex * 1000;
                tickets[optionIndex] = RandomTicketCountByRarity(battle, rarity, ticketSeed);
            }

            return tickets;
        }

        /// <summary>
        /// 奖券在该模式下是否允许发放（**白名单** + 全局开关叠加）：
        /// - `TicketEnable = 0`（全局关闭）→ 全模式都不允许；
        /// - `TicketEnable = 1` 时，再看 <see cref="P10BattleSetting.TicketAllowUpgradeModes"/> 是否命中该模式（空列表 = 全不允许）。
        /// Default / Exp / Stat 三条链路共用。
        /// </summary>
        public static bool IsTicketAllowedForUpgradeMode(FsBattleLogic battle, P10UpgradeMode upgradeMode)
        {
            var setting = battle?.P10DataService?.GetBattleSetting();
            if (setting == null) return false;

            if (!setting.IsTicketEnable) return false;

            return ContainsUpgradeMode(setting.TicketAllowUpgradeModes, upgradeMode);
        }

        /// <summary>
        /// Fisher-Yates 洗牌算法
        /// </summary>
        private static void Shuffle<T>(List<T> list, System.Random random)
        {
            int n = list.Count;
            while (n > 1)
            {
                n--;
                int k = random.Next(0, n + 1);
                T temp = list[k];
                list[k] = list[n];
                list[n] = temp;
            }
        }

        /// <summary>
        /// 权重随机选择索引 (int 权重版本)
        /// </summary>
        static public int WeightedRandomSelectInt(int[] weights, int randSeed)
        {
            if (weights == null || weights.Length == 0)
                return 0;

            int totalWeight = 0;
            foreach (var w in weights)
            {
                totalWeight += w;
            }

            if (totalWeight <= 0)
                return 0;

            var random = new System.Random(randSeed);
            int roll = random.Next(totalWeight);
            int cumulative = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                cumulative += weights[i];
                if (roll < cumulative)
                    return i;
            }
            return 0;
        }

        static public BattleRarity GetBaseRarity( FsBattleLogic battle, bool isDefaultUpgrade)
        {
            var setting = battle.P10DataService.GetBattleSetting();
            return isDefaultUpgrade ? (BattleRarity) setting.DefaultUpgradeBaseRarity : (BattleRarity) setting.ExpUpgradeBaseRarity;
        }

        /// <summary>
        /// 获取战前赌博的基础稀有度
        /// </summary>
        static public BattleRarity GetClickGambleBaseRarity(FsBattleLogic battle)
        {
            var setting = battle.P10DataService.GetBattleSetting();
            return (BattleRarity)setting.ClickGambleBaseRarity;
        }

        /// <summary>
        /// 获取战前赌博的最高稀有度
        /// </summary>
        static public BattleRarity GetClickGambleMaxRarity(FsBattleLogic battle)
        {
            var setting = battle.P10DataService.GetBattleSetting();
            return (BattleRarity)setting.ClickGambleMaxRarity;
        }

        /// <summary>
        /// 获取战前赌博指定稀有度索引的升级成功率
        /// </summary>
        /// <param name="rarityIndex">稀有度索引（0→Common, 1→Rare, 2→Epic, 3→Legendary, 4→Mythic）</param>
        /// <returns>成功率（0.0~1.0），超出数组范围默认返回0.5</returns>
        static public float GetGambleSuccessProbability(FsBattleLogic battle, int rarityIndex)
        {
            var setting = battle.P10DataService.GetBattleSetting();
            if (setting.ClickGamblePosibility == null || rarityIndex < 0 || rarityIndex >= setting.ClickGamblePosibility.Length)
                return 0.5f;
            return setting.ClickGamblePosibility[rarityIndex];
        }

        /// <summary>
        /// 获取战前赌博指定稀有度索引的增强系数
        /// </summary>
        /// <param name="rarityIndex">稀有度索引（0→Common, 1→Rare, 2→Epic, 3→Legendary, 4→Mythic）</param>
        /// <returns>增强系数，超出数组范围默认返回1.0f</returns>
        static public float GetGambleEnhancementFactor(FsBattleLogic battle, int rarityIndex)
        {
            var setting = battle.P10DataService.GetBattleSetting();
            if (setting.ClickGambleEnhancementFactor == null || rarityIndex < 0 || rarityIndex >= setting.ClickGambleEnhancementFactor.Length)
                return 1.0f;
            return setting.ClickGambleEnhancementFactor[rarityIndex];
        }

        /// <summary>
        /// 权重随机选择索索引
        /// </summary>
        /// <param name="weights">权重数组</param>
        /// <param name="randSeed">随机种子</param>
        /// <returns>索引</returns>
        static public int WeightedRandomSelect(float[] weights , int randSeed )
        {
            if (weights == null || weights.Length == 0)
                return 0;

            float totalWeight = 0;
            foreach (var w in weights)
            {
                totalWeight += w;
            }

            if (totalWeight <= 0)
                return 0;

            var random = new System.Random(randSeed + 137 );
            float roll = (float)(random.NextDouble() * totalWeight);
            float cumulative = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                cumulative += weights[i];
                if (roll < cumulative)
                    return i;
            }
            return 0;
        }


        #endregion

        #region _BUFF相关数据 
        public static BuffData Parse2BuffData(this DRP10BattleBuff buffConfig)
        {
            BuffData data = null;
            //处理配置的效果模板对应Data
            switch (buffConfig.EffectType)
            {
                case P10Buff_Stun.TemplateId:
                    data = new P10BuffData();
                    break;
                case P10Buff_Dot.TemplateId:
                    data = new P10BuffDataDot();
                    break;
                case P10Buff_DMG.TemplateId:
                    data = new P10BuffDataDMG();
                    break;
                case P10Buff_Property.TemplateId:
                    data = new P10BuffDataProperty();
                    break;
                case P10Buff_Lighting.TemplateId:
                    data = new P10BuffDataLighting();
                    break;
                case P10Buff_Taunt.TemplateId:
                    data = new P10BuffData();
                    break;
                case P10Buff_Disable.TemplateId:
                    data = new P10BuffDataDisable();
                    break;
                default:
                    data = new P10BuffData();
                    break;
            }

            if (data is P10BuffData p10BuffData)
            {
                // p10BuffData.BuffCoverType = (BuffCoverType)buffConfig.CoverType;
                // p10BuffData.CountCoverType = (BuffCountCoverType)buffConfig.CountCoverType;
                // p10BuffData.RemainTimeCoverType = (BuffTimeCoverType)buffConfig.TimeCoverType;
                p10BuffData.P10BuffDataParse(buffConfig.EffectConfig  );
            }
            //统一设置
            data.Id = buffConfig.Key;
            data.GroupId = buffConfig.GroupId;
            data.UniqueId = buffConfig.UniqueId;

            
            data.BuffCoverType = (BuffCoverType)buffConfig.CoverType;
            data.CountCoverType = (BuffCountCoverType)buffConfig.CountCoverType;
            data.RemainTimeCoverType = (BuffTimeCoverType)buffConfig.TimeCoverType;

            data.MaxLayerCount = buffConfig.MaxLayer;
            data.LayerIncrease = buffConfig.LayerIncrease;
            data.LayerDecrease = buffConfig.LayerDecrease;
            data.durationType = (BuffDurationType)buffConfig.DurationType;
            data.LastTime = buffConfig.Duration;
            data.triggerType = (BuffTriggerType)buffConfig.TriggerType;
            data.TriggerInterval = buffConfig.TriggerInterval;
            data.TriggerMaxCount = buffConfig.TriggerMaxCount;
            data.CastPct = buffConfig.CastPct;
            data.TemplateKey = buffConfig.EffectType;
            data.BuffIcon = buffConfig.Icon;
            data.Desc = buffConfig.Desc;
            data.Name = buffConfig.Name;
            data.BodyFx = buffConfig.Model;
            data.ShowUpFx = buffConfig.ShowUpEffect;
            data.FlagTags = (BuffFlagTags)buffConfig.FlagTags;
            data.CoverCheckType = BuffCoverCheckType.Key;

            // {Default} 占位符替换已删除（规划 §3.2）：Buff 文案改为表侧显式占位符或明确文本。

            if ( !string.IsNullOrEmpty(buffConfig.TargetSelector))
                data.TargetSelector = FsTargetSelector.Parse(buffConfig.TargetSelector);
            else
            {
                data.TargetSelector = FsTargetSelector.Self;
            }
            return data;
        }

        // ConvertBuffDesc 已删除（规划 §3.2）：{Default} 替换不再需要。
        // 保留注释而非方法，避免残留空壳被再次调用。

        #endregion

        #region 触发器相关

        public static P10TriggerData Parse2TriggerData(this DRP10BattleTrigger triggerConfig, FsBattleSkillParameterData_DefaultSkill.PassiveInfo passiveInfo = null)
        {
            var data = new P10TriggerData();
            data.Id = triggerConfig.Id;
            data.TriggerKey = triggerConfig.TriggerKey;

            if (passiveInfo != null)
            {
                data.SetupConditionData(passiveInfo);
                data.SetupActionData(passiveInfo);
            }
            else
            {
                data.SetupConditionData(triggerConfig);
                data.SetupActionData(triggerConfig);
            }
            return data;
        }


        #endregion

        #region 冒险相关

        public static P10AdventureData Parse2AdventureData(this DRP10BattleAdventure adventureConfig)
        {
            var data = new P10AdventureData();
            data.Id = adventureConfig.Key;
            data.level = adventureConfig.Rarity;
            data.Title = DataUtility.GetCfg.LanguageData.GetStr((long)adventureConfig.Title);
            data.leftTitle = DataUtility.GetCfg.LanguageData.GetStr((long)adventureConfig.LeftTitle);
            data.rightTitle = DataUtility.GetCfg.LanguageData.GetStr((long)adventureConfig.RightTitle);
            data.leftDesc = DataUtility.GetCfg.LanguageData.GetStr((long)adventureConfig.LeftDesc);
            data.leftNegDesc = string.Empty;
            data.rightPosDesc = DataUtility.GetCfg.LanguageData.GetStr((long)adventureConfig.RightPosDesc);
            data.rightNegDesc = DataUtility.GetCfg.LanguageData.GetStr((long)adventureConfig.RightNegDesc);
            data.leftConfig = adventureConfig.LeftConfig;
            data.leftNegConfig = string.Empty;
            data.rightPosConfig = adventureConfig.RightPosConfig;
            data.rightNegConfig = adventureConfig.RightNegConfig;

            // 旧 P10BattleAdventure 没有 SH 字段，保持原界面行为。
            data.leftSH = false;
            data.rightSH = true;
            return data;
        }

        public static P10PropertyAdventureData Parse2PropertyAdventureData(this DRP10BattleAdventure adventureConfig)
        {
            var data = new P10PropertyAdventureData();
            data.Id = adventureConfig.Key;
            data.level = adventureConfig.Rarity;
            data.Icon = adventureConfig.Icon;
            data.Title = DataUtility.GetCfg.LanguageData.GetStr((long)adventureConfig.Title);
            data.leftTitle = DataUtility.GetCfg.LanguageData.GetStr((long)adventureConfig.LeftTitle);
            data.rightTitle = DataUtility.GetCfg.LanguageData.GetStr((long)adventureConfig.RightTitle);
            data.leftDesc = DataUtility.GetCfg.LanguageData.GetStr((long)adventureConfig.LeftDesc);
            data.leftNegDesc = string.Empty;
            data.rightPosDesc = DataUtility.GetCfg.LanguageData.GetStr((long)adventureConfig.RightPosDesc);
            data.rightNegDesc = DataUtility.GetCfg.LanguageData.GetStr((long)adventureConfig.RightNegDesc);
            data.leftConfig = adventureConfig.LeftConfig;
            data.leftNegConfig = string.Empty;
            data.rightPosConfig = adventureConfig.RightPosConfig;
            data.rightNegConfig = adventureConfig.RightNegConfig;

            data.leftSH = false;
            data.rightSH = true;

            // 通过统一的词条分派解析（支持 [PMO] / [DMG] / [BBUF] / [SSEL] / [EADD]）。
            // 原先直连 FsUnitPropertyModifyConfig.Parse 会把非 PMO 词条当 PMO 解析并报错。
            ParseAdventureEffectConfig(adventureConfig.LeftConfig, out data.leftEffectConfig, out data.leftEffectDmgConfig, out data.leftEffectBBufConfig, out data.leftSkillObtainConfig, out data.leftEffectEnemyAddConfig);
            ParseAdventureEffectConfig(adventureConfig.RightPosConfig, out data.rightPositiveEffectConfig, out data.rightPositiveEffectDmgConfig, out data.rightPositiveEffectBBufConfig, out data.rightPositiveSkillObtainConfig, out data.rightPositiveEffectEnemyAddConfig);
            ParseAdventureEffectConfig(adventureConfig.RightNegConfig, out data.rightNegativeEffectConfig, out data.rightNegativeEffectDmgConfig, out data.rightNegativeEffectBBufConfig, out _, out data.rightNegativeEffectEnemyAddConfig);

            return data;
        }

        /// <summary>
        /// 将DRP10BattleExp配置转换为BattleExpData
        /// Value0-Value30解析为float[]，ValueExtra用#分割为float[]
        /// </summary>
        public static BattleExpData Parse2BattleExpData(this DRP10BattleExp cfg)
        {
            if (cfg == null)
                return null;

            // 解析Value0-Value30为float数组
            float[] values = new float[31];
            values[0] = TryParseFloat(cfg.Value0);
            values[1] = TryParseFloat(cfg.Value1);
            values[2] = TryParseFloat(cfg.Value2);
            values[3] = TryParseFloat(cfg.Value3);
            values[4] = TryParseFloat(cfg.Value4);
            values[5] = TryParseFloat(cfg.Value5);
            values[6] = TryParseFloat(cfg.Value6);
            values[7] = TryParseFloat(cfg.Value7);
            values[8] = TryParseFloat(cfg.Value8);
            values[9] = TryParseFloat(cfg.Value9);
            values[10] = TryParseFloat(cfg.Value10);
            values[11] = TryParseFloat(cfg.Value11);
            values[12] = TryParseFloat(cfg.Value12);
            values[13] = TryParseFloat(cfg.Value13);
            values[14] = TryParseFloat(cfg.Value14);
            values[15] = TryParseFloat(cfg.Value15);
            values[16] = TryParseFloat(cfg.Value16);
            values[17] = TryParseFloat(cfg.Value17);
            values[18] = TryParseFloat(cfg.Value18);
            values[19] = TryParseFloat(cfg.Value19);
            values[20] = TryParseFloat(cfg.Value20);
            values[21] = TryParseFloat(cfg.Value21);
            values[22] = TryParseFloat(cfg.Value22);
            values[23] = TryParseFloat(cfg.Value23);
            values[24] = TryParseFloat(cfg.Value24);
            values[25] = TryParseFloat(cfg.Value25);
            values[26] = TryParseFloat(cfg.Value26);
            values[27] = TryParseFloat(cfg.Value27);
            values[28] = TryParseFloat(cfg.Value28);
            values[29] = TryParseFloat(cfg.Value29);
            values[30] = TryParseFloat(cfg.Value30);

            // ValueExtra用#分割为float数组
            float[] valuesExtra = ParseFloatArrayFromString(cfg.ValueExtra);

            return BattleExpData.Create(cfg.Id, cfg.Key, cfg.Desc, values, valuesExtra);
        }

        /// <summary>
        /// 安全解析字符串为float（支持空字符串或无效值返回0）
        /// </summary>
        private static float TryParseFloat(string value)
        {
            if (string.IsNullOrEmpty(value))
                return 0f;
            if (float.TryParse(value, out float result))
                return result;
            return 999999f;
        }

        /// <summary>
        /// 解析用#分割的字符串为float数组
        /// </summary>
        private static float[] ParseFloatArrayFromString(string value)
        {
            if (string.IsNullOrEmpty(value))
                return System.Array.Empty<float>();

            string[] parts = value.Split('#');
            float[] result = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                result[i] = TryParseFloat(parts[i]);
            }
            return result;
        }

        // ─────────────────────────────────────────────────────────────────────────────
        // [SSEL] 技能获得：Adventure data 与 Adventure Process 两条链路共用的预抽 / 生效
        //   · 必须在**弹 UI 之前**调用 PredrawSkillObtain，结果写回 adventureData；
        //     UI（SkillResultPanel）与 AfterResponse 生效读同一份，保证「看到的 == 生效的」。
        //   · ApplySkillObtainResult 只消费预抽结果，**不再二次抽卡**。
        // ─────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// [SSEL] 预抽左右两侧的技能获得结果并写入 adventureData（UI ↔ 逻辑共用契约）。
        /// 左右各用一个独立子种子避免串号；同一 waveRandomSeed 保证回放一致。
        /// </summary>
        public static void PredrawSkillObtain(FsBattleLogic battle, P10PropertyAdventureData adventureData, int waveRandomSeed)
        {
            if (battle == null || adventureData == null) return;

            adventureData.skillObtainApplied = false;
            PredrawAdventureSkillObtainSide(battle, adventureData.leftSkillObtainConfig, adventureData.level,
                waveRandomSeed, 101, out adventureData.leftSkillObtainResult, out adventureData.leftSkillObtainResults);
            PredrawAdventureSkillObtainSide(battle, adventureData.rightPositiveSkillObtainConfig, adventureData.level,
                waveRandomSeed, 202, out adventureData.rightPositiveSkillObtainResult, out adventureData.rightPositiveSkillObtainResults);
        }

        private static BattleSkillSelectionItem DrawSkillObtainOnce(
            FsBattleLogic battle, FsSkillObtainConfig config, int rarity, int waveRandomSeed, int salt)
        {
            if (config == null || config.IsNull()) return null;

            int seed = waveRandomSeed * 31 + salt;
            var items = GetSkillObtainCandidates(battle, config, rarity, seed, -1);
            if (items == null || items.Count == 0)
            {
                UnityEngine.Debug.LogWarning($"[Adventure][SSEL] 无候选: type={config.ObtainType}, category={config.Category}, seed={seed}");
                return null;
            }

            var random = new System.Random(seed + 7);
            // 2026-11-20：团队类型按 item.Weight（卡面 SelectWeight 稀有度权重；未配置回退门槛档）加权；个人/其他类型保持均匀。
            var pick = config.ObtainType == P10SkillObtainType.Team
                ? PickSkillObtainItemByWeight(items, random)
                : items[random.Next(items.Count)];
            P10Log($"[Adventure][SSEL] 预抽: type={config.ObtainType}, category={config.Category}, " +
                $"候选={items.Count}, 选中={pick.SkillSelectionKey}, characterId={pick.characterId}, logicType={pick.SkillLogicType}, weight={pick.Weight}");
            return pick;
        }

        /// <summary>
        /// 纯函数：按 <see cref="BattleSkillSelectionItem.Weight"/> 加权抽 1 张（权重 ≤0 按 1 处理，避免清空候选）。
        /// 每次调用恰好消耗一次 `random.Next`，与均匀分支的采样次数一致。
        /// </summary>
        private static BattleSkillSelectionItem PickSkillObtainItemByWeight(
            List<BattleSkillSelectionItem> items, System.Random random)
        {
            if (items == null || items.Count == 0) return null;
            if (items.Count == 1) return items[0];

            int totalWeight = 0;
            for (int i = 0; i < items.Count; i++)
                totalWeight += items[i].Weight > 0 ? items[i].Weight : 1;

            int roll = random.Next(0, totalWeight);
            int cumulative = 0;
            for (int i = 0; i < items.Count; i++)
            {
                cumulative += items[i].Weight > 0 ? items[i].Weight : 1;
                if (roll < cumulative) return items[i];
            }

            return items[items.Count - 1];   // 理论不可达
        }

        /// <summary>
        /// [SSEL] 把预抽到的技能卡应用到目标单位。
        /// 个人卡落到该 characterId 的单位；团队卡（AllPlayer / 空）落到全体存活玩家。
        /// </summary>
        public static void ApplySkillObtainResult(FsBattleLogic battle, P10PropertyAdventureData adventureData, bool isLeftSelected, string desc)
        {
            if (battle == null || adventureData == null || adventureData.skillObtainApplied) return;
            adventureData.skillObtainApplied = true;

            var config = isLeftSelected ? adventureData.leftSkillObtainConfig : adventureData.rightPositiveSkillObtainConfig;
            if (config == null || config.IsNull()) return;
            var rewards = isLeftSelected ? adventureData.leftSkillObtainResults : adventureData.rightPositiveSkillObtainResults;
            if (config.IsBatchUltimate)
            {
                // PMO/DMG 的结算消息已负责显示事件旁白；技能消息只补实际获奖明细。
                var negativeConfig = isLeftSelected ? adventureData.leftNegConfig : adventureData.rightNegConfig;
                bool costShowsNarration = P10ConfigUtils.IsConfigMatch(negativeConfig, P10ConfigUtils.P10PropertyModifyConfigTag)
                    || P10ConfigUtils.IsConfigMatch(negativeConfig, P10ConfigUtils.P10DamageConfigTag);
                var applied = ApplyUltimateUnlockRewards(battle, rewards, costShowsNarration ? "" : desc,
                    describeEachReward: true);
                if (isLeftSelected) adventureData.leftSkillObtainResults = applied;
                else adventureData.rightPositiveSkillObtainResults = applied;
                return;
            }

            if (config.IsBatchTeam)
            {
                var applied = ApplyTeamSkillObtainRewards(battle, rewards, desc);
                if (isLeftSelected) adventureData.leftSkillObtainResults = applied;
                else adventureData.rightPositiveSkillObtainResults = applied;
                return;
            }

            var result = isLeftSelected ? adventureData.leftSkillObtainResult : adventureData.rightPositiveSkillObtainResult;
            if (result == null || string.IsNullOrEmpty(result.SkillSelectionKey))
            {
                // 属性类型（本期空实现）或无候选：Predraw/GetSkillObtainCandidates 已打日志
                UnityEngine.Debug.LogWarning($"[Adventure][SSEL] 无可生效结果，跳过: adventureId={adventureData.Id}, type={config.ObtainType}");
                return;
            }

            var targets = new List<FsUnitLogic>();
            string unitId = result.characterId;
            if (string.IsNullOrEmpty(unitId) || unitId == SkillSelectionData.AllPlayer)
            {
                battle.EntityService.CollectAlivePlayerUnits(targets);
            }
            else
            {
                battle.EntityService.CollectUnits(targets, (b, unit) => unit.Data.Id == unitId);
            }

            if (targets.Count == 0)
            {
                UnityEngine.Debug.LogWarning($"[Adventure][SSEL] 目标单位为 0，跳过: key={result.SkillSelectionKey}, characterId={unitId}");
                return;
            }

            if (rewards == null)
                ApplySkillSelection(battle, targets, result.SkillSelectionKey, desc ?? string.Empty);
            else
            {
                var applied = ApplySkillSelection(battle, targets, result.SkillSelectionKey, desc ?? string.Empty, rewards);
                if (isLeftSelected) adventureData.leftSkillObtainResults = applied;
                else adventureData.rightPositiveSkillObtainResults = applied;
            }
        }

        #endregion

        #region P10战斗事件子表解析

        /// <summary>
        /// 将DRP10BattleEvent_Fight配置转换为FsP10BattleEvent_FightData
        /// </summary>
        public static FsP10BattleEvent_FightData Parse2P10BattleEvent_FightData(this DRP10BattleEventFight cfg)
        {
            if (cfg == null)
                return null;

            return new FsP10BattleEvent_FightData
            {
                Id = cfg.Id,
                Key = cfg.Key,
                EventLayerId = cfg.EventLayerId,
                EventWeight = cfg.EventWeight,
                EventScope = (P10EventScope)GetOptionalInt(cfg, "EventScope", 0),
                Rarity = (BattleRarity)cfg.Rarity,
                EventTitle = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.EventTitle),
                EventIcon = cfg.EventIcon,
                EventFightType = cfg.EventFightType,
                MonsterGroupId = cfg.MonsterGroupId,
                MonsterLevel = cfg.MonsterLevel,
                LifeCoef = cfg.LifeCoef,
                AttackCoef = cfg.AttackCoef,
                Rewards = cfg.Rewards,
                BossRewards = cfg.BossRewards,
                ExpId = cfg.ExpId,
                BossMadBuff = cfg.BossMadBuff,
                Model = cfg.EventModel,
                ButtonDesc = DataUtility.GetCfg.LanguageData.GetStr(cfg.EventButtonDesc),
                ButtonRunning = DataUtility.GetCfg.LanguageData.GetStr(cfg.EventButtonRunning),
                EventDesc =  DataUtility.GetCfg.LanguageData.GetStr(cfg.Desc),
                Desc = DataUtility.GetCfg.LanguageData.GetStr(cfg.Desc),
                ResultDesc = GetOptionalLanguageText(cfg, "ResultDesc"),
            };
        }

        /// <summary>
        /// 将DRP10BattleEvent_Loot配置转换为FsP10BattleEvent_LootData
        /// </summary>
        public static FsP10BattleEventLootData Parse2P10BattleEvent_LootData(this DRP10BattleEventLoot cfg)
        {
            if (cfg == null)
                return null;

            var data = new FsP10BattleEventLootData
            {
                Id = cfg.Id,
                Key = cfg.Key,
                EventLayerId = cfg.EventLayerId,
                EventWeight = cfg.EventWeight,
                EventScope = (P10EventScope)GetOptionalInt(cfg, "EventScope", 0),
                Info = cfg.Info,
                EventTitleId = cfg.EventTitle,
                Rarity = (BattleRarity)cfg.Rarity,
                EventTitle = DataUtility.GetCfg.LanguageData.GetStr(cfg.EventTitle),
                EventIcon = cfg.EventIcon,
                Desc = DataUtility.GetCfg.LanguageData.GetStr(cfg.Desc),
                EffectDesc = DataUtility.GetCfg.LanguageData.GetStr(cfg.EffectDesc),
                Model = cfg.EventModel,
                Duration = cfg.Duration,
                ButtonDesc = DataUtility.GetCfg.LanguageData.GetStr(cfg.EventButtonDesc),
                ButtonRunning = DataUtility.GetCfg.LanguageData.GetStr(cfg.EventButtonRunning),
                EventDesc =  DataUtility.GetCfg.LanguageData.GetStr(cfg.Desc),
            };

            // 解析 Config：按 Tag 前缀分派到不同存储
            //   [PMO]{...} → FsUnitPropertyModifyConfig（写入 Config）
            //   [ITM]{DropId} → 物品掉落 ID（写入 DropId，Config 留空）
            //   [DMG]{...} → P10DamageProp（写入 DmgConfig，对友方全队作用）
            if (!string.IsNullOrEmpty(cfg.Config))
            {
                if (cfg.Config.StartsWith("[" + P10ConfigUtils.P10PropertyModifyConfigTag + "]"))
                {
                    data.Config = FsUnitPropertyModifyConfig.Parse(cfg.Config);
                    data.ConfigType = LootConfigType.Property;
                }
                else if (cfg.Config.StartsWith("[" + P10ConfigUtils.P10ItemDropConfigTag + "]"))
                {
                    var parts = P10ConfigUtils.P10ParseConfig(cfg.Config, P10ConfigUtils.P10ItemDropConfigTag);
                    if (parts != null && parts.Length > 0
                        && int.TryParse(parts[0], out var dropId))
                    {
                        data.DropId = dropId;
                        data.ConfigType = LootConfigType.ItemDrop;
                    }
                }
                else if (cfg.Config.StartsWith("[" + P10ConfigUtils.P10DamageConfigTag + "]"))
                {
                    data.DmgConfig = P10DamageProp.Parse(cfg.Config);
                    data.ConfigType = LootConfigType.Damage;
                }
            }
            return data;
        }

        /// <summary>
        /// 将DRP10BattleEvent_Pact配置转换为FsP10BattleEvent_PactData
        /// </summary>
        public static FsP10BattleEventPactData Parse2P10BattleEvent_PactData(this DRP10BattleEventPact cfg)
        {
            if (cfg == null)
                return null;

            // 已发布的数据表中盲盒礼包仍引用随机传送门描述。
            // 只修正文案；品质始终使用每条事件自己的配置值。
            bool isMysteryPack = cfg.EventTitle == 2000069001601L;
            long descriptionId = isMysteryPack ? 2000099000280L : cfg.Desc;

            return new FsP10BattleEventPactData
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
                Desc = DataUtility.GetCfg.LanguageData.GetStr(descriptionId),
                Tips = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.Tips),
                LeftTitle = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.LeftTitle),
                RightTitle = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.RightTitle),
                LeftDesc = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.LeftDesc),
                RightDesc = cfg.RightDesc > 0 ? DataUtility.GetCfg.LanguageData.GetStr((long)cfg.RightDesc) : string.Empty,
                RightNegDesc = cfg.NegDesc > 0 ? DataUtility.GetCfg.LanguageData.GetStr((long)cfg.NegDesc) : string.Empty,
                RewardSkill = cfg.RewardSkill,
                NegConfig = FsUnitPropertyModifyConfig.Parse(cfg.NegConfig),
                Model = cfg.EventModel,
                ButtonDesc = DataUtility.GetCfg.LanguageData.GetStr(cfg.EventButtonDesc),
                ButtonRunning = DataUtility.GetCfg.LanguageData.GetStr(cfg.EventButtonRunning),
                EventDesc = DataUtility.GetCfg.LanguageData.GetStr(descriptionId),
            };
        }

        /// <summary>
        /// 将DRP10BattleEvent_Scout配置转换为FsP10BattleEvent_ScoutData
        /// </summary>
        public static FsP10BattleEventScoutData Parse2P10BattleEvent_ScoutData(this DRP10BattleEventScout cfg)
        {
            if (cfg == null)
                return null;

            // 与语言表修正一致；旧运行时表尚未重新生成时也使用短名称。
            string eventTitle = cfg.EventTitle == 2000059000201L
                ? "风险终端" : DataUtility.GetCfg.LanguageData.GetStr((long)cfg.EventTitle);

            var data = new FsP10BattleEventScoutData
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
                EventTitle = eventTitle,
                EventIcon = cfg.EventIcon,
                Desc = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.Desc),
                Tips = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.Tips),
                ContinueTips = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.ContinueTips),
                CancleTitle = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.CancleTitle),
                ConfirmTitle = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.ConfirmTitle),
                Posibility = cfg.Posibility,
                RiskIncrease = cfg.RiskIncrease,
                Count = Mathf.Min(6, cfg.Count),
                RewardConfig = cfg.RewardConfig,
                RiskConfig = cfg.RiskConfig,
                RewardDesc = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.RewardDesc),
                ResultDesc = GetOptionalLanguageText(cfg, "ResultDesc"),
                RiskDesc = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.RiskDesc),
                Model = cfg.EventModel,
                ButtonDesc = DataUtility.GetCfg.LanguageData.GetStr(cfg.EventButtonDesc),
                ButtonRunning = DataUtility.GetCfg.LanguageData.GetStr(cfg.EventButtonRunning),
                EventDesc = DataUtility.GetCfg.LanguageData.GetStr(cfg.Desc),
            };

            // 解析 RewardConfig：按 Tag 前缀分派
            //   [PMO]{...} → FsUnitPropertyModifyConfig
            //   [ITM]{DropId} → 物品掉落 ID
            //   [SSEL]{Type#Category} → 随机体系/技能强化
            if (!string.IsNullOrEmpty(cfg.RewardConfig))
            {
                if (cfg.RewardConfig.StartsWith("[" + P10ConfigUtils.P10RoundPropertyModifyConfigTag + "]"))
                {
                    data.RewardRoundConfigs = FsUnitPropertyModifyConfig.ParseRoundConfigs(cfg.RewardConfig);
                    if (data.RewardRoundConfigs != null && data.RewardRoundConfigs.Length > 0)
                        data.RewardModifyConfig = data.RewardRoundConfigs[data.RewardRoundConfigs.Length - 1];
                    data.RewardConfigType = ScoutRewardConfigType.Property;
                }
                else if (cfg.RewardConfig.StartsWith("[" + P10ConfigUtils.P10PropertyModifyConfigTag + "]"))
                {
                    data.RewardModifyConfig = FsUnitPropertyModifyConfig.Parse(cfg.RewardConfig);
                    data.RewardConfigType = ScoutRewardConfigType.Property;
                }
                else if (cfg.RewardConfig.StartsWith("[" + P10ConfigUtils.P10ItemDropConfigTag + "]"))
                {
                    var parts = P10ConfigUtils.P10ParseConfig(cfg.RewardConfig, P10ConfigUtils.P10ItemDropConfigTag);
                    if (parts != null && parts.Length > 0
                        && int.TryParse(parts[0], out var dropId))
                    {
                        data.RewardDropId = dropId;
                        data.RewardConfigType = ScoutRewardConfigType.ItemDrop;
                    }
                }
                else if (cfg.RewardConfig.StartsWith("[" + P10ConfigUtils.P10SkillObtainConfigTag + "]"))
                {
                    data.RewardSkillObtainConfig = FsSkillObtainConfig.Parse(cfg.RewardConfig);
                    data.RewardConfigType = ScoutRewardConfigType.SkillSelection;
                }
            }

            // 解析 RiskConfig：按 Tag 前缀分派
            //   [PMO]{...} → FsUnitPropertyModifyConfig
            //   [EMY]{MonsterGroupId} → 敌人怪物组 ID
            //   [DMG]{...} → 对友方全队造成伤害/治疗
            if (!string.IsNullOrEmpty(cfg.RiskConfig))
            {
                if (cfg.RiskConfig.StartsWith("[" + P10ConfigUtils.P10PropertyModifyConfigTag + "]"))
                {
                    data.RiskModifyConfig = FsUnitPropertyModifyConfig.Parse(cfg.RiskConfig);
                    data.RiskConfigType = ScoutRiskConfigType.Property;
                }
                else if (cfg.RiskConfig.StartsWith("[" + P10ConfigUtils.P10FightEventConfigTag + "]"))
                {
                    var parts = P10ConfigUtils.P10ParseConfig(cfg.RiskConfig, P10ConfigUtils.P10FightEventConfigTag);
                    if (parts != null && parts.Length > 0 && int.TryParse(parts[0], out var eventLayerId))
                    {
                        data.RiskFightEventLayerId = eventLayerId;
                        data.RiskConfigType = ScoutRiskConfigType.Fight;
                    }
                }
                else if (cfg.RiskConfig.StartsWith("[" + P10ConfigUtils.P10EnermyConfigTag + "]"))
                {
                    var parts = P10ConfigUtils.P10ParseConfig(cfg.RiskConfig, P10ConfigUtils.P10EnermyConfigTag);
                    if (parts != null && parts.Length > 0
                        && int.TryParse(parts[0], out var monsterGroupId))
                    {
                        data.RiskEnemyGroupId = monsterGroupId;
                        data.RiskConfigType = ScoutRiskConfigType.Enemy;
                    }
                }
                else if (cfg.RiskConfig.StartsWith("[" + P10ConfigUtils.P10DamageConfigTag + "]"))
                {
                    data.RiskDmgConfig = P10DamageProp.Parse(cfg.RiskConfig);
                    data.RiskConfigType = ScoutRiskConfigType.Damage;
                }
            }

            return data;
        }

        private static string GetOptionalLanguageText(object cfg, string propertyName)
        {
            if (cfg == null || string.IsNullOrEmpty(propertyName)) return string.Empty;
            var property = cfg.GetType().GetProperty(propertyName);
            if (property == null) return string.Empty;
            var value = property.GetValue(cfg, null);
            long languageId = value is long longValue ? longValue : value is int intValue ? intValue : 0;
            return languageId > 0 ? DataUtility.GetCfg.LanguageData.GetStr(languageId) : string.Empty;
        }

        /// <summary>
        /// 可选 int 列读取（与 <see cref="GetOptionalLanguageText"/> 同一套兼容口径）：
        /// 表里没有这一列（旧表/未重新导表）或值非法时回落 defaultValue，保证旧配置行为不变。
        /// </summary>
        private static int GetOptionalInt(object cfg, string propertyName, int defaultValue)
        {
            if (cfg == null || string.IsNullOrEmpty(propertyName)) return defaultValue;
            var property = cfg.GetType().GetProperty(propertyName);
            if (property == null) return defaultValue;
            var value = property.GetValue(cfg, null);
            if (value is int intValue) return intValue;
            if (value is long longValue) return (int)longValue;
            return defaultValue;
        }

        /// <summary>
        /// 将DRP10BattleEvent_Stat配置转换为FsP10BattleEvent_StatData
        /// </summary>
        public static FsP10BattleEventStatData Parse2P10BattleEvent_StatData(this DRP10BattleEventStat cfg)
        {
            if (cfg == null)
                return null;

            // Count（选择次数）：默认 1 = 单次三选一；>1 = 同一波内连续弹 Count 次
            var selectCount = UnityEngine.Mathf.Max(1, GetOptionalInt(cfg, "Count", 1));

            P10Log($"[P10BattleEvent_Stat][Debug] Parse cfg.Id={cfg.Id} cfg.SelType={cfg.SelType} cfg.Layer={cfg.Layer} cfg.RarityUsage={cfg.RarityUsage} cfg.Count={selectCount}");

            return new FsP10BattleEventStatData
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
                EventDesc =  DataUtility.GetCfg.LanguageData.GetStr(cfg.Desc),
                SelType = (P10UpgradeMode)cfg.SelType,
                Layer = cfg.Layer,
                RarityUsage = (RarityUsageType)cfg.RarityUsage,
                Count = selectCount,
            };
        }

        /// <summary>
        /// 将DRP10BattleEvent_Adventure配置转换为FsP10BattleEvent_AdventureData
        /// </summary>
        public static FsP10BattleEventAdventureData Parse2P10BattleEvent_AdventureData(this DRP10BattleEventAdventure cfg)
        {
            if (cfg == null)
                return null;

            return new FsP10BattleEventAdventureData
            {
                Id = cfg.Id,
                Key = cfg.Key,
                EventLayerId = cfg.EventLayerId,
                EventWeight = cfg.EventWeight,
                EventScope = (P10EventScope)GetOptionalInt(cfg, "EventScope", 0),
                Icon = cfg.Icon,
                EventTitleId = cfg.EventTitle,
                Rarity = (BattleRarity)cfg.Rarity,
                EventTitle = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.EventTitle),
                EventIcon = cfg.EventIcon,
                Desc = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.Desc),
                LeftTitle = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.LeftTitle),
                RightTitle = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.RightTitle),
                LeftDesc = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.LeftDesc),
                LeftNegDesc = cfg.LeftNegDesc > 0
                    ? DataUtility.GetCfg.LanguageData.GetStr((long)cfg.LeftNegDesc)
                    : string.Empty,
                RightPosDesc = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.RightPosDesc),
                RightNegDesc = cfg.RightNegDesc > 0
                    ? DataUtility.GetCfg.LanguageData.GetStr((long)cfg.RightNegDesc)
                    : string.Empty,

                // 选择后的事件级通用结算描述。
                // P10BattleEventAdventure.xlsx 需要新增 ResultDesc(long LanguageId)。
                ResultDesc = cfg.ResultDesc > 0
                    ? DataUtility.GetCfg.LanguageData.GetStr((long)cfg.ResultDesc)
                    : string.Empty,

                LeftConfig = cfg.LeftConfig,
                LeftNegConfig = cfg.LeftNegConfig,
                RightPosConfig = cfg.RightPosConfig,
                RightNegConfig = cfg.RightNegConfig,

                LeftSH = cfg.LeftSH != 0,
                RightSH = cfg.RightSH != 0,
                Model = cfg.EventModel,
                ButtonDesc = DataUtility.GetCfg.LanguageData.GetStr(cfg.EventButtonDesc),
                ButtonRunning = DataUtility.GetCfg.LanguageData.GetStr(cfg.EventButtonRunning),

                // 遭遇提示：进入 Adventure 事件流程后，先显示在 BattleCommonUI / ChatView。
                // 需要 P10BattleEventAdventure.xlsx 新增 EncounterDesc(long LanguageId) 字段。
                EncounterDesc = cfg.EncounterDesc > 0
                    ? DataUtility.GetCfg.LanguageData.GetStr(cfg.EncounterDesc)
                    : string.Empty,

                // 正式奇遇界面说明：继续沿用原 Desc。
                EventDesc = DataUtility.GetCfg.LanguageData.GetStr(cfg.Desc),
            };
        }

        /// <summary>
        /// 将DRP10BattleEventMining配置转换为FsP10BattleEventMiningData
        /// </summary>
        public static FsP10BattleEventMiningData Parse2P10BattleEvent_MiningData(this DRP10BattleEventMining cfg)
        {
            if (cfg == null)
                return null;

            return new FsP10BattleEventMiningData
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
                ResultDesc = GetOptionalLanguageText(cfg, "ResultDesc"),
                ResultDesc1 = GetOptionalLanguageText(cfg, "ResultDesc1"),
                Tips = DataUtility.GetCfg.LanguageData.GetStr((long)cfg.Tips),
                MiningReward = cfg.MiningReward,
                MiningCritReward = cfg.MiningCritReward,
                Model = cfg.EventModel,
                ButtonDesc = DataUtility.GetCfg.LanguageData.GetStr(cfg.EventButtonDesc),
                ButtonRunning = DataUtility.GetCfg.LanguageData.GetStr(cfg.EventButtonRunning),
                EventDesc = DataUtility.GetCfg.LanguageData.GetStr(cfg.Desc),
            };
        }

        /// <summary>
        /// 将 FsP10BattleEventAdventureData 转换为 P10PropertyAdventureData
        /// 解析 LeftConfig/RightPosConfig/RightNegConfig 字符串为 FsUnitPropertyModifyConfig
        /// </summary>
        public static P10PropertyAdventureData ConvertToPropertyAdventureData(this FsP10BattleEventAdventureData eventData)
        {
            if (eventData == null) return null;

            var data = new P10PropertyAdventureData();
            data.Id = eventData.Key;

            // 事件表 Rarity 必须带进 level（P10AdventureData.rarity => (BattleRarity)level）。
            // 漏掉时 level 恒 0，导致：背景/标题品质底图/结果面板品质图固定第 0 张（Common），
            // [SSEL] 预抽技能奖励与策略观测的 usedRarity 也都会拿到 0。这里同时兜底非法配置值。
            data.level = Mathf.Clamp((int)eventData.Rarity,
                (int)BattleRarity.Common, (int)BattleRarity.Mythic);

            data.Icon = eventData.Icon;
            data.EventTitle = eventData.EventTitle;
            data.Title = eventData.Desc;
            data.leftTitle = eventData.LeftTitle;
            data.rightTitle = eventData.RightTitle;
            data.leftDesc = eventData.LeftDesc;
            data.leftNegDesc = eventData.LeftNegDesc;
            data.rightPosDesc = eventData.RightPosDesc;
            data.rightNegDesc = eventData.RightNegDesc;
            data.resultDesc = eventData.ResultDesc;

            data.leftConfig = eventData.LeftConfig;
            data.leftNegConfig = eventData.LeftNegConfig;
            data.rightPosConfig = eventData.RightPosConfig;
            data.rightNegConfig = eventData.RightNegConfig;

            data.leftSH = eventData.LeftSH;
            data.rightSH = eventData.RightSH;

            ParseAdventureEffectConfig(eventData.LeftConfig,out data.leftEffectConfig,out data.leftEffectDmgConfig,out data.leftEffectBBufConfig,out data.leftSkillObtainConfig,out data.leftEffectEnemyAddConfig);

            ParseAdventureEffectConfig(eventData.LeftNegConfig,out data.leftNegativeEffectConfig,out data.leftNegativeEffectDmgConfig,out data.leftNegativeEffectBBufConfig,out _,out data.leftNegativeEffectEnemyAddConfig);

            ParseAdventureEffectConfig(eventData.RightPosConfig,out data.rightPositiveEffectConfig,out data.rightPositiveEffectDmgConfig,out data.rightPositiveEffectBBufConfig,out data.rightPositiveSkillObtainConfig,out data.rightPositiveEffectEnemyAddConfig);

            ParseAdventureEffectConfig(eventData.RightNegConfig,out data.rightNegativeEffectConfig,out data.rightNegativeEffectDmgConfig,out data.rightNegativeEffectBBufConfig,out _,out data.rightNegativeEffectEnemyAddConfig);

            return data;
        }

        /// <summary>
        /// Adventure 效果槽解析。
        /// 当前支持：
        ///   [PMO]{...} → 永久/局内属性修改
        ///   [DMG]{...} → 当前血量伤害/治疗
        ///   [BBUF]{...} → 战前施放 Buff 缓存（下一场开场施放）
        ///   [SSEL]{...} → 技能获得
        ///   [EADD]{...} → 后续波次追加敌方单位（整局每场战斗生效）
        /// 这样 LeftConfig / LeftNegConfig / RightPosConfig / RightNegConfig
        /// 不需要新增字段，直接通过 Tag 决定效果类型。
        /// </summary>
        private static void ParseAdventureEffectConfig(string rawConfig,out FsUnitPropertyModifyConfig propertyConfig,out P10DamageProp dmgConfig,out P10BBufConfig bbufConfig,out FsSkillObtainConfig skillObtainConfig,out P10EnemyAddConfig enemyAddConfig)
        {
            propertyConfig = default;
            dmgConfig = null;
            bbufConfig = null;
            skillObtainConfig = null;
            enemyAddConfig = null;

            if (string.IsNullOrEmpty(rawConfig))
                return;

            if (rawConfig.StartsWith("[" + P10ConfigUtils.P10PropertyModifyConfigTag + "]"))
            {
                propertyConfig = FsUnitPropertyModifyConfig.Parse(rawConfig);
                return;
            }

            if (rawConfig.StartsWith("[" + P10ConfigUtils.P10DamageConfigTag + "]"))
            {
                dmgConfig = P10DamageProp.Parse(rawConfig);
                return;
            }

            if (rawConfig.StartsWith("[" + P10ConfigUtils.P10BBufConfigTag + "]"))
            {
                bbufConfig = P10BBufConfig.Parse(rawConfig);
                return;
            }

            if (rawConfig.StartsWith("[" + P10ConfigUtils.P10SkillObtainConfigTag + "]"))
            {
                skillObtainConfig = FsSkillObtainConfig.Parse(rawConfig);
                return;
            }

            if (rawConfig.StartsWith("[" + P10ConfigUtils.P10EnemyAddConfigTag + "]"))
            {
                enemyAddConfig = P10EnemyAddConfig.Parse(rawConfig);
                return;
            }

            FsDebug.LogError(
                $"Adventure effect config only supports [PMO] or [DMG] or [BBUF] or [SSEL] or [EADD], config: {rawConfig}");
        }

        /// <summary>
        /// 将 FsP10BattleEventData 转换为统一的 P10EventInfo 展示信息
        /// 调用方可视需求覆盖 Desc/Icon 等字段
        /// </summary>
        public static P10EventInfo ToP10EventInfo(this FsP10BattleEventData data)
        {
            if (data == null) return null;

            return new P10EventInfo
            {
                Key = data.Key,
                Title = data.EventTitle,
                Desc = data.EventDesc,
                Icon = data.EventIcon,
                EventIcon = data.EventIcon,
                Model = data.Model,
                ButtonDesc = data.ButtonDesc,
                ButtonRunning = data.ButtonRunning,
                Rarity = data.Rarity,
            };
        }

        public static P10EventInfo ToP10EventRewardInfo(this FsP10BattleEventScoutData data)
        {
            if (data == null) return null;

            return new P10EventInfo
            {
                Key = data.Key,
                Title = data.EventTitle,
                Desc = !string.IsNullOrEmpty(data.ResultDesc) ? data.ResultDesc : data.RewardDesc,
                Icon = data.EventIcon,
                EventIcon = data.EventIcon,
                Model = data.Model,
                ButtonDesc = data.ButtonDesc,
                ButtonRunning = data.ButtonRunning,
                Rarity = data.Rarity,
            };
        }

        public static P10EventInfo ToP10EventRiskInfo(this FsP10BattleEventScoutData data)
        {
            if (data == null) return null;

            return new P10EventInfo
            {
                Key = data.Key,
                Title = data.EventTitle,
                Desc = data.RiskDesc,
                Icon = data.EventIcon,
                EventIcon = data.EventIcon,
                Model = data.Model,
                ButtonDesc = data.ButtonDesc,
                ButtonRunning = data.ButtonRunning,
                Rarity = data.Rarity,
            };
        }

        public static P10EventInfo ToP10EventNegInfo(this FsP10BattleEventPactData data)
        {
            if (data == null) return null;

            return new P10EventInfo
            {
                Key = data.Key,
                Title = data.EventTitle,
                Desc = data.RightDesc,
                Icon = data.EventIcon,
                EventIcon = data.EventIcon,
                Model = data.Model,
                ButtonDesc = data.ButtonDesc,
                ButtonRunning = data.ButtonRunning,
                Rarity = data.Rarity,
            };
        }

        public static P10EventInfo ToP10EventRewardInfo(this FsP10BattleEventLootData data)
        {
            if (data == null) return null;

            return new P10EventInfo
            {
                Key = data.Key,
                Title = data.EventTitle,
                Desc = data.EffectDesc,
                Icon = data.EventIcon,
                EventIcon = data.EventIcon,
                Model = data.Model,
                ButtonDesc = data.ButtonDesc,
                ButtonRunning = data.ButtonRunning,
                Rarity = data.Rarity,
            };
        }
        

        #endregion

        #region  伤害修改器

        public static int GetUnitParam( FsBattleUnityParamType paramType , FsBattleLogic battle , FsUnitLogic source , FsUnitLogic target , FsLinkableInfo linkableInfo , SkillBase affectSkill )
        {
            switch( linkableInfo.GetInfoType())
            {
                case LinkableInfoType.Damage:
                    return GetUnitParamDmg( paramType , battle , source , target , (FsDamageInfo)linkableInfo , affectSkill );
                default:
                    return GetUnitParamDefault( paramType , battle , source , target , linkableInfo , affectSkill );
            }
        }

        /// <summary>
        /// 来源护甲档数（X=40005）：每满 10% 最大生命值的护甲为 1 档，clamp 到 [0,10]。
        /// 护甲 0 / source 为空 / HpMax&lt;=0 返回 0；用 long 做中间量，避免 ArmorCurrent(=int.MaxValue 上限) × 10 溢出。
        /// </summary>
        private static int GetSourceArmorLevel( FsUnitLogic source )
        {
            if ( source == null || source.HpMax <= 0 )
                return 0;

            long level = (long)source.ArmorCurrent * 10 / source.HpMax;
            if ( level < 0 )
                level = 0;
            else if ( level > 10 )
                level = 10;
            return (int)level;
        }

        /// <summary>
        /// 来源所属队伍中所有存活单位的魔法攻击力之和（X=1012）。
        /// 口径与主值类型 P10PropType.TeamMagicAtk（CalculateBaseValue）完全一致 —— 两处共用本方法，避免口径漂移。
        /// source 为 null（或 battle 为空）返回 0。
        /// </summary>
        private static int GetTeamMagicAtk( FsBattleLogic battle , FsUnitLogic source )
        {
            if ( source == null || battle == null )
                return 0;

            List<FsUnitLogic> teamUnits = new List<FsUnitLogic>();
            battle.EntityService.CollectUnits(teamUnits, ( b, u ) => u.EntityType == FsEntityType.Unit && u.TeamID == source.TeamID && u.IsLive());
            int teamMagicAtk = 0;
            foreach ( var u in teamUnits )
            {
                teamMagicAtk += u.Property.Get(FsUnitPropertyType.MagicAttack);
            }
            return teamMagicAtk;
        }

        /// <summary>
        /// 来源所在【对抗组】内的存活敌方单位数（X=1014 的判定基准）。
        /// 口径与 8 号筛选器「对阵组」(ConfrontationGroup) 完全一致：来源未归入任何对抗组时回退为"全场敌人"
        /// （站位系统未启用、或 Back/Append 行单位不归组，都会走这一支），避免这些情形下条件恒为 false。
        /// battle / source 为 null 返回 0。
        /// </summary>
        private static int GetSourceGroupAliveEnemyCount( FsBattleLogic battle , FsUnitLogic source )
        {
            if ( battle == null || source == null )
                return 0;

            var posMgr = battle.PositionManager;
            var myGroup = posMgr != null && posMgr.IsEnabled ? posMgr.GetGroup(source) : null;

            List<FsUnitLogic> enemies = new List<FsUnitLogic>();
            battle.EntityService.CollectUnits(enemies, ( b, u ) =>
                u.EntityType == FsEntityType.Unit
                && u.TeamID != source.TeamID
                && u.IsLive()
                && ( myGroup == null || posMgr.GetGroup(u) == myGroup ));

            return enemies.Count;
        }

        /// <summary>
        /// 沿 FsLinkableInfo 链上溯，取最近的一个【父级】伤害事件（不含自身）。
        /// 用于 X=1016：挂在治疗技能上的 DMO，其自身的伤害信息目标是施法者自己，
        /// 必须回溯到父级伤害事件才能拿到真正被击的目标。找不到返回 null。
        /// </summary>
        private static FsDamageInfo GetNearestParentDamageInfo( FsLinkableInfo linkableInfo )
        {
            if ( linkableInfo == null )
                return null;

            var pInfo = linkableInfo.parentInfo;
            while ( pInfo != null )
            {
                if ( pInfo.GetInfoType() == LinkableInfoType.Damage )
                    return pInfo as FsDamageInfo;
                pInfo = pInfo.parentInfo;
            }
            return null;
        }

        /// <summary>
        /// 父级伤害事件的被击目标流血层数（X=1016）。
        /// 层数口径与 TargetBleedCount(102) 完全一致：按流血施加者 = 该父级伤害的来源统计。
        /// 无父级伤害 / 父级伤害无目标返回 0。
        /// </summary>
        private static int GetParentDamageTargetBleedCount( FsBattleLogic battle , FsLinkableInfo linkableInfo )
        {
            var parentDamage = GetNearestParentDamageInfo(linkableInfo);
            if ( parentDamage == null || parentDamage.Target == null )
                return 0;

            return parentDamage.Target.GetBuffCount(battle, FsBuffSingleCasterInfo.BleedingBuffKey, parentDamage.Source);
        }

        /// <summary>
        /// 目标流血层数（X=1017，**忽略来源**）：按流血 buff 的【独立组 UniqueId】取当前实例层数，不按施放者过滤。
        /// 与 TargetBleedCount(102) 的区别：102 的 runtimeKey 含施放者（BUF_black_bleeding 的
        /// CoverCheckType=Key_Source），队友作为 source 恒取到 0；本项用于"任意来源施加的流血"。
        /// battle / target 为 null、或查不到流血 buff 配置时返回 0。
        /// </summary>
        private static int GetTargetBleedCountAnySource( FsBattleLogic battle , FsUnitLogic target )
        {
            if ( battle == null || target == null )
                return 0;

            var bleedingData = battle.DataService.GetBuffData(FsBuffSingleCasterInfo.BleedingBuffKey);
            if ( bleedingData == null )
                return 0;

            return target.GetBuffCountByUniqueId(bleedingData.UniqueId);
        }

        public static int GetUnitParamDefault( FsBattleUnityParamType paramType , FsBattleLogic battle , FsUnitLogic source , FsUnitLogic target , FsLinkableInfo linkableInfo , SkillBase affectSkill )
        {
            switch ( paramType )
            {
                case FsBattleUnityParamType.Zero:
                    return 0;
                case FsBattleUnityParamType.IfTargetBleed:
                    if ( target != null )
                    {
                       var BleedingBuffKey = FsBuffSingleCasterInfo.BleedingBuffKey;
                        return target.HasBuff(battle, BleedingBuffKey , source ) ? 1 : 0;
                    }
                    else
                        return 0;
                case FsBattleUnityParamType.TargetBleedCount:
                {
                    var BleedingBuffKey = FsBuffSingleCasterInfo.BleedingBuffKey;
                    return target?.GetBuffCount(battle, BleedingBuffKey, source ) ?? 0;
                }
                case FsBattleUnityParamType.TargetTrojanCount:
                    // 目标身上【木马】层数（口径与 TargetBleedCount 同族；无该 buff 返回 0）
                    return target?.GetBuffCount(battle, FsBuffSingleCasterInfo.TrojanBuffKey, source ) ?? 0;
                case FsBattleUnityParamType.TargetHealthGreater50:
                    return target?.HpPercent >= 0.5 ? 1 : 0;
                case FsBattleUnityParamType.SourceMagicIncPctGreaterThan40:
                    if ( source == null || target == null )
                        return 0;
                    var sourceMagicInc = source.Property.Get(FsUnitPropertyType.MagicDmgPct);    // 施法者法术增伤
                    var targetMagicResist = target.Property.Get(FsUnitPropertyType.MagicDefPct); // 目标法术抵抗
                    return (sourceMagicInc - targetMagicResist) > 400 ? 1 : 0;
                case FsBattleUnityParamType.SourceMagicIncPctGreaterThan80:
                    // 与 SourceMagicIncPctGreaterThan40 同口径，仅阈值 400 → 800（有效法术增伤 > 80%）
                    if ( source == null || target == null )
                        return 0;
                    var sourceMagicInc80 = source.Property.Get(FsUnitPropertyType.MagicDmgPct);    // 施法者法术增伤
                    var targetMagicResist80 = target.Property.Get(FsUnitPropertyType.MagicDefPct); // 目标法术抵抗
                    return (sourceMagicInc80 - targetMagicResist80) > 800 ? 1 : 0;
                case FsBattleUnityParamType.SourceHasArmor:
                    if ( source == null )
                        return 0;
                    return source.ArmorCurrent > 0 ? 1 : 0;
                case FsBattleUnityParamType.SourceArmorLevel:
                    return GetSourceArmorLevel(source);
                case FsBattleUnityParamType.SourceArmorCurrent:
                    return source == null ? 0 : Mathf.Max(0, source.ArmorCurrent);
                case FsBattleUnityParamType.TargetHasArmor:
                    // 目标是否有护甲（与 SourceHasArmor=40004 互为「目标/来源」版本）；target 为空返回 0
                    return (target != null && target.ArmorCurrent > 0) ? 1 : 0;
                case FsBattleUnityParamType.TeamMagicAttack:
                    return GetTeamMagicAtk(battle, source);
                case FsBattleUnityParamType.TargetBadEffectCountGE3:
                    // 目标负面效果数量 >= 3 返回 1：口径与 BadEffectCount(1004) 同源（同一个 GetBadEffectCount），仅加阈值比较
                    return target != null && target.GetBadEffectCount(battle) >= 3 ? 1 : 0;
                case FsBattleUnityParamType.SourceGroupAliveEnemyCountEQ1:
                    // 来源所在对抗组内存活敌方单位数 == 1（口径见 GetSourceGroupAliveEnemyCount）
                    return GetSourceGroupAliveEnemyCount(battle, source) == 1 ? 1 : 0;
                case FsBattleUnityParamType.TargetBleedCountGE5:
                {
                    var BleedingBuffKeyGE5 = FsBuffSingleCasterInfo.BleedingBuffKey;
                    return ( target?.GetBuffCount(battle, BleedingBuffKeyGE5, source) ?? 0 ) >= 5 ? 1 : 0;
                }
                case FsBattleUnityParamType.ParentDamageTargetBleedCount:
                    return GetParentDamageTargetBleedCount(battle, linkableInfo);
                case FsBattleUnityParamType.TargetBleedCountAnySource:
                    return GetTargetBleedCountAnySource(battle, target);
                case FsBattleUnityParamType.BadEffectKindCount:
                    // 目标负面效果【种类数】（口径见 GetBadEffectKindCount）：同种不同来源/等级/普通·强化变体只算 1 种；
                    // 与实例数 BadEffectCount(1004) 互不影响；target 为 null 返回 0
                    // 需求：作为伤害修正参数使用时上限为 6。
                    return Mathf.Min(target?.GetBadEffectKindCount(battle) ?? 0, 6);
                case FsBattleUnityParamType.TargetBadEffectKindCountGE2:
                    // 目标负面效果【种类数】>=2 返回 1，否则 0（口径与 BadEffectKindCount=1019 同源，仅加阈值比较）；
                    // target 为 null 返回 0。与伤害链路 GetUnitParamDmg 的同名分支保持一致。
                    return ( target?.GetBadEffectKindCount(battle) ?? 0 ) >= 2 ? 1 : 0;
                case FsBattleUnityParamType.ParentDamageTargetBadEffectLayerCount:
                {
                    // 父级伤害事件的被击目标减益总层数（Buff 上下文：act_buff 的 parentInfo 即触发伤害）
                    var parentDamage = GetNearestParentDamageInfo(linkableInfo);
                    return parentDamage?.Target?.GetBadEffectLayerCount(battle) ?? 0;
                }
            }
            return 0;

        }

        public static int GetUnitParamDmg( FsBattleUnityParamType paramType , FsBattleLogic battle , FsUnitLogic source , FsUnitLogic target , FsDamageInfo dmgInfo , SkillBase affectSkill )
        {
            switch ( paramType )
            {
                case FsBattleUnityParamType.Zero:
                    return 0;
                case FsBattleUnityParamType.IfDmgCriticalAttack:
                    if ( dmgInfo != null )
                    {
                        return dmgInfo.HasProcessTags(FsDamageInfoProcessTag.IsCritical) ? 1 : 0;
                    }
                    else
                        return 0;
                case FsBattleUnityParamType.DmgCriticalAttackCnt:
                    if ( dmgInfo != null )
                        return dmgInfo.GetCriticalDamageCount();
                    else
                        return 0;
                case FsBattleUnityParamType.IfTargetBleed:
                    if ( target != null )
                    {
                        var BleedingBuffKey = FsBuffSingleCasterInfo.BleedingBuffKey;
                        return target.HasBuff(battle, BleedingBuffKey , source ) ? 1 : 0;
                    }
                    else
                        return 0;
                case FsBattleUnityParamType.TargetBleedCount:
                    {
                        var BleedingBuffKey = FsBuffSingleCasterInfo.BleedingBuffKey;
                        return target?.GetBuffCount(battle, BleedingBuffKey, source ) ?? 0;
                    }
                case FsBattleUnityParamType.TargetTrojanCount:
                    // 目标身上【木马】层数（口径与 TargetBleedCount 同族；无该 buff 返回 0）
                    return target?.GetBuffCount(battle, FsBuffSingleCasterInfo.TrojanBuffKey, source ) ?? 0;
                case FsBattleUnityParamType.TargetHealthGreater50:
                    return target?.HpPercent >= 0.5 ? 1 : 0;
                case FsBattleUnityParamType.TargetLightingCount:
                    var LightingBuffKey = FsBuffSingleCasterInfo.LightingBuffKey;
                    return target?.GetBuffCount(battle, LightingBuffKey, source ) ?? 0;
                case FsBattleUnityParamType.AtkSpdDifferenceBetweenSourceAndTarget:
                    var sourceAtkSpd = source?.Property.Get(FsUnitPropertyType.AttackSpdPct) ?? 0;
                    var targetAtkSpd = target?.Property.Get(FsUnitPropertyType.AttackSpdPct) ?? 0;
                    return Mathf.Clamp( sourceAtkSpd - targetAtkSpd , 0 , 2000);
                case FsBattleUnityParamType.BadEffectCount:
                    return target?.GetBadEffectCount(battle ) ?? 0;
                case FsBattleUnityParamType.GoodEffectCount:
                    return target?.GetGoodEffectCount(battle ) ?? 0;
                case FsBattleUnityParamType.TargetHealthPercent:
                {
                    // 目标最大生命（绝对值）。英雄对决模式下生命上限 × DuelHpScale，
                    // 这里同比 ÷ 系数，保证「按目标生命百分比」的附加数值绝对量与原模式一致。
                    if ( target == null )
                        return 0;
                    float duelScale = battle != null ? battle.DuelHpScale : 1f;
                    return Mathf.RoundToInt( target.HpMax / ( duelScale > 0f ? duelScale : 1f ) );
                }

                case FsBattleUnityParamType.AffectCritRate:
                    if ( affectSkill?.Owner != null )
                    {
                        return (int)affectSkill.Owner.Property.Get(FsUnitPropertyType.CriticalPct);
                    }
                    else
                        return 0;
                case FsBattleUnityParamType.IsFriend01:
                    if ( affectSkill?.Owner == null || target == null )
                        return 0;
                    return battle.EntityService.IsFriend(affectSkill.Owner,target) ? 1 : 0;
                case FsBattleUnityParamType.IsFriendPN:
                    if ( affectSkill?.Owner == null || target == null )
                        return 0;
                    return battle.EntityService.IsFriend(affectSkill.Owner,target) ? 1 : -1;
                case FsBattleUnityParamType.IsEnemy01:
                    if ( affectSkill?.Owner == null || target == null )
                        return 0;
                    return battle.EntityService.IsEnemy(affectSkill.Owner,target) ? 0 : 1;
                case FsBattleUnityParamType.IsEnemyPN:
                    if ( affectSkill?.Owner == null || target == null )
                        return 0;
                    return battle.EntityService.IsEnemy(affectSkill.Owner,target) ? 1 : -1;
                case FsBattleUnityParamType.CurrentDmgSegmentCount:
                    if ( dmgInfo != null )
                        return dmgInfo.DmgCnt;
                    else
                        return 0;
                case FsBattleUnityParamType.SourceMagicIncPctGreaterThan40:
                    // 口径与法术伤害结算的 magicAdd 一致：
                    // (施法者法术增伤 + 本次伤害额外法术增伤) − (目标法术抵抗 + 本次伤害额外法术抵抗) > 400 返回 1。
                    if ( source == null || target == null || dmgInfo == null )
                        return 0;
                    var sourceMagicInc = source.Property.Get(FsUnitPropertyType.MagicDmgPct) + dmgInfo.ExtraMagicDmgPct;    // 施法者法术增伤
                    var targetMagicResist = target.Property.Get(FsUnitPropertyType.MagicDefPct) + dmgInfo.ExtraMagicDefPct; // 目标法术抵抗
                    return (sourceMagicInc - targetMagicResist) > 400 ? 1 : 0;
                case FsBattleUnityParamType.SourceMagicIncPctGreaterThan80:
                    // 与 SourceMagicIncPctGreaterThan40 同口径，仅阈值 400 → 800（有效法术增伤 > 80%）：
                    // (施法者法术增伤 + 本次伤害额外法术增伤) − (目标法术抵抗 + 本次伤害额外法术抵抗) > 800 返回 1。
                    if ( source == null || target == null || dmgInfo == null )
                        return 0;
                    var sourceMagicInc80 = source.Property.Get(FsUnitPropertyType.MagicDmgPct) + dmgInfo.ExtraMagicDmgPct;    // 施法者法术增伤
                    var targetMagicResist80 = target.Property.Get(FsUnitPropertyType.MagicDefPct) + dmgInfo.ExtraMagicDefPct; // 目标法术抵抗
                    return (sourceMagicInc80 - targetMagicResist80) > 800 ? 1 : 0;
                case FsBattleUnityParamType.SourceSkillDamagePctLessThan50:
                    // 来源技能自身伤害倍率 < 50%：取本次伤害的配置倍率 dmgInfo.VarPct
                    // （CreateP10Damage 里 info.VarPct = [DMG] 第 2 段，千分制；DMO 增伤走 ExtraValuePct，不改 VarPct → 等价"来源技能配置的原倍率"）。
                    // 只认正倍率：VarPct <= 0（治疗/负倍率伤害，如 [DMG]{3#-120#...}）恒不命中；阈值写死 500（严格小于，500 本身不加成）。
                    if ( dmgInfo == null )
                        return 0;
                    return ( dmgInfo.VarPct > 0 && dmgInfo.VarPct < 500 ) ? 1 : 0;
                case FsBattleUnityParamType.SourcePhysicsIncPctPer30:
                    // 来源物理增伤每 30% 返回 1（倍数），口径与物理伤害结算的 physicsAdd 一致：
                    // (施法者物理增伤 + 本次伤害额外物理增伤) − (目标物理抵抗 + 本次伤害额外物理抵抗)。
                    // 不足 300（30%）或为负返回 0，不做负向扣减。
                    if ( source == null || target == null || dmgInfo == null )
                        return 0;
                    var physicsInc = source.Property.Get(FsUnitPropertyType.PhysicsDmgPct) + dmgInfo.ExtraPhysicsDmgPct
                                   - target.Property.Get(FsUnitPropertyType.PhysicsDefPct) - dmgInfo.ExtraPhysicsDefPct;
                    return physicsInc > 0 ? physicsInc / 300 : 0;
                case FsBattleUnityParamType.SourceHasArmor:
                    if ( source == null )
                        return 0;
                    return source.ArmorCurrent > 0 ? 1 : 0;
                case FsBattleUnityParamType.SourceArmorLevel:
                    return GetSourceArmorLevel(source);
                case FsBattleUnityParamType.SourceArmorCurrent:
                    return source == null ? 0 : Mathf.Max(0, source.ArmorCurrent);
                case FsBattleUnityParamType.TargetHasArmor:
                    // 目标是否有护甲（与 SourceHasArmor=40004 互为「目标/来源」版本）；target 为空返回 0
                    return (target != null && target.ArmorCurrent > 0) ? 1 : 0;
                case FsBattleUnityParamType.LogicDistanceBetweenSourceAndTarget:
                    // 来源与目标各自所在对决组的走廊列号之差（己后0/己中1/己前2/敌前3/敌中4/敌后5），取值 0..5
                    if ( source == null || target == null )
                        return 0;
                    return Mathf.Abs( GetGridCol(source.RealTimeUnitLogicPosition)
                                    - GetGridCol(target.RealTimeUnitLogicPosition) );
                case FsBattleUnityParamType.TeamMagicAttack:
                    return GetTeamMagicAtk(battle, source);
                case FsBattleUnityParamType.TargetBadEffectCountGE3:
                    // 目标负面效果数量 >= 3 返回 1：口径与 BadEffectCount(1004) 同源（同一个 GetBadEffectCount），仅加阈值比较
                    return target != null && target.GetBadEffectCount(battle) >= 3 ? 1 : 0;
                case FsBattleUnityParamType.SourceGroupAliveEnemyCountEQ1:
                    // 来源所在对抗组内存活敌方单位数 == 1（口径见 GetSourceGroupAliveEnemyCount）
                    return GetSourceGroupAliveEnemyCount(battle, source) == 1 ? 1 : 0;
                case FsBattleUnityParamType.TargetBleedCountGE5:
                {
                    var BleedingBuffKeyGE5 = FsBuffSingleCasterInfo.BleedingBuffKey;
                    return ( target?.GetBuffCount(battle, BleedingBuffKeyGE5, source) ?? 0 ) >= 5 ? 1 : 0;
                }
                case FsBattleUnityParamType.ParentDamageTargetBleedCount:
                    // dmgInfo 是本次（治疗）伤害自身，其目标为施法者自己 → 必须回溯父级伤害事件
                    return GetParentDamageTargetBleedCount(battle, dmgInfo);
                case FsBattleUnityParamType.TargetBleedCountAnySource:
                    return GetTargetBleedCountAnySource(battle, target);
                case FsBattleUnityParamType.TargetBleedCountAnySourceGE5:
                    // 目标流血层数（忽略来源，按 UniqueId）≥5 返回 1
                    return GetTargetBleedCountAnySource(battle, target) >= 5 ? 1 : 0;
                case FsBattleUnityParamType.BadEffectKindCount:
                    // 目标负面效果【种类数】（口径见 GetBadEffectKindCount）：同种不同来源/等级/普通·强化变体只算 1 种；
                    // 与实例数 BadEffectCount(1004) 互不影响；target 为 null 返回 0
                    // 需求：作为伤害修正参数使用时上限为 6。
                    return Mathf.Min(target?.GetBadEffectKindCount(battle) ?? 0, 6);
                case FsBattleUnityParamType.TargetBadEffectKindCountGE2:
                    // 目标负面效果【种类数】>=2 返回 1，否则 0（口径与 BadEffectKindCount=1019 同源，仅加阈值比较）；
                    // target 为 null 返回 0。与非伤害链路 GetUnitParam 的同名分支保持一致。
                    return ( target?.GetBadEffectKindCount(battle) ?? 0 ) >= 2 ? 1 : 0;
                case FsBattleUnityParamType.SourceAttackSpeed:
                    // 来源的攻击速度（千分制，1000=100%）；用于"按攻速换算增伤"类效果
                    return source?.Property.Get(FsUnitPropertyType.AttackSpdPct) ?? 0;
                case FsBattleUnityParamType.DamageIsDot:
                    // 本次伤害是否带持续伤害标签（IsDotDamage）；非伤害上下文恒为 0
                    return dmgInfo != null && dmgInfo.HasTags(FsDamageInfoTag.IsDotDamage) ? 1 : 0;
                case FsBattleUnityParamType.ParentDamageTargetBadEffectLayerCount:
                {
                    // 父级伤害事件的被击目标减益总层数（伤害链路；dmgInfo 自身目标可能是施法者，需回溯父级）
                    var parentDamage = GetNearestParentDamageInfo(dmgInfo);
                    return parentDamage?.Target?.GetBadEffectLayerCount(battle) ?? 0;
                }
                case FsBattleUnityParamType.SourceBadEffectCount:
                    // 伤害来源的负面效果实例数（口径与 BadEffectCount=1004 同源，对象换成 source）；source 为空返回 0
                    return source?.GetBadEffectCount(battle) ?? 0;
            }
            return 0;
        }

        public static int GetParamCalculation( ParameterCalculationType type , int paramX , int valueA , int valueB, int counter = 0 )
        {
            switch ( type )
            {
                case ParameterCalculationType.UseA:
                    return valueA;
                case ParameterCalculationType.Multiply:
                    return paramX * valueA + valueB;
                case ParameterCalculationType.Exp:
                    return Mathf.RoundToInt( Mathf.Pow( (valueA * 0.001f), (paramX * 1.0f) ) * 1000 * valueB);
                case ParameterCalculationType.MultiplyOT:
                    return Mathf.FloorToInt( 0.001f * paramX * valueA) + valueB;
                case ParameterCalculationType.MultiplyAC:   // v2: A * C，C=持有技能计数器（忽略 X、B）
                    return valueA * counter;
                case ParameterCalculationType.MultiplyCounter:   // v2: (X*A + B) * C，C=持有技能计数器
                    return (paramX * valueA + valueB) * counter;
            }
            return 0;
        }

        /// <summary>
        /// v2: 解析乘数 C（MultiplyAC / MultiplyCounter 使用）。取持有技能自身计数器当前值；
        /// 无计数器登记的技能（非 PCA/PCS 技能）返回 0，此时 MultiplyAC / MultiplyCounter 均退化为 0（不产生修正）。
        /// </summary>
        private static int GetCounterValueForCalculation( SkillBase skill )
        {
            return ( skill != null && skill.HasPassiveCounter() ) ? skill.GetPassiveCounter() : 0;
        }

        public static void ModifyDamageInfo(FsBattleLogic battle, FsDamageInfo info , SkillBase parentSkill, FsDamageModifierConfig modifierConfig )
        {
            foreach ( var modifier in modifierConfig.damageModifier )
            {
                ModifyDamageInfo(battle, info, parentSkill, modifier);
            }
        }

        private static void ModifyDamageInfo(FsBattleLogic battle,FsDamageInfo info,SkillBase parentSkill,FsDamageModifier modifier )
        {
            var affectSkill = parentSkill;

            // get parameter 
            int paramX = GetUnitParam( modifier.paramXType , battle , info.Source , info.Target , info , affectSkill );

            int counter = GetCounterValueForCalculation(affectSkill);
            int value = GetParamCalculation( modifier.modifierType , paramX , modifier.valueA , modifier.valueB , counter );

#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"伤害修改 [{modifier.modifierType}] [{modifier.modifierTarget}] ParamX {paramX} ValueA {modifier.valueA} ValueB {modifier.valueB} {value}");
            int p10AuditBefore = P10BattleAuditTrace.GetModifierValue(info, modifier.modifierTarget);
#endif
            
            
            switch( modifier.modifierTarget )
            {
                case DamageInfoModifierTarget.DamagePct:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[主值伤害系数]修改 修改前 {info.ExtraValuePct} 修改后 {info.ExtraValuePct + value}");
#endif
                    info.ExtraValuePct += value;
                    break;
                case DamageInfoModifierTarget.DmgCnt:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[伤害次数]修改 修改前 {info.DmgCnt} 修改后 {info.DmgCnt + value}");
#endif
                    info.ExtraDmgCnt += value;
                    break;
                case DamageInfoModifierTarget.DmgAdd:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外伤害]修改 修改前 {info.ValueAdd} 修改后 {info.ValueAdd + value}");
#endif
                    info.ValueAdd += value;
                    break;
                case DamageInfoModifierTarget.DirectValueAdd:
                {
                    // 【硬顶】按目标生命百分比附加的伤害（X=1006 目标最大生命），单次附加值
                    // 不超过施法者自身生命上限的 50%。写死在计算里，配表侧无法绕过。
                    // 英雄对决模式：paramX 已 ÷ DuelHpScale，这里硬顶同样 ÷ 系数，保持原模式强度。
                    var addValue = value;
                    if ( modifier.paramXType == FsBattleUnityParamType.TargetHealthPercent && info.Source != null )
                    {
                        float duelScale = battle != null ? battle.DuelHpScale : 1f;
                        var cap = Mathf.FloorToInt( info.Source.Property.Get( FsUnitPropertyType.HpMax ) / duelScale * 0.5f );
                        if ( addValue > cap )
                        {
#if UNITY_EDITOR
                            FsBattleLogUnity.Log(battle,$"进行[直接数值增加]生命百分比附加硬顶生效 原值 {addValue} 上限 {cap}");
#endif
                            addValue = cap;
                        }
                    }
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[直接数值增加]修改 修改前 {info.ExtraFlatDamage} 修改后 {info.ExtraFlatDamage + addValue}");
#endif
                    info.ExtraFlatDamage += addValue;
                    break;
                }
                case DamageInfoModifierTarget.ExtraCriticalPct:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外暴击]修改 修改前 {info.ExtraCriticalPct} 修改后 {info.ExtraCriticalPct + value}");
#endif
                    info.ExtraCriticalPct += value;
                    break;  
                case DamageInfoModifierTarget.ExtraCriticalBonus:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外暴击伤害]修改 修改前 {info.ExtraCriticalBonus} 修改后 {info.ExtraCriticalBonus + value}");
#endif
                    info.ExtraCriticalBonus += value;
                    break;
                case DamageInfoModifierTarget.ExtraAccurate:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外命中]修改 修改前 {info.ExtraAccurate} 修改后 {info.ExtraAccurate + value}");
#endif
                    info.ExtraAccurate += value;
                    break;
                case DamageInfoModifierTarget.ExtraDamageBase:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外基础伤害]修改 修改前 {info.ExtraDamageBase} 修改后 {info.ExtraDamageBase + value}");
#endif
                    info.ExtraDamageBase += value;
                    break;
                case DamageInfoModifierTarget.ExtraPhysicsDmgPct:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外物理伤害百分比]修改 修改前 {info.ExtraPhysicsDmgPct} 修改后 {info.ExtraPhysicsDmgPct + value}");
#endif
                    info.ExtraPhysicsDmgPct += value;
                    break;
                case DamageInfoModifierTarget.ExtraMagicDmgPct:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外魔法伤害百分比]修改 修改前 {info.ExtraMagicDmgPct} 修改后 {info.ExtraMagicDmgPct + value}");
#endif
                    info.ExtraMagicDmgPct += value;
                    break;
                case DamageInfoModifierTarget.ExtraAllDmgPct:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外所有伤害百分比]修改 修改前 {info.ExtraAllDmgPct} 修改后 {info.ExtraAllDmgPct + value}");
#endif
                    info.ExtraAllDmgPct += value;
                    break;
                case DamageInfoModifierTarget.ExtraEffectAccurate:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外效果命中]修改 修改前 {info.ExtraEffectAccurate} 修改后 {info.ExtraEffectAccurate + value}");
#endif
                    info.ExtraEffectAccurate += value;
                    break;
                case DamageInfoModifierTarget.ModifyDamageByStep:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[阶梯伤害]修改 修改前 {info.DamageAddByStep} 修改后 {info.DamageAddByStep + value}");
#endif
                    info.DamageAddByStep += value;
                    break;
                case DamageInfoModifierTarget.ExtraCauseHealPct:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外造成治疗百分比]修改 修改前 {info.ExtraCauseHealPct} 修改后 {info.ExtraCauseHealPct + value}");
#endif
                    info.ExtraCauseHealPct += value;
                    break;
                case DamageInfoModifierTarget.ExtraDefend:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外防御]修改 修改前 {info.ExtraDefend} 修改后 {info.ExtraDefend + value}");
#endif
                    info.ExtraDefend += value;
                    break;
                case DamageInfoModifierTarget.ExtraMagicDefend:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外魔法防御]修改 修改前 {info.ExtraMagicDefend} 修改后 {info.ExtraMagicDefend + value}");
#endif
                    info.ExtraMagicDefend += value;
                    break;
                case DamageInfoModifierTarget.ExtraCriticalPctDef:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外暴击防御百分比]修改 修改前 {info.ExtraCriticalPctDef} 修改后 {info.ExtraCriticalPctDef + value}");
#endif
                    info.ExtraCriticalPctDef += value;
                    break;
                case DamageInfoModifierTarget.ExtraDodge:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外闪避]修改 修改前 {info.ExtraDodge} 修改后 {info.ExtraDodge + value}");
#endif
                    info.ExtraDodge += value;
                    break;
                case DamageInfoModifierTarget.ExtraPhysicsDefPct:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外物理防御百分比]修改 修改前 {info.ExtraPhysicsDefPct} 修改后 {info.ExtraPhysicsDefPct + value}");
#endif
                    info.ExtraPhysicsDefPct += value;
                    break;
                case DamageInfoModifierTarget.ExtraMagicDefPct:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外魔法防御百分比]修改 修改前 {info.ExtraMagicDefPct} 修改后 {info.ExtraMagicDefPct + value}");
#endif
                    info.ExtraMagicDefPct += value;
                    break;
                case DamageInfoModifierTarget.ExtraAllDefPct:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外所有防御百分比]修改 修改前 {info.ExtraAllDefPct} 修改后 {info.ExtraAllDefPct + value}");
#endif
                    info.ExtraAllDefPct += value;
                    break;
                case DamageInfoModifierTarget.ExtraDefReduce:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外防御降低]修改 修改前 {info.ExtraDefReduce} 修改后 {info.ExtraDefReduce + value}");
#endif
                    info.ExtraDefReduce += value;
                    break;
                case DamageInfoModifierTarget.ExtraGetHealPct:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[额外获得治疗百分比]修改 修改前 {info.ExtraGetHealPct} 修改后 {info.ExtraGetHealPct + value}");
#endif
                    info.ExtraGetHealPct += value;
                    break;
                // 开关类：覆盖语义，A=1 打标记
                case DamageInfoModifierTarget.SuperCritMark:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[超级暴击标记]修改 修改前 {info.SuperCritMark} 修改后 {value}");
#endif
                    info.SuperCritMark = value;
                    break;
                // 累加型：法术增伤指数（千分制）+= value（默认 1000=1.0，DMO 202 每次 +value，指数放大法术增伤倍率）
                case DamageInfoModifierTarget.MagicIncExpAdd:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[法术增伤指数]修改 修改前 {info.MagicIncExp}({info.MagicIncExp * 0.001f:F3}) 修改后 {info.MagicIncExp + value}({(info.MagicIncExp + value) * 0.001f:F3})");
#endif
                    info.MagicIncExp += value;
                    break;
//                 case DamageInfoModifierTarget.ExtraMpRecoverPerDmg:
// #if UNITY_EDITOR
//                     FsBattleLogUnity.Log(battle,$"进行[每伤害MP回复]修改 修改前 {info.ExtraMpSourceRecoverPerDmg} 修改后 {info.ExtraMpSourceRecoverPerDmg + value}");
// #endif
//                     info.ExtraMpSourceRecoverPerDmg += value;
//                     break;
                case DamageInfoModifierTarget.ExtraSelfValue:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"进行[自身倍率修改]修改 修改前 {info.ExtraSelfValue} 修改后 {info.ExtraSelfValue + value}");
#endif
                    info.ExtraSelfValue += value;
                    break;
                // case DamageInfoModifierTarget.AtkAsArmor:  // 已废弃：护甲获得由 ARM 配置实现（FsArmorInfo.CreateP10Armor → ProcessArmor 结算），不走 DMO 修改
                //     if ( info.Source == null )
                //         break;
                // #if UNITY_EDITOR
                //     FsBattleLogUnity.Log(battle,$"进行[攻击转化为护甲]修改 攻击值 {info.Source.Property.Get(FsUnitPropertyType.Attack)} 转化值 {(int)(info.Source.Property.Get(FsUnitPropertyType.Attack) * value * 0.001f)}");
                // #endif
                //     var sourceAtk = info.Source.Property.Get(FsUnitPropertyType.Attack);
                //     info.ExtraSourceArmor += (int)(sourceAtk * value * 0.001f );
                //     break;


            }
#if UNITY_EDITOR
                int p10AuditAfter = P10BattleAuditTrace.GetModifierValue(info, modifier.modifierTarget);
                P10BattleAuditTrace.RecordModifier(battle, info, affectSkill, modifier.modifierTarget.ToString(), paramX, modifier.valueA, modifier.valueB, value, p10AuditBefore, p10AuditAfter);
#endif
        }

        #endregion

        #region  Buff施放器

        
        /// <summary>
        /// SBM 匹配：先精确 buffKey（或 "ALL" 通配），再回退按 buff 的【GroupKey（GroupId / BUFG_*）】匹配。
        /// buff 无 GroupId（找不到 GroupKey）时回退按 Key 匹配（已由 IsMatchKey 的精确 key 判断覆盖）。
        /// 不涉及 UniqueId（独立组，仅供覆盖/移除/DOT 判型用）。
        /// 匹配对象是本次实际施加的 buff（FinalBuffKey），恒为合法 buff key，GetBuffData 不会 miss。
        /// 注意：type 8（换 Key）语义是"旧 key → 新 key"，group key 无法折叠，配表侧不应给 type 8 配 group key。
        /// </summary>
        static private bool IsMatchSingleBuffKey( FsBattleLogic battle , FsSingleBuffModifier modifier , string buffKey )
        {
            if ( modifier.IsMatchKey(buffKey) )
                return true;
            var buffData = battle.DataService.GetBuffData(buffKey);
            if ( buffData == null )
                return false;
            return !string.IsNullOrEmpty(buffData.GroupId) && modifier.buffKey == buffData.GroupId;
        }

        /// <summary>
        /// SBM 修改源身份：`技能Key + 词条序号` → 稳定 hash（FNV-1a，纯整数运算，帧同步安全；
        /// 不用 string.GetHashCode()，其跨运行时/跨版本不保证一致）。
        /// </summary>
        static private int GetSingleBuffModifierIdentity( string sourceSkillKey , int modifierIndex )
        {
            unchecked
            {
                uint hash = 2166136261u;
                if ( !string.IsNullOrEmpty(sourceSkillKey) )
                {
                    for ( int i = 0 ; i < sourceSkillKey.Length ; i++ )
                    {
                        hash ^= sourceSkillKey[i];
                        hash *= 16777619u;
                    }
                }
                hash ^= (uint)modifierIndex;
                hash *= 16777619u;
                return (int)hash;
            }
        }

        /// <summary>
        /// 对单个 Buff 施加一条 SBM 修改。
        /// <paramref name="modifierIndex"/> = 该修改在所属 `[SBM]` 配置里的词条序号（从 0 起），用于唯一性判定；
        /// 传负数表示**不参与唯一性**（仅 buff 自带的 `[BUF]` 内联修改器走这条：它每次施放天然只应用一次）。
        ///
        /// SBM 只允许 unique 修改：同一修改源对同一单 Buff 实例最多生效一次。
        /// 重复命中 = 多单位持有同一张 SBM 卡（全局/跨单位修改需求）→ 忽略本次并报错。
        /// </summary>
        static public void ApplySingleBuffModifier( FsBattleLogic battle , FsLinkableInfo parentInfo , FsBuffSingleCasterInfo buffInfo , FsSingleBuffModifier modifier , SkillBase affectSkill , int modifierIndex )
        {
            if ( string.IsNullOrEmpty(buffInfo.FinalBuffKey) )
                return;
            
            if ( modifier.IsNull() ) return;

            if ( !IsMatchSingleBuffKey(battle, modifier, buffInfo.FinalBuffKey) )
                return;

            // SBM 唯一性：同一修改源对同一单 Buff 实例只生效一次。
            // 判定放在 key 匹配之后，避免不匹配的词条白白占用身份。
            if ( modifierIndex >= 0 )
            {
                var identity = GetSingleBuffModifierIdentity(affectSkill?.Key , modifierIndex);
                if ( !buffInfo.TryRegistSingleBuffModifier(identity) )
                {
                    FsDebug.LogError($"[SBM] 唯一性冲突：单Buff[{buffInfo.FinalBuffKey}] 已被同一修改源(技能 {affectSkill?.Key} 词条 {modifierIndex})修改过，本次忽略。" +
                                     $"当前不支持全局/跨单位修改，请检查是否有多个单位持有同一张 SBM 卡。");
                    return;
                }
            }

            var paramX = P10Ext.GetUnitParam( modifier.ParamType , battle , buffInfo.Source , buffInfo.Target , parentInfo , affectSkill );
            var counter = GetCounterValueForCalculation(affectSkill);
            var Value = P10Ext.GetParamCalculation( modifier.CalculateType , paramX , modifier.ValueA , modifier.ValueB , counter );
            
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"施加buff修改 [{modifier.ModifierType}] ParamX {paramX} ValueA {modifier.ValueA} ValueB {modifier.ValueB} {Value}");
#endif
            switch( modifier.ModifierType )
            {
                case FsSingleBuffModifierType.DirectModifyCastPct:
                    buffInfo.CastPct = Value;
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"修改施放概率 修改为 {Value}");
#endif
                    break;
                case FsSingleBuffModifierType.DirectModifyLayerIncrease:
                    buffInfo.LayerIncrease = Value;
                    
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"修改层数 修改为 {Value}");
#endif
                    break;
                case FsSingleBuffModifierType.DirectModifyLastTime:
                    buffInfo.LastTime = Value;
                    
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"修改持续时间 修改为 {Value}");
#endif
                    break;
                case FsSingleBuffModifierType.DirectModifyTriggerCount:
                    buffInfo.TriggerCount = Value;
                    
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"修改触发次数 修改为 {Value}");
#endif
                    break;
                case FsSingleBuffModifierType.DirectChangeBuffKey:
                    buffInfo.ExtraBuffKey = modifier.ExtraBuffKey;
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"修改BuffKey 修改为 {modifier.ExtraBuffKey}");
#endif
                break;

                case FsSingleBuffModifierType.AddEffectAccurate:
                    buffInfo.ExtraEffectAccurate += Value;
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"修改额外效果准确率 增加 {Value} 增加到 {buffInfo.ExtraEffectAccurate}");
#endif
                    break;
                case FsSingleBuffModifierType.AddEffectDefPct:
                    buffInfo.ExtraEffectDefPct += Value;
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"修改额外效果防御百分比 增加 {Value} 增加到 {buffInfo.ExtraEffectDefPct}");
#endif
                    break;
                case FsSingleBuffModifierType.AddCastPct:
                    buffInfo.ExtraCastPct += Value;
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"修改额外施放概率 增加 {Value} 增加到 {buffInfo.ExtraCastPct}");
#endif
                    break;
                case FsSingleBuffModifierType.AddLayerIncrease:
                    buffInfo.ExtraLayerIncrease += Value;
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"修改额外层数 增加 {Value} 增加到 {buffInfo.ExtraLayerIncrease}");
#endif
                    break;

                case FsSingleBuffModifierType.AddLastTime:
                    buffInfo.ExtraLastTime += Value;
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"修改额外持续时间 增加 {Value} 增加到 {buffInfo.ExtraLastTime}");
#endif
                    break;
                case FsSingleBuffModifierType.AddTriggerCount:
                    buffInfo.ExtraTriggerCount += Value;
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"修改额外触发次数 增加 {Value} 增加到 {buffInfo.ExtraTriggerCount}");
#endif
                    break;
                case FsSingleBuffModifierType.AddMaxLayerCount:
                    buffInfo.ExtraMaxLayerCount += Value;
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"修改额外最大层数 增加 {Value} 增加到 {buffInfo.ExtraMaxLayerCount}");
#endif
                    break;
                case FsSingleBuffModifierType.AddLayerDecrease:
                    buffInfo.ExtraLayerDecrease += Value;
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"修改额外层数减少 增加 {Value} 增加到 {buffInfo.ExtraLayerDecrease}");
#endif
                    break;
                case FsSingleBuffModifierType.AddTriggerInterval:
                    buffInfo.ExtraTriggerInterval += Value;
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"修改额外触发间隔 增加 {Value} 增加到 {buffInfo.ExtraTriggerInterval}");
#endif
                    break;
                case FsSingleBuffModifierType.AddValuePct:
                    buffInfo.ExtraValuePct += Value;
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"修改额外主值值 增加 {Value} 增加到 {buffInfo.ExtraValuePct}");
#endif
                    break;
            }

        }

        // public static void ParseToBuffCaster(string config, ref FsBuffCasterModifier data)
        // {
        //     if ( !string.IsNullOrEmpty(config) )
        //     {
        //         var parts = config.Split(',');
        //         if ( parts.Length == 2 )
        //         {
        //             data.buffKey = parts[0];
        //             data.CalculateType = ParameterCalculationType.UseA;
        //             data.ParamType = FsBattleUnityParamType.Zero;
        //             data.ValueA = int.Parse(parts[1]);
        //             data.ValueB = 0;
        //         }
        //         else
        //         if ( parts.Length == 4 )
        //         {
        //             data.buffKey = parts[0];
        //             data.CalculateType = (ParameterCalculationType)int.Parse(parts[1]);
        //             data.ParamType = (FsBattleUnityParamType)int.Parse(parts[2]);
        //             data.ValueA = int.Parse(parts[3]);
        //             data.ValueB = int.Parse(parts[4]);
        //         }else{
        //             FsDebug.LogError($"BuffCaster Config Error : {config} , Length must be 2 or 5");
        //         }
        //     }
        // }
        public static void CastBuff(FsBattleLogic battle, FsCmd cmd, FsLinkableInfo parentInfo , FsUnitLogic source, SkillBase sourceSkill, FsBuffCasterConfig buffCfg , FsTargetSelector targetSelector)
        {
            CastBuff(battle, cmd, parentInfo, source, sourceSkill, buffCfg, targetSelector, parentInfo?.ReportOwner);
        }

        public static void CastBuff(FsBattleLogic battle, FsCmd cmd, FsLinkableInfo parentInfo, FsUnitLogic source,
            SkillBase sourceSkill, FsBuffCasterConfig buffCfg, FsTargetSelector targetSelector, FsUnitLogic reportOwner)
        {
            var targets = SelectTarget(battle, targetSelector, source, sourceSkill , parentInfo );

            foreach (var target in targets)
            {
                
                var buffInfo = CreateBuffCastInfo(battle, source, target, buffCfg , parentInfo, sourceSkill);
                if (buffInfo == null) continue;
                buffInfo.ReportOwner = reportOwner;
                battle.ProcessBuff(  buffInfo, cmd);
                FsBuffCastInfo.Remove(buffInfo);
                
            }
        }


        public static void CastBuffByDmg(FsBattleLogic battle, FsCmd cmd, FsDamageInfo dmgInfo , FsBuffCasterConfig buffCaster , SkillBase affectSkill)
        {
            CastBuffByDmg(battle, cmd, dmgInfo, buffCaster, affectSkill, dmgInfo.ReportOwner);
        }

        public static void CastBuffByDmg(FsBattleLogic battle, FsCmd cmd, FsDamageInfo dmgInfo,
            FsBuffCasterConfig buffCaster, SkillBase affectSkill, FsUnitLogic reportOwner)
        {
            {
                var buffInfo = CreateBuffCastInfo(battle, dmgInfo.Source, dmgInfo.Target, buffCaster , dmgInfo , affectSkill);
                if (buffInfo == null) return;
                buffInfo.ReportOwner = reportOwner;
                battle.ProcessBuff( buffInfo, cmd , true);

                // buff caster 的销毁会托管给 damage info 
                // FsBuffCastInfo.Remove(buffInfo);
            }
        }

        /// <summary>
        /// 护甲/MP等效果触发Buff施放（通用版本）
        /// 与CastBuffByDmg不同，不绑定伤害命中逻辑（IsDamageBuff=false）
        /// </summary>
        public static void CastBuffByEffect(FsBattleLogic battle, FsCmd cmd, FsUnitLogic source, FsUnitLogic target, FsLinkableInfo parentInfo, FsBuffCasterConfig buffCaster, SkillBase affectSkill)
        {
            var buffInfo = CreateBuffCastInfo(battle, source, target, buffCaster, parentInfo, affectSkill);
            if (buffInfo == null) return;
            battle.ProcessBuff(buffInfo, cmd);
        }


        public static FsBuffCastInfo CreateBuffCastInfo( FsBattleLogic battle, FsUnitLogic source, FsUnitLogic target, FsBuffCasterConfig buffConfig , FsLinkableInfo parentInfo = null, SkillBase affectSkill = null)
        {
            return FsBuffCastInfo.CreateBuffCastInfo(battle, source, target, buffConfig, parentInfo, affectSkill);
        }

        /// <summary>
        /// 对 FsBuffCastInfo (Buff层级) 应用 FsBuffModifierConfig
        /// 参考 ModifyDamageInfo 的模式
        /// </summary>
        public static void ModifyBuffInfo(FsBattleLogic battle, FsBuffCastInfo buffInfo, SkillBase parentSkill, FsBuffModifierConfig modifierConfig)
        {
            if (modifierConfig.IsNull()) return;

            foreach (var modifier in modifierConfig.buffModifiers)
            {
                ModifyBuffInfo(battle, buffInfo, parentSkill, modifier);
            }
        }

        private static void ModifyBuffInfo(FsBattleLogic battle, FsBuffCastInfo buffInfo, SkillBase parentSkill, FsBuffModifier modifier)
        {
            if ( string.IsNullOrEmpty(buffInfo.FinalBuffKey) ) return;
            if ( modifier.IsNull() ) return;
            // 检查是否匹配buffKey
            if (!modifier.IsMatchKey(buffInfo.FinalBuffKey)) return;

            var paramX = GetUnitParam(modifier.paramType, battle, buffInfo.Source, buffInfo.Target, buffInfo, parentSkill);
            var counter = GetCounterValueForCalculation(parentSkill);
            var value = GetParamCalculation(modifier.calculateType, paramX, modifier.valueA, modifier.valueB, counter);

#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle, $"Buff修改 [{modifier.modifierType}] ParamX {paramX} ValueA {modifier.valueA} ValueB {modifier.valueB} {value}");
#endif
            switch (modifier.modifierType)
            {
                case FsBuffModifierType.AddCastPct:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle, $"Buff [额外施放概率] 修改前 {buffInfo.ExtraCastPct} 修改后 {buffInfo.ExtraCastPct + value}");
#endif
                    buffInfo.ExtraCastPct += value;
                    break;
                case FsBuffModifierType.AddLayerIncreaseOverall:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle, $"Buff [额外层数] 修改前 {buffInfo.ExtraLayerIncreaseOverall} 修改后 {buffInfo.ExtraLayerIncreaseOverall + value}");
#endif
                    buffInfo.ExtraLayerIncreaseOverall += value;
                    break;
                case FsBuffModifierType.AddLastTime:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle, $"Buff [额外持续时间] 修改前 {buffInfo.ExtraLastTime} 修改后 {buffInfo.ExtraLastTime + value}");
#endif
                    buffInfo.ExtraLastTime += value;
                    break;
                case FsBuffModifierType.AddTriggerCount:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle, $"Buff [额外触发次数] 修改前 {buffInfo.ExtraTriggerCount} 修改后 {buffInfo.ExtraTriggerCount + value}");
#endif
                    buffInfo.ExtraTriggerCount += value;
                    break;
                case FsBuffModifierType.AddEffectAccurate:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle, $"Buff [额外效果准确率] 修改前 {buffInfo.ExtraEffectAccurate} 修改后 {buffInfo.ExtraEffectAccurate + value}");
#endif
                    buffInfo.ExtraEffectAccurate += value;
                    break;
                case FsBuffModifierType.AddEffectDefPct:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle, $"Buff [额外效果防御] 修改前 {buffInfo.ExtraEffectDefPct} 修改后 {buffInfo.ExtraEffectDefPct + value}");
#endif
                    buffInfo.ExtraEffectDefPct += value;
                    break;
                case FsBuffModifierType.AddMaxLayerCount:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle, $"Buff [额外最大层数] 修改前 {buffInfo.ExtraMaxLayerCount} 修改后 {buffInfo.ExtraMaxLayerCount + value}");
#endif
                    buffInfo.ExtraMaxLayerCount += value;
                    break;
                case FsBuffModifierType.AddBuffCnt:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle, $"Buff [额外Buff计数] 修改前 {buffInfo.ExtraBuffCnt} 修改后 {buffInfo.ExtraBuffCnt + value}");
#endif
                    buffInfo.ExtraBuffCnt += value;
                    break;
            }
        }

        /// <summary>
        /// 对 FsBuffSingleCasterInfo (SingleBuff层级) 应用 FsSingleBuffModifierConfig
        /// 词条序号一并传入，供 SBM 唯一性判定（同一修改源对同一单 Buff 只生效一次）。
        /// </summary>
        public static void ModifySingleBuffInfo(FsBattleLogic battle, FsBuffSingleCasterInfo singleBuffInfo, SkillBase parentSkill, FsSingleBuffModifierConfig modifierConfig)
        {
            if (modifierConfig.IsNull()) return;
            for (int i = 0; i < modifierConfig.singleBuffModifiers.Length; i++)
            {
                ApplySingleBuffModifier(battle, singleBuffInfo.GetParentInfo(), singleBuffInfo, modifierConfig.singleBuffModifiers[i], parentSkill, i);
            }
        }

        #endregion

        #region  受击体积半径

        public static Vector3 GetUnitLocalOffset2World( Vector3 LocalOffset )
        {
            // 从 local 转成 world 坐标
            var  defaultRot = Quaternion.Euler(P10BattleSetting.PlayerEular);
            return  defaultRot * LocalOffset;
        }

        public static void ParseToHitOffset( string config, ref Vector3 hitOffset , ref float Radius )
        {

            if ( !string.IsNullOrEmpty(config) )
            {
                hitOffset = Vector3.zero;
                Radius = 0.25f;
                var parts = config.Split('#');
                if ( parts.Length == 3 )
                {
                    hitOffset = new Vector3(float.Parse(parts[0]),float.Parse(parts[1]));
                    Radius = float.Parse(parts[2]);
                }
                else
                {
                    FsDebug.LogError($"HitOffset Config Error : {config} , Length must be 3");
                }
            }
        }

        #endregion

        #region  选择器

        /// <summary>
        /// 将逻辑位置映射到统一网格的横轴：
        /// Player-Back=0, Player-Mid=1, Player-Front=2, Enemy-Front=3, Enemy-Mid=4, Enemy-Back=5
        /// </summary>
        private static int GetGridCol(UnitLogicPosition pos)
        {
            int row = (int)pos.PositionID.Row; // Front=1, Mid=2, Back=3
            if (pos.TeamID == BattleUnitTeam.Player)
                return 3 - row;      // Back→0, Mid→1, Front→2
            else
                return 2 + row;      // Front→3, Mid→4, Back→5
        }

        /// <summary>
        /// 走廊档位：0=己Mid 1=己Front 2=敌Front 3=敌Mid；Back 行返回 -1。
        /// 以 RealTimeUnitLogicPosition（对决组锚点，未入组=自身阵位）判定所在档：
        /// 单位此刻“占着哪边的阵位”由其锚点 TeamID 相对 self.TeamID 决定，
        /// 因此切入我方对决组的敌方单位会被判到己方档(0/1)，即“切到己方中排的敌方=己方前排威胁”。
        /// </summary>
        private static int GetCorridorBandIndex(FsUnitLogic self, FsUnitLogic unit)
        {
            var lp = unit.RealTimeUnitLogicPosition;
            var row = lp.PositionID.Row; // Front=1, Mid=2, Back=3
            if (row == BattlePositionRow.Front)
                return lp.TeamID == self.TeamID ? 1 : 2;
            if (row == BattlePositionRow.Mid)
                return lp.TeamID == self.TeamID ? 0 : 3;
            return -1; // Back/其他行不在走廊内
        }

        /// <summary>
        /// 在候选子集上按方向找第一非空档：ascending=true 从己Mid(0)→敌Mid(3)；否则反向(3→0)。
        /// 命中返回档号(0..3)，无命中返回 -1。候选可能因切入对方对决组而处于“对方侧”档位，
        /// 因此档位判定必须带 self 作极性参考。
        /// </summary>
        private static int PickRowBand(FsUnitLogic self, List<FsUnitLogic> cands, bool ascending)
        {
            if (cands == null || cands.Count == 0) return -1;
            if (ascending)
            {
                for (int b = 0; b <= 3; b++)
                    if (cands.Exists(t => GetCorridorBandIndex(self, t) == b))
                        return b;
            }
            else
            {
                for (int b = 3; b >= 0; b--)
                    if (cands.Exists(t => GetCorridorBandIndex(self, t) == b))
                        return b;
            }
            return -1;
        }

        /// <summary>
        /// Front/Back 走廊档扫描：候选按名义敌我侧分两组，各自沿规则表方向取“第一非空档”，再并集。
        /// Front：敌方候选扫 0→3（己Mid→己Front→敌Front→敌Mid，取离我最近的敌方）；己方候选扫 3→0（敌方朝向）。
        /// Back：为各自 Front 的反向（离我最远的敌方 / 离敌最远的己方）。
        /// 档位判定用 RealTimeUnitLogicPosition（入组=组锚点），故能覆盖近战切行/切入组的情形。
        /// </summary>
        private static void CollectRowBandTargets(
            List<FsUnitLogic> targets, List<FsUnitLogic> cands, FsUnitLogic self, bool isFront)
        {
            var selfSide = cands.FindAll(t => t.TeamID == self.TeamID);
            var enemySide = cands.FindAll(t => t.TeamID != self.TeamID);

            int selfBand  = isFront ? PickRowBand(self, selfSide,  ascending: false)
                                    : PickRowBand(self, selfSide,  ascending: true);
            int enemyBand = isFront ? PickRowBand(self, enemySide, ascending: true)
                                    : PickRowBand(self, enemySide, ascending: false);

            if (selfBand >= 0)
                targets.AddRange(selfSide.FindAll(t => GetCorridorBandIndex(self, t) == selfBand));
            if (enemyBand >= 0)
                targets.AddRange(enemySide.FindAll(t => GetCorridorBandIndex(self, t) == enemyBand));
        }

        /// <summary>
        /// 相邻：同一对抗组（RealTimeUnitLogicPosition 即所在组锚点，相同则同组）。
        /// </summary>
        private static bool IsAdjacent(FsUnitLogic unit, FsUnitLogic reference)
        {
            return unit.RealTimeUnitLogicPosition == reference.RealTimeUnitLogicPosition;
        }

        /// <summary>
        /// 邻居：同一对抗组，或锚点相邻的对抗组（同队：同排 index 差 1，或 Front↔Mid 同 index）。
        /// </summary>
        private static bool IsNeighbour(FsUnitLogic unit, FsUnitLogic reference)
        {
            var a = unit.RealTimeUnitLogicPosition;
            var b = reference.RealTimeUnitLogicPosition;
            if (a == b) return true;                    // 同组
            if (a.TeamID != b.TeamID) return false;     // 相邻组仅限同队
            int rowDiff = Mathf.Abs((int)a.PositionID.Row - (int)b.PositionID.Row);
            int idxDiff = Mathf.Abs(a.PositionID.Index - b.PositionID.Index);
            return (rowDiff == 0 && idxDiff == 1) || (rowDiff == 1 && idxDiff == 0);
        }

        /// <summary>
        /// 检查目标是否匹配选择器的敌我类型
        /// </summary>
        private static bool IsTargetTeamMatch(FsTargetSelecorTeamType targetType, FsUnitLogic self, FsUnitLogic target)
        {
            switch (targetType)
            {
                case FsTargetSelecorTeamType.Enermy:
                    return target.TeamID != self.TeamID;
                case FsTargetSelecorTeamType.Friend:
                    return target.TeamID == self.TeamID;
                default:
                    return true; // All / Self / ParentInfo* 等不过滤
            }
        }

        /// <summary>
        /// Range 角度筛选：self 朝向 vs self→目标方向夹角 ≤ RangeChaseTarget_MaxAngle。
        /// 过滤后仅含自己(距离0放行)时视为无有效目标，回退到筛选前列表。
        /// </summary>
        private static List<FsUnitLogic> FilterByRangeAngle(
            FsBattleLogic battle, FsUnitLogic self, List<FsUnitLogic> candidates)
        {
            var posMgr = battle.PositionManager;
            var setting = battle.P10DataService?.GetBattleSetting();
            float maxAngle = setting != null ? setting.RangeChaseTarget_MaxAngle : 60f;

            Vector3 fwdWorld = Quaternion.Euler(self.Euler) * Vector3.forward;
            var selfForwardXY = new Vector2(fwdWorld.x, fwdWorld.z);
            if (selfForwardXY.magnitude < 0.0001f) selfForwardXY = new Vector2(1f, 0f);
            else selfForwardXY.Normalize();

            var selfPos = posMgr != null && posMgr.IsEnabled ? posMgr.GetEffectivePosition(self) : self.Position;

            var inAngle = candidates.FindAll(t =>
            {
                var tPos = posMgr != null && posMgr.IsEnabled ? posMgr.GetEffectivePosition(t) : t.Position;
                var dx = tPos.x - selfPos.x;
                var dz = tPos.z - selfPos.z;
                if (Mathf.Abs(dx) < 0.0001f && Mathf.Abs(dz) < 0.0001f) return true;
                var dirXZ = new Vector2(dx, dz).normalized;
                float cosTheta = selfForwardXY.x * dirXZ.x + selfForwardXY.y * dirXZ.y;
                cosTheta = Mathf.Clamp(cosTheta, -1f, 1f);
                return Mathf.Acos(cosTheta) * Mathf.Rad2Deg <= maxAngle;
            });

            bool hasNonSelf = inAngle.Exists(t => !ReferenceEquals(t, self));
            return hasNonSelf ? inAngle : candidates;
        }

        public static List<FsUnitLogic> SelectTarget( FsBattleLogic battle , FsTargetSelector selector , FsUnitLogic self , SkillBase skillSource = null , FsLinkableInfo parentInfo = null )
        {
            var targetFilter1 = new List<FsUnitLogic>();
            var targets = new List<FsUnitLogic>();

            FsBattleLogUnity.Log(battle, $"[SelTgt] START skill={skillSource?.Key} self={self?.DisplayName} self.TeamID={self?.TeamID} mainType={selector.mainType} team={selector.targetType} filter={selector.filterType} count={selector.SelectCount}", BattleLogType.TargetSelect);


            // 按 mainType 分发：Self / SkillSource 短路返回，ParentInfo* 填充后继续 pipeline
            switch (selector.mainType)
            {
                case FsTargetSelectorMainType.Self:
                    if (self != null)
                        targets.Add(self);
                    return targets;
                case FsTargetSelectorMainType.SkillSource:
                    if (skillSource != null && skillSource.Owner != null)
                        targets.Add(skillSource.Owner);
                    return targets;
                case FsTargetSelectorMainType.ParentInfoSource:
                    if (parentInfo != null && parentInfo.GetSource() != null)
                        targetFilter1.Add(parentInfo.GetSource());
                    break;
                case FsTargetSelectorMainType.ParentInfoTarget:
                    if (parentInfo != null && parentInfo.GetTarget() != null)
                        targetFilter1.Add(parentInfo.GetTarget());
                    break;
                case FsTargetSelectorMainType.Default:
                    {
                        var allLive = new List<FsUnitLogic>();
                        battle.EntityService.CollectUnits(allLive, (battle, x) => x.IsLive() && x.IsTargetable);
                        FsBattleLogUnity.Log(battle, $"[SelTgt] allLive={allLive.Count}: [{string.Join(",", allLive.ConvertAll(x => x.DisplayName + "(Team=" + x.TeamID + ")"))}]", BattleLogType.TargetSelect);

                        switch (selector.targetType)
                        {
                            case FsTargetSelecorTeamType.All:
                                battle.EntityService.CollectUnits(targetFilter1, (battle, x) => x.IsLive() && x.IsTargetable);
                                break;
                            case FsTargetSelecorTeamType.Enermy:
                                battle.EntityService.CollectUnits(targetFilter1, (battle, x) => x.TeamID != self.TeamID && x.IsLive() && x.IsTargetable);
                                break;
                            case FsTargetSelecorTeamType.Friend:
                                battle.EntityService.CollectUnits(targetFilter1, (battle, x) => x.TeamID == self.TeamID && x.IsLive() && x.IsTargetable);
                                break;
                        }
                        FsBattleLogUnity.Log(battle, $"[SelTgt] After team={selector.targetType} filter, filter1={targetFilter1.Count}: [{string.Join(",", targetFilter1.ConvertAll(x => x.DisplayName + "(Team=" + x.TeamID + ")"))}]", BattleLogType.TargetSelect);
                    }
                    break;
                default:
                    break; // Default → 正常走 targetType 敌我筛选
            }
            
            // // 初步筛选敌我（仅当 mainType 为 Default 时 targetType 有效）
            // if (selector.mainType == FsTargetSelectorMainType.Default)
            // {
            //     switch (selector.targetType)
            //     {
            //         case FsTargetSelecorTeamType.All:
            //             battle.EntityService.CollectUnits(targetFilter1, (battle, x) => x.IsLive() && x.IsTargetable);
            //             break;
            //         case FsTargetSelecorTeamType.Enermy:
            //             battle.EntityService.CollectUnits(targetFilter1, (battle, x) => x.TeamID != self.TeamID && x.IsLive() && x.IsTargetable);
            //             break;
            //         case FsTargetSelecorTeamType.Friend:
            //             battle.EntityService.CollectUnits(targetFilter1, (battle, x) => x.TeamID == self.TeamID && x.IsLive() && x.IsTargetable);
            //             break;
            //     }
            // }

            // 嘲讽优先级筛选：候选中有嘲讽单位则只保留嘲讽单位
            // 近战同组 / 远程限角约束不再自动生效，改由 filterType=ConfrontationGroup / RangeInAngle 显式配置
            // ⚠ 必须同时限定「目标是敌方」：嘲讽的语义是“敌人优先攻击该单位”（BUF_bear_taunt）。
            //   若 Friend / All 候选也套用，己方嘲讽单位会把治疗、友方增益、音符弹跳这类友方/全体索敌
            //   整体压成自己一人（曾导致铃音大招 SKI_idol_fin 只治疗钢熊一人，其余队友 0 治疗）。
            if (skillSource.IsOffensiveSkill && selector.targetType == FsTargetSelecorTeamType.Enermy)
            {
                var tauntTargets = targetFilter1.FindAll(x => x.HasTaunt() && x.TeamID != self.TeamID);
                if (tauntTargets.Count > 0)
                {
                    targetFilter1 = tauntTargets;
                    FsBattleLogUnity.Log(battle, $"[SelTgt] Taunt: {tauntTargets.Count} units, filter1={targetFilter1.Count}", BattleLogType.TargetSelect);
                }
            }

            var allUnits = new List<FsUnitLogic>();
            battle.EntityService.CollectUnits(allUnits , (battle,x) => x.IsLive() && x.IsTargetable);

            // 第二步筛选（从 targetFilter1 中筛选）
            switch( selector.filterType )
            {
                case FsTargetSelectorFilterType.All:
                    targets.AddRange(targetFilter1);
                    break;

                case FsTargetSelectorFilterType.Front:
                {
                    // 走廊档扫描（以对决组锚点/自身阵位判档，覆盖近战切行）：
                    // 敌方候选沿档 0→3（己Mid→己Front→敌Front→敌Mid）取第一非空档；己方候选反向 3→0
                    CollectRowBandTargets(targets, targetFilter1, self, isFront: true);
                    break;
                }

                case FsTargetSelectorFilterType.Back:
                {
                    // Back = Front 的反向扫描（取离我最远的敌方档 / 离敌最远的己方档）
                    CollectRowBandTargets(targets, targetFilter1, self, isFront: false);
                    break;
                }
                case FsTargetSelectorFilterType.Adjacent:
                {
                    foreach (var unit in targetFilter1)
                    {
                        var adjacentUnits = allUnits.FindAll(x => IsAdjacent(x, unit));
                        foreach (var target in adjacentUnits)
                        {
                            if (!targets.Contains(target) && IsTargetTeamMatch(selector.targetType, self, target))
                                targets.Add(target);
                        }
                    }
                    break;
                }

                case FsTargetSelectorFilterType.Neighbour:
                {
                    foreach (var unit in targetFilter1)
                    {
                        var neighbourUnits = allUnits.FindAll(x => IsNeighbour(unit, x));
                        foreach (var target in neighbourUnits)
                        {
                            if (!targets.Contains(target) && IsTargetTeamMatch(selector.targetType, self, target))
                                targets.Add(target);
                        }
                    }
                    break;
                }

                case FsTargetSelectorFilterType.AdjacentNotSelf:
                {
                    foreach (var unit in targetFilter1)
                    {
                        var others = allUnits.FindAll(x => x != unit);
                        foreach (var target in others)
                        {
                            if (IsAdjacent(target, unit) && !targets.Contains(target)
                                && IsTargetTeamMatch(selector.targetType, self, target))
                                targets.Add(target);
                        }
                    }
                    break;
                }

                case FsTargetSelectorFilterType.NeighbourNotSelf:
                {
                    foreach (var unit in targetFilter1)
                    {
                        var others = allUnits.FindAll(x => x != unit);
                        foreach (var target in others)
                        {
                            if (IsNeighbour(target, unit) && !targets.Contains(target)
                                && IsTargetTeamMatch(selector.targetType, self, target))
                                targets.Add(target);
                        }
                    }
                    break;
                }

                case FsTargetSelectorFilterType.ConfrontationGroup:
                {
                    var posMgr = battle.PositionManager;
                    var myGroup = posMgr != null && posMgr.IsEnabled ? posMgr.GetGroup(self) : null;
                    if (myGroup != null)
                        targets.AddRange(targetFilter1.FindAll(x => posMgr.GetGroup(x) == myGroup));
                    else
                    {
                        // 无对决组数据（单体测试/未编组）时：回退为“离自己逻辑距离最近的 1 个敌方”，
                        // 不再回退为全场敌人（避免“对决组过滤”退化成 AOE）。
                        targets.AddRange(targetFilter1);
                        if (targets.Count > 1)
                        {
                            ApplyTargetSort(battle, self, targets, FsTargetSelectorSortType.MinLogicDistance);
                            targets.RemoveRange(1, targets.Count - 1);
                        }
                    }
                    break;
                }

                case FsTargetSelectorFilterType.RangeInAngle:
                {
                    targets.AddRange(FilterByRangeAngle(battle, self, targetFilter1));
                    break;
                }

            }


            FsBattleLogUnity.Log(battle, $"[SelTgt] After filterType={selector.filterType}, pre-shuffle targets={targets.Count}: [{string.Join(",", targets.ConvertAll(x => x.DisplayName + "(" + x.TeamID + "," + x.PositionID.Row + ")"))}]", BattleLogType.TargetSelect);
            targets.RemoveAll(t => t == null || !t.IsTargetable);
            RandomSuffle(battle, targets);
            // 最后选择
            int selectCount = selector.SelectCount;
            // 排序
            if ( selectCount > 0 && targets.Count > 1 )
                ApplyTargetSort(battle, self, targets, selector.sortType);


            if ( selectCount <= 0 )
                selectCount = 999;

            if ( selector.sortType == FsTargetSelectorSortType.Eject )
            {
                List<FsUnitLogic> result = new List<FsUnitLogic>();
                int count = selectCount;


                if ( targets.Count <= 0 ) return result;
                if ( targets.Count == 1 )
                {
                    for (int i = 0; i < count; i++)
                        result.Add(targets[0]);
                    return result;
                }


                for (int i = 0; i < count; i++)
                {
                    FsUnitLogic target;

                    if (i == 0)
                    {
                        target = targets[0];
                    }
                    else
                    {

                        int randomIndex = battle.RandomGen.Next(0, targets.Count);
                        target = targets[randomIndex];
                    }

                    targets.Remove(target);
                    result.Add(target);

                    if (i > 0)
                    {
                        targets.Add(result[i - 1]);
                    }
                }

                return result;
            }
            else
            {
                targets = targets.GetRange(0, Mathf.Min(selectCount, targets.Count));
            }

            FsBattleLogUnity.Log(battle, $"[SelTgt] FINAL selectCount={selectCount} result={targets.Count}: [{string.Join(",", targets.ConvertAll(x => x.DisplayName + "(" + x.TeamID + "," + x.PositionID.Row + ")"))}]", BattleLogType.TargetSelect);
            return targets;
        }

        public static List<FsUnitLogic> RandomSuffle(FsBattleLogic battle, List<FsUnitLogic> targets)
        {
            for (int i = 0; i < targets.Count; i++)
            {
                int randomIndex = battle.RandomGen.Next(i, targets.Count);
                FsUnitLogic temp = targets[i];
                targets[i] = targets[randomIndex];
                targets[randomIndex] = temp;
            }
            return targets;
        }

        /// <summary>
        /// 统一排序方法：按 sortType 对 targets 进行排序。
        /// SelectTarget 和 ChaseTarget 系列共用。
        /// </summary>
        private static void ApplyTargetSort(FsBattleLogic battle, FsUnitLogic self,
            List<FsUnitLogic> targets, FsTargetSelectorSortType sortType)
        {
            switch (sortType)
            {
                case FsTargetSelectorSortType.Random:
                    RandomSuffle(battle, targets);
                    break;
                case FsTargetSelectorSortType.Eject:
                case FsTargetSelectorSortType.LowestHp:
                    targets.Sort((a, b) => a.HpPercent.CompareTo(b.HpPercent));
                    break;
                case FsTargetSelectorSortType.HighestHp:
                    targets.Sort((a, b) => b.HpPercent.CompareTo(a.HpPercent));
                    break;
                case FsTargetSelectorSortType.HighestAtk:
                    targets.Sort((a, b) => b.Property.Get(FsUnitPropertyType.Attack).CompareTo(a.Property.Get(FsUnitPropertyType.Attack)));
                    break;
                case FsTargetSelectorSortType.LowestAtk:
                    targets.Sort((a, b) => a.Property.Get(FsUnitPropertyType.Attack).CompareTo(b.Property.Get(FsUnitPropertyType.Attack)));
                    break;
                case FsTargetSelectorSortType.HighestMagicAtk:
                    targets.Sort((a, b) => b.Property.Get(FsUnitPropertyType.MagicAttack).CompareTo(a.Property.Get(FsUnitPropertyType.MagicAttack)));
                    break;
                case FsTargetSelectorSortType.LowestMagicAtk:
                    targets.Sort((a, b) => a.Property.Get(FsUnitPropertyType.MagicAttack).CompareTo(b.Property.Get(FsUnitPropertyType.MagicAttack)));
                    break;
                case FsTargetSelectorSortType.MinLogicDistance:
                    targets.Sort((a, b) =>
                    {
                        var selfPos = self.RealTimeUnitLogicPosition;
                        var aPos = a.RealTimeUnitLogicPosition;
                        var bPos = b.RealTimeUnitLogicPosition;
                        int distA = Mathf.Abs(selfPos.PositionID.Index - aPos.PositionID.Index) * 3000
                                  + Mathf.Abs(GetGridCol(selfPos) - GetGridCol(aPos)) * 1500;
                        int distB = Mathf.Abs(selfPos.PositionID.Index - bPos.PositionID.Index) * 3000
                                  + Mathf.Abs(GetGridCol(selfPos) - GetGridCol(bPos)) * 1500;
                        return distA.CompareTo(distB);
                    });
                    break;
                case FsTargetSelectorSortType.HighestBleedCount:
                    var BleedingBuffKey = FsBuffSingleCasterInfo.BleedingBuffKey;
                    targets.Sort((a, b) => b.GetBuffCount(battle, BleedingBuffKey, self).CompareTo(a.GetBuffCount(battle, BleedingBuffKey, self)));
                    break;
                case FsTargetSelectorSortType.HighestLightingCount:
                    var LightingBuffKey = FsBuffSingleCasterInfo.LightingBuffKey;
                    targets.Sort((a, b) => b.GetBuffCount(battle, LightingBuffKey, self).CompareTo(a.GetBuffCount(battle, LightingBuffKey, self)));
                    break;
            }
        }

        /// <summary>
        /// 近战单位的追击目标选择（独立索敌策略）。
        /// - 仅当单位当前对决组内无敌时才重新找组（原地继续攻击组内敌人）
        /// - 重新找组：最前排（Front 优先，否则 Mid）有嘲讽单位 → 优先攻击嘲讽者；
        ///   否则加入离自己最近的前排未满组；前排组全满 → Block 原地等待
        /// - Back/Append 排不建组、不参与搜索
        /// </summary>
        public static ChaseInfo SelectChaseTargetForMelee(
            FsBattleLogic battle, FsTargetSelector selector, FsUnitLogic self)
        {
            // Guard: 仅限制 targetType == Enemy
            if (selector.targetType != FsTargetSelecorTeamType.Enermy)
                return ChaseInfo.Pass_;

            var posMgr = battle.PositionManager;
            if (posMgr == null || !posMgr.IsEnabled || !posMgr.IsMelee(self))
                return ChaseInfo.Pass_;

            var myGroup = posMgr.GetGroup(self);
            if (myGroup == null) return ChaseInfo.Pass_;   // Back/Append 或非近战，不参与

            // 仅当前组内无敌时才重新找组
            var groupEnemies = new List<FsUnitLogic>();
            foreach (var u in myGroup.BaseSide)
                if (u.TeamID != self.TeamID && u.IsLive()) groupEnemies.Add(u);
            foreach (var u in myGroup.DerivedSide)
                if (u.TeamID != self.TeamID && u.IsLive()) groupEnemies.Add(u);

            if (groupEnemies.Count > 0)
            {
                // 原地继续攻击当前组内敌人
                groupEnemies.Sort((a, b) => posMgr.GetPositionDistance(self, a)
                    .CompareTo(posMgr.GetPositionDistance(self, b)));
                return ChaseInfo.Success_(groupEnemies[0]);
            }

            // 当前组内无敌 → 重新找最前排组
            var target = posMgr.TryJoinFrontmostGroup(self);
            return target != null ? ChaseInfo.Success_(target) : ChaseInfo.Block_;
        }

        /// <summary>
        /// 远程单位的追击目标选择。
        /// 与 Melee 版本区别：
        /// 1. 不进行对抗组 / 同排优先过滤
        /// 2. 按 XY 平面夹角过滤：自身朝向 vs 自身→目标方向
        /// 3. 角度过大的目标被排除；过滤后无目标时放宽到全局随机
        /// 4. 不拉对决组 (由调用方 RangeChaseTargetSelectAI 保证)
        ///
        /// Guard 与 Melee 版保持一致：仅 Enemy / 单目标 / Front+Back+All+None 筛选。
        /// </summary>
        public static ChaseInfo SelectChaseTargetForRange(
            FsBattleLogic battle, FsTargetSelector selector, FsUnitLogic self)
        {
            // Guard: 仅限制 targetType == Enemy
            if (selector.targetType != FsTargetSelecorTeamType.Enermy)
                return null;

            // Step1: 收集所有存活敌人
            var enemies = new List<FsUnitLogic>();
            battle.EntityService.CollectUnits(enemies,
                (b, x) => x.TeamID != self.TeamID && x.IsLive());
            if (enemies.Count == 0) return null;

            // Step2: 嘲讽覆盖
            var tauntTargets = enemies.FindAll(x => x.HasTaunt());
            if (tauntTargets.Count > 0) enemies = tauntTargets;

            // Step3: XY 平面角度过滤 — 仅按 self 朝向 vs self→target 方向
            var posMgr = battle.PositionManager;
            var setting = battle.P10DataService?.GetBattleSetting();
            float maxAngle = setting != null ? setting.RangeChaseTarget_MaxAngle : 60f;

            var selfPos = (posMgr != null && posMgr.IsEnabled)
                ? posMgr.GetEffectivePosition(self)
                : self.Position;

            // 自身朝向的 XY 投影
            Vector3 fwdWorld = Quaternion.Euler(self.Euler) * Vector3.forward;
            var selfForwardXY = new Vector2(fwdWorld.x, fwdWorld.y);
            float fwdLen = selfForwardXY.magnitude;
            // forward 完全垂直（不可能，但防御）时使用 +X 兜底
            if (fwdLen < 0.0001f) selfForwardXY = new Vector2(1f, 0f);
            else selfForwardXY /= fwdLen;

            var inRange = new List<FsUnitLogic>(enemies.Count);
            for (int i = 0; i < enemies.Count; i++)
            {
                var t = enemies[i];
                var tPos = (posMgr != null && posMgr.IsEnabled)
                    ? posMgr.GetEffectivePosition(t)
                    : t.Position;
                var dx = tPos.x - selfPos.x;
                var dy = tPos.y - selfPos.y;
                if (Mathf.Abs(dx) < 0.0001f && Mathf.Abs(dy) < 0.0001f)
                {
                    // 距离过近：角度概念失效，按"完全可见"放行
                    inRange.Add(t);
                    continue;
                }
                var dirXY = new Vector2(dx, dy);
                float dirLen = dirXY.magnitude;
                if (dirLen < 0.0001f) { inRange.Add(t); continue; }
                dirXY /= dirLen;

                float cosTheta = selfForwardXY.x * dirXY.x + selfForwardXY.y * dirXY.y;
                if (cosTheta > 1f) cosTheta = 1f;
                else if (cosTheta < -1f) cosTheta = -1f;
                float angleDeg = Mathf.Acos(cosTheta) * Mathf.Rad2Deg;
                P10Log($"[P10Ext.SelectChaseTargetForRange] {self.DisplayName} (Range) " +
                    $"angleDeg={angleDeg}° {t.DisplayName} ");
                if (angleDeg <= maxAngle)
                    inRange.Add(t);
            }

            // Step4: 统一排序选择 — 过滤后有 → 按 sortType 排序；无 → 放宽到全局排序
            var pool = inRange.Count > 0 ? inRange : enemies;
            ApplyTargetSort(battle, self, pool, selector.sortType);
            FsUnitLogic best = pool.Count > 0 ? pool[0] : null;

            P10Log($"[P10Ext.SelectChaseTargetForRange] {self.DisplayName} (Range) " +
                $"maxAngle={maxAngle}° inRange={inRange.Count}/{enemies.Count} " +
                $"fallback={(inRange.Count == 0 ? "yes" : "no")} sortType={selector.sortType} → {best?.DisplayName}");

            return best != null ? ChaseInfo.NoChase(best) : null;
        }



        // public static List<FsUnitLogic> SelectTarget( FsBattleLogic battle , FsTargetSelector selector , FsUnitLogic self , FsUnitLogic source , FsLinkableInfo parentInfo = null )
        // {
        //     var friend = new List<FsUnitLogic>();
        //     var enermy = new List<FsUnitLogic>();
        //     var targets = new List<FsUnitLogic>();

        //     if ( selector.targetType == FsTargetSelectorTargetType.Self )
        //     {
        //         if ( self != null )
        //             targets.Add(self);
        //         return targets;
        //     } else if ( selector.targetType == FsTargetSelectorTargetType.ParentInfoTarget) {
        //         if ( parentInfo != null && parentInfo.GetTarget() != null )
        //             targets.Add(parentInfo.GetTarget() );
        //         return targets;
        //     } else if ( selector.targetType == FsTargetSelectorTargetType.ParentInfoSource) {
        //         if ( parentInfo != null && parentInfo.GetSource() != null )
        //             targets.Add(parentInfo.GetSource() );
        //         return targets;
        //     } else if ( selector.targetType == FsTargetSelectorTargetType.Source) {
        //         if ( source != null )
        //             targets.Add(source);
        //         return targets;
        //     }

        //     // 初步筛选敌我
        //     switch( selector.targetType )
        //     {
        //         case FsTargetSelectorTargetType.Self:
        //             friend.Add(self);
        //             break;
        //         case FsTargetSelectorTargetType.All:
        //             battle.EntityService.CollectUnits(enermy, (battle, x) =>x.TeamID != self.TeamID && x.IsLive() );
        //             battle.EntityService.CollectUnits(friend, (battle, x) =>x.TeamID == self.TeamID && x.IsLive());
        //             break;
        //         case FsTargetSelectorTargetType.Enermy:
        //             battle.EntityService.CollectUnits(enermy, (battle, x) =>x.TeamID != self.TeamID && x.IsLive());
        //             break;
        //         case FsTargetSelectorTargetType.Friend:
        //             battle.EntityService.CollectUnits(friend, (battle, x) =>x.TeamID == self.TeamID && x.IsLive());
        //             break;
        //     }


        //     // 第二步筛选
        //     switch( selector.filterType )
        //     {
        //         case FsTargetSelectorFilterType.All:
        //             targets.AddRange(enermy);
        //             targets.AddRange(friend);
        //             break;
        //         case FsTargetSelectorFilterType.Front:
        //             // 分敌我挑选前排
        //             if ( enermy.Find(x => x.PositionID.Row == BattlePositionRow.Front) != null )
        //             {
        //                 targets.AddRange(enermy.FindAll(x => x.PositionID.Row == BattlePositionRow.Front));
        //             }else {
        //                 targets.AddRange(enermy.FindAll(x => x.PositionID.Row == BattlePositionRow.Mid));
        //             }

        //             if ( friend.Find(x => x.PositionID.Row == BattlePositionRow.Front) != null )
        //             {
        //                 targets.AddRange(friend.FindAll(x => x.PositionID.Row == BattlePositionRow.Front));
        //             }else {
        //                 targets.AddRange(friend.FindAll(x => x.PositionID.Row == BattlePositionRow.Mid));
        //             }

        //             break;
        //         case FsTargetSelectorFilterType.Back:
        //             // 分敌我挑选后排
        //             if ( enermy.Find(x => x.PositionID.Row == BattlePositionRow.Mid) != null )
        //             {
        //                 targets.AddRange(enermy.FindAll(x => x.PositionID.Row == BattlePositionRow.Mid));
        //             }else {
        //                 targets.AddRange(enermy.FindAll(x => x.PositionID.Row == BattlePositionRow.Front));
        //             }

        //             if ( friend.Find(x => x.PositionID.Row == BattlePositionRow.Mid) != null )
        //             {
        //                 targets.AddRange(friend.FindAll(x => x.PositionID.Row == BattlePositionRow.Mid));
        //             }else {
        //                 targets.AddRange(friend.FindAll(x => x.PositionID.Row == BattlePositionRow.Front));
        //             }
        //             break;
        //     }

        //     enermy.Clear();
        //     enermy = null;
        //     friend.Clear();
        //     friend = null;

        //     // 排序
        //     switch( selector.sortType )
        //     {
        //         case FsTargetSelectorSortType.Random:
        //             targets.Sort((a, b) => battle.RandomGen.Next(-1,2));
        //             break;
        //         case FsTargetSelectorSortType.Eject:
        //         case FsTargetSelectorSortType.LowestHp:
        //             targets.Sort((a, b) => a.HpPercent.CompareTo(b.HpPercent));
        //             break;
        //         case FsTargetSelectorSortType.HighestHp:
        //             targets.Sort((a, b) => b.HpPercent.CompareTo(a.HpPercent));
        //             break;
        //         case FsTargetSelectorSortType.HighestAtk:
        //             targets.Sort((a, b) => b.Property.Get(FsUnitPropertyType.Attack).CompareTo(a.Property.Get(FsUnitPropertyType.Attack)));
        //             break;
        //         case FsTargetSelectorSortType.HighestBleedCount:
        //             targets.Sort((a, b) => b.GetBuffCount(battle,"bleeding",self).CompareTo(a.GetBuffCount(battle,"bleeding",self)));
        //             break;
        //     }

        //     // 最后选择
        //     int selectCount = selector.SelectCount;
        //     if ( selectCount <= 0 )
        //         selectCount = 999;

        //     if ( selector.sortType == FsTargetSelectorSortType.Eject )
        //     {
        //         List<FsUnitLogic> result = new List<FsUnitLogic>();
        //         int count = selectCount;

                
        //         if ( targets.Count <= 0 ) return result;
        //         if ( targets.Count == 1 )
        //         {
        //             for (int i = 0; i < count; i++)
        //                 result.Add(targets[0]);
        //             P10Log($"Eject {count} targets {string.Join(",",result.Select(x => x.DisplayName))} ");

        //             return result;
        //         }


        //         for (int i = 0; i < count; i++)
        //         {
        //             FsUnitLogic target;

        //             if (i == 0)
        //             {
        //                 target = targets[0];
        //             }
        //             else
        //             {

        //                 int randomIndex = battle.RandomGen.Next(0, targets.Count);
        //                 target = targets[randomIndex];
        //             }

        //             targets.Remove(target);
        //             result.Add(target);

        //             if (i > 0)
        //             {
        //                 targets.Add(result[i - 1]);
        //             }
        //         }

        //         P10Log($"Eject {count} targets {string.Join(",",result.Select(x => x.DisplayName))} ");

        //         return result;
        //     }
        //     else
        //     {
        //         targets = targets.GetRange(0, Mathf.Min(selectCount, targets.Count));
        //     }

        //     return targets;
        // }

        #endregion

        public static string TranslatePropertyModify( FsUnitPropertyModify modify )
        {
            // 属性名 + 百分比口径对齐 ParseDescPMO（BattleText.GetPropertyNameByType / Mathf.RoundToInt(Value*0.1f)）
            var name = Cfg.Ins.Battle.BattleText.GetPropertyNameByType(modify.Property);
            var desc = TranslatePropertyModifyValue(modify);
            return $"{name} {desc}";
        }

        /// <summary>格式化属性飘字数值部分，保留原有颜色、正负号与百分比口径。</summary>
        public static string TranslatePropertyModifyValue(FsUnitPropertyModify modify)
        {
            // 仅 Add / Pct 产生数值文本；Cover/CounterAdd/CounterPct 维持原样（desc 为空）
            if (modify.OpType != NumericOperation.Add && modify.OpType != NumericOperation.Pct) return string.Empty;

            // Pct 恒为百分比；Add 时取决于属性本身是否为百分比属性（攻速/暴击/闪避等千分制）
            bool asPercent = IsPropertyValueDisplayedAsPercent(modify.Property, modify.OpType);
            if (asPercent)
            {
                int percent = Mathf.RoundToInt(modify.Value * 0.1f);
                return modify.Value > 0
                    ? $"<color=#FF8A00>+{percent}%</color>"
                    : $"<color=#A14BD9>{percent}%</color>";
            }

            return modify.Value > 0
                ? $"<color=#FF8A00>+{modify.Value}</color>"
                : $"<color=#A14BD9>{modify.Value}</color>";
        }

        public static string TranslateProperty( FsUnitPropertyType propertyType )
        {
            return Cfg.Ins.HeroPropertyData.GetName(GetHeroProIdFromPropertyType(propertyType));

        }

        public static int GetHeroProIdFromPropertyType( FsUnitPropertyType proType )
        {
            switch( proType )
            {
                case FsUnitPropertyType.Attack:
                    return 1;
                case FsUnitPropertyType.Defend:
                    return 2;
                case FsUnitPropertyType.MagicDefend:
                    return 3;
                case FsUnitPropertyType.HpMax:
                    return 4;
                case FsUnitPropertyType.MpMax:
                    return 19;
                case FsUnitPropertyType.AttackSpdPct:
                    return 6;
                case FsUnitPropertyType.PhysicsDmgPct:
                    return 7;
                case FsUnitPropertyType.PhysicsDefPct:
                    return 8;
                case FsUnitPropertyType.MagicDmgPct:
                    return 9;
                case FsUnitPropertyType.MagicDefPct:
                    return 10;
                case FsUnitPropertyType.AllDmgPct:
                    return 11;
                case FsUnitPropertyType.AllDefPct:
                    return 12;
                case FsUnitPropertyType.CriticalPct:
                    return 13;
                case FsUnitPropertyType.CriticalPctDef:
                    return 14;
                case FsUnitPropertyType.CriticalBonusPct:
                    return 15;
                case FsUnitPropertyType.AccuratePct:
                    return 16;
                case FsUnitPropertyType.DodgePct:
                    return 17;
                case FsUnitPropertyType.MagicAttack:
                    return 20;
                case FsUnitPropertyType.AttackInterval:
                    return 21;
                case FsUnitPropertyType.CauseHealPct:
                    return 22;
                case FsUnitPropertyType.GetHealPct:
                    return 23;
                case FsUnitPropertyType.EffectAccuratePct:
                    return 24;
                case FsUnitPropertyType.EffectDefPct:
                    return 25;
                case FsUnitPropertyType.Level:
                    return 26;
                case FsUnitPropertyType.MpRecoverRate:
                    return 27;
                case FsUnitPropertyType.Star:
                    return 28;
                case FsUnitPropertyType.TeamLucky:
                    return 77;
                case FsUnitPropertyType.TeamExperience:
                    return 80;
                case FsUnitPropertyType.TeamLevel:
                    return 81;

                default:
                    return 99;

            }
        }

        /// <summary>
        /// property ID 是 来自P10BattleBuff.xlsx 表中编号
        /// FsUnitPropertyType 是战斗角色属性类型
        /// </summary>
        /// <param name="propertyId"></param>
        /// <returns></returns>
        public static FsUnitPropertyType GetAttrPropertyTypeFromExcelId(int propertyId)
        {
            switch (propertyId)
            {
                case 1:
                    return FsUnitPropertyType.Attack;
                case 2:
                    return FsUnitPropertyType.Defend;
                case 3:
                    return FsUnitPropertyType.MagicDefend;
                case 4:
                    return FsUnitPropertyType.HpMax;
                case 6:
                    return FsUnitPropertyType.AttackSpdPct;
                case 7:
                    return FsUnitPropertyType.PhysicsDmgPct;
                case 8:
                    return FsUnitPropertyType.PhysicsDefPct;
                case 9:
                    return FsUnitPropertyType.MagicDmgPct;
                case 10:
                    return FsUnitPropertyType.MagicDefPct;
                case 11:
                    return FsUnitPropertyType.AllDmgPct;
                case 12:
                    return FsUnitPropertyType.AllDefPct;
                case 13:
                    return FsUnitPropertyType.CriticalPct;
                case 14:
                    return FsUnitPropertyType.CriticalPctDef;
                case 15:
                    return FsUnitPropertyType.CriticalBonusPct;
                case 16:
                    return FsUnitPropertyType.AccuratePct;
                case 17:
                    return FsUnitPropertyType.DodgePct;
                case 19:
                    return FsUnitPropertyType.MpMax;
                case 20:
                    return FsUnitPropertyType.MagicAttack;
                case 21:
                    return FsUnitPropertyType.AttackInterval;
                case 22:
                    return FsUnitPropertyType.CauseHealPct;
                case 23:
                    return FsUnitPropertyType.GetHealPct;
                case 24:
                    return FsUnitPropertyType.EffectAccuratePct;
                case 25:
                    return FsUnitPropertyType.EffectDefPct;
                case 26:
                    return FsUnitPropertyType.Level;
                case 27:
                    return FsUnitPropertyType.MpRecoverRate;
                case 28:
                    return FsUnitPropertyType.Star;
                case 77:
                    return FsUnitPropertyType.TeamLucky;
                case 80:
                    return FsUnitPropertyType.TeamExperience;
                case 81:
                    return FsUnitPropertyType.TeamLevel;
                case 82:
                    return FsUnitPropertyType.ExpGainPct;
                case 83:
                    return FsUnitPropertyType.TeamRefreshCount;
                case 84:
                    return FsUnitPropertyType.LuckyUpOptionCount;
                case 85:
                    return FsUnitPropertyType.LuckyUpMaxLevel;

                default:
                    return FsUnitPropertyType.Defend;
            }
        }


        

        public static FsUnitPropertyType GetAttrPropertyType(BattleAttrItem attrItem)
        {
            return GetAttrPropertyTypeFromExcelId(attrItem.Id);
        }

        /// <summary>
        /// FsUnitPropertyType → DataCfgHeroProperty 配表 ID
        /// （GetAttrPropertyTypeFromExcelId 的反向映射）
        /// 找不到时返回 0，调用方应自行决定 fallback 策略
        /// </summary>
        public static int GetExcelIdFromPropertyType(FsUnitPropertyType propertyType)
        {
            switch (propertyType)
            {
                case FsUnitPropertyType.Attack:        return DataCfgHeroProperty.Atk;
                case FsUnitPropertyType.Defend:        return DataCfgHeroProperty.Def;
                case FsUnitPropertyType.MagicDefend:   return DataCfgHeroProperty.MoFaDef;
                case FsUnitPropertyType.HpMax:         return DataCfgHeroProperty.Hp;
                case FsUnitPropertyType.AttackSpdPct:  return DataCfgHeroProperty.AtkSpeed;
                case FsUnitPropertyType.PhysicsDmgPct: return DataCfgHeroProperty.AtkAddHurt;
                case FsUnitPropertyType.PhysicsDefPct: return DataCfgHeroProperty.AtkMinusHurt;
                case FsUnitPropertyType.MagicDmgPct:   return DataCfgHeroProperty.MoFaAddHurt;
                case FsUnitPropertyType.MagicDefPct:   return DataCfgHeroProperty.MoFaMinusHurt;
                case FsUnitPropertyType.AllDmgPct:     return DataCfgHeroProperty.AllAddHurt;
                case FsUnitPropertyType.AllDefPct:     return DataCfgHeroProperty.AllMinusHurt;
                case FsUnitPropertyType.CriticalPct:        return DataCfgHeroProperty.Crit;
                case FsUnitPropertyType.CriticalPctDef:     return DataCfgHeroProperty.DefCrit;
                case FsUnitPropertyType.CriticalBonusPct:   return DataCfgHeroProperty.CritHurt;
                case FsUnitPropertyType.AccuratePct:        return DataCfgHeroProperty.Hit;
                case FsUnitPropertyType.DodgePct:           return DataCfgHeroProperty.Dodge;
                case FsUnitPropertyType.MpMax:              return DataCfgHeroProperty.Anger;
                case FsUnitPropertyType.MagicAttack:        return DataCfgHeroProperty.MoFaAtk;
                case FsUnitPropertyType.AttackInterval:     return DataCfgHeroProperty.AttackInterval;
                case FsUnitPropertyType.CauseHealPct:       return DataCfgHeroProperty.CauseHealPct;
                case FsUnitPropertyType.GetHealPct:         return DataCfgHeroProperty.GetHealPct;
                case FsUnitPropertyType.EffectAccuratePct:  return DataCfgHeroProperty.EffectAccuratePct;
                case FsUnitPropertyType.EffectDefPct:       return DataCfgHeroProperty.EffectDefPct;
                case FsUnitPropertyType.Level:              return DataCfgHeroProperty.Level;
                case FsUnitPropertyType.MpRecoverRate:      return DataCfgHeroProperty.MpRecoverRate;
                case FsUnitPropertyType.Star:               return DataCfgHeroProperty.Star;
                case FsUnitPropertyType.TeamLucky:     return 77;
                case FsUnitPropertyType.TeamExperience: return 80;
                case FsUnitPropertyType.TeamLevel:      return 81;
                case FsUnitPropertyType.ExpGainPct:     return 82;
                case FsUnitPropertyType.TeamRefreshCount: return 83;
                case FsUnitPropertyType.LuckyUpOptionCount: return 84;
                case FsUnitPropertyType.LuckyUpMaxLevel:    return 85;
                default:
                    return 0;
            }
        }

        /// <summary>
        /// 计算「经验获取效率」放大后的实际经验入账量（千分制：expGainPct=200 → ×1.2）。
        /// 纯函数，便于单测；GainExp 内部调用。float 计算保留小数精度，四舍五入到整（Mathf.RoundToInt）。
        /// </summary>
        public static int ComputeExpGain(int exp, int expGainPct)
        {
            if (exp <= 0) return exp;
            return Mathf.RoundToInt(exp * (1000f + expGainPct) / 1000f);
        }

        /// <summary>
        /// FsUnitPropertyModifyConfig → List&lt;HeroPropertyModify&gt;
        /// 用于把战斗属性修改配置转成 UI 系统消息的奖励列表
        /// · IsPercentAdd = IsPropertyValueDisplayedAsPercent(Property, OpType) ? 1 : 0
        ///   （Pct/CounterPct 恒为 1；Add 时取决于属性本身是否千分制，含充能效率 27）
        /// · propertyId 来自 GetExcelIdFromPropertyType 反向映射（找不到时为 0，UI 层需自行处理）
        /// </summary>
        public static List<HeroPropertyModify> ToHeroPropertyModifyList(this FsUnitPropertyModifyConfig config)
        {
            var list = new List<HeroPropertyModify>();
            if (config.IsNull()) return list;
            foreach (var m in config.modifiers)
            {
                list.Add(new HeroPropertyModify
                {
                    propertyId    = GetExcelIdFromPropertyType(m.Property),
                    IsPercentAdd  = IsPropertyValueDisplayedAsPercent(m.Property, m.OpType) ? 1 : 0,
                    modifyValue   = m.Value
                });
            }
            return list;
        }

        /// <summary>
        /// 「属性槽原值」是否按百分比显示 —— 战斗 UI 的**唯一判定入口**。
        ///
        /// 规则：
        ///  · <see cref="NumericOperation.Pct"/> / <see cref="NumericOperation.CounterPct"/> 恒为百分比；
        ///  · 其余操作（Add / CounterAdd 归一化后的 Add 等）仅当属性本身是**千分制**（1000 = 100%）时才按百分比显示。
        ///
        /// 千分制属性清单（与 <see cref="GetBattleScale"/> 的换算口径一致）：
        ///  物增伤/物减伤/法增伤/法减伤/全系增伤/全系减伤、攻速、暴击/暴伤/抗暴、命中/闪避、
        ///  治疗加成/受疗加成、效果命中/效果抵抗、经验获取效率(82)、**充能效率(27)**。
        ///
        /// 注意：攻击间隔(21) 虽然同样 ×1000 换算，但单位是**千分秒**（不是百分比），因此**不在此列**。
        ///
        /// 消费端：<see cref="TranslatePropertyModify"/>（头顶飘字）、<see cref="ToHeroPropertyModifyList"/>
        /// （InfoDefault / Rarity 等奖励行）、`DlgBattleEventUIAdventurePage.FormatResultValue`（奇遇结果面板）。
        /// </summary>
        public static bool IsPropertyValueDisplayedAsPercent(FsUnitPropertyType property, NumericOperation opType)
        {
            if (opType == NumericOperation.Pct || opType == NumericOperation.CounterPct) return true;
            return property == FsUnitPropertyType.PhysicsDmgPct
                || property == FsUnitPropertyType.PhysicsDefPct
                || property == FsUnitPropertyType.MagicDmgPct
                || property == FsUnitPropertyType.MagicDefPct
                || property == FsUnitPropertyType.AllDmgPct
                || property == FsUnitPropertyType.AllDefPct
                || property == FsUnitPropertyType.AttackSpdPct
                || property == FsUnitPropertyType.CriticalPct
                || property == FsUnitPropertyType.CriticalBonusPct
                || property == FsUnitPropertyType.CriticalPctDef
                || property == FsUnitPropertyType.AccuratePct
                || property == FsUnitPropertyType.DodgePct
                || property == FsUnitPropertyType.CauseHealPct
                || property == FsUnitPropertyType.GetHealPct
                || property == FsUnitPropertyType.EffectAccuratePct
                || property == FsUnitPropertyType.EffectDefPct
                || property == FsUnitPropertyType.ExpGainPct
                || property == FsUnitPropertyType.MpRecoverRate;
        }


        public static P10MissileData Warp(this DRP10BattleMissile drData)
        {
            P10MissileData data = new P10MissileData();
            data.AttackModel = drData.AttackModel;
            data.AttackModelScale = drData.AttackModelScale;
            data.AttackFlySpeed = drData.AttackFlySpeed;
            data.AttackFlyArc = drData.AttackFlyArc;
            data.AttackFlySideSpin = drData.AttackFlySideSpin;
            data.AttackOffsetX = drData.AttackOffsetX;
            data.AttackOffsetY = drData.AttackOffsetY;
            data.AttackOffsetZ = drData.AttackOffsetZ;

            return data;
        }
        public static P10MoverData Warp(this DRP10BattleMover drData)
        {
            P10MoverData data = new P10MoverData();
            data.Priority = drData.Priority;
            data.EnterAnim = drData.EnterAnim;
            data.IsEnterAnimLoop = drData.EnterLoop;
            data.ExitAnim = drData.ExitAnim;
            data.IsExitAnimLoop = drData.ExitLoop;
            data.Reach = drData.Reach;
            data.Speed = drData.Speed;
            data.MinSpeed = drData.MinSpeed;
            data.MinTime = drData.MinTime;
            data.MaxTime = drData.MaxTime;
            data.Delay = drData.Delay;
            data.IsBackMover = drData.IsBack;
            data.IsCollider = !drData.IsBack;
            return data;
        }

        #region Description描述优化

        /// <summary>
        /// 尝试解析 skillRef 为实际 skillKey
        /// 1. 先尝试作为 GroupKey 解析（通过 ResolveSkillKeyByGroup）
        /// 2. 解析失败则回退到直接使用 skillRef 作为 skillKey
        /// </summary>
        private static string TryResolveSkillKeyForDesc(FsBattleLogic battle, string skillRef, int heroId, int star)
        {
            if (string.IsNullOrEmpty(skillRef))
                return skillRef;

            // 尝试作为 GroupKey 解析
            var resolved = battle.DataService.ResolveSkillKeyByGroup(skillRef, heroId, star);
            if (!string.IsNullOrEmpty(resolved))
                return resolved;

            // 回退：直接作为 skillKey 使用
            return skillRef;
        }

        /// <summary>
        /// 解析 SkillSelection 被引用的真实技能 key:
        /// NewSkill → skillRef 直接作为 skillKey;
        /// NewSkillGroup → groupKey 经 heroId/star 解析为实际技能 key，失败回退 skillRef;
        /// 其余模板返回 null。
        /// </summary>
        public static string ResolveSkillSelectionSkillKey(FsBattleLogic battle, string characterId, SkillSelectionData ssData)
        {
            if (ssData == null) return null;
            return ResolveSkillRefKey(battle, characterId, ssData.skillData);
        }

        /// <summary>
        /// 解析 SkillSelection 次选择项(skillDataSec)被引用的真实技能 key，规则同 ResolveSkillSelectionSkillKey。
        /// </summary>
        public static string ResolveSkillSelectionSkillKeySec(FsBattleLogic battle, string characterId, SkillSelectionData ssData)
        {
            if (ssData == null) return null;
            return ResolveSkillRefKey(battle, characterId, ssData.skillDataSec);
        }

        /// <summary>
        /// 核心：解析一个 SS_SkillData(skillData / skillDataSec) 引用的真实技能 key。
        /// NewSkill → skillRef 直接作为 skillKey;
        /// NewSkillGroup → groupKey 经 heroId/star 解析为实际技能 key，失败回退 skillRef;
        /// 其余模板返回 null。
        /// </summary>
        private static string ResolveSkillRefKey(FsBattleLogic battle, string characterId, SS_SkillData sd)
        {
            if (string.IsNullOrEmpty(sd.skillRef))
                return null;
            var template = sd.TemplateType;
            if (template == SkillSelectionTemplate.NewSkill)
                return sd.skillRef;
            if (template == SkillSelectionTemplate.NewSkillGroup)
            {
                var unitLogic = string.IsNullOrEmpty(characterId) ? null : battle.EntityService.GetUnitById(characterId);
                int heroId = unitLogic != null ? unitLogic.HeroId : 0;
                int star = unitLogic != null ? unitLogic.Property.Get(FsUnitPropertyType.Star) : 0;
                return TryResolveSkillKeyForDesc(battle, sd.skillRef, heroId, star);
            }
            if (template == SkillSelectionTemplate.ReplaceSkill)
            {
                // ReplaceSkill 约定 SkillRef = 旧技能Key|新技能Key；描述取新技能。
                var parts = sd.skillRef.Split('|');
                return parts.Length > 1 && !string.IsNullOrEmpty(parts[1]) ? parts[1] : parts[0];
            }
            return null;
        }

        /// <summary>
        /// 用 Skill 翻译规则(DataCfgP10BattleSkillParameter)解析技能描述。
        /// descMode 决定取哪一列：
        ///   Full  → P10BattleSkillParameter.Desc（完整描述）；
        ///   Brief → P10BattleSkillParameter.BriefDesc（简化描述，未配置时回退完整 Desc）。
        /// 替代旧的 ParseSkillDesc(effect% 约定)。Skill 翻译规则见 docs/desc/SkillDesc翻译规则.md。
        /// </summary>
        // 奖励弹窗专用模板；详情和三选一卡面的原始描述不变。
        private static readonly Dictionary<string, string> EventRewardSkillDescriptions = new Dictionary<string, string>
        {
            {"SKI_CSL_Crit_LuckyCombo", "暴击后追加物伤"},
            {"SKI_CSL_Crit_Bless", "普攻/大招暴击后，随机队友获暴伤增益"},
            {"SKI_CSL_Crit_SuperCrit", "暴击率超100%的部分转为超级暴击率"},
            {"SKI_CSL_Crit_ChargeBuff", "开战时全队获攻速增益"},
            {"SKI_CSL_Crit_HealBuff", "开战时全队获回血效果"},
            {"SKI_CSL_Crit_ChargeVuln", "每暴击3次，下次伤害触发冲锋暴击"},
            {"SKI_CSL_Crit_Claw", "普攻后50%触发爪击，物理增伤增加段数"},
            {"SKI_CSL_Crit_Claw_Phys", "全队累计多段伤害，叠加物理增伤"},
            {"SKI_CSL_Ulta_CamoMissile", "普攻数次后，飞弹攻击随机敌人"},
            {"SKI_CSL_Ulta_CamoBullet", "大招后召唤多枚飞弹弹射敌人"},
            {"SKI_CSL_Ulta_Judgment", "队友施放大招后，全队获法术增伤"},
            {"SKI_CSL_Ulta_CamoEndless", "全队法术增伤指数提高"},
            {"SKI_CSL_Ulta_CamoEnhance", "蓝极科技技能法伤提高"},
            {"SKI_CSL_Ulta_EnergyBase", "施放技能前，自身回能"},
            {"SKI_CSL_Ulta_MechaBarrier", "回能数次后获得护甲"},
            {"SKI_CSL_Ulta_EnergyBall", "被动造成数次伤害后，弹球弹射友方回能"},
            {"SKI_CSL_Ulta_UltKillMp", "大招击杀后自身回能"},
            {"SKI_CSL_Ulta_MechanicalBomb", "每波开战时轰炸敌人造成法伤，全队回能"},
            {"SKI_CSL_Ulta_UltKillCrack", "大招击杀后获得团队经验"},
            {"SKI_CSL_Ulta_MechaBlast", "敌人死亡时引爆炸弹，对全敌造成法伤"},
            {"SKI_CSL_Heal_MaliciousCode_TrojanStrike", "每3次普攻随机敌人受生命上限伤害，{buffcastrate%}附加木马"},
            {"SKI_CSL_Heal_MaliciousCode_TrojanHeal", "木马每造成2次伤害，自身回血"},
            {"SKI_CSL_Heal_MaliciousCode_Worm", "施加木马成功时，{buffcastrate%}降低目标全系抗性"},
            {"SKI_CSL_Heal_Repair", "普攻数次后自身回血"},
            {"SKI_CSL_Heal_Repair_HoT", "自动修复额外提供持续治疗"},
            {"SKI_CSL_Heal_Repair_Def", "自动修复后获得防御增益"},
            {"SKI_CSL_Heal_Repair_Ult", "施放大招后触发自动修复"},
            {"SKI_CSL_Pass_MiniSlash", "累计20段角色技能伤害，随机敌人受{dmgcnt}段物伤"},
            {"SKI_CSL_Pass_PocketLightning", "普攻后25%概率对随机敌人造成法伤"},
            {"SKI_CSL_Pass_PasvDmg15", "被动增伤+{effect%}"},
            {"SKI_CSL_Pass_PasvDmg20", "被动增伤+{effect%}"},
            {"SKI_CSL_Pass_AllDmg35", "低倍率角色技能获全系增伤"},
            {"SKI_CSL_Pass_DotDmg15", "持续伤害提高"},
            {"SKI_CSL_Pass_DotDmg20", "持续伤害提高"},
            {"SKI_CSL_Pass_DotDmg25", "持续伤害提高"},
            {"SKI_CSL_Pass_PocketLightning_Dot6", "累计持续伤害后释放口袋闪电"},
        };

        public static string ParseEventRewardDescription(FsBattleLogic battle, string characterId, string key)
        {
            string text = ParseDescSkillSelection(battle, characterId, key, null, P10SkillDescMode.EventReward);
            // 合并卡面模板中的强制分行；保留收益和条件，由奖励区域自然换行。
            text = text.Replace("\\n", "；").Replace("\r", "").Replace("\n", "；")
                .Replace("被动技能伤害提高", "被动增伤提高").Replace("物理/法术增伤", "物法增伤")
                .Replace("的倍率增加", "倍率提高").Replace("的段数增加", "段数增加")
                .Replace("大幅提高。", "大幅提高").Replace("【", "").Replace("】", "");
            return text.Trim('；', '。', ' ', '\n');
        }

        static private string GetSkillTranslatedDesc(FsBattleSkillParameterData skillData, P10SkillDescMode descMode = P10SkillDescMode.Full)
        {
            if (skillData == null || string.IsNullOrEmpty(skillData.Key)) return "";

            var p10Skill = DataUtility.GetCfg.P10BattleSkillParameterData;
            if (descMode == P10SkillDescMode.EventReward && EventRewardSkillDescriptions.TryGetValue(skillData.Key, out var rewardTemplate))
                return p10Skill.ParseExternalDesc(skillData.Key, rewardTemplate, allowBuff: true);
            if (descMode != P10SkillDescMode.Full)
            {
                var briefDesc = p10Skill.GetParsedBriefDesc(skillData.Key);
                if (!string.IsNullOrEmpty(briefDesc))
                    return briefDesc;
            }

            return p10Skill.GetParsedDesc(skillData.Key);
        }

        /// <summary>
        /// 按技能 Key 解析描述（不依赖战斗内已注册的 SkillParameterData）。
        /// 卡面在三选一/属性页展示时，候选技能可能**尚未授予**（不在 DataService 的运行时技能表里），
        /// 此时 {skilldesc}/{skilldescSec} 必须回退到 P10BattleSkillParameter 配置表，否则描述会缺整段技能说明。
        /// </summary>
        static private string GetSkillTranslatedDescByKey(string skillKey, P10SkillDescMode descMode = P10SkillDescMode.Full)
        {
            if (string.IsNullOrEmpty(skillKey)) return "";
            var p10Skill = DataUtility.GetCfg.P10BattleSkillParameterData;
            if (p10Skill == null) return "";
            if (descMode != P10SkillDescMode.Full)
            {
                var briefDesc = p10Skill.GetParsedBriefDesc(skillKey);
                if (!string.IsNullOrEmpty(briefDesc)) return briefDesc;
            }
            return p10Skill.GetParsedDesc(skillKey);
        }

        /// <summary>按技能 Key 取技能名（回退配置表），用于 {skill}/{skillSec}。</summary>
        static private string GetSkillNameByKey(string skillKey)
        {
            if (string.IsNullOrEmpty(skillKey)) return "";
            var p10Skill = DataUtility.GetCfg.P10BattleSkillParameterData;
            return p10Skill != null ? p10Skill.GetName(skillKey) : "";
        }

        /// <summary>
        /// 解析 desc 模板中 {name} 占位符的替换值（宿主/所属单位名）：
        /// Team/AllPlayer 全队语境 → BattleText.TeamGainName（"全队"）；
        /// characterId 有效 → 对应单位类型数据的 Name；
        /// 其余（无单位上下文）→ null，调用方应保留 {name} 原样不替换。
        /// </summary>
        static public string GetDescUnitDisplayName(FsBattleLogic battle, string characterId)
        {
            if (battle == null)
                return null;

            if (!string.IsNullOrEmpty(characterId) &&
                (SkillSelectionData.AllPlayer.Equals(characterId) || SkillSelectionData.Team.Equals(characterId)))
            {
                return Cfg.Ins.Battle.BattleText.TeamGainName;
            }

            if (string.IsNullOrEmpty(characterId))
                return null;

            var unitData = battle.P10DataService.DataService.GeUnitTypeData(characterId);
            if (unitData != null && !string.IsNullOrEmpty(unitData.Name))
                return unitData.Name;

            return null;
        }

        /// <summary>{atk}/{fin}/{pasv}(={pasvI})/{pasvI}/{pasvII} 对应的英雄原生技能槽位。</summary>
        private enum SkillNameSlot
        {
            Attack = 0,
            Final = 1,
            PassiveI = 2,
            PassiveII = 3,
        }

        /// <summary>
        /// 简化描述(Brief)下技能槽位的标签文案：攻击 / 大招 / 被动I / 被动II。
        /// 刻意不复用 BattleText.GetSkillTypeName —— 后者是"普通攻击/终极技能/被动能力"，与卡面短标签口径不同。
        /// </summary>
        private static string GetSkillSlotShortLabel(SkillNameSlot slot)
        {
            switch (slot)
            {
                case SkillNameSlot.Attack: return "攻击";
                case SkillNameSlot.Final: return "大招";
                case SkillNameSlot.PassiveII: return "被动II";
                default: return "被动I";
            }
        }

        /// <summary>
        /// 技能名称占位符的替换文本：
        ///   Full（详细） → 技能名；技能解析不到时回退简化标签，保证卡面不留空括号；
        ///   Brief（简化）→ 攻击/大招/被动I/被动II。
        /// 两种形态均**不加【】**，括号如需显示由表侧文案自行书写。
        /// </summary>
        private static string FormatSkillNameRef(FsBattleSkillParameterData skillData, SkillNameSlot slot, P10SkillDescMode descMode)
        {
            if (descMode != P10SkillDescMode.Brief && !string.IsNullOrEmpty(skillData?.Name))
                return skillData.Name;

            return GetSkillSlotShortLabel(slot);
        }

        /// <summary>
        /// 按技能 Key 的命名判定槽位。
        /// 不能用 SkillType 判定被动 I/II：pasv_I 与 pasv_II 的 SkillType 在不同英雄间正好相反
        /// （cannon/bear/cat/yellow/baseball 的 I=PassiveSkill(4)、II=Passive(3)；
        ///   black/blue/ghost/idol/nurse 相反；repairman 两者都是 PassiveSkill(4)）。
        /// </summary>
        private static bool TryClassifySkillKeyByName(string skillKey, out SkillNameSlot slot)
        {
            slot = SkillNameSlot.Attack;
            if (string.IsNullOrEmpty(skillKey)) return false;

            if (skillKey.Contains("_pasv_II")) { slot = SkillNameSlot.PassiveII; return true; }
            if (skillKey.Contains("_pasv_I")) { slot = SkillNameSlot.PassiveI; return true; }
            // 旧命名的裸被动（如 SKI_x_pasv / green_pasv）按被动I 处理
            if (skillKey.Contains("_pasv")) { slot = SkillNameSlot.PassiveI; return true; }
            if (skillKey.Contains("_fin")) { slot = SkillNameSlot.Final; return true; }
            if (skillKey.Contains("_atk")) { slot = SkillNameSlot.Attack; return true; }
            return false;
        }

        /// <summary>槽位归类：优先按 Key 命名，命名无标记时用 SkillType 兜底（被动落入第一个空着的被动槽）。</summary>
        private static SkillNameSlot ClassifySkillSlot(FsBattleSkillParameterData skillData, bool pasvITaken)
        {
            if (TryClassifySkillKeyByName(skillData?.Key, out var slot))
                return slot;

            switch (skillData?.SkillType)
            {
                case P10BattleSkillType.Attack: return SkillNameSlot.Attack;
                case P10BattleSkillType.Final: return SkillNameSlot.Final;
                default: return pasvITaken ? SkillNameSlot.PassiveII : SkillNameSlot.PassiveI;
            }
        }

        /// <summary>把技能填入对应槽位；槽位已占用时跳过（保持"先到先得"，与旧实现一致）。</summary>
        private static void AssignSkillSlot(
            FsBattleSkillParameterData skillData, SkillNameSlot slot,
            ref FsBattleSkillParameterData atkSkill, ref FsBattleSkillParameterData finSkill,
            ref FsBattleSkillParameterData pasvISkill, ref FsBattleSkillParameterData pasvIISkill)
        {
            switch (slot)
            {
                case SkillNameSlot.Attack: if (atkSkill == null) atkSkill = skillData; break;
                case SkillNameSlot.Final: if (finSkill == null) finSkill = skillData; break;
                case SkillNameSlot.PassiveI: if (pasvISkill == null) pasvISkill = skillData; break;
                case SkillNameSlot.PassiveII: if (pasvIISkill == null) pasvIISkill = skillData; break;
            }
        }

        /// <summary>
        /// 解析英雄原生技能槽位（普攻 / 大招 / 被动I / 被动II）→ 技能数据。
        ///
        /// 主来源：HeroStarSkill.GetSkillView(heroId, star) 中 IsUnlocked 的槽位。
        ///   这是英雄原生技能的权威来源：天然区分 pasv_I / pasv_II，且不依赖 P10BattleUnit.SkillGroups
        ///   （后者历史上曾缺 bear/nurse/baseball 被动组、idol/cannon 缺 pasv_II；2026-11-06 已按 SkillParameter 组名对齐）。
        /// 回退：HeroStarSkill 无该英雄数据时（怪物等），用运行期单位的 InitSkillGroups
        ///   (ResolveSkillKeyByGroup) + InitSkills 补齐，再退到静态 Unit 表。
        /// </summary>
        private static void ResolveHeroSkillSlots(
            FsBattleLogic battle, FsUnitLogic unitLogic, FsUnitTypeData unitData,
            int heroId, int star,
            out FsBattleSkillParameterData atkSkill, out FsBattleSkillParameterData finSkill,
            out FsBattleSkillParameterData pasvISkill, out FsBattleSkillParameterData pasvIISkill)
        {
            atkSkill = finSkill = pasvISkill = pasvIISkill = null;

            // 1. HeroStarSkill：当前星级已解锁槽位（有数据即视为权威来源，不再混入 Unit 表结果）
            var skillViews = DataUtility.GetCfg.HeroStarSkillData.GetSkillView(heroId, star);
            bool usedHeroStarSkill = false;
            if (skillViews != null)
            {
                foreach (var view in skillViews)
                {
                    if (view == null || !view.IsUnlocked || string.IsNullOrEmpty(view.SkillKey)) continue;

                    var skillData = battle.DataService.GetSkillParameterData(view.SkillKey);
                    if (skillData == null) continue;

                    AssignSkillSlot(skillData, ClassifySkillSlot(skillData, pasvISkill != null),
                        ref atkSkill, ref finSkill, ref pasvISkill, ref pasvIISkill);
                    usedHeroStarSkill = true;
                }
            }

            if (usedHeroStarSkill)
                return;

            // 2. 回退：运行期单位技能组 → 运行期 InitSkills → 静态 Unit 表
            var fallbackGroups = unitLogic?.Data?.InitSkillGroups;
            var fallbackSkills = unitLogic?.Data?.InitSkills;
            if ((fallbackGroups == null || fallbackGroups.Length == 0) && unitData != null)
            {
                fallbackGroups = unitData.InitSkillGroups;
                fallbackSkills = unitData.InitSkills;
            }

            if (fallbackGroups != null)
            {
                foreach (var groupKey in fallbackGroups)
                {
                    if (string.IsNullOrEmpty(groupKey)) continue;

                    var skillKey = TryResolveSkillKeyForDesc(battle, groupKey, heroId, star);
                    var skillData = battle.DataService.GetSkillParameterData(skillKey);
                    if (skillData == null) continue;

                    AssignSkillSlot(skillData, ClassifySkillSlot(skillData, pasvISkill != null),
                        ref atkSkill, ref finSkill, ref pasvISkill, ref pasvIISkill);
                }
            }

            // 兼容处理：某些情况下技能可能不在 InitSkillGroups 中，回退到 InitSkills
            if (fallbackSkills != null)
            {
                foreach (var skillKey in fallbackSkills)
                {
                    if (string.IsNullOrEmpty(skillKey)) continue;

                    var skillData = battle.DataService.GetSkillParameterData(skillKey);
                    if (skillData == null) continue;

                    AssignSkillSlot(skillData, ClassifySkillSlot(skillData, pasvISkill != null),
                        ref atkSkill, ref finSkill, ref pasvISkill, ref pasvIISkill);
                }
            }
        }

        /// <summary>
        /// 替换 PMO 多词条占位符（**1-based**，与 P10Ext.ParseEffectDesc 口径统一；修正 ParseDescPMO 的 0-based 歧义）：
        ///   {prop1}..{propN}        → 第 i 条属性名（`descMode` 决定全名 / 简名，见 <see cref="GetPropertyDisplayName"/>）
        ///   {effect1}..{effectN}    → Pct ? 取整(值×0.1)+"%" : 值
        ///   {effect1%}..{effectN%}  → 取整(值×0.1)+"%"
        /// 次选择项传 prefix="Sec"（→ {propSec1} / {effectSec1} / {effectSec1%}）。
        /// 未命中的占位符保持原样（由 ParseDescSkillSelection 出口的残留检测告警）。
        /// </summary>
        private static string ReplacePmoIndexPlaceholders(string text, FsUnitPropertyModifyConfig config, string prefix = "",
            P10SkillDescMode descMode = P10SkillDescMode.Full)
        {
            if (string.IsNullOrEmpty(text) || config.modifiers == null) return text;

            for (int i = 0; i < config.modifiers.Length; i++)
            {
                var mod = config.modifiers[i];
                int index = i + 1;                                  // 1-based
                string valueStr = mod.OpType == NumericOperation.Pct
                    ? Mathf.RoundToInt(mod.Value * 0.1f).ToString() + "%"
                    : mod.Value.ToString();
                string pctStr = Mathf.RoundToInt(mod.Value * 0.1f).ToString() + "%";

                text = text.Replace($"{{effect{prefix}{index}}}", valueStr);
                text = text.Replace($"{{effect{prefix}{index}%}}", pctStr);
                text = text.Replace($"{{prop{prefix}{index}}}", GetPropertyDisplayName(mod.Property, descMode));
            }

            return text;
        }

        /// <summary>
        /// 替换 DMO 多词条占位符（**1-based**，与 <see cref="ReplacePmoIndexPlaceholders"/> / <see cref="ParseEffectDesc"/> 口径统一）：
        ///   {effect1}..{effectN}   → 第 i 条 damageModifier 的 valueA **原值**
        ///   {effect1%}..{effectN%} → 取整(valueA×0.1)+"%"
        /// 次选择项传 prefix="Sec"（→ {effectSec1} / {effectSec1%}）。
        /// 与 PMO 的差异：DMO 的 valueA 本身就是千分比配置量，故 {effectN} 恒为原值（不像 PMO 会按 OpType 自带 %）；
        /// 无下标单值占位符（{effect}/{effectA}/{effectB} 及 Sec 版）仍由 ParseDescSkillSelection 各分支负责，本方法不覆盖。
        /// 未命中的占位符保持原样（由 ParseDescSkillSelection 出口的残留检测告警）。
        /// public 供 EditMode 单测直接调用（同 ReplacePmoSecValuePlaceholders）。
        /// </summary>
        static public string ReplaceDmoIndexPlaceholders(string text, FsDamageModifierConfig config, string prefix = "")
        {
            if (string.IsNullOrEmpty(text) || config.IsNull()) return text;

            for (int i = 0; i < config.damageModifier.Length; i++)
            {
                var mod = config.damageModifier[i];
                int index = i + 1;                                  // 1-based
                string valueStr = mod.valueA.ToString();
                string pctStr = Mathf.RoundToInt(mod.valueA * 0.1f).ToString() + "%";

                text = text.Replace($"{{effect{prefix}{index}}}", valueStr);
                text = text.Replace($"{{effect{prefix}{index}%}}", pctStr);
            }

            return text;
        }

        /// <summary>
        /// 替换次选择项（skillDataSec）PMO 的**无下标**单值占位符，口径与主选择项 PMO 分支对齐
        /// （「无下标 = 第 1 条 modifier」；多词条一律用 1-based 数字下标 `{effectSec1}`/`{effectSec2}`…，
        /// 由 <see cref="ReplacePmoIndexPlaceholders"/> 负责；**不设 A/B 别名**，DMO 的 A/B 是另一套轴）：
        ///   {effectSec} / {effectSec%}  → 第 1 条 Value 原值 / 取整(值×0.1)+"%"
        ///   {propSec}                   → 第 1 条属性名（`descMode` 决定全名 / 简名）
        /// 无 modifier 时原样返回（由 ParseDescSkillSelection 出口的残留检测告警）。
        /// 数值**不取绝对值**，与主 PMO / DMO-Sec 现状一致（负向配置由文案表达方向）。
        /// </summary>
        static public string ReplacePmoSecValuePlaceholders(string text, FsUnitPropertyModifyConfig config,
            P10SkillDescMode descMode = P10SkillDescMode.Full)
        {
            if (string.IsNullOrEmpty(text) || config.modifiers == null || config.modifiers.Length == 0) return text;

            int value = config.modifiers[0].Value;
            text = text.Replace("{effectSec}", value.ToString());
            text = text.Replace("{effectSec%}", Mathf.RoundToInt(value * 0.1f).ToString() + "%");

            if (text.Contains("{propSec}"))
            {
                text = text.Replace("{propSec}", GetPropertyDisplayName(config.modifiers[0].Property, descMode));
            }

            return text;
        }

        /// <summary>
        /// 解析 Selection(技能/属性/体系三选一)卡面描述。
        /// 文案模板取 Selection 行自身的两列（overrideDesc 非空时用 overrideDesc，优先级最高）：
        ///   Full  → Selection.Desc（完整文案）；
        ///   Brief → Selection.BriefDesc（简化文案），未配置时回退 Selection.Desc。
        /// 其中引用技能的占位符按 descMode 取技能表对应列：
        ///   Full  → {skilldesc}/{skilldescSec}/{atkdesc}/{findesc}/{pasvIdesc}/{pasvIIdesc}
        ///           = P10BattleSkillParameter.Desc；
        ///   Brief → 同上但取 P10BattleSkillParameter.BriefDesc（未配置时回退完整 Desc）。
        /// 技能*名称*占位符同样随 descMode 切换形态（均不加【】）：
        ///   {atk}/{fin}/{pasv}/{pasvI}/{pasvII}
        ///   Full  → 技能名（解析不到技能名时回退简化标签）；
        ///   Brief → 攻击/大招/被动I/被动II。
        ///   {pasv} 等价于 {pasvI}。
        /// PMO **属性名**占位符（{prop} / {prop1}~{propN} / {propSec} / {propSec1}~）同样随 descMode 切换形态：
        ///   Full  → BattleText 完整属性名；Brief → 简化属性名（见 GetPropertyDisplayName）。
        ///   这条规则让**没有 BriefDesc 列**的卡（如运行时生成的 AutoGen 卡）也能靠 {prop} 区分简化/完整。
        /// 占位符规则见 docs/desc/SkillSelectionDesc翻译规则.md。
        /// </summary>
        static public string ParseDescSkillSelection(FsBattleLogic battle , string characterId , string skillSelectionKey, string overrideDesc = null , P10SkillDescMode descMode = P10SkillDescMode.Full )
        {
            FsBattleSkillParameterData atkSkill = null , finSkill = null, pasvISkill = null, pasvIISkill = null;

            // 哨兵(AllPlayer/Team)下面会被置 null，先留一份原值用于解析 {name}
            string nameContext = characterId;
            
            if ( SkillSelectionData.AllPlayer.Equals(characterId) || SkillSelectionData.Team.Equals(characterId))
            {
                characterId = null;
            }

            var unitData = string.IsNullOrEmpty(characterId) ? null : battle.P10DataService.DataService.GeUnitTypeData(characterId);
            var skillSelectionData = string.IsNullOrEmpty(skillSelectionKey) ? null : battle.P10DataService.DataService.GetSkillSelectionData(skillSelectionKey);

            // {name} 的替换值：全队哨兵 → "全队"；有单位类型数据 → 单位名；其余(null)保留 {name} 原样。
            string unitName = null;
            if (!string.IsNullOrEmpty(nameContext) &&
                (SkillSelectionData.AllPlayer.Equals(nameContext) || SkillSelectionData.Team.Equals(nameContext)))
            {
                unitName = Cfg.Ins.Battle.BattleText.TeamGainName;
            }
            else if (unitData != null && !string.IsNullOrEmpty(unitData.Name))
            {
                unitName = unitData.Name;
            }
            else if (!string.IsNullOrEmpty(nameContext) && int.TryParse(nameContext, out int nameHeroId))
            {
                // 兜底：characterId 不是战斗单位 Id 而是 HeroId 字符串时（如英雄信息面板传入 HeroId.ToString()），
                // 用英雄表名称解析 {name}，避免卡面/详情残留 "{name}的…"。
                unitName = GetHeroNameById(nameHeroId);
            }

            // 卡面文案模板按 descMode 取 Selection 行的两列（口径与 P10BattleSkillParameter.Desc/BriefDesc 一致）：
            //   Full  → Selection.Desc        完整文案；
            //   Brief → Selection.BriefDesc   简化文案，未配置（空/空白）时自动回退 Selection.Desc。
            // overrideDesc 优先级最高：显式传入即按传入值渲染，不受 descMode 影响（如体系卡详情）。
            // 注意：两种模式的差异有两层 —— ①模板取哪一列（本节）；②模板内 {skilldesc} 等引用技能描述
            // 取技能表的 Desc 还是 BriefDesc（由 descMode 继续透传给 GetSkillTranslatedDesc）。
            string descSource;
            string desc;
            if (!string.IsNullOrWhiteSpace(overrideDesc))
            {
                descSource = "overrideDesc";
                desc = overrideDesc;
            }
            else if (descMode != P10SkillDescMode.Full && !string.IsNullOrWhiteSpace(skillSelectionData?.briefDesc))
            {
                descSource = "Selection.BriefDesc";
                desc = skillSelectionData.briefDesc;
            }
            else
            {
                descSource = "Selection.Desc";
                desc = skillSelectionData?.desc ?? "";
            }

            if (descMode == P10SkillDescMode.EventReward && desc.Contains("{propSec}"))
                desc = System.Text.RegularExpressions.Regex.Replace(desc,
                    @"<color=#[A-Fa-f0-9]+>\+{1,3}</color>", "+{effectSec%}");
            if (descMode == P10SkillDescMode.EventReward && skillSelectionKey == "CSL_Pass_PocketLightning_Plus")
                desc = desc.Replace("迷你斩击", "口袋闪电");

            if ( desc == "" )
            {
                FsBattleLogUnity.Log(battle, $"[ParseDescSkillSelection] key={skillSelectionKey} characterId={characterId} → desc 为空，直接返回");
                return "";
            }

            FsBattleLogUnity.Log(battle, $"[ParseDescSkillSelection] 入口: key={skillSelectionKey} characterId={characterId} descMode={descMode} source={descSource} " +
                $"TemplateType={(skillSelectionData?.skillData.TemplateType)} TemplateTypeSec={(skillSelectionData?.skillDataSec.TemplateType)} " +
                $"skillRef={(skillSelectionData?.skillData.skillRef)} skillRefSec={(skillSelectionData?.skillDataSec.skillRef)} desc={desc}");

            // 外层模板非法占位符诊断：Selection 行自身（Desc / BriefDesc / overrideDesc）不允许直接书写 Buff 家族占位符，
            // Buff 只能经 {skilldesc}/{skilldescSec} 等引用技能描述间接展开。
            // 在解析前扫描**原始模板**（尚未插入任何技能描述），命中即报告完整 token + Key + 来源；
            // token 会被原样保留（不被替换），并由出口的残留检测再次报出，不静默吞掉。
            WarnIllegalOuterBuffPlaceholders(battle, skillSelectionKey, desc, descSource);

            // 通过 characterId 获取 unitLogic，获取星级
            var unitLogic = string.IsNullOrEmpty(characterId) ? null : battle.EntityService.GetUnitById(characterId);
            int heroId = 0;
            int star = 0;
            if (unitLogic != null)
            {
                heroId = unitLogic.HeroId;
                star = unitLogic.Property.Get(FsUnitPropertyType.Star);
            }

            // 英雄原生技能槽位：HeroStarSkill(按星级已解锁) 为主，Unit 表技能组/技能表为回退。
            ResolveHeroSkillSlots(battle, unitLogic, unitData, heroId, star,
                out atkSkill, out finSkill, out pasvISkill, out pasvIISkill);

            var atkDesc = GetSkillTranslatedDesc(atkSkill, descMode);
            var finDesc = GetSkillTranslatedDesc(finSkill, descMode);
            var pasvIDesc = GetSkillTranslatedDesc(pasvISkill, descMode);
            var pasvIIDesc = GetSkillTranslatedDesc(pasvIISkill, descMode);

            var atkRef = FormatSkillNameRef(atkSkill, SkillNameSlot.Attack, descMode);
            var finRef = FormatSkillNameRef(finSkill, SkillNameSlot.Final, descMode);
            var pasvIRef = FormatSkillNameRef(pasvISkill, SkillNameSlot.PassiveI, descMode);
            var pasvIIRef = FormatSkillNameRef(pasvIISkill, SkillNameSlot.PassiveII, descMode);

            // 注意：{name} 不在此处替换 —— 等 {skilldesc}/{atkdesc}/{findesc}/{buffdesc} 等嵌套
            // desc 展开完成后统一在出口替换，保证嵌套技能/buff desc 中的 {name} 也能解析。
            // 带 desc 后缀的长占位符先替换，避免与名称占位符混淆（花括号不重叠，仅为可读性保险）。
            var result = desc.Replace("{pasvIIdesc}", pasvIIDesc)
                       .Replace("{pasvIdesc}", pasvIDesc)
                       .Replace("{pasvII}", pasvIIRef)
                       .Replace("{pasvI}", pasvIRef)
                       .Replace("{pasv}", pasvIRef)
                       .Replace("{atk}", atkRef)
                       .Replace("{fin}", finRef)
                       .Replace("{atkdesc}", atkDesc)
                       .Replace("{findesc}", finDesc);
            

            // Replace At DataA 
            if ( skillSelectionData?.skillData.TemplateType == SkillSelectionTemplate.ModifyDmgSkill )
            {
                var modifierConfig = FsDamageModifierConfig.ParseToDamageModifierConfig(skillSelectionData.skillData.effectConfig);
                if ( modifierConfig.damageModifier.Length > 0 )
                {
                    result = result.Replace("{effectA}", modifierConfig.damageModifier[0].valueA.ToString());
                    result = result.Replace("{effectA%}", Mathf.RoundToInt( modifierConfig.damageModifier[0].valueA * 0.1f ).ToString() + "%");
                    result = result.Replace("{effect}", modifierConfig.damageModifier[0].valueA.ToString());
                    result = result.Replace("{effect%}", Mathf.RoundToInt( modifierConfig.damageModifier[0].valueA * 0.1f ).ToString() + "%");
                    result = result.Replace("{effectB}", modifierConfig.damageModifier[0].valueB.ToString());
                    result = result.Replace("{effectB%}", Mathf.RoundToInt( modifierConfig.damageModifier[0].valueB * 0.1f ).ToString() + "%");
                }
                // 1-based 多词条下标（{effect1}/{effect2}… 及 % 变体）：
                // 使 [DMO]{1#250|2#2} 这类多项配置的第 2 项也能被卡面文案引用（原先只有 PMO 槽支持下标）。
                result = ReplaceDmoIndexPlaceholders(result, modifierConfig, "");
            } else if ( skillSelectionData?.skillData.TemplateType == SkillSelectionTemplate.CastBuffSkill )
            {
                var buffConfig = FsBuffCasterConfig.Parse(skillSelectionData.skillData.effectConfig);
                if ( buffConfig.buffCasters.Length > 0 )
                {
                    result = result.Replace("{effectA}", buffConfig.buffCasters[0].Modifier.ValueA.ToString());
                    result = result.Replace("{effectA%}", Mathf.RoundToInt( buffConfig.buffCasters[0].Modifier.ValueA * 0.1f ).ToString() + "%");
                    result = result.Replace("{effect}", buffConfig.buffCasters[0].Modifier.ValueA.ToString());
                    result = result.Replace("{effect%}", Mathf.RoundToInt( buffConfig.buffCasters[0].Modifier.ValueA * 0.1f ).ToString() + "%");
                    result = result.Replace("{effectB}", buffConfig.buffCasters[0].Modifier.ValueB.ToString());
                    result = result.Replace("{effectB%}", Mathf.RoundToInt( buffConfig.buffCasters[0].Modifier.ValueB * 0.1f ).ToString() + "%");
                }
            } 
            else if ( skillSelectionData?.skillData.TemplateType == SkillSelectionTemplate.TeamPropertySkill)
            {
                var teamPropertyConfig = FsUnitPropertyModifyConfig.Parse(skillSelectionData.skillData.effectConfig);
                if ( teamPropertyConfig.modifiers.Length > 0 )
                {
                    result = result.Replace("{effectA}", teamPropertyConfig.modifiers[0].Value.ToString());
                    result = result.Replace("{effect}", teamPropertyConfig.modifiers[0].Value.ToString());
                    result = result.Replace("{effectA%}", Mathf.RoundToInt( teamPropertyConfig.modifiers[0].Value * 0.1f ).ToString() + "%");
                    result = result.Replace("{effect%}", Mathf.RoundToInt( teamPropertyConfig.modifiers[0].Value * 0.1f ).ToString() + "%");
                    result = result.Replace( "{prop}" , GetPropertyDisplayName(teamPropertyConfig.modifiers[0].Property, descMode));
                }
                // 1-based 多词条占位符（{prop1}/{effect1}/{effect1%}…）
                result = ReplacePmoIndexPlaceholders(result, teamPropertyConfig, "", descMode);
            } 
            else if ( skillSelectionData?.skillData.TemplateType == SkillSelectionTemplate.PropertySkill)
            {
                var propertyConfig = FsUnitPropertyModifyConfig.Parse(skillSelectionData.skillData.effectConfig);

                if ( propertyConfig.modifiers.Length > 0 )
                {
                    result = result.Replace("{effectA}", propertyConfig.modifiers[0].Value.ToString());
                    result = result.Replace("{effect}", propertyConfig.modifiers[0].Value.ToString());
                    result = result.Replace("{effectA%}", Mathf.RoundToInt( propertyConfig.modifiers[0].Value * 0.1f ).ToString() + "%");
                    result = result.Replace("{effect%}", Mathf.RoundToInt( propertyConfig.modifiers[0].Value * 0.1f ).ToString() + "%");
                    result = result.Replace( "{prop}" , GetPropertyDisplayName(propertyConfig.modifiers[0].Property, descMode));
                }
                // 1-based 多词条占位符（{prop1}/{effect1}/{effect1%}…）
                result = ReplacePmoIndexPlaceholders(result, propertyConfig, "", descMode);
            }
            else if (skillSelectionData?.skillData.TemplateType == SkillSelectionTemplate.TeamPropertyUpgrade )
            {
                var teamPropertyConfig = FsUnitPropertyModifyConfig.Parse(skillSelectionData.skillData.effectConfig);
                if ( teamPropertyConfig.modifiers.Length > 0 )
                {
                    result = result.Replace("{effectA}", teamPropertyConfig.modifiers[0].Value.ToString());
                    result = result.Replace("{effectA%}", Mathf.RoundToInt( teamPropertyConfig.modifiers[0].Value * 0.1f ).ToString() + "%");
                    result = result.Replace("{effect}", teamPropertyConfig.modifiers[0].Value.ToString());
                    result = result.Replace("{effect%}", Mathf.RoundToInt( teamPropertyConfig.modifiers[0].Value * 0.1f ).ToString() + "%");
                    // {prop} 为正式写法；{buff} 是历史别名（语义同为 PMO 属性名，与 Buff 无关），
                    // 保留兼容但不再推荐，见 docs/desc/SkillSelectionDesc翻译规则.md §二。
                    var propName = GetPropertyDisplayName(teamPropertyConfig.modifiers[0].Property, descMode);
                    result = result.Replace("{prop}", propName);
                    result = result.Replace("{buff}", propName);
                }
                // 1-based 多词条占位符（{prop1}/{effect1}/{effect1%}…）
                result = ReplacePmoIndexPlaceholders(result, teamPropertyConfig, "", descMode);
            } else if (skillSelectionData?.skillData.TemplateType == SkillSelectionTemplate.NewSkill)
            {
                // NewSkill: 直接使用 skillRef 作为 skillKey
                var skillKey = skillSelectionData.skillData.skillRef;
                var skillData = battle.DataService.GetSkillParameterData(skillKey);
                FsBattleLogUnity.Log(battle, $"[ParseDescSkillSelection] NewSkill 分支: skillRef={skillKey} skillData={(skillData == null ? "NULL" : skillData.Name)} desc含{{skill}}={result.Contains("{skill}")} desc含{{skilldesc}}={result.Contains("{skilldesc}")}");
                if (skillData != null)
                {
                    // 技能名不加【】，括号如需显示由表侧文案自行书写。
                    result = result.Replace("{skill}", skillData.Name);
                    result = result.Replace("{skilldesc}", GetSkillTranslatedDesc(skillData, descMode));

                    // 文案模板（含 BriefDesc）里的动态数值来自真实技能配置。
                    // 使用真实 SkillKey 再解析一遍技能占位符：{dmo%}/{effect%}/{effect2%}/{dmg%} 等。
                    // allowBuff=false：Selection 外层不支持 Buff 占位符，Buff 只能经 {skilldesc} 间接展开。
                    // 上面已把 {skilldesc} 换成本技能表侧解析完成的描述，此处不会二次取值。
                    result = DataUtility.GetCfg.P10BattleSkillParameterData.ParseExternalDesc(skillKey, result, null, false);
                }
                else
                {
                    // 候选技能尚未授予（运行时技能表为空）→ 回退配置表，避免 {skilldesc} 变空。
                    result = result.Replace("{skill}", GetSkillNameByKey(skillKey));
                    result = result.Replace("{skilldesc}", GetSkillTranslatedDescByKey(skillKey, descMode));
                    result = DataUtility.GetCfg.P10BattleSkillParameterData.ParseExternalDesc(skillKey, result, null, false);
                }
            }
            else if (skillSelectionData?.skillData.TemplateType == SkillSelectionTemplate.NewSkillGroup)
            {
                // NewSkillGroup: 通过 GroupKey 解析获取实际 skillKey
                var groupKey = skillSelectionData.skillData.skillRef;
                if (!string.IsNullOrEmpty(groupKey))
                {
                    var skillKey = TryResolveSkillKeyForDesc(battle, groupKey, heroId, star);
                    var skillData = battle.DataService.GetSkillParameterData(skillKey);
                    FsBattleLogUnity.Log(battle, $"[ParseDescSkillSelection] NewSkillGroup 分支: heroId={heroId} star={star} groupKey={groupKey} → resolvedSkillKey={skillKey} skillData={(skillData == null ? "NULL" : skillData.Name)} desc含{{skill}}={result.Contains("{skill}")} desc含{{skilldesc}}={result.Contains("{skilldesc}")}");
                    if (skillData != null)
                    {
                        result = result.Replace("{skill}", skillData.Name);
                        result = result.Replace("{skilldesc}", GetSkillTranslatedDesc(skillData, descMode));

                        // NewSkillGroup 使用最终解析出的真实 SkillKey 填充 BriefDesc 动态占位符。
                        // allowBuff=false 同上。
                        result = DataUtility.GetCfg.P10BattleSkillParameterData.ParseExternalDesc(skillKey, result, null, false);
                    }
                }
                else
                {
                    FsBattleLogUnity.Log(battle, $"[ParseDescSkillSelection] NewSkillGroup 分支: groupKey 为空，跳过");
                }
            }
            else if (skillSelectionData?.skillData.TemplateType == SkillSelectionTemplate.ReplaceSkill)
            {
                // ReplaceSkill: SkillRef = 旧技能Key|新技能Key，描述取新技能（升级档卡面）。
                var replaceKey = ResolveSkillSelectionSkillKey(battle, characterId, skillSelectionData);
                var replaceData = string.IsNullOrEmpty(replaceKey) ? null : battle.DataService.GetSkillParameterData(replaceKey);
                if (replaceData != null)
                {
                    result = result.Replace("{skill}", replaceData.Name);
                    result = result.Replace("{skilldesc}", GetSkillTranslatedDesc(replaceData, descMode));
                    result = DataUtility.GetCfg.P10BattleSkillParameterData.ParseExternalDesc(replaceKey, result, null, false);
                }
                else
                {
                    result = result.Replace("{skill}", GetSkillNameByKey(replaceKey));
                    result = result.Replace("{skilldesc}", GetSkillTranslatedDescByKey(replaceKey, descMode));
                    if (!string.IsNullOrEmpty(replaceKey))
                        result = DataUtility.GetCfg.P10BattleSkillParameterData.ParseExternalDesc(replaceKey, result, null, false);
                    FsBattleLogUnity.Log(battle, $"[ParseDescSkillSelection] ReplaceSkill 分支: 运行时未注册新技能 key={replaceKey}，已回退配置表");
                }
            }

            // ReplaceAtDataSec
            if ( skillSelectionData?.skillDataSec.TemplateType == SkillSelectionTemplate.ModifyDmgSkill )
            {
                var modifierConfig = FsDamageModifierConfig.ParseToDamageModifierConfig(skillSelectionData.skillDataSec.effectConfig);
                if ( modifierConfig.damageModifier.Length > 0 )
                {
                    result = result.Replace("{effectSecA}", modifierConfig.damageModifier[0].valueA.ToString());
                    result = result.Replace("{effectSecA%}", Mathf.RoundToInt( modifierConfig.damageModifier[0].valueA * 0.1f ).ToString() + "%");
                    result = result.Replace("{effectSec}", modifierConfig.damageModifier[0].valueA.ToString());
                    result = result.Replace("{effectSec%}", Mathf.RoundToInt( modifierConfig.damageModifier[0].valueA * 0.1f ).ToString() + "%");
                    result = result.Replace("{effectSecB}", modifierConfig.damageModifier[0].valueB.ToString());
                    result = result.Replace("{effectSecB%}", Mathf.RoundToInt( modifierConfig.damageModifier[0].valueB * 0.1f ).ToString() + "%");
                }
                // 1-based 多词条下标（{effectSec1}/{effectSec2}… 及 % 变体），与主槽 {effect1…} 同源
                result = ReplaceDmoIndexPlaceholders(result, modifierConfig, "Sec");
            } else if ( skillSelectionData?.skillDataSec.TemplateType == SkillSelectionTemplate.CastBuffSkill )
            {
                var buffConfig = FsBuffCasterConfig.Parse(skillSelectionData.skillDataSec.effectConfig);
                if ( buffConfig.buffCasters.Length > 0 )
                {
                    result = result.Replace("{effectSecA}", buffConfig.buffCasters[0].Modifier.ValueA.ToString());
                    result = result.Replace("{effectSecA%}", Mathf.RoundToInt( buffConfig.buffCasters[0].Modifier.ValueA * 0.1f ).ToString() + "%");
                    result = result.Replace("{effectSecB}", buffConfig.buffCasters[0].Modifier.ValueB.ToString());
                    result = result.Replace("{effectSecB%}", Mathf.RoundToInt( buffConfig.buffCasters[0].Modifier.ValueB * 0.1f ).ToString() + "%");
                }
                
            } else if (skillSelectionData?.skillDataSec.TemplateType == SkillSelectionTemplate.NewSkill)
            {
                // NewSkill: 直接使用 skillRef 作为 skillKey
                var skillKey = skillSelectionData.skillDataSec.skillRef;
                var skillData = battle.DataService.GetSkillParameterData(skillKey);
                if (skillData != null)
                {
                    result = result.Replace("{skillSec}", skillData.Name);
                    result = result.Replace("{skilldescSec}", GetSkillTranslatedDesc(skillData, descMode));
                }
                else
                {
                    result = result.Replace("{skillSec}", GetSkillNameByKey(skillKey));
                    result = result.Replace("{skilldescSec}", GetSkillTranslatedDescByKey(skillKey, descMode));
                }
            }
            else if (skillSelectionData?.skillDataSec.TemplateType == SkillSelectionTemplate.NewSkillGroup)
            {
                // NewSkillGroup: 通过 GroupKey 解析获取实际 skillKey
                var groupKey = skillSelectionData.skillDataSec.skillRef;
                if (!string.IsNullOrEmpty(groupKey))
                {
                    var skillKey = TryResolveSkillKeyForDesc(battle, groupKey, heroId, star);
                    var skillData = battle.DataService.GetSkillParameterData(skillKey);
                    if (skillData != null)
                    {
                        result = result.Replace("{skillSec}", skillData.Name);
                        result = result.Replace("{skilldescSec}", GetSkillTranslatedDesc(skillData, descMode));
                    }
                }
            }
            else if (skillSelectionData?.skillDataSec.TemplateType == SkillSelectionTemplate.PropertySkill
                     || skillSelectionData?.skillDataSec.TemplateType == SkillSelectionTemplate.TeamPropertySkill
                     || skillSelectionData?.skillDataSec.TemplateType == SkillSelectionTemplate.TeamPropertyUpgrade)
            {
                // 次选择项 PMO：无下标 = 第 1 条（{effectSec} / {effectSec%} / {propSec}），
                // 多词条一律用 1-based 数字下标（{propSec1} / {effectSec1} / {effectSec1%}…），不设 A/B 别名。
                // （effectConfig 为空时跳过：FsUnitPropertyModifyConfig.Parse 对空串不容错）
                var secEffectConfig = skillSelectionData.skillDataSec.effectConfig;
                if (!string.IsNullOrEmpty(secEffectConfig))
                {
                    var secPmoConfig = FsUnitPropertyModifyConfig.Parse(secEffectConfig);
                    result = ReplacePmoSecValuePlaceholders(result, secPmoConfig, descMode);
                    result = ReplacePmoIndexPlaceholders(result, secPmoConfig, "Sec", descMode);
                }
            }

            // {name} 最后统一替换：覆盖最外层 desc 与嵌套展开的 skilldesc/buffdesc 等文本。
            // 全队哨兵 → "全队"；无单位上下文 → 保留 {name} 原样。
            if (!string.IsNullOrEmpty(unitName) && result.Contains("{name}"))
                result = result.Replace("{name}", unitName);

            // 【调试】最终结果 + 残留占位符检测
            var leftover = ExtractPlaceholderTokens(result);
            string nameNote = "";
            if (leftover.Contains("name"))
            {
                leftover.Remove("name");
                nameNote = string.IsNullOrEmpty(unitName)
                    ? " (+ {name} kept: no unit context)"
                    : " (+ {name} kept: should have been replaced)";
            }
            FsBattleLogUnity.Log(battle, $"[ParseDescSkillSelection] 出口: key={skillSelectionKey} 残留占位符=[{string.Join(", ", leftover)}]{nameNote} 最终结果={result}");
            //
            // 出口残留检测：{name} 无单位上下文时属预期保留。
            // 检测逻辑见 ExtractPlaceholderTokens（完整 token 提取）。
            // 白名单前缀匹配已废弃，避免新增占位符漏检。 旧的白名单前缀匹配（"{name}", "{skill}", …）已删除，改为 token 提取。

            return result;
        }

        /// <summary>花括号占位符 token 提取（`{...}`，不含花括号）。</summary>
        private static readonly Regex OuterPlaceholderTokenRegex = new Regex(@"\{[^{}]*\}");

        /// <summary>
        /// Selection 外层**禁止**直接书写的 Buff 家族占位符：
        /// {buf} / {buffname} / {buffdesc} / {buffcastrate} 及其 B、Sec、% 变体。
        /// 注意 {buff}（TeamPropertyUpgrade 的历史属性名别名）**不属于**此类，见 §3.4。
        /// </summary>
        private static readonly Regex[] IllegalOuterBuffTokenRegexes =
        {
            new Regex(@"^\{buf(?<suffix>B|Sec)?%?\}$"),
            new Regex(@"^\{buffname(?<suffix>B|Sec)?\}$"),
            new Regex(@"^\{buffdesc(?<suffix>B|Sec)?\}$"),
            new Regex(@"^\{buffcastrate(?<suffix>B|Sec)?%?\}$"),
        };

        /// <summary>
        /// 提取一段文本中的全部花括号 token，返回去掉花括号后的名字（如 "buffname"）。
        /// 用于残留检测与非法占位符诊断，避免白名单漏检新占位符。
        /// </summary>
        static private List<string> ExtractPlaceholderTokens(string text)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(text)) return list;

            foreach (Match m in OuterPlaceholderTokenRegex.Matches(text))
            {
                list.Add(m.Value.Substring(1, m.Value.Length - 2));
            }
            return list;
        }

        /// <summary>
        /// 诊断：Selection 行自身模板（Desc / BriefDesc / overrideDesc）中**非法**的 Buff 家族占位符。
        /// 外层不支持 Buff 占位符（Buff 只能经 {skilldesc}/{skilldescSec} 引用技能描述间接展开），
        /// 命中即报告**完整 token** + Selection Key + 来源，token 保持原样由出口残留检测再次报出。
        /// </summary>
        static private void WarnIllegalOuterBuffPlaceholders(FsBattleLogic battle, string skillSelectionKey, string desc, string descSource)
        {
            if (string.IsNullOrEmpty(desc)) return;

            string source = string.IsNullOrWhiteSpace(descSource) ? "Selection.Desc" : descSource;
            var reported = new List<string>();
            foreach (var token in ExtractPlaceholderTokens(desc))
            {
                bool illegal = false;
                foreach (var regex in IllegalOuterBuffTokenRegexes)
                {
                    if (regex.IsMatch("{" + token + "}")) { illegal = true; break; }
                }
                if (illegal && !reported.Contains(token)) reported.Add(token);
            }

            if (reported.Count > 0)
            {
                UnityEngine.Debug.LogWarning($"[ParseDescSkillSelection] 非法外层 Buff 占位符: key={skillSelectionKey} source={source} " +
                    $"tokens=[{string.Join(", ", reported.Select(t => "{" + t + "}"))}] —— " +
                    "Selection 外层不支持 Buff 占位符，请改为经 {skilldesc}/{skilldescSec} 引用技能描述间接展开");
            }
        }

        /// <summary>
        /// 技能/职业选择完成的 BCU 统一文案：{name}获得了技能{skillname}
        /// name=英雄名，全队获得时用 BattleText.TeamGainName("全队")；
        /// skillname=真实技能名（NewSkill/NewSkillGroup 解析），其余模板回退 ssData.name；技能名不加【】。
        /// </summary>
        static public string ParseSkillGainDesc(FsBattleLogic battle, string characterId, string skillSelectionKey)
        {
            if (string.IsNullOrEmpty(skillSelectionKey)) return "";
            var ssData = battle.DataService.GetSkillSelectionData(skillSelectionKey);
            if (ssData == null) return "";

            // skillname：NewSkill/NewSkillGroup 解析真实技能名，其余模板用选择项名
            string skillName = ssData.name ?? "";
            var templateType = ssData.skillData.TemplateType;
            if (templateType == SkillSelectionTemplate.NewSkill)
            {
                var skillData = battle.DataService.GetSkillParameterData(ssData.skillData.skillRef);
                if (skillData != null) skillName = skillData.Name;
            }
            else if (templateType == SkillSelectionTemplate.NewSkillGroup)
            {
                var unitLogic = string.IsNullOrEmpty(characterId) ? null : battle.EntityService.GetUnitById(characterId);
                int heroId = unitLogic != null ? unitLogic.HeroId : 0;
                int star = unitLogic != null ? unitLogic.Property.Get(FsUnitPropertyType.Star) : 0;
                var skillKey = TryResolveSkillKeyForDesc(battle, ssData.skillData.skillRef, heroId, star);
                var skillData = battle.DataService.GetSkillParameterData(skillKey);
                if (skillData != null) skillName = skillData.Name;
            }

            // name：全队判定（以 SkillSelectionData 的 affectRange / SSType 为准，兼容 sentinel）
            bool isWholeTeam =
                SkillSelectionData.AllPlayer.Equals(characterId) || SkillSelectionData.Team.Equals(characterId)
                || ssData.affectRange == SkillSelectionAffectRange.AllFriendUnit
                || ssData.SSType == SkillSelectionType.AllUnitSkill
                || ssData.SSType == SkillSelectionType.ClassSelection;
            string displayName;
            if (isWholeTeam)
            {
                displayName = Cfg.Ins.Battle.BattleText.TeamGainName;
            }
            else
            {
                var unitData = string.IsNullOrEmpty(characterId) ? null : battle.P10DataService.DataService.GeUnitTypeData(characterId);
                displayName = unitData?.Name ?? "";
            }

            return Cfg.Ins.Battle.BattleText.DefaultSkillTips
                .Replace("{name}", displayName)
                .Replace("{skill}", skillName);
        }

        static public string GetStrWithColor( string input , Color color )
        {
            return $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{input}</color>";
        }

        static public string ParseDescITM( string descStr , string rewardGroupId, int randSeed = 0)
        {
            var config = ParseRewardToBattleItemConfig(rewardGroupId, randSeed);
            var itemList = new List<ItemInfo>();
            foreach (var kv in config.items)
            {
                itemList.Add(new ItemInfo { ItemId = kv.Value.itemId, Count = kv.Value.count });
            }
            return ParseDescITM(descStr, itemList);
        }

        /// <summary>
        /// 将 desc 中的 {item} / {item0} / {item1} 替换为实际物品名称和数量
        /// {item} → 所有物品汇总: "Name x Count, Name x Count"
        /// {item0} → 第0个物品的 "Name x Count"
        /// </summary>
        static public string ParseDescITM( string descStr , List<ItemInfo> items)
        {
            if (string.IsNullOrEmpty(descStr) || items == null || items.Count == 0)
                return descStr ?? "";

            var result = descStr;

            // {item} → 汇总所有物品
            var itemResults = new List<string>();
            for (int i = 0; i < items.Count; i++)
            {
                var name = DataUtility.GetCfg.ItemsData.GetName(items[i].ItemId);
                itemResults.Add($"{name} x {items[i].Count}");
            }
            result = result.Replace("{item}", string.Join(",", itemResults));

            // {item0}, {item1}, ... → 单个物品
            for (int i = 0; i < items.Count; i++)
            {
                var name = DataUtility.GetCfg.ItemsData.GetName(items[i].ItemId);
                result = result.Replace($"{{item{i}}}", $"{name} x {items[i].Count}");
            }

            return result;
        }

        /// <summary>
        /// 将 desc 中的 {item} / {item0} / {item1} 替换为实际物品名称和数量
        /// 隐藏物品（IsHidden）替换为 BattleText.HiddenItemName 占位名
        /// 数据源为飞入展示数据（DisplayData），与 ApplyDrop 事件携带的 DisplayData 对齐
        /// </summary>
        static public string ParseDescITM( string descStr , List<ObtainItemDisplayData> display)
        {
            if (string.IsNullOrEmpty(descStr) || display == null || display.Count == 0)
                return descStr ?? "";

            var hiddenName = Cfg.Ins.Battle.BattleText.HiddenItemName;
            var result = descStr;

            // {item} → 汇总所有物品
            var itemResults = new List<string>();
            for (int i = 0; i < display.Count; i++)
            {
                var name = display[i].isHidden
                    ? hiddenName
                    : DataUtility.GetCfg.ItemsData.GetName(display[i].itemData.itemId);
                itemResults.Add($"{name} x {display[i].itemData.count}");
            }
            result = result.Replace("{item}", string.Join(",", itemResults));

            // {item0}, {item1}, ... → 单个物品
            for (int i = 0; i < display.Count; i++)
            {
                var name = display[i].isHidden
                    ? hiddenName
                    : DataUtility.GetCfg.ItemsData.GetName(display[i].itemData.itemId);
                result = result.Replace($"{{item{i}}}", $"{name} x {display[i].itemData.count}");
            }

            return result;
        }

        

        
        static public string ParseDescPMO( string desc, FsUnitPropertyModifyConfig config)
        {
            if (string.IsNullOrEmpty(desc) || config.modifiers == null || config.modifiers.Length == 0)
                return desc ?? "";

            var textSetting = Cfg.Ins.Battle.BattleText;
            var result = desc;

            for (int i = 0; i < config.modifiers.Length; i++)
            {
                var mod = config.modifiers[i];
                var suffix = i == 0 ? "" : i.ToString();

                bool isPct = mod.OpType == NumericOperation.Pct;
                string effectValueStr = isPct
                    ? Mathf.RoundToInt(mod.Value * 0.1f).ToString() + "%"
                    : mod.Value.ToString();

                result = result.Replace($"{{effect{suffix}}}", effectValueStr);
                result = result.Replace($"{{effect{suffix}%}}", Mathf.RoundToInt(mod.Value * 0.1f).ToString() + "%");
                result = result.Replace($"{{prop{suffix}}}", textSetting.GetPropertyNameByType(mod.Property));

                // 字母后缀别名 (A=0, B=1, C=2, D=3)
                if (i < 4)
                {
                    char letter = (char)('A' + i);
                    result = result.Replace($"{{effect{letter}}}", effectValueStr);
                    result = result.Replace($"{{effect{letter}%}}", Mathf.RoundToInt(mod.Value * 0.1f).ToString() + "%");
                    result = result.Replace($"{{prop{letter}}}", textSetting.GetPropertyNameByType(mod.Property));
                }
            }

            return result;
        }


        /// <summary>
        /// 奇遇选项卡专用的紧凑属性描述。
        ///
        /// 不改变 PMO 实际效果，只压缩“物理/法术成对且数值完全相同”的展示：
        /// 物理攻击 + 法术攻击       -> 攻击
        /// 物理防御 + 法术防御       -> 防御
        /// 物理增伤 + 法术增伤       -> 增伤
        /// 物理减伤 + 法术减伤       -> 减伤
        ///
        /// 例如：
        /// 全体物理攻击+5%，法术攻击+5%
        /// -> 全体攻击+5%
        ///
        /// 如果两个属性的 OpType 或 Value 不一致，则保持原始细分显示，
        /// 避免把实际不同的效果错误合并。
        /// </summary>
        static public string ParseDescPMOCompact(string desc, FsUnitPropertyModifyConfig config)
        {
            string result = ParseDescPMO(desc, config);

            if (string.IsNullOrEmpty(result) || config.modifiers == null || config.modifiers.Length < 2)
            {
                return result;
            }

            result = CompactPropertyPair(result,config,FsUnitPropertyType.Attack,FsUnitPropertyType.MagicAttack);
            result = CompactPropertyPair(result,config,FsUnitPropertyType.Defend,FsUnitPropertyType.MagicDefend);
            result = CompactPropertyPair(result,config,FsUnitPropertyType.PhysicsDmgPct,FsUnitPropertyType.MagicDmgPct);
            result = CompactPropertyPair(result,config,FsUnitPropertyType.PhysicsDefPct,FsUnitPropertyType.MagicDefPct);

            return result;
        }

        private static string CompactPropertyPair(string text,FsUnitPropertyModifyConfig config,FsUnitPropertyType firstType,FsUnitPropertyType secondType)
        {
            if (string.IsNullOrEmpty(text) || config.modifiers == null || config.modifiers.Length < 2)
            {
                return text;
            }

            bool hasFirst = false;
            bool hasSecond = false;
            FsUnitPropertyModify first = default;
            FsUnitPropertyModify second = default;

            for (int i = 0; i < config.modifiers.Length; i++)
            {
                var mod = config.modifiers[i];

                if (!hasFirst && mod.Property == firstType)
                {
                    first = mod;
                    hasFirst = true;
                }
                else if (!hasSecond && mod.Property == secondType)
                {
                    second = mod;
                    hasSecond = true;
                }
            }

            if (!hasFirst || !hasSecond)
                return text;

            // 只有完全相同的修改方式和数值才允许合并。
            if (first.OpType != second.OpType || first.Value != second.Value)
                return text;

            var textSetting = Cfg.Ins.Battle.BattleText;
            if (textSetting == null)
                return text;

            string firstName = textSetting.GetPropertyNameByType(first.Property);
            string secondName = textSetting.GetPropertyNameByType(second.Property);

            if (string.IsNullOrEmpty(firstName) || string.IsNullOrEmpty(secondName))
                return text;

            string compactName = GetCommonPropertySuffix(firstName, secondName);
            if (string.IsNullOrEmpty(compactName))
                return text;

            string valueText = first.OpType == NumericOperation.Pct
                ? Mathf.RoundToInt(first.Value * 0.1f).ToString() + "%"
                : first.Value.ToString();

            // 当前 Adventure 文案正数一般由模板写“+”，负数直接由 Value 自带“-”。
            string signedValueText = first.Value > 0
                ? "+" + valueText
                : valueText;

            // 优先处理当前 Adventure 使用的中文逗号格式。
            string[] separators = { "，", ",", "、", " / ", "/" };

            for (int i = 0; i < separators.Length; i++)
            {
                string separator = separators[i];

                string forwardSigned =
                    firstName + signedValueText + separator
                    + secondName + signedValueText;

                string reverseSigned =
                    secondName + signedValueText + separator
                    + firstName + signedValueText;

                string compactSigned = compactName + signedValueText;

                text = text.Replace(forwardSigned, compactSigned);
                text = text.Replace(reverseSigned, compactSigned);

                // 兼容没有在模板中显式写“+”的文本。
                string forwardRaw =
                    firstName + valueText + separator
                    + secondName + valueText;

                string reverseRaw =
                    secondName + valueText + separator
                    + firstName + valueText;

                string compactRaw = compactName + valueText;

                text = text.Replace(forwardRaw, compactRaw);
                text = text.Replace(reverseRaw, compactRaw);
            }

            return text;
        }

        /// <summary>
        /// 取两个本地化属性名的最长公共后缀。
        /// 中文示例：物理攻击 / 法术攻击 -> 攻击。
        /// 英文若配置成 Physical Attack / Magic Attack，也会得到 Attack。
        /// </summary>
        private static string GetCommonPropertySuffix(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
                return string.Empty;

            int ai = a.Length - 1;
            int bi = b.Length - 1;

            while (ai >= 0 && bi >= 0 && a[ai] == b[bi])
            {
                ai--;
                bi--;
            }

            int start = ai + 1;
            if (start >= a.Length)
                return string.Empty;

            return a.Substring(start).Trim();
        }

        /// <summary>
        /// 把 desc 中的效果数值占位符替换为实际数值（1-based，无 0）。
        /// 支持 PMO / DMO / BUF 三类配置，可传部分，default 跳过对应替换。
        /// 占位符约定：
        ///   {effect} / {effect%}       → 第 1 项
        ///   {effect1}~{effect4} / %    → 第 1~4 项（1-based）
        ///   {prop} / {prop1}~{prop4}   → 对应项属性名（PMO）
        ///   {effectA} / {effectB} / %  → 第 1 项 valueA/valueB（DMO，兼容现有约定）
        /// 数值显示：Pct 类型 → Value*0.1f%，否则原值。
        /// </summary>
        static public string ParseEffectDesc(string desc,
            FsUnitPropertyModifyConfig pmo = default,
            FsDamageModifierConfig dmo = default,
            FsBuffCasterConfig buf = default)
        {
            if (string.IsNullOrEmpty(desc))
                return desc ?? "";

            var result = desc;
            // {prop} 占位符才需要 Cfg 属性名翻译，惰性获取便于脱离 Cfg 单独单测数值替换
            var textSetting = desc.IndexOf("{prop", StringComparison.Ordinal) >= 0 ? Cfg.Ins.Battle.BattleText : null;

            // 1) PMO 属性修改
            if (!pmo.IsNull())
            {
                for (int i = 0; i < pmo.modifiers.Length; i++)
                {
                    var m = pmo.modifiers[i];
                    bool isPct = m.OpType == NumericOperation.Pct;
                    string valStr = isPct ? Mathf.RoundToInt(m.Value * 0.1f).ToString() + "%" : m.Value.ToString();
                    string pctStr = Mathf.RoundToInt(m.Value * 0.1f).ToString() + "%";
                    string propStr = textSetting == null ? "" : textSetting.GetPropertyNameByType(m.Property);

                    if (i == 0)
                    {
                        result = result.Replace("{effect}", valStr);
                        result = result.Replace("{effect%}", pctStr);
                        result = result.Replace("{prop}", propStr);
                    }
                    result = result.Replace($"{{effect{i + 1}}}", valStr);
                    result = result.Replace($"{{effect{i + 1}%}}", pctStr);
                    result = result.Replace($"{{prop{i + 1}}}", propStr);
                }
            }

            // 2) DMO 伤害修改
            if (!dmo.IsNull())
            {
                for (int i = 0; i < dmo.damageModifier.Length; i++)
                {
                    var m = dmo.damageModifier[i];
                    string valStr = m.valueA.ToString();
                    string pctStr = Mathf.RoundToInt(m.valueA * 0.1f).ToString() + "%";

                    if (i == 0)
                    {
                        result = result.Replace("{effect}", valStr);
                        result = result.Replace("{effect%}", pctStr);
                        result = result.Replace("{effectA}", valStr);
                        result = result.Replace("{effectA%}", pctStr);
                        result = result.Replace("{effectB}", m.valueB.ToString());
                        result = result.Replace("{effectB%}", Mathf.RoundToInt(m.valueB * 0.1f).ToString() + "%");
                    }
                    result = result.Replace($"{{effect{i + 1}}}", valStr);
                    result = result.Replace($"{{effect{i + 1}%}}", pctStr);
                }
            }

            // 3) BUF buff 施放
            if (!buf.IsNull())
            {
                for (int i = 0; i < buf.buffCasters.Length; i++)
                {
                    var mod = buf.buffCasters[i].Modifier;
                    string valStr = mod.ValueA.ToString();
                    string pctStr = Mathf.RoundToInt(mod.ValueA * 0.1f).ToString() + "%";

                    if (i == 0)
                    {
                        result = result.Replace("{effect}", valStr);
                        result = result.Replace("{effect%}", pctStr);
                        result = result.Replace("{effectB}", mod.ValueB.ToString());
                        result = result.Replace("{effectB%}", Mathf.RoundToInt(mod.ValueB * 0.1f).ToString() + "%");
                    }
                    result = result.Replace($"{{effect{i + 1}}}", valStr);
                    result = result.Replace($"{{effect{i + 1}%}}", pctStr);
                }
            }

            return result;
        }

        /// <summary>
        /// 从技能数据提取 PMO 属性修改配置（无则 default）
        /// </summary>
        static private FsUnitPropertyModifyConfig GetPropertyModifyConfig(FsBattleSkillParameterData skill)
        {
            if (skill is FsSkillParameterData_Property p) return p.propertyModifyConfig;
            if (skill is FsSkillParameterData_TeamProperty t) return t.propertyModifyConfig;
            if (skill is FsBattleSkillParameterData_DefaultSkill def && def.PassiveData != null)
                return def.PassiveData.PropertyModifyConfig;
            return default;
        }

        /// <summary>
        /// 从技能数据提取 DMO 伤害修改配置（无则 default）
        /// </summary>
        static private FsDamageModifierConfig GetDamageModifierConfig(FsBattleSkillParameterData skill)
        {
            if (skill is FsSkillParameterData_ModifyDamage d) return d.damageModifierConfig;
            if (skill is FsBattleSkillParameterData_DefaultSkill def)
            {
                if (def.PassiveData != null && !def.PassiveData.DamageModifierConfig.IsNull())
                    return def.PassiveData.DamageModifierConfig;
                if (def.BulletData != null && !def.BulletData.DamageModifierCfg.IsNull())
                    return def.BulletData.DamageModifierCfg;
            }
            return default;
        }

        /// <summary>
        /// 从技能数据提取 BUF buff 施放配置（无则 default）
        /// </summary>
        static private FsBuffCasterConfig GetBuffCasterConfig(FsBattleSkillParameterData skill)
        {
            if (skill is FsSkillParameterData_CastBuff cb) return cb.BuffCasterConfig;
            if (skill is FsBattleSkillParameterData_DefaultSkill def)
            {
                if (def.PassiveData != null && !def.PassiveData.BuffCasterConfig.IsNull())
                    return def.PassiveData.BuffCasterConfig;
                if (def.BulletData != null && !def.BulletData.BuffCfg.IsNull())
                    return def.BulletData.BuffCfg;
            }
            return default;
        }

        /// <summary>
        /// 解析单个技能的 Desc：用该技能自身配置解析其中的 effect/prop/num 占位符。
        /// 技能为 null 或 Desc 为空时返回空串。
        /// </summary>
        static public string ParseSkillDesc(FsBattleLogic battle, FsBattleSkillParameterData skillData, int heroId, int star)
        {
            if (skillData == null || string.IsNullOrEmpty(skillData.Desc))
                return "";

            var result = ParseEffectDesc(skillData.Desc,
                GetPropertyModifyConfig(skillData),
                GetDamageModifierConfig(skillData),
                GetBuffCasterConfig(skillData));

            // {num:dig} / {num:dig%} 已移除：写死数值请直接写字面文本。

            return result;
        }

        // ParseBuffDesc 已删除（见规划 §3.1-1）：Selection 不再自行解析 Buff 描述。
        // 原实现（读 BuffData.ConvertedDesc + {num:} 正则）见 SVN 历史 r5168 及规划 §8.1-5。

        #endregion

        #region  LuckyRate

        static public float GetLuckyRate( float baseRate , float luckyBounus , float maxRate , float lucky )
        {
            return GetLuckyRatePower( baseRate , luckyBounus , maxRate , 0.5f , lucky );
        }

        /// <summary>幸运加成原始项（未限幅、未 ×0.001）；幸运 ≤ 0 时返回 0，避免负数幂产生 NaN。</summary>
        static private float GetLuckyBonusRaw( float lucky , float luckyBounus , float power )
        {
            if ( lucky <= 0f ) return 0f;
            return Mathf.Pow( lucky , power ) * luckyBounus;
        }

        static public float GetLuckyRatePower( float baseRate , float luckyBounus , float maxRate , float power, float lucky )
        {
            return Mathf.Clamp( baseRate + GetLuckyBonusRaw( lucky , luckyBounus , power ) , 0 , maxRate ) * 0.001f;
        }

        #endregion

        #region  Mining 
        static public float GetMiningRate( FsBattleLogic battle , BattleRarity rarity )
        {
            var setting = battle.P10DataService.GetBattleSetting();
            var rarityIndex = RarityToIndex(rarity);
            var baseRate = setting.MiningRateBase[rarityIndex];
            var luckBounus = setting.MiningRateLuckBonus[rarityIndex];
            var maxRate = setting.MiningRateMax[rarityIndex];
            var lucky = battle.GetLucky();

            return GetLuckyRate( baseRate , luckBounus , maxRate , lucky );
        }

        static public float GetMiningCrit( FsBattleLogic battle , BattleRarity rarity  )
        {
            var setting = battle.P10DataService.GetBattleSetting();
            var rarityIndex = RarityToIndex(rarity);
            var baseRate = setting.MiningCritBase[rarityIndex];
            var luckBounus = setting.MiningCritLuckBonus[rarityIndex];
            var maxRate = setting.MiningCritMax[rarityIndex];
            var lucky = battle.GetLucky();

            return GetLuckyRate( baseRate , luckBounus , maxRate  , lucky );
        }

        /// <summary>
        /// 获取挖掘概率的幸运加成（未限幅）
        /// </summary>
        static public float GetMiningLuckyBonus( FsBattleLogic battle , BattleRarity rarity )
        {
            var rarityIndex = RarityToIndex(rarity);
            var lucky = battle.GetLucky();
            var luckBounus = battle.P10DataService.GetBattleSetting().MiningRateLuckBonus[rarityIndex];
            return GetLuckyBonusRaw( lucky , luckBounus , 0.5f ) * 0.001f;
        }

        /// <summary>
        /// 获取挖掘暴击率的幸运加成（未限幅）
        /// </summary>
        static public float GetMiningCritLuckyBonus( FsBattleLogic battle , BattleRarity rarity )
        {
            var rarityIndex = RarityToIndex(rarity);
            var lucky = battle.GetLucky();
            var luckBounus = battle.P10DataService.GetBattleSetting().MiningCritLuckBonus[rarityIndex];
            return GetLuckyBonusRaw( lucky , luckBounus , 0.5f ) * 0.001f;
        }

        /// <summary>
        /// 挖矿奖励组默认值（MapLevel.MiningReward / MiningCritReward 已废弃并将删除列）。
        /// 取值依据：全表只有 (1001,1002) 一种非零组合，且 P10BattleMiningReward 只有 1001/1002 两行
        /// （1001=常规挖掘奖励、1002=暴击挖掘奖励）。详见 Docs/leveldesign/MapLevel删列改造清单.md §3.5。
        /// </summary>
        public const int DefaultMiningRewardGroup = 1001;

        /// <summary>挖矿暴击奖励组默认值（见 <see cref="DefaultMiningRewardGroup"/>）。</summary>
        public const int DefaultMiningCritRewardGroup = 1002;

        /// <summary>
        /// 由奖励组 id 反推该用普通组还是暴击组；传入 &lt;=0 时回落到默认值。
        /// 事件挖矿传 Mining 表的 MiningReward / MiningCritReward。
        /// </summary>
        public static int NormalizeMiningRewardGroup(int rewardGroupIndex, bool isCrit)
        {
            if (rewardGroupIndex > 0)
                return rewardGroupIndex;

            return isCrit ? DefaultMiningCritRewardGroup : DefaultMiningRewardGroup;
        }

        /// <summary>
        /// 从 MiningRewardData 的指定稀有度物品列表中做加权随机抽取。
        /// </summary>
        /// <param name="rewardGroupIndex">奖励组 id（P10BattleMiningReward.Id）；&lt;=0 时回落默认组</param>
        public static FsBattleItem WeightedPickMiningItem(FsBattleLogic battle, int rewardGroupIndex, BattleRarity rarity, bool isCrit, System.Random random)
        {
            rewardGroupIndex = NormalizeMiningRewardGroup(rewardGroupIndex, isCrit);
            if (rewardGroupIndex <= 0) return default;

            var miningReward = battle.DataService.GetMiningRewardData(rewardGroupIndex);
            if (miningReward == null)
            {
                UnityEngine.Debug.LogWarning($"[P10Ext] 挖矿奖励组 {rewardGroupIndex} 查不到 MiningRewardData（isCrit={isCrit}），本次不产物品");
                return default;
            }

            var items = miningReward.GetItemListByRarity(rarity);
            if (items == null || items.Count == 0) return default;

            int totalWeight = 0;
            foreach (var item in items) totalWeight += item.Weight;
            if (totalWeight <= 0) return items[0].Item;

            int roll = random.Next(0, totalWeight);
            int accumulated = 0;
            foreach (var item in items)
            {
                accumulated += item.Weight;
                if (roll < accumulated)
                    return item.Item;
            }

            return items[^1].Item;
        }

        public static FsBattleMiningRewardData Parse2BattleMiningRewardData(this DRP10BattleMiningReward cfg)
        {
            var data = new FsBattleMiningRewardData();
            if (cfg == null)
                return data;

            data.Id = cfg.Id;

            data.RarityItemList = new List<FsWeightedItem>[(int)BattleRarity.Mythic];
            for (int i = 0; i < (int)BattleRarity.Mythic; i++)
            {
                data.RarityItemList[i] = new List<FsWeightedItem>();
            }

            // 按稀有度（1~6）分别解析 RewardLv1 ~ RewardLv6，格式: ItemId#Count#Weight
            for (int rarity = 1; rarity <= (int)BattleRarity.Mythic; rarity++)
            {
                string rewardStr = cfg.GetRewardLv(rarity);
                if (string.IsNullOrEmpty(rewardStr))
                    continue;

                string[] items = P10ConfigUtils.Split2ConfigArray(rewardStr);
                foreach (var itemStr in items)
                {
                    if (string.IsNullOrEmpty(itemStr))
                        continue;
                    var parts = itemStr.Split('#');
                    if (parts.Length < 3)
                        continue;
                    int itemId = int.Parse(parts[0]);
                    int count = int.Parse(parts[1]);
                    int weight = int.Parse(parts[2]);
                    var battleItem = new FsBattleItem(itemId, count);
                    var weightedItem = new FsWeightedItem { Item = battleItem, Weight = weight };
                    data.RarityItemList[rarity - 1].Add(weightedItem);
                }
            }

            return data;
        }

        #endregion

        #region LuckyUpgrade

        public static float GetClickGambleLuckyRate(FsBattleLogic battle)
        {
            var setting = battle.P10DataService.GetBattleSetting();
            var lucky = battle.GetLucky();
            return GetLuckyRatePower(
                setting.ClickGambleLuckyBase,
                setting.ClickGambleLuckyBouncs,
                setting.ClickGambleLuckyMaxRate,
                1.0f,
                lucky
            );
        }

        /// <summary>
        /// 幸运升级概率。
        /// - ignoreMaxRate=false（默认）：按 LuckyUpgradeMaxRate 夹取，面板/非主线使用；
        /// - ignoreMaxRate=true：忽略上限（主线实际 roll 使用），最终仍由调用方 Clamp01 到 100%。
        /// </summary>
        public static float GetLuckyUpgradeRate( FsBattleLogic battle , int upgradeLevel , bool ignoreMaxRate = false )
        {
            var setting = battle.P10DataService.GetBattleSetting();
            var upgradeIndex = Mathf.Clamp( upgradeLevel - 1 , 0 , setting.LuckyUpgradeBase.Length - 1);
            var baseRate = setting.LuckyUpgradeBase[upgradeIndex];
            var luckBounus = setting.LuckyUpgradeLuckyBonus[upgradeIndex];
            var maxRate = setting.LuckyUpgradeMaxRate[upgradeIndex];
            var power = setting.LuckyUpgradePower[upgradeIndex];
            var lucky = battle.GetLucky();

            // 幸运 <= 0：幸运升级概率恒为 0（面板同样显示 0）。
            // 同时避免负幸运进入 Mathf.Pow(负数, 小数指数) 产生 NaN。
            if (lucky <= 0) return 0f;

            var effectiveMaxRate = ignoreMaxRate ? float.MaxValue : maxRate;
            return GetLuckyRatePower( baseRate , luckBounus , effectiveMaxRate , power, lucky );
        }

        /// <summary>
        /// 幸运升级在该模式下是否允许生成（**白名单**，命中 <see cref="P10BattleSetting.LuckyUpgradeAllowUpgradeModes"/>）。
        /// Default / Exp / Stat 三条链路共用；不允许时 <see cref="GetUpgradeOption"/> 返回全 0。
        /// （setting 取不到时按"允许"处理，保持未配置时的历史行为。）
        /// </summary>
        public static bool IsLuckyUpgradeAllowedForUpgradeMode(FsBattleLogic battle, P10UpgradeMode upgradeMode)
        {
            var setting = battle?.P10DataService?.GetBattleSetting();
            if (setting == null) return true;

            return ContainsUpgradeMode(setting.LuckyUpgradeAllowUpgradeModes, upgradeMode);
        }

        /// <summary>模式白名单命中判定（null / 空列表 = 全不命中）</summary>
        private static bool ContainsUpgradeMode(P10UpgradeMode[] allowModes, P10UpgradeMode upgradeMode)
        {
            if (allowModes == null || allowModes.Length == 0) return false;

            for (int i = 0; i < allowModes.Length; i++)
            {
                if (allowModes[i] == upgradeMode) return true;
            }
            return false;
        }

        /// <summary>
        /// 解析幸运升级的两个上限（2026-11-25 新增团队属性 84/85 接入点）：
        /// - maxOptionCount = clamp(基础值 + 84 加成, 0, optionCount)：本轮最多几个选项位吃幸运
        ///   （0 = 不生成，保持表配 LuckyUpgradeMaxOptionCount=0 关闭幸运的既有语义）；
        /// - maxLevel       = clamp(基础值 + 85 加成, 0, 6)：单选项位最多 +几级（6 = 概率数组长度；
        ///   0 = 不掷骰，保持表配 LuckyUpgradeMaxLevel=0 关闭幸运的既有语义）。
        /// 基础值来自 P10BattleSetting（LuckyUpgradeMaxOptionCount / LuckyUpgradeMaxLevel），
        /// 加成来自 GlobalDynamicService（卡入账，PMO 84/85）。纯函数，便于单测。
        /// </summary>
        public static (int maxOptionCount, int maxLevel) ResolveLuckyUpgradeCaps(
            int baseMaxOptionCount, int baseMaxLevel, int optionCountBonus, int maxLevelBonus, int optionCount)
        {
            int resolvedOptionCount = Mathf.Clamp(baseMaxOptionCount + optionCountBonus, 0, Mathf.Max(0, optionCount));
            // maxLevel 上限 = 6（LuckyUpgradeBase 等概率数组长度）；optionCount 上限由发牌张数决定
            int resolvedMaxLevel = Mathf.Clamp(baseMaxLevel + maxLevelBonus, 0, 6);
            return (resolvedOptionCount, resolvedMaxLevel);
        }

        /// <summary>
        /// 幸运升级（Lucky Upgrade）选项：按幸运值先抽「本次有几个选项升级」，再随机分配到不同选项槽。
        /// 规则（2026-11-29）：
        /// - 可升级 maxOptionCount 个 → 独立抽 maxOptionCount 次（失败也照抽）；
        /// - 每次先用 p1 判定是否升级；成功后按 p2、p3… 链式继续抽，失败即停在当前等级；
        /// - 抽出的等级集合均匀无放回地随机分配给 optionCount 个槽位；
        /// - 不再「每个槽各自 roll + 高等级优先 + 截断 + 洗牌」。
        /// upgradeMode 用于**允许列表**判定：未命中 <see cref="P10BattleSetting.LuckyUpgradeAllowUpgradeModes"/> 时
        /// 直接返回全 0（长度为 optionCount，保证下游 luckUpgrade.Length == SelectCount 的校验仍成立）。
        /// 上限口径：基础值（表配）+ 团队属性加成（84 可作用选项数 / 85 单位最大升等级，见 ResolveLuckyUpgradeCaps）。
        /// </summary>
        public static List<int> GetUpgradeOption(FsBattleLogic battle, BattleRarity rarity, int randSeed, P10UpgradeMode upgradeMode)
        {
            var setting = battle.P10DataService.GetBattleSetting();
            var optionCount = Cfg.Ins.Battle.GetSkillSelectionCount();

            // 允许列表：该模式不在白名单内 → 不生成幸运升级（UI 不显示幸运角标，卡面稀有度也不抬升）
            if (!IsLuckyUpgradeAllowedForUpgradeMode(battle, upgradeMode))
            {
                P10Log($"[LuckyUpgrade] 模式={(int)upgradeMode}({upgradeMode}) 不在允许列表内 → 本次幸运升级全 0（rarity={rarity}）");
                return new List<int>(new int[optionCount]);
            }

            // 上限 = 表配基础值 + 团队属性加成（84/85）
            var globalDynamic = battle.GlobalDynamicService;
            int bonusOptionCount = globalDynamic != null ? globalDynamic.GetLuckyUpOptionCount() : 0;
            int bonusMaxLevel = globalDynamic != null ? globalDynamic.GetLuckyUpMaxLevel() : 0;
            var (maxOptionCount, maxLevel) = ResolveLuckyUpgradeCaps(
                setting.LuckyUpgradeMaxOptionCount, setting.LuckyUpgradeMaxLevel,
                bonusOptionCount, bonusMaxLevel, optionCount);

            // 基础品质越高可升等级越少；已是 Mythic 时本轮无法再升
            var clampedMaxLevel = Mathf.Min(maxLevel, (int)BattleRarity.Mythic - (int)rarity);
            if (maxOptionCount <= 0 || clampedMaxLevel <= 0)
                return new List<int>(new int[optionCount]);

            // 逐级概率（level 1 = 每次抽取是否升级；level j = 已升到 j-1 后继续升到 j 的条件概率）
            // 主线：实际 roll 忽略 LuckyUpgradeMaxRate 上限（仍由 Clamp01 夹到 100%）；
            // 其他模式保留上限。面板 DlgLuckyInfo 不传 ignoreMaxRate，始终按“有上限”显示。
            var ignoreMaxRate = IsMainlineBattle(battle);
            var levelRates = new float[clampedMaxLevel];
            for (int level = 1; level <= clampedMaxLevel; level++)
                levelRates[level - 1] = Mathf.Clamp01(GetLuckyUpgradeRate(battle, level, ignoreMaxRate));

            var result = RollLuckyUpgrades(optionCount, maxOptionCount, clampedMaxLevel, levelRates, randSeed);
            return new List<int>(result);
        }

        /// <summary>
        /// 幸运升级抽取（纯函数，便于 EditMode 单测）：
        /// 1) 先独立抽 maxOptionCount 次；每次以 levelRates[0] 判定是否升级；
        /// 2) 成功后按 levelRates[1..maxLevel-1] 链式继续升级，失败即停；
        /// 3) 把抽出的等级均匀无放回地随机分配到 optionCount 个槽位。
        /// </summary>
        public static int[] RollLuckyUpgrades(
            int optionCount, int maxOptionCount, int maxLevel, float[] levelRates, int seed)
        {
            var result = new int[Mathf.Max(0, optionCount)];
            if (optionCount <= 0 || maxLevel <= 0 || levelRates == null || levelRates.Length <= 0)
                return result;

            int rolls = Mathf.Min(maxOptionCount, optionCount);
            if (rolls <= 0) return result;

            int maxLv = Mathf.Min(maxLevel, levelRates.Length);
            float p1 = Mathf.Clamp01(levelRates[0]);
            if (p1 <= 0f) return result;

            var random = new System.Random(seed);

            // 先抽：每次成功得到一个等级（1..maxLv）
            var levels = new List<int>(rolls);
            for (int i = 0; i < rolls; i++)
            {
                if (random.NextDouble() >= p1) continue;

                int lv = 1;
                for (int level = 2; level <= maxLv; level++)
                {
                    if (random.NextDouble() < Mathf.Clamp01(levelRates[level - 1]))
                        lv = level;
                    else
                        break;
                }
                levels.Add(lv);
            }

            // 再随机分配：无放回均匀选槽，保证不会两个幸运位落到同一槽
            var freeSlots = new List<int>(optionCount);
            for (int i = 0; i < optionCount; i++) freeSlots.Add(i);
            for (int i = 0; i < levels.Count && freeSlots.Count > 0; i++)
            {
                int pick = random.Next(freeSlots.Count);
                result[freeSlots[pick]] = levels[i];
                freeSlots.RemoveAt(pick);
            }

            return result;
        }


        #endregion

        #region ThemeColor


        static public Color GetThemeColorMainColor(int id)
        {
            var str = Cfg.Ins.HeroData.GetThemeColorMain(id);
            if (string.IsNullOrEmpty(str))
                return Color.white;
            return ColorUtility.TryParseHtmlString("#" + str.ToUpper().Trim('#'), out Color color) ? color : Color.white;
        }

        static public Color GetThemeColorSubColor(int id)
        {
            var str = Cfg.Ins.HeroData.GetThemeColorSub(id);
            if (string.IsNullOrEmpty(str))
                return Color.white;
            return ColorUtility.TryParseHtmlString("#" + str.ToUpper().Trim('#'), out Color color) ? color : Color.white;
        }

        #endregion

        #region PlaySound 



        /// <summary>
        /// 播放英雄大招声音
        /// </summary>
        /// <param name="heroId">英雄ID</param>
        public static void PlayHeroBattleFinalSkillSound(int heroId)
        {
            PlayHeroSoundInternal(DataUtility.GetCfg.HeroData.GetHeroBattleFinalSkillSound(heroId));
        }

        /// <summary>
        /// 英雄声音播放内部实现
        /// </summary>
        public static void PlayHeroSoundInternal(string heroSoundStr)
        {
            if (string.IsNullOrEmpty(heroSoundStr))
                return;

            var soundIds = heroSoundStr.Split('|').Select(s => s.Trim()).Where(s => !string.IsNullOrEmpty(s)).ToList();
            if (soundIds.Count == 0)
                return;

            // 如果只有一个声音，直接播放
            if (soundIds.Count == 1)
            {
                if (int.TryParse(soundIds[0], out int soundId))
                {
                    GameEntry.Sound.PlayUISound(soundId);
                }
                return;
            }

            // 多个声音随机播放
            var randomIndex = UnityEngine.Random.Range(0, soundIds.Count);
            if (int.TryParse(soundIds[randomIndex], out int selectedSoundId))
            {
                GameEntry.Sound.PlayUISound(selectedSoundId);
            }
        }

        #endregion

        

        /// <summary>
        /// 两阶段事件选择
        /// Stage 1: 从 EventGroupInfo 加权随机选择机制类型
        /// Stage 2: 从对应子表加权随机选择具体事件
        /// </summary>
        /// <param name="mapLevelId">关卡 ID（对应 DRP10BattleEvent.Id）</param>
        /// <param name="randSeed">随机种子</param>
        /// <returns>选择结果列表</returns>
        public static WaveData_P10BattleEvent GetP10BattleEventWave(P10DataService p10DataService, MapLevelID mapLevelID, int waveIndex, int eventGroupId, int randSeed)
        {
            // 获取 DRP10BattleEvent
            var eventConfig = Cfg.Ins.Battle.GetP10BattleEvent(eventGroupId);
            if (eventConfig == null)
            {
                Debug.LogError($"[P10BattleEvent] 未找到 EventGroupId={eventGroupId} 的配置");
                return null;
            }

            // 解析 EventGroupInfo
            var mechanismItems = BattleEventUtility.ParseEventGroupInfo(eventConfig.EventGroupInfo, eventGroupId);
            if (mechanismItems.Count == 0)
            {
                Debug.LogError($"[P10BattleEvent] EventGroupId={eventGroupId} 的 EventGroupInfo 为空或格式错误");
                return null;
            }

            // 当前关卡模式对应的事件作用域（主线=1 / 大世界=2 / 其它不过滤）
            var scope = P10EventScopeUtil.ResolveFromMapLevel(mapLevelID);

            // Stage 1 预过滤：剔除当前模式下该层池没有任何合格事件的按层段；
            // 直接 Id 段（SelectionType=1）是显式接线，始终保留。
            var eligibleMechanisms = FilterMechanismsByScope(p10DataService, mechanismItems, scope);
            if (eligibleMechanisms.Count == 0)
            {
                Debug.LogError($"[P10BattleEvent] EventGroupId={eventGroupId} MapLevelID={mapLevelID.Value} 在当前作用域={scope} 下没有任何可用机制段（EventGroupInfo={eventConfig.EventGroupInfo}）");
                return null;
            }

            // Stage 1: 加权随机选择机制
            var selectedMechanism = BattleEventUtility.WeightedRandomSelectP10(eligibleMechanisms, randSeed);
            if (selectedMechanism == null)
            {
                Debug.LogError($"[P10BattleEvent] Stage1 加权随机失败");
                return null;
            }

            // Stage 2: 指定 ID 直接读取；按层分支保留原有抽取与随机种子。
            var selectedEventId = selectedMechanism.Value.SelectionType == 1
                ? new BattleWaveEventID(selectedMechanism.Value.EventId)
                : p10DataService.DataService.SelectP10BattleEventSubItem(
                selectedMechanism.Value.MechanismType,
                selectedMechanism.Value.EventLayerId,
                randSeed,
                scope);

            if (!selectedEventId.IsValid)
            {
                Debug.LogError($"[P10BattleEvent] EventGroupId={eventGroupId} Stage2 选择失败: MechanismType={selectedMechanism.Value.MechanismType}, Type={selectedMechanism.Value.SelectionType}, EventLayerId={selectedMechanism.Value.EventLayerId}, EventID={selectedEventId}, Scope={scope}");
                return null;
            }

            var eventData = p10DataService.DataService.GetP10BattleEventData(selectedMechanism.Value.MechanismType, selectedEventId);
            if (eventData == null && selectedMechanism.Value.SelectionType == 1)
            {
                Debug.LogError($"[P10BattleEvent] EventGroupId={eventGroupId} 指定事件不存在: MechanismType={selectedMechanism.Value.MechanismType}, EventID={selectedEventId}");
                return null;
            }

            int eventLayerId = eventData != null ? eventData.EventLayerId : selectedMechanism.Value.EventLayerId;
            var waveData = WaveData_P10BattleEvent.Create(mapLevelID, waveIndex, selectedMechanism.Value.MechanismType, selectedEventId, eventLayerId, randSeed);
            waveData.EventScope = scope;
            // 事件组开关：「显示稀有度升级按钮」（0=强制关 1=自动 2=强制开），建波时固化。
            waveData.EventGroupId = eventGroupId;
            waveData.DisplayRarityMode = eventConfig.DisplayRarity;

            // 填充 ButtonDesc / ButtonRunning（从事件数据中读取）
            if (eventData != null)
            {
                waveData.ButtonDesc = eventData.ButtonDesc;
                waveData.ButtonRunning = eventData.ButtonRunning;
            }

            return waveData;
        }

        /// <summary>
        /// Stage 1 作用域预过滤：按层抽的机制段，若该层在当前作用域下没有任何
        /// EventWeight&gt;0 且 EventScope 合格的事件，则从机制池中剔除；
        /// 直接 Id 段（SelectionType=1）始终保留。
        /// </summary>
        private static List<BattleEventUtility.P10BattleEventMechanismItem> FilterMechanismsByScope(
            P10DataService p10DataService, List<BattleEventUtility.P10BattleEventMechanismItem> items, P10EventScope scope)
        {
            if (items == null || items.Count == 0)
                return items;
            // 不控制模式（挑战/爬塔等）保持旧行为，不做预过滤
            if (scope == P10EventScope.Any)
                return items;

            var result = new List<BattleEventUtility.P10BattleEventMechanismItem>(items.Count);
            foreach (var item in items)
            {
                if (item.SelectionType == 1)
                {
                    result.Add(item);
                    continue;
                }

                var pool = p10DataService?.DataService?.GetP10BattleEventLayerItems(item.MechanismType, item.EventLayerId);
                if (pool == null || pool.Count == 0)
                {
                    Debug.LogWarning($"[P10BattleEvent] 机制 {item.MechanismType} 层 {item.EventLayerId} 没有事件行，已从当前作用域={scope} 的机制池剔除");
                    continue;
                }

                bool hasEligible = false;
                foreach (var row in pool)
                {
                    if (row.EventWeight <= 0)
                        continue;
                    if (!P10EventScopeUtil.IsEligible(row.EventScope, scope))
                        continue;
                    hasEligible = true;
                    break;
                }

                if (hasEligible)
                    result.Add(item);
                else
                    Debug.LogWarning($"[P10BattleEvent] 机制 {item.MechanismType} 层 {item.EventLayerId} 在当前作用域={scope} 下没有合格事件，已剔除该机制段");
            }
            return result;
        }
    }
}
