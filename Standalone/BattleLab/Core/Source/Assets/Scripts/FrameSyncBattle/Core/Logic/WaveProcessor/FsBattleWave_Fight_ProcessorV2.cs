using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework;
using GameFramework.Fsm;
using UnityEngine;


namespace FrameSyncBattle
{
    /// <summary>
    /// 战斗波次Processor
    ///
    /// 管理一场战斗波次的完整生命周期
    ///
    /// 状态转换流程：
    /// WaitAllPlayer_State → SpawnEnermy_State → BattleStartUIShow_State → MoveTransition_State
    ///     → Fight_CallUI_State → ApplyCachedBuffs_State → Fight_State
    ///     → Fight_WinWaitAllUnit_State → FinishWave_PlayerWin_State
    ///     或
    ///     → Fight_LoseWaitAllUnit_State → FinishWave_EnermyWin_State
    ///
    /// 说明：
    /// - WaitAllPlayer: 等待所有玩家单位就绪
    /// - SpawnEnermy: 生成敌人单位
    /// - BattleStartUIShow: 战斗开始横幅（按战斗类型 1/2/3 显示 Attack/Elite/Boss）
    /// - MoveTransition: 场景过渡动画
    /// - Fight_CallUI: 发送战斗开始UI通知
    /// - Fight: 核心战斗逻辑（检测胜负）
    /// - Fight_Win/LoseWaitAllUnit: 等待单位死亡动画完成
    /// - FinishWave_PlayerWin/EnermyWin: 结束波次
    /// </summary>
    public class FsBattleWave_Fight_ProcessorV2 : FsBattleWave_Processor_Base
    {
        public FsBattleWave_Fight_ProcessorV2() : base()
        {
        }

        /// <summary>
        /// 敌人波次数据引用
        /// </summary>
        public WaveData_Enemies enermyData;

        /// <summary>
        /// 获取该Processor包含的所有状态
        ///
        /// 战斗Processor包含9个状态，形成完整的状态转换图
        /// </summary>
        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();
            
            var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this,battle);
            var SpawnEnermy = new FsBattleWave_SpawnEnermy_State(this,battle);
            var moveTrans = new FsBattleWave_MoveTransition_State(this,battle);
            var battleStart = new FsBattleWave_BattleStartUIShow_State(this,battle);
            var fightCall = new FsBattleWave_Fight_CallUI_State(this,battle);
            var applyCachedBuffs = new FsBattleWave_ApplyCachedBuffs_State(this,battle);
            var fight = new FsBattleWave_Fight_State(this,battle);
            var fightWinWait = new FsBattleWave_Fight_WinWaitAllUnit_State(this,battle);
            var fightLoseWait = new FsBattleWave_Fight_LoseWaitAllUnit_State(this,battle);
            var fightRelive = new FsBattleWave_Fight_Relive_State(this,battle);
            var win = new FsBattleWave_FinishWave_PlayerWin_State(this,battle);
            var lose = new FsBattleWave_FinishWave_EnermyWin_State(this,battle);

            waitAllUnit.SetNext(SpawnEnermy);
            SpawnEnermy.SetNext(battleStart);
            battleStart.SetNext(moveTrans);
            moveTrans.SetNext(battle, fightCall,
            battle.P10DataService.GetBattleSetting().Fight_TransitionTime,
            battle.P10DataService.GetBattleSetting().Fight_TransitionSceneMoveSpd);
            fightCall.SetNext(applyCachedBuffs,
            battle.P10DataService.GetBattleSetting().Fight_CallDuration);
            applyCachedBuffs.SetNext(fight);
            fight.SetWinNext(fightWinWait);
            fight.SetLoseNext(fightLoseWait);
            fightWinWait.SetNext(fightRelive);
            fightRelive.SetNext(win);
            fightLoseWait.SetNext(lose);

            sl.Add(waitAllUnit);
            sl.Add(SpawnEnermy);
            sl.Add(battleStart);
            sl.Add(moveTrans);
            sl.Add(fightCall);
            sl.Add(applyCachedBuffs);
            sl.Add(fight);
            sl.Add(fightWinWait);
            sl.Add(fightLoseWait);
            sl.Add(fightRelive);
            sl.Add(win);
            sl.Add(lose);


            return sl;
        }

        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_WaitAllPlayer_State);
        }

        public override string GetProcessorName()
        {
            return "Fight";
        }

        /// <summary>
        /// 获取当前阶段
        ///
        /// 当FSM处于Fight_State时，返回FsWavePhase.Fight
        /// 否则调用基类方法判断
        /// </summary>
        override public FsWavePhase GetCurrentPhase()
        {
            if ( fsmManager.Fsm.CurrentState is FsBattleWave_Fight_State || 
                 fsmManager.Fsm.CurrentState is FsBattleWave_Fight_WinWaitAllUnit_State ||
                 fsmManager.Fsm.CurrentState is FsBattleWave_Fight_LoseWaitAllUnit_State )
            {
                return FsWavePhase.Fight;
            }

            return base.GetCurrentPhase();
        }

    }


    /// <summary>
    /// 生成敌人状态
    ///
    /// 进入时根据EnermyData生成本波次的敌人单位
    /// 使用FsBattleAlwaysTrueCondition条件，下一帧立即转换到下一个状态
    /// </summary>
    public class FsBattleWave_SpawnEnermy_State : FsBattleWave_State
    {
        public FsBattleWave_SpawnEnermy_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }

        /// <summary>
        /// 设置下一个状态（使用AlwaysTrue条件，立即转换）
        /// </summary>
        public bool SetNext(FsBattleWave_State nextState)
        {
            AddCondition(new FsBattleAlwaysTrueCondition<FsBattleWave_SpawnEnermy_State>(this), nextState);
            return true;
        }

        /// <summary>
        /// 是否已经生成过敌人
        /// </summary>
        bool isSpawn = false;

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            isSpawn = false;
            base.OnEnter(fsm);
        }
        public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            // spawn enermy
            // if (battle.CurrentWave != null && battle.CurrentWave is WaveData_Enemies currentWave)
            // {
            //     SpawnWaveEnemies(battle, currentWave.Enemies, true);
            // }

            if ( !isSpawn )
            {
                if ( Owner.Processor.EnermyData != null )
                {
                    // 用新的API检查
                    SpawnWaveEnemies(battle, Owner.Processor.EnermyData.Enemies, true);
                    isSpawn = true;
                }
                // else if ( battle.CurrentWave != null && battle.CurrentWave is WaveData_Enemies currentWave )
                // {
                //     // 用旧的API 检查
                //     SpawnWaveEnemies(battle, currentWave.Enemies, true);
                //     isSpawn = true;
                // }
            }

            return base.ProcessFrame(battle, cmd);
        }

        /// <summary>
        /// 生成波次敌人单位
        ///
        /// 根据enemies列表在指定位置生成敌人实体
        /// 如果transitionEnter为true，敌人会从屏幕外右侧生成（用于入场动画）
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="enemies">敌人初始数据列表</param>
        /// <param name="transitionEnter">是否为入场过渡模式</param>
        private void SpawnWaveEnemies(FsBattleLogic battle,List<FsBattleStartUnitData> enemies, bool transitionEnter)
        {
            battle.BeginUnitInitializationBatch();
            try
            {
            foreach (var startUnitData in enemies)
            {
                
                var ap = battle.DataService.GetTeamIndexPoint(BattleUnitTeam.Enermy, startUnitData.positionID);
                var position = ap.Position;
                if (transitionEnter)
                {
                    var transTime = battle.P10DataService.GetBattleSetting().Fight_TransitionTime;
                    var transSpeed = battle.P10DataService.GetBattleSetting().Fight_TransitionSceneMoveSpd;
                    position += Vector3.right * transTime * transSpeed;
                }

                var initData = startUnitData.GetInitData(battle.DataService, battle.DuelHpScale);
                var unit = battle.AddEntity<FsUnitLogic>(BattleUnitTeam.Enermy, FsEntityType.Unit, position, ap.Euler,initData);


            }
            }
            finally { battle.EndUnitInitializationBatch(); }
        }
    }

    /// <summary>
    /// 战斗开始前调用UI的状态
    ///
    /// 进入时发送GE_BattlePhase_FightCall事件，通知UI显示战斗开始提示
    /// 等待duration时间后进入核心战斗状态
    /// </summary>
    public class FsBattleWave_Fight_CallUI_State : FsBattleWave_State
    {
        public FsBattleWave_Fight_CallUI_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }

        /// <summary>
        /// 设置下一个状态和等待时间
        /// </summary>
        /// <param name="nextState">等待结束后切换到的状态</param>
        /// <param name="duration">等待时长（秒）</param>
        public void SetNext(FsBattleWave_State nextState , float duration )
        {
            AddCondition(new FsBattleTimerCondition<FsBattleWave_Fight_CallUI_State>(this, duration), nextState);
        }
        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);

            var evt = GameEvent.Create<GE_BattlePhase_FightCall>(battle.GetCurrentCmd());
            evt.RaiseToBattle(battle);
            evt.Recycle();
        }


    }

    /// <summary>
    /// 战斗开始横幅状态
    ///
    /// 用途：MoveTransition 之前，根据本波战斗类型（普通/精英/BOSS）发送
    /// GE_BattlePhase_FightBattleStartUIShow 事件，通知 UI 显示对应的 DlgBattleStart_* 横幅。
    /// 不等待 UI 响应（无延迟），下一帧立即切换到 MoveTransition。
    ///
    /// 类型解析：EnermyData.EventIndex → GetBattleEventFightData → EventFightType
    /// （取不到 Fight 数据时回退 Normal）。
    /// </summary>
    public class FsBattleWave_BattleStartUIShow_State : FsBattleWave_State
    {
        public FsBattleWave_BattleStartUIShow_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
        {
        }

        /// <summary>
        /// 设置下一个状态（使用 AlwaysTrue 条件，下一帧立即转换）
        /// </summary>
        public bool SetNext(FsBattleWave_State nextState)
        {
            AddCondition(new FsBattleAlwaysTrueCondition<FsBattleWave_BattleStartUIShow_State>(this), nextState);
            return true;
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);

            var fightType = P10BattleEventFightType.Normal;
            var enermyData = Owner.Processor.EnermyData;
            if ( enermyData != null )
            {
                var fightData = battle.DataService.GetBattleEventFightData(enermyData.EventIndex);
                if ( fightData != null )
                {
                    fightType = (P10BattleEventFightType)fightData.EventFightType;
                }
            }

            var evt = GameEvent.Create<GE_BattlePhase_FightBattleStartUIShow>(battle.GetCurrentCmd());
            evt.FightType = fightType;
            evt.RaiseToBattle(battle);
            evt.Recycle();
        }
    }

}
