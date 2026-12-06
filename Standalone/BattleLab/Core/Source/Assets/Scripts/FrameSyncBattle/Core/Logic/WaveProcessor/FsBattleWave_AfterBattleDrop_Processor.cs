using System;
using System.Collections.Generic;
using GameFramework.Fsm;
using UnityEngine;
using Game.Hotfix;
using System.Linq;

namespace FrameSyncBattle
{
    /// <summary>
    /// 战后掉落 Processor
    ///
    /// 在 Fight 结束后展示 GetRewards / GetBossRewards 奖励掉落
    ///
    /// 状态转换流程：
    /// WaitAllPlayer_State → SpawnItem_State → ShowRewards_State → Collect_State → FinishWave_FinishEvent_State
    ///
    /// 说明：
    /// - 无 MoveTransition：物品直接出现在战场指定位置
    /// - 普通物品显示实际图标，Boss 物品显示稀有度占位图
    /// - Boss 物品仅当 BattleType == ChallengeBattle(2) 时存在
    /// - 无掉落短路：SpawnItem 阶段确认本次没有任何物品生成时，把 ShowRewards / Collect 的
    ///   等待时长置 0（见 SetHasDropItems）。物品在生成时就已经入账，Collect 只驱动飞入动画，
    ///   空列表时这两段是纯空转；短路后两个状态各占 1 逻辑帧，保留事件但不空等。
    /// </summary>
    public class FsBattleWave_AfterBattleDrop_Processor : FsBattleWave_Processor_Base
    {
        /// <summary>
        /// 本次战后掉落波是否真的生成了物品（由 SpawnItem_State 在生成阶段写入）
        /// </summary>
        public bool HasDropItems { get; private set; }

        /// <summary>
        /// ShowRewards 的展示等待条件（持有引用，供无掉落时把 duration 置 0 短路）
        /// </summary>
        private FsBattleTimerCondition<FsBattleWave_AfterBattleDrop_ShowRewards_State> m_ShowRewardsTimer;

        /// <summary>
        /// Collect 的飞入等待条件（持有引用，供无掉落时把 duration 置 0 短路）
        /// </summary>
        private FsBattleTimerCondition<FsBattleWave_AfterBattleDrop_Collect_State> m_CollectTimer;

        /// <summary>
        /// SpawnItem 阶段回填"本次是否有物品生成"。
        ///
        /// 无物品时把 ShowRewards / Collect 的定时条件时长置 0：
        /// duration 是 FsBattleTimerCondition 的公开字段，且转移条件挂在各自状态上，
        /// 在 SpawnItem 阶段改写后，ShowRewards/Collect 进入后的第一帧即满足 innerTimer(≈0.067) >= 0，
        /// 因此两个状态只各花 1 逻辑帧（不再等待 DropItem_ShowDuration + DropItem_FlyDuration）。
        ///
        /// 注意：这里只短路"等待"，不跳过状态本身 —— ShowRewards 的
        /// GE_BattlePhase_WaveFunctionalStart(Event) 与 Collect 的 GE_BattlePhase_DropItemCollect
        /// 仍会照常广播（空列表），保持与有掉落时的事件序列一致。
        /// </summary>
        public void SetHasDropItems(bool hasDropItems)
        {
            HasDropItems = hasDropItems;
            if (hasDropItems)
                return;

            if (m_ShowRewardsTimer != null)
                m_ShowRewardsTimer.duration = 0f;
            if (m_CollectTimer != null)
                m_CollectTimer.duration = 0f;

        }

        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_WaitAllPlayer_State);
        }

        public override string GetProcessorName()
        {
            return "AfterBattleDrop";
        }

        override public FsWavePhase GetCurrentPhase()
        {
            if ( fsmManager.Fsm.CurrentState is FsBattleWave_AfterBattleDrop_ShowRewards_State
              or FsBattleWave_AfterBattleDrop_Collect_State )
            {
                return FsWavePhase.Event;
            }
            return base.GetCurrentPhase();
        }

        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();
            var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this, battle);
            var spawnItem = new FsBattleWave_AfterBattleDrop_SpawnItem_State(this, battle);
            var showRewards = new FsBattleWave_AfterBattleDrop_ShowRewards_State(this, battle);
            var collect = new FsBattleWave_AfterBattleDrop_Collect_State(this, battle);
            var finishEvent = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

            var setting = battle.P10DataService.GetBattleSetting();

            waitAllUnit.SetNext(spawnItem);
            spawnItem.SetNext(showRewards);

            // 条件对象在 Processor 初始化时就建好，时长是"构造时快照"：
            // 这里保留引用，SpawnItem 阶段若无物品生成则由 SetHasDropItems 把 duration 置 0 短路等待。
            m_ShowRewardsTimer = new FsBattleTimerCondition<FsBattleWave_AfterBattleDrop_ShowRewards_State>(
                showRewards, setting.DropItem_ShowDuration);
            m_CollectTimer = new FsBattleTimerCondition<FsBattleWave_AfterBattleDrop_Collect_State>(
                collect, setting.DropItem_FlyDuration);

            showRewards.SetNext(collect, m_ShowRewardsTimer);
            collect.SetNext(finishEvent, m_CollectTimer);

            sl.Add(waitAllUnit);
            sl.Add(spawnItem);
            sl.Add(showRewards);
            sl.Add(collect);
            sl.Add(finishEvent);
            return sl;
        }
    }

    /// <summary>
    /// 生成战后掉落物品状态
    ///
    /// 从 DRMapLevel.Rewards / BossRewards 解析物品
    /// 直接生成在战场指定位置（无滚动入场）
    /// Boss 物品使用品质背景图作为占位
    /// </summary>
    public class FsBattleWave_AfterBattleDrop_SpawnItem_State : FsBattleWave_State
    {
        public FsBattleWave_AfterBattleDrop_SpawnItem_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle) { }

        bool isSpawn = false;

        public bool SetNext(FsBattleWave_State nextState)
        {
            AddCondition(new FsBattleAlwaysTrueCondition<FsBattleWave_AfterBattleDrop_SpawnItem_State>(this), nextState);
            return true;
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);
            if (isSpawn) return;
            isSpawn = true;

            var waveData = Owner.Processor.Data as WaveData_AfterBattleDrop;
            var dropProcessor = Owner.Processor as FsBattleWave_AfterBattleDrop_Processor;
            if (waveData == null)
            {
                Debug.LogError("[AfterBattleDrop] WaveData is not WaveData_AfterBattleDrop");
                // 数据异常时按"无掉落"处理，避免后续两个展示状态空等
                dropProcessor?.SetHasDropItems(false);
                return;
            }

            var mapLevelId = waveData.MapLevelId.Value;
            var battleType = waveData._BattleType;
            var randomSeed = waveData.RandSeed;

            // 1. 普通奖励：唯一来源是 P10BattleEventFightData.Rewards
            //    （MapLevel.Rewards 回退已废弃并将删除列，见 Docs/leveldesign/MapLevel删列改造清单.md §6.2）
            var fightData = battle.DataService.GetBattleEventFightData(waveData.EventIndex);
            if (fightData == null)
            {
                // 按"无掉落"处理：不产出任何物品，也不改结算文本
                Debug.LogWarning($"[AfterBattleDrop] 找不到 P10BattleEventFight 配置，本波按无掉落处理：MapLevelId={mapLevelId}, EventIndex={waveData.EventIndex.Value}");
                dropProcessor?.SetHasDropItems(false);
                return;
            }


            LegacyRewardEvidence.Record(battle,waveData,waveData.EventIndex.Value,1);
            var rewardsStr = fightData.Rewards;
            var config = new FsBattleDropSpawnConfig { IsBoss = false };
            var resultDesc = !string.IsNullOrEmpty(fightData.ResultDesc) ? fightData.ResultDesc : Cfg.Ins.Battle.BattleText.DefalutItemTips;
            var normalInfo = new P10EventInfo { Key = fightData.Key, Title = fightData.EventTitle, Desc = resultDesc, Icon = fightData.EventIcon };
            var normalResult = P10Ext.ApplyAndSpawnDropItems(battle, rewardsStr, randomSeed, normalInfo, config);
            bool resultDescShown = normalResult.Items.Count > 0;
            int bossItemCount = 0;

            // 2. Boss 奖励（仅 ChallengeBattle）
            if (battleType == MapLevelBattleType.ChallengeBattle)
            {
                var bossRewardsStr = fightData.BossRewards;
                var bossConfig = new FsBattleDropSpawnConfig { IsBoss = true };
                var bossInfo = new P10EventInfo { Key = fightData.Key, Title = fightData.EventTitle, Desc = resultDescShown ? string.Empty : resultDesc, Icon = fightData.EventIcon };
                var bossResult = P10Ext.ApplyAndSpawnDropItems(battle, bossRewardsStr, randomSeed, bossInfo, bossConfig);
                bossItemCount = bossResult.Items.Count;
                if (bossItemCount > 0) resultDescShown = true;

                // Boss 物品需要额外 addHiddenItem
                foreach (var item in bossResult.Items)
                {
                    battle.AddHiddenItem(item.itemId, item.count);
                }
            }

            // 3. 回填"本次是否有物品生成"：无物品时把 ShowRewards/Collect 的等待时长置 0 短路空等。
            //    必须在生成之后、且只看 normal + boss 的合计（Boss 隐藏物品同样会展示与飞入）。
            //    ResultDesc 的展示走 GE_BattlePhase_P10EventShowInfo（聊天流，UI 自行计时），不受短路影响。
            int totalItemCount = normalResult.Items.Count + bossItemCount;
            dropProcessor?.SetHasDropItems(totalItemCount > 0);

            // 没有任何物品奖励时，也要保证 P10 Fight 的 ResultDesc 能作为结算文本显示。
            if (!resultDescShown && !string.IsNullOrEmpty(fightData.ResultDesc))
            {
                var evt = GameEvent.Create<GE_BattlePhase_P10EventShowInfo>(battle.GetCurrentCmd());
                evt.EventTitle = fightData.EventTitle;
                evt.EventDesc = fightData.ResultDesc;
                evt.EventIcon = fightData.EventIcon;
                evt.Rarity = (int)fightData.Rarity;
                evt.MechanismType = P10BattleEventMechanismType.Battle;
                evt.RaiseToBattle(battle);
                evt.Recycle();
            }
        }

        /*
        private void SpawnItems(FsBattleLogic battle, List<FsBattleItem> normalItems, List<FsBattleItem> bossItems)
        {
            var setting = battle.P10DataService.GetBattleSetting();
            int index = 0;

            foreach (var item in normalItems)
            {
                index++;
                SpawnOneItem(battle, item, index, isBoss: false, setting);
            }

            foreach (var item in bossItems)
            {
                index++;
                SpawnOneItem(battle, item, index, isBoss: true, setting);
            }
        }

        private void SpawnOneItem(FsBattleLogic battle, FsBattleItem item, int posIndex, bool isBoss,
            P10BattleSetting setting)
        {
            var posID = new BattlePositionID(BattlePositionRow.Front, posIndex);
            var ap = battle.DataService.GetItemIndexPoint(posID);
            var position = ap.Position;
            var euler = ap.Euler;

            Sprite itemSprite;
            if (isBoss)
            {
                var quaBgName = DataUtility.GetCfg.ItemsData.GetHiddenImg(item.itemId);
                itemSprite = SpriteUtility.GetSprite(quaBgName);
            }
            else
            {
                var imgName = DataUtility.GetCfg.ItemsData.GetImgName(item.itemId);
                itemSprite = SpriteUtility.GetSprite(imgName);
            }

            var itemBattleData = new FsBattleItemData
            {
                ItemSprite = itemSprite,
                ItemId = item.itemId,
                ItemCount = item.count,
                showDuration = setting.ItemShowDuration,
                hideDuration = setting.ItemHideDuration,
                isHidden = isBoss,
            };

            battle.AddEntity<FsBattleItemLogic>(BattleUnitTeam.None, FsEntityType.Scene,
                position, euler, itemBattleData);
        }
        */
    }

    /// <summary>
    /// 显示战后掉落奖励状态
    /// 发送 WaveFunctionalStart 事件，等待展示时长
    /// </summary>
    public class FsBattleWave_AfterBattleDrop_ShowRewards_State : FsBattleWave_State
    {
        public FsBattleWave_AfterBattleDrop_ShowRewards_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle) { }

        public bool SetNext(FsBattleWave_State nextState, float duration)
        {
            return SetNext(nextState, new FsBattleTimerCondition<FsBattleWave_AfterBattleDrop_ShowRewards_State>(this, duration));
        }

        /// <summary>
        /// 用外部持有的定时条件设置下一状态。
        /// 供 Processor 在无掉落时改写 condition.duration 来短路等待（条件对象必须与状态成对，故由外部构造）。
        /// </summary>
        public bool SetNext(FsBattleWave_State nextState, FsBattleTimerCondition<FsBattleWave_AfterBattleDrop_ShowRewards_State> condition)
        {
            AddCondition(condition, nextState);
            return true;
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);
            var evt = GameEvent.Create<GE_BattlePhase_WaveFunctionalStart>(battle.GetCurrentCmd());
            evt.phase = FsWavePhase.Event;
            evt.RaiseToBattle(battle);
            evt.Recycle();
        }
    }

    /// <summary>
    /// 收集战后掉落物品状态
    /// 发送 DropItemCollect 事件触发飞入动画
    /// </summary>
    public class FsBattleWave_AfterBattleDrop_Collect_State : FsBattleWave_State
    {
        public FsBattleWave_AfterBattleDrop_Collect_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle) { }

        public bool SetNext(FsBattleWave_State nextState, float duration)
        {
            return SetNext(nextState, new FsBattleTimerCondition<FsBattleWave_AfterBattleDrop_Collect_State>(this, duration));
        }

        /// <summary>
        /// 用外部持有的定时条件设置下一状态（无掉落时由 Processor 改写 duration 短路等待）
        /// </summary>
        public bool SetNext(FsBattleWave_State nextState, FsBattleTimerCondition<FsBattleWave_AfterBattleDrop_Collect_State> condition)
        {
            AddCondition(condition, nextState);
            return true;
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);

            var evt = GameEvent.Create<GE_BattlePhase_DropItemCollect>(battle.GetCurrentCmd());
            evt.Duration = battle.P10DataService.GetBattleSetting().DropItem_FlyDuration;
            evt.DropItems = new List<DropRuleItem>();
            evt.DropItemLogics = new List<FsBattleItemLogic>();

            var itemLogics = new List<FsBattleItemLogic>();
            battle.EntityService.CollectItems(itemLogics);
            evt.DropItemLogics.AddRange(itemLogics);

            evt.RaiseToBattle(battle);
            evt.Recycle();
        }
    }



    
    public partial class FsBattleLogic
    {

        FsBattleItemConfig dropItemConfig = new FsBattleItemConfig();
        FsBattleItemConfig hiddenItemConfig = new FsBattleItemConfig();

        public void AddDropItem(int itemID, int itemCount)
        {
            dropItemConfig.AddItem(new FsBattleItem(itemID, itemCount));
        }

        public void AddDropItem( List<DropRuleItem> items)
        {
            var itemCount = items.Count;
            for (int i = 0; i < itemCount; i++)
            {
                var itemData = items[i];
                AddDropItem(itemData.Id, itemData.Count);
            }
        }
        
        public FsBattleItemConfig GetDropItems()
        {
            return dropItemConfig;
        }

        public void AddHiddenItem(int itemID, int itemCount)
        {
            hiddenItemConfig.AddItem(new FsBattleItem(itemID, itemCount));
        }

        public void AddHiddenItem( List<DropRuleItem> items)
        {
            var itemCount = items.Count;
            for (int i = 0; i < itemCount; i++)
            {
                var itemData = items[i];
                AddHiddenItem(itemData.Id, itemData.Count);
            }
        }


        public FsBattleItemConfig GetHiddenItems()
        {
            return hiddenItemConfig;
        }

    } 
}