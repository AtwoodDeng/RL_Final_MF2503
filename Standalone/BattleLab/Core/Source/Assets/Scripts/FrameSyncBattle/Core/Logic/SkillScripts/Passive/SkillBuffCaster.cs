
namespace FrameSyncBattle
{
    public class SkillBuffCaster : SkillBase
    {
        private FsSkillParameterData_CastBuff mData;
        private FsBattleLogic RefBattle;

        override public void OnInit(FsBattleLogic battle, SkillHandler handler, FsBattleSkillParameterData data)
        {
            base.OnInit(battle, handler, data);
            RefBattle = battle;
            mData = data as FsSkillParameterData_CastBuff;

            if (mData == null)
            {
                throw new System.Exception($"SkillBuffCaster data is not FsSkillParameterData_CastBuff");
            }
        }

        override public void OnAdd(FsBattleLogic battle)
        {
            base.OnAdd(battle);
            battle.LogicEventHandler.GRegist<GE_AnyUnitDealDamageBefore>(OnAnyUnitReceiveDamageBefore);
            battle.LogicEventHandler.GRegist<GE_AnyUnitReceiveHealBefore>(OnAnyUnitReceiveHealBefore);
        }

        override public void OnRemove(FsBattleLogic battle)
        {
            base.OnRemove(battle);
            battle.LogicEventHandler.GUnRegist<GE_AnyUnitDealDamageBefore>(OnAnyUnitReceiveDamageBefore);
            battle.LogicEventHandler.GUnRegist<GE_AnyUnitReceiveHealBefore>(OnAnyUnitReceiveHealBefore);
            RefBattle = null;
        }

        private void OnAnyUnitReceiveHealBefore(GE_AnyUnitReceiveHealBefore e)
        {
            var healInfo = e.DamageInfo;


            if ( healInfo.Source != null &&  healInfo.Source == this.Owner )
            {
                if ( mData.IsTargetSkill( RefBattle, this.Owner, healInfo.Skill.Key ) )
                {
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(RefBattle,$"&&&&&&&&&&&&【被动技能进行[Buff施放]】来自技能{mData.Key}&&&&&&&&&&&&&");
#endif
                    P10Ext.CastBuffByDmg(RefBattle, RefBattle.GetCurrentCmd(), healInfo, mData.BuffCasterConfig , this  );
                }
            }

        }


        private void OnAnyUnitReceiveDamageBefore(GE_AnyUnitDealDamageBefore e)
        {
            var damageInfo = e.DamageInfo;

            if ( damageInfo.Source != null &&  damageInfo.Source == this.Owner )
            {
                if ( mData.IsTargetSkill( RefBattle, this.Owner, damageInfo.Skill.Key ) )
                {
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(RefBattle,$"&&&&&&&&&&&&【被动技能进行[Buff施放]】来自技能{mData.Key}&&&&&&&&&&&&&");
#endif
                    P10Ext.CastBuffByDmg(RefBattle, RefBattle.GetCurrentCmd(), damageInfo, mData.BuffCasterConfig , this  );
                }
            }
        }

    }
}