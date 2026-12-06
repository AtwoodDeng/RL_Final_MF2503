using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FrameSyncBattle;
using Game.Hotfix;

namespace P10Battle.Harness
{
    internal static class DecisionSnapshot
    {
        // Reflection is confined to the existing FSM's private presentation state, never future RNG data.
        public static object Member(object value, string name)
        {
            for (var t = value?.GetType(); t != null; t = t.BaseType)
            {
                var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                var f = t.GetField(name, flags);
                if (f != null) return f.GetValue(value);
                var p = t.GetProperty(name, flags);
                if (p != null) return p.GetValue(value);
            }
            return null;
        }
        public static object State(IFsBattleWaveProcessor processor) => Member(Member(Member(processor, "fsmManager"), "Fsm"), "CurrentState");

        public static List<string> ModelSkillKeys(FsBattleLogic battle, FsUnitLogic unit)
        {
            var result = new List<string>();
            if (unit?.SkillHandler?.GetSkills() == null) return result;
            foreach (var skill in unit.SkillHandler.GetSkills())
            {
                // PMO carrier names can be event IDs/AutoGen IDs. Their applied values are already in S.
                // Filter by actual runtime type, never by a guessed event-key prefix.
                if ((skill is SkillProperty || skill is SkillTeamProperty) && !SkillSemanticCatalog.KnownSkill(battle.DataService, skill.Key)) continue;
                result.Add(skill.Key);
            }
            result.Sort(StringComparer.Ordinal);
            return result;
        }

        public static List<BattleSkillSelectionItem> Items(FsBattleLogic battle, IFsBattleWaveProcessor processor)
        {
            var state = State(processor)?.GetType().Name;
            if (state == "FsBattleWave_P10BattleEvent_ComboProperty_State")
                return (processor as FsBattleWave_P10BattleEvent_Combo_Processor)?.Phase2Items;
            var allowed = new[] { "FsBattleWave_P10BattleEvent_Stat_State", "FsBattleWave_UpgradeSkillSelection_State",
                "FsBattleWave_UpgradeBuff_State", "FsBattleWave_ClassUpgrade_State", "FsBattleWave_UpgradeMixed_State" };
            if (!allowed.Contains(state)) return null;
            if (!BattleEventUtility.TryGetEventResultFromCache(0, 0, out List<IWeightIdItem> cached)) return null;
            if (cached == null || cached.Any(x => !(x is BattleSkillSelectionItem))) return null;
            return cached.Cast<BattleSkillSelectionItem>().ToList();
        }

        public static object Team(FsBattleLogic battle, BattleJsonConfig config, IEnumerable<FsUnitLogic> retained = null, bool structured = false)
        {
            return config.PlayerUnits.Where(c => c.IsEnabled).Select((c, slot) => {
                var u = battle.EntityService.Units.Concat(retained ?? Array.Empty<FsUnitLogic>()).OrderBy(x => x.Id).FirstOrDefault(x => !x.IsTeamHost && x.TeamID == BattleUnitTeam.Player &&
                    x.Data.Id == c.UnitId && x.PositionID.Row.ToString().Equals(c.PosRow, StringComparison.OrdinalIgnoreCase) && x.PositionID.Index == c.PosIndex);
                var properties = new SortedDictionary<string, int>();
                if (u?.Property != null)
                    foreach (FsUnitPropertyType p in Enum.GetValues(typeof(FsUnitPropertyType))) properties[p.ToString()] = u.Property.Get(p);
                return new { slot, unitId = c.UnitId, entityId = u == null ? (int?)null : u.Id,
                    present = true, status = u == null ? "Missing" : "Valid", alive = u?.IsLive() ?? false,
                    level = u?.Data.PropertyData.Level ?? c.Level, star = u?.Data.PropertyData.Star ?? c.Star,
                    posRow = c.PosRow, posIndex = c.PosIndex, hp = u == null ? (int?)null : u.HpCurrent,
                    hpMax = u == null ? (int?)null : u.HpMax, properties,
                    installedSkills = structured ? ModelSkillKeys(battle, u).ToArray() : u?.SkillHandler?.GetAllSkillIds()?.OrderBy(k => k, StringComparer.Ordinal).ToArray() };
            }).ToArray();
        }

        public static string Category(SkillSelectionData ss)
        {
            if (ss == null) return "Unknown";
            if (ss.SSType == SkillSelectionType.ClassSelection) return "CampSkill";
            if (ss.SSType == SkillSelectionType.JobSelection) return "JobSkill";
            if (ss.skillData.TemplateType == SkillSelectionTemplate.PropertySkill)
                return ss.UnitRef == SkillSelectionData.AllPlayer || ss.affectRange == SkillSelectionAffectRange.AllFriendUnit ? "TeamProperty" : "HeroProperty";
            if (ss.SSType == SkillSelectionType.TeamPropertySkill || ss.SSType == SkillSelectionType.TeamPropertyUpgrade)
                return "TeamProperty";
            return "HeroSkill";
        }

        public static object Effect(FsBattleLogic battle, SS_SkillData effect)
        {
            var raw = effect.effectConfig;
            var status = effect.TemplateType == SkillSelectionTemplate.None ? "NotApplicable" : "Unsupported";
            var parsed = new List<object>();
            string error = null;
            if (!string.IsNullOrEmpty(raw) && raw.StartsWith("[PMO]", StringComparison.Ordinal))
            {
                try
                {
                    var modifiers = FsUnitPropertyModifyConfig.Parse(raw).modifiers;
                    if (modifiers == null || modifiers.Length == 0) throw new FormatException("Empty PMO");
                    foreach (var m in modifiers)
                        parsed.Add(new { property = m.Property.ToString(), propertyId = (int)m.Property,
                            opType = m.OpType.ToString(), opId = (int)m.OpType, rawValue = m.Value,
                            level = (int)m.Lv, isTeamProperty = m.IsTeamProperty,
                            valueUnit = m.OpType == NumericOperation.Pct || m.OpType == NumericOperation.CounterPct ? "per_mille" : m.OpType == NumericOperation.LevelScale ? "points_per_level_times_1000" : "CorePropertyRaw",
                            status = Enum.IsDefined(typeof(NumericOperation), m.OpType) && m.Property.ToString() != "None" ? "Valid" : "Unknown" });
                    status = "Valid";
                }
                catch (Exception ex) { status = "ParseError"; error = ex.Message; }
            }
            var refs = (effect.skillList ?? Array.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(key => {
                var data = battle.DataService.GetSkillParameterData(key);
                return new { key, status = data == null ? "Unknown" : "Valid", parameterType = data?.GetType().Name };
            }).ToArray();
            return new { template = effect.TemplateType.ToString(), skillKey = effect.SkillKey,
                rawConfig = raw, hasReference = refs.Length > 0, references = refs,
                referenceStatus = refs.Length == 0 ? "NotApplicable" : refs.All(x => x.status == "Valid") ? "Valid" : "Unknown",
                status, modifiers = parsed, error,
                // This is parameter parsing, not a claim about triggered combat damage or final deltas.
                resolvedDeltaStatus = "NotApplicable" };
        }

        public static object Candidates(FsBattleLogic battle, FsSelectionContext ctx, List<BattleSkillSelectionItem> items, BattleJsonConfig config, IFsBattleWaveProcessor processor)
        {
            return ctx.Options.Select((option, i) => {
                var item = items != null && i < items.Count ? items[i] : null;
                var ss = item == null ? null : battle.DataService.GetSkillSelectionData(item);
                var targets = new List<FsUnitLogic>();
                var combo = processor as FsBattleWave_P10BattleEvent_Combo_Processor;
                if (combo?.Phase1Entry?.Type == 22) P10Ext.CollectAlivePlayerUnitsOfCamp(battle, combo.Phase1Entry.TargetId, targets);
                else if (combo?.Phase1Entry?.Type == 32) battle.EntityService.CollectAlivePlayerUnits(targets);
                else if (item?.characterId == "ALL_PLAYER" || item?.characterId == "TEAM" ||
                    ss?.SSType == SkillSelectionType.ClassSelection || ss?.SSType == SkillSelectionType.JobSelection ||
                    ss?.affectRange == SkillSelectionAffectRange.AllFriendUnit || ss?.affectRange == SkillSelectionAffectRange.TeamUpgrade)
                    battle.EntityService.CollectAlivePlayerUnits(targets);
                else targets.AddRange(battle.EntityService.Units.Where(u => u.TeamID == BattleUnitTeam.Player && u.IsLive() && u.Data.Id == item?.characterId));
                var roster = config.PlayerUnits.Where(c => c.IsEnabled).ToArray();
                var targetSlots = roster.Select((c, slot) => new { c, slot }).Where(x => targets.Any(u =>
                    u.Data.Id == x.c.UnitId && u.PositionID.Index == x.c.PosIndex && u.PositionID.Row.ToString() == x.c.PosRow)).Select(x => x.slot).ToArray();
                return new { candidateIndex = i, payload = option.Slot, key = option.Key,
                    rawCardKey = item?.SkillSelectionKey ?? option.Key, target = item?.characterId ?? option.CharacterId,
                    rarity = option.Rarity, category = Category(ss), present = true, selectable = option.Selectable, targetSlots,
                    status = ss == null ? "Unsupported" : "Valid", affectRange = ss?.affectRange.ToString(),
                    unitRef = ss?.UnitRef, main = ss == null ? null : Effect(battle, ss.skillData),
                    secondary = ss == null ? null : Effect(battle, ss.skillDataSec) };
            }).ToArray();
        }

        public static object Resources(FsBattleLogic battle) => new {
            status = "Valid", level = battle.GetLevel(), lucky = battle.GetLucky(),
            exp = battle.GlobalDynamicService.GetExp(), refreshCount = battle.GlobalDynamicService.GetRefreshCount(),
            tickets = battle.TicketService.GetTicketCount(),
            expGainPct = battle.GlobalDynamicService.GetExpGainPct(),
            luckyOptionCountBonus = battle.GlobalDynamicService.GetLuckyUpOptionCount(),
            luckyMaxLevelBonus = battle.GlobalDynamicService.GetLuckyUpMaxLevel() };
    }
}
