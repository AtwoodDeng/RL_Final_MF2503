using UnityEngine;

namespace FrameSyncBattle
{
    public class FsBattleItemData
    {
        public Sprite ItemSprite;
        public int ItemId;
        public int ItemCount;

        public float showDuration;
        public float hideDuration;
        public bool isHidden;

    }

    public enum FsBattleItemState
    {
        None,
        Init,
        Show,
        Rolling,
        Stay,
        Dead,
        DeadPlaying,
        Remove,
        Removing,
    }

    /// <summary>
    /// 场景对象
    /// </summary>
    public class FsBattleItemLogic: FsBattleSceneEntityLogic
    {
        public FsBattleItemData ItemData;

        public override void Init(FsBattleLogic battle, BattleUnitTeam team, FsEntityType entityType, object initData)
        {
            base.Init(battle, team, entityType, initData);
            SetModel("ItemScene", 1.0f);
            ItemData = initData as FsBattleItemData;

            SetItemState(FsBattleItemState.Init);
        }


        public float deadTimer = 0;
        protected override void LogicUpdate(FsBattleLogic battle, FsCmd cmd)
        {
            base.LogicUpdate(battle, cmd);

            if (ItemState == FsBattleItemState.Rolling)
            {
                // 滚动中
                if ( RollingSpeed <= 0 )
                {
                    // 滚动完成
                    SetItemState(FsBattleItemState.Stay);
                }
            }
            else if (ItemState == FsBattleItemState.Stay)
            {
                // 停留中
                if ( RollingSpeed > 0 )
                {
                    // 停留时间到了
                    SetItemState(FsBattleItemState.Rolling);


                }
            }else if ( ItemState == FsBattleItemState.DeadPlaying)
            {
                deadTimer -= battle.GetFrameDeltaTime(cmd);
                // 死亡播放中
                if ( deadTimer < 0 )
                {
                    // 死亡播放完成
                    SetItemState(FsBattleItemState.Remove);
                }
            }else if ( ItemState == FsBattleItemState.Remove)
            {
                Remove(battle, cmd);
                SetItemState(FsBattleItemState.Removing);
            }

            if ( ItemState == FsBattleItemState.Rolling)
            {
                // var rollingSpeed = RollingSpeed;
                // var deltaTime = battle.GetFrameDeltaTime(cmd);
                // var distance = rollingSpeed * deltaTime;
                // SetPosition(Position + Vector3.left * distance);
            }
        }

        public void SetItemState(FsBattleItemState state)
        {
            if ( ItemState != state )
            {
                ItemState = state;

                switch (state)
                {
                    case FsBattleItemState.Init:
                        // 初始化
                        AnimationReq = new PlayAnimParam()
                        {
                            Animation = "Show",
                            Speed = 1.0f,
                            NormalizedTime = ItemData.showDuration,
                            Loop = false,
                        };
                        SetItemState(FsBattleItemState.Stay);
                        break;
                    case FsBattleItemState.Show:
                        // 显示
                        break;
                    case FsBattleItemState.Rolling:
                        // 滚动
                        break;
                    case FsBattleItemState.Stay:
                        // 停留
                        break;
                    case FsBattleItemState.Dead:
                        // 隐藏
                        AnimationReq = new PlayAnimParam()
                        {
                            Animation = "Hide",
                            Speed = 1.0f,
                            NormalizedTime = ItemData.hideDuration,
                            Loop = false,
                        };
                        deadTimer = ItemData.hideDuration;
                        SetItemState(FsBattleItemState.DeadPlaying);
                        break;
                    case FsBattleItemState.DeadPlaying:
                        // 死亡播放
                        break;
                    case FsBattleItemState.Remove:
                        // 移除


                        break;
                    default:
                        break;
                }
            }
        }

        public FsBattleItemState ItemState = FsBattleItemState.None;

    
        public override void SubscribeEvent(FsBattleLogic battle)
        {
            base.SubscribeEvent(battle);
            battle.LogicEventHandler.GRegist<GE_BattlePhase_DropItemCollect>(OnBattleDropItemCollect);
            battle.LogicEventHandler.GRegist<GE_BattlePhase_FinishWave>(OnBattleFinishWave);
        }

        public override void UnsubscribeEvent(FsBattleLogic battle)
        {
            base.UnsubscribeEvent(battle);
            battle.LogicEventHandler.GUnRegist<GE_BattlePhase_DropItemCollect>(OnBattleDropItemCollect);
            battle.LogicEventHandler.GUnRegist<GE_BattlePhase_FinishWave>(OnBattleFinishWave);
        }

        private void OnBattleDropItemCollect(GE_BattlePhase_DropItemCollect e)
        {
            // var duration = e.Duration;
            SetItemState(FsBattleItemState.Dead);

        }

        private void OnBattleFinishWave(GE_BattlePhase_FinishWave e)
        {
            SetItemState(FsBattleItemState.Remove);
        }

        
    }
}