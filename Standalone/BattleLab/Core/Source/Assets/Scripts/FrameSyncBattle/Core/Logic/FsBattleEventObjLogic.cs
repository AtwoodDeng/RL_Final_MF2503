using UnityEngine;

namespace FrameSyncBattle
{
    public class FsBattleEventObjData
    {
        public string viewModel;
        // public float scale = 1.0f;
        public float showDuration;
        public float hideDuration;
        public FsAnglePoint ap;
        public bool useRollingOffset = true;
        public float RollingSpeed = 0;
        public float RollingTime = 0;
    }

    public enum FsBattleEventObjState
    {
        None,
        Init,
        ShowPlaying,
        Rolling,
        Stay,
        Dead,
        DeadPlaying,
        Remove,
        Removing,
    }

    /// <summary>
    /// 除了drop item 之外的其他场景物品（无具体的交互）的Logic
    /// </summary>
    public class FsBattleEventObjLogic: FsBattleSceneEntityLogic
    {
        public FsBattleEventObjData eventObjData;

        public Vector3 RollingPositionOffset;
        public override void Init(FsBattleLogic battle, BattleUnitTeam team, FsEntityType entityType, object initData)
        {
            base.Init(battle, team, entityType, initData);
            eventObjData = initData as FsBattleEventObjData;
            SetModel(eventObjData.viewModel, 1.0f);

            if ( eventObjData.useRollingOffset )
            {
                // 滚动偏移
                var rollingOffset = eventObjData.RollingSpeed * eventObjData.RollingTime;
                RollingPositionOffset = Vector3.right * rollingOffset;
                var InitPosition = eventObjData.ap.Position + RollingPositionOffset;
                SetPosition(InitPosition);
            }

            SetState(FsBattleEventObjState.Init);
        }


        public float innerTimer = 0;
        protected override void LogicUpdate(FsBattleLogic battle, FsCmd cmd)
        {
            base.LogicUpdate(battle, cmd);
            if ( State == FsBattleEventObjState.ShowPlaying)
            {
                innerTimer -= battle.GetFrameDeltaTime(cmd);
                // 出生动画播放中
                if ( innerTimer < 0 )
                {
                    // 死亡播放完成
                    SetState(FsBattleEventObjState.Stay);
                }
            } else if (State == FsBattleEventObjState.Rolling)
            {
                // 滚动中
                if ( RollingSpeed <= 0 )
                {
                    // 滚动完成
                    SetState(FsBattleEventObjState.Stay);
                }
            }
            else if (State == FsBattleEventObjState.Stay)
            {
                // 停留中
                if ( RollingSpeed > 0 )
                {
                    // 停留时间到了
                    SetState(FsBattleEventObjState.Rolling);


                }
            }else if ( State == FsBattleEventObjState.DeadPlaying)
            {
                innerTimer -= battle.GetFrameDeltaTime(cmd);
                // 死亡播放中
                if ( innerTimer < 0 )
                {
                    // 死亡播放完成
                    SetState(FsBattleEventObjState.Remove);
                }
            }else if ( State == FsBattleEventObjState.Remove)
            {
                Remove(battle, cmd);
                SetState(FsBattleEventObjState.Removing);
            }

            if ( State == FsBattleEventObjState.Rolling)
            {
                // var rollingSpeed = RollingSpeed;
                // var deltaTime = battle.GetFrameDeltaTime(cmd);
                // var distance = rollingSpeed * deltaTime;
                // SetPosition(Position + Vector3.left * distance);
            }
        }

        public void SetState(FsBattleEventObjState state)
        {
            if ( State != state )
            {
                State = state;

                switch (state)
                {
                    case FsBattleEventObjState.Init:
                        // 初始化
                        AnimationReq = new PlayAnimParam()
                        {
                            Animation = "Show",
                            Speed = 1.0f,
                            NormalizedTime = eventObjData.showDuration,
                            Loop = false,
                        };
                        innerTimer = eventObjData.showDuration;
                        SetState(FsBattleEventObjState.ShowPlaying);
                        break;
                    case FsBattleEventObjState.ShowPlaying:
                        // 显示
                        break;
                    case FsBattleEventObjState.Rolling:
                        // 滚动
                        break;
                    case FsBattleEventObjState.Stay:
                        // 停留
                        break;
                    case FsBattleEventObjState.Dead:
                        // 隐藏
                        AnimationReq = new PlayAnimParam()
                        {
                            Animation = "Hide",
                            Speed = 1.0f,
                            NormalizedTime = eventObjData.hideDuration,
                            Loop = false,
                        };
                        innerTimer = eventObjData.hideDuration;
                        SetState(FsBattleEventObjState.DeadPlaying);
                        break;
                    case FsBattleEventObjState.DeadPlaying:
                        // 死亡播放
                        break;
                    case FsBattleEventObjState.Remove:
                        // 移除
                        break;
                    default:
                        break;
                }
            }
        }

        
        public FsBattleEventObjState State = FsBattleEventObjState.None;

    
         public override void SubscribeEvent(FsBattleLogic battle)
        {
            base.SubscribeEvent(battle);
            battle.LogicEventHandler.GRegist<GE_BattlePhase_FinishWave>(OnBattleFinishWave);
            battle.LogicEventHandler.GRegist<GE_BattlePhase_EventResolve>(OnBattleEventResolve);
        }

         public override void UnsubscribeEvent(FsBattleLogic battle)
        {
            base.UnsubscribeEvent(battle);
            battle.LogicEventHandler.GUnRegist<GE_BattlePhase_FinishWave>(OnBattleFinishWave);
            battle.LogicEventHandler.GUnRegist<GE_BattlePhase_EventResolve>(OnBattleEventResolve);
        }

        private void OnBattleEventResolve(GE_BattlePhase_EventResolve e)
        {
            SetState(FsBattleEventObjState.Dead);
        }

        private void OnBattleFinishWave(GE_BattlePhase_FinishWave e)
        {
            SetState(FsBattleEventObjState.Remove);
        }

        
    }
}