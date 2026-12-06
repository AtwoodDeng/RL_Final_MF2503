using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using System.Text.RegularExpressions;
using System;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10Ext 分块（partial）：单位与技能基础配置转换：战斗单位表、英雄属性过滤器表、默认技能参数表解析。
    /// 由 P10Ext.cs 按功能区拆分而来（原行 459 - 569），代码内容未做改动。
    /// </summary>
    public static partial class P10Ext
    {
        /// <summary>按模型解析默认挂点和单位覆写。整表载入时运行，结果下标与原表一致。</summary>
        public static FsStatusBarPlacement?[] ResolveStatusBarPlacements(DRP10BattleUnit[] rows)
        {
            var placements = new FsStatusBarPlacement?[rows.Length];
            var defaultRows = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < rows.Length; ++i)
            {
                var row = rows[i];
                if (row.StatusBarMode == 0)
                {
                    if (row.StatusBarX != 0 || row.StatusBarY != 0 || row.StatusBarGap != 0)
                        FsDebug.LogWarning($"[P10BattleUnit] {row.Key} 的 StatusBarMode 为 0，将忽略该行填写的血条坐标和间距。");
                    continue;
                }

                if ((row.StatusBarMode != 1 && row.StatusBarMode != 2) || string.IsNullOrWhiteSpace(row.Model))
                {
                    FsDebug.LogError($"[P10BattleUnit] {row.Key} 血条配置无效，Model='{row.Model}', StatusBarMode={row.StatusBarMode}。");
                    continue;
                }

                if (row.StatusBarMode == 1)
                {
                    if (defaultRows.TryGetValue(row.Model, out int first))
                    {
                        placements[first] = null;
                        FsDebug.LogError($"[P10BattleUnit] 模型 {row.Model} 有重复的默认血条行 {rows[first].Key} 和 {row.Key}，该模型的默认挂点已停用。");
                        continue;
                    }
                    defaultRows.Add(row.Model, i);
                }

                if (!IsFiniteStatusBarValue(row.StatusBarX) || !IsFiniteStatusBarValue(row.StatusBarY)
                    || !IsFiniteStatusBarValue(row.StatusBarGap) || row.StatusBarGap < 0f)
                {
                    FsDebug.LogError($"[P10BattleUnit] {row.Key} 的血条坐标和间距须为有限数值，间距须大于等于 0。");
                    continue;
                }
                placements[i] = new FsStatusBarPlacement(row.StatusBarX, row.StatusBarY, row.StatusBarGap);
            }

            for (int i = 0; i < rows.Length; ++i)
            {
                var row = rows[i];
                if (row.StatusBarMode == 0 && row.Model != null && defaultRows.TryGetValue(row.Model, out int source))
                    placements[i] = placements[source];
            }
            return placements;
        }

        private static bool IsFiniteStatusBarValue(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        public static FsUnitTypeData Parse2FsUnitData(this DRP10BattleUnit cfg)
        {
            FsUnitTypeData data = new FsUnitTypeData();
            data.Id = cfg.Key;
            data.Name = cfg.Name;
            data.Model = cfg.Model;
            data.Icon = cfg.Icon;
            data.TargetInfo = cfg.TargetInfo;
            data.InitSkills = P10ConfigUtils.Split2ConfigArray(cfg.Skills);
            data.InitSkillGroups = P10ConfigUtils.Split2ConfigArray(cfg.SkillGroups);
            data.ChaseType = cfg.ChaseType;
            data.Tag = cfg.Tag;
            data.DeathVFX = cfg.DeathVFX;
            return data;
        }


        public static FsBattleHeroPropertyFilterData Parse2BattleHeroPropertyFilterData(this DRP10BattleHeroPropertyFilter cfg)
        {
            var data = new FsBattleHeroPropertyFilterData();
            if (cfg == null)
                return data;

            data.Id = cfg.Key;
            data.Name = cfg.Name;
            data.Description = cfg.Description;

            // PropertyDict：收集所有非 0 属性（既有语义，权重池 / 调试面板依赖）。
            // AllWeights：同列但保留 0（PMO 自动生成技能用：权重 > 0 = 正向属性池；<= 0 = 负向属性池）。
            void Add(FsUnitPropertyType propertyType, int weight)
            {
                if (weight != 0)
                    data.PropertyDict[propertyType] = weight;
                data.AllWeights[propertyType] = weight;
            }

            // ClassWeightDict（Crit/Ulta/Heal/Pasv 派系权重）已于 2026-11-09 废弃：
            // 体系卡改为按 RequireClassCount 档位权重抽取，不再读取四列。

            Add(FsUnitPropertyType.HpMax, cfg.MaxHp);
            Add(FsUnitPropertyType.Attack, cfg.Attack);
            Add(FsUnitPropertyType.MagicAttack, cfg.MagicAttack);
            Add(FsUnitPropertyType.Defend, cfg.Defend);
            Add(FsUnitPropertyType.MagicDefend, cfg.MagicDefend);
            Add(FsUnitPropertyType.PhysicsDmgPct, cfg.PhysicsDmgPct);
            Add(FsUnitPropertyType.PhysicsDefPct, cfg.PhysicsDefPct);
            Add(FsUnitPropertyType.MagicDmgPct, cfg.MagicDmgPct);
            Add(FsUnitPropertyType.MagicDefPct, cfg.MagicDefPct);
            Add(FsUnitPropertyType.AllDmgPct, cfg.AllDmgPct);
            Add(FsUnitPropertyType.AllDefPct, cfg.AllDefPct);
            Add(FsUnitPropertyType.AttackSpdPct, cfg.AttackSpdPct);
            Add(FsUnitPropertyType.CriticalPct, cfg.CriticalPct);
            Add(FsUnitPropertyType.CriticalPctDef, cfg.CriticalPctDef);
            Add(FsUnitPropertyType.CriticalBonusPct, cfg.CriticalBonusPct);
            Add(FsUnitPropertyType.AccuratePct, cfg.AccuratePct);
            Add(FsUnitPropertyType.DodgePct, cfg.DodgePct);
            Add(FsUnitPropertyType.CauseHealPct, cfg.CauseHealPct);
            Add(FsUnitPropertyType.GetHealPct, cfg.GetHealPct);
            Add(FsUnitPropertyType.EffectAccuratePct, cfg.EffectAccuratePct);
            Add(FsUnitPropertyType.EffectDefPct, cfg.EffectDefPct);
            Add(FsUnitPropertyType.MpRecoverRate, cfg.MpRecoverRate);
            Add(FsUnitPropertyType.TeamLucky, cfg.Lucky);
            Add(FsUnitPropertyType.TeamExperience, cfg.Experience);

            // 派系（Crit/Ulta/Heal/Pasv）四列自 2026-11-09 起不再读取（档位权重替代）。
            return data;
        }

        public static FsBattleSkillParameterData_DefaultSkill Parse2BattleSkillParameterData_DefaultSkill(this DRP10BattleSkillParameter cfg)
        {
            var data = new FsBattleSkillParameterData_DefaultSkill();
            if (cfg == null) return data;

            data.Key = cfg.Key;
            data.GroupKey = cfg.GroupKey;
            data.AttachToKey = cfg.AttachToKey;
            data.HeroId = cfg.HeroId;
            data.Name = cfg.Name;
            data.Desc = cfg.Desc;
            // 图标（此前漏传）：PMO 自动生成卡取「英雄普攻图标」依赖此字段（见 P10Ext.ResolveHeroNormalAttackIcon）
            data.Icon = cfg.Icon;
            data.Cooldown = cfg.CoolDown;
            data.AddMp = cfg.AddMp;
            data.CostMp = cfg.CostMp;
            data.SkillType = (P10BattleSkillType)cfg.SkillType; 
            data.SkillSubKey = cfg.SkillSubKey;

            // 子弹信息（主）
            data.MissileKey = cfg.MissileKey;
            if (!string.IsNullOrEmpty(cfg.DamageCfg) || !string.IsNullOrEmpty(cfg.DamageModifierCfg) || !string.IsNullOrEmpty(cfg.BuffCfg) || !string.IsNullOrEmpty(cfg.TargetSelectorCfg) || !string.IsNullOrEmpty(cfg.MissileCount))
            {
                data.BulletData = new FsBattleSkillParameterData_DefaultSkill.BulletInfo();
                data.BulletData.ParseFrom(cfg.MissileKey, cfg.DamageCfg, cfg.DamageModifierCfg, cfg.BuffCfg, cfg.TargetSelectorCfg, cfg.MissileCount);
            }

            // 子弹信息（次）
            data.MissileKeySec = cfg.MissileKeySec;
            if (!string.IsNullOrEmpty(cfg.DamageCfgSec) || !string.IsNullOrEmpty(cfg.DamageModifierCfgSec) || !string.IsNullOrEmpty(cfg.BuffCfgSec) || !string.IsNullOrEmpty(cfg.TargetSelectorCfgSec))
            {
                data.BulletDataSec = new FsBattleSkillParameterData_DefaultSkill.BulletInfo();
                // 发射数量不分主次:表里只有一列 MissileCount,主/次弹共用同一个值
                data.BulletDataSec.ParseFrom(cfg.MissileKeySec, cfg.DamageCfgSec, cfg.DamageModifierCfgSec, cfg.BuffCfgSec, cfg.TargetSelectorCfgSec, cfg.MissileCount);
            }

            // 被动信息
            if (!string.IsNullOrEmpty(cfg.TriggerConditionConfig) || !string.IsNullOrEmpty(cfg.ActionEffectConfig)
                || !string.IsNullOrEmpty(cfg.PassiveskillCounterAdd) || !string.IsNullOrEmpty(cfg.PassiveskillCounterSubstract) || !string.IsNullOrEmpty(cfg.PassiveskillCounterConsume))
            {
                data.PassiveData = new FsBattleSkillParameterData_DefaultSkill.PassiveInfo();
                data.PassiveData.Parse(cfg.TriggerConditionConfig, cfg.TriggerRule, cfg.ActionTemplate , cfg.ActionEffectConfig, cfg.ActionTargetSelector,
                    cfg.PassiveskillCounterAdd, cfg.PassiveskillCounterSubstract, cfg.PassiveskillCounterConsume);
            }

            return data;
        }

    }
}
