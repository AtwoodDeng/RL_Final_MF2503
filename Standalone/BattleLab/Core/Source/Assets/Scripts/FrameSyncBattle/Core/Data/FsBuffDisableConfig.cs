using System.Collections.Generic;

namespace FrameSyncBattle
{
    /// <summary>
    /// Buff 禁用类型（非 Flags，纯枚举值）
    /// 对应数据表 [DIS]{X} 中的 X 值
    /// </summary>
    public enum P10BuffDisableType
    {
        /// <summary>缴械（禁止攻击）→ FsUnitStateFlag.Disarm</summary>
        Disarm  = 1,
        /// <summary>沉默（禁止施放大招；不禁普通攻击与被动）→ FsUnitStateFlag.Silence</summary>
        Silence = 2,
        /// <summary>禁足（禁止移动）→ FsUnitStateFlag.Root</summary>
        Root    = 3,
        /// <summary>破坏（禁止被动触发）→ FsUnitStateFlag.Break</summary>
        Break   = 4,
    }

    /// <summary>
    /// Buff 禁用配置，解析 [DIS]{X} 格式
    /// 类似 FsUnitPropertyModifyConfig 的模式
    /// </summary>
    public struct FsBuffDisableConfig
    {
        /// <summary>禁用类型列表（可能多个，由 | 分隔）</summary>
        public P10BuffDisableType[] DisableTypes;

        public bool IsNull()
        {
            return DisableTypes == null || DisableTypes.Length == 0;
        }

        /// <summary>
        /// 解析 [DIS]{1|2|3} → P10BuffDisableType[]
        /// </summary>
        public static FsBuffDisableConfig Parse(string config)
        {
            FsBuffDisableConfig data = new();
            var parts = P10ConfigUtils.P10ParseConfig(config, P10ConfigUtils.P10DisableConfigTag);
            if (parts == null || parts.Length == 0)
                return data;

            var list = new List<P10BuffDisableType>();
            foreach (var p in parts)
            {
                list.Add((P10BuffDisableType)int.Parse(p));
            }
            data.DisableTypes = list.ToArray();
            return data;
        }

        /// <summary>
        /// 将 P10BuffDisableType 映射为 FsUnitStateFlag
        /// </summary>
        public FsUnitStateFlag ToStateFlags()
        {
            FsUnitStateFlag result = 0;
            if (DisableTypes == null)
                return result;

            foreach (var dt in DisableTypes)
            {
                switch (dt)
                {
                    case P10BuffDisableType.Disarm:  result |= FsUnitStateFlag.Disarm; break;
                    case P10BuffDisableType.Silence: result |= FsUnitStateFlag.Silence; break;
                    case P10BuffDisableType.Root:    result |= FsUnitStateFlag.Root; break;
                    case P10BuffDisableType.Break:   result |= FsUnitStateFlag.Break; break;
                }
            }
            return result;
        }

        public override string ToString()
        {
            if (IsNull())
                return "[DIS]{}";
            return $"[DIS]{{{string.Join("|", DisableTypes)}}}";
        }
    }
}
