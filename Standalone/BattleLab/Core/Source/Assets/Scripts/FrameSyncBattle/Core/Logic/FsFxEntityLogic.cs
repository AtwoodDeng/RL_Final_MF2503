using UnityEngine;

namespace FrameSyncBattle
{
    public struct FsFxEntityInitData
    {
        public int AttachUnitId;
        public string CastSourceFxBoneRef;
        public float CastSourceOffsetX;
        public float CastSourceOffsetY;
        
        // 1 for toward Target 
        // 2 for LinkBone At Start 
        // 3 for LinkBone At Update 
        public P10SkillEffectCastType CastType;
        public int TargetUnitId;
        public float DeadDuration;
        public float AutoRemoveTime;
    }

    public class FsFxEntityLogic : FsEntityLogic
    {
        public int AttachUnitId { get; private set; }
        public string CastSourceFxBoneRef { get; private set; }
        public float CastSourceOffsetX { get; private set; }
        public float CastSourceOffsetY { get; private set; }
        public P10SkillEffectCastType CastType { get; private set; }
        public int TargetUnitId { get; private set; }
        public float AutoRemoveTime { get; private set; }
        public FsUnitLogic AttachUnit { get; private set; }
        public FsUnitLogic TargetUnit { get; private set; }

        public override void Init(FsBattleLogic battle, BattleUnitTeam team, FsEntityType entityType, object initData)
        {
            base.Init(battle, team, entityType, initData);

            if (initData is FsFxEntityInitData data)
            {
                AttachUnitId = data.AttachUnitId;
                CastSourceFxBoneRef = data.CastSourceFxBoneRef;
                CastSourceOffsetX = data.CastSourceOffsetX;
                CastSourceOffsetY = data.CastSourceOffsetY;
                CastType = data.CastType;
                TargetUnitId = data.TargetUnitId;
                AutoRemoveTime = data.AutoRemoveTime;
            }
        }

        protected override void LogicStart(FsBattleLogic battle, FsCmd cmd)
        {
            base.LogicStart(battle, cmd);
            
            if (AutoRemoveTime > 0)
            {
                SetLiveTime(AutoRemoveTime);
            }
        }

        protected override void LogicUpdate(FsBattleLogic battle, FsCmd cmd)
        {
            base.LogicUpdate(battle, cmd);
        }

        public void TryResolveAttachUnit(FsBattleLogic battle)
        {
            if (AttachUnit == null && battle.EntityService.EntitiesMap.TryGetValue(AttachUnitId, out var entity))
            {
                AttachUnit = entity as FsUnitLogic;
            }
            
            if (TargetUnit == null && TargetUnitId > 0 && battle.EntityService.EntitiesMap.TryGetValue(TargetUnitId, out var targetEntity))
            {
                TargetUnit = targetEntity as FsUnitLogic;
            }
        }
        
        /// <summary>
        /// 直接删除特效
        /// </summary>
        public void Delete()
        {
            Remove(RefBattle,RefBattle.GetCurrentCmd());
        }


        #if UNITY_EDITOR
        public override string DebugGUIMsg(FsBattleLogic battle)
        {
            var msg = $"FxEntityLogic \n id:{this.Id}";
            return $"{msg}\n DeadRemoveTime:{DeadRemoveTime}";
        }
        #endif
        
    }
}