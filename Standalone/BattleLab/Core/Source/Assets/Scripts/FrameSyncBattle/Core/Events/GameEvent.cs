using System;

namespace FrameSyncBattle
{
    public static class GameEventExtend
    {
        // public static V RaiseToBattle<V>(this V evt, FsBattleGame battle) where V : FsBattleGameEvent,new()
        // {
        //     evt.Battle = battle;
        //     battle.ViewEventViewHandler.Fire<V>(evt);
        //     return evt;
        // }
        
        public static V RaiseToBattle<V>(this V evt, FsBattleLogic battle) where V : FsBattleEvent,new()
        {
            evt.Battle = battle;

            // 初始化阶段（尚未跑过任何逻辑帧 → m_cmd 为 null，见 FsBattleLogic.cs:2356/2363、
            // FsBattleLogUnity.cs:69 的口径）**不派发**事件：此时表现层/UI 未就绪，且这些事件天然没有帧语义
            // （典型：开局预置 SS 触发的技能 OnAdd 属性汇报 GE_AnyUnitGainPropertyBuff）。
            // 游戏内正常战斗事件都在 RegisterEvent()（StartBattle）之后、每帧有 cmd 时发生，不受影响。
            if (battle == null || battle.Cmd == null)
            {
                return evt;
            }

            battle.LogicEventHandler.Fire<V>(evt);
            return evt;
        }
        
        public static void Recycle(this GameEvent ge)
        {
            GameEvent.Recycle(ge);
        }
        // public static void RaiseToBattleAndRecycle<V>(this V evt, FsBattleLogic battle) where V : FsBattleEvent,new()
        // {
        //     RaiseToBattle(evt, battle);
        //     Recycle(evt);
        // }
    }
    public abstract class GameEvent
    {
        protected GameEvent(){}
        /**重置事件参数 按规范必须全部重置*/
        public abstract void Reset();
        private FsCmd cmd;
        public FsCmd Cmd
        {
            get => cmd;
        }

        #region Pool
        /*让GameEvent自己管理池子 和 事件发起*/
        protected static MultiExtendObjectPool<GameEvent> Pool { get; private set; } = new MultiExtendObjectPool<GameEvent>(ResetMethod);
        private static void ResetMethod(GameEvent obj)
        {
            obj.cmd = null;
            obj.Reset();
        }

        [Obsolete("Use Create<V>(FsCmd) instead, please pass FsCmd as parameter")]
        public static V New<V>() where V : GameEvent,new()
        {
            return Pool.Allocate<V>();
        }

        public static V Create<V>( FsCmd cmd ) where V : GameEvent,new()
        {
            var evt = Pool.Allocate<V>();
            // 战斗开始前 m_cmd 可能为 null（单位 OnAdd / InitStartData 等初始化阶段）：
            // 这里必须退化为默认 cmd —— 拷贝构造 FsCmd(FsCmd other) 会**无条件解引用** other（FsCmd.cs:36-44），
            // 直接 `new FsCmd(null)` 会抛 NRE（历史崩溃点）。
            // 事件最终是否派发由 GameEventExtend.RaiseToBattle 决定（初始化阶段不派发）。
            evt.cmd = cmd != null ? new FsCmd(cmd) : new FsCmd();
            return evt;
        }

        public static void Recycle(GameEvent ge)
        {
            Pool.Recycle(ge);
        }
        #endregion
        /* 错误代码..
        public void RaiseTo(GameEventHandler handler)
        {
            //Raise 发起会有问题 应该要完整带 泛型 this传递过去的话，handler里只能认得GameEvent..
            handler.Fire(this);
            Pool.Recycle(this);
        }
        public void RaiseToGlobal()
        {
            RaiseTo(GlobalEvents.GameEventHandler);
        }
        */
    }
}