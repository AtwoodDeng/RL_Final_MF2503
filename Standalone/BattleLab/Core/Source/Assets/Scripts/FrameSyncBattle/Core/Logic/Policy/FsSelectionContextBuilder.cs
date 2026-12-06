using System.Collections.Generic;

namespace FrameSyncBattle
{
    /// <summary>
    /// <see cref="FsSelectionContext"/> 的装配工厂（纯 Core，不读 UI）。
    ///
    /// 调用时机（宿主负责）：交互块出现时（Unity 各页 TryAutoPlay / BattleLab Host-driven 应答）。
    /// 此时 Core 的 BeforePopGameBlock 已生成候选并写入缓存，页面也已把候选渲染到列表，
    /// 所以"传入的 key/characterId/rarity 数组"与"缓存里的候选"应一一对应。
    ///
    /// 不采集：Mining 预生成成功序列、Scout 成功队列、随机种子等"未来信息"（防观测泄漏）。
    /// </summary>
    public static class FsSelectionContextBuilder
    {
        /// <summary>
        /// 从"页面候选数组"构建上下文（Stat/升级三选一等变长候选）。
        /// 数组按索引对齐；缺失的数组用默认值补齐（rarity=0、selectable=true…）。
        /// </summary>
        /// <param name="battle">战斗实例（用于读存活单位/已选卡/波次；可为 null）。</param>
        /// <param name="processorName">处理器名，仅用于日志。</param>
        /// <param name="blockKey">FSM 事件块键（路由/日志用）。</param>
        /// <param name="roundIndex">本轮序号（0 基）。</param>
        /// <param name="totalCount">总轮数（&lt;=0 归一为 1）。</param>
        /// <param name="eventId">事件 Id（升级链传 0）。</param>
        /// <param name="usedRarity">本次交互实际稀有度（取 GE 的 UsedRarity）。</param>
        /// <param name="keys">候选 key（长度即候选数；null/空 → 空上下文）。</param>
        /// <param name="characterIds">候选作用角色（""=兜底卡 / "ALL_PLAYER" / "TEAM" / characterId）。</param>
        /// <param name="rarities">候选稀有度。</param>
        /// <param name="layers">候选层。</param>
        /// <param name="logicTypes">技能逻辑类型（0/1/2）。</param>
        /// <param name="luckLevels">幸运加级。</param>
        /// <param name="tickets">奖券数。</param>
        /// <param name="selectable">是否可选（页面不可点的卡传 false）。</param>
        /// <param name="composeKeys">
        /// true（默认）=把 key 组合成 <c>eventId:layer:candidateKey[:charId]</c> 的持久身份；
        /// false=直接用传入的 key。
        /// </param>
        public static FsSelectionContext FromCandidates(
            FsBattleLogic battle,
            string processorName,
            string blockKey,
            int roundIndex,
            int totalCount,
            long eventId,
            int usedRarity,
            IList<string> keys,
            IList<string> characterIds = null,
            IList<int> rarities = null,
            IList<int> layers = null,
            IList<int> logicTypes = null,
            IList<int> luckLevels = null,
            IList<int> tickets = null,
            IList<bool> selectable = null,
            bool composeKeys = true)
        {
            var ctx = CreateBase(battle, FsSelectionKind.Select, processorName, blockKey,
                roundIndex, totalCount, eventId, usedRarity);

            if (keys == null || keys.Count == 0)
                return ctx;

            for (int i = 0; i < keys.Count; i++)
            {
                string rawKey = keys[i];
                string characterId = GetAt(characterIds, i, null);
                int layer = GetAt(layers, i, 0);

                var opt = new FsSelectionOption
                {
                    Slot = i,
                    CharacterId = characterId,
                    Layer = layer,
                    SkillLogicType = GetAt(logicTypes, i, 0),
                    Rarity = GetAt(rarities, i, 0),
                    LuckLevel = GetAt(luckLevels, i, 0),
                    Ticket = GetAt(tickets, i, 0),
                    Selectable = GetAt(selectable, i, true),
                    Key = composeKeys ? ComposeKey(eventId, layer, rawKey, characterId) : (rawKey ?? string.Empty),
                };
                ctx.Options.Add(opt);
            }

            DedupeKeys(ctx.Options);
            return ctx;
        }

        /// <summary>
        /// 构建"左右二选一"（Adventure / Pact / Scout）。
        /// wire 编码仍是 100/101（slot 0=左/取消，1=右/确认）。
        /// </summary>
        public static FsSelectionContext FromBinary(
            FsBattleLogic battle,
            string processorName,
            string blockKey,
            long eventId,
            string leftKey = null,
            string rightKey = null,
            string leftCharacterId = null,
            string rightCharacterId = null,
            int usedRarity = 0)
        {
            var ctx = CreateBase(battle, FsSelectionKind.Select, processorName, blockKey,
                0, 1, eventId, usedRarity);
            ctx.Options.Add(new FsSelectionOption
            {
                Slot = 0,
                Key = string.IsNullOrEmpty(leftKey) ? "side:left" : leftKey,
                CharacterId = leftCharacterId,
                Binary = true,
            });
            ctx.Options.Add(new FsSelectionOption
            {
                Slot = 1,
                Key = string.IsNullOrEmpty(rightKey) ? "side:right" : rightKey,
                CharacterId = rightCharacterId,
                Binary = true,
            });
            DedupeKeys(ctx.Options);
            return ctx;
        }

        /// <summary>
        /// 低阶入口：候选已构造好（例如从缓存直读）时使用；只补战斗态与 slot。
        /// </summary>
        public static FsSelectionContext FromOptions(
            FsBattleLogic battle,
            FsSelectionKind kind,
            string processorName,
            string blockKey,
            int roundIndex,
            int totalCount,
            long eventId,
            int usedRarity,
            IList<FsSelectionOption> options)
        {
            var ctx = CreateBase(battle, kind, processorName, blockKey, roundIndex, totalCount, eventId, usedRarity);
            if (options == null) return ctx;
            for (int i = 0; i < options.Count; i++)
            {
                var opt = options[i];
                if (opt == null) continue;
                opt.Slot = i;
                ctx.Options.Add(opt);
            }
            DedupeKeys(ctx.Options);
            return ctx;
        }

        /// <summary>
        /// 读 Core 侧战斗态填进上下文（存活数/血量百分比/已选卡/波次/帧号）。
        /// 全部失败安全：battle 为 null 或服务未 Init 时保持默认值。
        /// </summary>
        public static void FillBattleState(FsBattleLogic battle, FsSelectionContext ctx)
        {
            if (battle == null || ctx == null) return;

            ctx.Frame = battle.FrameIndex;

            var wave = battle.CurrentWaveData;
            if (wave != null)
            {
                ctx.WaveIndex = wave.WaveIndex;
                ctx.MapLevelId = wave.MapLevelId.Value;
            }

            if (battle.EntityService != null)
            {
                var alive = new List<FsUnitLogic>();
                battle.EntityService.CollectAlivePlayerUnits(alive);

                ctx.AliveCount = alive.Count;
                long hp = 0;
                long hpMax = 0;
                for (int i = 0; i < alive.Count; i++)
                {
                    var unit = alive[i];
                    if (unit == null) continue;
                    if (unit.HpCurrent > 0) hp += unit.HpCurrent;
                    if (unit.HpMax > 0) hpMax += unit.HpMax;
                }
                ctx.AliveHpPct = hpMax > 0 ? (float)((double)hp / hpMax) : 0f;
            }

            var selected = battle.GetSelectedSkillKeys();
            if (selected != null && selected.Count > 0)
            {
                var snapshot = new string[selected.Count];
                int n = 0;
                foreach (var key in selected)
                {
                    snapshot[n++] = key;
                }
                ctx.SelectedSkillKeys = snapshot;
            }
        }

        /// <summary>候选持久身份：<c>eventId:layer:candidateKey[:charId]</c>。</summary>
        public static string ComposeKey(long eventId, int layer, string candidateKey, string characterId)
        {
            string key = eventId.ToString(System.Globalization.CultureInfo.InvariantCulture)
                         + ":" + layer.ToString(System.Globalization.CultureInfo.InvariantCulture)
                         + ":" + (candidateKey ?? string.Empty);
            if (!string.IsNullOrEmpty(characterId))
                key = key + ":" + characterId;
            return key;
        }

        private static FsSelectionContext CreateBase(
            FsBattleLogic battle,
            FsSelectionKind kind,
            string processorName,
            string blockKey,
            int roundIndex,
            int totalCount,
            long eventId,
            int usedRarity)
        {
            var ctx = new FsSelectionContext
            {
                Kind = kind,
                ProcessorName = processorName,
                BlockKey = blockKey,
                RoundIndex = roundIndex < 0 ? 0 : roundIndex,
                TotalCount = totalCount <= 0 ? 1 : totalCount,
                EventId = eventId,
                UsedRarity = usedRarity,
            };
            FillBattleState(battle, ctx);
            return ctx;
        }

        /// <summary>同一决策内 key 重复时追加 #occ，保证候选指纹唯一、可对拍。</summary>
        private static void DedupeKeys(List<FsSelectionOption> options)
        {
            if (options == null || options.Count <= 1) return;

            var seen = new Dictionary<string, int>(options.Count);
            for (int i = 0; i < options.Count; i++)
            {
                var opt = options[i];
                if (opt == null) continue;
                string key = opt.Key ?? string.Empty;
                int occ;
                if (seen.TryGetValue(key, out occ))
                {
                    occ = occ + 1;
                    seen[key] = occ;
                    opt.Key = key + "#" + occ.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                else
                {
                    seen[key] = 0;
                }
            }
        }

        private static string GetAt(IList<string> list, int index, string fallback)
        {
            if (list == null || index < 0 || index >= list.Count) return fallback;
            return list[index] ?? fallback;
        }

        private static int GetAt(IList<int> list, int index, int fallback)
        {
            if (list == null || index < 0 || index >= list.Count) return fallback;
            return list[index];
        }

        private static bool GetAt(IList<bool> list, int index, bool fallback)
        {
            if (list == null || index < 0 || index >= list.Count) return fallback;
            return list[index];
        }
    }
}
