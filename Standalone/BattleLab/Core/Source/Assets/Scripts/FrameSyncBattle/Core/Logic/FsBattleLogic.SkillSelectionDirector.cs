using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Game.Hotfix;

namespace FrameSyncBattle
{
    [Flags]
    public enum SkillRecommendTag
    {
        None        = 0,
        Damage      = 1 << 0,
        Heal        = 1 << 1,
        Shield      = 1 << 2,
        Defense     = 1 << 3,
        Control     = 1 << 4,
        Aoe         = 1 << 5,
        Single      = 1 << 6,
        Rage        = 1 << 7,
        AttackSpeed = 1 << 8,
        Sustain     = 1 << 9,
        Execute     = 1 << 10,
        RiskReward  = 1 << 11,
    }

    public enum SkillSelectionOfferReason
    {
        Explore = 0,     // 开放/探索位
        Focus = 1,       // 玩家主动投入形成的重点英雄
        Need = 2,        // 当前战局有需求，但不是濒危强制
        EmergencyNeed = 3, // 濒危状态的应急位
        DebugCustom = 4,
        IntroUltimate = 5, // 首轮强制大招：只表达“选英雄”，不作为技能Build方向信号
    }

    public sealed class SkillSelectionHeroRuntimeStat
    {
        public string CharacterId;
        public int OfferCount;
        public int SelectCount;
        public int LastOfferRound = -999;
        public int LastSelectRound = -999;
        public int ConsecutiveNotOfferedRounds;
        public float PreferencePoints;

        // 真正用于技能Build深度的选择次数。
        // NEW（大招/被动解锁）只代表“开启一个能力”，不直接算作Build深入；
        // 只有后续真正拿到强化卡，才增加 BuildPickCount。
        public int BuildPickCount;

        // NEW -> 强化验证节奏：
        // 每次拿到一个新的大招/被动后，至少要再真实投资一次这个英雄，
        // 才重新积极推荐下一个 NEW，避免 NEW -> NEW -> NEW。
        public bool AwaitingNewAbilityValidation;
        public string PendingNewAbilitySkillKey;
        public int PendingNewAbilityRound = -999;
        public int NewAbilityValidationCount;

        // 贝叶斯平滑，避免“出现1次选1次 = 100%”直接碾压所有英雄。
        public float SmoothedPickRate => (SelectCount + 1f) / (OfferCount + 2f);
    }

    public sealed class SkillSelectionNeedContext
    {
        public float TeamHpRate;
        public float MinHpRate;
        public float RecentHpDropRate;
        public int LowHp40Count;
        public int LowHp25Count;
        public int SurvivalPressure; // 0安全 / 1注意 / 2危险 / 3濒危

        public int NextEnemyCount;
        public int MobPressure;      // 0~2，下一战敌人数较多时偏AOE/控制
        public int SinglePressure;   // 0~1，下一战敌人数少时偏单体/斩杀

        // 成长预算：不是按“第几次固定出被动”，而是根据当前战斗进度和已经发生的
        // 技能三选一密度，估算本局还剩多少次真正的技能选择机会。
        public float BattleProgress;
        public int EstimatedTotalSkillChoices;
        public int EstimatedRemainingSkillChoices;

        public override string ToString()
        {
            return $"HP={TeamHpRate:0.00},Min={MinHpRate:0.00},Drop={RecentHpDropRate:0.00}," +
                   $"Low40={LowHp40Count},Low25={LowHp25Count},Survival={SurvivalPressure}," +
                   $"NextEnemy={NextEnemyCount},Mob={MobPressure},Single={SinglePressure}," +
                   $"Progress={BattleProgress:0.00},SkillChoices={EstimatedTotalSkillChoices},Remain={EstimatedRemainingSkillChoices}";
        }
    }

    /// <summary>
    /// 技能三选一运行时“玩家意图 + 战局需求”状态。
    /// 放在 FsBattleLogic partial 内，生命周期天然跟随单局战斗。
    /// </summary>
    public partial class FsBattleLogic
    {
        private readonly Dictionary<string, SkillSelectionHeroRuntimeStat> _skillSelectionHeroStats = new();
        private readonly List<string> _skillSelectionRecentPickedHeroes = new();
        private readonly Dictionary<string, SkillSelectionOfferReason> _lastSkillOfferReasonBySkillKey = new();

        // 技能级曝光记录：用于区分“这个英雄第一次被介绍”与“之前给过但玩家没选”。
        private readonly Dictionary<string, int> _skillSelectionOfferCountBySkillKey = new();

        // 首轮强制大招被选中，只代表英雄偏好，不代表玩家主动选择了大招强化方向。
        private readonly HashSet<string> _skillSelectionIntroPickedSkillKeys = new();

        private int _skillSelectionOfferRound;
        private float _lastSkillSelectionTeamHpRate = -1f;
        private string _lastSkillSelectionOfferSignature = string.Empty;

        public int SkillSelectionOfferRound => _skillSelectionOfferRound;

        public SkillSelectionHeroRuntimeStat GetSkillSelectionHeroStat(string characterId)
        {
            if (string.IsNullOrEmpty(characterId)) return null;

            if (!_skillSelectionHeroStats.TryGetValue(characterId, out var stat))
            {
                stat = new SkillSelectionHeroRuntimeStat { CharacterId = characterId };
                _skillSelectionHeroStats.Add(characterId, stat);
            }
            return stat;
        }

        public IReadOnlyList<string> GetRecentSkillSelectionPickedHeroes()
        {
            return _skillSelectionRecentPickedHeroes;
        }

        /// <summary>某张技能在三选一里真正展示过多少次。</summary>
        public int GetSkillSelectionOfferCount(string skillSelectionKey)
        {
            if (string.IsNullOrEmpty(skillSelectionKey)) return 0;
            return _skillSelectionOfferCountBySkillKey.TryGetValue(skillSelectionKey, out var count) ? count : 0;
        }

        public bool HasSkillSelectionEverBeenOffered(string skillSelectionKey)
        {
            return GetSkillSelectionOfferCount(skillSelectionKey) > 0;
        }

        /// <summary>玩家是否曾经真正选择过这个英雄的任意三选一技能。</summary>
        public bool HasSkillSelectionHeroEverBeenPicked(string characterId)
        {
            var stat = GetSkillSelectionHeroStat(characterId);
            return stat != null && stat.SelectCount > 0;
        }

        /// <summary>该技能是否是首轮强制大招中被玩家选择的“英雄入口”。</summary>
        public bool IsSkillSelectionIntroPick(string skillSelectionKey)
        {
            return !string.IsNullOrEmpty(skillSelectionKey) && _skillSelectionIntroPickedSkillKeys.Contains(skillSelectionKey);
        }

        /// <summary>这个英雄刚拿到一个新的大招/被动，是否还在等待一次真实强化验证。</summary>
        public bool IsSkillSelectionAwaitingNewAbilityValidation(string characterId)
        {
            var stat = GetSkillSelectionHeroStat(characterId);
            return stat != null && stat.AwaitingNewAbilityValidation;
        }

        /// <summary>
        /// 根据本局剩余技能选择预算，粗估这个英雄后续还能被玩家真正投资几次。
        /// 只用于决定“现在是否适合再开一个被动 NEW”，不是硬性主/副核标签。
        /// </summary>
        public int GetEstimatedHeroGrowthBudget(string characterId, SkillSelectionNeedContext context)
        {
            if (context == null || context.EstimatedRemainingSkillChoices <= 0 || string.IsNullOrEmpty(characterId))
                return 0;

            int remaining = context.EstimatedRemainingSkillChoices;
            var stat = GetSkillSelectionHeroStat(characterId);
            if (stat == null) return 0;

            var alive = new List<FsUnitLogic>();
            EntityService.CollectAlivePlayerUnits(alive);
            var aliveIds = alive.Where(u => u != null && u.IsLive()).Select(u => u.Data.Id).Distinct().ToList();
            var focusIds = GetSkillSelectionFocusHeroIds(aliveIds);

            string lastPicked = null;
            if (_skillSelectionRecentPickedHeroes.Count > 0)
                lastPicked = _skillSelectionRecentPickedHeroes[_skillSelectionRecentPickedHeroes.Count - 1];

            float share;
            if (lastPicked == characterId)
            {
                share = 0.48f;
            }
            else if (focusIds.Contains(characterId))
            {
                if (focusIds.Count <= 1) share = 0.45f;
                else if (focusIds.Count == 2) share = 0.34f;
                else if (focusIds.Count == 3) share = 0.27f;
                else share = 0.20f;
            }
            else if (stat.PreferencePoints >= 1.0f)
            {
                share = 0.18f;
            }
            else
            {
                share = 0.10f;
            }

            int budget = Mathf.CeilToInt(remaining * share);
            if (stat.AwaitingNewAbilityValidation && remaining > 0)
                budget = Mathf.Max(1, budget);

            return Mathf.Clamp(budget, 0, remaining);
        }

        /// <summary>
        /// 收束期对“完全没投资过的英雄”降权；对刚拿 NEW 等待验证的英雄加权。
        /// 这样短局会自动收束，长局则保留更多探索空间。
        /// </summary>
        public int GetSkillSelectionStageHeroScoreAdjustment(string characterId, SkillSelectionNeedContext context)
        {
            if (context == null) return 0;
            var stat = GetSkillSelectionHeroStat(characterId);
            if (stat == null) return 0;

            int remain = context.EstimatedRemainingSkillChoices;
            int score = 0;

            if (remain <= 2)
            {
                if (stat.SelectCount <= 0) score -= 120;
                else score += 20;
            }
            else if (remain <= 4)
            {
                if (stat.SelectCount <= 0) score -= 50;
            }
            else if (remain >= 8 && stat.SelectCount <= 0)
            {
                score += 15;
            }

            if (stat.AwaitingNewAbilityValidation)
                score += remain <= 2 ? 60 : 35;

            return score;
        }

        /// <summary>
        /// 玩家意图不是只看SelectCount：
        /// - PreferencePoints：主动选择最重要；应急选择只记少量偏好
        /// - 选择率：同样选2次，2/2 与 2/6 不应相同
        /// - 最近行为：最近还在选，说明意图仍然有效
        /// </summary>
        public int GetSkillSelectionIntentScore(string characterId)
        {
            var stat = GetSkillSelectionHeroStat(characterId);
            if (stat == null) return 0;

            int score = 70;
            score += Mathf.RoundToInt(stat.PreferencePoints * 85f);

            if (stat.OfferCount >= 2)
                score += Mathf.RoundToInt((stat.SmoothedPickRate - 0.33f) * 90f);

            // 最近3次真实选择的递减加成。
            for (int i = _skillSelectionRecentPickedHeroes.Count - 1, rank = 0; i >= 0 && rank < 3; i--, rank++)
            {
                if (_skillSelectionRecentPickedHeroes[i] != characterId) continue;
                score += rank == 0 ? 45 : (rank == 1 ? 25 : 12);
                break;
            }

            return Mathf.Max(1, score);
        }

        /// <summary>
        /// 当前“重点组”：不是主/副标签，而是玩家已经明确投入且仍接近最高偏好的英雄集合。
        /// 这样 2/2/2、3/3/3、4人并列等情况都能自然处理。
        /// </summary>
        public List<string> GetSkillSelectionFocusHeroIds(IEnumerable<string> validCharacterIds)
        {
            var valid = validCharacterIds?.Distinct().ToList() ?? new List<string>();
            if (valid.Count == 0) return new List<string>();

            float maxPref = 0f;
            foreach (var id in valid)
            {
                var stat = GetSkillSelectionHeroStat(id);
                if (stat != null && stat.PreferencePoints > maxPref)
                    maxPref = stat.PreferencePoints;
            }

            // 一次正常主动选择已经是明确正反馈；应急位只有0.35/0.65，不会因此直接进入重点组。
            // 这样 A1 -> B1 后，下一轮能自然形成 A+B+开放位；多人各选1次也会按重点组公平轮换。
            if (maxPref < 1.0f) return new List<string>();

            float threshold = maxPref - 1.0f;
            return valid.Where(id =>
            {
                var stat = GetSkillSelectionHeroStat(id);
                return stat != null && stat.PreferencePoints >= 1.0f && stat.PreferencePoints >= threshold;
            }).ToList();
        }

        public int GetSkillSelectionOfferDebtScore(string characterId)
        {
            var stat = GetSkillSelectionHeroStat(characterId);
            if (stat == null) return 0;
            return Mathf.Clamp(stat.ConsecutiveNotOfferedRounds * 28, 0, 112);
        }

        /// <summary>
        /// 记录这一轮真正展示给玩家的3张卡。
        /// 同一份结果被重复调用时不重复累计。
        /// </summary>
        public void RecordSkillSelectionOffer(
            IList<BattleSkillSelectionItem> items,
            IDictionary<string, SkillSelectionOfferReason> reasonByCharacter = null)
        {
            if (items == null || items.Count == 0) return;

            string signature = string.Join("|", items.Select(x => $"{x.characterId}:{x.SkillSelectionKey}"));
            if (signature == _lastSkillSelectionOfferSignature) return;
            _lastSkillSelectionOfferSignature = signature;

            _skillSelectionOfferRound++;
            _lastSkillOfferReasonBySkillKey.Clear();

            var offeredHeroIds = new HashSet<string>(items
                .Where(x => !string.IsNullOrEmpty(x.characterId) && x.characterId != SkillSelectionData.AllPlayer)
                .Select(x => x.characterId));

            var alive = new List<FsUnitLogic>();
            EntityService.CollectAlivePlayerUnits(alive);
            foreach (var unit in alive)
            {
                var stat = GetSkillSelectionHeroStat(unit.Data.Id);
                if (offeredHeroIds.Contains(unit.Data.Id))
                {
                    stat.OfferCount++;
                    stat.LastOfferRound = _skillSelectionOfferRound;
                    stat.ConsecutiveNotOfferedRounds = 0;
                }
                else
                {
                    stat.ConsecutiveNotOfferedRounds++;
                }
            }

            foreach (var item in items)
            {
                if (string.IsNullOrEmpty(item.SkillSelectionKey)) continue;

                if (_skillSelectionOfferCountBySkillKey.TryGetValue(item.SkillSelectionKey, out var skillOfferCount))
                    _skillSelectionOfferCountBySkillKey[item.SkillSelectionKey] = skillOfferCount + 1;
                else
                    _skillSelectionOfferCountBySkillKey[item.SkillSelectionKey] = 1;

                var reason = SkillSelectionOfferReason.Explore;
                if (!string.IsNullOrEmpty(item.characterId) && reasonByCharacter != null && reasonByCharacter.TryGetValue(item.characterId, out var r))
                    reason = r;
                _lastSkillOfferReasonBySkillKey[item.SkillSelectionKey] = reason;
            }

            // 当前HP作为下一次三选一的“最近掉血”基准。
            var need = BuildSkillSelectionNeedContext(updateSnapshot: false);
            _lastSkillSelectionTeamHpRate = need.TeamHpRate;
        }

        /// <summary>
        /// 在真正取得技能后调用。
        /// 应急位/战局救命位的选择会增加真实投资次数，但只少量增加“长期偏好”，
        /// 防止一次救命治疗被误判为副核。
        /// </summary>
        public void RecordSkillSelectionPicked(string skillSelectionKey)
        {
            if (string.IsNullOrEmpty(skillSelectionKey)) return;

            var ssData = DataService.GetSkillSelectionData(skillSelectionKey);
            if (ssData == null || string.IsNullOrEmpty(ssData.UnitRef)) return;

            var unit = EntityService.FindUnitByCharacterId(ssData.UnitRef);
            if (unit == null || !unit.IsLive()) return;

            // 只有“上一轮真正展示给玩家、且玩家亲手点下”的技能才作为偏好信号。
            // 事件自动赠送 / Debug直接添加 / 其他非三选一来源，不应该污染主副核判断。
            if (!_lastSkillOfferReasonBySkillKey.TryGetValue(skillSelectionKey, out var reason))
                return;

            var stat = GetSkillSelectionHeroStat(ssData.UnitRef);
            stat.SelectCount++;
            stat.LastSelectRound = _skillSelectionOfferRound;

            float preferenceAdd;
            switch (reason)
            {
                case SkillSelectionOfferReason.EmergencyNeed:
                    preferenceAdd = 0.35f;
                    break;
                case SkillSelectionOfferReason.Need:
                    preferenceAdd = 0.65f;
                    break;
                default:
                    preferenceAdd = 1.0f;
                    break;
            }
            stat.PreferencePoints += preferenceAdd;

            if (ssData.IsBaseSkill)
            {
                // NEW（大招/被动解锁）= 开启新能力，不直接算作该技能线的“深入构筑”。
                // 下一次真正拿到这个英雄的非NEW强化后，才算完成一次验证。
                stat.AwaitingNewAbilityValidation = true;
                stat.PendingNewAbilitySkillKey = skillSelectionKey;
                stat.PendingNewAbilityRound = _skillSelectionOfferRound;

                if (reason == SkillSelectionOfferReason.IntroUltimate)
                {
                    // 首轮三张全是大招，玩家只能表达“我想先养这个英雄”。
                    // 不把这次选择当作“大招流”倾向。
                    _skillSelectionIntroPickedSkillKeys.Add(skillSelectionKey);
                }
            }
            else
            {
                stat.BuildPickCount++;

                if (stat.AwaitingNewAbilityValidation)
                {
                    stat.AwaitingNewAbilityValidation = false;
                    stat.PendingNewAbilitySkillKey = null;
                    stat.PendingNewAbilityRound = -999;
                    stat.NewAbilityValidationCount++;
                }
            }

            _skillSelectionRecentPickedHeroes.Add(ssData.UnitRef);
            if (_skillSelectionRecentPickedHeroes.Count > 8)
                _skillSelectionRecentPickedHeroes.RemoveAt(0);
        }

        public SkillSelectionNeedContext BuildSkillSelectionNeedContext(bool updateSnapshot = false)
        {
            var result = new SkillSelectionNeedContext();
            var alive = new List<FsUnitLogic>();
            EntityService.CollectAlivePlayerUnits(alive);

            if (alive.Count > 0)
            {
                long hp = 0;
                long hpMax = 0;
                float minRate = 1f;
                int low40 = 0;
                int low25 = 0;

                foreach (var unit in alive)
                {
                    int max = Mathf.Max(1, unit.HpMax);
                    float rate = Mathf.Clamp01(unit.HpCurrent / (float)max);
                    hp += Mathf.Max(0, unit.HpCurrent);
                    hpMax += max;
                    minRate = Mathf.Min(minRate, rate);
                    if (rate < 0.40f) low40++;
                    if (rate < 0.25f) low25++;
                }

                result.TeamHpRate = hpMax > 0 ? Mathf.Clamp01(hp / (float)hpMax) : 1f;
                result.MinHpRate = minRate;
                result.LowHp40Count = low40;
                result.LowHp25Count = low25;
            }
            else
            {
                result.TeamHpRate = 0f;
                result.MinHpRate = 0f;
            }

            if (_lastSkillSelectionTeamHpRate >= 0f)
                result.RecentHpDropRate = Mathf.Max(0f, _lastSkillSelectionTeamHpRate - result.TeamHpRate);

            // 生存压力：当前低血 + 单点濒死 + 多人低血 + 最近快速掉血共同决定。
            if (result.TeamHpRate < 0.35f || result.LowHp25Count >= 2 || result.MinHpRate < 0.15f || result.RecentHpDropRate >= 0.30f)
                result.SurvivalPressure = 3;
            else if (result.TeamHpRate < 0.55f || result.LowHp40Count >= 2 || result.MinHpRate < 0.30f || result.RecentHpDropRate >= 0.18f)
                result.SurvivalPressure = 2;
            else if (result.TeamHpRate < 0.75f || result.LowHp40Count >= 1 || result.RecentHpDropRate >= 0.10f)
                result.SurvivalPressure = 1;
            else
                result.SurvivalPressure = 0;

            var nextEnemyWave = ProcessorHelper?.GetNearestEnemyWave();
            result.NextEnemyCount = nextEnemyWave?.Enemies?.Count ?? 0;
            result.MobPressure = result.NextEnemyCount >= 5 ? 2 : (result.NextEnemyCount >= 3 ? 1 : 0);
            result.SinglePressure = result.NextEnemyCount > 0 && result.NextEnemyCount <= 2 ? 1 : 0;

            // ---------------- 成长预算 ----------------
            // 不写死“第几次出被动”，而是用 25% 先验密度 + 当前真实技能三选一密度，
            // 动态估算本局还剩多少次技能选择。以后增减波次会自然跟着变化。
            int totalWave = Mathf.Max(0, ProcessorHelper?.TotalWave ?? 0);
            int displayWave = Mathf.Max(0, ProcessorHelper?.DisplayWaveIndex ?? 0);

            if (totalWave > 0)
            {
                result.BattleProgress = Mathf.Clamp01(displayWave / (float)totalWave);

                int currentOfferOrdinal = _skillSelectionOfferRound + 1; // 正在生成的这一轮也算进去
                float priorRate = 0.25f;
                float observedRate = displayWave > 0
                    ? Mathf.Clamp(currentOfferOrdinal / (float)displayWave, 0.05f, 1.0f)
                    : priorRate;

                // 先验只占2份权重，真实选择密度会很快接管。
                // 不把上限卡死在50%，因此以后如果改成“几乎每场战斗都给技能选择”也能适配。
                float evidence = Mathf.Clamp(currentOfferOrdinal, 1, 8);
                float blendedRate = (priorRate * 2f + observedRate * evidence) / (2f + evidence);
                blendedRate = Mathf.Clamp(blendedRate, 0.05f, 1.00f);

                int estimatedTotal = Mathf.RoundToInt(totalWave * blendedRate);
                estimatedTotal = Mathf.Max(currentOfferOrdinal, estimatedTotal);

                result.EstimatedTotalSkillChoices = estimatedTotal;
                result.EstimatedRemainingSkillChoices = Mathf.Max(0, estimatedTotal - currentOfferOrdinal);
            }
            else
            {
                result.BattleProgress = 0f;
                result.EstimatedTotalSkillChoices = Mathf.Max(_skillSelectionOfferRound + 1, 10);
                result.EstimatedRemainingSkillChoices = Mathf.Max(0, result.EstimatedTotalSkillChoices - (_skillSelectionOfferRound + 1));
            }

            if (updateSnapshot)
                _lastSkillSelectionTeamHpRate = result.TeamHpRate;

            return result;
        }
    }

    public static class SkillSelectionDirectorRules
    {
        /// <summary>
        /// 当前表还没有 RecommendTags 字段，因此先提供兼容推断。
        /// 正式版应把这些标签配置进 P10BattleSkillSelection，代码仅保留兜底推断。
        /// </summary>
        public static SkillRecommendTag ResolveTags(SkillSelectionData data)
        {
            if (data == null) return SkillRecommendTag.None;
            string text = $"{data.name} {data.desc}";
            SkillRecommendTag tags = SkillRecommendTag.None;

            if (ContainsAny(text, "治疗", "回复生命", "恢复生命", "生命回复", "受疗")) tags |= SkillRecommendTag.Heal | SkillRecommendTag.Sustain;
            if (ContainsAny(text, "护盾")) tags |= SkillRecommendTag.Shield | SkillRecommendTag.Sustain;
            if (ContainsAny(text, "减伤", "物防", "法防", "防御", "守势", "嘲讽")) tags |= SkillRecommendTag.Defense;
            if (ContainsAny(text, "眩晕", "控制", "冰冻", "沉默", "减速")) tags |= SkillRecommendTag.Control;
            if (ContainsAny(text, "全体", "群体", "弹射", "溅射", "扩散", "范围", "多个敌人")) tags |= SkillRecommendTag.Aoe;
            if (ContainsAny(text, "单体", "斩杀", "后排", "生命低于", "残血")) tags |= SkillRecommendTag.Single;
            if (ContainsAny(text, "斩杀", "残血", "生命低于")) tags |= SkillRecommendTag.Execute;
            if (ContainsAny(text, "怒气", "回怒", "恢复怒气")) tags |= SkillRecommendTag.Rage;
            if (ContainsAny(text, "攻速", "攻击速度")) tags |= SkillRecommendTag.AttackSpeed;
            if (ContainsAny(text, "伤害", "攻击", "暴击", "增伤", "法攻", "物攻")) tags |= SkillRecommendTag.Damage;
            if (ContainsAny(text, "降低自身", "牺牲", "失去", "降低暴击", "降低充能")) tags |= SkillRecommendTag.RiskReward;

            return tags;
        }

        public static int GetNeedMatchScore(SkillSelectionData data, SkillSelectionNeedContext need)
        {
            if (data == null || need == null) return 0;
            var tags = ResolveTags(data);
            int score = 0;

            if (need.SurvivalPressure > 0)
            {
                if ((tags & SkillRecommendTag.Heal) != 0) score += need.SurvivalPressure * 75;
                if ((tags & SkillRecommendTag.Shield) != 0) score += need.SurvivalPressure * 60;
                if ((tags & SkillRecommendTag.Defense) != 0) score += need.SurvivalPressure * 42;
                if ((tags & SkillRecommendTag.Sustain) != 0) score += need.SurvivalPressure * 30;
                if ((tags & SkillRecommendTag.Control) != 0) score += need.SurvivalPressure * 16;
            }
            else
            {
                if ((tags & SkillRecommendTag.Damage) != 0) score += 12;
                if ((tags & SkillRecommendTag.RiskReward) != 0) score += 8;
            }

            if (need.MobPressure > 0)
            {
                if ((tags & SkillRecommendTag.Aoe) != 0) score += need.MobPressure * 60;
                if ((tags & SkillRecommendTag.Control) != 0) score += need.MobPressure * 24;
            }

            if (need.SinglePressure > 0)
            {
                if ((tags & SkillRecommendTag.Single) != 0) score += 45;
                if ((tags & SkillRecommendTag.Execute) != 0) score += 35;
            }

            return score;
        }

        private static bool ContainsAny(string text, params string[] keys)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (var key in keys)
                if (text.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }
    }
}
