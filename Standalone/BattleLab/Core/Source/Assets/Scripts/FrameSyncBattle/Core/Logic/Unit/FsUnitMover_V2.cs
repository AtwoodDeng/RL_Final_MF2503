using UnityEngine;
using UnityEngine.EventSystems;


namespace FrameSyncBattle
{
    public class FsUnitMoveHandler_V2 : FsMoverHandler
    {
        public override void OnEntityFrame(FsBattleLogic battle, FsUnitLogic owner, float deltaTime, FsCmd cmd)
        {
        }

        public override void OnFocusedEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
            ProcessMover(battle,entity,deltaTime,cmd);
        }
    }
}