using System.Collections.Generic;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// 技能/伤害来源细分类型。
    ///
    /// 粗粒度（普通攻击 / 大招 / 被动）见 <see cref="FsDamageInfoTag"/> 的
    /// IsSkillAttack / IsFinalSkill / IsPassiveSkill；本枚举只把「被动」再细分：
    ///   角色base技能被动   = 英雄原生被动（HeroStarSkill / Player.tsv），含用「解锁卡」解锁出来的原生被动
    ///   角色升级技能被动   = 个人三选一卡（P10BattleSkillSelection 的 tmpl_new_skill）授予的被动
    ///   团队被动           = 流派团队卡（P10BattleClassSelection）授予的技能，色 = ClassType
    ///
    /// ⚠「角色技能被动」= 角色base技能被动 ∪ 角色升级技能被动，是**筛选器/标签层**的并集
    /// （见 TriggerSkillFilter.IsCharacterSkillPassive 与 FsDamageInfoTag.IsCharacterSkillPassive），
    /// 不是本枚举的成员——单次伤害的来源必然落在 base 或 upgrade 之一。
    ///
    /// 强化卡（tmpl_mod_dmg / tmpl_mod_buff / tmpl_prop 等）本身不造成伤害，不参与分类。
    /// </summary>
    public enum P10SkillSourceKind
    {
        None = 0,
        /// <summary>普通攻击</summary>
        NormalAttack = 1,
        /// <summary>大招</summary>
        FinalSkill = 2,
        /// <summary>角色base技能被动（英雄原生被动）</summary>
        CharacterBasePassive = 3,
        /// <summary>角色升级技能被动（个人三选一卡授予）</summary>
        CharacterUpgradePassive = 4,
        /// <summary>团队被动（流派色未知）</summary>
        TeamPassive = 5,
        /// <summary>团队红被动（暴击）</summary>
        TeamPassiveRed = 6,
        /// <summary>团队蓝被动（大招）</summary>
        TeamPassiveBlue = 7,
        /// <summary>团队绿被动（恢复）</summary>
        TeamPassiveGreen = 8,
        /// <summary>团队黄被动（被动）</summary>
        TeamPassiveYellow = 9,
    }

    public static class P10SkillSourceKindExt
    {
        /// <summary>是否为团队被动（含四色）。用于「团队被动·不限色」筛选。</summary>
        public static bool IsTeamPassive(this P10SkillSourceKind kind)
        {
            return kind >= P10SkillSourceKind.TeamPassive && kind <= P10SkillSourceKind.TeamPassiveYellow;
        }

        /// <summary>是否为角色被动（base ∪ 升级）。用于「角色技能被动」筛选。</summary>
        public static bool IsCharacterPassiveKind(this P10SkillSourceKind kind)
        {
            return kind == P10SkillSourceKind.CharacterBasePassive
                || kind == P10SkillSourceKind.CharacterUpgradePassive;
        }

        /// <summary>是否为被动（角色base / 角色升级 / 团队）。</summary>
        public static bool IsPassiveKind(this P10SkillSourceKind kind)
        {
            return kind >= P10SkillSourceKind.CharacterBasePassive && kind <= P10SkillSourceKind.TeamPassiveYellow;
        }

        /// <summary>
        /// 是否为角色技能（普通攻击 ∪ 大招 ∪ 角色被动 base/升级）。用于「技能为角色技能」筛选。
        /// ⚠ 团队/流派被动（TeamPassive*）不算角色技能。
        /// </summary>
        public static bool IsCharacterSkillKind(this P10SkillSourceKind kind)
        {
            return kind == P10SkillSourceKind.NormalAttack
                || kind == P10SkillSourceKind.FinalSkill
                || kind.IsCharacterPassiveKind();
        }

        /// <summary>ClassSelectionClassType（1红暴击/2蓝大招/3绿恢复/4黄被动）→ 团队被动细分类型。</summary>
        public static P10SkillSourceKind ToTeamPassiveKind(ClassSelectionClassType classType)
        {
            switch (classType)
            {
                case ClassSelectionClassType.RedCrit: return P10SkillSourceKind.TeamPassiveRed;
                case ClassSelectionClassType.BlueUltimate: return P10SkillSourceKind.TeamPassiveBlue;
                case ClassSelectionClassType.GreenRecovery: return P10SkillSourceKind.TeamPassiveGreen;
                case ClassSelectionClassType.YellowPassive: return P10SkillSourceKind.TeamPassiveYellow;
                default: return P10SkillSourceKind.TeamPassive;
            }
        }

        /// <summary>中文显示名（日志 / 调试工具 / 报告用）。</summary>
        public static string GetDisplayName(this P10SkillSourceKind kind)
        {
            switch (kind)
            {
                case P10SkillSourceKind.NormalAttack: return "普通攻击";
                case P10SkillSourceKind.FinalSkill: return "大招";
                case P10SkillSourceKind.CharacterBasePassive: return "角色base技能被动";
                case P10SkillSourceKind.CharacterUpgradePassive: return "角色升级技能被动";
                case P10SkillSourceKind.TeamPassive: return "团队被动";
                case P10SkillSourceKind.TeamPassiveRed: return "团队红被动";
                case P10SkillSourceKind.TeamPassiveBlue: return "团队蓝被动";
                case P10SkillSourceKind.TeamPassiveGreen: return "团队绿被动";
                case P10SkillSourceKind.TeamPassiveYellow: return "团队黄被动";
                default: return "无";
            }
        }
    }

    /// <summary>
    /// 技能 → <see cref="P10SkillSourceKind"/> 分类器。
    ///
    /// 数据来源（索引在 P10DataService.ConfigDataConvertInit 末尾构建）：
    ///   1) 团队技能色索引：P10BattleClassSelection 中 **tmpl_new_skill** 行的 SkillRef / SkillRefSec
    ///      → ClassSelectionClassType。<b>ClassType 是团队被动色归属的权威依据</b>。
    ///      刻意只取 tmpl_new_skill：tmpl_mod_dmg 的 SkillRef 是「被修改的目标技能」，
    ///      若一并入索引，会把被强化的普攻/大招误判成团队被动。
    ///   2) 个人卡升级技能集：P10BattleSkillSelection 中 tmpl_new_skill 行的 SkillRef / SkillRefSec，
    ///      且该 key 能查到 HeroId != 0 的技能行（过滤掉 SKIG_* 组 key 等非技能项）。
    ///      注意：**解锁卡**用的是 tmpl_new_skill_group，运行时拿到的是英雄原生技能 key，
    ///      因此不落此集合 → 归「角色base技能被动」。
    ///
    /// 索引未构建（编辑器静态路径 / 纯日志路径）时退化为 key 命名兜底 + SkillType 兜底，不抛异常。
    /// </summary>
    public static class P10SkillSourceClassifier
    {
        /// <summary>P10BattleSkillParameter / P10BattleSkillSelection 的「解锁/新增技能」模板名。</summary>
        private const string NewSkillTemplate = "tmpl_new_skill";

        /// <summary>团队（流派）技能 key 前缀。</summary>
        private const string ClassSkillKeyPrefix = "SKI_CSL_";

        /// <summary>
        /// ClassSelection 中「**授予**技能」的模板（其 SkillRef 指向团队技能本身）。
        /// ⚠ 只列授予类：tmpl_mod_dmg / tmpl_cast_buff / tmpl_mod_buff 的 SkillRef 是「被修改的目标技能」
        /// （可能是英雄普攻/大招），绝不能算团队技能；tmpl_prop 是属性卡，无技能。
        /// </summary>
        private static readonly string[] TeamGrantTemplates =
        {
            NewSkillTemplate,        // tmpl_new_skill
            "tmpl_new_skill_group",
            "tmpl_team_prop_skill",
        };

        /// <summary>技能 key → 团队被动细分类型（权威来源：ClassSelection.ClassType）。</summary>
        private static readonly Dictionary<string, P10SkillSourceKind> s_TeamSkillKindMap =
            new Dictionary<string, P10SkillSourceKind>();

        /// <summary>团队技能 key 集合（不限色；由 ClassSelection 授予类模板的 SkillRef 汇总）。</summary>
        private static readonly HashSet<string> s_TeamSkillKeys = new HashSet<string>();

        /// <summary>个人三选一升级卡授予的技能 key 集合（角色升级技能被动候选）。</summary>
        private static readonly HashSet<string> s_PersonalUpgradeSkillKeys = new HashSet<string>();

        /// <summary>英雄 Id 集合（角色技能判定用，权威表：HeroStarSkill.HeroID）。</summary>
        private static readonly HashSet<string> s_HeroIds = new HashSet<string>();

        /// <summary>索引是否已构建。</summary>
        public static bool IsIndexBuilt { get; private set; }

        /// <summary>
        /// 构建静态索引。由 P10DataService.ConfigDataConvertInit 在全部技能参数载入完成后调用。
        /// 可重复调用（幂等）。
        /// </summary>
        public static void BuildIndex(
            DRP10BattleClassSelection[] classSelections,
            DRP10BattleSkillSelection[] skillSelections,
            DRP10BattleSkillParameter[] skillParameters)
        {
            s_TeamSkillKindMap.Clear();
            s_TeamSkillKeys.Clear();
            s_PersonalUpgradeSkillKeys.Clear();

            // 1) 团队技能色索引（权威 = ClassType）+ 团队技能 key 全集（不限色，含无颜色细分的授予模板）
            if (classSelections != null)
            {
                for (int i = 0; i < classSelections.Length; i++)
                {
                    var row = classSelections[i];
                    if (row == null) continue;

                    var kind = P10SkillSourceKindExt.ToTeamPassiveKind((ClassSelectionClassType)row.ClassType);
                    if (NewSkillTemplate.Equals(row.TemplateType))
                        AddRefs(s_TeamSkillKindMap, row.SkillRef, kind);
                    if (NewSkillTemplate.Equals(row.TemplateTypeSec))
                        AddRefs(s_TeamSkillKindMap, row.SkillRefSec, kind);

                    // 团队技能全集：授予类模板的引用都算团队技能（颜色细分仍只取 tmpl_new_skill，行为不变）
                    if (IsTeamGrantTemplate(row.TemplateType))
                        AddRefs(s_TeamSkillKeys, row.SkillRef);
                    if (IsTeamGrantTemplate(row.TemplateTypeSec))
                        AddRefs(s_TeamSkillKeys, row.SkillRefSec);
                }
            }

            // 2) 个人卡升级技能集：只收「能查到技能行且 HeroId != 0」的 key
            var heroBoundSkillKeys = new HashSet<string>();
            if (skillParameters != null)
            {
                for (int i = 0; i < skillParameters.Length; i++)
                {
                    var p = skillParameters[i];
                    if (p == null || string.IsNullOrEmpty(p.Key)) continue;
                    if (string.IsNullOrEmpty(p.HeroId) || p.HeroId == "0") continue;
                    heroBoundSkillKeys.Add(p.Key);
                }
            }

            if (skillSelections != null)
            {
                for (int i = 0; i < skillSelections.Length; i++)
                {
                    var row = skillSelections[i];
                    if (row == null) continue;

                    if (NewSkillTemplate.Equals(row.TemplateType))
                        AddRefs(s_PersonalUpgradeSkillKeys, row.SkillRef, heroBoundSkillKeys);
                    if (NewSkillTemplate.Equals(row.TemplateTypeSec))
                        AddRefs(s_PersonalUpgradeSkillKeys, row.SkillRefSec, heroBoundSkillKeys);
                }
            }

            IsIndexBuilt = true;
        }

        /// <summary>清空索引（战斗数据重载 / 测试用）。</summary>
        public static void ClearIndex()
        {
            s_TeamSkillKindMap.Clear();
            s_TeamSkillKeys.Clear();
            s_PersonalUpgradeSkillKeys.Clear();
            s_HeroIds.Clear();
            IsIndexBuilt = false;
        }

        /// <summary>该模板是否为「授予团队技能」的模板（见 <see cref="TeamGrantTemplates"/>）。</summary>
        private static bool IsTeamGrantTemplate(string templateType)
        {
            if (string.IsNullOrEmpty(templateType)) return false;

            for (int i = 0; i < TeamGrantTemplates.Length; i++)
            {
                if (TeamGrantTemplates[i].Equals(templateType)) return true;
            }
            return false;
        }

        /// <summary>
        /// 该技能 key 是否为**团队技能**（流派卡授予的技能，或 SKI_CSL_* 命名兜底）。
        /// 「角色技能」判定必须先过这一关：**角色技能不包括团队技能**。
        /// </summary>
        public static bool IsTeamSkillKey(string skillKey)
        {
            if (string.IsNullOrEmpty(skillKey)) return false;

            return s_TeamSkillKeys.Contains(skillKey) || skillKey.StartsWith(ClassSkillKeyPrefix);
        }

        /// <summary>
        /// 「角色技能」判定（TRI 技能筛选 23 与特殊条件 20007 共用同一口径）：
        /// ① **不是团队技能**（流派卡授予的技能 / SKI_CSL_* 命名）；
        /// ② 分类为普攻 / 大招 / 角色被动（base·升级）——团队被动、团队其他技能一律不算。
        /// ⚠ 本判定不要求绑定英雄（那是 20007 的额外约束，见 <see cref="IsHeroBoundCharacterSkill"/>）。
        /// </summary>
        public static bool IsCharacterSkill(SkillBase skill)
        {
            if (skill == null)
                return false;

            if (IsTeamSkillKey(skill.Key))
                return false;

            return Classify(skill.Key, skill.SkillType).IsCharacterSkillKind();
        }

        /// <summary>
        /// 构建英雄 Id 索引（角色技能判定用）。由 P10DataService.ConfigDataConvertInit 调用，可重复调用（幂等）。
        /// 【为什么不用技能参数的 HeroId != 0 直接判】怪物技能的 HeroId 列填的是**怪物自身 Id**（如 1103004），
        /// 并非 0；只有命中英雄表（HeroStarSkill.HeroID）才是真正的「角色（英雄）技能」。
        /// </summary>
        public static void BuildHeroIndex(DRHeroStarSkill[] heroStarSkills)
        {
            s_HeroIds.Clear();
            if (heroStarSkills == null) return;

            for (int i = 0; i < heroStarSkills.Length; i++)
            {
                var row = heroStarSkills[i];
                if (row == null || row.HeroID == 0) continue;
                s_HeroIds.Add(row.HeroID.ToString());
            }
        }

        /// <summary>HeroId 字符串是否属于英雄表（空 / "0" / 怪物 Id → false）。</summary>
        public static bool IsHeroId(string heroId)
        {
            return !string.IsNullOrEmpty(heroId) && s_HeroIds.Contains(heroId);
        }

        /// <summary>
        /// 「绑定英雄的角色技能」判定（TRI 特殊条件 20007 的来源技能口径）：
        /// ① 是角色技能（见 <see cref="IsCharacterSkill"/>，**不含团队技能**）；
        /// ② 技能参数的 HeroId 命中英雄表（排除怪物技能、无归属的事件/契约技能）。
        /// </summary>
        public static bool IsHeroBoundCharacterSkill(SkillBase skill)
        {
            if (!IsCharacterSkill(skill))
                return false;

            return IsHeroId(skill.SkillParamData?.HeroId);
        }

        /// <summary>
        /// 分类入口：技能 key + 技能类型 → 来源细分类型。
        /// 与既有 BindSkill 语义保持一致：未知/其他技能类型按普通攻击处理。
        /// </summary>
        public static P10SkillSourceKind Classify(string skillKey, P10BattleSkillType skillType)
        {
            if (!string.IsNullOrEmpty(skillKey))
            {
                // 1) 权威：ClassSelection.ClassType
                if (s_TeamSkillKindMap.TryGetValue(skillKey, out var teamKind))
                    return teamKind;

                // 2) 兜底防漏：SKI_CSL_ 前缀但未命中索引（新增团队技能未挂 tmpl_new_skill 卡时）
                if (skillKey.StartsWith(ClassSkillKeyPrefix))
                    return ClassifyTeamSkillByName(skillKey);

                // 3) 个人三选一升级卡授予的被动 = 角色升级技能被动
                //    （升级卡也可能授予普攻/大招变体，此时按技能类型走）
                if (IsPassiveSkillType(skillType) && s_PersonalUpgradeSkillKeys.Contains(skillKey))
                    return P10SkillSourceKind.CharacterUpgradePassive;
            }

            return KindFromSkillType(skillType);
        }

        /// <summary>
        /// 按技能类型落粗粒度类型：被动一律 角色base技能被动。
        /// ⚠ 这是被动兜底分支：不属于任何个人升级卡 / 团队卡的被动（例如战斗事件技能
        /// `SKI_pact_*`，HeroId 为空）也会落此桶。
        /// </summary>
        public static P10SkillSourceKind KindFromSkillType(P10BattleSkillType skillType)
        {
            switch (skillType)
            {
                case P10BattleSkillType.Final:
                    return P10SkillSourceKind.FinalSkill;
                case P10BattleSkillType.TeamPassive:
                case P10BattleSkillType.TeamPassiveSkill:
                    return P10SkillSourceKind.TeamPassive;
                case P10BattleSkillType.Passive:
                case P10BattleSkillType.PassiveSkill:
                    return P10SkillSourceKind.CharacterBasePassive;
                default:
                    // Attack / WorkSkill / None / 其他：与 FsDamageInfo.BindSkill 既有兜底一致（按技能攻击）
                    return P10SkillSourceKind.NormalAttack;
            }
        }

        /// <summary>是否被动技能类型（Passive / PassiveSkill）。</summary>
        public static bool IsPassiveSkillType(P10BattleSkillType skillType)
        {
            return skillType == P10BattleSkillType.Passive || skillType == P10BattleSkillType.PassiveSkill
                || skillType == P10BattleSkillType.TeamPassive || skillType == P10BattleSkillType.TeamPassiveSkill;
        }

        /// <summary>
        /// 命名兜底：SKI_CSL_&lt;色&gt;_xxx，色 token 为 Crit(红) / Ulta(蓝) / Heal(绿) / Pasv|Pass(黄)。
        /// 注意：Class.tsv 里黄流派同时存在 Pasv 与 Pass 两套拼写；无法识别时返回「团队被动」。
        /// </summary>
        private static P10SkillSourceKind ClassifyTeamSkillByName(string skillKey)
        {
            var rest = skillKey.Substring(ClassSkillKeyPrefix.Length);
            int sep = rest.IndexOf('_');
            var token = sep >= 0 ? rest.Substring(0, sep) : rest;

            switch (token)
            {
                case "Crit": return P10SkillSourceKind.TeamPassiveRed;
                case "Ulta": return P10SkillSourceKind.TeamPassiveBlue;
                case "Heal": return P10SkillSourceKind.TeamPassiveGreen;
                case "Pasv":
                case "Pass": return P10SkillSourceKind.TeamPassiveYellow;
                default: return P10SkillSourceKind.TeamPassive;
            }
        }

        /// <summary>把 '|' 分隔的技能引用串写入字典（Trim / 去空）。</summary>
        private static void AddRefs(Dictionary<string, P10SkillSourceKind> map, string refs, P10SkillSourceKind kind)
        {
            if (string.IsNullOrEmpty(refs)) return;

            var parts = refs.Split('|');
            for (int i = 0; i < parts.Length; i++)
            {
                var key = parts[i]?.Trim();
                if (string.IsNullOrEmpty(key) || key == "§") continue;
                // 先到先得：同一技能被多张卡引用时保留首次归属（数据应保持唯一）
                if (!map.ContainsKey(key))
                    map.Add(key, kind);
            }
        }

        /// <summary>把 '|' 分隔的技能引用串写入集合（Trim / 去空）。</summary>
        private static void AddRefs(HashSet<string> set, string refs)
        {
            if (string.IsNullOrEmpty(refs)) return;

            var parts = refs.Split('|');
            for (int i = 0; i < parts.Length; i++)
            {
                var key = parts[i]?.Trim();
                if (string.IsNullOrEmpty(key) || key == "§") continue;
                set.Add(key);
            }
        }

        /// <summary>把 '|' 分隔的技能引用串写入集合，且只保留存在于 filter 中的项。</summary>
        private static void AddRefs(HashSet<string> set, string refs, HashSet<string> filter)
        {
            if (string.IsNullOrEmpty(refs)) return;

            var parts = refs.Split('|');
            for (int i = 0; i < parts.Length; i++)
            {
                var key = parts[i]?.Trim();
                if (string.IsNullOrEmpty(key) || key == "§") continue;
                if (filter.Contains(key))
                    set.Add(key);
            }
        }
    }
}
