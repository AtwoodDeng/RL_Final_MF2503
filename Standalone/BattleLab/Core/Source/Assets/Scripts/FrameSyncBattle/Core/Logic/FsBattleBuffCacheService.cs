using System.Collections.Generic;

namespace FrameSyncBattle
{
    /// <summary>
    /// Adventure [BBUF] 战前施放 Buff 缓存服务。
    ///
    /// 由 FsBattleLogic 持有（非跨局静态）。Adventure 选中后追加缓存，每场战斗开场前按序施放；
    /// 真实战斗结束后扣除剩余场数，剩余为 0 的条目立即清除；整局结束重置。
    ///
    /// 结算判定与护甲清空一致：只在 WaveData_Enemies 波结束时结算。
    /// P10BattleEvent(Battle) 会插入一个继承同一 WaveIndex 的 WaveData_Enemies，其 FinishWave
    /// 在开场施放 Buff 之后触发，wrapper 波本身不是 Enemies、不会提前结算，因此无需按 WaveIndex 去重。
    /// </summary>
    public class FsBattleBuffCacheService
    {
        public FsBattleLogic RefBattle { get; private set; }

        /// <summary>缓存条目：不保存跨场单位引用，目标在每场施放时重新收集。</summary>
        private class Entry
        {
            public long EntryId;
            public string BuffKey;
            public int Scope;          // 0 无单位、1 友方、2 敌方、3 全场
            public int RemainingBattles;
            public string SourceAdventureId;
            public string SourceSlot;
        }

        private readonly List<Entry> _entries = new List<Entry>();
        private readonly HashSet<long> _usedThisBattle = new HashSet<long>();
        private long _nextEntryId = 1;

        public FsBattleBuffCacheService(FsBattleLogic battle)
        {
            RefBattle = battle;
        }

        /// <summary>Adventure 选中后追加缓存。buffKey 不存在的条目不入缓存并记日志。</summary>
        public void Add(P10BBufConfig config, string adventureId, string slot)
        {
            if (config == null || config.IsNull())
                return;

            foreach (var e in config.entries)
            {
                if (e == null || string.IsNullOrEmpty(e.BuffKey))
                    continue;

                // buffKey 校验：未命中时 GetBuffData 自身已 LogError 并返回 null。
                if (RefBattle.DataService.GetBuffData(e.BuffKey) == null)
                {
                    FsDebug.LogError($"[BBUF] buffKey 不存在，不入缓存。adventure={adventureId} slot={slot} buffKey={e.BuffKey}");
                    continue;
                }

                _entries.Add(new Entry
                {
                    EntryId = _nextEntryId++,
                    BuffKey = e.BuffKey,
                    Scope = e.Scope,
                    RemainingBattles = e.Battles,
                    SourceAdventureId = adventureId,
                    SourceSlot = slot,
                });
            }
        }

        /// <summary>取得本场开场施放队列快照（仅剩余场数 > 0 且本场未施放过的条目），避免遍历期间新增记录导致顺序/范围不明确。</summary>
        public List<FsBattleBuffCacheCastItem> GetCastSnapshot()
        {
            var list = new List<FsBattleBuffCacheCastItem>();
            for (int i = 0; i < _entries.Count; i++)
            {
                var e = _entries[i];
                if (e.RemainingBattles <= 0) continue;
                if (_usedThisBattle.Contains(e.EntryId)) continue;

                list.Add(new FsBattleBuffCacheCastItem
                {
                    EntryId = e.EntryId,
                    BuffKey = e.BuffKey,
                    Scope = e.Scope,
                });
            }
            return list;
        }

        /// <summary>标记某条目本场已施放（防止同一场重复施放）。</summary>
        public void MarkUsed(long entryId)
        {
            _usedThisBattle.Add(entryId);
        }

        /// <summary>
        /// 真实战斗结束结算：本场已施放条目剩余场数减 1，扣减后立即检查剩余为 0 的条目并清除。
        /// </summary>
        public void OnRealBattleFinish()
        {
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                var e = _entries[i];
                if (!_usedThisBattle.Contains(e.EntryId))
                    continue;

                e.RemainingBattles--;
                if (e.RemainingBattles <= 0)
                    _entries.RemoveAt(i);
            }

            _usedThisBattle.Clear();
        }

        /// <summary>整局结束 / 重新初始化：清空缓存与本场状态。</summary>
        public void Clear()
        {
            _entries.Clear();
            _usedThisBattle.Clear();
            _nextEntryId = 1;
        }
    }

    /// <summary>开场施放快照项（目标单位在施放时重新收集）。</summary>
    public class FsBattleBuffCacheCastItem
    {
        public long EntryId;
        public string BuffKey;
        public int Scope;
    }
}
