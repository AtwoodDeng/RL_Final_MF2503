using System.Collections.Generic;

namespace FrameSyncBattle
{
    /// <summary>
    /// 指定角色优先策略：优先选 <see cref="FsSelectionOption.CharacterId"/> 命中目标角色集合的卡；
    /// 多张命中时按 rarity 降序 + key 字典序；**没有命中则回退到"品阶优先"**（同 <see cref="FsRarityFirstPolicy"/>）。
    ///
    /// 为什么 CharacterId 用字符串集合：Core 里 candidate 的 characterId 是表内字符串
    /// （"1011004" / "ALL_PLAYER" / "TEAM" / ""），直接按字符串比较最稳，避免 int/字符串双重解析。
    /// </summary>
    public sealed class FsHeroFirstPolicy : ISelectionPolicy
    {
        private readonly HashSet<string> _targets = new HashSet<string>();
        private readonly string _targetText;

        /// <summary>按 HeroId（数字）指定目标角色。</summary>
        public FsHeroFirstPolicy(int targetCharacterId)
            : this(targetCharacterId.ToString(System.Globalization.CultureInfo.InvariantCulture))
        {
        }

        /// <summary>按 characterId 字符串指定目标角色（如 "1011004"）。</summary>
        public FsHeroFirstPolicy(string targetCharacterId)
        {
            _targetText = targetCharacterId;
            if (!string.IsNullOrEmpty(targetCharacterId))
                _targets.Add(targetCharacterId);
        }

        /// <summary>多个目标角色（数字 HeroId）。</summary>
        public FsHeroFirstPolicy(IEnumerable<int> targetCharacterIds)
            : this(ToTextSet(targetCharacterIds))
        {
        }

        /// <summary>多个目标角色（characterId 字符串）。</summary>
        public FsHeroFirstPolicy(IEnumerable<string> targetCharacterIds)
            : this(ToSet(targetCharacterIds))
        {
        }

        private FsHeroFirstPolicy(HashSet<string> targets)
        {
            if (targets != null && targets.Count > 0)
            {
                foreach (var t in targets)
                {
                    if (!string.IsNullOrEmpty(t)) _targets.Add(t);
                }
            }
            _targetText = _targets.Count == 1 ? FirstOf(_targets) : ("size=" + _targets.Count);
        }

        public string Name
        {
            get { return "heroFirst"; }
        }

        /// <summary>目标角色集合是否为空（空集合等价于"纯品阶优先"）。</summary>
        public bool HasTarget
        {
            get { return _targets.Count > 0; }
        }

        public bool TryChoose(in FsSelectionContext ctx, out int returnCode, out string reason)
        {
            returnCode = 0;
            reason = null;

            if (ctx == null || ctx.Options == null || ctx.Options.Count == 0)
            {
                reason = "empty";
                return false;
            }

            int bestSlot = -1;
            int bestRarity = int.MinValue;
            string bestKey = null;
            bool matched = false;

            if (_targets.Count > 0)
            {
                for (int i = 0; i < ctx.Options.Count; i++)
                {
                    var opt = ctx.Options[i];
                    if (opt == null || !opt.Selectable) continue;
                    if (string.IsNullOrEmpty(opt.CharacterId) || !_targets.Contains(opt.CharacterId)) continue;

                    if (IsBetter(opt, i, bestSlot, bestRarity, bestKey))
                    {
                        bestSlot = i;
                        bestRarity = opt.Rarity;
                        bestKey = opt.Key;
                        matched = true;
                    }
                }
            }

            // 没有命中目标角色 → 回退"品阶优先"（保证策略永远能给答案，不把决策丢给上层）
            if (bestSlot < 0)
            {
                for (int i = 0; i < ctx.Options.Count; i++)
                {
                    var opt = ctx.Options[i];
                    if (opt == null || !opt.Selectable) continue;

                    if (IsBetter(opt, i, bestSlot, bestRarity, bestKey))
                    {
                        bestSlot = i;
                        bestRarity = opt.Rarity;
                        bestKey = opt.Key;
                    }
                }
            }

            if (bestSlot < 0)
            {
                reason = "noSelectable";
                return false;
            }

            returnCode = FsSelectionCodec.EncodeOption(ctx.Kind, ctx.Options[bestSlot]);
            reason = matched
                ? "heroFirst(hit=" + _targetText + ",slot=" + bestSlot + ",payload=" + ctx.Options[bestSlot].Slot + ",rarity=" + bestRarity + ")"
                : "heroFirst(fallback=rarity,slot=" + bestSlot + ",payload=" + ctx.Options[bestSlot].Slot + ",rarity=" + bestRarity + ")";
            return true;
        }

        /// <summary>比较候选是否更优：rarity 降序 → key 字典序 → slot 升序。</summary>
        private static bool IsBetter(FsSelectionOption opt, int slot, int bestSlot, int bestRarity, string bestKey)
        {
            if (bestSlot < 0) return true;
            if (opt.Rarity != bestRarity) return opt.Rarity > bestRarity;

            int cmp = string.CompareOrdinal(opt.Key ?? string.Empty, bestKey ?? string.Empty);
            if (cmp != 0) return cmp < 0;
            return slot < bestSlot;
        }

        private static HashSet<string> ToSet(IEnumerable<string> ids)
        {
            var set = new HashSet<string>();
            if (ids == null) return set;
            foreach (var id in ids)
            {
                if (!string.IsNullOrEmpty(id)) set.Add(id);
            }
            return set;
        }

        private static HashSet<string> ToTextSet(IEnumerable<int> ids)
        {
            var set = new HashSet<string>();
            if (ids == null) return set;
            foreach (var id in ids)
            {
                set.Add(id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            return set;
        }

        private static string FirstOf(HashSet<string> set)
        {
            foreach (var item in set) return item;
            return string.Empty;
        }
    }
}
