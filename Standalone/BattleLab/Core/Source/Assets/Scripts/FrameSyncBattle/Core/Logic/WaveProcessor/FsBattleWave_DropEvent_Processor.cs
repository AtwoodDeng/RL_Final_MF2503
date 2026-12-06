// using System;
// using System.Collections.Generic;
// using System.Linq;
// using Game.Hotfix;
// using GameFramework;
// using GameFramework.Fsm;
// using Spine;
// using UnityEngine;


// namespace FrameSyncBattle
// {
//     /// <summary>
//     /// 掉落事件Processor
//     ///
//     /// 管理掉落物品事件的完整生命周期
//     ///
//     /// 状态转换流程：
//     /// WaitAllPlayer_State → SpawnDropItem_State → MoveTransition_State
//     ///     → DropEvent_ShowDropItem_State → DropEvent_GetDropItem_State
//     ///     → FinishWave_FinishEvent_State
//     ///
//     /// 说明：
//     /// - WaitAllPlayer: 等待所有玩家单位就绪
//     /// - SpawnDropItem: 生成掉落物品实体
//     /// - MoveTransition: 场景过渡动画
//     /// - DropEvent_ShowDropItem: 显示掉落物品UI
//     /// - DropEvent_GetDropItem: 收集掉落物品
//     /// - FinishWave_FinishEvent: 结束事件波次
//     /// </summary>
//     public class FsBattleWave_DropEvent_Processor : FsBattleWave_Processor_Base
//     {
//         public override Type GetStartState(FsBattleLogic battle)
//         {
//             return typeof(FsBattleWave_WaitAllPlayer_State);
//         }

//         public override string GetProcessorName()
//         {
//             return "DropEvent";
//         }

//         override public FsWavePhase GetCurrentPhase()
//         {
//             if ( fsmManager.Fsm.CurrentState is FsBattleWave_DropEvent_ShowDropItem_State or FsBattleWave_DropEvent_GetDropItem_State )
//             {
//                 return FsWavePhase.Event;
//             }
            
//             return base.GetCurrentPhase();
//         }

//         public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
//         {
//             var sl = new List<FsmState<FsBattleWave_StateManager>>();
//             var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this,battle);
//             var dropItem = new FsBattleWave_SpawnDropItem_State(this,battle);
//             var moveTrans = new FsBattleWave_MoveTransition_State(this,battle);
//             var showDropItem = new FsBattleWave_DropEvent_ShowDropItem_State(this, battle);
//             var getDropItem = new FsBattleWave_DropEvent_GetDropItem_State(this, battle);
//             var finishEvent = new FsBattleWave_FinishWave_FinishEvent_State(this,battle);

//             // waitAllUnit.next = moveTrans;
//             // moveTrans.next = waitUIReply;
//             waitAllUnit.SetNext(dropItem);
//             dropItem.SetNext(moveTrans);
//             moveTrans.SetNext(battle , showDropItem, battle.P10DataService.GetBattleSetting().DropItem_TransitionTime, battle.P10DataService.GetBattleSetting().TransitionSceneMoveSpd_Default);
//             showDropItem.SetNext( getDropItem, battle.P10DataService.GetBattleSetting().DropItem_ShowDuration);
//             getDropItem.SetNext(finishEvent, battle.P10DataService.GetBattleSetting().DropItem_FlyDuration );

//             sl.Add(waitAllUnit);
//             sl.Add(dropItem);
//             sl.Add(moveTrans);
//             sl.Add(showDropItem);
//             sl.Add(getDropItem);
//             sl.Add(finishEvent);
//             return sl;
//         }

//     }


    
//     /// <summary>
//     /// 生成掉落物品状态
//     ///
//     /// 进入时根据EventData生成本次掉落事件的物品实体
//     /// 使用FsBattleAlwaysTrueCondition条件，下一帧立即转换到下一个状态
//     /// 同时将掉落物品缓存到BattleEventUtility和battle中
//     /// </summary>
//     public class FsBattleWave_SpawnDropItem_State : FsBattleWave_State
//     {
//         public FsBattleWave_SpawnDropItem_State( IFsBattleWaveProcessor processor , FsBattleLogic battle ) : base( processor , battle )
//         {
//         }

//         /// <summary>
//         /// 设置下一个状态（使用AlwaysTrue条件，立即转换）
//         /// </summary>
//         public bool SetNext(FsBattleWave_State nextState)
//         {
//             AddCondition(new FsBattleAlwaysTrueCondition<FsBattleWave_SpawnDropItem_State>(this), nextState);
//             return true;
//         }

//         bool isSpawn = false;

//         protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
//         {
//             // isSpawn = false;

//             // if ( !isSpawn )
//             {
//                 if ( Owner.Processor.EventData != null )
//                 {
//                     var eventID = Owner.Processor.EventData.EventId;
//                     var type = BattleEventUtility.GetWaveEventType(eventID);
//                     if ( type == BattleWaveEventType.Drop )
//                     {
//                         var items = BattleEventUtility.GetDropResultItems(eventID.Value);

//                         SaveDropItem(battle, items);
//                         // 用新的API检查
//                         SpawnDropItem(battle, items);
//                         isSpawn = true;
//                     }
//                 }
//             }

//             base.OnEnter(fsm);
//         }
//         public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
//         {


//             return base.ProcessFrame(battle, cmd);
//         }

//         /// <summary>
//         /// 保存掉落物品到缓存和战斗数据
//         ///
//         /// 将掉落物品保存到BattleEventUtility的事件结果缓存中
//         /// 同时添加到battle的DropItems列表中
//         /// </summary>
//         private void SaveDropItem( FsBattleLogic battle, List<DropRuleItem> items )
//         {
//             // Save drop item to cache
//             var mapID = Owner.Processor.EventData.MapLevelId;
//             var eventID = Owner.Processor.EventData.EventId;
//             List<IWeightIdItem> weightItems = new List<IWeightIdItem>(items);
//             BattleEventUtility.UpdateEventResultCache(mapID.Value, eventID.Value, weightItems);

//             // save drop item to battle
//             battle.AddDropItem(items);

//         }


//         /// <summary>
//         /// 生成掉落物品实体
//         ///
//         /// 根据items列表在指定位置生成物品实体
//         /// 物品从屏幕外右侧生成（用于入场动画）
//         /// 生成完成后发送BattleHeadEventArgs事件通知UI
//         /// </summary>
//         /// <param name="battle">战斗逻辑实例</param>
//         /// <param name="items">掉落物品数据列表</param>
//         private void SpawnDropItem(FsBattleLogic battle,List<DropRuleItem> items)
//         {
//             var itemCount = items.Count;
//             for (int i = 0; i < itemCount; i++)
//             {
//                 var itemData = items[i];
//                 var posID = new BattlePositionID(BattlePositionRow.Front, i+1);
//                 var ap = battle.DataService.GetItemIndexPoint(posID);
//                 var position = ap.Position;
//                 var transTime = battle.P10DataService.GetBattleSetting().DropItem_TransitionTime;
//                 var transSpeed = battle.P10DataService.GetBattleSetting().TransitionSceneMoveSpd_Default;
//                 position += Vector3.right * transTime * transSpeed;

//                 var imgName = DataUtility.GetCfg.ItemsData.GetImgName(itemData.Id);
//                 var itemBattleData = new FsBattleItemData
//                 {
//                     ItemSprite = SpriteUtility.GetSprite(imgName),
//                     ItemId = itemData.Id,
//                     ItemCount = itemData.Count,
//                     showDuration = battle.P10DataService.GetBattleSetting().ItemShowDuration,
//                     hideDuration = battle.P10DataService.GetBattleSetting().ItemHideDuration,
//                 };
//                 var unit = battle.AddEntity<FsBattleItemLogic>(BattleUnitTeam.None, FsEntityType.Scene, position, ap.Euler, itemBattleData );
//                 // unit.SetCustomData("InitPosId",itemData.positionID);
//             }
//         }
//     }
    
//     /// <summary>
//     /// 显示掉落物品状态
//     ///
//     /// 进入时发送GE_BattlePhase_WaveFunctionalStart(FsWavePhase.Event)事件
//     /// 等待duration时间后进入收集物品状态
//     /// </summary>
//     public class FsBattleWave_DropEvent_ShowDropItem_State : FsBattleWave_State
//     {
//         public FsBattleWave_DropEvent_ShowDropItem_State(FsBattleWave_Processor_Base processor, FsBattleLogic battle) : base(processor, battle)
//         {
//         }

//         /// <summary>
//         /// 设置下一个状态和等待时间
//         /// </summary>
//         /// <param name="nextState">等待结束后切换到的状态</param>
//         /// <param name="duration">等待时长（秒）</param>
//         public bool SetNext(FsBattleWave_State nextState , float duration )
//         {
//             AddCondition(new FsBattleTimerCondition<FsBattleWave_DropEvent_ShowDropItem_State>(this,duration), nextState);
//             return true;
//         }

//         protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
//         {
//             base.OnEnter(fsm);

//             var evt = GameEvent.Create<GE_BattlePhase_WaveFunctionalStart>(battle.GetCurrentCmd());
//             evt.phase = FsWavePhase.Event;
//             evt.RaiseToBattle(battle);
//             evt.Recycle();

//         }

//     }


    
//     /// <summary>
//     /// 收集掉落物品状态
//     ///
//     /// 进入时发送GE_BattlePhase_DropItemCollect事件，通知UI开始收集掉落物品动画
//     /// 从事件缓存中获取掉落物品数据，传递给UI进行动画展示
//     /// 等待duration时间后进入结束状态
//     /// </summary>
//     public class FsBattleWave_DropEvent_GetDropItem_State : FsBattleWave_State
//     {
//         public FsBattleWave_DropEvent_GetDropItem_State(FsBattleWave_Processor_Base processor, FsBattleLogic battle) : base(processor, battle)
//         {

//         }

//         /// <summary>
//         /// 设置下一个状态和等待时间
//         /// </summary>
//         /// <param name="nextState">等待结束后切换到的状态</param>
//         /// <param name="duration">等待时长（秒）</param>
//         public bool SetNext(FsBattleWave_State nextState , float duration )
//         {
//             AddCondition(new FsBattleTimerCondition<FsBattleWave_DropEvent_GetDropItem_State>(this,duration), nextState);
//             return true;
//         }


//         protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
//         {
//             base.OnEnter(fsm);

//             var evt = GameEvent.Create<GE_BattlePhase_DropItemCollect>(battle.GetCurrentCmd());
//             evt.Duration = battle.P10DataService.GetBattleSetting().DropItem_FlyDuration;
//             evt.DropItems = new List<DropRuleItem>();
//             evt.DropItemLogics = new List<FsBattleItemLogic>();

//             var mapID = Owner.Processor.EventData.MapLevelId;
//             var eventID = Owner.Processor.EventData.EventId;
//             List<IWeightIdItem> weightItems = new List<IWeightIdItem>();
//             bool hasItem = BattleEventUtility.TryGetEventResultFromCache(mapID.Value, eventID.Value, out weightItems);

//             if ( hasItem )
//             {
//                 var items = weightItems.Cast<DropRuleItem>().ToList();
//                 evt.DropItems.AddRange(items);
//             }

//             var itemLogics = new List<FsBattleItemLogic>();
//             battle.EntityService.CollectItems(itemLogics);
//             evt.DropItemLogics.AddRange(itemLogics);

//             evt.RaiseToBattle(battle);
//             evt.Recycle();

//         }

//     }




// }