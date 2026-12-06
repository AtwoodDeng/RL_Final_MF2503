

using Game.Hotfix;


namespace FrameSyncBattle
{
    // public enum TriggerRule 
    // {
    //     /// <summary>
    //     /// 无
    //     /// </summary>
    //     None = 0,
    //     Always = 1,
    //     /// <summary>
    //     /// 概率
    //     /// </summary>
    //     Poperbility = 2,
    //     /// <summary>
    //     /// 计数器
    //     /// </summary>
    //     Counter = 3,
    //     /// <summary>
    //     /// 条件-
    //     /// </summary>
    //     Condition = 4,
    // }


    public enum TriggerActionRuleType
    {
        /// <summary>
        /// 无
        /// </summary>
        None = 0,
        Always = 1,
        /// <summary>
        /// 概率
        /// </summary>
        Probability = 2,
        /// <summary>
        /// 计数器
        /// </summary>
        Counter = 3,
        /// <summary>
        /// 条件-
        /// </summary>
        Condition = 4,
    }

    public enum TriggerRuleConditionType
    {
        None = 0 ,
        Always = 1 ,
        // IsGoodEffect = 2,
        // IsBadEffect = 3,
        
    }

    public struct TriggerActionRuleConfig
    {
        public TriggerActionRuleType Rule;
        public int RuleInt1;

        public override string ToString()
        {
            return $"Rule: {Rule}, RuleInt1: {RuleInt1}";
        }

        public void Reset()
        {
            Rule = TriggerActionRuleType.None;
            RuleInt1 = 0;
        }

        public static TriggerActionRuleConfig Parse(string config)
        {
            TriggerActionRuleConfig rule = new TriggerActionRuleConfig();
            var parsed = P10ConfigUtils.P10ParseConfig(config, P10ConfigUtils.p10TriggerRuleConfigTag);
            if (parsed == null || parsed.Length != 1)
            {
                FsDebug.LogError($"TriggerActionRule Parse Error: {config}");
                return rule;
            }
            var parts = P10ConfigUtils.Split2ConfigProperty(parsed[0]);
            if (parts.Length == 2)
            {
                rule.Rule = (TriggerActionRuleType)int.Parse(parts[0]);
                rule.RuleInt1 = int.Parse(parts[1]);
            }
            return rule;
        }

        public static readonly TriggerActionRuleConfig Default = new TriggerActionRuleConfig()
        {
            Rule = TriggerActionRuleType.None,
            RuleInt1 = 0,
        };
        public static readonly TriggerActionRuleConfig Always = new TriggerActionRuleConfig()
        {
            Rule = TriggerActionRuleType.Always,
            RuleInt1 = 0,
        };
        
    }

    public class TriggerActionRule
    {
        public TriggerActionRuleConfig RuleConfig;
        private int counter;

        public TriggerActionRule(TriggerActionRuleConfig config)
        {
            RuleConfig = config;
            counter = 0;
        }
        
        public bool CheckRule(FsBattleLogic battle)
        {
            switch (RuleConfig.Rule)
            {
                case TriggerActionRuleType.Always:
                    return true;
                case TriggerActionRuleType.Probability:
                    var rand = battle.RandomGen.Next(0, 1000);
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle , $"[概率规则检查] : {rand} <= {RuleConfig.RuleInt1}");
#endif
                    return rand <= RuleConfig.RuleInt1;
                case TriggerActionRuleType.Counter:
                
                    counter = (counter + 1) % RuleConfig.RuleInt1;
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle , $"[计数器规则检查] : {counter} / {RuleConfig.RuleInt1}");
#endif
                    return counter == 0;
                default:
                    return true;
            }
        }

    }

}