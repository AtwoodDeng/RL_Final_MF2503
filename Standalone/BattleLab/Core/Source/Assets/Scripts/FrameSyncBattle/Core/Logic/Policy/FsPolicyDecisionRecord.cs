using System.Collections.Generic;

namespace FrameSyncBattle
{
    /// <summary>
    /// 决策记录的 DTO（宿主负责落盘/打点；Core 只负责组装与序列化）。
    ///
    /// 序列化约束：Core 不引用任何 .NET/引擎侧 JSON 库（Unity 2022.3 的运行时装不到 .NET 那套，
    /// 引擎自带的序列化工具又属于表现层类型），因此 <see cref="ToNdjson"/> 手写单行 JSON。
    /// 字段名与总体方案 §2.5 的 decisions.ndjson 对齐（本文只实现 P1a 需要的子集）。
    ///
    /// 另外提供两个稳定 hash 工具（FNV-1a 32），供候选指纹与随机种子复用：
    /// - <see cref="ComputeCandidateHash"/>：与顺序无关的候选集合指纹（按 Key 排序后拼接）；
    /// - <see cref="Mix"/>：把任意 int 混入 hash（策略自持种子用）。
    /// </summary>
    public sealed class FsPolicyDecisionRecord
    {
        /// <summary>schema 版本（字段只增不改时递增）。</summary>
        public int SchemaVersion = 1;

        /// <summary>决策发生时的逻辑帧号。</summary>
        public int Frame;

        /// <summary>本次交互的事件 Id（升级链为 0）。</summary>
        public long EventId;

        /// <summary>当前波次内第几轮（0 基）。</summary>
        public int RoundIndex;

        /// <summary>FSM 事件块键（如 "P10BattleEvent_Stat_Block"）。</summary>
        public string BlockKey;

        /// <summary>决策种类。</summary>
        public FsSelectionKind Kind;

        /// <summary>候选快照（只记录 key/slot/rarity 等做复盘所需字段）。</summary>
        public List<FsSelectionOption> Options = new List<FsSelectionOption>();

        /// <summary>被选中的 slot（EnumChoice 场景为枚举值）。</summary>
        public int ChosenSlot = -1;

        /// <summary>被选中的候选 key（稳定身份；缺失时为 null）。</summary>
        public string ChosenKey;

        /// <summary>最终写回 cmd.BlockReturn 的编码值。</summary>
        public int ChosenCode;

        /// <summary>做出该决策的策略名。</summary>
        public string PolicyName;

        /// <summary>策略给出的理由（可为 null）。</summary>
        public string Reason;

        /// <summary>候选集合指纹（FNV-1a 32；对拍时先比它，再比选择）。</summary>
        public int CandidateHash;

        /// <summary>
        /// 候选集合指纹：按 Key 字典序排序后以 '\n' 拼接做 FNV-1a 32。
        /// 与候选顺序无关；key 为空时用 "#slot{n}" 占位，保证仍可比较。
        /// </summary>
        public static int ComputeCandidateHash(IReadOnlyList<FsSelectionOption> options)
        {
            if (options == null || options.Count == 0) return 0;

            var keys = new string[options.Count];
            for (int i = 0; i < options.Count; i++)
            {
                var opt = options[i];
                string key = opt != null && !string.IsNullOrEmpty(opt.Key) ? opt.Key : "#slot" + i;
                keys[i] = key;
            }
            System.Array.Sort(keys, System.StringComparer.Ordinal);

            unchecked
            {
                uint h = 2166136261u;
                for (int i = 0; i < keys.Length; i++)
                {
                    string key = keys[i];
                    for (int c = 0; c < key.Length; c++)
                    {
                        h ^= key[c];
                        h *= 16777619u;
                    }
                    h ^= (uint)'\n';
                    h *= 16777619u;
                }
                return (int)(h & 0x7FFFFFFF);
            }
        }

        /// <summary>FNV-1a 32 单值混合（策略自持种子用；跨平台稳定，不依赖 string.GetHashCode）。</summary>
        public static int Mix(int hash, int value)
        {
            unchecked
            {
                uint h = (uint)hash;
                h ^= (uint)value;
                h *= 16777619u;
                h ^= h >> 13;
                return (int)(h & 0x7FFFFFFF);
            }
        }

        /// <summary>
        /// 单行 JSON（NDJSON）。字段名与总体方案 §2.5 对齐；数值用 InvariantCulture，
        /// 字符串做 JSON 转义（引号/反斜杠/控制字符），中文原样输出（UTF-8）。
        /// </summary>
        public string ToNdjson()
        {
            var sb = new System.Text.StringBuilder(256);
            sb.Append('{');
            AppendIntField(sb, "schemaVersion", SchemaVersion); sb.Append(',');
            AppendIntField(sb, "frame", Frame); sb.Append(',');
            AppendStringField(sb, "kind", Kind.ToString()); sb.Append(',');
            AppendLongField(sb, "eventId", EventId); sb.Append(',');
            AppendIntField(sb, "roundIndex", RoundIndex); sb.Append(',');
            AppendStringField(sb, "blockKey", BlockKey); sb.Append(',');
            AppendStringField(sb, "policy", PolicyName); sb.Append(',');
            AppendIntField(sb, "chosenSlot", ChosenSlot); sb.Append(',');
            AppendStringField(sb, "chosenKey", ChosenKey); sb.Append(',');
            AppendIntField(sb, "chosenCode", ChosenCode); sb.Append(',');
            AppendIntField(sb, "candidateHash", CandidateHash); sb.Append(',');
            AppendStringField(sb, "reason", Reason); sb.Append(',');
            sb.Append("\"options\":[");
            if (Options != null)
            {
                for (int i = 0; i < Options.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    var opt = Options[i];
                    if (opt == null)
                    {
                        sb.Append("null");
                        continue;
                    }
                    sb.Append('{');
                    AppendIntField(sb, "slot", opt.Slot); sb.Append(',');
                    AppendStringField(sb, "key", opt.Key); sb.Append(',');
                    AppendStringField(sb, "characterId", opt.CharacterId); sb.Append(',');
                    AppendIntField(sb, "rarity", opt.Rarity); sb.Append(',');
                    sb.Append("\"selectable\":").Append(opt.Selectable ? "true" : "false");
                    sb.Append('}');
                }
            }
            sb.Append("]}");
            return sb.ToString();
        }

        private static void AppendIntField(System.Text.StringBuilder sb, string name, int value)
        {
            sb.Append('"').Append(name).Append("\":").Append(value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        private static void AppendLongField(System.Text.StringBuilder sb, string name, long value)
        {
            sb.Append('"').Append(name).Append("\":").Append(value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        private static void AppendStringField(System.Text.StringBuilder sb, string name, string value)
        {
            sb.Append('"').Append(name).Append("\":");
            if (value == null)
            {
                sb.Append("null");
                return;
            }
            AppendEscaped(sb, value);
        }

        /// <summary>JSON 字符串转义（最小实现：引号、反斜杠、控制字符；中文原样）。</summary>
        private static void AppendEscaped(System.Text.StringBuilder sb, string value)
        {
            sb.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            sb.Append('"');
        }

        public override string ToString()
        {
            return "decision{kind=" + Kind + " policy=" + (PolicyName ?? "<null>") +
                   " slot=" + ChosenSlot + " code=" + ChosenCode + " key=" + (ChosenKey ?? "<null>") + "}";
        }
    }
}
