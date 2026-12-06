using System;
using System.Collections.Generic;
using FrameSyncBattle;
using Game.Hotfix;
using UnityGameFramework.Runtime;

namespace P10Battle.Harness
{
    /// <summary>
    /// 真实属性计算（P2）：复刻生产 DataInfoHero.CalculateTotalAttr 的主干：
    ///   Hero.BaseProperty/ExtraProperty（基础 + 成长）
    ///   + HeroLvUp.ExtraProperty（等级加成，按 Lv+Qua）
    ///   + HeroStarUp.ExtraProperty（星级加成，按 StarLv+Qua）
    ///   + 装备（装备配置Id + 强化等级 → 主属性成长 + 强化词条；见 <see cref="HarnessEquipSpec"/>）
    /// 研究效果仍不参与（口径见 README 已知限制）。
    /// 英雄五维：等级/突破加算，升星独立乘算，装备百分比作用于成长后属性、固定值最后加算。
    /// 怪物显式 useHeroGrowthFormula=false 保留旧公式；百分比属性仍按百分点相加。
    /// </summary>
    public sealed class HarnessHeroAttr : UinfoHeroFacade
    {
        public override float CalculateTotalAttr(HeroInfo hero, int attr)
        {
            return CalculateTotalAttr(hero, attr, true, false, null);
        }

        public override float CalculateTotalAttr(HeroInfo hero, int attr, bool withEquipment, bool auditEquipment)
        {
            return CalculateTotalAttr(hero, attr, withEquipment, auditEquipment, null);
        }

        public override float CalculateTotalAttr(HeroInfo hero, int attr, bool useHeroGrowthFormula)
        {
            return CalculateTotalAttrCore(hero, attr, true, false, null, useHeroGrowthFormula);
        }

        /// <summary>
        /// 装备注入重载：equipmentOverride 为按装备配置Id 构造的实例列表（来自 JSON `equipSpecs`），
        /// 与 Unity 侧 DataInfoHero.CalculateTotalAttr(..., equipmentOverride) 同口径。
        /// </summary>
        public override float CalculateTotalAttr(HeroInfo hero, int attr, bool withEquipment, bool auditEquipment,
            IReadOnlyList<EquipmentInfo> equipmentOverride)
        {
            return CalculateTotalAttrCore(hero, attr, withEquipment, auditEquipment, equipmentOverride, true);
        }

        private float CalculateTotalAttrCore(HeroInfo hero, int attr, bool withEquipment, bool auditEquipment,
            IReadOnlyList<EquipmentInfo> equipmentOverride, bool useHeroGrowthFormula)
        {
            if (hero == null || hero.HeroId <= 0) return 0f;

            var drHero = FindHero(hero.HeroId);
            if (drHero == null)
            {
                FsDebug.LogWarning($"[HarnessHeroAttr] Hero 表找不到 HeroId={hero.HeroId}");
                return 0f;
            }

            var qua = drHero.Qua;
            float flatBase = 0f, pctBase = 0f, flatExtra = 0f, pctExtra = 0f;
            float equipmentFixed = 0f, equipmentPercent = 0f;

            var baseProp = FindParam3(drHero.BaseProperty, attr);
            if (baseProp != null)
            {
                if ((int)baseProp.Param2 == 0) flatBase += baseProp.Param3;
                else pctBase += baseProp.Param3;
            }

            var extraProp = FindParam3(drHero.ExtraProperty, attr);
            if (extraProp != null)
            {
                var growValue = extraProp.Param3 * (hero.Lv - 1);
                if ((int)extraProp.Param2 == 0) flatBase += growValue;
                else pctBase += growValue;
            }

            var lvUpProp = FindHeroLvUp(hero.Lv, qua, attr);
            var isPercentAttr = DataCfgHeroProperty.IsPercentProperty(attr);
            // 百分比属性：HeroLvUp 的百分比值按「80级成长期望」做乘算系数，不直接加百分点（与生产 HeroInfos 同口径）。
            if (lvUpProp != null && !(isPercentAttr && (int)lvUpProp.Param2 == 1))
            {
                if ((int)lvUpProp.Param2 == 1) pctExtra += lvUpProp.Param3;
                else flatExtra += lvUpProp.Param3;
            }

            var starUpProp = FindHeroStarUp(hero.StarLv, qua, attr);
            if (starUpProp != null)
            {
                if ((int)starUpProp.Param2 == 1) pctExtra += starUpProp.Param3;
                else flatExtra += starUpProp.Param3;
            }

            // ---- 装备加成（主属性按强化等级成长 + 强化词条），研究加成 BattleLab 侧仍为 0 ----
            if (equipmentOverride != null && equipmentOverride.Count > 0)
            {
                var equipmentById = EnsureEquipmentIndex();
                var enhanceByTypeLevel = EnsureEnhanceIndex();
                for (var i = 0; i < equipmentOverride.Count; i++)
                {
                    var equip = equipmentOverride[i];
                    if (equip == null) continue;
                    if (!equipmentById.TryGetValue(equip.EquipmentId, out var drEquip))
                    {
                        FsDebug.LogWarning($"[HarnessHeroAttr] Equipment 表找不到 EquipmentID={equip.EquipmentId}（已跳过）");
                        continue;
                    }

                    var mainAttr = FindParam3(drEquip.Property, attr);
                    float applied = 0f;
                    var factor = GetMainPropertyGrowthFactor(drEquip, equip.Lv);
                    if (mainAttr != null)
                    {
                        applied = mainAttr.Param3 * factor;
                        if ((int)mainAttr.Param2 == 0) { flatExtra += applied; equipmentFixed += applied; }
                        else { pctExtra += applied; equipmentPercent += applied; }
                    }

                    float enhanceApplied = 0f;
                    var enhance = FindEnhance(enhanceByTypeLevel, drEquip.EnhanceType, equip.Lv, attr);
                    if (enhance != null)
                    {
                        enhanceApplied = enhance.Param3;
                        if ((int)enhance.Param2 == 0) { flatExtra += enhance.Param3; equipmentFixed += enhance.Param3; }
                        else { pctExtra += enhance.Param3; equipmentPercent += enhance.Param3; }
                    }

                    if (auditEquipment)
                    {
                        UnityEngine.Debug.Log($"[EQUIP][DETAIL] HeroID={hero.HeroId} EquipEntityID={equip.EquipEntityId} EquipmentID={equip.EquipmentId} Lv={equip.Lv} Attr={attr} MainRaw={(mainAttr == null ? 0f : mainAttr.Param3)} MainApplied={applied} MainFactor={factor} MainType={(mainAttr == null ? -1 : (int)mainAttr.Param2)} EnhanceType={drEquip.EnhanceType} EnhanceApplied={enhanceApplied} EnhanceValueType={(enhance == null ? -1 : (int)enhance.Param2)}");
                    }
                }
            }

            float total;
            bool isCoreAttr = attr == DataCfgHeroProperty.Atk || attr == DataCfgHeroProperty.MoFaAtk
                || attr == DataCfgHeroProperty.Def || attr == DataCfgHeroProperty.MoFaDef || attr == DataCfgHeroProperty.Hp;
            if (useHeroGrowthFormula && isCoreAttr)
            {
                float initialFixed = baseProp != null && (int)baseProp.Param2 == 0 ? baseProp.Param3 : 0f;
                float advanceRate = lvUpProp != null && (int)lvUpProp.Param2 == 1 ? lvUpProp.Param3 : 0f;
                float advanceFixed = lvUpProp != null && (int)lvUpProp.Param2 == 0 ? lvUpProp.Param3 : 0f;
                float starRate = starUpProp != null && (int)starUpProp.Param2 == 1 ? starUpProp.Param3 : 0f;
                float starFixed = starUpProp != null && (int)starUpProp.Param2 == 0 ? starUpProp.Param3 : 0f;
                float heroBase = (flatBase + initialFixed * advanceRate + advanceFixed) * (1f + starRate) + starFixed;
                total = heroBase * (1f + equipmentPercent) + equipmentFixed + pctBase;
            }
            else if (isPercentAttr)
            {
                // 百分比属性：HeroLvUp 的百分比值乘在「80级成长期望」上（每级成长×79，系统基线不计入），
                // 暴伤(15)配置为 150% 基线以上的额外值，把配置基础值也算进「当前值与基础暴伤之差」。
                float anchor80 = 0f;
                if (extraProp != null && (int)extraProp.Param2 == 1) anchor80 += extraProp.Param3 * 79f;
                if (attr == DataCfgHeroProperty.CritHurt && baseProp != null && (int)baseProp.Param2 == 1) anchor80 += baseProp.Param3;
                float advanceCoefficient = lvUpProp != null && (int)lvUpProp.Param2 == 1 ? lvUpProp.Param3 : 0f;
                total = flatBase + flatExtra + pctBase + pctExtra + advanceCoefficient * anchor80;
            }
            else
                total = (flatBase + flatExtra) * (1f + pctExtra) + pctBase;

            // 与生产 DataInfoHero.CalculateTotalAttr 的 auditEquip 日志格式一致，便于 Unity vs Harness 属性逐项 diff
            if (auditEquipment)
            {
                UnityEngine.Debug.Log($"[EQUIP][TOTAL] HeroID={hero.HeroId} Lv={hero.Lv} Attr={attr} IsPercentProperty={DataCfgHeroProperty.IsPercentProperty(attr)} FlatBase={flatBase} FlatExtra={flatExtra} ResearchFixed=0 PctBase={pctBase} PctExtra={pctExtra} IncludeResearch={withEquipment} UseHeroGrowthFormula={useHeroGrowthFormula} EquipmentFixed={equipmentFixed} EquipmentPercent={equipmentPercent} Final={total}");
            }

            return total;
        }

        /// <summary>
        /// 装备主属性成长系数：与 DataCfgEquipment.GetMainPropertyGrowthFactor 同公式
        /// （旧装备 SetID 空或 MaxLevel&lt;=0 不缩放；否则 0.25 + 0.75*Lv/MaxLevel）。
        /// </summary>
        private static float GetMainPropertyGrowthFactor(DREquipment equipment, int level)
        {
            if (equipment == null) return 1f;
            if (string.IsNullOrEmpty(equipment.SetID)) return 1f;
            if (equipment.MaxLevel <= 0) return 1f;

            var currentLevel = Math.Min(Math.Max(level, 0), equipment.MaxLevel);
            return 0.25f + 0.75f * currentLevel / equipment.MaxLevel;
        }

        private static DREquipment[] s_equipmentRows;
        private static Dictionary<long, DREquipment> s_equipmentById;
        private static DREquipmentEnhance[] s_enhanceRows;
        private static Dictionary<(int Type, int Level), DREquipmentEnhance> s_enhanceByTypeLevel;

        private static Dictionary<long, DREquipment> EnsureEquipmentIndex()
        {
            var rows = StandaloneDataTables.Get<DREquipment>();
            if (ReferenceEquals(rows, s_equipmentRows)) return s_equipmentById;

            s_equipmentRows = rows;
            s_equipmentById = new Dictionary<long, DREquipment>(rows.Length);
            foreach (var row in rows) s_equipmentById[row.Id] = row;
            return s_equipmentById;
        }

        private static Dictionary<(int Type, int Level), DREquipmentEnhance> EnsureEnhanceIndex()
        {
            var rows = StandaloneDataTables.Get<DREquipmentEnhance>();
            if (ReferenceEquals(rows, s_enhanceRows)) return s_enhanceByTypeLevel;

            s_enhanceRows = rows;
            s_enhanceByTypeLevel = new Dictionary<(int Type, int Level), DREquipmentEnhance>(rows.Length);
            foreach (var row in rows) s_enhanceByTypeLevel[(row.Type, row.Level)] = row;
            return s_enhanceByTypeLevel;
        }

        private static Params3 FindEnhance(Dictionary<(int Type, int Level), DREquipmentEnhance> index,
            int enhanceType, int level, int attr)
        {
            if (index == null) return null;
            return index.TryGetValue((enhanceType, level), out var row) ? FindParam3(row.Property, attr) : null;
        }

        private static DRHero FindHero(int heroId)
        {
            foreach (var row in StandaloneDataTables.Get<DRHero>())
                if (row.Id == heroId) return row;
            return null;
        }

        private static Params3 FindHeroLvUp(int lv, int qua, int attr)
        {
            foreach (var row in StandaloneDataTables.Get<DRHeroLvUp>())
            {
                if (row.Lv != lv || row.Qua != qua) continue;
                return FindParam3(row.ExtraProperty, attr);
            }
            return null;
        }

        private static Params3 FindHeroStarUp(int starLv, int qua, int attr)
        {
            foreach (var row in StandaloneDataTables.Get<DRHeroStarUp>())
            {
                if (row.StarLv != starLv || row.Qua != qua) continue;
                return FindParam3(row.ExtraProperty, attr);
            }
            return null;
        }

        private static Params3 FindParam3(string packed, int attr)
        {
            if (string.IsNullOrEmpty(packed)) return null;
            foreach (var seg in packed.Split('|'))
            {
                var parts = seg.Split('#');
                if (parts.Length < 3) continue;
                if (!float.TryParse(parts[0], out var param1)) continue;
                if ((int)param1 != attr) continue;
                float.TryParse(parts[1], out var param2);
                float.TryParse(parts[2], out var param3);
                return new Params3 { Param1 = param1, Param2 = param2, Param3 = param3 };
            }
            return null;
        }
    }
}
