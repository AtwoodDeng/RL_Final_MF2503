using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// 战前赌博结果，记录本次战斗的增强系数
    /// </summary>
    public class BattleGambleResult
    {
        /// <summary>增强系数（暂定 float，后续可扩展）</summary>
        public float EnhancementFactor;

        /// <summary>稀有度（用于日志/调试）</summary>
        public BattleRarity Rarity;

        public void Reset()
        {
            EnhancementFactor = 1.0f;
            Rarity = BattleRarity.Common;
        }

        public static BattleGambleResult Create()
        {
            return new BattleGambleResult
            {
                EnhancementFactor = 1.0f,
                Rarity = BattleRarity.Common
            };
        }
    }
}
