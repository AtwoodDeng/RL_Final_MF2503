using System;
using System.Collections.Generic;

namespace FrameSyncBattle
{
    /// <summary>共享计数、逐成员属性贡献；计数器变化时逐受益单位汇报属性飘字净值。继承个人属性被动的计数与触发注册。</summary>
    public sealed class P10PassiveSkill_Aura : P10PassiveSkill_Property
    {
        private readonly List<FsUnitPropertyModify> appliedTotals = new();
        private bool removed;

        public override void OnAdd(FsBattleLogic battle)
        {
            // 不执行父类默认对 Owner 的施加；整批单位安装完成后再激活。
            battle.RegisterAura(this);
        }

        public void RefreshMembers(FsBattleLogic battle)
        {
            if (removed || battle.DeferAuraActivation) return;
            var data = (FsBattleSkillParameterData_DefaultSkill)SkillParamData;
            var targets = P10Ext.SelectTarget(battle, data.PassiveData.TargetSelector, Owner, this);
            targets.RemoveAll(t => t == null || !t.IsTargetable || !t.IsLive()
                || !battle.EntityService.Units.Contains(t));
            ApplyToTargets(battle, targets);
        }

        protected override void RefreshByCounter()
        {
            if (removed || !m_Applied || RefBattle.DeferAuraActivation) return;

            int prevCounter = m_AppliedCounter;
            int newCounter = GetPassiveCounter();
            if (prevCounter == newCounter) return;

            ApplyToTargets(RefBattle, m_AppliedTargets);

            // 计数器变化后按「每个受益单位」各自汇报一次净值飘字。
            // 不能把 TeamHost 当 Owner：表现层会跳过 IsTeamHost（见 FsBattleUIUnity.FlyPropertyBuffByUnitId）。
            if (m_AppliedTargets == null) return;
            for (int i = 0; i < m_AppliedTargets.Count; i++)
            {
                var target = m_AppliedTargets[i];
                if (target == null) continue;
                P10Ext.RaiseSkillPropertyGainBuff(RefBattle, target, m_Config, prevCounter, newCounter, 0, Key);
            }
        }

        private List<FsUnitPropertyModify> CalculateTotals()
        {
            var result = new List<FsUnitPropertyModify>();
            if (m_Config.modifiers == null) return result;
            foreach (var configured in m_Config.modifiers)
            {
                var item = configured;
                if (item.IsTeamProperty || item.OpType == NumericOperation.Cover || item.OpType == NumericOperation.LevelScale)
                    throw new InvalidOperationException($"Unsupported aura modifier: {item}");
                if (item.OpType == NumericOperation.CounterAdd || item.OpType == NumericOperation.CounterPct)
                {
                    item.Value = checked(item.Value * GetPassiveCounter());
                    item.OpType = item.OpType == NumericOperation.CounterAdd ? NumericOperation.Add : NumericOperation.Pct;
                }
                int index = result.FindIndex(x => x.Property == item.Property && x.OpType == item.OpType && x.Lv == item.Lv);
                if (index < 0) result.Add(item);
                else
                {
                    var total = result[index];
                    total.Value = checked(total.Value + item.Value);
                    result[index] = total;
                }
            }
            return result;
        }

        private static int ValueFor(List<FsUnitPropertyModify> totals, FsUnitPropertyModify item)
        {
            int i = totals.FindIndex(x => x.Property == item.Property && x.OpType == item.OpType && x.Lv == item.Lv);
            return i < 0 ? 0 : totals[i].Value;
        }

        public override void ApplyToTargets(FsBattleLogic battle, List<FsUnitLogic> targets)
        {
            if (removed || battle.DeferAuraActivation) return;
            var nextTargets = new List<FsUnitLogic>();
            if (targets != null)
                foreach (var t in targets)
                    if (t != null && t.IsTargetable && t.IsLive() && battle.EntityService.Units.Contains(t) && !nextTargets.Contains(t))
                        nextTargets.Add(t);
            nextTargets.Sort((a, b) => a.Id.CompareTo(b.Id));
            var nextTotals = CalculateTotals();
            var previousTargets = m_AppliedTargets ?? new List<FsUnitLogic>();

            foreach (var t in previousTargets)
                if (!nextTargets.Contains(t))
                    foreach (var total in appliedTotals)
                        t.Property.Modify(total.Property, total.OpType, total.Lv, -total.Value);

            foreach (var t in nextTargets)
            {
                bool existing = previousTargets.Contains(t);
                foreach (var total in nextTotals)
                {
                    int delta = total.Value - (existing ? ValueFor(appliedTotals, total) : 0);
                    if (delta != 0) t.Property.Modify(total.Property, total.OpType, total.Lv, delta);
                }
            }
            appliedTotals.Clear();
            appliedTotals.AddRange(nextTotals);
            m_AppliedTargets = nextTargets;
            m_AppliedCounter = GetPassiveCounter();
            m_Applied = true;
        }

        public void ClearContributions(FsBattleLogic battle)
        {
            if (m_AppliedTargets != null)
                foreach (var t in m_AppliedTargets)
                    foreach (var total in appliedTotals)
                        t.Property.Modify(total.Property, total.OpType, total.Lv, -total.Value);
            appliedTotals.Clear();
            m_AppliedTargets?.Clear();
            m_Applied = false; // 父类 OnRemove 不再重复回退。
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            if (removed) return;
            removed = true;
            battle.UnregisterAura(this);
            ClearContributions(battle);
            base.OnRemove(battle);
        }
    }
}
