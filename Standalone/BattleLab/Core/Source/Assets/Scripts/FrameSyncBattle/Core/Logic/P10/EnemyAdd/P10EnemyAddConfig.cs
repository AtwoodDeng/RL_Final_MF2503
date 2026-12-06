using System.Collections.Generic;

namespace FrameSyncBattle
{
    /// <summary>
    /// 单条 [EADD] 配置条目：怪物id#站位。
    /// </summary>
    public class P10EnemyAddEntry
    {
        /// <summary>怪物 ID（Hero 表 / P10BattleUnit.Key，如 78 系机械老鼠 <c>781101018</c>）。</summary>
        public int MonsterId;

        /// <summary>
        /// 期望站位（1~6）。0 = 未指定（交由合并逻辑按候选顺序自动选）。
        /// 配置了 1~6 之外的取值会被解析成 0，避免 SlotIDToPositionID 静默回落到 Front,1 与其它怪撞位。
        /// </summary>
        public int Slot;
    }

    /// <summary>
    /// [EADD] 敌人追加配置解析结果。
    ///
    /// 格式：<c>[EADD]{怪物id#站位|怪物id#站位|...}</c>
    /// - 站位可省略：<c>[EADD]{781101018}</c> → 自动选站位；
    /// - 站位超出 1~6 → 视为未指定（打警告），不按非法值出怪；
    /// - 语义：Adventure 选中后，**本局之后每一场战斗**都追加这些怪（没有持续时间/场数概念）。
    ///
    /// 只做结构校验；怪物 ID 是否存在于 Hero 表由应用侧
    /// （<see cref="FsBattleEnemyAddService.Add"/> 的调用方）用 <c>P10Ext.IsHeroDataExist</c> 校验，
    /// 这样本类与合并逻辑都能脱离 battle/Cfg 上下文单测。
    /// </summary>
    public class P10EnemyAddConfig
    {
        public P10EnemyAddEntry[] entries;

        public bool IsNull()
        {
            return entries == null || entries.Length == 0;
        }

        public static P10EnemyAddConfig Parse(string config)
        {
            var data = new P10EnemyAddConfig();
            if (string.IsNullOrEmpty(config))
                return data;

            // 防御：括号不匹配等畸形串时 P10ParseConfig 返回 null，不能直接取 Length。
            var segs = P10ConfigUtils.P10ParseConfig(config, P10ConfigUtils.P10EnemyAddConfigTag);
            if (segs == null)
                return data;

            var list = new List<P10EnemyAddEntry>();
            foreach (var seg in segs)
            {
                if (string.IsNullOrEmpty(seg))
                    continue;

                var parts = P10ConfigUtils.Split2ConfigProperty(seg);
                if (parts.Length < 1 || parts.Length > 2)
                {
                    FsDebug.LogError($"P10EnemyAddConfig Parse Error: 条目字段数应为 1~2(怪物id#站位)，实际 {parts.Length}，原始: {config}");
                    continue;
                }

                if (!int.TryParse(parts[0], out var monsterId) || monsterId <= 0)
                {
                    FsDebug.LogError($"P10EnemyAddConfig Parse Error: 怪物id 非正整数，原始: {config}");
                    continue;
                }

                int slot = 0;
                if (parts.Length == 2 && !string.IsNullOrEmpty(parts[1]))
                {
                    if (!int.TryParse(parts[1], out slot))
                    {
                        FsDebug.LogError($"P10EnemyAddConfig Parse Error: 站位非整数，原始: {config}");
                        continue;
                    }

                    if (slot < P10Ext.EnemyAddSlotMin || slot > P10Ext.EnemyAddSlotMax)
                    {
                        // 7/8 等越界值在 SlotIDToPositionID 里会静默回落 Front,1，直接当未指定更安全。
                        FsDebug.LogError($"P10EnemyAddConfig Parse Error: 站位应 {P10Ext.EnemyAddSlotMin}~{P10Ext.EnemyAddSlotMax}，实际 {slot}，已按未指定处理，原始: {config}");
                        slot = 0;
                    }
                }

                list.Add(new P10EnemyAddEntry { MonsterId = monsterId, Slot = slot });
            }

            data.entries = list.ToArray();
            return data;
        }
    }
}
