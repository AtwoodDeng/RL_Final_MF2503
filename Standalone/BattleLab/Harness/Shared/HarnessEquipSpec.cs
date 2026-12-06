using System;
using System.Collections.Generic;
using Game.Hotfix;

namespace P10Battle.Harness
{
    /// <summary>
    /// BattleLab 侧「角色装备 / 武器槽」规格解析，格式与 EditorJD 的 <c>P10EquipSpecParser</c> 完全一致：
    ///   <c>装备Id#强化等级|装备Id#强化等级|...</c>，例如 <c>260010#50|260022#50|260034#50|260046#50</c>
    ///
    /// 规则（与 EditorJD 对齐）：
    ///   · 装备Id = <see cref="DREquipment.Id"/>（= 道具Id，260001 起），不是玩家库存实例 Id；
    ///   · 强化等级缺省或 -1 = 该装备 MaxLevel（满强化），超上限夹取；
    ///   · 同部位（EquipType：1武器/2衣服/3头盔/4鞋）**以先填的为准**，后填忽略（Warning）；
    ///   · 最多 4 件；未知装备Id、SetID 不在 EquipmentSet 表的条目剔除（否则套装结算会抛异常）。
    ///
    /// 仅玩家单位（<c>useTableProperty=true</c>）适用：敌方走 Monster/Override 路径，没有装备落点。
    /// </summary>
    public static class HarnessEquipSpec
    {
        public const int MaxSlotCount = 4;

        public sealed class Parsed
        {
            public readonly List<int> EquipmentIds = new List<int>(MaxSlotCount);
            public readonly List<int> EnhanceLvs = new List<int>(MaxSlotCount);
            public bool HasAny => EquipmentIds.Count > 0;
        }

        public static Parsed Parse(string rawSpecs, int heroId)
        {
            var result = new Parsed();
            if (string.IsNullOrWhiteSpace(rawSpecs)) return result;

            var equipmentById = EnsureEquipmentIndex();
            if (equipmentById.Count == 0)
            {
                Console.Error.WriteLine($"[harness][equip][warn] 装备表为空/未加载，HeroID={heroId} 的 equipSpecs 已忽略");
                return result;
            }
            var setIds = EnsureSetIdIndex();

            var usedSlotToEquipId = new Dictionary<int, int>(MaxSlotCount);
            var overflow = 0;

            foreach (var raw in rawSpecs.Split('|'))
            {
                var token = raw?.Trim();
                if (string.IsNullOrEmpty(token)) continue;

                var parts = token.Split('#');
                if (!int.TryParse(parts[0].Trim(), out var equipId) || equipId <= 0)
                {
                    Console.Error.WriteLine($"[harness][equip][error] HeroID={heroId} 无法解析装备Id：\"{token}\"（已忽略）");
                    continue;
                }

                var enhanceLv = -1;
                if (parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]) &&
                    !int.TryParse(parts[1].Trim(), out enhanceLv))
                {
                    Console.Error.WriteLine($"[harness][equip][warn] HeroID={heroId} 无法解析强化等级：\"{token}\"（按满级处理）");
                    enhanceLv = -1;
                }

                if (!equipmentById.TryGetValue(equipId, out var cfg))
                {
                    Console.Error.WriteLine($"[harness][equip][error] HeroID={heroId} 装备Id={equipId} 不存在（已忽略），请核对 Equipment 表");
                    continue;
                }

                if (usedSlotToEquipId.TryGetValue(cfg.EquipType, out var firstEquipId))
                {
                    Console.Error.WriteLine($"[harness][equip][warn] HeroID={heroId} 同部位重复：装备 {equipId}（EquipType={cfg.EquipType}）" +
                                            $"已被先填的 {firstEquipId} 占用，本条目忽略（以先填的为准）");
                    continue;
                }

                if (!string.IsNullOrEmpty(cfg.SetID) && !setIds.Contains(cfg.SetID))
                {
                    Console.Error.WriteLine($"[harness][equip][error] HeroID={heroId} 装备Id={equipId} 的 SetID={cfg.SetID} " +
                                            "不在 EquipmentSet 表（已忽略，避免套装结算抛异常）");
                    continue;
                }

                if (result.EquipmentIds.Count >= MaxSlotCount)
                {
                    overflow++;
                    continue;
                }

                var resolvedLv = enhanceLv < 0 ? cfg.MaxLevel : Math.Min(Math.Max(enhanceLv, 0), cfg.MaxLevel);
                if (enhanceLv > cfg.MaxLevel)
                {
                    Console.Error.WriteLine($"[harness][equip][warn] HeroID={heroId} 装备Id={equipId} 强化等级 {enhanceLv} " +
                                            $"超过上限 {cfg.MaxLevel}，已按上限处理");
                }

                usedSlotToEquipId.Add(cfg.EquipType, equipId);
                result.EquipmentIds.Add(equipId);
                result.EnhanceLvs.Add(resolvedLv);
                Console.WriteLine($"[harness][equip] HeroID={heroId} 装备Id={equipId} 部位={cfg.EquipType} " +
                                  $"SetID={(string.IsNullOrEmpty(cfg.SetID) ? "<无>" : cfg.SetID)} 强化={resolvedLv}/{cfg.MaxLevel}");
            }

            if (overflow > 0)
                Console.Error.WriteLine($"[harness][equip][warn] HeroID={heroId} 装备超过 {MaxSlotCount} 件，多余 {overflow} 条已忽略");

            if (result.HasAny)
                Console.WriteLine($"[harness][equip] HeroID={heroId} 装备 {result.EquipmentIds.Count} 件：{Describe(result)}");

            return result;
        }

        /// <summary>一行摘要：<c>260010#50(部位1/S01) 260022#50(部位2/S01)  套装：S01×4(2件套+4件套)</c>。</summary>
        public static string Describe(Parsed result)
        {
            if (result == null || !result.HasAny) return "<空>";

            var equipmentById = EnsureEquipmentIndex();
            var text = new System.Text.StringBuilder();
            var setCount = new Dictionary<string, int>(StringComparer.Ordinal);

            for (var i = 0; i < result.EquipmentIds.Count; i++)
            {
                var equipId = result.EquipmentIds[i];
                if (!equipmentById.TryGetValue(equipId, out var cfg)) continue;

                if (text.Length > 0) text.Append("  ");
                text.Append(equipId).Append('#').Append(result.EnhanceLvs[i]);
                text.Append("(部位").Append(cfg.EquipType);
                if (!string.IsNullOrEmpty(cfg.SetID))
                {
                    text.Append('/').Append(cfg.SetID);
                    setCount.TryGetValue(cfg.SetID, out var count);
                    setCount[cfg.SetID] = count + 1;
                }
                text.Append(')');
            }

            if (setCount.Count == 0) return text.ToString();

            text.Append("  套装：");
            var first = true;
            foreach (var pair in setCount)
            {
                if (!first) text.Append("; ");
                first = false;

                text.Append(pair.Key).Append('×').Append(pair.Value);
                if (pair.Value >= 4) text.Append("(2件套+4件套)");
                else if (pair.Value >= 2) text.Append("(2件套)");
                else text.Append("(不足2件，无套装效果)");
                var setName = GetSetName(pair.Key);
                if (!string.IsNullOrEmpty(setName)) text.Append(' ').Append(setName);
            }

            return text.ToString();
        }

        private static DREquipment[] s_equipmentRows;
        private static Dictionary<long, DREquipment> s_equipmentById;
        private static DREquipmentSet[] s_setRows;
        private static HashSet<string> s_setIds;

        private static Dictionary<long, DREquipment> EnsureEquipmentIndex()
        {
            var rows = StandaloneDataTables.Get<DREquipment>();
            if (ReferenceEquals(rows, s_equipmentRows)) return s_equipmentById;

            s_equipmentRows = rows;
            s_equipmentById = new Dictionary<long, DREquipment>(rows.Length);
            foreach (var row in rows) s_equipmentById[row.Id] = row;
            return s_equipmentById;
        }

        private static HashSet<string> EnsureSetIdIndex()
        {
            var rows = StandaloneDataTables.Get<DREquipmentSet>();
            if (ReferenceEquals(rows, s_setRows)) return s_setIds;

            s_setRows = rows;
            s_setIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in rows)
                if (!string.IsNullOrEmpty(row.SetID)) s_setIds.Add(row.SetID);
            return s_setIds;
        }

        private static string GetSetName(string setId)
        {
            foreach (var row in StandaloneDataTables.Get<DREquipmentSet>())
                if (string.Equals(row.SetID, setId, StringComparison.Ordinal)) return row.Name;
            return string.Empty;
        }
    }
}
