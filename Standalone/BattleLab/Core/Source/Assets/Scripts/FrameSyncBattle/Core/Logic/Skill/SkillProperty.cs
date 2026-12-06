
namespace FrameSyncBattle
{
    public class SkillProperty : SkillBase
    {
        private FsSkillParameterData_Property mData;
        private FsBattleLogic RefBattle;
        private FsUnitLogic mUnit;
        private int m_AppliedCounter = 0;   // 当前已应用属性时使用的计数器值（回退缓存）
        private bool m_Applied;             // 是否已施加（防止未配对的 OnRemove 误回退/误飘）

        override public void OnInit(FsBattleLogic battle, SkillHandler handler, FsBattleSkillParameterData data)
        {
            base.OnInit(battle, handler, data);
            RefBattle = battle;
            mUnit = handler.Owner;
            mData = data as FsSkillParameterData_Property;
            if (mData == null)
            {
                throw new System.Exception($"SkillProperty data is not FsSkillParameterData_Property");
            }
        }

        public override void OnAdd(FsBattleLogic battle)
        {
            base.OnAdd(battle);
            m_AppliedCounter = GetPassiveCounter();
            m_Applied = true;
            // 首次施加：常量 Add/Pct 记 +1，Counter* 按当前计数器全量；飘字由 P10Ext 统一汇报一次
            P10Ext.ApplyPropertySkillFirst(RefBattle, mUnit, mData.propertyModifyConfig, m_AppliedCounter, Key);
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            base.OnRemove(battle);
            if (!m_Applied) return;
            // 移除：回退全部加成；事件带 IsRemoval，表现层默认不显示
            P10Ext.RevertPropertySkillFinal(RefBattle, mUnit, mData.propertyModifyConfig, m_AppliedCounter, Key);
            m_Applied = false;
            m_AppliedCounter = 0;
        }

        public override void AddPassiveCounter(int amount)
        {
            // 计数器真正增减（含封顶封底）→ 按新值重施并只汇报净值
            base.AddPassiveCounter(amount);
            RefreshByCounter();
        }

        public override void SubPassiveCounter(int amount)
        {
            base.SubPassiveCounter(amount);
            RefreshByCounter();
        }

        public override int ConsumePassiveCounter(int amount)
        {
            int consumed = base.ConsumePassiveCounter(amount);
            RefreshByCounter();
            return consumed;
        }

        /// <summary>
        /// 计数器变化后重施：回退旧值 + 按新值施加，飘字只汇报净值（可正可负）。
        /// 封顶/封底导致净增量为 0 时不重施、不飘字。
        /// </summary>
        private void RefreshByCounter()
        {
            if (!m_Applied) return;
            int prevCounter = m_AppliedCounter;
            int newCounter = GetPassiveCounter();
            if (prevCounter == newCounter) return;

            m_AppliedCounter = newCounter;
            P10Ext.ReapplyPropertySkill(RefBattle, mUnit, mData.propertyModifyConfig, prevCounter, newCounter, Key);
        }
    }
}
