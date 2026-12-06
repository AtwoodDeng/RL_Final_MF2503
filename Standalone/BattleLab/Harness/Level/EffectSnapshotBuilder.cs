using System;
using System.Collections.Generic;
using System.Linq;
using FrameSyncBattle;
using Game.Hotfix;

namespace P10Battle.Harness
{
    public static class EffectSnapshotBuilder
    {
        public static List<ChoiceEffect> Property(FsUnitPropertyModifyConfig cfg, int[] targets,
            string slot = "Main", string condition = "Always", string timing = "Immediate")
        {
            return (cfg.modifiers ?? Array.Empty<FsUnitPropertyModify>()).Select(m => new ChoiceEffect {
                Kind = "PropertyModify", Slot = slot, Timing = timing, Condition = condition, Targets = targets,
                Scope = m.IsTeamProperty ? "TeamResource" : "Roster", Property = m.Property.ToString(),
                Operation = (int)m.OpType, Level = (int)m.Lv, Value = m.Value,
                Status = m.Property == FsUnitPropertyType.None || !Enum.IsDefined(typeof(NumericOperation), m.OpType) ? "Unsupported" : "Valid"
            }).ToList();
        }
        public static List<ChoiceEffect> Damage(P10DamageProp cfg, int[] targets, string slot, string condition = "Always")
        {
            if (cfg == null) return new List<ChoiceEffect>();
            return new List<ChoiceEffect> { new ChoiceEffect { Kind = "Damage", Slot = slot, Condition = condition,
                Targets = targets, Value = cfg.VarPct, Parameters = new SortedDictionary<string, double> {
                    ["damageBasis"] = (int)cfg.PropType, ["damageCount"] = cfg.DmgCnt,
                    ["damageType"] = (int)cfg.DamageType, ["damageTags"] = (int)cfg.Tags } } };
        }
        public static List<ChoiceEffect> Buff(P10BBufConfig cfg, string slot)
        {
            return (cfg?.entries ?? Array.Empty<P10BBufEntry>()).Select(e => new ChoiceEffect {
                Kind = "DeferredBuff", Slot = slot, Timing = "NextFight", Reference = e.BuffKey,
                Scope = e.Scope.ToString(), Duration = e.Battles,
                // Reference validity alone does not prove that Buff mechanisms are encoded.
                Status = "Unsupported"
            }).ToList();
        }
        public static List<ChoiceEffect> Enemies(P10EnemyAddConfig cfg, string slot)
        {
            return (cfg?.entries ?? Array.Empty<P10EnemyAddEntry>()).Select(e => new ChoiceEffect {
                Kind = "EnemyAdd", Slot = slot, Timing = "FutureFights", Scope = "Enemy",
                Reference = e.MonsterId.ToString(), Duration = -1,
                Parameters = new SortedDictionary<string, double> { ["position"] = e.Slot },
                Status = "Unsupported" // Enemy mechanics/public preview still require catalog validation.
            }).ToList();
        }
        public static List<ChoiceEffect> Skill(FsBattleLogic battle, BattleSkillSelectionItem item, int[] targets,
            string slot = "Main", string condition = "Always", string timing = "Immediate")
        {
            var data = battle.DataService.GetSkillSelectionData(item);
            if (data == null) throw new InvalidOperationException("Missing actual displayed skill");
            var result = new List<ChoiceEffect>();
            foreach (var pair in new[] { (data.skillData, slot), (data.skillDataSec, slot == "Main" ? "Secondary" : slot) })
            {
                var effect = pair.Item1;
                if (effect.TemplateType == SkillSelectionTemplate.None) continue;
                if (!string.IsNullOrEmpty(effect.effectConfig) && effect.effectConfig.StartsWith("[PMO]", StringComparison.Ordinal))
                {
                    V3PropertyValidation.ValidateDirectPmo(effect.effectConfig);
                    var parsed = Property(FsUnitPropertyModifyConfig.Parse(effect.effectConfig), targets, pair.Item2, condition, timing);
                    if (parsed.Count == 0) throw new InvalidOperationException("Empty required PMO effect");
                    result.AddRange(parsed);
                }
                else
                {
                    if (!Enum.IsDefined(typeof(SkillSelectionTemplate), effect.TemplateType) || !SkillSemanticCatalog.IsStatic(battle.DataService, effect))
                        throw new InvalidOperationException("Skill definition outside static semantic catalog: " + data.Key);
                    result.Add(new ChoiceEffect { Kind = "SkillTemplate", Slot = pair.Item2, Condition = condition,
                        Timing = timing, Targets = targets, Reference = SkillSemanticCatalog.Reference(effect), MechanismSource = effect,
                        Parameters = new SortedDictionary<string, double> { ["templateType"] = (int)effect.TemplateType } });
                }
            }
            return result;
        }
        public static ChoiceEffect Hidden(string slot, string condition = "Always") => new ChoiceEffect {
            Kind = "Hidden", Slot = slot, Condition = condition, DetailsVisible = false
        };
    }
}
