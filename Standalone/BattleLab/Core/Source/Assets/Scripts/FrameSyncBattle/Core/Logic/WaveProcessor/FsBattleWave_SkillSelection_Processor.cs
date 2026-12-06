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
//     /// 技能选择事件Processor
//     ///
//     /// 管理技能选择事件的完整生命周期
//     ///
//     /// 状态转换流程：
//     /// WaitAllPlayer_State → SpawnSkillSeller_State → MoveTransition_State
//     ///     → SkillSelection_Stop_State → SkillSelection_ShowUI_State
//     ///     → SkillSelection_Resolve_State → FinishWave_FinishEvent_State
//     ///
//     /// 说明：
//     /// - WaitAllPlayer: 等待所有玩家单位就绪
//     /// - SpawnSkillSeller: 生成技能商人实体
//     /// - MoveTransition: 场景过渡动画
//     /// - SkillSelection_Stop: 短暂停顿状态（用于动画转换）
//     /// - SkillSelection_ShowUI: 显示技能选择UI（支持多轮选择）
//     /// - SkillSelection_Resolve: 解析并应用玩家选择的技能
//     /// - FinishWave_FinishEvent: 结束事件波次
//     ///
//     /// 特点：
//     /// - 支持多轮技能选择（通过SetRepeatTime设置）
//     /// - 通过GameBlock系统等待UI响应
//     /// - 为单位添加选中的技能
//     /// </summary>
//     public class FsBattleWave_SkillSelection_Processor : FsBattleWave_Processor_Base
//     {
//         public override Type GetStartState(FsBattleLogic battle)
//         {
//             return typeof(FsBattleWave_WaitAllPlayer_State);
//         }

//         public override string GetProcessorName()
//         {
//             return "SkillSelection";
//         }

//         /// <summary>
//         /// 技能选择事件对应的GameBlock键名
//         /// </summary>
//         public const string EventBlockKey = "SkillSelectionBlock";

//         public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
//         {
//             var sl = new List<FsmState<FsBattleWave_StateManager>>();
//             var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this,battle);
//             var spawnSeller = new FsBattleWave_State_SkillSelection_SpawnSkillSeller(this,battle);
//             var moveTrans = new FsBattleWave_MoveTransition_State(this,battle);
//             var stop = new FsBattleWave_State_SkillSelection_Stop(this,battle);
//             var showUI = new FsBattleWave_State_SkillSelection_ShowUI(this, battle);

//             var itemList = BattleEventUtility.GetSkillSelectionLevelItems(EventData.EventId,EventData._RandSeed);
//             showUI.SetRepeatTime(itemList.SkillSelectionLevelItems.Count);


//             var resolve = new FsBattleWave_SkillSelection_Resolve_State(this,battle);
//             var end = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

//             waitAllUnit.SetNext(spawnSeller);
//             spawnSeller.SetNext(moveTrans);
//             moveTrans.SetNext(battle,stop,battle.P10DataService.GetBattleSetting().Skill_TransitionTime);
//             stop.SetNext(showUI);
//             // showUI.SetNext(resolve);
//             showUI.SetNext(resolve);

//             resolve.SetNext(end,battle.P10DataService.GetBattleSetting().Skill_HideDuration);

//             sl.Add(waitAllUnit);
//             sl.Add(spawnSeller);
//             sl.Add(moveTrans);
//             sl.Add(stop);
//             sl.Add(showUI);
//             sl.Add(resolve);
//             sl.Add(end);

//             return sl;
//         }
//     }

//     /// <summary>
//     /// 生成技能商人状态
//     ///
//     /// 进入时生成技能商人实体，使用"SkillSeller"视图模型
//     /// 使用FsBattleAlwaysTrueCondition条件，下一帧立即转换到下一个状态
//     /// </summary>
//     public class FsBattleWave_State_SkillSelection_SpawnSkillSeller : FsBattleWave_State
//     {
//         public FsBattleWave_State_SkillSelection_SpawnSkillSeller( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
//         {
//         }


//         /// <summary>
//         /// 设置下一个状态（使用AlwaysTrue条件，立即转换）
//         /// </summary>
//         public bool SetNext(FsBattleWave_State nextState)
//         {
//             AddCondition(new FsBattleAlwaysTrueCondition<FsBattleWave_State_SkillSelection_SpawnSkillSeller>(this), nextState);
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
//                     viewModel = "SkillSeller",
//                     showDuration = battle.P10DataService.GetBattleSetting().Skill_ShowDuration,
//                     hideDuration = battle.P10DataService.GetBattleSetting().Skill_HideDuration,
//                     ap = ap,
//                     useRollingOffset = true,
//                     RollingSpeed = battle.P10DataService.GetBattleSetting().Skill_TransitionTime,
//                     RollingTime = battle.P10DataService.GetBattleSetting().TransitionSceneMoveSpd_Default,
//                 };
//                 var unit = battle.AddEntity<FsBattleEventObjLogic>(BattleUnitTeam.None, FsEntityType.Scene, ap.Position, ap.Euler, itemBattleData );
//             }
//             return base.ProcessFrame(battle, cmd);
//         }

//     }

//     /// <summary>
//     /// 技能选择停顿状态
//     ///
//     /// 一个极短暂的中间状态，用于确保动画转换能够正常触发
//     /// （如果不加这个状态，动画播放转换可能会不生效）
//     /// </summary>
//     public class FsBattleWave_State_SkillSelection_Stop : FsBattleWave_State
//     {
//         /// <summary>
//         /// 设置下一个状态（使用0.05秒的短计时器）
//         /// </summary>
//         public void SetNext( FsBattleWave_State next)
//         {
//             AddCondition(new FsBattleTimerCondition<FsBattleWave_State_SkillSelection_Stop>(this,0.05f), next);
//         }
//         public FsBattleWave_State_SkillSelection_Stop( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
//         {
//         }
//     }

//     /// <summary>
//     /// 技能选择UI状态
//     ///
//     /// 继承自FsBattleWave_RepeatUIReply_State，支持多轮技能选择
//     /// 进入时发送GE_BattlePhase_WaveFunctionalStart(FsWavePhase.Event)事件
//     /// BeforePopGameBlock: 获取当前轮次的技能选项并发送GE_BattlePhase_SkillEvent事件
//     /// AfterResponse: 处理玩家响应，为单位添加选中的技能
//     /// </summary>
//     public class FsBattleWave_State_SkillSelection_ShowUI : FsBattleWave_RepeatUIReply_State
//     {
//         public FsBattleWave_State_SkillSelection_ShowUI( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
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
//         /// 在弹出GameBlock前调用，获取当前轮次技能选项并发送事件
//         /// </summary>
//         protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
//         {
//             var EventData = Owner.Processor.EventData;
//             if ( EventData == null )
//             {
//                 FsDebug.LogError(" Processor Cannot FireCustomGameBlockEvent when EventData is null");
//                 return false;
//             }
//             var itemList = BattleEventUtility.GetSkillSelectionLevelItems(EventData.EventId,EventData._RandSeed);

//             if ( itemList.SkillSelectionLevelItems.Count <= index)
//             {
//                 FsDebug.LogError($"SkillSelectionLevelItems Index {index} Out of Range");
//                 return false;
//             }
//             var skillItems = itemList.SkillSelectionLevelItems[index];

//             // UnityEngine.Debug.Log($"RandomSeed {EventData.RandSeed} SkillSelectionLevelItems Index {index} {string.Join(",",skillItems)}");

//             List<BattleSkillSelectionItem> skillSelItems = P10Ext.GetSkillSelectionItemByLevel(battle,skillItems,EventData._RandSeed * (index * 7 +11) , false);
//             // UnityEngine.Debug.Log($"SkillSelectionItems Index {index} {string.Join(",",skillSelItems)}");

//             if ( skillSelItems.Count <= 0 ) // 没有选择任何技能
//             {
//                 FsDebug.LogError($"SkillSelectionItems Index {index} No Skill Selected");
//                 // 进入下一pa
//                 NextState();
//                 return false;
//             }

//             List<IWeightIdItem> weightItems = new List<IWeightIdItem>(skillSelItems);
//             BattleEventUtility.UpdateEventResultCache(EventData.MapLevelId.Value, EventData.EventId.Value, weightItems);

//             var arg = GameEvent.Create<GE_BattlePhase_SkillEvent>(battle.GetCurrentCmd());
//             arg.skillSelectionItems = skillSelItems.ToArray();
//             arg.eventId = EventData.EventId.Value;
//             arg.mapId = EventData.MapLevelId.Value;
//             arg.RaiseToBattle(battle);
//             arg.Recycle();

//             return base.BeforePopGameBlock(battle, cmd);
//         }

//         /// <summary>
//         /// 在UI响应后调用，为单位添加选中的技能
//         /// </summary>
//         protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
//         {
//             base.AfterResponse(battle, cmd);
//             var returnCode = cmd.BlockReturn;
//             var EventData = Owner.Processor.EventData;
//             var map = EventData.MapLevelId;
//             var eventID = EventData.EventId;

//             BattleEventUtility.TryGetEventResultFromCache(map.Value, eventID.Value, out List<IWeightIdItem> items);

//             var selectedItem = (BattleSkillSelectionItem)items[returnCode%100];

//             // DealAddSkill(battle, selectedItem.Id);
//             DealAddSkill(battle, selectedItem);

//             var arg = GameEvent.Create<GE_BattlePhase_SkillEventResolve>(battle.GetCurrentCmd());
//             arg.eventId = EventData.EventId.Value;
//             arg.mapId = EventData.MapLevelId.Value;
//             arg.skillSelectionKey = selectedItem.SkillSelectionKey;
//             arg.characterId = selectedItem.characterId;
//             arg.unit = battle.EntityService.FindUnitByCharacterId(selectedItem.characterId);
//             arg.RaiseToBattle(battle);
//             arg.Recycle();

//         }

//         /// <summary>
//         /// 为指定单位添加技能选择
//         /// </summary>
//         public void DealAddSkill( FsBattleLogic battle, BattleSkillSelectionItem item )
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

//             battle.AddSelectedSkill(item.SkillSelectionKey);
//         }

//     }



// }