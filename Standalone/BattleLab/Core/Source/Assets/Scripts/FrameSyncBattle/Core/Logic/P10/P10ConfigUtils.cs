using System.Collections.Generic;

namespace FrameSyncBattle
{
    public static class P10ConfigUtils
    {
        static public readonly string P10DamageConfigTag = "DMG";
        static public readonly string P10DamageModifyConfigTag = "DMO";
        static public readonly string P10TargetSelectorConfigTag = "TAR";
        static public readonly string P10PropertyModifyConfigTag = "PMO";
        /**按轮奖励配置（Scout 专用）：[PMOR]{属性#类型#值|属性#类型#值|...}，每成功一轮依次取一项，超出取最后一项。*/
        static public readonly string P10RoundPropertyModifyConfigTag = "PMOR";
        static public readonly string p10TriggerConditionConfigTag = "TRI";
        static public readonly string P10BuffCastConfigTag = "BUF";
        static public readonly string P10BuffRandomCastConfigTag = "BUFR";
        static public readonly string P10BuffModifyConfigTag = "BMO";
        static public readonly string P10SingleBuffModifyConfigTag = "SBM";
        static public readonly string P10SkillCastConfigTag = "SKI";
        /**战前施放 Buff 缓存配置：[BBUF]{buffKey#施放范围#持续场数|...}，选择后进入本场缓存，下一场开场施放*/
        static public readonly string P10BBufConfigTag = "BBUF";
        /**敌人追加配置：[EADD]{怪物id#站位|怪物id#站位|...}，选择后**整局每场战斗**都按站位填充追加该怪物；
         * 站位 1~6（SlotIDToPositionID 只认 1~6），已被本场原怪占用的站位会自动换位，无空位则该只不加。
         * 见 FsBattleEnemyAddService / P10Ext.MergeEnemyAddMonsters。*/
        static public readonly string P10EnemyAddConfigTag = "EADD";
        /**技能获得配置：[SSEL]{获得技能类型#获得技能类别}，类型 1属性(暂未实现)/2个人/3团队；
         * 类别：团队=ClassSelectionClassType(0不限)，个人=skillLogicType(-1全部/0Default/1BaseSkill/2CoreSkill)。
         * 注意与 SKI（技能施放 [SKI]{skillKey}）无关。*/
        static public readonly string P10SkillObtainConfigTag = "SSEL";

        static public readonly string P10MPUseConfigTag = "MPU";
        
        static public readonly string P10ArmorConfigTag = "ARM";
        static public readonly string p10TriggerRuleConfigTag = "TRU";
        /**物品掉落配置：[ITM]{DropId}，内容为一个 DropId（DRDrop.Id）*/
        static public readonly string P10ItemDropConfigTag = "ITM";
        /**敌人配置：[EMY]{MonsterGroupId}，内容为一个 MonsterGroupId */
        static public readonly string P10EnermyConfigTag = "EMY";
        /**战斗事件池配置：[FIGHT]{EventLayerId}，从 P10BattleEventFight 同层级中按 EventWeight 加权随机一条战斗*/
        static public readonly string P10FightEventConfigTag = "FIGHT";
        /**Buff 禁用配置：[DIS]{X}，内容为 P10BuffDisableType 值列表 */
        static public readonly string P10DisableConfigTag = "DIS";
        // ────── 被动计数器标签 ──────
        static public readonly string p10PCATag = "PCA";
        static public readonly string p10PCSTag = "PCS";
        static public readonly string p10PCCTag = "PCC";
        private static readonly string[] Empty = new string[0];
        /**将一条配置字符串拆分成多条配置*/
        public static string[] Split2ConfigArray(string configs)
        {
            if (string.IsNullOrEmpty(configs)) return Empty;
            return configs.Split("|");
        }
        /**讲一条配置字符串拆分成属性组*/
        public static string[] Split2ConfigProperty(string config)
        {
            if (string.IsNullOrEmpty(config)) return Empty;
            return config.Split("#");
        }

        public static bool IsConfigMatch(string config, string tag)
        {
            if (string.IsNullOrEmpty(config))
            {
                return false;
            }
            if (string.IsNullOrEmpty(tag))
            {
                return false;
            }
            
            // 使用正则表达式匹配格式 [TAG]{2#40#1#1#0}
            System.Text.RegularExpressions.Regex regex = new System.Text.RegularExpressions.Regex(@"^\[(.*?)\]\{(.*?)\}$");
            System.Text.RegularExpressions.Match match = regex.Match(config);

            if (!match.Success)
            {
                return false;
            }
            
            // 验证标签是否匹配
            string matchedTag = match.Groups[1].Value;
            if (!string.IsNullOrEmpty(tag) && !matchedTag.Equals(tag))
            {
                return false;
            }
            return true;
        }

        // 解析config，config 通常的形式是
        //   [TAG]{CONTENT}
        // 会检查tag是否匹配，如果匹配，会返回content部分
        // 所有的config 属性 信息（在原config中用“|”隔开）
        public static string[] P10ParseConfig(string config, string tag)
        {
            if (string.IsNullOrEmpty(config))
            {
                //  throw new System.ArgumentException("Tag cannot be empty");
                FsDebug.LogError($"Input Config is Null");
                return null;
            }
            if (string.IsNullOrEmpty(tag))
            {
                //  throw new System.ArgumentException("Tag cannot be empty");
                FsDebug.LogError($"Tag cannot be empty, config: {config}");
                return null;
            }
            
            // 使用正则表达式匹配格式 [TAG]{2#40#1#1#0}
            System.Text.RegularExpressions.Regex regex = new System.Text.RegularExpressions.Regex(@"^\[(.*?)\]\{(.*?)\}$");
            System.Text.RegularExpressions.Match match = regex.Match(config);
            
            if (!match.Success)
            {
                // throw new System.ArgumentException($"Invalid config format: {config}");
                FsDebug.LogError($"Invalid config format: {config}");
                return null;
            }
            
            // 验证标签是否匹配
            string matchedTag = match.Groups[1].Value;
            if (!string.IsNullOrEmpty(tag) && !matchedTag.Equals(tag))
            {
                // throw new System.ArgumentException($"Tag mismatch: expected '{tag}', got '{matchedTag}'");
                FsDebug.LogError($"Tag mismatch: expected '{tag}', got '{matchedTag}', config: {config}");
                return null;
            }
            
            
            // 提取大括号内的内容并按"|"分割
            string content = match.Groups[2].Value;
            return content.Split("|");
        }

        public static int ParseInt(this string[] configs, int index,int defaultValue = 0)
        {
            if (configs == null) return defaultValue;
            if (index >= configs.Length) return defaultValue;
            return int.Parse(configs[index]);
        }
        public static float ParseFloat(this string[] configs, int index,float defaultValue = 0)
        {
            if (configs == null) return defaultValue;
            if (index >= configs.Length) return defaultValue;
            return float.Parse(configs[index]);
        }
        public static bool ParseBool(this string[] configs, int index,bool defaultValue = false)
        {
            if (configs == null) return defaultValue;
            if (index >= configs.Length) return defaultValue;
            if ("1".Equals(configs[index])) return true;
            if ("0".Equals(configs[index])) return false;
            return bool.Parse(configs[index]);
        }
        public static uint ParseUInt(this string[] configs, int index,uint defaultValue = 0)
        {
            if (configs == null) return defaultValue;
            if (index >= configs.Length) return defaultValue;
            return uint.Parse(configs[index]);
        }
        public static ulong ParseULong(this string[] configs, int index,ulong defaultValue = 0)
        {
            if (configs == null) return defaultValue;
            if (index >= configs.Length) return defaultValue;
            return ulong.Parse(configs[index]);
        }

        /// <summary>
        /// 花括号深度感知的分段结果：一个 [TAG]{inner} 段。
        /// </summary>
        public struct TagSegment
        {
            public string Tag;   // 如 "DMO"
            public string Full;  // 如 "[DMO]{1#100#0#0#1#0#0#0}"
            public string Inner; // 如 "1#100#0#0#1#0#0#0"
        }

        /// <summary>
        /// 按花括号深度切分顶层 '|'，返回所有 [TAG]{...} 段。
        /// 允许段内层嵌套 [X]{...}（如 [PCA]{[TRI]{4#21#1#1#10001}#1#0#5}）。
        /// 只有在花括号深度为 0 时的 '|' 才作为段分隔符。
        /// </summary>
        public static List<TagSegment> Split2TagSegments(string config)
        {
            var result = new List<TagSegment>();
            if (string.IsNullOrEmpty(config)) return result;
            int i = 0;
            int n = config.Length;
            while (i < n)
            {
                if (config[i] == '|') { i++; continue; }
                int segStart = i;
                int depth = 0;
                int segEnd = n;
                while (i < n)
                {
                    char c = config[i];
                    if (c == '{') depth++;
                    else if (c == '}') { if (depth > 0) depth--; }
                    else if (c == '|' && depth == 0) { segEnd = i; break; }
                    i++;
                }
                string seg = config.Substring(segStart, segEnd - segStart);
                TagSegment? ts = ParseTagSegment(seg);
                if (ts != null) result.Add(ts.Value);
            }
            return result;
        }

        private static TagSegment? ParseTagSegment(string seg)
        {
            if (string.IsNullOrEmpty(seg)) return null;
            int tagStart = seg.IndexOf('[');
            int tagEnd = seg.IndexOf(']');
            if (tagStart < 0 || tagEnd < 0 || tagEnd < tagStart) return null;
            string tag = seg.Substring(tagStart + 1, tagEnd - tagStart - 1);
            int braceStart = seg.IndexOf('{', tagEnd);
            if (braceStart < 0)
            {
                return new TagSegment { Tag = tag, Full = seg, Inner = "" };
            }
            int depth = 0;
            int k = braceStart;
            int innerStart = braceStart + 1;
            int innerEnd = -1;
            while (k < seg.Length)
            {
                char c = seg[k];
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0) { innerEnd = k; break; }
                }
                k++;
            }
            if (innerEnd < 0) innerEnd = seg.Length;
            string inner = seg.Substring(innerStart, innerEnd - innerStart);
            return new TagSegment { Tag = tag, Full = seg, Inner = inner };
        }

        /// <summary>
        /// 从计数器段内层（如 "[TRI]{4#21#1#1#10001}#[TRU]{1#500}#1#0#5" 或 "#0#20#20"）提取 [TRI]/[TRU] 配置与剩余 # 分隔数值。
        /// triConfig：完整 "[TRI]{...}"（无 TRI 时为 null）——必须含 [TRI] 前缀，供 TriggerConditionData.Parse 使用；
        /// truConfig：完整 "[TRU]{...}"（无 TRU 时为 null）——必须含 [TRU] 前缀，供 TriggerActionRuleConfig.Parse 使用；
        /// restFields：add/initial/max 或 sub/min。
        /// </summary>
        public static void ParseCounterInner(string inner, out string triConfig, out string truConfig, out string[] restFields)
        {
            triConfig = null;
            truConfig = null;
            restFields = Empty;
            if (string.IsNullOrEmpty(inner)) return;

            string remainder = inner;

            // 提取可选 [TRI]{...} 前缀（含 [TRI] 标签，供 TriggerConditionData.Parse 使用）
            if (remainder.StartsWith("[" + p10TriggerConditionConfigTag + "]"))
            {
                int tagStart = remainder.IndexOf('[');
                int brace = remainder.IndexOf('{');
                int depth = 0; int k = brace; int end = -1;
                while (k < remainder.Length)
                {
                    if (remainder[k] == '{') depth++;
                    else if (remainder[k] == '}')
                    {
                        depth--;
                        if (depth == 0) { end = k; break; }
                    }
                    k++;
                }
                if (end > brace)
                {
                    triConfig = remainder.Substring(tagStart, end - tagStart + 1);
                    remainder = end + 1 < remainder.Length ? remainder.Substring(end + 1) : "";
                }
            }
            if (remainder.StartsWith("#")) remainder = remainder.Substring(1);

            // 提取可选 [TRU]{...}（含 [TRU] 标签，供 TriggerActionRuleConfig.Parse 使用）
            if (remainder.StartsWith("[" + p10TriggerRuleConfigTag + "]"))
            {
                int tagStart = remainder.IndexOf('[');
                int brace = remainder.IndexOf('{');
                int depth = 0; int k = brace; int end = -1;
                while (k < remainder.Length)
                {
                    if (remainder[k] == '{') depth++;
                    else if (remainder[k] == '}')
                    {
                        depth--;
                        if (depth == 0) { end = k; break; }
                    }
                    k++;
                }
                if (end > brace)
                {
                    truConfig = remainder.Substring(tagStart, end - tagStart + 1);
                    remainder = end + 1 < remainder.Length ? remainder.Substring(end + 1) : "";
                }
            }
            if (remainder.StartsWith("#")) remainder = remainder.Substring(1);

            restFields = remainder.Split("#");
        }
    }
}