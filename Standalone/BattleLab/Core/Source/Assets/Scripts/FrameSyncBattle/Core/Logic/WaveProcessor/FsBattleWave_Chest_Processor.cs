// using System;
// using System.Collections.Generic;
// using System.Diagnostics;
// using Game.Hotfix;
// using GameFramework;
// using GameFramework.Fsm;
// using Spine;
// using UnityEngine;


// namespace FrameSyncBattle
// {
//     /// <summary>
//     /// 宝箱事件Processor
//     ///
//     /// 管理宝箱事件的完整生命周期，支持三种选择：
//     /// 1. 获得宝箱奖励
//     /// 2. 进行战斗（打败敌人获得更好奖励）
//     /// 3. 逃离战斗
//     ///
//     /// 状态转换流程：
//     /// WaitAllPlayer_State → SpawnChest_State → MoveTransition_State
//     ///     → Chest_Stop_State → Chest_ShowUI_State
//     ///     → Chest_Resolve_Reward_State → FinishWave_FinishEvent_State（选择奖励）
//     ///     或
//     ///     → Chest_Resolve_Fight_State → Chest_SpawnEnermy_State → Fight_State
//     ///         → Fight_WinWaitAllUnit_State → FinishWave_PlayerWin_State（战斗胜利）
//     ///         或
//     ///         → Fight_LoseWaitAllUnit_State → FinishWave_EnermyWin_State（战斗失败）
//     ///     或
//     ///     → Chest_Resolve_Escape_State → FinishWave_FinishEvent_State（逃离）
//     ///
//     /// 说明：
//     /// - WaitAllPlayer: 等待所有玩家单位就绪
//     /// - SpawnChest: 生成宝箱实体
//     /// - MoveTransition: 场景过渡动画
//     /// - Chest_Stop: 短暂停顿状态（用于动画转换）
//     /// - Chest_ShowUI: 显示宝箱选择UI（等待玩家选择）
//     /// - Chest_Resolve_*: 根据玩家选择进入对应解析状态
//     /// - Chest_SpawnEnermy: 生成战斗敌人
//     /// - Fight: 核心战斗逻辑
//     /// - FinishWave_*: 结束状态
//     ///
//     /// 特点：
//     /// - 宝箱有多个等级（普通、稀有、史诗等）
//     /// - 战斗失败也会结束波次
//     /// - 通过GameBlock系统等待UI响应
//     /// </summary>
//     public class FsBattleWave_Chest_Processor : FsBattleWave_Processor_Base
//     {
//         public override Type GetStartState(FsBattleLogic battle)
//         {
//             return typeof(FsBattleWave_WaitAllPlayer_State);
//         }

//         public override string GetProcessorName()
//         {
//             return "ChestEvent";
//         }

//         public override FsWavePhase GetCurrentPhase()
//         {
//             if ( fsmManager.Fsm.CurrentState is FsBattleWave_Fight_State )
//             {
//                 return FsWavePhase.Fight;
//             }

//             return base.GetCurrentPhase();
//         }


//         /// <summary>
//         /// 宝箱事件对应的GameBlock键名
//         /// </summary>
//         public const string EventBlockKey = "ChestEventBlock";

//         public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
//         {
//             var sl = new List<FsmState<FsBattleWave_StateManager>>();

//             var waitAllPlayerState = new FsBattleWave_WaitAllPlayer_State(this, battle);
//             var spawnChestState = new FsBattleWave_SpawnChest_State(this, battle);
//             var moveTrans = new FsBattleWave_MoveTransition_State(this, battle);
//             var chestStopState = new FsBattleWave_Chest_Stop_State(this, battle);
//             var showUIState = new FsBattleWave_Chest_ShowUI_State(this, battle);
//             var resolveRewardState = new FsBattleWave_Chest_Resolve_Reward_State(this, battle);
//             var resolveFightState = new FsBattleWave_Chest_Resolve_Fight_State(this, battle);
//             var resolveEscapeState = new FsBattleWave_Chest_Resolve_Escape_State(this, battle);

//             var spawnEnermy = new FsBattleWave_Chest_SpawnEnermy_State(this, battle);
//             var fight = new FsBattleWave_Fight_State(this,battle);
//             var fightWinWait = new FsBattleWave_Fight_WinWaitAllUnit_State(this,battle);
//             var fightLoseWait = new FsBattleWave_Fight_LoseWaitAllUnit_State(this,battle);
//             var winEnd = new FsBattleWave_FinishWave_PlayerWin_State(this,battle);
//             var loseEnd = new FsBattleWave_FinishWave_EnermyWin_State(this,battle);

//             var endState = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

//             var chestTransDuration = battle.P10DataService.GetBattleSetting().Chest_TransitionTime;
//             var chestShowDuration = battle.P10DataService.GetBattleSetting().Chest_ShowDuration;
//             var chestHideDuration = battle.P10DataService.GetBattleSetting().Chest_HideDuration;

//             waitAllPlayerState.SetNext(spawnChestState);
//             spawnChestState.SetNext(moveTrans);
//             moveTrans.SetNext(battle, chestStopState, chestTransDuration);
//             chestStopState.SetNext(showUIState);
//             showUIState.SetEventBlockKey(GetEventBlockKey());
//             showUIState.SetNext(resolveRewardState,resolveFightState,resolveEscapeState);
//             resolveRewardState.SetNext(endState, chestHideDuration);
//             resolveEscapeState.SetNext(endState, chestHideDuration);


//             resolveFightState.SetNext(spawnEnermy,chestHideDuration);
//             spawnEnermy.SetNext(fight,0.01f);
//             fight.SetWinNext(fightWinWait);
//             fight.SetLoseNext(fightLoseWait);
//             fightWinWait.SetNext(winEnd);
//             fightLoseWait.SetNext(loseEnd);


//             sl.Add(waitAllPlayerState);
//             sl.Add(spawnChestState);
//             sl.Add(moveTrans);
//             sl.Add(chestStopState);
//             sl.Add(showUIState);
//             sl.Add(resolveRewardState);
//             sl.Add(resolveFightState);
//             sl.Add(resolveEscapeState);
//             sl.Add(spawnEnermy);
//             sl.Add(fight);
//             sl.Add(fightWinWait);
//             sl.Add(fightLoseWait);
//             sl.Add(winEnd);
//             sl.Add(loseEnd);
//             sl.Add(endState);

//             return sl;
//         }

//         public override string GetEventBlockKey()
//         {
//             return EventBlockKey;
//         }

//     }

//     /// <summary>
//     /// 生成宝箱状态
//     ///
//     /// 进入时根据EventData生成宝箱实体
//     /// 使用FsBattleAlwaysTrueCondition条件，下一帧立即转换到下一个状态
//     /// 同时将选中的宝箱缓存到BattleEventUtility中
//     /// </summary>
//     public class FsBattleWave_SpawnChest_State : FsBattleWave_State
//     {
//         public FsBattleWave_SpawnChest_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
//         {
//         }

//         /// <summary>
//         /// 设置下一个状态（使用AlwaysTrue条件，立即转换）
//         /// </summary>
//         public bool SetNext(FsBattleWave_State nextState)
//         {
//             AddCondition(new FsBattleAlwaysTrueCondition<FsBattleWave_SpawnChest_State>(this), nextState);
//             return true;
//         }
//         bool isSpawn = false;
//         protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
//         {
//             isSpawn = false;
//             base.OnEnter(fsm);
//         }

//         public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
//         {
//             if ( !isSpawn )
//             {
//                 var ap = battle.DataService.GetEventObjPoint();

//                 var EventData = Owner.Processor.EventData;
//                 var selectChest = BattleEventUtility.GetSelectChest(EventData.EventId);
//                 var model = BattleEventUtility.GetChestModel(selectChest);
//                 var level = BattleEventUtility.GetChestLevel(selectChest);

//                 var weightItems = new List<IWeightIdItem>();
//                 weightItems.Add(selectChest);
//                 BattleEventUtility.UpdateEventResultCache(EventData.MapLevelId.Value, EventData.EventId.Value, weightItems);

//                 UnityEngine.Debug.Log($"Chest Model {model} Level {level}");

//                 var itemBattleData = new FsBattleEventObjData()
//                 {
//                     viewModel = model,
//                     showDuration = battle.P10DataService.GetBattleSetting().Chest_ShowDuration,
//                     hideDuration = battle.P10DataService.GetBattleSetting().Chest_HideDuration,
//                     ap = ap,
//                     useRollingOffset = true,
//                     RollingSpeed = battle.P10DataService.GetBattleSetting().Chest_TransitionTime,
//                     RollingTime = battle.P10DataService.GetBattleSetting().TransitionSceneMoveSpd_Default,
//                 };
//                 var unit = battle.AddEntity<FsBattleEventObjLogic>(BattleUnitTeam.None, FsEntityType.Scene, ap.Position, ap.Euler, itemBattleData );
//             }
//             return base.ProcessFrame(battle, cmd);
//         }

//     }

//     /// <summary>
//     /// 宝箱停顿状态
//     ///
//     /// 一个极短暂的中间状态，用于确保动画转换能够正常触发
//     /// （如果不加这个状态，动画播放转换可能会不生效）
//     /// </summary>
//     public class FsBattleWave_Chest_Stop_State : FsBattleWave_State
//     {
//         /// <summary>
//         /// 设置下一个状态（使用0.05秒的短计时器）
//         /// </summary>
//         public void SetNext( FsBattleWave_State next)
//         {
//             AddCondition(new FsBattleTimerCondition<FsBattleWave_Chest_Stop_State>(this,0.05f), next);
//         }
//         public FsBattleWave_Chest_Stop_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
//         {
//         }
//     }

//     /// <summary>
//     /// 宝箱选择UI状态
//     ///
//     /// 继承自FsBattleWave_WaitUIReply_State，等待玩家选择宝箱操作
//     /// 进入时发送GE_BattlePhase_WaveFunctionalStart(FsWavePhase.Event)事件
//     /// BeforePopGameBlock: 获取宝箱数据并发送GE_BattlePhase_ChestEvent事件
//     /// AfterResponse: 根据玩家响应码决定下一状态
//     ///     - 100: 获得宝箱奖励 → ResolveRewardState
//     ///     - 101: 进行战斗 → ResolveFightState
//     ///     - 102: 逃离战斗 → ResolveEscapeState
//     /// </summary>
//     public class FsBattleWave_Chest_ShowUI_State : FsBattleWave_WaitUIReply_State
//     {

//         private FsBattleWave_State ResolveRewardState;
//         private FsBattleWave_State ResolveFightState;
//         private FsBattleWave_State ResolveEscapeState;

//         /// <summary>
//         /// 设置三个可能的目标状态
//         /// </summary>
//         /// <param name="resolveRewardState">选择奖励时进入的状态</param>
//         /// <param name="resolveFightState">选择战斗时进入的状态</param>
//         /// <param name="resolveEscapeState">选择逃离时进入的状态</param>
//         public void SetNext( FsBattleWave_State resolveRewardState, FsBattleWave_State resolveFightState, FsBattleWave_State resolveEscapeState)
//         {
//             ResolveRewardState = resolveRewardState;
//             ResolveFightState = resolveFightState;
//             ResolveEscapeState = resolveEscapeState;
//         }

//         public FsBattleWave_Chest_ShowUI_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
//         {
//         }

//         protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
//         {
//             var evt = GameEvent.Create<GE_BattlePhase_WaveFunctionalStart>(battle.GetCurrentCmd());
//             evt.phase = FsWavePhase.Event;
//             evt.RaiseToBattle(battle);
//             evt.Recycle();

//             base.OnEnter(fsm);
//         }

//         /// <summary>
//         /// 在弹出GameBlock前调用，获取宝箱数据并发送事件
//         /// </summary>
//         protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
//         {
//             var EventData = Owner.Processor.EventData;
//             if ( EventData == null )
//             {
//                 FsDebug.LogError(" Processor Cannot FireCustomGameBlockEvent when EventData is null");
//                 return false;
//             }

//             List<IWeightIdItem> items = new List<IWeightIdItem>();
//             BattleEventUtility.TryGetEventResultFromCache(EventData.MapLevelId.Value, EventData.EventId.Value, out items);
//             var selectedChest = (BattleChestItem)items[0];
//             var level = BattleEventUtility.GetChestLevel(selectedChest);
//             var reward = BattleEventUtility.GetChestRewards(selectedChest);
//             var monsters = BattleEventUtility.GetChestEnermies(selectedChest);

//             var arg = GameEvent.Create<GE_BattlePhase_ChestEvent>(battle.GetCurrentCmd());
//             arg.chestItem = selectedChest;
//             arg.eventId = EventData.EventId.Value;
//             arg.mapId = EventData.MapLevelId.Value;
//             arg.chestType = level;
//             arg.rewards = reward;
//             arg.enermies = monsters;

//             arg.RaiseToBattle(battle);
//             arg.Recycle();
//             return base.BeforePopGameBlock(battle, cmd);
//         }

//         /// <summary>
//         /// 在UI响应后调用，根据返回码设置下一状态
//         /// </summary>
//         protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
//         {
//             base.AfterResponse(battle, cmd);
//             var returnCode = cmd.BlockReturn;

//             if ( returnCode == 100 ) // 获得宝箱物品
//             {
//                 SetNext(ResolveRewardState);
//             }else if ( returnCode == 101 ) // 进行战斗
//             {
//                 SetNext(ResolveFightState);
//             } else if ( returnCode == 102 ) // 逃离战斗
//             {
//                 SetNext(ResolveEscapeState);
//             }

//         }

//         protected override void OnLeave(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm, bool isShutdown)
//         {
//             base.OnLeave(fsm, isShutdown);
//         }

//     }

//     /// <summary>
//     /// 宝箱解析-奖励状态
//     ///
//     /// 玩家选择获得宝箱奖励后进入此状态
//     /// 发送GE_BattlePhase_EventResolve事件通知UI奖励发放完成
//     /// 等待duration时间后进入结束状态
//     /// </summary>
//     public class FsBattleWave_Chest_Resolve_Reward_State : FsBattleWave_State
//     {
//         public FsBattleWave_Chest_Resolve_Reward_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
//         {
//         }

//         protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
//         {
//             base.OnEnter(fsm);

//             // TODO : 往服务器发奖励物品
//             // var EventData = Owner.Processor.EventData;
//             // var map = EventData.MapLevelId;
//             // var eventID = EventData.EventId;
//             // BattleEventUtility.TryGetEventResultFromCache(map.Value, eventID.Value, out List<IWeightIdItem> items);

//             var evt = GameEvent.Create<GE_BattlePhase_EventResolve>(battle.GetCurrentCmd());
//             evt.RaiseToBattle(battle);
//             evt.Recycle();
//         }

//         /// <summary>
//         /// 设置下一个状态和等待时间
//         /// </summary>
//         public void SetNext(FsBattleWave_State next, float duration)
//         {
//             AddCondition(new FsBattleTimerCondition<FsBattleWave_Chest_Resolve_Reward_State>(this, duration), next);
//         }
//     }

//     /// <summary>
//     /// 宝箱解析-战斗状态
//     ///
//     /// 玩家选择进行战斗后进入此状态
//     /// 发送GE_BattlePhase_EventResolve事件，然后等待duration时间
//     /// 之后进入Chest_SpawnEnermy_State生成敌人
//     /// </summary>
//     public class FsBattleWave_Chest_Resolve_Fight_State : FsBattleWave_State
//     {
//         public FsBattleWave_Chest_Resolve_Fight_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
//         {
//         }

//         protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
//         {
//             base.OnEnter(fsm);

//             var evt = GameEvent.Create<GE_BattlePhase_EventResolve>(battle.GetCurrentCmd());
//             evt.RaiseToBattle(battle);
//             evt.Recycle();
//         }

//         /// <summary>
//         /// 设置下一个状态和等待时间
//         /// </summary>
//         public void SetNext(FsBattleWave_State next , float duration )
//         {
//             AddCondition(new FsBattleTimerCondition<FsBattleWave_Chest_Resolve_Fight_State>(this, duration), next);
//         }
//     }

    

    
//     /// <summary>
//     /// 宝箱解析-逃离状态
//     ///
//     /// 玩家选择逃离战斗后进入此状态
//     /// 发送GE_BattlePhase_EventResolve事件，通知UI逃离处理完成
//     /// 等待duration时间后进入结束状态
//     /// </summary>
//     public class FsBattleWave_Chest_Resolve_Escape_State : FsBattleWave_State
//     {
//         public FsBattleWave_Chest_Resolve_Escape_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
//         {
//         }

//         protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
//         {
//             base.OnEnter(fsm);
//             var evt = GameEvent.Create<GE_BattlePhase_EventResolve>(battle.GetCurrentCmd());
//             evt.RaiseToBattle(battle);
//             evt.Recycle();
//         }

//         /// <summary>
//         /// 设置下一个状态和等待时间
//         /// </summary>
//         public void SetNext(FsBattleWave_State next, float duration)
//         {
//             AddCondition(new FsBattleTimerCondition<FsBattleWave_Chest_Resolve_Escape_State>(this, duration), next);
//         }
//     }

//     /// <summary>
//     /// 宝箱战斗生成敌人状态
//     ///
//     /// 进入时根据玩家选择的宝箱生成对应的敌人单位
//     /// 使用FsBattleTimerCondition条件，等待duration时间后切换状态
//     /// 敌人使用ChestEnermy数据生成，不走入场动画（transitionEnter=false）
//     /// </summary>
//     public class FsBattleWave_Chest_SpawnEnermy_State : FsBattleWave_State
//     {
//         public FsBattleWave_Chest_SpawnEnermy_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
//         {
//         }

//         /// <summary>
//         /// 设置下一个状态和等待时间
//         /// </summary>
//         public bool SetNext(FsBattleWave_State nextState , float duration )
//         {
//             AddCondition(new FsBattleTimerCondition<FsBattleWave_Chest_SpawnEnermy_State>(this,duration), nextState);
//             return true;
//         }

//         bool isSpawn = false;

//         protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
//         {
//             isSpawn = false;
//             base.OnEnter(fsm);
//         }
//         public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
//         {
//             if ( !isSpawn )
//             {
//                 {
//                     var EventData = Owner.Processor.EventData;
//                     var map = EventData.MapLevelId;
//                     var eventID = EventData.EventId;
//                     BattleEventUtility.TryGetEventResultFromCache(map.Value, eventID.Value, out List<IWeightIdItem> items);

//                     var selectedChest = (BattleChestItem)items[0];
//                     var chestEnermy = BattleEventUtility.GetChestEnermies(selectedChest);
//                     var enermyList = P10Ext.CreateUnitFormMonsterList(chestEnermy.Enermies, battle.P10DataService);

//                     // 用新的API检查
//                     SpawnWaveEnemies(battle, enermyList, false);
//                     isSpawn = true;
//                 }
//             }

//             return base.ProcessFrame(battle, cmd);
//         }

//         /// <summary>
//         /// 生成波次敌人单位
//         ///
//         /// 根据enemies列表在指定位置生成敌人实体
//         /// 如果transitionEnter为true，敌人会从屏幕外右侧生成
//         /// 生成完成后发送BattleHeadEventArgs事件通知UI
//         /// </summary>
//         /// <param name="battle">战斗逻辑实例</param>
//         /// <param name="enemies">敌人初始数据列表</param>
//         /// <param name="transitionEnter">是否为入场过渡模式</param>
//         private void SpawnWaveEnemies(FsBattleLogic battle,List<FsBattleStartUnitData> enemies, bool transitionEnter)
//         {
//             UnityEngine.Debug.Log($"SpawnWaveEnemies {enemies.Count}");
//             var unitList = new List<ViewItemStruct<int, FsUnitInitData>>();
//             foreach (var startUnitData in enemies)
//             {
//                 var ap = battle.DataService.GetTeamIndexPoint(BattleUnitTeam.Enermy, startUnitData.positionID);
//                 var position = ap.Position;
//                 if (transitionEnter)
//                 {
//                     var transTime = battle.P10DataService.GetBattleSetting().Fight_TransitionTime;
//                     var transSpeed = battle.P10DataService.GetBattleSetting().Fight_TransitionSceneMoveSpd;
//                     position += Vector3.right * transTime * transSpeed;
//                 }

//                 var initData = startUnitData.GetInitData(battle.DataService);
//                 var unit = battle.AddEntity<FsUnitLogic>(BattleUnitTeam.Enermy, FsEntityType.Unit, position, ap.Euler,initData);
//                 // unit.SetCustomData("InitPosId",startUnitData.positionID);

//                 unitList.Add(ViewItemStruct<int, FsUnitInitData>.Create(unit.Id, initData));
//             }
//             GameEntry.Event.Fire(this, BattleHeadEventArgs.Create(FsBattleLogic.EnemyTeam, unitList));
//         }
//     }


// }