using System.Collections.Generic;

namespace FrameSyncBattle
{
    /// <summary>
    /// 单条 [BBUF] 配置条目：buffKey#施放范围#持续场数。
    /// </summary>
    public class P10BBufEntry
    {
        public string BuffKey;
        /// <summary>施放范围：0 无单位（不施放）、1 全体存活友方、2 全体存活敌方、3 全场单位（含友方与敌方）。</summary>
        public int Scope;
        /// <summary>持续场数（>= 1），表示连续生效的战斗场数。</summary>
        public int Battles;
    }

    /// <summary>
    /// [BBUF] 战前施放 Buff 缓存配置解析结果。
    /// 格式：[BBUF]{buffKey#施放范围#持续场数|buffKey#施放范围#持续场数|...}
    ///
    /// 只做结构校验（字段数、整数格式、范围 0~3、场数 >= 1）；
    /// buffKey 是否存在于缓存服务 Add 时（拥有 battle 上下文）再做 GetBuffData 校验。
    /// </summary>
    public class P10BBufConfig
    {
        public P10BBufEntry[] entries;

        public bool IsNull()
        {
            return entries == null || entries.Length == 0;
        }

        public static P10BBufConfig Parse(string config)
        {
            var data = new P10BBufConfig();
            if (string.IsNullOrEmpty(config))
                return data;

            // 防御：括号不匹配等畸形串时 P10ParseConfig 返回 null，不能直接取 Length。
            var segs = P10ConfigUtils.P10ParseConfig(config, P10ConfigUtils.P10BBufConfigTag);
            if (segs == null)
                return data;

            var list = new List<P10BBufEntry>();
            foreach (var seg in segs)
            {
                if (string.IsNullOrEmpty(seg))
                    continue;

                var parts = P10ConfigUtils.Split2ConfigProperty(seg);
                if (parts.Length != 3)
                {
                    FsDebug.LogError($"P10BBufConfig Parse Error: 条目字段数应为 3(buffKey#范围#场数)，实际 {parts.Length}，原始: {config}");
                    continue;
                }

                var buffKey = parts[0];
                if (string.IsNullOrEmpty(buffKey))
                {
                    FsDebug.LogError($"P10BBufConfig Parse Error: buffKey 为空，原始: {config}");
                    continue;
                }

                if (!int.TryParse(parts[1], out var scope) || !int.TryParse(parts[2], out var battles))
                {
                    FsDebug.LogError($"P10BBufConfig Parse Error: 范围/场数非整数，原始: {config}");
                    continue;
                }

                if (scope < 0 || scope > 3)
                {
                    FsDebug.LogError($"P10BBufConfig Parse Error: 施放范围应 0~3，实际 {scope}，原始: {config}");
                    continue;
                }

                if (battles < 1)
                {
                    FsDebug.LogError($"P10BBufConfig Parse Error: 持续场数应 >= 1，实际 {battles}，原始: {config}");
                    continue;
                }

                list.Add(new P10BBufEntry { BuffKey = buffKey, Scope = scope, Battles = battles });
            }

            data.entries = list.ToArray();
            return data;
        }
    }
}
