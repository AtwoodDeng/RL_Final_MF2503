using Game.Hotfix;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10Ext 分块：Combo 属性卡生成（复用 AutoGen 机制，**不改既有 AutoGen 管线**）。
    ///
    /// 既有 private 成员（GenerateAutoGenSkillCard / BuildAutoGenPropertyPools / ResolveHeroNormalAttackIcon）
    /// 一行不改、也不提升可见性；本文件按同样的 ①~⑧ 步，只用 public 成员重拼一遍。
    /// 与既有 AutoGen 的差别只有两处：
    ///   1) 权重来源可注入（weightOverrides：阵营行 / 职业行；null = 英雄行+默认行）；
    ///   2) 负向池恒空（Combo 语义是「升级」，不允许出现「降低」词条）。
    /// </summary>
    public static partial class P10Ext
    {
        /// <summary>Combo 属性卡 Key 前缀（区别于既有 AutoGenSkill_，便于日志辨识）</summary>
        public const string ComboAutoGenKeyPrefix = "ComboAutoGen_";

        /// <summary>种子偏移（与既有 AutoGen 的 17 / 31 同构，保证同种子可复现）</summary>
        private const int ComboTemplateSeedOffset = 17;
        private const int ComboEntrySeedOffset = 31;

        /// <summary>
        /// 同槽重试次数：与 Stat 的 BuildAutoGenItemsForSingleCharacter 一致，
        /// 用来在正向池/标题撞车时尽量凑齐 3 张不同标题的卡；仍不足则允许同标题不同数值兜底。
        /// </summary>
        private const int ComboPropertyRetryCount = 8;

        /// <summary>
        /// 生成 count 张 Combo 属性卡（AutoGen 机制）。
        /// </summary>
        /// <param name="battle">战斗逻辑</param>
        /// <param name="unit">基准单位：12=该角色；22/32=该阵营/职业的首个存活单位（只用于取英雄名/头像）</param>
        /// <param name="weightOverrides">null = 用 unit 的英雄行+默认行；非 null = 用该字典（阵营/职业权重行 AllWeights）</param>
        /// <param name="rarity">该条目的基础品质（含人数下限，掷骰幸运前的品质）</param>
        /// <param name="randSeed">波次种子派生态</param>
        /// <param name="count">张数（默认 3）</param>
        /// <param name="luckUpgrade">逐槽幸运加级（可 null = 全 0，兼容旧调用）。槽位 i 的卡按
        /// 「基础品质 + luckUpgrade[i]」生成：卡面 Rarity / 效果模版行索引 / 数值反查均用提升后品质。
        /// GetUpgradeOption 已保证基础+luck ≤ Mythic，这里只做兜底 clamp。</param>
        /// <param name="includeNegativePool">true = 按 AutoGen 标准同时生成负向池
        /// （职业属性升级 32 用：ComboJob 行的职业属性 = 正向；其余属性 = 负向）。
        /// false = 沿用旧行为（负向池恒空，只出正向词条）。</param>
        /// <param name="useHeroNormalAttackIcon">true = 卡面 icon 用英雄普攻图标（12 角色属性升级，
        /// 与 Stat SelType=6 / Hero 三选一同口径）；false = 用 PropertyUpgrade 属性图标（22/32）。</param>
        public static List<BattleSkillSelectionItem> BuildComboAutoGenCards(
            FsBattleLogic battle,
            FsUnitLogic unit,
            Dictionary<FsUnitPropertyType, int> weightOverrides,
            BattleRarity rarity,
            int randSeed,
            int count = 3,
            int[] luckUpgrade = null,
            bool includeNegativePool = false,
            bool useHeroNormalAttackIcon = false)
        {
            var result = new List<BattleSkillSelectionItem>();
            if (battle == null || unit == null || unit.Data == null) return result;

            // 同 Stat 的 GetSingleCharacterAutoGenItems / BuildAutoGenItemsForSingleCharacter：
            // 逐槽换种子重试以拿到“标题属性不同”的卡；重试仍重复时用最后一张兜底
            //（允许同标题不同数值），保证张数。否则正向池小/标题撞车时会出现“三选一只出 1 张”。
            var usedTitleProperties = new HashSet<FsUnitPropertyType>();

            for (int i = 0; i < count; i++)
            {
                int luck = (luckUpgrade != null && i < luckUpgrade.Length) ? Mathf.Max(0, luckUpgrade[i]) : 0;

                BattleSkillSelectionItem picked = null;
                BattleSkillSelectionItem duplicateFallback = null;

                for (int retry = 0; retry < ComboPropertyRetryCount; retry++)
                {
                    // slotSeed 同时参与卡 Key / 模版随机 / 词条随机；13 的步长保证跨槽不撞。
                    int slotSeed = i * 13 + retry;
                    var card = BuildComboAutoGenCard(
                        battle, unit, weightOverrides, rarity, luck, randSeed, slotSeed,
                        includeNegativePool, useHeroNormalAttackIcon, out var titleProperty);
                    if (card == null) continue;

                    duplicateFallback = card;
                    if (titleProperty == FsUnitPropertyType.None || usedTitleProperties.Add(titleProperty))
                    {
                        picked = card;
                        break;
                    }
                }

                // 兜底：允许同标题不同数值，保证张数（与 Stat 的单角色属性池一致）。
                if (picked == null) picked = duplicateFallback;
                if (picked == null) continue;

                picked.Id = result.Count;
                result.Add(picked);
            }

            P10Log($"[P10BattleEvent_Combo][AutoGen] unit={unit.Data.Id} rarity={rarity} " +
                   $"overrides={(weightOverrides == null ? "<hero+default>" : "custom")} " +
                   $"seed={randSeed} luck=[{(luckUpgrade == null ? "0" : string.Join(",", luckUpgrade))}] → 生成 {result.Count}/{count} 张");
            return result;
        }

        /// <summary>
        /// 生成单张 Combo 属性卡。返回 null = 本次无法生成（模板空 / 正向池空 / 词条为空）。
        /// luck（该槽幸运加级）> 0 时按提升后品质生成：卡面 Rarity、模版行索引、数值反查三处同口径。
        /// 标题去重由调用方（BuildComboAutoGenCards）负责，这里只回传 titleProperty。
        /// </summary>
        private static BattleSkillSelectionItem BuildComboAutoGenCard(
            FsBattleLogic battle,
            FsUnitLogic unit,
            Dictionary<FsUnitPropertyType, int> weightOverrides,
            BattleRarity rarity,
            int luck,
            int randSeed,
            int slotIndex,
            bool includeNegativePool,
            bool useHeroNormalAttackIcon,
            out FsUnitPropertyType titleProperty)
        {
            titleProperty = FsUnitPropertyType.None;
            var setting = battle.P10DataService.GetBattleSetting();
            if (setting == null) return null;

            // 幸运提升后品质（GetUpgradeOption 侧已保证 ≤ Mythic，这里兜底 clamp）
            var effectiveRarity = (BattleRarity)Mathf.Clamp((int)rarity + luck, 0, (int)BattleRarity.Mythic);

            // ① 稀有度 → 效果模版（幸运：按提升后品质取模版行）
            var indexTable = setting.AutoGenSkillRarityTemplateIndex;
            if (indexTable == null || indexTable.Length == 0)
            {
                UnityEngine.Debug.LogWarning("[P10BattleEvent_Combo][AutoGen] 未配置 AutoGenSkillRarityTemplateIndex");
                return null;
            }

            int rarityIndex = Mathf.Clamp(RarityToIndex(effectiveRarity), 0, (int)BattleRarity.Mythic - 1);
            int rowIndex = Mathf.Min(rarityIndex, indexTable.Length - 1);

            var templateRandom = new System.Random(randSeed + slotIndex * 1000 + ComboTemplateSeedOffset);
            int templateIndex = PickAutoGenTemplateIndex(indexTable[rowIndex], templateRandom);

            var templates = setting.AutoGenSkillEffectTemplates;
            if (templateIndex < 0 || templates == null || templateIndex >= templates.Length)
            {
                UnityEngine.Debug.LogWarning($"[P10BattleEvent_Combo][AutoGen] rarity={effectiveRarity}(row={rowIndex}) 无有效效果模版（templateIndex={templateIndex}）");
                return null;
            }
            var template = templates[templateIndex];

            // ② 正向属性池（负向池恒空 —— Combo 不允许「降低」词条；按提升后品质筛数值反查）
            // 注意：这里不再把“已用标题”传给池子做排除 —— 标题去重交给 BuildComboAutoGenCards 的
            // 重试+兜底逻辑，否则正向池小时第 2/3 槽会直接 0 张（三选一变单选）。
            var positivePool = BuildComboPositivePool(battle, unit, weightOverrides, effectiveRarity, null);
            if (positivePool.Count == 0)
            {
                UnityEngine.Debug.LogWarning($"[P10BattleEvent_Combo][AutoGen] unit={unit.Data.Id} rarity={effectiveRarity} 正向池为空，本槽不生成");
                return null;
            }

            // 32 职业属性升级：职业行属性 = 正向；其余属性 = 负向（与既有 AutoGen 同口径）。
            // 12/22 仍沿用旧行为（负向池 null），避免改变既有链路。
            List<FsUnitPropertyType> negativePool = null;
            if (includeNegativePool)
                negativePool = BuildComboNegativePool(battle, weightOverrides, effectiveRarity, positivePool);

            // ③ 词条合成（负向池可为 null；数值反查按提升后品质）
            var entryRandom = new System.Random(randSeed + slotIndex * 1000 + ComboEntrySeedOffset);
            AutoGenPropertyValueProvider provider =
                (FsUnitPropertyType property, out NumericOperation op, out int value) =>
                    battle.TryGetAutoGenPropertyValue(property, effectiveRarity, out op, out value);

            var entries = BuildAutoGenSkillEntries(
                template, positivePool, negativePool, entryRandom, provider, out int droppedNegativeSlots);

            if (entries.Count == 0)
            {
                UnityEngine.Debug.LogWarning($"[P10BattleEvent_Combo][AutoGen] unit={unit.Data.Id} rarity={effectiveRarity} " +
                                             $"模版[{templateIndex}] 未合成出任何词条（负向槽丢弃 {droppedNegativeSlots}）");
                return null;
            }

            // ④ PMO 拼装
            string pmoConfig = BuildAutoGenPmoConfig(entries);
            if (string.IsNullOrEmpty(pmoConfig))
            {
                UnityEngine.Debug.LogWarning($"[P10BattleEvent_Combo][AutoGen] unit={unit.Data.Id} 词条无法构成有效 PMO");
                return null;
            }

            // ⑤ 卡名 / 描述
            // 卡 Key 含品质与槽位：不同幸运位（基础+luck 不同）天然不撞 Key；种子派生与旧口径一致
            string key = $"{ComboAutoGenKeyPrefix}{unit.Data.Id}_{(int)effectiveRarity}_{randSeed}_{slotIndex}";
            string desc = BuildAutoGenSkillDesc(entries);
            // 22/32（阵营/职业属性升级）= 全队属性提升：从 Language 通用模板按正/负词条数量引用。
            if (weightOverrides != null)
            {
                string teamDesc = BuildComboTeamPropertyDesc(entries);
                if (!string.IsNullOrEmpty(teamDesc))
                    desc = teamDesc;
            }
            titleProperty = GetAutoGenTitleProperty(entries);
            string cardName = Cfg.Ins.Battle.BattleText.GetAutoGenSkillName(
                titleProperty, GetPropertyShortName(titleProperty));

            // 图标：
            //  · 12 角色属性升级 → 英雄普攻图标（ResolveHeroNormalAttackIcon，与 Stat SelType=6 / Hero 三选一同口径）；
            //  · 22/32 → PropertyUpgrade（P10BattlePropertySelection.Icon）。
            var titleProp = titleProperty != FsUnitPropertyType.None ? titleProperty : entries[0].Property;
            string icon = useHeroNormalAttackIcon
                ? ResolveHeroNormalAttackIcon(battle, unit)
                : ResolveComboPropertyUpgradeIcon(battle, titleProp);

            // 32 是「全体属性升级」：卡面不再挂某个代表英雄的头像（UnitRef=ALL_PLAYER → HeroIcon 隐藏），
            // 只显示 PropertyUpgrade 的属性图标；12/22 仍保留代表单位头像。
            string cardUnitRef = includeNegativePool ? SkillSelectionData.AllPlayer : unit.Data.Id;

            // ⑥ 构造 SkillSelectionData（与既有 AutoGen 卡同构；Rarity = 基础 + luck）
            // icon：12 用英雄普攻图标，22/32 用 PropertyUpgrade 图标（见上）。
            var ssData = new SkillSelectionData
            {
                Key = key,
                Enable = true,
                icon = icon,
                name = cardName,
                desc = desc,
                Rarity = effectiveRarity,
                // AutoGen 卡是「单个英雄」的加强，affectRange 必须 Self；
                // Combo 的多目标由应用阶段按 targets 展开（规划 §4.7），不改这里。
                affectRange = SkillSelectionAffectRange.Self,
                SSType = SkillSelectionType.TeamPropertySkill,
                parentSkill = "",
                parentSelection = "",
                UnitRef = cardUnitRef,
                PropertyRef = entries[0].Property,
                LogicType = P10SkillLogicType.Default,
                Layer = -1,
                skillData = SS_SkillData.Create(key, false, "tmpl_prop", null, pmoConfig),
                skillDataSec = SS_SkillData.Create(key, true, null, null, null),
            };

            // ⑦ 运行时注册三件套（全部 public）
            battle.DataService.RecordRuntimeSkillSelectionData(ssData);

            var param = Parse2SkillParameterData_Property(ssData.skillData, ssData);
            battle.DataService.RecordSkillParameterData(param, true);
            if (!battle.DataService.HasFactoryType(param.Key))
                battle.DataService.RecordFactoryType(param.Key, typeof(SkillProperty));

            return new BattleSkillSelectionItem
            {
                Id = slotIndex,
                SkillSelectionKey = key,
                characterId = cardUnitRef,
                SkillLogicType = 0,
                Weight = 1,
            };
        }

        /// <summary>
        /// 22/32 全队属性提升描述：按正/负词条数量引用 Language 通用模板。
        /// Language Id：990000001 1正 / 990000002 2正 / 990000003 3正 /
        ///              990000004 1正1负 / 990000005 2正1负 / 990000006 3正1负。
        /// </summary>
        private static string BuildComboTeamPropertyDesc(List<AutoGenSkillEntry> entries)
        {
            if (entries == null || entries.Count == 0) return string.Empty;

            var positives = new List<string>();
            var negatives = new List<string>();
            int pmoIndex = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (GetExcelIdFromPropertyType(entry.Property) == 0) continue;

                pmoIndex++;
                string prop = $"{{prop{pmoIndex}}}";
                string number = Mathf.RoundToInt(Mathf.Abs(entry.Value) * 0.1f) + "%";
                string colored = GetStrWithColor(number,
                    entry.Coeff > 0f ? AutoGenPositiveColor : AutoGenNegativeColor);

                if (entry.Coeff > 0f)
                    positives.Add($"{prop}+{colored}");
                else
                    negatives.Add($"{prop}属性降低{colored}");
            }

            if (positives.Count == 0) return string.Empty;

            int posCount = Mathf.Min(positives.Count, 3);
            int negCount = Mathf.Min(negatives.Count, 1);
            long languageId;
            string fallback;
            if (negCount == 0)
            {
                if (posCount == 1) { languageId = 990000001; fallback = "全队属性提升{0}"; }
                else if (posCount == 2) { languageId = 990000002; fallback = "全队属性提升{0}、{1}"; }
                else { languageId = 990000003; fallback = "全队属性提升{0}、{1}、{2}"; }
            }
            else
            {
                if (posCount == 1) { languageId = 990000004; fallback = "全队属性提升{0}，{1}"; }
                else if (posCount == 2) { languageId = 990000005; fallback = "全队属性提升{0}、{1}，{2}"; }
                else { languageId = 990000006; fallback = "全队属性提升{0}、{1}、{2}，{3}"; }
            }

            string template = null;
            try
            {
                template = DataUtility.GetCfg?.LanguageData?.GetStr(languageId);
            }
            catch { /* Language 未导出时走 fallback */ }
            if (string.IsNullOrEmpty(template)) template = fallback;

            string result = template;
            for (int i = 0; i < posCount; i++)
                result = result.Replace("{" + i + "}", positives[i]);
            if (negCount > 0)
                result = result.Replace("{" + posCount + "}", negatives[0]);

            // 超出模板槽位的词条（AutoGen 当前最多 3 正 1 负，这里只做兜底拼接）
            for (int i = posCount; i < positives.Count; i++)
                result += "、" + positives[i];
            for (int i = negCount; i < negatives.Count; i++)
                result += "，" + negatives[i];

            return result;
        }

        /// <summary>
        /// 32 职业属性升级的负向池：ComboJob_* 行里未进正向池的**其余属性**。
        /// 口径对齐既有 AutoGen（P10Ext.BuildAutoGenPropertyPools）：
        ///   · 排除团队属性（77/80/81/82）与 AutoGenNegativeExcluded；
        ///   · 必须有 PropertySelection 数值反查、ExcelId 可反查；
        ///   · 物理/法术互斥（正向池含物理 → 负向剔除魔法攻击/法增，反向同理）。
        /// </summary>
        private static List<FsUnitPropertyType> BuildComboNegativePool(
            FsBattleLogic battle,
            Dictionary<FsUnitPropertyType, int> weightOverrides,
            BattleRarity rarity,
            List<AutoGenPropertyCandidate> positivePool)
        {
            var negativePool = new List<FsUnitPropertyType>();
            if (battle == null || weightOverrides == null || positivePool == null)
                return negativePool;

            var positiveProps = new HashSet<FsUnitPropertyType>();
            for (int i = 0; i < positivePool.Count; i++)
                positiveProps.Add(positivePool[i].Property);

            // 按枚举值升序遍历，保证同种子下负向池顺序稳定
            var ordered = new List<KeyValuePair<FsUnitPropertyType, int>>(weightOverrides);
            ordered.Sort((a, b) => ((int)a.Key).CompareTo((int)b.Key));

            for (int i = 0; i < ordered.Count; i++)
            {
                var prop = ordered[i].Key;
                if (positiveProps.Contains(prop)) continue;
                if (GetAutoGenNegativeExcludeReason(prop) != null) continue;
                if (GetExcelIdFromPropertyType(prop) == 0) continue;
                if (!battle.TryGetAutoGenPropertyValue(prop, rarity, out _, out _)) continue;
                negativePool.Add(prop);
            }

            // 物理 / 法术互斥：与既有 AutoGen 完全一致
            var crossExcluded = GetAutoGenCrossExcludedNegativeProperties(
                positivePool.ConvertAll(p => p.Property));
            if (crossExcluded.Count > 0)
                negativePool.RemoveAll(p => crossExcluded.Contains(p));

            negativePool.Sort((a, b) => ((int)a).CompareTo((int)b));
            return negativePool;
        }

        /// <summary>
        /// 属性升级卡图标：参考既有 PropertyUpgrade（P10BattlePropertySelection.Icon）。
        /// 例如 Attack → Property_PhysicalAttack、HpMax → Property_MaxHPIncrease。
        /// 查不到返回空串（卡面隐藏 icon，不刷 SpriteUtility 报错）。
        /// </summary>
        private static string ResolveComboPropertyUpgradeIcon(FsBattleLogic battle, FsUnitPropertyType property)
        {
            if (battle?.DataService == null || property == FsUnitPropertyType.None)
                return string.Empty;

            var rows = battle.DataService.GetAllSkillSelectionDatas();
            if (rows == null) return string.Empty;

            for (int i = 0; i < rows.Count; i++)
            {
                var data = rows[i];
                if (data == null || data.PropertyRef != property) continue;
                if (string.IsNullOrEmpty(data.icon)) continue;
                if (data.IsDefault) continue;
                return data.icon;
            }
            return string.Empty;
        }

        /// <summary>
        /// 构建 Combo 正向属性池（规则照抄既有 BuildAutoGenPropertyPools，**负向池恒空**）：
        ///   1) 权重来源：weightOverrides ?? (英雄行 + 默认行)；
        ///   2) 局内权重 = 权重 - AutoGenSkillWeightThreshold，&gt; 0 才进正向池；
        ///   3) 必须满足「该稀有度数值反查命中」且「ExcelId 可反查」（稀有度按幸运提升后的品质）；
        ///   4) 跳过已被本事件其他卡用作标题的属性（卡间去重）。
        /// </summary>
        private static List<AutoGenPropertyCandidate> BuildComboPositivePool(
            FsBattleLogic battle,
            FsUnitLogic unit,
            Dictionary<FsUnitPropertyType, int> weightOverrides,
            BattleRarity rarity,
            HashSet<FsUnitPropertyType> excludeProperties)
        {
            var positivePool = new List<AutoGenPropertyCandidate>();

            Dictionary<FsUnitPropertyType, int> weights = weightOverrides;
            if (weights == null)
            {
                if (!battle.DataService.TryBuildEffectiveHeroPropertyWeights(unit.Data.Id, out weights))
                {
                    UnityEngine.Debug.LogWarning($"[P10BattleEvent_Combo][AutoGen] 单位 {unit.Data.Id} 取不到英雄属性过滤行");
                    return positivePool;
                }
            }

            var setting = battle.P10DataService.GetBattleSetting();
            float threshold = setting != null ? setting.AutoGenSkillWeightThreshold : 4f;

            // 按枚举值升序遍历，保证同种子下池内容与顺序稳定
            var ordered = new List<KeyValuePair<FsUnitPropertyType, int>>(weights);
            ordered.Sort((a, b) => ((int)a.Key).CompareTo((int)b.Key));

            for (int i = 0; i < ordered.Count; i++)
            {
                var prop = ordered[i].Key;

                if (excludeProperties != null && excludeProperties.Contains(prop)) continue;

                // 该稀有度必须有数值反查，否则出不了数值
                if (!battle.TryGetAutoGenPropertyValue(prop, rarity, out _, out _)) continue;
                if (GetExcelIdFromPropertyType(prop) == 0) continue;

                float inBattleWeight = ordered[i].Value - threshold;
                if (inBattleWeight <= 0f) continue;    // 负向池恒空：低于阈值直接不进池

                positivePool.Add(new AutoGenPropertyCandidate { Property = prop, Weight = inBattleWeight });
            }

            positivePool.Sort((a, b) => ((int)a.Property).CompareTo((int)b.Property));
            return positivePool;
        }
    }
}