using System.Collections.Generic;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// 阶段 1：二选一（选「类型 + 目标」）。
    ///
    /// BeforePopGameBlock：
    ///   ① 取 ComboData（缺失 → 跳过本波，不卡死）
    ///   ② 基础品质 = ResolveComboBaseRarity（整事件只 roll 一次，缓存）
    ///   ③ 混池 = BuildComboPool（含事件筛选器过滤）
    ///   ④ 加权抽 2 条不重复条目；池 &lt; 2 → 跳过本波
    ///   ⑤ 各自算最终品质（含人数下限，只抬不降）
    ///   ⑥ 发 GE（Phase = 1）
    ///
    /// AfterResponse：
    ///   0 → 左 / 1 → 右；**这里不应用任何效果**（阶段 1 只决定方向）。
    ///   结果写入 Processor 的 Phase1Entry / Phase1Rarity，供阶段 2 读取。
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Combo_State : FsBattleWave_WaitUIReply_State
    {
        /// <summary>左右抽取的种子偏移（阶段 2 用另一偏移，保证两条随机流不相关）</summary>
        private const int LeftPickSeedOffset = 0;
        private const int RightPickSeedOffset = 1;

        private FsP10BattleEventComboData m_ComboData;
        private BattleRarity m_BaseRarity = BattleRarity.Common;
        private List<FsComboPoolEntry> m_Pool;

        private FsComboPoolEntry m_LeftEntry;
        private FsComboPoolEntry m_RightEntry;
        private BattleRarity m_LeftRarity = BattleRarity.Common;
        private BattleRarity m_RightRarity = BattleRarity.Common;

        public FsBattleWave_P10BattleEvent_Combo_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
            SetEventBlockKey("P10BattleEvent_Combo");
        }

        /// <summary>阶段 1 不提供刷新（二选一刷新无意义）</summary>
        protected override bool SupportsRefresh { get { return false; } }

        private FsBattleWave_P10BattleEvent_Combo_Processor ComboProcessor
            => Owner != null ? Owner.Processor as FsBattleWave_P10BattleEvent_Combo_Processor : null;

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var p10Wave = Owner.Processor.Data as WaveData_P10BattleEvent;
            if (p10Wave == null)
            {
                UnityEngine.Debug.LogError("[P10BattleEvent_Combo] WaveData_P10BattleEvent 缺失 → 跳过本波");
                return false;
            }

            var eventId = p10Wave.EventIndex;
            m_ComboData = battle.DataService.GetBattleEventComboData(eventId);
            if (m_ComboData == null)
            {
                UnityEngine.Debug.LogError($"[P10BattleEvent_Combo] ComboData 缺失: eventId={eventId.Value} → 跳过本波。" +
                                           "请检查 DRP10BattleEventCombo 是否有该行");
                return false;
            }

            int seed = GetWaveSeed(Owner.Processor.Data);

            // ② 基础品质（整事件只 roll 一次）
            m_BaseRarity = P10Ext.ResolveComboBaseRarity(battle, m_ComboData, seed);
            UnityEngine.Debug.Log($"[P10BattleEvent_Combo] 阶段1 eventId={eventId.Value} key={m_ComboData.Key} " +
                   $"baseRarity={m_BaseRarity} level={battle.GetLevel()} seed={seed}");

            // ③ 混池
            m_Pool = P10Ext.BuildComboPool(battle, m_ComboData);
            if (m_Pool.Count < 2)
            {
                UnityEngine.Debug.LogWarning($"[P10BattleEvent_Combo] 混池条目 {m_Pool.Count} < 2 → 跳过本波（不卡死）");
                return false;
            }

            // ④ 加权抽 2 条不重复
            m_LeftEntry = P10Ext.PickComboEntry(m_Pool, seed + LeftPickSeedOffset);
            if (m_LeftEntry == null) return false;

            var remaining = new List<FsComboPoolEntry>(m_Pool);
            remaining.Remove(m_LeftEntry);
            m_RightEntry = P10Ext.PickComboEntry(remaining, seed + RightPickSeedOffset);
            if (m_RightEntry == null) return false;

            // ⑤ 各自算最终品质（含人数下限，只抬不降）
            m_LeftRarity = P10Ext.ResolveComboEntryRarity(battle, m_LeftEntry, m_BaseRarity);
            m_RightRarity = P10Ext.ResolveComboEntryRarity(battle, m_RightEntry, m_BaseRarity);

            // ⑥ 发 GE（Phase = 1）
            var arg = GameEvent.Create<GE_BattlePhase_BattleEventUIComboPage>(battle.GetCurrentCmd());
            arg.MapId = Owner.Processor.GetMapLevelID();
            arg.EventId = eventId;
            arg.ComboData = m_ComboData;
            arg.Phase = 1;
            arg.BaseRarity = m_BaseRarity;
            arg.Left = m_LeftEntry;
            arg.Right = m_RightEntry;
            arg.LeftRarity = m_LeftRarity;
            arg.RightRarity = m_RightRarity;
            // 阶段 1 不做多轮重复（Count 只作用于阶段 2 的重复次数），
            // 但二选一按钮 Desc 的“进行N次”必须直接对应事件表 Count → 这里透传真实 Count。
            arg.RoundIndex = 0;
            arg.TotalCount = m_ComboData != null ? UnityEngine.Mathf.Max(1, m_ComboData.Count) : 1;
            arg.RaiseToBattle(battle);
            arg.Recycle();

            UnityEngine.Debug.Log($"[P10BattleEvent_Combo] 阶段1 出卡: left={m_LeftEntry}({m_LeftRarity}) right={m_RightEntry}({m_RightRarity})");

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            int picked = cmd.BlockReturn % 100;      // 0 = 左 / 1 = 右

            var entry = picked == 0 ? m_LeftEntry : m_RightEntry;
            var rarity = picked == 0 ? m_LeftRarity : m_RightRarity;

            if (entry == null)
            {
                UnityEngine.Debug.LogError($"[P10BattleEvent_Combo] 阶段1 选中侧为空: picked={picked} → 阶段2 将无法出卡");
                return;
            }

            // 写入 Processor，供阶段 2 读取（同一 Processor 实例）
            var proc = ComboProcessor;
            if (proc != null)
            {
                proc.Phase1Entry = entry;
                proc.Phase1Rarity = rarity;
                proc.Phase1BaseRarity = m_BaseRarity;
            }
            else
            {
                UnityEngine.Debug.LogError("[P10BattleEvent_Combo] Owner.Processor 不是 Combo Processor → 阶段2 取不到阶段1 结果");
            }

            UnityEngine.Debug.Log($"[P10BattleEvent_Combo] 阶段1 选择: side={(picked == 0 ? "left" : "right")} " +
                   $"→ {entry} rarity={rarity}（本阶段不应用任何效果）");
        }

        private static int GetWaveSeed(IWaveData data)
        {
            return data != null ? data.RandSeed : 0;
        }
    }
}