using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// 场景对象
    /// </summary>
    public class FsBattleSceneEntityLogic: FsEntityLogic
    {
        public float RollingSpeed;
        public int RollingState { get; private set; }
        /// <summary>场景对象本身不随滚动平移</summary>
        public override bool KeepWorldPositionOnSceneRoll => true;

        public override void Init(FsBattleLogic battle, BattleUnitTeam team, FsEntityType entityType, object initData)
        {
            base.Init(battle, team, entityType, initData);
            SubscribeEvent(battle);
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            UnsubscribeEvent(battle);
            base.OnRemove(battle);
        }

        #region  Event 

        virtual public void SubscribeEvent( FsBattleLogic battle )
        {
            battle.LogicEventHandler.GRegist<GE_BattlePhase_MoveTransit>(OnBattlePhaseMoveTransit);
        }

        virtual public void UnsubscribeEvent( FsBattleLogic battle )
        {
            battle.LogicEventHandler.GUnRegist<GE_BattlePhase_MoveTransit>(OnBattlePhaseMoveTransit);
        }

        private void OnBattlePhaseMoveTransit(GE_BattlePhase_MoveTransit evt)
        {
            if (evt.phase == FsBattleTransitionPhase.TransitionEnterStart)
            {
                RollingSpeed = evt.transitSpeed;
            }else if ( evt.phase == FsBattleTransitionPhase.TransitionEnterEnd)
            {
                RollingSpeed = 0;
            }
        }


        #endregion 
        
    }
}