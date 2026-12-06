using System.Collections.Generic;
using Game.Hotfix;

namespace FrameSyncBattle
{
    public static partial class P10Ext
    {
        /// <summary>
        /// 按技能安装规则收集选择项对应的实际技能 Key，追加到输出列表。
        /// 只解析配置，不安装、替换或移除技能。分组技能必须提供所属单位。
        /// </summary>
        public static void CollectResolvedSkillKeys(
            FsBattleLogic battle,
            FsUnitLogic owner,
            SS_SkillData data,
            List<string> output)
        {
            if (battle?.DataService == null || output == null) return;

            switch (data.TemplateType)
            {
                case SkillSelectionTemplate.ModifyDmgSkill:
                case SkillSelectionTemplate.ModifyBuffSkill:
                case SkillSelectionTemplate.ModifySingleBuffSkill:
                case SkillSelectionTemplate.CastBuffSkill:
                case SkillSelectionTemplate.TeamPropertySkill:
                case SkillSelectionTemplate.PropertySkill:
                    AppendResolvedHudSkillKey(battle, data.SkillKey, output);
                    break;

                case SkillSelectionTemplate.NewSkill:
                    if (string.IsNullOrEmpty(data.skillRef)) return;
                    foreach (var key in data.skillRef.Split('|'))
                    {
                        // 与 SkillHandler 一致，遇到缺失配置时停止处理该选择项。
                        if (!AppendResolvedHudSkillKey(battle, key, output)) return;
                    }
                    break;

                case SkillSelectionTemplate.NewSkillGroup:
                    if (owner == null || string.IsNullOrEmpty(data.skillRef)) return;
                    var resolvedKey = battle.DataService.ResolveSkillKeyByGroup(
                        data.skillRef, owner.HeroId, owner.Property.Get(FsUnitPropertyType.Star));
                    AppendResolvedHudSkillKey(battle, resolvedKey, output);
                    break;

                case SkillSelectionTemplate.ReplaceSkill:
                    if (string.IsNullOrEmpty(data.skillRef)) return;
                    var parts = data.skillRef.Split('|');
                    // 第一段只用于移除旧技能，第二段才是实际添加的新技能。
                    if (parts.Length > 1) AppendResolvedHudSkillKey(battle, parts[1], output);
                    break;
            }
        }

        private static bool AppendResolvedHudSkillKey(FsBattleLogic battle, string key, List<string> output)
        {
            if (string.IsNullOrEmpty(key)) return false;
            var skill = battle.DataService.GetSkillParameterData(key);
            if (skill == null || string.IsNullOrEmpty(skill.Key)) return false;
            output.Add(skill.Key);
            return true;
        }
    }
}
