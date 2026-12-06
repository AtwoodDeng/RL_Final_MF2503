
namespace FrameSyncBattle
{
    public class SkillTeamProperty : SkillBase
    {
        private FsSkillParameterData_TeamProperty mData;
        private FsBattleLogic RefBattle;
        private FsUnitLogic mUnit;
        private int m_AppliedCounter = 0;   // 当前已应用属性时使用的计数器值（回退缓存）
        private bool m_Applied;             // 是否已施加（防止未配对的 OnRemove 误回退/误飘）

        override public void OnInit(FsBattleLogic battle, SkillHandler handler, FsBattleSkillParameterData data)
        {
            base.OnInit(battle, handler, data);
            RefBattle = battle;
            mUnit = handler.Owner;
            mData = data as FsSkillParameterData_TeamProperty;
            if (mData == null)
            {
                throw new System.Exception($"SkillTeamProperty data is not FsSkillParameterData_TeamProperty");
            }
        }

        public override void OnAdd(FsBattleLogic battle)
        {
            base.OnAdd(battle);
            m_AppliedCounter = GetPassiveCounter();
            m_Applied = true;
            // 首次施加：常量 Add/Pct 记 +1、Counter* 按当前计数器全量。
            // 【单一汇报者】本实例既是"技能选择家族团队属性技能"的汇报点，也是
            // ApplyP10BattlePMO（单位向 modifier 经 AddTeamPropertySkill 创建本实例）的汇报点；
            // PMO 侧因此不再重复汇报单位向 modifier。
            P10Ext.ApplyPropertySkillFirst(RefBattle, mUnit, mData.propertyModifyConfig, m_AppliedCounter, Key);
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            base.OnRemove(battle);
            if (!m_Applied) return;
            P10Ext.RevertPropertySkillFinal(RefBattle, mUnit, mData.propertyModifyConfig, m_AppliedCounter, Key);
            m_Applied = false;
            m_AppliedCounter = 0;
        }

        public override void AddPassiveCounter(int amount)
        {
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

        /// <summary>计数器变化后重施，飘字只汇报净值（可正可负）；净增量为 0 时不重施、不飘字。</summary>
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
