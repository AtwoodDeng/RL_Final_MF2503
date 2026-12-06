using System;
using System.Linq;
using FrameSyncBattle;
using Game.Hotfix;

namespace P10Battle.Harness
{
    internal static class LevelConfigurationProbe
    {
        // Inspect the tables actually loaded by the standalone runtime. This does
        // not scan bytes for strings, edit tables, or execute a battle.
        public static object Export(FsBattleDataService service, string fingerprint)
        {
            var skills = StandaloneDataTables.Get<DRP10BattleSkillParameter>();
            var buffs = StandaloneDataTables.Get<DRP10BattleBuff>();
            object Skill(string key)
            {
                var rows = skills.Where(x => x.Key == key).ToArray();
                var converted = service.GetSkillParameterData(key) as FsBattleSkillParameterData_DefaultSkill;
                return new { key, rowCount = rows.Length, id = rows.Length == 1 ? rows[0].Id.ToString() : null,
                    tableValue = rows.Length == 1 ? rows[0].ActionEffectConfig : null,
                    coreValue = converted?.PassiveData?.ActionEffectConfig };
            }
            const string wither = "BUF_nurse_wither";
            var buffRows = buffs.Where(x => x.Key == wither).ToArray();
            var buff = service.GetBuffData(wither);
            return new { version = "wide_table_runtime_probe_v1", dataFingerprint = fingerprint,
                baseball = Skill("SKI_baseball_fin_killcrit"), blue = Skill("SKI_blue_fin_pasv_dmg"),
                wither = new { key = wither, rowCount = buffRows.Length,
                    id = buffRows.Length == 1 ? buffRows[0].Id.ToString() : null,
                    tableValue = buffRows.Length == 1 ? (int?)buffRows[0].FlagTags : null,
                    coreValue = buff == null ? (int?)null : (int)buff.FlagTags,
                    isBad = buff?.HasFlagTag(BuffFlagTags.IsBad) ?? false },
                parameter1024 = Enum.GetName(typeof(FsBattleUnityParamType), 1024) };
        }
    }
}
