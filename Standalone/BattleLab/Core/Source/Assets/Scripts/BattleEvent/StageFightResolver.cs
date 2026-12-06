using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.Hotfix
{
    /// <summary>
    /// 一个波次对应的"Fight 代表行"。
    /// Wave 提供波次自身信息（Id / Wellen / Stage / BattleType —— 这些列保留在 MapLevel 上）；
    /// Fight 提供战斗侧配置（MonsterGroupId / Rewards / BossRewards / ExpId）。
    /// </summary>
    public struct StageFightEntry
    {
        /// <summary>波次（MapLevel 行；MapLevel 仍是 Stage→波次 与 EventGroup 的唯一来源）。</summary>
        public DRMapLevel Wave;

        /// <summary>命中该代表行的 EventGroupId。</summary>
        public int EventGroupId;

        /// <summary>命中该代表行的机制层级。</summary>
        public int EventLayerId;

        /// <summary>Fight 代表行（池内 EventWeight 最大者，同权重取 Id 最小）。</summary>
        public DRP10BattleEventFight Fight;

        /// <summary>非末波命中（即走了"倒推到最后一个 Fight 波"）。</summary>
        public bool IsFallback;

        public bool IsValid => Wave != null && Fight != null;

        public int Wellen => Wave != null ? Wave.Wellen : 0;

        public long MapLevelId => Wave != null ? Wave.Id : 0;
    }

    /// <summary>
    /// 波次 → <c>P10BattleEventFight</c> 代表行 的解析器（局外/UI 与战斗侧共用）。
    ///
    /// 背景：MapLevel 的 <c>MonsterGroupId / Rewards / BossRewards / ExpId</c> 等列已废弃，
    /// 权威数据在 <c>P10BattleEventFight</c>。但 "哪个 Stage 用哪个 EventGroup" 只写在
    /// <c>MapLevel.EventGroupId</c> 上（<c>EventLayerId</c> 与 Stage 无对应关系），
    /// 所以本解析器保留 MapLevel 作为"波次容器 + EventGroup 载体"，其余全部改读 Fight 表。
    ///
    /// 选择规则（已确认）：
    ///   1) 逐波取 EventGroupId（可多个，'|' 分隔）→ P10BattleEvent.EventGroupInfo
    ///   2) 只取 MechanismType=Battle 的段；多段时取段权重最大者
    ///   3) 该 EventLayerId 在 Fight 表中 <c>EventWeight&gt;0</c> 的行构成"池"
    ///   4) ★ 池内取 <c>EventWeight</c> 最大的行作为"代表行"（同权重取 Id 最小，保证确定性）
    ///   5) 末波无代表行时，按 Wellen 降序向前倒推，取第一个有代表行的波
    ///
    /// 详见 Docs/leveldesign/MapLevel删列改造清单.md（§3.1 / §5）。
    /// </summary>
    public static class StageFightResolver
    {
        private const string LogTag = "[StageFightResolver]";

        /// <summary>MapLevel 缺行/EventGroup 缺配置等失败原因，供调用方打日志。</summary>
        public const string ReasonNoStage = "MapLevel 中没有该 Stage 的关卡行";
        public const string ReasonNoEventGroup = "该波 EventGroupId 查不到 P10BattleEvent";
        public const string ReasonNoBattleSegment = "该波 EventGroupInfo 中没有 Battle 机制段";
        public const string ReasonNoFightPool = "该波 EventLayerId 在 Fight 表没有 EventWeight>0 的行";
        public const string ReasonNoFightWave = "该 Stage 没有任何'有可用 Fight 代表行'的波次";

        #region Fight 表层级索引（懒加载）

        private static Dictionary<int, List<DRP10BattleEventFight>> s_fightByLayer;

        /// <summary>
        /// EventLayerId → Fight 行列表（仅 EventWeight&gt;0 入池）。
        /// 数据表在会话内不会重载，故只建一次；Editor/测试可调 <see cref="ResetCache"/>。
        /// </summary>
        private static Dictionary<int, List<DRP10BattleEventFight>> FightByLayer
        {
            get
            {
                if (s_fightByLayer != null)
                    return s_fightByLayer;

                s_fightByLayer = new Dictionary<int, List<DRP10BattleEventFight>>();
                var table = GameEntry.DataTable.GetDataTable<DRP10BattleEventFight>();
                var rows = table?.GetAllDataRows();
                if (rows == null)
                {
                    Debug.LogWarning($"{LogTag} 取不到 P10BattleEventFight 表，Fight 链解析将全部失败");
                    return s_fightByLayer;
                }

                foreach (var row in rows)
                {
                    if (row == null || row.EventWeight <= 0)
                        continue;

                    if (!s_fightByLayer.TryGetValue(row.EventLayerId, out var list))
                    {
                        list = new List<DRP10BattleEventFight>();
                        s_fightByLayer.Add(row.EventLayerId, list);
                    }
                    list.Add(row);
                }
                return s_fightByLayer;
            }
        }

        /// <summary>清空 Fight 层级索引（Editor / 单元测试用）。</summary>
        public static void ResetCache()
        {
            s_fightByLayer = null;
        }

        #endregion

        #region 对外接口

        /// <summary>
        /// 该 Stage 全部"有 Fight 代表行"的波次，按 Wellen 升序。
        /// 奖励预览（DlgGrid / DlgSelectCopy）用它逐波聚合。
        /// </summary>
        public static List<StageFightEntry> ResolveStageFights(int stage)
        {
            var result = new List<StageFightEntry>();
            var waves = GetWaves(stage);
            if (waves == null)
                return result;

            foreach (var wave in waves.OrderBy(w => w.Wellen))
            {
                if (TryResolveWaveFight(wave, out var entry, out _))
                    result.Add(entry);
            }
            return result;
        }

        /// <summary>
        /// 末波（否则按 Wellen 降序倒推到最后一个有代表行的波）。
        /// 战前预览（怪物组）与 BossRewards 用它。
        /// </summary>
        public static bool TryResolveLastFight(int stage, out StageFightEntry entry, out string reason)
        {
            entry = default;
            var waves = GetWaves(stage);
            if (waves == null)
            {
                reason = ReasonNoStage;
                return false;
            }

            var ordered = waves.OrderByDescending(w => w.Wellen).ToList();
            int lastWellen = ordered.Count > 0 ? ordered[0].Wellen : 0;

            foreach (var wave in ordered)
            {
                if (!TryResolveWaveFight(wave, out var candidate, out _))
                    continue;

                candidate.IsFallback = candidate.Wellen != lastWellen;
                entry = candidate;
                reason = null;
                return true;
            }

            reason = ReasonNoFightWave;
            return false;
        }

        /// <summary>
        /// 单个波次 → 其 Fight 代表行。失败不抛异常，<paramref name="reason"/> 说明原因。
        /// </summary>
        public static bool TryResolveWaveFight(DRMapLevel wave, out StageFightEntry entry, out string reason)
        {
            entry = default;
            if (wave == null)
            {
                reason = ReasonNoStage;
                return false;
            }

            var groupIds = Cfg.Ins.Battle.GetEventGroupId(new MapLevelID(wave.Id));
            if (groupIds == null || groupIds.Count == 0)
            {
                reason = ReasonNoEventGroup;
                return false;
            }

            var scope = P10EventScopeUtil.FromBattleType((MapLevelBattleType)wave.BattleType);

            bool sawEventConfig = false;
            bool sawBattleSegment = false;

            // 多 EventGroup / 多 Battle 段时，取"段权重最大"的那个（同权重取先出现的）
            int bestSegmentWeight = int.MinValue;
            int bestGroupId = 0;
            int bestLayerId = 0;
            bool bestIsDirect = false;
            DRP10BattleEventFight bestFight = null;

            foreach (var groupId in groupIds)
            {
                var eventConfig = Cfg.Ins.Battle.GetP10BattleEvent(groupId);
                if (eventConfig == null)
                    continue;

                sawEventConfig = true;

                var segments = BattleEventUtility.ParseEventGroupInfo(eventConfig.EventGroupInfo, groupId);
                if (segments == null)
                    continue;

                foreach (var segment in segments)
                {
                    if (segment.MechanismType != P10BattleEventMechanismType.Battle)
                        continue;

                    sawBattleSegment = true;

                    DRP10BattleEventFight representative;
                    if (segment.SelectionType == 1)
                    {
                        representative = GameEntry.DataTable.GetDataTable<DRP10BattleEventFight>()?.GetDataRow(segment.EventId);
                        if (representative == null)
                            Debug.LogWarning($"{LogTag} EventGroupId={groupId} 指定 Fight 事件不存在: EventID={segment.EventId}");
                    }
                    else
                    {
                        if (!FightByLayer.TryGetValue(segment.EventLayerId, out var pool) || pool.Count == 0)
                            continue;
                        representative = PickRepresentative(pool, scope);
                    }
                    if (representative == null)
                        continue;

                    if (segment.Weight > bestSegmentWeight)
                    {
                        bestSegmentWeight = segment.Weight;
                        bestGroupId = groupId;
                        bestLayerId = representative.EventLayerId;
                        bestIsDirect = segment.SelectionType == 1;
                        bestFight = representative;
                    }
                }
            }

            if (bestFight == null)
            {
                reason = !sawEventConfig ? ReasonNoEventGroup
                       : !sawBattleSegment ? ReasonNoBattleSegment
                       : ReasonNoFightPool;
                return false;
            }

            if (!bestIsDirect && IsPoolAmbiguous(bestLayerId, scope))
            {
                Debug.LogWarning($"{LogTag} Stage={wave.Stage} Wellen={wave.Wellen} MapLevelId={wave.Id} " +
                                 $"EventLayerId={bestLayerId} 的 Fight 池内怪物组不唯一，已按规则取 EventWeight 最大的代表行 " +
                                 $"Fight.Id={bestFight.Id} MonsterGroupId={bestFight.MonsterGroupId}");
            }

            entry = new StageFightEntry
            {
                Wave = wave,
                EventGroupId = bestGroupId,
                EventLayerId = bestLayerId,
                Fight = bestFight,
                IsFallback = false,
            };
            reason = null;
            return true;
        }

        #endregion

        #region 内部

        private static List<DRMapLevel> GetWaves(int stage)
        {
            if (stage <= 0)
                return null;

            var waves = Cfg.Ins.Battle.GetMapLevelWellenList(stage);
            if (waves == null || waves.Count == 0)
                return null;

            return waves;
        }

        /// <summary>池内取 EventWeight 最大者；同权重取 Id 最小（确定性）。</summary>
        private static DRP10BattleEventFight PickRepresentative(List<DRP10BattleEventFight> pool, P10EventScope scope)
        {
            DRP10BattleEventFight best = null;
            foreach (var row in pool)
            {
                if (row == null)
                    continue;
                if (!P10EventScopeUtil.IsEligible((P10EventScope)row.EventScope, scope))
                    continue;

                if (best == null ||
                    row.EventWeight > best.EventWeight ||
                    (row.EventWeight == best.EventWeight && row.Id < best.Id))
                {
                    best = row;
                }
            }
            return best;
        }

        /// <summary>池内是否存在多个不同的 MonsterGroupId（配置隐患，仅用于告警）。</summary>
        private static bool IsPoolAmbiguous(int eventLayerId, P10EventScope scope)
        {
            if (!FightByLayer.TryGetValue(eventLayerId, out var pool) || pool.Count <= 1)
                return false;

            int first = int.MinValue;
            int distinct = 0;
            foreach (var row in pool)
            {
                if (row == null || row.EventWeight <= 0)
                    continue;
                if (!P10EventScopeUtil.IsEligible((P10EventScope)row.EventScope, scope))
                    continue;
                if (distinct == 0)
                    first = row.MonsterGroupId;
                else if (row.MonsterGroupId != first)
                    return true;
                distinct++;
            }
            return false;
        }

        #endregion
    }
}
