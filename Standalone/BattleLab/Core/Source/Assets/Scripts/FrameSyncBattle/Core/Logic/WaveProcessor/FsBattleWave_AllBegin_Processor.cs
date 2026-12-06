using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework;
using GameFramework.Fsm;
using UnityEngine;


namespace FrameSyncBattle
{
    /// <summary>
    /// 全局开始事件Processor
    ///
    /// 管理战斗开始时全局事件的完整生命周期
    ///
    /// 状态转换流程：
    /// WaitAllPlayer_State → AllBegin_ShowBeginUI_State → AllBegin_ARAnimation_State
    ///     → AllBegin_BattleStartUI_State → FinishWave_NextWave_State
    ///
    /// 说明：
    /// - WaitAllPlayer: 等待所有玩家单位就绪
    /// - AllBegin_ShowBeginUI: 发送GE_BattlePhase_AllBegin事件（theater start、进度条、英雄聊天）
    /// - AllBegin_ARAnimation: 按逻辑帧执行 AR 显现、原图混合两段动画
    /// - AllBegin_BattleStartUI: 发送GE_BattlePhase_BattleStart事件（显示DlgBattleStart动画）
    /// - FinishWave_NextWave: 结束当前波次，进入下一波次
    ///
    /// 特点：
    /// - 返回FsWavePhase.System阶段
    /// - 发送GE_BattlePhase_AllBegin事件通知UI显示theater开始界面
    /// - 发送GE_BattlePhase_BattleStart事件通知UI显示战斗开始动画
    /// - 发送GEN_BattleNetEvent_RequestReward事件请求服务器奖励数据
    /// </summary>
    public class FsBattleWave_AllBegin_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_WaitAllPlayer_State);
        }

        public override string GetProcessorName()
        {
            return "DropEvent";
        }


        override public FsWavePhase GetCurrentPhase()
        {
            return FsWavePhase.System;
        }


        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();
            var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this,battle);
            var showBeginUI = new FsBattleWave_AllBegin_ShowBeginUI_State(this,battle);
            var arAnimation = new FsBattleWave_AllBegin_ARAnimation_State(this,battle);
            var battleStartUI = new FsBattleWave_AllBegin_BattleStartUI_State(this,battle);
            var end = new FsBattleWave_FinishWave_NextWave_State(this,battle);

            waitAllUnit.SetNext(showBeginUI);
            showBeginUI.SetNext(arAnimation, 0);
            arAnimation.SetNext(battleStartUI);
            battleStartUI.SetNext(end);

            sl.Add(waitAllUnit);
            sl.Add(showBeginUI);
            sl.Add(arAnimation);
            sl.Add(battleStartUI);
            sl.Add(end);
            return sl;
        }




    }



    /// <summary>
    /// 显示开始UI状态
    ///
    /// 发送GE_BattlePhase_AllBegin事件通知UI显示战斗开始界面（theater start、进度条、英雄聊天）
    /// 等待duration时间后进入下一状态
    /// </summary>
    public class FsBattleWave_AllBegin_ShowBeginUI_State : FsBattleWave_State
    {
        public FsBattleWave_AllBegin_ShowBeginUI_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }

        /// <summary>
        /// 设置下一个状态和等待时间
        /// </summary>
        /// <param name="nextState">等待结束后切换到的状态</param>
        /// <param name="duration">等待时长（秒）</param>
        public void SetNext(FsBattleWave_State nextState,float duration)
        {
            AddCondition(new FsBattleTimerCondition<FsBattleWave_AllBegin_ShowBeginUI_State>(this,duration), nextState);
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);

            BattleEventUtility.OnBattleClear();

            // 关闭 Loading 前设置场景 AR 初始值，避免先显示一帧完整场景。
            battle.EntityService.Scene?.SetARProgress(0f);

            var evt = GameEvent.Create<GE_BattlePhase_AllBegin>(battle.GetCurrentCmd());
            evt.RaiseToBattle(battle);
            evt.Recycle();
        }

        protected override void OnLeave(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm, bool isShutdown)
        {
            base.OnLeave(fsm, isShutdown);
        }

    }

    /// <summary>
    /// AR 开场状态。计时与切换完全由逻辑帧驱动；View 只消费场景进度。
    /// 无渲染器的模拟和回放也走相同时间线，不因材质是否存在改变逻辑帧数。
    /// 只传递 0～1 的归一化进度；各材质参数关键帧由 FsBattleSceneMapView 采样。
    /// </summary>
    public class FsBattleWave_AllBegin_ARAnimation_State : FsBattleWave_State
    {
        private float duration;
        private float unitBirthDelay;
        private float unitBirthInterval;
        private FsBattleWave_State next;

        // 角色入场:随机顺序 + 逐个延迟播放出生动画
        private const int BirthShuffleSeedOffset = 7919;  // 洗牌种子偏移(与战斗种子错开,保证回放确定性一致)
        private List<FsUnitLogic> _birthQueue;            // 随机打乱后的入场顺序
        private int _birthQueueIndex;                     // 已触发出生动画的角色数

        public FsBattleWave_AllBegin_ARAnimation_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle) { }

        public void SetNext(FsBattleWave_State nextState)
        {
            next = nextState;
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);
            innerTimer = 0f;
            var setting = battle.P10DataService.GetBattleSetting();
            duration = ValidDuration(setting.AllBegin_ARDuration);
            unitBirthDelay = float.IsNaN(setting.AllBegin_UnitBirthDelay) || float.IsInfinity(setting.AllBegin_UnitBirthDelay)
                ? 0.8f : Mathf.Max(0f, setting.AllBegin_UnitBirthDelay);
            unitBirthInterval = float.IsNaN(setting.AllBegin_UnitBirthInterval) || float.IsInfinity(setting.AllBegin_UnitBirthInterval)
                ? 0.2f : Mathf.Max(0f, setting.AllBegin_UnitBirthInterval);
            ApplyProgress(battle);

            var arStart = GameEvent.Create<GE_BattlePhase_ARStart>(battle.GetCurrentCmd());
            arStart.RaiseToBattle(battle);
            arStart.Recycle();

            // 角色入场:随机顺序排队,ProcessFrame 里按延迟逐个触发出生动画(出生粒子由视图层 FsSpinePlayer 在收到 birth 请求时同步生成)。
            InitUnitBirthQueue(battle);
        }

        /// <summary>
        /// 开场收集所有存活英雄,并用战斗种子随机打乱入场顺序。
        /// 实际触发出生动画(birth)在 ProcessFrame 里按 unitBirthDelay + index*unitBirthInterval 逐个延迟执行。
        /// </summary>
        private void InitUnitBirthQueue(FsBattleLogic battle)
        {
            var units = new List<FsUnitLogic>();
            battle.EntityService.CollectAlivePlayerUnits(units);

            // Fisher-Yates 随机打乱(种子 = 战斗种子 + 偏移,回放确定性一致)
            var rng = new System.Random(unchecked(battle.RandomSeed + BirthShuffleSeedOffset));
            int n = units.Count;
            while (n > 1)
            {
                n--;
                int k = rng.Next(0, n + 1);
                var temp = units[k];
                units[k] = units[n];
                units[n] = temp;
            }

            _birthQueue = units;
            _birthQueueIndex = 0;
        }

        public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            innerTimer += battle.GetFrameDeltaTime(cmd);
            ApplyProgress(battle);

            // 先等整体出场延迟(unitBirthDelay)，再按随机顺序每隔 unitBirthInterval 秒触发出生动画（while 处理大帧差追赶）。
            while (_birthQueueIndex < _birthQueue.Count
                   && innerTimer >= unitBirthDelay + _birthQueueIndex * unitBirthInterval)
            {
                _birthQueue[_birthQueueIndex].PlayAnimation(AnimationConstant.Birth);
                _birthQueue[_birthQueueIndex].WaitingForInitialBirth = false;
                _birthQueueIndex++;
            }

            // AR 揭示完成,且所有角色的出生动画都已触发后才进入下一状态
            if (innerTimer >= duration && _birthQueueIndex >= _birthQueue.Count)
                ChangeState(owner.Fsm, next.GetType());

            return FsBattleWaveProcessResult.NoResult();
        }

        private void ApplyProgress(FsBattleLogic battle)
        {
            battle.EntityService.Scene?.SetARProgress(EvaluateProgress(innerTimer, duration));
        }

        private static float ValidDuration(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? 1f : Mathf.Max(0f, value);
        }

        internal static float EvaluateProgress(float time, float totalSeconds)
        {
            float total = ValidDuration(totalSeconds);
            return total > 0f ? Mathf.Clamp01(time / total) : 1f;
        }
    }

    /// <summary>
    /// 战斗开始展示UI状态
    ///
    /// 发送GE_BattlePhase_BattleStart事件通知UI显示DlgBattleStart动画
    /// 等待DlgBattleStart动画完成后通过FsBattleWave_FinishEventArgs回调进入下一状态
    /// </summary>
    public class FsBattleWave_AllBegin_BattleStartUI_State : FsBattleWave_WaitUIReply_State
    {
        public FsBattleWave_AllBegin_BattleStartUI_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }

        /// <summary>
        /// 设置UI响应完成后的下一个状态
        /// </summary>
        public new void SetNext(FsBattleWave_State nextState)
        {
            base.SetNext(nextState);
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var evt = GameEvent.Create<GE_BattlePhase_BattleStart>(battle.GetCurrentCmd());
            evt.RaiseToBattle(battle);
            evt.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void OnLeave(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm, bool isShutdown)
        {
            base.OnLeave(fsm, isShutdown);
        }

    }

}
