using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using System.Text.RegularExpressions;
using System;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10Ext 分块（partial）：PMO 应用：属性修改配置落地（单位向 / 团队向）、属性技能首用 / 重放 / 回退与获得属性 Buff 事件广播。
    /// 由 P10Ext.cs 按功能区拆分而来（原行 1186 - 1522），代码内容未做改动。
    /// </summary>
    public static partial class P10Ext
    {
        /// <summary>
        /// 应用属性修改配置到场景中角色
        /// 区分单位向属性（直接加给每个存活角色）和团队向属性（通过 GlobalDynamicService 修改）
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="config">属性修改配置（可包含单位和团队混合 modifier）</param>
        /// <param name="info">事件展示信息（Key/Title/Desc/Icon）</param>
        public static void ApplyP10BattlePMO(
            FsBattleLogic battle,
            FsUnitPropertyModifyConfig config,
            P10EventInfo info)
        {
            if (config.modifiers == null || config.modifiers.Length == 0)
                return;

            var key = info?.Key ?? "";
            var title = info?.Title ?? "";
            var desc = info?.Desc ?? Cfg.Ins.Battle.BattleText.DefaultPropertyTips;
            var icon = info?.Icon ?? "";

            // 分离单位向和团队向 modifier
            var unitModifiers = new List<FsUnitPropertyModify>();
            var teamModifiers = new List<FsUnitPropertyModify>();

            foreach (var modifier in config.modifiers)
            {
                if (modifier.IsTeamProperty)
                {
                    teamModifiers.Add(modifier);
                }
                else
                {
                    unitModifiers.Add(modifier);
                }
            }

#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle, $"★★★【P10属性修改】事件: {title} ({key}) 共 {config.modifiers.Length} 个Modifier：团队 {teamModifiers.Count}，单位 {unitModifiers.Count}");
            foreach (var modifier in config.modifiers)
            {
                bool isTeam = modifier.IsTeamProperty;
                string category = isTeam ? "【团队】" : "【单位】";
                FsBattleLogUnity.Log(battle, $"  {category}属性 {modifier.Property} 操作 {modifier.OpType} 值 {modifier.Value} Lv {modifier.Lv}");
            }
#endif

            // 存活友方单位只收集一次：团队向事件 / 单位向技能 / 飘字三处共用同一份快照
            List<FsUnitLogic> aliveUnits = new List<FsUnitLogic>();
            battle.EntityService.CollectAlivePlayerUnits(aliveUnits);

            // 团队向：通过 GlobalDynamicService 修改全局团队属性
            foreach (var modifier in teamModifiers)
            {
                battle.ApplyTeamPropertyModify(modifier);
            }

#if UNITY_EDITOR
            if (teamModifiers.Count > 0)
                FsBattleLogUnity.Log(battle, $"★★★【P10属性修改-团队】已应用 {teamModifiers.Count} 个团队属性");
#endif

            // 团队属性也发送 UI 事件 → AddInfoDefault
            if (teamModifiers.Count > 0)
            {
                var teamConfig = new FsUnitPropertyModifyConfig { modifiers = teamModifiers.ToArray() };

                List<int> allUnitIds = new List<int>();
                foreach (var u in aliveUnits) allUnitIds.Add(u.Id);

                var teamEvt = GameEvent.Create<GE_BattlePhase_ApplyPMO>(battle.GetCurrentCmd());
                teamEvt.Config = teamConfig;
                teamEvt.ModifiedUnitIds = allUnitIds;
                teamEvt.Key = key;
                teamEvt.Name = title;
                teamEvt.Desc = desc;
                teamEvt.RaiseToBattle(battle);
                teamEvt.Recycle();
            }

            // 单位向：为每个存活角色创建 SkillTeamProperty
            if (unitModifiers.Count > 0)
            {
                var unitConfig = new FsUnitPropertyModifyConfig
                {
                    modifiers = unitModifiers.ToArray()
                };

                List<int> modifiedIds = new List<int>();
                foreach (var unit in aliveUnits)
                {
                    unit.SkillHandler.AddTeamPropertySkill(battle, key, unitConfig, title, desc, icon);
                    modifiedIds.Add(unit.Id);
                }

#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $"★★★【P10属性修改-单位】共影响 {modifiedIds.Count} 个单位");
#endif

                // 发送 PropertyBuffFx 事件，驱动表现层显示属性提升特效
                if (modifiedIds.Count > 0)
                {
                    var evt = GameEvent.Create<GE_BattlePhase_ApplyPMO>(battle.GetCurrentCmd());
                    evt.Config = unitConfig;
                    evt.ModifiedUnitIds = modifiedIds;
                    evt.Key = key;
                    evt.Name = title;
                    evt.Desc = desc;
                    evt.RaiseToBattle(battle);
                    evt.Recycle();
                }
            }

            // 头顶「属性名 +数值」飘字：与 tmpl_buff_property 走同一条 GE_AnyUnitGainPropertyBuff 链路。
            // 【单一汇报者】单位向 modifier 由上面 AddTeamPropertySkill 创建出来的技能实例自己汇报
            // （SkillTeamProperty.OnAdd → ApplyPropertySkillFirst），此处只汇报团队向 modifier，
            // 否则同一批 Add/Pct 会被飘两次（双飘）。
            RaiseGainPropertyBuffByPmo(battle, aliveUnits, teamModifiers.ToArray(), key);
        }

        /// <summary>
        /// 【单一汇报者】技能属性链路唯一的飘字出口 —— 飘字值 = 本次操作对该属性的**净增量**（带符号）。
        ///
        /// · CounterAdd / CounterPct：Value × (newCounter - prevCounter)，op 归一化为 Add / Pct；
        /// · LevelScale（PMO 修改类型 5）：四舍五入(Value × 单位等级 ÷ 1000) × constantDelta，op 归一化为 Add；
        /// · Add / Pct（常量）：Value × constantDelta（+1 本次新增 / -1 本次移除 / 0 无变化）；
        /// · Cover：覆盖语义无法表达增量，跳过；
        /// · 净增量为 0 的条目跳过；**不做正负过滤**（debuff 获得、计数器削减/消费、层数削减都飘负向）；
        /// · isRemoval=true（buff 移除、技能移除）时，引擎并未回退的团队属性（80 经验 / 81 等级）不产生条目。
        ///
        /// 调用方只应是"真正改属性的那一步"：ApplyPropertySkillFirst / ReapplyPropertySkill /
        /// RevertPropertySkillFinal / ApplyPropertySkillToTargets / RaiseGainPropertyBuffByPmo(仅团队向) /
        /// P10Buff_Property / P10PassiveSkill_Aura.RefreshByCounter（光环计数器变化，逐受益单位）。
        /// 新增调用点前先确认不会与已有汇报点重复（重复 = 双飘）。
        /// </summary>
        public static void RaiseSkillPropertyGainBuff(
            FsBattleLogic battle,
            FsUnitLogic unit,
            FsUnitPropertyModifyConfig config,
            int prevCounter,
            int newCounter,
            int constantDelta,
            string key = null,
            bool isRemoval = false)
        {
            if (battle == null || unit == null) return;
            if (unit.IsDead || unit.IsRemoved) return;
            if (config.modifiers == null || config.modifiers.Length == 0) return;
            if (prevCounter == newCounter && constantDelta == 0) return;

            int counterDelta = newCounter - prevCounter;

            // 惰性构造：无有效增量时不产生 GC
            FsUnitPropertyModify[] deltas = null;
            for (int i = 0; i < config.modifiers.Length; i++)
            {
                var m = config.modifiers[i];
                if (m.Property == FsUnitPropertyType.None) continue;

                NumericOperation op = m.OpType;
                int value;
                if (op == NumericOperation.CounterAdd) { op = NumericOperation.Add; value = m.Value * counterDelta; }
                else if (op == NumericOperation.CounterPct) { op = NumericOperation.Pct; value = m.Value * counterDelta; }
                else if (op == NumericOperation.Add || op == NumericOperation.Pct) { value = m.Value * constantDelta; }
                else if (op == NumericOperation.LevelScale) { op = NumericOperation.Add; value = ScaleByLevel(battle, m, unit) * constantDelta; }
                else continue;   // Cover 覆盖语义无法表达增量

                if (value == 0) continue;

                // 移除时：80/81 引擎本就不回退，汇报会飘出一条并未发生的负向
                if (isRemoval && m.IsTeamProperty && !IsTeamPropertyRevertible(m.Property)) continue;

                deltas ??= new FsUnitPropertyModify[config.modifiers.Length];
                deltas[i] = new FsUnitPropertyModify { Property = m.Property, OpType = op, Lv = m.Lv, Value = value };
            }
            if (deltas == null) return;

            RaiseGainPropertyBuffEvent(battle, unit, deltas, key, newCounter, false, isRemoval);
        }

        /// <summary>技能属性：首次施加（OnAdd）。常量记 +1，计数器按 counter 全量。</summary>
        public static void ApplyPropertySkillFirst(
            FsBattleLogic battle, FsUnitLogic unit, FsUnitPropertyModifyConfig config, int counter, string key = null)
        {
            if (battle == null || unit == null) return;
            AddSkillSelectionBuff(battle, unit, null, config, counter);
            RaiseSkillPropertyGainBuff(battle, unit, config, 0, counter, constantDelta: 1, key: key);
        }

        /// <summary>技能属性：计数器变化重施（先回退旧值、再按新值施加），只汇报净值；常量净变化为 0。</summary>
        public static void ReapplyPropertySkill(
            FsBattleLogic battle, FsUnitLogic unit, FsUnitPropertyModifyConfig config,
            int prevCounter, int newCounter, string key = null)
        {
            if (battle == null || unit == null) return;
            if (prevCounter == newCounter) return;
            RemoveSkillSelectionBuff(battle, unit, null, config, prevCounter);
            AddSkillSelectionBuff(battle, unit, null, config, newCounter);
            RaiseSkillPropertyGainBuff(battle, unit, config, prevCounter, newCounter, constantDelta: 0, key: key);
        }

        /// <summary>
        /// 技能属性：技能移除（OnRemove）。回退全部加成并汇报一次负向，事件带 isRemoval=true，
        /// 表现层默认不显示（`m_FlyPropertyBuffOnRemoval`）。
        /// </summary>
        public static void RevertPropertySkillFinal(
            FsBattleLogic battle, FsUnitLogic unit, FsUnitPropertyModifyConfig config,
            int appliedCounter, string key = null)
        {
            if (battle == null || unit == null) return;
            RemoveSkillSelectionBuff(battle, unit, null, config, appliedCounter);
            RaiseSkillPropertyGainBuff(battle, unit, config, appliedCounter, 0, constantDelta: -1, key: key, isRemoval: true);
        }

        /// <summary>
        /// 技能属性：多目标重施 / 换目标。
        /// ① 旧目标按 prevCounter 回退（不汇报）② 新目标按 newCounter 施加（不汇报）③ 逐目标汇报一次净值：
        /// 留在新旧交集的只飘计数器净值；被丢弃的飘 -prevCounter 与常量 -1；新加入的飘 +newCounter 与常量 +1。
        /// 被丢弃的目标属于"效果削减"（不是 buff/技能移除），照常飘负向。
        /// </summary>
        public static void ApplyPropertySkillToTargets(
            FsBattleLogic battle,
            FsUnitPropertyModifyConfig config,
            List<FsUnitLogic> oldTargets,
            List<FsUnitLogic> newTargets,
            int prevCounter,
            int newCounter,
            string key = null)
        {
            if (battle == null) return;
            if (config.modifiers == null || config.modifiers.Length == 0) return;

            int oldCount = oldTargets?.Count ?? 0;
            int newCount = newTargets?.Count ?? 0;

            // ① 旧目标回退（不汇报）
            for (int i = 0; i < oldCount; i++)
            {
                var t = oldTargets[i];
                if (t == null) continue;
                RemoveSkillSelectionBuff(battle, t, null, config, prevCounter);
            }

            // ② 新目标施加（不汇报）
            for (int i = 0; i < newCount; i++)
            {
                var t = newTargets[i];
                if (t == null) continue;
                AddSkillSelectionBuff(battle, t, null, config, newCounter);
            }

            // ③ 汇报：旧目标（留在交集的只飘计数器净值）
            for (int i = 0; i < oldCount; i++)
            {
                var t = oldTargets[i];
                if (t == null) continue;
                if (ContainsUnit(newTargets, t))
                    RaiseSkillPropertyGainBuff(battle, t, config, prevCounter, newCounter, constantDelta: 0, key: key);
                else
                    RaiseSkillPropertyGainBuff(battle, t, config, prevCounter, 0, constantDelta: -1, key: key);
            }

            // ③ 汇报：新目标（已在旧集合里的上面报过）
            for (int i = 0; i < newCount; i++)
            {
                var t = newTargets[i];
                if (t == null) continue;
                if (ContainsUnit(oldTargets, t)) continue;
                RaiseSkillPropertyGainBuff(battle, t, config, 0, newCounter, constantDelta: 1, key: key);
            }
        }

        private static bool ContainsUnit(List<FsUnitLogic> units, FsUnitLogic unit)
        {
            if (units == null) return false;
            for (int i = 0; i < units.Count; i++)
                if (ReferenceEquals(units[i], unit)) return true;
            return false;
        }

        /// <summary>
        /// 统一的 GE_AnyUnitGainPropertyBuff 发包口 —— 全工程只有这一处 `GameEvent.Create&lt;GE_AnyUnitGainPropertyBuff&gt;`，
        /// 便于用 grep 核对"单一汇报者"是否被破坏。
        /// </summary>
        public static void RaiseGainPropertyBuffEvent(
            FsBattleLogic battle, FsUnitLogic unit, FsUnitPropertyModify[] deltas,
            string key, int layer, bool isRefresh, bool isRemoval, string buffUniqueId = null)
        {
            var evt = GameEvent.Create<GE_AnyUnitGainPropertyBuff>(battle.GetCurrentCmd());
            evt.Owner = unit;
            evt.BuffKey = key;
            evt.BuffUniqueId = buffUniqueId;
            evt.Modifiers = deltas;
            evt.Layer = layer;
            evt.IsRefresh = isRefresh;
            evt.IsRemoval = isRemoval;
            evt.RaiseToBattle(battle);
            evt.Recycle();
        }

        /// <summary>
        /// [PMO] 团队向 modifier 应用后的飘字（逐存活单位各飘一次）。
        /// 【单一汇报者】只应传入**团队向** modifier：单位向 modifier 由 ApplyP10BattlePMO 创建的
        /// SkillTeamProperty 实例自己汇报，这里再传一遍就是双飘。
        /// 只统计 Add / Pct：Cover 是覆盖语义、CounterAdd / CounterPct 需要计数器上下文，
        /// 三者都无法用 TranslatePropertyModify 表达数值，统一跳过（Counter* 由技能实例汇报）。
        /// </summary>
        private static void RaiseGainPropertyBuffByPmo(
            FsBattleLogic battle,
            List<FsUnitLogic> units,
            FsUnitPropertyModify[] modifiers,
            string key)
        {
            if (battle == null || units == null || units.Count == 0) return;
            if (modifiers == null || modifiers.Length == 0) return;

            // 惰性构造：无有效增量时不产生 GC
            FsUnitPropertyModify[] deltas = null;
            for (int i = 0; i < modifiers.Length; i++)
            {
                var m = modifiers[i];
                if (m.Property == FsUnitPropertyType.None) continue;
                if (m.OpType != NumericOperation.Add && m.OpType != NumericOperation.Pct) continue;
                if (m.Value == 0) continue;

                deltas ??= new FsUnitPropertyModify[modifiers.Length];
                deltas[i] = m;
            }
            if (deltas == null) return;

            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit == null || unit.IsDead || unit.IsRemoved) continue;
                RaiseGainPropertyBuffEvent(battle, unit, deltas, key, layer: 0, isRefresh: false, isRemoval: false);
            }
        }


    }
}
