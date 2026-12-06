using Game.Hotfix;
using System.Collections.Generic;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10Ext 分块：Combo 属性卡的**定向** PMO 应用。
    ///
    /// 为什么需要新接口：既有 <see cref="ApplyP10BattlePMO"/> 没有目标参数
    /// （`P10Ext.PmoApply.cs:23-70`），单位向 modifier 会无条件作用到全体存活玩家，
    /// 无法实现「只对某角色 / 某阵营 / 某职业生效」。
    ///
    /// 约束：**不改原方法签名、不加可选参数**（规划 §4.0）；本文件是纯新增重载。
    /// 语义与既有实现逐条对齐，唯一差别 = 单位向 modifier 只施加到 <paramref name="targets"/>。
    /// </summary>
    public static partial class P10Ext
    {
        /// <summary>
        /// 应用属性修改配置到**指定单位集合**（Combo 的 12 / 22 / 32 用）。
        ///
        /// · 团队资源属性（IsTeamProperty：77 幸运 / 80 经验 / 81 等级 / 82 经验效率 / 83 刷新次数）
        ///   仍走 <c>ApplyTeamPropertyModify</c> 的**全局**语义 —— 既有系统没有 per-camp / per-job 容器，
        ///   无法按目标隔离（规划 §6 R5 / §9 Q8）。
        /// · 单位属性 modifier 只施加到 targets 里的单位（与既有实现同样走 AddTeamPropertySkill）。
        /// </summary>
        public static void ApplyComboPMOToUnits(
            FsBattleLogic battle,
            FsUnitPropertyModifyConfig config,
            P10EventInfo info,
            List<FsUnitLogic> targets)
        {
            if (battle == null) return;
            if (config.modifiers == null || config.modifiers.Length == 0) return;

            var key = info?.Key ?? "";
            var title = info?.Title ?? "";
            var desc = info?.Desc ?? Cfg.Ins.Battle.BattleText.DefaultPropertyTips;
            var icon = info?.Icon ?? "";

            // 分离团队向 / 单位向（与既有实现同一判据）
            var unitModifiers = new List<FsUnitPropertyModify>();
            var teamModifiers = new List<FsUnitPropertyModify>();
            for (int i = 0; i < config.modifiers.Length; i++)
            {
                var modifier = config.modifiers[i];
                if (modifier.IsTeamProperty) teamModifiers.Add(modifier);
                else unitModifiers.Add(modifier);
            }

            // ⚠ targets 为空时只应用团队向（Combo 语义：目标已死亡/不存在 → 单位向无对象）
            var validTargets = new List<FsUnitLogic>();
            if (targets != null)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    var u = targets[i];
                    if (u == null || u.IsDead || u.IsRemoved) continue;
                    validTargets.Add(u);
                }
            }
            if (validTargets.Count == 0 && unitModifiers.Count > 0)
            {
                UnityEngine.Debug.LogWarning($"[P10BattleEvent_Combo][PMO] key={key} 目标单位为空/全死亡 → 单位向 {unitModifiers.Count} 个 modifier 无对象可施加");
            }

            // ① 团队向：全局（既有语义，无法按目标隔离）
            for (int i = 0; i < teamModifiers.Count; i++)
            {
                battle.ApplyTeamPropertyModify(teamModifiers[i]);
            }

            if (teamModifiers.Count > 0)
            {
                var teamConfig = new FsUnitPropertyModifyConfig { modifiers = teamModifiers.ToArray() };

                var allIds = new List<int>();
                for (int i = 0; i < validTargets.Count; i++) allIds.Add(validTargets[i].Id);

                var teamEvt = GameEvent.Create<GE_BattlePhase_ApplyPMO>(battle.GetCurrentCmd());
                teamEvt.Config = teamConfig;
                teamEvt.ModifiedUnitIds = allIds;
                teamEvt.Key = key;
                teamEvt.Name = title;
                teamEvt.Desc = desc;
                teamEvt.RaiseToBattle(battle);
                teamEvt.Recycle();
            }

            // ② 单位向：只对 targets
            if (unitModifiers.Count > 0 && validTargets.Count > 0)
            {
                var unitConfig = new FsUnitPropertyModifyConfig { modifiers = unitModifiers.ToArray() };

                var modifiedIds = new List<int>();
                for (int i = 0; i < validTargets.Count; i++)
                {
                    var unit = validTargets[i];
                    unit.SkillHandler.AddTeamPropertySkill(battle, key, unitConfig, title, desc, icon);
                    modifiedIds.Add(unit.Id);
                }

                var evt = GameEvent.Create<GE_BattlePhase_ApplyPMO>(battle.GetCurrentCmd());
                evt.Config = unitConfig;
                evt.ModifiedUnitIds = modifiedIds;
                evt.Key = key;
                evt.Name = title;
                evt.Desc = desc;
                evt.RaiseToBattle(battle);
                evt.Recycle();

                P10Log($"[P10BattleEvent_Combo][PMO] key={key} 单位向 {unitModifiers.Count} 个 modifier → {modifiedIds.Count} 个目标单位");
            }

            // ③ 飘字：单位向由 SkillTeamProperty 自汇报，这里只汇报团队向（避免双飘，与既有实现一致）
            RaiseGainPropertyBuffByPmo(battle, validTargets, teamModifiers.ToArray(), key);

            P10Log($"[P10BattleEvent_Combo][PMO] 完成 key={key} 团队向={teamModifiers.Count} 单位向={unitModifiers.Count} " +
                   $"目标={validTargets.Count}");
        }
    }
}