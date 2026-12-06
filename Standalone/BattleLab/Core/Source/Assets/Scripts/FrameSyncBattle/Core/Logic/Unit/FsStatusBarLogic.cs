using UnityEngine;
using Game.Hotfix;

namespace FrameSyncBattle
{
    public class FsStatusBarLogic : FsEntityLogic
    {
        public FsUnitLogic Owner { get; private set; }
        /// <summary>状态栏跟随英雄，场景滚动时保持世界位置</summary>
        public override bool KeepWorldPositionOnSceneRoll => true;
        
        public override void Init(FsBattleLogic battle, BattleUnitTeam team, FsEntityType entityType, object initData)
        {
            base.Init(battle, team, entityType, initData);

            Owner = initData as FsUnitLogic;
            
            if (Owner != null)
            {
                battle.LogicEventHandler.GRegist<GE_BattlePhaseUnitDead>(OnOwnerDead);
            }
        }

        private void OnOwnerDead(GE_BattlePhaseUnitDead evt)
        {
            if (evt.Unit == Owner && !IsDead)
            {
                SetDead(RefBattle, evt.Cmd);
            }
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            if (battle != null && battle.LogicEventHandler != null)
            {
                battle.LogicEventHandler.GUnRegist<GE_BattlePhaseUnitDead>(OnOwnerDead);
            }
            Owner = null;
            base.OnRemove(battle);
        }

        public float GetHpPercent() => Owner?.HpPercent ?? 0;
        public float GetMpPercent() => Owner?.MpPercent ?? 0;
        public float GetArmorPercent() => Owner?.ArmorPercent ?? 0;
        public float GetActionPercent() => Owner?.ActionPercent ?? 0;
    }
}