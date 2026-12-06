using System;
using UnityEngine;


namespace FrameSyncBattle
{
    public enum FsMoverHandlerResult
    {
        Null,
        Moving,
        Finish,
    }

    public class FsMoverHandler : IFsUnitLogicHandler
    {
        #region Mover 
        //考虑改成一个列表 不同层的Mover应该能独立运行
        protected IFsUnitMover CurrentMover;

        public bool CheckMoverExist(IFsUnitMover mover)
        {
            if ( mover == null || CurrentMover == null ) return false;
            return mover == CurrentMover;
        }

        public bool CleanMover()
        {
            if ( CurrentMover != null )
            {
                CurrentMover.Cancel();
                CurrentMover = null;
                return true;
            }
            return false;
        }

        public bool AddMover(FsBattleLogic battle, FsUnitLogic owner, IFsUnitMover mover)
        {
            if ( CheckMoverExist(mover) ) return false;
            if ( CurrentMover != null &&
                mover.GetMoverPriority(battle, owner) < CurrentMover.GetMoverPriority(battle, owner) )
                return false;
            RemoveMover(battle, owner, CurrentMover);
            CurrentMover = mover;
            return true;
        }

        public bool RemoveMover(FsBattleLogic battleLogic, FsUnitLogic owner, IFsUnitMover mover)
        {

            if ( CurrentMover != null && CurrentMover == mover )
            {
                CurrentMover.Cancel();
                CurrentMover = null;
                return true;
            }
            return false;
        }

        public IFsUnitMover GetMover()
        {
            return CurrentMover;
        }

        public bool IsMoving(FsBattleLogic battle, FsUnitLogic owner)
        {
            return CurrentMover != null && CurrentMover.CheckStatus(battle, owner) == FsUnitMoverStatus.Running;
        }

        public FsMoverHandlerResult ProcessMover(FsBattleLogic battle, FsUnitLogic owner, float deltaTime, FsCmd cmd)
        {
            if ( CurrentMover == null ) return FsMoverHandlerResult.Null;
            var rt = CurrentMover.MoveStepLogic(battle, owner);
            owner.MoveService.MoveStep(rt.Step, rt.Type);
            var post = CurrentMover.CheckStatus(battle, owner);
            if ( post == FsUnitMoverStatus.End )
            {
                CurrentMover = null;
                return FsMoverHandlerResult.Finish;
            }
            return FsMoverHandlerResult.Moving;
        }
        #endregion Mover 

        #region  Override 
        public virtual void OnEntityFrame(FsBattleLogic battle, FsUnitLogic owner, float deltaTime, FsCmd cmd)
        {
            // ProcessMover(battle, owner, deltaTime, cmd);
        }

        public virtual void OnFocusedEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
            // NOTHING
        }

        public virtual void OnRemove(FsBattleLogic battle)
        {
            
            CurrentMover = null;
        }
        #endregion Override



    }

    
    [Obsolete("Use FsMoverHandler instead")]
    public class FsUnitMoverHandler 
    {
        //考虑改成一个列表 不同层的Mover应该能独立运行
        protected IFsUnitMover CurrentMover;

        public bool CheckMoverExist(IFsUnitMover mover)
        {
            if (mover == null || CurrentMover == null) return false;
            return mover == CurrentMover;
        }

        public bool AddMover(FsBattleLogic battle, FsUnitLogic owner, IFsUnitMover mover)
        {
            if (CheckMoverExist(mover)) return false;
            if (CurrentMover != null &&
                mover.GetMoverPriority(battle, owner) < CurrentMover.GetMoverPriority(battle, owner))
                return false;
            RemoveMover(battle, owner, CurrentMover);
            CurrentMover = mover;
            return true;
        }

        public bool RemoveMover(FsBattleLogic battleLogic, FsUnitLogic owner, IFsUnitMover mover)
        {
            if (CurrentMover != null && CurrentMover == mover)
            {
                CurrentMover.Cancel();
                CurrentMover = null;
                return true;
            }
            return false;
        }

        public IFsUnitMover GetMover()
        {
            return CurrentMover;
        }


        public void ProcessMoverHandler(FsBattleLogic battle, FsUnitLogic owner, float deltaTime, FsCmd cmd )
        {
            if (CurrentMover == null) return;
            var rt = CurrentMover.MoveStepLogic(battle, owner);
            owner.MoveService.MoveStep(rt.Step,rt.Type);
            if (CurrentMover.CheckStatus(battle, owner) == FsUnitMoverStatus.End)
                CurrentMover = null;

        }

        public virtual void OnEntityFrame(FsBattleLogic battle, FsUnitLogic owner, float deltaTime, FsCmd cmd)
        {
            // ProcessMoverHandler(battle, owner, deltaTime, cmd);
        }

        public virtual void OnFocusedEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
            // NOTHING
        }




    }
    
    
}