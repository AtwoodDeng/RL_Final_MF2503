using System;
using System.Collections.Generic;
using Game.Hotfix;

namespace FrameSyncBattle
{
    public static partial class P10Ext
    {
        private static bool HasClassSkillObtainSlot(SkillSelectionData ss)
        {
            return ss?.SSType == SkillSelectionType.ClassSelection
                && (ss.skillData.TemplateType == SkillSelectionTemplate.SkillObtain
                    || ss.skillDataSec.TemplateType == SkillSelectionTemplate.SkillObtain);
        }

        private static bool HasOtherClassSelectionEffects(SkillSelectionData ss)
        {
            return IsUnitEffect(ss.skillData.TemplateType) || IsUnitEffect(ss.skillDataSec.TemplateType);

            bool IsUnitEffect(SkillSelectionTemplate template) => template != SkillSelectionTemplate.None
                && template != SkillSelectionTemplate.SkillObtain
                && template != SkillSelectionTemplate.TeamPropertyUpgrade;
        }

        /// <summary>纯奖励 Class 卡需要至少一名可解锁角色；带普通技能槽的卡仍可进池。</summary>
        public static bool HasAvailableSkillObtainSelection(FsBattleLogic battle, SkillSelectionData ss)
        {
            if (ss == null) return false;
            if (!HasClassSkillObtainSlot(ss) || HasOtherClassSelectionEffects(ss)) return true;

            return (ReadClassSkillObtainSlot(ss, ss.skillData) != null
                    || ReadClassSkillObtainSlot(ss, ss.skillDataSec) != null)
                && HasUltimateUnlockCandidates(battle);
        }

        /// <summary>生成 Class 卡的内层奖励供预览或结算。主槽优先，两个槽之间也不重复角色。</summary>
        public static List<BattleSkillSelectionItem> DrawClassSkillObtainRewards(
            FsBattleLogic battle, SkillSelectionData ss, int seed)
        {
            if (battle == null || !HasClassSkillObtainSlot(ss)) return new List<BattleSkillSelectionItem>();
            return DrawClassSkillObtainRewards(battle, ss.Key, seed,
                ReadClassSkillObtainSlot(ss, ss.skillData, true), ReadClassSkillObtainSlot(ss, ss.skillDataSec, true));
        }

        private static FsSkillObtainConfig ReadClassSkillObtainSlot(SkillSelectionData ss, SS_SkillData slot, bool logInvalid = false)
        {
            if (slot.TemplateType != SkillSelectionTemplate.SkillObtain) return null;
            var config = FsSkillObtainConfig.Parse(slot.effectConfig);
            if (config.IsBatchUltimate) return config;

            if (logInvalid)
                FsDebug.LogError($"[Class][SSEL] 无效的奖励槽: card={ss.Key}, slot={slot.SkillKey}, config={slot.effectConfig}");
            return null;
        }

        private static List<BattleSkillSelectionItem> DrawClassSkillObtainRewards(FsBattleLogic battle,
            string key, int seed, FsSkillObtainConfig main, FsSkillObtainConfig secondary)
        {
            var rewards = new List<BattleSkillSelectionItem>();
            DrawSlot(main, 1);
            DrawSlot(secondary, 2);
            return rewards;

            void DrawSlot(FsSkillObtainConfig config, int slot)
            {
                if (config == null) return;

                int requested = config.Count;
                int priorRewards = rewards.Count;
                // 副槽多抽至多主槽的数量，再跳过已分配的角色，保持剩余角色等概率。
                var drawConfig = new FsSkillObtainConfig
                {
                    ObtainType = config.ObtainType,
                    Category = config.Category,
                    Count = (int)Math.Min(int.MaxValue, (long)requested + priorRewards),
                    SkillFilter = config.SkillFilter,
                };
                var slotRewards = DrawUltimateUnlockRewards(battle, drawConfig, GetClassSkillObtainSeed(seed, key, slot));
                foreach (var reward in slotRewards)
                {
                    if (rewards.Count - priorRewards >= requested) break;
                    if (rewards.Exists(pick => pick.characterId == reward.characterId)) continue;
                    rewards.Add(reward);
                }
                P10Log($"[Class][SSEL] card={key}, slot={slot}, requested={requested}, drawn={rewards.Count - priorRewards}");
            }
        }

        private static int GetClassSkillObtainSeed(int seed, string key, int slot)
        {
            unchecked
            {
                // 用固定的字符折叠，保证运行时重启和不同进程中的结果都一致。
                int hash = seed;
                if (key != null)
                {
                    foreach (char ch in key)
                        hash = hash * 31 + ch;
                }
                return hash * 31 + slot;
            }
        }
    }
}
