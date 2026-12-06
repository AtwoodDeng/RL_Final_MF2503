using System;
using Battle;
using UnityEngine;

namespace FrameSyncBattle
{
    public class FsEntityLogicViewSnapshot{
        //有2个快照就能让渲染层进行插值显示了
        public Vector3 Position;
        public Vector3 Euler;
    }
    
    //entity的自身表现控制需求有 播放动画
    //如果要对特效/音效进行控制 那特效对象应该也作为一个逻辑entity

    public interface IFsEntityLogic
    {
        void Start();
        void Update();
        void Remove();
    }

    /// <summary>
    /// 基础的逻辑对象
    /// 拥有模型和动画播放
    /// </summary>
    public class FsEntityLogic
    {
        public object InitData { get; private set; }
        public bool HasStarted { get; private set; }
        public int Id { get; private set; }
        /**EntityType 记录Entity的类别 用于区分*/
        public FsEntityType EntityType { get; private set; }
        /// <summary>
        /// 场景滚动（假跑）时是否保持世界位置不变。
        /// true = 和英雄一样不被滚动平移（跟随单位的特效/状态栏等）；
        /// false = 随场景向左平移（投射物、世界特效等）。
        /// </summary>
        public virtual bool KeepWorldPositionOnSceneRoll => false;
        public Vector3 Position { get; private set; }
        public Vector3 InitPosition { get; private set; }
        //euler存在万向锁问题 考虑换成四元数?
        public Vector3 Euler { get; private set; }
        // public int Team { get; protected set; }
        public BattleUnitTeam TeamID { get; protected set; }
        public string ViewModel { get; set; }
        public float ViewModelScale { get; set; }
        public float RemainLiveTime { get; private set; }
        public FsBattleLogic RefBattle { get; private set; }
        
        #region 死亡和移除 对所有Entity都应该存在

        public bool IsInvincible { get; protected set; }
        
        public bool IsDead { get; protected set; }

        public bool IsRemoved { get; protected set; }
        
        public float DeadTimer { get; protected set; }

        public float AnimationSpeedMultiplyer { get; private set; } = 1.0f;
        
        /// <summary>
        /// 死亡后移除时间
        /// 一般无表现的对象 死亡就立刻移除
        /// </summary>
        public float DeadRemoveTime { get; protected set; }

        /// <summary>
        /// 是否抑制死亡移除：波次胜利复活挂起（PendingRelive）的玩家尸体照常播死亡演出，
        /// 但不进入 DeadTimer→Remove 流程，等待 WinWait 结束后的统一复活。
        /// </summary>
        protected virtual bool SuppressDeathRemove => false;

        #endregion
        public FsEntityLogic SetModel(string model, float scale)
        {
            ViewModel = model;
            ViewModelScale = scale;
            return this;
        }

        public FsEntityLogic SetModel(string model, float scale, float deadTime)
        {
            ViewModel = model;
            ViewModelScale = scale;
            DeadRemoveTime = deadTime;
            return this;
        }
        
        public PlayAnimParam AnimationReq { get; protected set; }
        public PlayAnimParam AnimationEffectReq { get; protected set; }
        private FsEntityInitData Data => InitData as FsEntityInitData;
        public FsEntityLogic()
        {
        }

        /// <summary>
        /// 创建时初始化
        /// initData好像有点多余啊 每个具体子类型自己去额外设置会比较好?
        /// </summary>
        /// <param name="battle"></param>
        /// <param name="team"></param>
        /// <param name="entityType"></param>
        /// <param name="initData"></param>
        public virtual void Init(FsBattleLogic battle,BattleUnitTeam team, FsEntityType entityType, object initData)
        {
            RefBattle = battle;
            this.DeadRemoveTime = OneFrameLiveTime;
            this.Id = battle.EntityIdGenerator;
            this.TeamID = team;
            this.InitData = initData;
            this.EntityType = entityType;

            // basic data init
            AnimationSpeedMultiplyer = 1.0f;
        }

        public virtual void OnCreate(FsBattleLogic battle)
        {
            
        }

        public virtual void OnRemove(FsBattleLogic battle)
        {
            
        }

        private const float OneFrameLiveTime = 0.01f;
        /// <summary>
        /// 设置剩余存活时间
        /// </summary>
        /// <param name="time">不填则下一帧就会移除</param>
        public FsEntityLogic SetLiveTime(float time = OneFrameLiveTime)
        {
            RemainLiveTime = time;
            return this;
        }

        /// <summary>
        /// 存活时间到
        /// </summary>
        /// <param name="battle"></param>
        protected virtual void OnLiveTimeEnd(FsBattleLogic battle, FsCmd cmd )
        {
            SetDead(battle,cmd);
        }

        /// <summary>
        /// 设置死亡 , 将来需要广播逻辑帧，所以需要传cmd
        /// </summary>
        public virtual void SetDead(FsBattleLogic battle, FsCmd cmd)
        {
            if (IsDead) return;
            IsDead = true;

            // var evt = GameEvent.Create<GE_AnyUnitDead>(cmd);
            // evt.Unit = this as FsUnitLogic;
            // evt.RaiseToBattle(battle);
            // evt.Recycle();

            // 基础的entity 会死亡时播放死亡动画
            PlayAnimation(AnimationConstant.Death);
        }
        
        /// <summary>
        /// 移除实体 , 将来需要广播逻辑帧，所以需要传cmd
        /// </summary>
        /// <param name="battle"></param>
        /// <param name="cmd"></param>
        public void Remove(FsBattleLogic battle, FsCmd cmd)
        {
            IsRemoved = true;
            RefBattle.RemoveEntity(this);
            RefBattle = null;
        }
        
        /// <summary>
        /// 逻辑帧驱动
        /// 注意对象创建出来后也会立刻被执行到
        /// </summary>
        /// <param name="battle"></param>
        /// <param name="cmd"></param>
        public void LogicFrame(FsBattleLogic battle, FsCmd cmd)
        {
            if (HasStarted)
            {
                LogicUpdateBefore();
                LogicUpdate(battle,cmd);
                if (RemainLiveTime > 0)
                {
                    RemainLiveTime-=battle.GetFrameDeltaTime(cmd);
                    if (RemainLiveTime <= 0)
                    {
                        RemainLiveTime = 0;
                        OnLiveTimeEnd(battle,cmd);
                    }
                }
                
                if (IsDead)
                {
                    DeadTimer += battle.GetFrameDeltaTime(cmd);
                    if (DeadTimer >= DeadRemoveTime && DeadRemoveTime > 0 && !SuppressDeathRemove)
                    {
                        Remove(battle,cmd);
                        return;
                    }
                }
            }
            else
            {
                HasStarted = true;
                LogicStart(battle,cmd);
            }
        }

        protected virtual void LogicStart(FsBattleLogic battle, FsCmd cmd)
        {
            
        }

        
        protected virtual void LogicUpdate(FsBattleLogic battle, FsCmd cmd)
        {

        }

        private void LogicUpdateBefore()
        {
            //因为Animation 在目前是在View层延迟处理的 更像是请求 这里相当于进行重置
            AnimationReq = PlayAnimParam.Null;
            AnimationEffectReq = PlayAnimParam.Null;
        }

        /// <summary>
        /// View 层读取 AnimationReq 后调用，标记请求已被消费。
        /// 防止 GameBlock 期间 LogicUpdateBefore 被跳过导致重复播放动画。
        /// </summary>
        public void MarkAnimationReqConsumed()
        {
            AnimationReq = PlayAnimParam.Null;
            AnimationEffectReq = PlayAnimParam.Null;
        }


        // Can only be changed in FsUnitAIStateBase

        public void SetAnimationSpeedMultiplyer(float speed)
        {
            AnimationSpeedMultiplyer = Mathf.Clamp(speed, 0.1f, 10f);
        }

        public FsEntityLogic PlayAnimation(string animation, float spd = 1.0f, bool loop = false)
        {
            AnimationReq = new PlayAnimParam(animation, loop, 0, spd , false );
            return this;
        }

        public FsEntityLogic PlayAnimationEffect( string effect )
        {
            AnimationEffectReq = new PlayAnimParam(effect, false, 0, 1.0f, false , true );
            return this;
        }

        public FsEntityLogic PlayLoopAnimation(string animation)
        {
            return PlayLoopAnimation(animation, 1.0f);
        }

        public FsEntityLogic PlayLoopAnimation(string animation, float spd)
        {
            AnimationReq = new PlayAnimParam(animation, true, 0, spd, true);
            return this;
        }

        public FsEntityLogic PlayAnimation(PlayAnimParam animParam )
        {
            AnimationReq = animParam;
            return this;
        }

        public FsEntityLogic SetToAnglePoint(FsAnglePoint anglePoint)
        {
            if (anglePoint == null) return this;
            SetPosition(anglePoint.Position).SetEuler(anglePoint.Euler);
            return this;
        }

        public FsEntityLogic SetPosition(Vector3 position)
        {
            Position = position;
            return this;
        }

        public FsEntityLogic SetEuler(Vector3 euler)
        {
            Euler = euler;
            return this;
        }

        public virtual string DebugMsg()
        {
            return $"{this.GetType()}\n id:{this.Id} \n pos:{this.Position},euler:{this.Euler}";
        }

        #if UNITY_EDITOR
        public virtual string DebugGUIMsg(FsBattleLogic battle)
        {
            return $"EntityLogic \n id:{this.Id}";
            
        } 

        #region  Debug
        public virtual bool ShowInDebug()
        {
            return (GetType() == typeof(FsUnitLogic) && FsBattleUnity.Instance.debugLogicUnit) ||
                (GetType() == typeof(FsMissileLogic) && FsBattleUnity.Instance.debugMissile) ||
                (GetType() == typeof(FsFxEntityLogic) && FsBattleUnity.Instance.debugFx);
        }
        public virtual float DebugGUI(FsBattleLogic battle, float offset = 0 )
        {
            if (ShowInDebug())
            {
                var id = this.Id;
                var pos = this.Position;

                var cam = FsBattleUnity.Instance.GameCamera;
                if ( cam == null )
                    cam = Camera.main;

                if ( cam == null )
                {
                    Debug.LogError($"FsEntityLogic.DebugGUI cam is null id:{id}");
                    return 0;
                }
                if ( GetType() == typeof(FsUnitLogic))
                {
                    pos = ((FsUnitLogic)this).GetBeHitPosition();
                }
                var screenPos = cam.WorldToScreenPoint(pos);
                var style = new GUIStyle();
                style.alignment = TextAnchor.UpperLeft;
                style.fontSize = FsBattleUnity.Instance.debugGUIFontSize;
                style.fontStyle = FontStyle.Bold;
                style.normal.textColor = Color.white; // 设置文字颜色为白色

                // 计算文本宽度，使Rect以screenPos.x为中心
                var textContent = new GUIContent(DebugGUIMsg(battle));
                var textSize = style.CalcSize(textContent);
                var rectWidth = Mathf.Max(200, textSize.x + 20); // 最小宽度200，加上一些边距
                var rectHeight = textSize.y + 10; // 文本高度加上一些边距
                var rectX = screenPos.x - rectWidth / 2; // 使矩形中心对齐到screenPos.x
                var rectY = offset;

                // 绘制黑色背景
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(rectX, rectY, rectWidth, rectHeight), Texture2D.whiteTexture);

                // 绘制白色文字
                GUI.color = Color.white;
                GUI.Label(new Rect(rectX, rectY, rectWidth, rectHeight), DebugGUIMsg(battle), style);

                return rectHeight;
            }

            return 0;
        }

        #endregion
        #endif

    }


}