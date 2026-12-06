namespace FrameSyncBattle
{
    /// <summary>
    /// [SSEL] 技能获得类型（与 Stat 事件的 SelType 1/2/3 对齐）。
    /// </summary>
    public enum P10SkillObtainType
    {
        None = 0,
        /// <summary>1 = 属性（本期留接口，实现为空）</summary>
        Property = 1,
        /// <summary>2 = 个人（随机一名角色获得一个技能）</summary>
        Personal = 2,
        /// <summary>3 = 团队（随机一个流派的团队技能，全队生效）</summary>
        Team = 3,
    }

    /// <summary>[SSEL] 数字筛选协议：0=不限，1=仅大招。</summary>
    public enum P10SkillObtainFilter
    {
        None = 0,
        Ultimate = 1,
    }

    /// <summary>
    /// [SSEL]{获得技能类型#获得技能类别#数量#技能筛选} 解析结果。
    ///
    /// 格式与全项目词条一致：`[TAG]{内容}`，`#` 分字段、`|` 分多条。
    /// 类别语义按类型分派：
    ///   团队(3)：ClassSelectionClassType（0 = 不限流派；1 红暴击 / 2 蓝大招 / 3 绿恢复 / 4 黄被动）
    ///   个人(2)：skillLogicType（-1 = 全部；0 = Default；1 = BaseSkill 解锁；2 = CoreSkill）
    ///   属性(1)：保留字段，本期不解析（实现为空）
    ///
    /// 注意：与 `SKI`（技能施放 `[SKI]{skillKey}`）**无关**，不要混用。
    /// </summary>
    public class FsSkillObtainConfig
    {
        /// <summary>类别「全部 / 不限」（个人 = 不过滤 skillLogicType；团队 = 不限流派）。</summary>
        public const int CategoryAll = -1;

        public P10SkillObtainType ObtainType = P10SkillObtainType.None;

        /// <summary>获得技能类别；语义随 <see cref="ObtainType"/> 变化，见类注释。</summary>
        public int Category = CategoryAll;

        /// <summary>请求数量；旧配置缺省为 1。批量候选不足时发放实际可用数量。</summary>
        public int Count = 1;
        public P10SkillObtainFilter SkillFilter = P10SkillObtainFilter.None;

        /// <summary>本期支持的批量分支（数量为 1 时也走纯大招候选路径）。</summary>
        public bool IsBatchUltimate => ObtainType == P10SkillObtainType.Personal
            && Category == (int)P10SkillLogicType.BaseSkill
            && Count > 0 && SkillFilter == P10SkillObtainFilter.Ultimate;

        /// <summary>
        /// 团队批量分支：随机获得 <see cref="Count"/> 个不同的阵营技能（全队生效）。
        /// 数量为 1 时仍走旧单张路径，保持原随机序列与行为不变。
        /// </summary>
        public bool IsBatchTeam => ObtainType == P10SkillObtainType.Team
            && Count > 1 && SkillFilter == P10SkillObtainFilter.None;

        /// <summary>任一预抽列表批量分支（个人大招 / 团队阵营技能）。</summary>
        public bool IsBatch => IsBatchUltimate || IsBatchTeam;

        public bool IsNull()
        {
            return ObtainType == P10SkillObtainType.None;
        }

        public static FsSkillObtainConfig Parse(string config)
        {
            var data = new FsSkillObtainConfig();
            if (string.IsNullOrEmpty(config))
                return data;

            var segs = P10ConfigUtils.P10ParseConfig(config, P10ConfigUtils.P10SkillObtainConfigTag);
            if (segs == null || segs.Length == 0)
                return data;

            // 本期只取第一条（多条 SSEL 为预留能力）
            var parts = P10ConfigUtils.Split2ConfigProperty(segs[0]);
            if (parts.Length < 1 || string.IsNullOrEmpty(parts[0]))
            {
                FsDebug.LogError($"[SSEL] 解析失败：缺少获得技能类型，原始: {config}");
                return data;
            }

            if (!int.TryParse(parts[0], out var typeRaw))
            {
                FsDebug.LogError($"[SSEL] 解析失败：获得技能类型非整数，原始: {config}");
                return data;
            }

            if (typeRaw < (int)P10SkillObtainType.Property || typeRaw > (int)P10SkillObtainType.Team)
            {
                FsDebug.LogError($"[SSEL] 解析失败：获得技能类型应为 1(属性)/2(个人)/3(团队)，实际 {typeRaw}，原始: {config}");
                return data;
            }

            data.ObtainType = (P10SkillObtainType)typeRaw;

            // 类别：缺省 = 全部 / 不限
            data.Category = CategoryAll;
            if (parts.Length >= 2 && !string.IsNullOrEmpty(parts[1]) && int.TryParse(parts[1], out var category))
                data.Category = category;

            // 一/二字段保留旧解析、默认值和容错；扩展格式必须全部是合法数字，不能降级奖励。
            if (parts.Length > 2)
            {
                if (parts.Length > 4
                    || !int.TryParse(parts[1], out var extendedCategory)
                    || !int.TryParse(parts[2], out var count) || count <= 0)
                {
                    FsDebug.LogError($"[SSEL] 扩展配置无效：需要数字类别、正整数数量，最多四字段，原始: {config}");
                    return new FsSkillObtainConfig();
                }

                int filter = 0;
                if (parts.Length == 4 && (!int.TryParse(parts[3], out filter) || filter < 0 || filter > 1))
                {
                    FsDebug.LogError($"[SSEL] 技能筛选应为 0(不限)/1(仅大招)，原始: {config}");
                    return new FsSkillObtainConfig();
                }

                data.Category = extendedCategory;
                data.Count = count;
                data.SkillFilter = (P10SkillObtainFilter)filter;
                bool supportedSingle = count == 1 && filter == 0
                    && ((data.ObtainType == P10SkillObtainType.Personal && extendedCategory >= -1 && extendedCategory <= 2)
                        || (data.ObtainType == P10SkillObtainType.Team && extendedCategory >= -1 && extendedCategory <= 4));
                // 2026-11-27：团队分支支持批量获得 N 个不同阵营技能（[SSEL]{3#0#N}）。
                // 数量为 1 仍走上面的旧单张路径；团队不参与「仅大招」筛选。
                bool supportedTeamBatch = data.IsBatchTeam
                    && extendedCategory >= -1 && extendedCategory <= 4;
                if (!data.IsBatchUltimate && !supportedTeamBatch && !supportedSingle)
                {
                    FsDebug.LogError($"[SSEL] 未支持的组合：仅支持旧单张奖励、个人基础解锁+仅大招+正整数数量、团队阵营技能+正整数数量，原始: {config}");
                    return new FsSkillObtainConfig();
                }
            }

            switch (data.ObtainType)
            {
                case P10SkillObtainType.Team:
                    // 团队：0 与 -1 都表示不限流派，统一归一到 0
                    if (data.Category < 0)
                        data.Category = 0;
                    if (data.Category > 4)
                        FsDebug.LogError($"[SSEL] 团队类别(ClassType)应在 0~4(0=不限)，实际 {data.Category}，原始: {config}");
                    break;

                case P10SkillObtainType.Personal:
                    if (data.Category < CategoryAll || data.Category > (int)P10SkillLogicType.CoreSkill)
                        FsDebug.LogError($"[SSEL] 个人类别(skillLogicType)应为 -1(全部)/0(Default)/1(BaseSkill)/2(CoreSkill)，实际 {data.Category}，原始: {config}");
                    break;

                case P10SkillObtainType.Property:
                    FsDebug.LogWarning($"[SSEL] 属性类型本期未实现（接口留空），配置已忽略: {config}");
                    break;
            }

            return data;
        }
    }
}
