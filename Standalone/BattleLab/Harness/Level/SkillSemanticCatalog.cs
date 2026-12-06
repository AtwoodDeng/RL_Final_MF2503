using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Runtime.CompilerServices;
using FrameSyncBattle;

namespace P10Battle.Harness
{
    // A fixed categorical definition, not a runtime card ID. Same template/refs/config share a token.
    // This deliberately learns static mechanics as categories; it does not pretend to predict combat deltas.
    public static class SkillSemanticCatalog
    {
        public static string Reference(SS_SkillData d)
        {
            var definition = JsonSerializer.Serialize(new { template = (int)d.TemplateType,
                references = d.skillList ?? Array.Empty<string>(), config = d.effectConfig ?? "" });
            return "skill-effect:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(definition))).ToLowerInvariant();
        }
        private static readonly ConditionalWeakTable<FsBattleDataService, HashSet<string>> Definitions = new();
        private static readonly ConditionalWeakTable<FsBattleDataService, HashSet<string>> Skills = new();
        public static bool KnownSkill(FsBattleDataService service, string key) =>
            Skills.GetValue(service, s => s.GetAllSkillParameterData().Select(d => d.Key).Where(k => !k.Contains("AutoGen")).ToHashSet()).Contains(key);
        public static bool IsStatic(FsBattleDataService service, SS_SkillData effect) =>
            Definitions.GetValue(service, s => s.GetAllSkillSelectionDatas().SelectMany(d => new[] {Reference(d.skillData), Reference(d.skillDataSec)}).ToHashSet()).Contains(Reference(effect));
        public static object Export(FsBattleDataService service) => new {
            definitions = service.GetAllSkillSelectionDatas().SelectMany(d => new[] {d.skillData, d.skillDataSec})
                .Where(d => d.TemplateType != SkillSelectionTemplate.None).GroupBy(Reference)
                .OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => new {
                    reference = g.Key, template = (int)g.First().TemplateType,
                    references = g.First().skillList ?? Array.Empty<string>(), config = g.First().effectConfig ?? ""
                }).ToArray(),
            selections = service.GetAllSkillSelectionDatas().Select(d => d.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray(),
            skills = service.GetAllSkillParameterData().Select(d => d.Key).Where(k => !k.Contains("AutoGen"))
                .Distinct().OrderBy(k => k, StringComparer.Ordinal).ToArray()
        };
    }
}
