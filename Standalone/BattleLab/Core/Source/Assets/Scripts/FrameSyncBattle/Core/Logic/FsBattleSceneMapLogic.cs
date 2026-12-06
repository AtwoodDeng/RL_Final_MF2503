using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// 场景对象
    /// </summary>
    public class FsBattleSceneMapLogic: FsBattleSceneEntityLogic
    {
        public new int RollingState { get; private set; }

        /// <summary>由 AllBegin AR State 驱动的 0～1 归一化时间，不包含材质参数。</summary>
        public float ARProgress { get; private set; }
        public bool HasARProgress { get; private set; }

        public void SetARProgress(float progress)
        {
            ARProgress = Mathf.Clamp01(progress);
            HasARProgress = true;
        }

        public override void Init(FsBattleLogic battle, BattleUnitTeam team, FsEntityType entityType, object initData)
        {
            base.Init(battle, team, entityType, initData);
            ARProgress = 0f;
            HasARProgress = false;
            SetModel(initData as string, 1f);
        }

        protected override void LogicUpdate(FsBattleLogic battle, FsCmd cmd)
        {
            base.LogicUpdate(battle, cmd);
            if (RollingState == 0 && RollingSpeed > 0)
            {
                RollingState = 1;
            }
            if (RollingState == 1)
            {
                //场景滚动（假跑）时，标记了 KeepWorldPositionOnSceneRoll 的实体保持世界位置不变
                //（英雄、跟随英雄的Buff特效/属性特效/状态栏），其他实体（投射物、世界特效等）随场景向左平移
                foreach (var pair in battle.EntityService.EntitiesMap)
                {
                    if (pair.Value.KeepWorldPositionOnSceneRoll) continue;
                    var position = pair.Value.Position;
                    pair.Value.SetPosition(position + Vector3.left * (RollingSpeed * battle.GetFrameDeltaTime(cmd)));
                }
            }
            if (RollingState == 1 && RollingSpeed <= 0)
            {
                RollingState = 0;
            }
        }
        
    }
}
