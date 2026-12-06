using System;
using FrameSyncBattle;
using Game.Hotfix;

namespace P10Battle.Harness.Mechanisms
{
    public static class MechanismScoutRules
    {
        // Public rules only. Never resolve a future reward, enemy or success queue.
        public static void Export(MechanismGraphBuilder b, int node, ChoiceEffect effect, string path)
        {
            if (effect.DetailsVisible)
                throw new MechanismException("VisibilityGap", path, "Scout rule unexpectedly includes revealed outcome details");
            b.Category(node, "outcomeDetails", "Hidden", new[] { "Hidden" }, "EventDecisionAdapters public Scout rule");
            if (effect.Kind == "FightInsert")
            {
                b.Number(node, "futureFightCount", Positive("count"), "ScoutRisk.Fight/Enemy", "count");
                return;
            }
            if (effect.Kind != "SkillOffer") throw new MechanismException("UnknownMechanism", path, effect.Kind);
            var type = (P10SkillObtainType)Integer("obtainType");
            if (type != P10SkillObtainType.Personal && type != P10SkillObtainType.Team)
                throw new MechanismException("UnknownMechanism", path, "Unsupported public Scout skill obtain type");
            b.EnumValue(node, "offerObtainType", type, "FsSkillObtainConfig.ObtainType");
            b.EnumValue(node, "offerSkillFilter", (P10SkillObtainFilter)Integer("skillFilter"), "FsSkillObtainConfig.SkillFilter");
            b.EnumValue(node, "offerRarity", (BattleRarity)Integer("rarity"), "FsP10BattleEventScoutData.Rarity");
            b.Category(node, type == P10SkillObtainType.Personal ? "offerPersonalCategory" : "offerTeamCategory",
                Integer("obtainCategory").ToString(), type == P10SkillObtainType.Personal
                    ? new[] { "-1", "0", "1", "2" } : new[] { "0", "1", "2", "3", "4" }, "FsSkillObtainConfig.Category");
            b.Number(node, "offerRequestedCount", Positive("count"), "FsSkillObtainConfig.Count", "count");
            b.Number(node, "offerGrantCount", Positive("grantCount"), "ScoutReward public grant count", "count");
            b.Number(node, "emptyPoolMayGrantNothing", 1, "ScoutReward empty resolved pool", "boolean", "identity");

            int Integer(string key)
            {
                if (!effect.Parameters.TryGetValue(key, out double value) || double.IsNaN(value) || double.IsInfinity(value)
                    || value != Math.Truncate(value) || value < int.MinValue || value > int.MaxValue)
                    throw new MechanismException("MalformedConfig", path, "Missing/invalid Scout rule field " + key);
                return (int)value;
            }
            int Positive(string key)
            {
                int value = Integer(key);
                if (value <= 0) throw new MechanismException("MalformedConfig", path, "Nonpositive Scout count " + key);
                return value;
            }
        }
    }
}
