using System.Collections.Generic;
using Game.Hotfix;

namespace FrameSyncBattle
{
    public static partial class P10Ext
    {
        private static void PredrawAdventureSkillObtainSide(FsBattleLogic battle,
            FsSkillObtainConfig config, int rarity, int waveSeed, int salt,
            out BattleSkillSelectionItem single, out List<BattleSkillSelectionItem> rewards)
        {
            single = null;
            rewards = null;
            if (config == null || config.IsNull()) return;
            int seed = unchecked(waveSeed * 31 + salt);
            if (config.IsBatchUltimate)
            {
                rewards = DrawUltimateUnlockRewards(battle, config, seed);
                return;
            }

            // 团队批量：一次预抽 N 个不同阵营技能；UI 与结算共用这份列表。
            if (config.IsBatchTeam)
            {
                rewards = DrawTeamSkillObtainRewards(battle, config, seed);
                return;
            }

            // Legacy draws preserve their original algorithm and random stream.
            single = DrawSkillObtainOnce(battle, config, rarity, waveSeed, salt);
            if (single == null) return;
            var selection = battle.DataService.GetSkillSelectionData(single.SkillSelectionKey);
            if (selection != null && (selection.skillData.TemplateType == SkillSelectionTemplate.SkillObtain
                || selection.skillDataSec.TemplateType == SkillSelectionTemplate.SkillObtain))
                rewards = DrawClassSkillObtainRewards(battle, selection, seed);
        }

        public static bool ValidateAdventureSkillObtainResponse(FsBattleLogic battle, P10PropertyAdventureData data, int code)
        {
            if (data == null) return true; // Existing missing-data skip path.
            bool left = IsAdventureSkillObtainOptionAvailable(data, true);
            bool right = IsAdventureSkillObtainOptionAvailable(data, false);
            bool accepted = (code == 100 && left) || (code == 101 && right) || (code == 102 && !left && !right);
            if (accepted) return true;
            FsDebug.LogWarning("[Adventure] Invalid/unavailable response; reopening cached options: " + code);
            if (!battle.IsReplayMode)
            {
                var evt = GameEvent.Create<GE_BattlePhase_AdventureEvent>(battle.GetCurrentCmd());
                evt.adventureData = data;
                evt.isRightPositive = true;
                evt.RaiseToBattle(battle);
                evt.Recycle();
            }
            return false;
        }

        /// <summary>Only the new explicit batch reward is disabled when its precomputed pool is empty.</summary>
        public static bool IsAdventureSkillObtainOptionAvailable(P10PropertyAdventureData data, bool isLeft)
        {
            if (data == null) return false;
            var config = isLeft ? data.leftSkillObtainConfig : data.rightPositiveSkillObtainConfig;
            var raw = isLeft ? data.leftConfig : data.rightPosConfig;
            if (config != null && config.IsNull() && !string.IsNullOrEmpty(raw)
                && P10ConfigUtils.IsConfigMatch(raw, P10ConfigUtils.P10SkillObtainConfigTag)) return false;
            var results = isLeft ? data.leftSkillObtainResults : data.rightPositiveSkillObtainResults;
            return config == null || !config.IsBatch || (results != null && results.Count > 0);
        }
    }
}
