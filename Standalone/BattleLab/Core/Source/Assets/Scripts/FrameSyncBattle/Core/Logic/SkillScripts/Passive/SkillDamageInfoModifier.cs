
namespace FrameSyncBattle
{
    public class SkillDamageInfoModifier : SkillBase
    {
        private FsSkillParameterData_ModifyDamage mData;
        private FsBattleLogic RefBattle;

        override public void OnInit(FsBattleLogic battle, SkillHandler handler, FsBattleSkillParameterData data)
        {
            base.OnInit(battle, handler, data);
            RefBattle = battle;
            mData = data as FsSkillParameterData_ModifyDamage;
            if (mData == null)
            {
                throw new System.Exception($"SkillDamageInfoModifier data is not FsSkillParameterData_ModifyDamage");
            }
        }

        override public void OnAdd(FsBattleLogic battle)
        {
            base.OnAdd(battle);
            battle.LogicEventHandler.GRegist<GE_AnyUnitCauseDamageBeforeStepI>(OnAnyUnitCauseDamageBefore);
        }

        override public void OnRemove(FsBattleLogic battle)
        {
            base.OnRemove(battle);
            battle.LogicEventHandler.GUnRegist<GE_AnyUnitCauseDamageBeforeStepI>(OnAnyUnitCauseDamageBefore);
            RefBattle = null;
        }


        private void OnAnyUnitCauseDamageBefore(GE_AnyUnitCauseDamageBeforeStepI e)
        {
            var damageInfo = e.DamageInfo;

            if ( damageInfo.Source == this.Owner )
            {
                if ( mData.IsTargetSkill( RefBattle, this.Owner, damageInfo.Skill.Key ) )
                {
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(RefBattle,$"&&&&&&&&&&&&【被动技能进行[伤害修改]】来自技能{mData.Key}&&&&&&&&&&&&&");
#endif
                    P10Ext.ModifyDamageInfo(RefBattle, damageInfo, this, mData.damageModifierConfig);
                }
            }

        }

    }
}