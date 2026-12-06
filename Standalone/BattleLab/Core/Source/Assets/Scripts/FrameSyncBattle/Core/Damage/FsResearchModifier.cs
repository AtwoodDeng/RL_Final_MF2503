using Game.Hotfix;
using UnityEngine;
namespace FrameSyncBattle
{
    /// <summary>Only frozen per-unit values; no UI, account singleton or network access during combat.</summary>
    public static class FsResearchModifier
    {
#if UNITY_EDITOR
        // 本调试开关不参与正式包；只有测试工具点击应用后才输出科研结算日志。
        private static bool s_EditorResearchTraceEnabled;
        private static int s_EditorResearchTraceLimit = 120;
        private static int s_EditorResearchTraceCount;
        public static void EditorConfigureResearchTrace(bool enabled, int limit = 120)
        {
            s_EditorResearchTraceEnabled = enabled;
            s_EditorResearchTraceLimit = Mathf.Clamp(limit, 1, 5000);
            s_EditorResearchTraceCount = 0;
            Debug.Log($"[P10ResearchTrace] status={(enabled ? "ON" : "OFF")} maxEntries={s_EditorResearchTraceLimit}");
        }
        private static void EditorTraceResearch(string message)
        {
            if (!s_EditorResearchTraceEnabled || s_EditorResearchTraceCount >= s_EditorResearchTraceLimit) return;
            s_EditorResearchTraceCount++;
            Debug.Log("[P10ResearchTrace] " + message);
            if (s_EditorResearchTraceCount == s_EditorResearchTraceLimit) Debug.LogWarning("[P10ResearchTrace] 已达到本次日志条数上限，停止输出明细；可在科研天赋页重新应用方案并调整上限。");
        }
#endif
        private static int Rate(FsUnitLogic unit,int type)
        {
            if (unit?.Data == null) return 0;
            bool eligible = (unit.TeamID == BattleUnitTeam.Player && unit.Data.ResearchPlayerOwned)
                || (unit.TeamID == BattleUnitTeam.Enermy && unit.Data.ResearchDefenseSnapshot);
            if (!eligible) return 0;
            var v=unit.Data.PropertyData?.ResearchEffects;return v!=null&&type<v.Length?v[type]:0;
        }
        private static bool Eligible(SkillBase skill)=>skill!=null&&(skill.SkillType==P10BattleSkillType.Attack||skill.SkillType==P10BattleSkillType.Final||skill.SkillType==P10BattleSkillType.Passive||skill.SkillType==P10BattleSkillType.PassiveSkill);
        private static bool Skill(SkillBase skill)=>Eligible(skill)&&skill.SkillType!=P10BattleSkillType.Attack;
        public static float Damage(FsDamageInfo info,int index,float value)
        {
            if(info.HasProcessTags(index,FsDamageInfoProcessTag.IsReflect))
            {
#if UNITY_EDITOR
                if (s_EditorResearchTraceEnabled) EditorTraceResearch($"kind=Damage skip=Reflect skill={info.Skill?.Key ?? "(none)"} beforeResearch={value:0.###} afterResearch={value:0.###}");
#endif
                return value;
            }
            bool dot=info.HasTags(FsDamageInfoTag.IsDotDamage),normal=Eligible(info.Skill)&&info.Skill.SkillType==P10BattleSkillType.Attack;
            int add=dot?Rate(info.Source,6):normal?Rate(info.Source,4):Skill(info.Skill)?Rate(info.Source,5):0;
            int reduction=0;
            if(!dot&&info.Source!=null&&info.Target!=null&&info.Source.TeamID!=info.Target.TeamID)
            {
                if(normal)reduction+=Rate(info.Target,9);else if(Skill(info.Skill))reduction+=Rate(info.Target,11);
                if(info.HasProcessTags(index,FsDamageInfoProcessTag.IsCritical)||info.HasProcessTags(index,FsDamageInfoProcessTag.IsSuperCritical))reduction+=Rate(info.Target,10);
                if(info.Source.Data!=null&&info.Source.Data.ResearchBoss)reduction+=Rate(info.Target,12);
            }
            float result = value*(10000L+add)/10000f*(10000L-Mathf.Clamp(reduction,0,2500))/10000f;
#if UNITY_EDITOR
            if (s_EditorResearchTraceEnabled) EditorTraceResearch($"kind=Damage skill={info.Skill?.Key ?? "(none)"} source={info.Source?.DisplayName ?? "(none)"} target={info.Target?.DisplayName ?? "(none)"} dot={dot} normal={normal} critical={info.HasProcessTags(index,FsDamageInfoProcessTag.IsCritical)} superCritical={info.HasProcessTags(index,FsDamageInfoProcessTag.IsSuperCritical)} addRaw={add} reduceRaw={reduction} reduceEffective={Mathf.Clamp(reduction,0,2500)} beforeResearch={value:0.###} afterResearch={result:0.###} damagePreview={Mathf.Max(1f,Mathf.Floor(result)):0.###}");
#endif
            return result;
        }
        public static float Heal(FsDamageInfo info,float value)
        {
            bool eligible = Eligible(info.Skill);
            int add = eligible ? Rate(info.Source,7) : 0;
            float result = eligible ? value*(10000L+add)/10000f : value;
#if UNITY_EDITOR
            if (s_EditorResearchTraceEnabled) EditorTraceResearch($"kind=Heal skill={info.Skill?.Key ?? "(none)"} source={info.Source?.DisplayName ?? "(none)"} target={info.Target?.DisplayName ?? "(none)"} eligible={eligible} addRaw={add} beforeResearch={value:0.###} afterResearch={result:0.###} note=healBeforeDuelScaleAndHpCap");
#endif
            return result;
        }
        public static float Armor(FsArmorInfo info,float value)
        {
            bool eligible = value > 0 && Eligible(info.Skill);
            int add = eligible ? Rate(info.Source,8) : 0;
            float result = eligible ? value*(10000L+add)/10000f : value;
#if UNITY_EDITOR
            if (s_EditorResearchTraceEnabled) EditorTraceResearch($"kind=Armor skill={info.Skill?.Key ?? "(none)"} source={info.Source?.DisplayName ?? "(none)"} target={info.Target?.DisplayName ?? "(none)"} eligible={eligible} addRaw={add} beforeResearch={value:0.###} afterResearch={result:0.###} armorPreview={Mathf.FloorToInt(result)} note=armorBeforeDuelScaleAndMinClamp");
#endif
            return result;
        }
    }
}
