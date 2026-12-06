using System.Collections.Generic;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// EditorJD「预置 SS」的战斗级收尾（规划见 Docs/specs/2026-09-27_EditorJD预置SkillSelection_Plan.md §5）：
    ///
    /// ① 单位级隔离预置的 SS → 只补写全局"已选"账（技能已由 <see cref="FsUnitLogic"/> 构造时施加到本单位）；
    /// ② 战斗级团队 SS（体系卡 / 全员卡 / 团队属性卡）→ 按生产语义（TeamWide）应用到全体存活玩家单位。
    ///
    /// ⚠ 必须在 PrecomputeSkillSelectionCache() **之后**调用：该缓存构建时会 `new HashSet` 重置 `_selectedSkillKeys`，
    ///    早写等于没写（规划 §5-C2 / R1）。调用点见 <see cref="InitStartData"/>。
    /// </summary>
    public partial class FsBattleLogic
    {
        /// <summary>预置 SS 的全局账播种 + 战斗级团队 SS 应用。</summary>
        private void ApplyInitSkillSelections(FsBattleStartData startData)
        {
            if (startData == null) return;

            SeedInitSkillSelectionBookkeeping(startData);
            ApplyInitTeamSkillSelections(startData);
        }

        /// <summary>
        /// ① 单位级（隔离模式）预置 SS：技能已在单位构造时施加，这里只补全局"已选"账，
        /// 使"已拥有 / 前置 ParentSelection / 冲突 ConflitSkill"三条判定与"玩家真选过"完全一致。
        ///
        /// 敌方单位不在此列（其 SS 只写单位账，避免污染玩家池 —— 规划 §5-C3）；
        /// 团队资源技能已在单位构造阶段被拒绝（未施加），此处同样不写账。
        /// </summary>
        private void SeedInitSkillSelectionBookkeeping(FsBattleStartData startData)
        {
            if (startData.PlayerTeamUnits == null) return;

            int seeded = 0;
            var seededKeys = new List<string>();

            foreach (var unitData in startData.PlayerTeamUnits)
            {
                var keys = unitData?.AdditionalSkill?.InitSkillSelections;
                if (keys == null) continue;

                for (int i = 0; i < keys.Length; i++)
                {
                    var ssData = ResolveInitSkillSelection(keys[i]);
                    if (ssData == null) continue;   // 单位构造阶段已报错，此处不重复刷屏

                    if (GetSelectedSkillKeys().Contains(ssData.Key)) continue;

                    AddSelectedSkill(ssData.Key);
                    seeded++;
                    seededKeys.Add(ssData.Key);
                }
            }

            if (seeded > 0)
            {
                UnityEngine.Debug.Log(
                    $"[EditorJD-InitSS] 全局已选账播种完成：{seeded} 张（{string.Join(", ", seededKeys)}）；" +
                    $"当前账本数={GetSelectedSkillKeys().Count}");
            }
        }

        /// <summary>
        /// ② 战斗级团队 SS：按填写顺序逐张走生产语义（<see cref="P10Ext.ApplySkillSelection"/>，全体存活玩家单位）。
        /// 顺序有意义 —— 前一张先入全局账，后一张的 ParentSkill / ParentSelection 才能通过前置判定。
        /// </summary>
        private void ApplyInitTeamSkillSelections(FsBattleStartData startData)
        {
            var keys = startData.InitTeamSkillSelectionKeys;
            if (keys == null || keys.Length == 0) return;

            var appliedKeys = new HashSet<string>();
            var usedClassTypes = new HashSet<ClassSelectionClassType>();
            bool dedupeClassType = P10Ext.ResolveClassSelectionTypeDedupe(this, null);
            var appliedDesc = new List<string>();

            var units = new List<FsUnitLogic>();

            for (int i = 0; i < keys.Length; i++)
            {
                var raw = keys[i];
                if (string.IsNullOrWhiteSpace(raw)) continue;

                var ssData = ResolveInitSkillSelection(raw);
                if (ssData == null)
                {
                    UnityEngine.Debug.LogError(
                        $"[EditorJD-InitSS] 找不到团队 SS Key: {raw.Trim()}（战斗级 InitTeamSkillSelectionKeys）。" +
                        $"请检查 Key 拼写与表内 Enable 是否为 1");
                    continue;
                }

                // 团队字段填个人卡：缺"落地单位"信息，无法落地 → 拒绝（规划 §4.1）
                if (!(ssData is ClassSelectionData) && ssData.affectRange == SkillSelectionAffectRange.Self)
                {
                    UnityEngine.Debug.LogError(
                        $"[EditorJD-InitSS] {ssData.Key} 是个人卡（Self），缺乏落地单位信息，" +
                        $"请填在对应单位的 ExtraInitSkillSelections；已跳过");
                    continue;
                }

                if (!appliedKeys.Add(ssData.Key))
                {
                    UnityEngine.Debug.Log($"[EditorJD-InitSS] {ssData.Key} 已应用过，跳过（来源: 战斗级）");
                    continue;
                }

                // 体系卡 ClassType 去重：开关=1 硬去重跳过；=0（默认）仅告警（规划 §4.2 / Q2=A）
                if (ssData is ClassSelectionData classData)
                {
                    if (usedClassTypes.Contains(classData.ClassType))
                    {
                        if (dedupeClassType)
                        {
                            UnityEngine.Debug.Log(
                                $"[EditorJD-InitSS] ClassType {classData.ClassType} 已应用过同类卡，" +
                                $"按 ClassSelectionTypeDedupe=1 跳过：{ssData.Key}");
                            continue;
                        }
                        UnityEngine.Debug.LogWarning(
                            $"[EditorJD-InitSS] ClassType {classData.ClassType} 出现第 2 张体系卡：{ssData.Key}" +
                            $"（ClassSelectionTypeDedupe=0，仅告警）");
                    }
                    usedClassTypes.Add(classData.ClassType);
                }

                units.Clear();
                EntityService.CollectAlivePlayerUnits(units);
                if (units.Count == 0)
                {
                    UnityEngine.Debug.LogWarning($"[EditorJD-InitSS] 无可作用单位，跳过团队 SS：{ssData.Key}");
                    continue;
                }

                P10Ext.ApplySkillSelection(this, units, ssData.Key);

                appliedDesc.Add(ssData.Key);
            }

            if (appliedDesc.Count > 0)
                UnityEngine.Debug.Log($"[EditorJD-InitSS] 战斗级团队 SS 已应用 {appliedDesc.Count} 张：{string.Join(", ", appliedDesc)}");
        }

        /// <summary>解析预置 SS Key（容错去掉误填的 SS_ 前缀）；查不到返回 null。</summary>
        private SkillSelectionData ResolveInitSkillSelection(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;

            var key = raw.Trim();
            var ssData = DataService.GetSkillSelectionData(key);
            if (ssData == null && key.StartsWith("SS_"))
                ssData = DataService.GetSkillSelectionData(key.Substring(3));
            return ssData;
        }
    }
}
