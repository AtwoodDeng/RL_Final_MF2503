using System;
using System.Collections.Generic;
using System.Linq;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>A saved reward binds a card to one entity; settlement must not substitute another entity.</summary>
    public sealed class P10UltimateUnlockReward : BattleSkillSelectionItem
    {
        public int TargetUnitId { get; }

        internal P10UltimateUnlockReward(FsUnitLogic unit, SkillSelectionData card)
        {
            TargetUnitId = unit.Id;
            characterId = unit.Data.Id;
            SkillSelectionKey = card.Key;
            SkillLogicType = (int)card.LogicType;
            Weight = 1;
        }
    }

    public static partial class P10Ext
    {
        /// <summary>
        /// Read-only complete-pool query, with one reward per role (Data.Id), in ordinal role order.
        /// Ignores rarity, offer history and DDA. Among legal variants chooses ordinal card key,
        /// then lowest entity Id. Any instance already owning an ultimate excludes that role.
        /// </summary>
        public static List<BattleSkillSelectionItem> GetUltimateUnlockCandidates(FsBattleLogic battle)
        {
            var result = new List<BattleSkillSelectionItem>();
            if (battle?.EntityService == null || battle.DataService == null) return result;

            var units = new List<FsUnitLogic>();
            battle.EntityService.CollectAlivePlayerUnits(units);
            var cards = battle.DataService.GetAllSkillSelectionDatas()
                .Where(IsUltimateUnlockCardShape)
                .OrderBy(card => card.Key, StringComparer.Ordinal).ToList();
            var roles = units.Where(unit => IsUltimateUnlockTarget(battle, unit))
                .GroupBy(unit => unit.Data.Id, StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal);
            foreach (var role in roles)
            {
                var instances = role.OrderBy(unit => unit.Id).ToList();
                if (instances.Any(unit => HasUltimateUnlockOwnership(battle, unit))) continue;
                P10UltimateUnlockReward reward = null;
                foreach (var card in cards)
                {
                    if (card.UnitRef != role.Key) continue;
                    foreach (var unit in instances)
                    {
                        if (!IsLegalUltimateUnlockCard(battle, unit, card)) continue;
                        reward = new P10UltimateUnlockReward(unit, card);
                        break;
                    }
                    if (reward != null) break;
                }
                if (reward != null) result.Add(reward);
            }
            return result;
        }

        /// <summary>Pure availability check; does not consume random state or change selection statistics.</summary>
        public static bool HasUltimateUnlockCandidates(FsBattleLogic battle)
        {
            return GetUltimateUnlockCandidates(battle).Count > 0;
        }

        /// <summary>Unsupported/non-ultimate configurations are unavailable.</summary>
        public static bool HasUltimateUnlockCandidates(FsBattleLogic battle, FsSkillObtainConfig config)
        {
            return config != null && config.IsBatchUltimate && HasUltimateUnlockCandidates(battle);
        }

        /// <summary>
        /// Pure deterministic sampling of min(config.Count, available roles), uniformly without replacement.
        /// Requires Personal/BaseSkill/Ultimate and positive Count. Invalid combinations log and return empty.
        /// Caller owns seed isolation and caching; returned items retain the exact selected entity.
        /// </summary>
        public static List<BattleSkillSelectionItem> DrawUltimateUnlockRewards(
            FsBattleLogic battle, FsSkillObtainConfig config, int seed)
        {
            var result = new List<BattleSkillSelectionItem>();
            if (config == null || !config.IsBatchUltimate)
            {
                FsDebug.LogError("[SSEL] DrawUltimateUnlockRewards requires Personal/BaseSkill/Ultimate and positive Count.");
                return result;
            }
            var candidates = GetUltimateUnlockCandidates(battle);
            var random = new Random(seed);
            int count = Math.Min(config.Count, candidates.Count);
            for (int i = 0; i < count; i++)
            {
                int index = random.Next(candidates.Count);
                result.Add(candidates[index]);
                candidates.RemoveAt(index);
            }
            return result;
        }

        /// <summary>
        /// Apply only cached rewards, revalidating each exact target/card against current state.
        /// No redraw or substitution. Returns only applied rewards; repeated submission cannot grant twice.
        /// Each card uses ApplySkillSelection with a singleton, preserving records and gain notifications
        /// without team-host fanout or extra selection-completed events. Caller guards outer costs/settlement.
        /// </summary>
        public static List<BattleSkillSelectionItem> ApplyUltimateUnlockRewards(
            FsBattleLogic battle, IList<BattleSkillSelectionItem> rewards, string resultDesc = "",
            bool describeEachReward = false)
        {
            var applied = new List<BattleSkillSelectionItem>();
            if (battle?.EntityService == null || battle.DataService == null || rewards == null) return applied;
            var rolesApplied = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in rewards)
            {
                var reward = item as P10UltimateUnlockReward;
                if (reward == null)
                {
                    FsDebug.LogWarning("[SSEL] Skip reward: missing saved ultimate target.");
                    continue;
                }
                var live = new List<FsUnitLogic>();
                battle.EntityService.CollectAlivePlayerUnits(live);
                var unit = live.FirstOrDefault(candidate => candidate.Id == reward.TargetUnitId
                    && candidate.Data?.Id == reward.characterId && IsUltimateUnlockTarget(battle, candidate));
                var card = battle.DataService.GetSkillSelectionData(reward.SkillSelectionKey);
                if (unit == null || rolesApplied.Contains(reward.characterId)
                    || live.Any(candidate => candidate.Data?.Id == reward.characterId
                        && IsUltimateUnlockTarget(battle, candidate) && HasUltimateUnlockOwnership(battle, candidate))
                    || !IsLegalUltimateUnlockCard(battle, unit, card))
                {
                    FsDebug.LogWarning($"[SSEL] Skip stale reward: role={reward.characterId}, unit={reward.TargetUnitId}, card={reward.SkillSelectionKey}; target unavailable, owned, or card no longer legal.");
                    continue;
                }
                // Adventure 显示每名实际获奖角色的技能；只给首条成功奖励附加一次旁白。
                // 其他调用者默认仍沿用原来的 ResultDesc 语义。
                string rewardDesc = resultDesc ?? "";
                if (describeEachReward)
                {
                    string gainDesc = ParseSkillGainDesc(battle, reward.characterId, reward.SkillSelectionKey);
                    rewardDesc = applied.Count == 0 && !string.IsNullOrEmpty(resultDesc)
                        ? resultDesc + "\n" + gainDesc
                        : gainDesc;
                }
                ApplySkillSelection(battle, new List<FsUnitLogic> { unit }, reward.SkillSelectionKey, rewardDesc);
                rolesApplied.Add(reward.characterId);
                applied.Add(reward);
                P10Log($"[SSEL] Ultimate granted: role={reward.characterId}, unit={reward.TargetUnitId}, card={reward.SkillSelectionKey}");
            }
            P10Log($"[SSEL] Ultimate settlement: requested={rewards.Count}, applied={applied.Count}");
            return applied;
        }

        /// <summary>
        /// 团队批量：从当前可用的阵营技能池中随机抽取 min(数量, 候选) 张**不同**卡，
        /// 按卡面 SelectWeight 加权、不放回；纯确定性（只看传入 seed + 当前状态）。
        /// 与旧单张团队分支同样排除「一次性技能获得」模板卡，避免批量内再套一层批量。
        /// </summary>
        public static List<BattleSkillSelectionItem> DrawTeamSkillObtainRewards(
            FsBattleLogic battle, FsSkillObtainConfig config, int seed)
        {
            var result = new List<BattleSkillSelectionItem>();
            if (battle == null || config == null || !config.IsBatchTeam)
            {
                FsDebug.LogError("[SSEL] DrawTeamSkillObtainRewards requires Team/positive Count and no skill filter.");
                return result;
            }

            var candidates = GetSkillObtainCandidates(battle, config, 0, seed, -1);
            if (candidates == null || candidates.Count == 0)
            {
                FsDebug.LogWarning($"[SSEL] 团队批量无候选: ClassType={config.Category}, seed={seed}");
                return result;
            }

            // 一次性奖励卡（tmpl_skill_obtain）需要自己的内层预抽结果；团队批量暂不支持嵌套批量，直接剔除。
            int removed = candidates.RemoveAll(item =>
            {
                var card = battle.DataService.GetSkillSelectionData(item.SkillSelectionKey);
                if (!HasClassSkillObtainSlot(card)) return false;
                P10Log($"[SSEL] 团队批量跳过一次性奖励卡: {item.SkillSelectionKey}");
                return true;
            });
            if (removed > 0 && candidates.Count == 0)
            {
                FsDebug.LogWarning($"[SSEL] 团队批量候选全为一次性奖励卡，已全部剔除: seed={seed}");
                return result;
            }

            var random = new System.Random(seed);
            int count = Math.Min(config.Count, candidates.Count);
            for (int i = 0; i < count; i++)
            {
                var pick = PickSkillObtainItemByWeight(candidates, random);
                if (pick == null) break;
                result.Add(pick);
                candidates.Remove(pick);
            }

            P10Log($"[SSEL] 团队批量预抽: category={config.Category}(0=不限), 请求={config.Count}, 实际={result.Count}, " +
                $"seed={seed}, keys=[{string.Join(",", result.Select(x => x.SkillSelectionKey))}]");
            return result;
        }

        /// <summary>
        /// 团队批量结算：把预抽到的阵营技能逐张发给全体存活玩家。
        /// 不重抽、不补位；目标失效/已拥有时跳过并在返回列表中剔除，保证展示 = 实际生效。
        /// </summary>
        public static List<BattleSkillSelectionItem> ApplyTeamSkillObtainRewards(
            FsBattleLogic battle, IList<BattleSkillSelectionItem> rewards, string resultDesc = "")
        {
            var applied = new List<BattleSkillSelectionItem>();
            if (battle?.EntityService == null || battle.DataService == null || rewards == null) return applied;

            var targets = new List<FsUnitLogic>();
            foreach (var reward in rewards)
            {
                if (reward == null || string.IsNullOrEmpty(reward.SkillSelectionKey)) continue;
                if (battle.GetSelectedSkillKeys().Contains(reward.SkillSelectionKey))
                {
                    FsDebug.LogWarning($"[SSEL] 团队批量跳过已拥有技能: {reward.SkillSelectionKey}");
                    continue;
                }

                targets.Clear();
                battle.EntityService.CollectAlivePlayerUnits(targets);
                if (targets.Count == 0)
                {
                    FsDebug.LogWarning("[SSEL] 团队批量结算时无存活玩家，提前结束");
                    break;
                }

                ApplySkillSelection(battle, targets, reward.SkillSelectionKey, resultDesc ?? string.Empty);
                applied.Add(reward);
                P10Log($"[SSEL] 团队批量发放: key={reward.SkillSelectionKey}, targets={targets.Count}");
            }

            P10Log($"[SSEL] 团队批量结算: requested={rewards.Count}, applied={applied.Count}");
            return applied;
        }

        private static bool IsUltimateUnlockCardShape(SkillSelectionData card)
        {
            return card != null && card.Enable && !string.IsNullOrEmpty(card.Key)
                && !card.IsDefaultKey && card.IsBaseSkill
                && card.SSType == SkillSelectionType.SingleUnitSkill
                && card.affectRange == SkillSelectionAffectRange.Self;
        }

        private static bool IsLegalUltimateUnlockCard(FsBattleLogic battle, FsUnitLogic unit, SkillSelectionData card)
        {
            if (unit == null || !IsUltimateUnlockCardShape(card) || card.UnitRef != unit.Data.Id) return false;
            string skill = card.skillData.TemplateType == SkillSelectionTemplate.NewSkillGroup
                ? battle.DataService.ResolveSkillKeyByGroup(card.skillData.skillRef, unit.HeroId,
                    unit.Property.Get(FsUnitPropertyType.Star))
                : ResolveSkillSelectionSkillKey(battle, unit.Data.Id, card);
            var parameter = string.IsNullOrEmpty(skill) ? null : DataUtility.GetCfg.P10BattleSkillParameterData.Get(skill);
            return parameter != null && (P10BattleSkillType)parameter.SkillType == P10BattleSkillType.Final
                && IsCardLegalForUnit(battle, unit, card, null);
        }

        private static bool HasUltimateUnlockOwnership(FsBattleLogic battle, FsUnitLogic unit)
        {
            return unit.SkillHandler.GetFinalSkill() != null || HasSelectedUltimateForCharacter(battle, unit);
        }

        private static bool IsUltimateUnlockTarget(FsBattleLogic battle, FsUnitLogic unit)
        {
            if (unit?.Data == null || unit.SkillHandler == null || unit.IsRemoved || unit.IsTeamHost
                || !unit.IsFormationUnit || !unit.IsLive() || unit.TeamID != BattleUnitTeam.Player
                || unit.EntityType != FsEntityType.Unit || !P10SkillSourceClassifier.IsHeroId(unit.Data.Id)) return false;

            // Production lineup membership excludes allied event/summon units; editor battles may lack StartData.
            var lineup = battle.StartData?.PlayerTeamUnits;
            return lineup == null || lineup.Count == 0 || lineup.Any(start => start != null
                && start.TypeId == unit.Data.Id && start.positionID.Equals(unit.Data.PositionID));
        }
    }
}
