// using System;
// using System.Collections.Generic;
// using System.Diagnostics;
// using Game.Hotfix;
// using GameFramework;
// using GameFramework.Fsm;
// using UnityEngine;


// namespace FrameSyncBattle
// {
//     /// <summary>
//     /// Buff选择事件Processor
//     ///
//     /// 管理Buff选择事件的完整生命周期
//     ///
//     /// 状态转换流程：
//     /// WaitAllPlayer_State → SpawnBuffSeller_State → MoveTransition_State
//     ///     → BuffEvent_Stop_State → BuffEvent_ShowUI_State
//     ///     → BuffEvent_Resolve_State → FinishWave_FinishEvent_State
//     ///
//     /// 说明：
//     /// - WaitAllPlayer: 等待所有玩家单位就绪
//     /// - SpawnBuffSeller: 生成Buff商人实体
//     /// - MoveTransition: 场景过渡动画
//     /// - BuffEvent_Stop: 短暂停顿状态（用于动画转换）
//     /// - BuffEvent_ShowUI: 显示Buff选择UI（支持多轮选择）
//     /// - BuffEvent_Resolve: 解析并应用玩家选择的Buff
//     /// - FinishWave_FinishEvent: 结束事件波次
//     ///
//     /// 特点：
//     /// - 继承IBuffSource接口
//     /// - 支持多轮Buff选择（通过SetRepeatTime设置）
//     /// - 通过GameBlock系统等待UI响应
//     /// </summary>
//     public class FsBattleWave_BuffEvent_Processor : FsBattleWave_Processor_Base , IBuffSource
//     {
//         public override Type GetStartState(FsBattleLogic battle)
//         {
//             return typeof(FsBattleWave_WaitAllPlayer_State);
//         }

//         public override string GetProcessorName()
//         {
//             return "BuffEvent";
//         }

//         /// <summary>
//         /// Buff事件对应的GameBlock键名
//         /// </summary>
//         public const string EventBlockKey = "BuffEventBlock";



//         override public FsWavePhase GetCurrentPhase()
//         {

//             if ( fsmManager.Fsm.CurrentState is FsBattleWave_BuffEvent_Stop_State ||
//                  fsmManager.Fsm.CurrentState is FsBattleWave_BuffEvent_ShowUI_State ||
//                  fsmManager.Fsm.CurrentState is FsBattleWave_BuffEvent_Resolve_State )
//             {
//                 return FsWavePhase.Event;
//             }
            
//             return base.GetCurrentPhase();
//         }

//         public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
//         {
//             var sl = new List<FsmState<FsBattleWave_StateManager>>();
//             var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this,battle);
//             var spawnSeller = new FsBattleWave_SpawnBuffSeller_State(this,battle);
//             var moveTrans = new FsBattleWave_MoveTransition_State(this,battle);
//             var stop = new FsBattleWave_BuffEvent_Stop_State(this,battle);
//             var showUI = new FsBattleWave_BuffEvent_ShowUI_State(this,battle);
//             var itemList = BattleEventUtility.GetBuffLevelItems(EventData.EventId,EventData._RandSeed);
//             showUI.SetRepeatTime(itemList.SkillSelectionLevelItems.Count);

//             var resolve = new FsBattleWave_BuffEvent_Resolve_State(this,battle);
//             var end = new FsBattleWave_FinishWave_FinishEvent_State(this,battle);

//             var buffTransDuration = battle.P10DataService.GetBattleSetting().Buff_TransitionTime;
//             var buffHideDuration = battle.P10DataService.GetBattleSetting().Buff_HideDuration;
            
//             waitAllUnit.SetNext(spawnSeller);
//             spawnSeller.SetNext(moveTrans);
//             moveTrans.SetNext(battle,stop,buffTransDuration);
//             stop.SetNext(showUI);
//             showUI.SetEventBlockKey(GetEventBlockKey());
//             showUI.SetNext(resolve);
            
//             resolve.SetNext(end,buffHideDuration);

//             sl.Add(waitAllUnit);
//             sl.Add(spawnSeller);
//             sl.Add(moveTrans);
//             sl.Add(stop);
//             sl.Add(showUI);
//             sl.Add(resolve);
//             sl.Add(end);
//             return sl;
//         }

//         public override string GetEventBlockKey()
//         {
//             return EventBlockKey;
//         }

//         public  string GetPartBuffKey()
//         {
//             return "BuffEvent";
//         }
//     }



//     /// <summary>
//     /// 生成Buff商人状态
//     ///
//     /// 进入时生成Buff商人实体，使用"BuffSeller"视图模型
//     /// 使用FsBattleAlwaysTrueCondition条件，下一帧立即转换到下一个状态
//     /// </summary>
//     public class FsBattleWave_SpawnBuffSeller_State : FsBattleWave_State
//     {
//         public FsBattleWave_SpawnBuffSeller_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
//         {
//         }


//         /// <summary>
//         /// 设置下一个状态（使用AlwaysTrue条件，立即转换）
//         /// </summary>
//         public bool SetNext(FsBattleWave_State nextState)
//         {
//             AddCondition(new FsBattleAlwaysTrueCondition<FsBattleWave_SpawnBuffSeller_State>(this), nextState);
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

//                 var itemBattleData = new FsBattleEventObjData()
//                 {
//                     viewModel = "BuffSeller",
//                     showDuration = battle.P10DataService.GetBattleSetting().BuffSeller_ShowDuration,
//                     hideDuration = battle.P10DataService.GetBattleSetting().BuffSeller_HideDuration,
//                     ap = ap,
//                     useRollingOffset = true,
//                     RollingSpeed = battle.P10DataService.GetBattleSetting().Buff_TransitionTime,
//                     RollingTime = battle.P10DataService.GetBattleSetting().TransitionSceneMoveSpd_Default,
//                 };
//                 var unit = battle.AddEntity<FsBattleEventObjLogic>(BattleUnitTeam.None, FsEntityType.Scene, ap.Position, ap.Euler, itemBattleData );
//             }
//             return base.ProcessFrame(battle, cmd);
//         }

//     }

//     /// <summary>
//     /// Buff事件解析状态
//     ///
//     /// 进入时发送GE_BattlePhase_EventResolve事件，通知UI Buff选择已完成
//     /// 等待duration时间后进入结束状态
//     /// </summary>
//     public class FsBattleWave_BuffEvent_Resolve_State : FsBattleWave_State
//     {
//         public FsBattleWave_BuffEvent_Resolve_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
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
//         /// <param name="next">等待结束后切换到的状态</param>
//         /// <param name="duration">等待时长（秒）</param>
//         public void SetNext( FsBattleWave_State next, float duration )
//         {
//             AddCondition(new FsBattleTimerCondition<FsBattleWave_BuffEvent_Resolve_State>(this,duration), next);
//         }


//     }

//     /// <summary>
//     /// Buff事件停顿状态
//     ///
//     /// 一个极短暂的中间状态，用于确保动画转换能够正常触发
//     /// （如果不加这个状态，动画播放转换可能会不生效）
//     /// </summary>
//     public class FsBattleWave_BuffEvent_Stop_State : FsBattleWave_State
//     {
//         /// <summary>
//         /// 设置下一个状态（使用0.05秒的短计时器）
//         /// </summary>
//         public void SetNext( FsBattleWave_State next)
//         {
//             AddCondition(new FsBattleTimerCondition<FsBattleWave_BuffEvent_Stop_State>(this,0.05f), next);
//         }
//         public FsBattleWave_BuffEvent_Stop_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
//         {
//         }
//     }


//     /// <summary>
//     /// Buff选择UI状态
//     ///
//     /// 继承自FsBattleWave_RepeatUIReply_State，支持多轮Buff选择
//     /// 进入时发送GE_BattlePhase_WaveFunctionalStart(FsWavePhase.Event)事件
//     /// BeforePopGameBlock: 获取当前轮次的Buff选项并发送GE_BattlePhase_BuffEvent事件
//     /// AfterResponse: 处理玩家响应，为单位添加选中的Buff
//     /// </summary>
//     public class FsBattleWave_BuffEvent_ShowUI_State : FsBattleWave_RepeatUIReply_State
//     {
//         public FsBattleWave_BuffEvent_ShowUI_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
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
//         /// 在弹出GameBlock前调用，获取当前轮次Buff选项并发送事件
//         /// </summary>
//         protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
//         {
//             var EventData = Owner.Processor.EventData;
//             if ( EventData == null )
//             {
//                 FsDebug.LogError(" Processor Cannot FireCustomGameBlockEvent when EventData is null");
//                 return false;
//             }
//             var itemList = BattleEventUtility.GetBuffLevelItems(EventData.EventId,EventData.RandSeed);

//             if ( itemList.SkillSelectionLevelItems.Count <= index)
//             {
//                 FsDebug.LogError($"BuffSelectionLevelItems Index {index} Out of Range");
//                 return false;
//             }
//             var buffItems = itemList.SkillSelectionLevelItems[index];

//             List<BattleSkillSelectionItem> skillSelItems = P10Ext.GetSkillSelectionItemByLevel(battle,buffItems,EventData.RandSeed * ( index * 7 + 13) , true);

//             // 将 BattleSkillItem 转换为 BattleSkillSelectionLevelItem

//             if ( skillSelItems.Count <= 0 ) // 没有选择任何技能
//             {
//                 FsDebug.LogError($"SkillSelectionItems Index {index} No Skill Selected");
//                 // 进入下一pa
//                 NextState();
//                 return false;
//             }

//             // 转换为 IWeightIdItem 列表并更新缓存
//             List<IWeightIdItem> weightItems = new List<IWeightIdItem>(skillSelItems);
//             BattleEventUtility.UpdateEventResultCache(EventData.MapLevelId.Value, EventData.EventId.Value, weightItems);

//             // 触发技能选择事件（使用 GE_BattlePhase_SkillEvent）
//             // var arg = GameEvent.Create<GE_BattlePhase_SkillEvent>(battle.GetCurrentCmd());
//             // arg.skillSelectionItems = skillSelItems.ToArray();
//             // arg.eventId = EventData.EventId.Value;
//             // arg.mapId = EventData.MapLevelId.Value;
//             // arg.RaiseToBattle(battle);
//             // arg.Recycle();

//             var arg = GameEvent.Create<GE_BattlePhase_BuffEvent>(battle.GetCurrentCmd());
//             arg.skillSelectionItems = skillSelItems.ToArray();
//             arg.eventId = EventData.EventId.Value;
//             arg.mapId = EventData.MapLevelId.Value;
//             arg.RaiseToBattle(battle);
//             arg.Recycle();

//             return base.BeforePopGameBlock(battle, cmd);
//         }

//         /// <summary>
//         /// 在UI响应后调用，为单位添加选中的Buff
//         /// </summary>
//         protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
//         {
//             base.AfterResponse(battle, cmd);
//             var returnCode = cmd.BlockReturn;
//             var EventData = Owner.Processor.EventData;
//             var map = EventData.MapLevelId;
//             var eventID = EventData.EventId;

//             BattleEventUtility.TryGetEventResultFromCache(map.Value, eventID.Value, out List<IWeightIdItem> items);

//             UnityEngine.Debug.Log($"BuffEvent ShowUI State AfterResponse {returnCode} item {string.Join(",",items)}");
//             var selectedItem = (BattleSkillSelectionItem)items[returnCode%100];

//             // 为所有玩家单位添加技能选择
//             AddSkillSelectionToAllEntities(battle, selectedItem);

//             // 触发技能选择解析事件
//             var arg = GameEvent.Create<GE_BattlePhase_BuffEventResolve>(battle.GetCurrentCmd());
//             arg.eventId = EventData.EventId.Value;
//             arg.mapId = EventData.MapLevelId.Value;
//             arg.skillSelectionKey = selectedItem.SkillSelectionKey;
//             arg.RaiseToBattle(battle);
//             arg.Recycle();
//         }

//         /// <summary>
//         /// 为所有玩家单位添加技能选择（TeamProperty 模板）
//         /// </summary>
//         public void AddSkillSelectionToAllEntities(FsBattleLogic battle, BattleSkillSelectionItem item)
//         {

//             var unitId = item.characterId;

//             if ( unitId.Equals(SkillSelectionData.AllPlayer) )
//             {
//                 List<FsUnitLogic> units = new List<FsUnitLogic>();
//                 battle.EntityService.CollectAlivePlayerUnits(units);
//                 foreach( var unit in units)
//                 {
//                     unit.SkillHandler.AddSkillSelection(battle, item.SkillSelectionKey);
//                 }
//             }else{
//                 foreach( var unit in battle.EntityService.CollectUnits( new List<FsUnitLogic>() , (battle,unit)=>{
//                     return unit.Data.Id == unitId;
//                 }))
//                 {
//                     unit.SkillHandler.AddSkillSelection(battle, item.SkillSelectionKey);
//                 }
//             }

//             // Buff 不需要记录
//             // battle.AddSelectedSkill(item.SkillSelectionKey);
//         }

//     }
// }