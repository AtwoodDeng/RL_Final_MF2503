using System.Collections.Generic;

namespace FrameSyncBattle
{
    /// <summary>
    /// Adventure [EADD] 后续波次追加敌方单位缓存。
    ///
    /// 由 <see cref="FsBattleLogic"/> 持有（每场战斗新建实例，非跨局静态）。
    /// Adventure 选中后追加记录，之后**每一场 Fight 战斗**出怪时按站位填充合并这些怪物；
    /// 与 <see cref="FsBattleBuffCacheService"/> 的区别：**没有持续场数**，
    /// 一旦选中即整局累积生效（与 PMO 属性的"整局有效"口径一致）。
    ///
    /// 本类不做表校验（保持可单测）；怪物 ID 是否存在由调用方
    /// 用 <c>P10Ext.IsHeroDataExist</c> 先行校验后再 Add。
    /// </summary>
    public class FsBattleEnemyAddService
    {
        public FsBattleLogic RefBattle { get; private set; }

        /// <summary>整局累积的追加条目（按加入顺序，出怪时依次分配站位）。</summary>
        private readonly List<P10EnemyAddEntry> _entries = new List<P10EnemyAddEntry>();

        public FsBattleEnemyAddService(FsBattleLogic battle)
        {
            RefBattle = battle;
        }

        /// <summary>已登记的追加条目数量（0 = 未选择过任何追加效果）。</summary>
        public int Count => _entries.Count;

        /// <summary>
        /// Adventure 选中后追加记录。空配置/空条目直接跳过。
        /// </summary>
        /// <param name="config">[EADD] 解析结果</param>
        /// <param name="sourceAdventureId">来源事件 Key（仅日志与追溯用）</param>
        /// <param name="sourceSlot">来源槽位（LeftConfig / LeftNegConfig / RightPosConfig / RightNegConfig）</param>
        public void Add(P10EnemyAddConfig config, string sourceAdventureId, string sourceSlot)
        {
            if (config == null || config.IsNull())
                return;

            foreach (var entry in config.entries)
            {
                if (entry == null || entry.MonsterId <= 0)
                    continue;

                _entries.Add(new P10EnemyAddEntry
                {
                    MonsterId = entry.MonsterId,
                    Slot = entry.Slot,
                });

                FsDebug.Log(
                    $"[EADD] 追加敌方单位登记：monster={entry.MonsterId} slot={(entry.Slot > 0 ? entry.Slot.ToString() : "auto")} " +
                    $"source={sourceAdventureId}/{sourceSlot} 累计={_entries.Count}");
            }
        }

        /// <summary>
        /// 取得当前追加条目快照（出怪时使用；返回副本，避免调用方直接改内部列表）。
        /// </summary>
        public List<P10EnemyAddEntry> GetSnapshot()
        {
            return new List<P10EnemyAddEntry>(_entries);
        }

        /// <summary>整局结束 / 重新初始化：清空累积。</summary>
        public void Clear()
        {
            _entries.Clear();
        }
    }
}
