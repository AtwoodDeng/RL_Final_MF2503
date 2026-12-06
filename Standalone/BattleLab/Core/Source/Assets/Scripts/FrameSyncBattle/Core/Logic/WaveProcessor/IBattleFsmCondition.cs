
using UnityEngine;



namespace FrameSyncBattle
{
    /// <summary>
    /// 状态转换条件接口
    ///
    /// 用于定义FSM状态之间转换的条件判断
    /// 满足条件时，状态机会自动切换到对应的目标状态
    ///
    /// 使用方式：
    /// - 实现此接口创建自定义条件
    /// - 通过state.AddCondition(condition, targetState)添加条件映射
    /// - 每帧状态检查条件，条件满足则切换状态
    /// </summary>
    public interface IBattleFsmCondition
    {
        /// <summary>
        /// 检查条件是否满足
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="cmd">当前帧命令</param>
        /// <returns>条件满足返回true</returns>
        public bool Check(FsBattleLogic battle, FsCmd cmd);
    }

    /// <summary>
    /// 条件基类（泛型）
    ///
    /// 提供对所属状态的引用，便于在条件判断中使用状态内部数据
    /// </summary>
    /// <typeparam name="S">条件所属的状态类型</typeparam>
    public class FSBattleCondition<S> : IBattleFsmCondition where S : FsBattleWave_State
    {
        /// <summary>
        /// 所属状态实例的引用
        /// </summary>
        protected S state;

        public FSBattleCondition(S state )
        {
            this.state = state;
        }

        /// <summary>
        /// 默认实现始终返回true
        /// </summary>
        public virtual bool Check(FsBattleLogic battle, FsCmd cmd)
        {
            return true;
        }
    }

    /// <summary>
    /// 始终为真的条件
    ///
    /// 用于立即切换状态的场景（如Spawn完成后立即进入下一状态）
    /// </summary>
    /// <typeparam name="S">所属状态类型</typeparam>
    public class FsBattleAlwaysTrueCondition<S> : FSBattleCondition<S> where S : FsBattleWave_State
    {
        public FsBattleAlwaysTrueCondition(S state) : base(state)
        {
        }

        public override bool Check(FsBattleLogic battle, FsCmd cmd)
        {
            return true;
        }
    }

    /// <summary>
    /// 定时器条件
    ///
    /// 当状态内计时器（state.innerTimer）达到指定时长时满足条件
    /// 用于需要等待一定时间后再切换状态的场景
    ///
    /// 使用示例：
    /// new FsBattleTimerCondition&lt;MyState&gt;(this, 2.0f)  // 等待2秒后切换
    /// </summary>
    /// <typeparam name="S">所属状态类型</typeparam>
    public class FsBattleTimerCondition<S> : FSBattleCondition<S> where S : FsBattleWave_State
    {
        /// <summary>
        /// 触发条件需要等待的时长（秒）
        /// </summary>
        public float duration;

        public FsBattleTimerCondition(S state , float duration) : base(state)
        {
            this.duration = duration;
        }

        /// <summary>
        /// 检查状态内计时器是否已达到duration
        /// </summary>
        public override bool Check(FsBattleLogic battle, FsCmd cmd)
        {
            return state.GetStateInnerTimer() >= duration;
        }
    }


    // public class FsBattleWaitAllUnitCondition<S> : FSBattleCondition<S> where S : FsBattleWave_State
    // {
    //     public FsBattleWaitAllUnitCondition(S state) : base(state)
    //     {
    //     }
    //     public override bool Check(FsBattleLogic battle, FsCmd cmd)
    //     {
    //         return state.Owner.Processor.WaitUntilAllUnitsHold(battle);
    //     }
    // }

}
