namespace FrameSyncBattle
{
    public class SkillBuffModifier : SkillBase
    {
        private FsSkillParameterData_BuffModify mData;
        private FsBattleLogic RefBattle;

        override public void OnInit(FsBattleLogic battle, SkillHandler handler, FsBattleSkillParameterData data)
        {
            base.OnInit(battle, handler, data);
            RefBattle = battle;
            mData = data as FsSkillParameterData_BuffModify;

            if (mData == null)
            {
                throw new System.Exception($"SkillBuffModifier data is not FsSkillParameterData_BuffModify");
            }
        }

        override public void OnAdd(FsBattleLogic battle)
        {
            base.OnAdd(battle);
            battle.LogicEventHandler.GRegist<GE_AnyUnitCastBuffBeforeStepB1>(OnCastBuffBeforeStepB1);
        }

        private void OnCastBuffBeforeStepB1(GE_AnyUnitCastBuffBeforeStepB1 e)
        {
            if (e.BuffInfo == null) return;
            if (mData.BuffModifierConfig.IsNull()) return;

            // owner 作用域：只修改【本技能持有者本人施放】的 buff（与 SkillSingleBuffModifier 同口径）。
            // 本回调挂在全局事件 GE_AnyUnitCastBuffBeforeStepB1 上、每个持有该卡的单位各有一份实例，
            // 不校验施法者会导致：① 越权改到别人施放的同类 buff；② 多单位持有同一张卡时 N 倍叠加。
            // 范式同 SkillDamageInfoModifier / SkillBuffCaster / KillRecoverMp；Source 为空同样不放行。
            if (e.BuffInfo.Source != this.Owner) return;

            if (mData.IsMatchKeyAny(e.BuffInfo.FinalBuffKey))
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(RefBattle, $"&&&&&&&&&&&&【被动技能进行[Buff修改]】来自技能{mData.Key}&&&&&&&&&&&&&");
#endif
                P10Ext.ModifyBuffInfo(RefBattle, e.BuffInfo, this, mData.BuffModifierConfig);
            }
        }

        override public void OnRemove(FsBattleLogic battle)
        {
            base.OnRemove(battle);
            battle.LogicEventHandler.GUnRegist<GE_AnyUnitCastBuffBeforeStepB1>(OnCastBuffBeforeStepB1);
            RefBattle = null;
            mData = null;
        }
    }
}