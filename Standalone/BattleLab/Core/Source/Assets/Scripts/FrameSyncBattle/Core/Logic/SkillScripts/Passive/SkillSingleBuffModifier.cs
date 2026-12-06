namespace FrameSyncBattle
{
    public class SkillSingleBuffModifier : SkillBase
    {
        private FsSkillParameterData_SingleBuffModify mData;
        private FsBattleLogic RefBattle;

        override public void OnInit(FsBattleLogic battle, SkillHandler handler, FsBattleSkillParameterData data)
        {
            base.OnInit(battle, handler, data);
            RefBattle = battle;
            mData = data as FsSkillParameterData_SingleBuffModify;

            if (mData == null)
            {
                throw new System.Exception($"SkillSingleBuffModifier data is not FsSkillParameterData_SingleBuffModify");
            }
        }

        override public void OnAdd(FsBattleLogic battle)
        {
            base.OnAdd(battle);
            battle.LogicEventHandler.GRegist<GE_AnyUnitCastSingleBuffBeforeAdd>(OnSingleBuffBeforeAdd);
        }

        private void OnSingleBuffBeforeAdd(GE_AnyUnitCastSingleBuffBeforeAdd e)
        {
            if (e.SingleBuffInfo == null) return;
            if (mData.SingleBuffModifierConfig.IsNull()) return;

            // owner 作用域：只修改【本技能持有者本人施放】的单个 buff。
            // 本回调挂在全局事件 GE_AnyUnitCastSingleBuffBeforeAdd 上、且每个持有该卡的单位各有一份实例，
            // 不做施法者校验的话：① A 的卡会越权改到 B 施放的同类 buff；② 多单位持有同一张卡时会各改一次（N 倍叠加）。
            // 范式同 SkillDamageInfoModifier / SkillBuffCaster / KillRecoverMp；Source 为空（无主施放）同样不放行。
            // 注意：走 [TRI] 的 SBM 不在此列 —— 它的作用域由 [TRI] 第 2 段「单位筛选」决定，
            //       只有 SelfAsSource(21) 才等价于本校验；配成 All / Friend* / Enermy* 时是按配表跨单位生效。
            if (e.SingleBuffInfo.Source != this.Owner) return;

#if UNITY_EDITOR
                FsBattleLogUnity.Log(RefBattle, $"&&&&&&&&&&&&【被动技能进行[SingleBuff修改]】来自技能{mData.Key}&&&&&&&&&&&&&");
#endif
            // 词条序号一并传入：SBM 只允许 unique 修改（同一修改源对同一单 Buff 实例只生效一次）
            for (int i = 0; i < mData.SingleBuffModifierConfig.singleBuffModifiers.Length; i++)
            {
                P10Ext.ApplySingleBuffModifier(RefBattle, e.SingleBuffInfo.GetParentInfo(), e.SingleBuffInfo, mData.SingleBuffModifierConfig.singleBuffModifiers[i], this, i);
            }

        }

        override public void OnRemove(FsBattleLogic battle)
        {
            base.OnRemove(battle);
            battle.LogicEventHandler.GUnRegist<GE_AnyUnitCastSingleBuffBeforeAdd>(OnSingleBuffBeforeAdd);
            RefBattle = null;
            mData = null;
        }
    }
}