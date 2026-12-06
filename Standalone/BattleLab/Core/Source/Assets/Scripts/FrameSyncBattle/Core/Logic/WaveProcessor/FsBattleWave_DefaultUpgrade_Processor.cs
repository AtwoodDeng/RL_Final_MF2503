using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework.Fsm;
using Spine;
using UnityEngine;


namespace FrameSyncBattle
{
    public class FsBattleWave_DefaultUpgrade_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_WaitAllPlayer_State);
        }

        public override string GetProcessorName()
        {
            return "DefaultUpgrade";
        }

        override public FsWavePhase GetCurrentPhase()
        {
            return FsWavePhase.Event;
        }

        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();
            var randomSeed = GetWaveRandomSeed();

            // WaitAllPlayer
            var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this, battle);

            // TitleDisplay -> TitleDisplayClose
            var titleDisplay = new FsBattleWave_TitleDisplay_State(this, battle);
            var titleDisplayClose = new FsBattleWave_TitleDisplayClose_State(this, battle);

            // 选择稀有度用于 TitleDisplay 展示
            var rarity = P10Ext.SelectUpgradeRarity(battle, isDefaultUpgrade: true, randomSeed);
            var baseRarity = P10Ext.GetBaseRarity(battle, isDefaultUpgrade: true);
            if (baseRarity > rarity)
                rarity = baseRarity;

            // 升级模式按战斗类型分流：ChallengeBattle 用 ChallengeDefaultUpgradeMode（默认 None），其余用 DefaultUpgradeMode
            // 提前到标题设置之前解析：TitleDisplay 标题按升级模式取值
            var setting = battle.P10DataService.GetBattleSetting();
            var battleType = P10Ext.GetBattleType(battle);
            var upgradeMode = setting.ResolveDefaultUpgradeMode(battleType);

            // 标题文案：按 P10UpgradeMode 取值（含挑战关分流），空则回退 UpgradeName
            titleDisplay.SetData(rarity, P10Ext.GetUpgradeModeTitle(upgradeMode), "");

            // ClickUpgrade state
            var clickUpgrade = new FsBattleWave_ClickUpgradeState(this, battle);
            clickUpgrade.SetIsDefautUpgrade(true);

            // UpgradeSelection state（按统一升级模式路由：Skill=技能 / Class=体系 / Mixed=混池 /
            // SkillUnlock=技能解锁（仅 SkillLogicType==1、遵循英雄选择、无视稀有度）/
            // CharacterUpgrade=角色升级（仅 SkillLogicType==1 或 ==2、遵循英雄选择、无视稀有度）/
            // AutoGenSkill=PMO 自动生成技能（只出自动生成卡，英雄独立规划））
            FsBattleWave_WaitUIReply_State upgradeSelection;
            switch (upgradeMode)
            {
                case P10UpgradeMode.Class:
                    upgradeSelection = new FsBattleWave_ClassUpgrade_State(this, battle);
                    break;
                case P10UpgradeMode.Job:
                    upgradeSelection = new FsBattleWave_JobUpgrade_State(this, battle);
                    break;
                case P10UpgradeMode.Mixed:
                    upgradeSelection = new FsBattleWave_UpgradeMixed_State(this, battle);
                    break;
                case P10UpgradeMode.SkillUnlock:
                    upgradeSelection = new FsBattleWave_UpgradeSkillSelectionOnly_State(
                        this, battle, P10SkillSelectionPool.BaseSkillOnly, ignoreRarity: true, upgradeMode: upgradeMode);
                    break;
                case P10UpgradeMode.CharacterUpgrade:
                    // 角色升级：仅 SkillLogicType==1 或 ==2（解锁卡 + 核心卡）、遵循英雄选择、无视稀有度
                    upgradeSelection = new FsBattleWave_UpgradeSkillSelectionOnly_State(
                        this, battle, P10SkillSelectionPool.SkillAndCoreOnly, ignoreRarity: true, upgradeMode: upgradeMode);
                    break;
                case P10UpgradeMode.AutoGenSkill:
                    // 只出 PMO 自动生成卡（与技能池是否有合法牌无关）
                    upgradeSelection = new FsBattleWave_UpgradeSkillSelectionOnly_State(
                        this, battle, forceAutoGenOnly: true, upgradeMode: upgradeMode);
                    break;
                default: // Skill（None 不应进本处理器；异常值兜底为技能三选一）
                    upgradeSelection = new FsBattleWave_UpgradeSkillSelectionOnly_State(
                        this, battle, applyAutoGenAppearRate: true, upgradeMode: upgradeMode);
                    break;
            }
            var skillResolve = new FsBattleWave_SkillSelection_Resolve_State(this, battle);


            // Finish state
            var finishWave = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

            // State transitions
            waitAllUnit.SetNext(titleDisplay);
            titleDisplay.SetNext(upgradeSelection);
            upgradeSelection.SetNext(titleDisplayClose);
            titleDisplayClose.SetNext(skillResolve);
            skillResolve.SetNext(finishWave, 0 );


            // Add all states
            sl.Add(waitAllUnit);
            sl.Add(titleDisplay);
            sl.Add(titleDisplayClose);
            sl.Add(clickUpgrade);
            sl.Add(upgradeSelection);
            sl.Add(skillResolve);
            sl.Add(finishWave);

            return sl;
        }

        // /// <summary>
        // /// Get SkillSelection state for upgrade type routing
        // /// </summary>
        // public FsBattleWave_State GetSkillSelectionState()
        // {
        //     return FindState(typeof(FsBattleWave_UpgradeSkillSelectionOnly_State));
        // }

        // /// <summary>
        // /// Get BuffSelection state for upgrade type routing
        // /// </summary>
        // public FsBattleWave_State GetBuffSelectionState()
        // {
        //     return FindState(typeof(FsBattleWave_UpgradeBuff_State));
        // }

        // /// <summary>
        // /// Get Adventure state for upgrade type routing
        // /// </summary>
        // public FsBattleWave_State GetAdventureState()
        // {
        //     return FindState(typeof(FsBattleWave_UpgradeAdventure_State));
        // }

        // /// <summary>
        // /// Get Mining state for upgrade type routing
        // /// </summary>
        // public FsBattleWave_State GetMiningState()
        // {
        //     return FindState(typeof(FsBattleWave_UpgradeMining_State));
        // }

        // /// <summary>
        // /// Get ItemDrop state for upgrade type routing
        // /// </summary>
        // public FsBattleWave_DropEvent_ShowDropItem_State GetItemDropState()
        // {
        //     return (FsBattleWave_DropEvent_ShowDropItem_State)FindState(typeof(FsBattleWave_DropEvent_ShowDropItem_State));
        // }

        // /// <summary>
        // /// Get Finish state for upgrade type routing
        // /// </summary>
        // public FsBattleWave_FinishWave_FinishEvent_State GetFinishState()
        // {
        //     return (FsBattleWave_FinishWave_FinishEvent_State)FindState(typeof(FsBattleWave_FinishWave_FinishEvent_State));
        // }

        // private FsBattleWave_State FindState(Type stateType)
        // {
        //     if (fsmManager == null || fsmManager.Fsm == null)
        //         return null;

        //     if ( fsmManager.Fsm.HasState(stateType) )
        //         return (FsBattleWave_State)fsmManager.Fsm.GetState(stateType);
        //     return null;
        // }

        override public string GetEventBlockKey()
        {
            // return current states event block key
            if ( fsmManager.Fsm.CurrentState is FsBattleWave_WaitUIReply_State state )
                return state.GetEventBlockKey();
            return "EventBlock";
        }
    }

    /// <summary>
    /// UpgradeSkillSelectionOnly State - 直接进入技能选择，不弹出稀有度确认界面
    /// BeforePopGameBlock 中先选择稀有度（复用 ClickUpgrade 逻辑），再初始化技能选项，最后统一发送 GE_BattlePhase_SkillEvent
    ///
    /// pool / ignoreRarity 支持升级模式扩展（Default 链路）：
    /// - All + false：现状技能三选一（模式 2 Skill）
    /// - BaseSkillOnly + true：技能解锁（模式 4 SkillUnlock，仅 SkillLogicType==1，遵循英雄选择，无视稀有度）
    /// - SkillAndCoreOnly + true：角色升级（模式 5 CharacterUpgrade，仅 SkillLogicType==1 或 ==2，遵循英雄选择，无视稀有度）
    /// - forceAutoGenOnly = true：只出 PMO 自动生成卡（模式 6 AutoGenSkill，英雄独立规划，与技能池无关）
    ///
    /// upgradeMode：由 processor 解析后传入，用于 ticket / lucky 的允许列表判定
    /// （见 P10Ext.IsTicketAllowedForUpgradeMode / IsLuckyUpgradeAllowedForUpgradeMode）。
    /// </summary>
    public class FsBattleWave_UpgradeSkillSelectionOnly_State : FsBattleWave_WaitUIReply_State
    {
        private readonly P10SkillSelectionPool m_Pool;
        private readonly bool m_IgnoreRarity;
        /// <summary>true = 只出 PMO 自动生成卡（不读技能池，英雄独立规划）</summary>
        private readonly bool m_ForceAutoGenOnly;
        /// <summary>true = 正常技能池按 AutoGenSkillAppearRate 概率替换为自动生成卡（仅「技能三选一」模式开启）</summary>
        private readonly bool m_ApplyAutoGenAppearRate;
        /// <summary>本次升级链路解析出的模式（ticket / lucky 忽略列表判定用；默认技能三选一）</summary>
        private readonly P10UpgradeMode m_UpgradeMode;

        /// <summary>本状态首次 pop 时解析出的基础稀有度；刷新重随复用它，避免品质跳变。</summary>
        private BattleRarity m_UsedRarity = BattleRarity.Common;
        /// <summary>本次 pop 是「刷新重随」：跳过稀有度解析，复用 <see cref="m_UsedRarity"/>。</summary>
        private bool m_SkipRarityResolve;

        public FsBattleWave_UpgradeSkillSelectionOnly_State(
            IFsBattleWaveProcessor processor,
            FsBattleLogic battle,
            P10SkillSelectionPool pool = P10SkillSelectionPool.All,
            bool ignoreRarity = false,
            bool forceAutoGenOnly = false,
            bool applyAutoGenAppearRate = false,
            P10UpgradeMode upgradeMode = P10UpgradeMode.Skill) : base(processor, battle)
        {
            m_Pool = pool;
            m_IgnoreRarity = ignoreRarity;
            m_ForceAutoGenOnly = forceAutoGenOnly;
            m_ApplyAutoGenAppearRate = applyAutoGenAppearRate;
            m_UpgradeMode = upgradeMode;
        }

        /// <summary>升级链路支持三选一刷新（消耗全局共享刷新次数池）。</summary>
        protected override bool SupportsRefresh { get { return true; } }

        /// <summary>
        /// 刷新重随：复用已解析的基础稀有度，只重摇幸运升级与候选。
        /// 注意这里**不**推进任何轮次/状态 —— 刷新是同一轮的重新抽取。
        /// </summary>
        protected override void OnRefreshReroll(FsBattleLogic battle, FsCmd cmd)
        {
            m_SkipRarityResolve = true;
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            // 刷新重随：同一轮内换种子重抽（候选与幸运都重算，稀有度仍取首轮结果，不重摇品质）。
            // TotalRefreshConsumed 是整场累计消耗数（只增不减），回放时由同一 BlockReturn 序列
            // （若干次 666 + 最终选择）重演出同一个值，因此实时/回放种子天然一致；
            // 为 0 时退化为原来的波次种子（旧回放逐位兼容）。
            var randomSeed = Owner.Processor.GetWaveRandomSeed();
            var refreshUsed = battle.GlobalDynamicService != null ? battle.GlobalDynamicService.GetTotalRefreshConsumed() : 0;
            if (refreshUsed != 0)
            {
                var refreshSeedOffset = battle.P10DataService != null ? battle.P10DataService.GetBattleSetting().RefreshRandSeedOffset : 0;
                randomSeed += refreshUsed * refreshSeedOffset;
            }

            // === 复用 FsBattleWave_ClickUpgradeState 的稀有度选择逻辑（步骤1-2，不发 UI 事件） ===

            BattleRarity rarity;
            if (m_SkipRarityResolve)
            {
                // 刷新重随：复用首轮已解析的基础品质，不重摇，也不覆盖升级缓存（避免品质跳变）
                rarity = m_UsedRarity;
                m_SkipRarityResolve = false;
            }
            else
            {
                // 1. 根据 P10BattleSetting.DefaultUpgradeRarityWeight 随机选取稀有度
                rarity = P10Ext.SelectUpgradeRarity(battle, isDefaultUpgrade: true, randomSeed);
                var baseRarity = P10Ext.GetBaseRarity(battle, isDefaultUpgrade: true);

                if (baseRarity > rarity)
                    rarity = baseRarity;

                m_UsedRarity = rarity;

                // 2. 通过 BattleEventUtility 缓存稀有度（不发送 ClickUpgrade UI 事件）
                BattleEventUtility.UpdateUpgradeSelectionCache(rarity: (int)rarity, upgradeType: (int)BattleUpgradeType.SkillSelection);
            }

            // === 初始化 SkillSelection 选项（复用 FsBattleWave_UpgradeSkillSelection_State 的逻辑） ===

            // 获取幸运升级选项（upgradeMode 命中忽略列表 → 全 0）
            var luckUpgrade = P10Ext.GetUpgradeOption(battle, rarity, randomSeed, m_UpgradeMode);

            List<BattleSkillSelectionItem> skillSelItems;
            if (m_ForceAutoGenOnly)
            {
                // 模式 6：只出自动生成卡（英雄独立规划；不读技能池，因此技能出完后仍能出卡）
                skillSelItems = P10Ext.GetAutoGenSelectionItemsByRarity(
                    battle, (int)rarity, randomSeed, luckUpgrade.ToArray());
            }
            else
            {
                // 根据稀有度和幸运升级获取技能选项（按候选池语义路由：现状 / 技能解锁 / 角色升级）
                skillSelItems = P10Ext.GetSkillSelectionByCharacterV2(
                    battle, (int)rarity, randomSeed, luckUpgrade.ToArray(), m_Pool, m_IgnoreRarity);

                // 正常技能三选一：按 AutoGenSkillAppearRate 逐槽概率替换为 PMO 自动生成卡
                // （替换发生在幸运清零之前：自动生成卡 SkillLogicType=Default，幸运会保留并用于每张卡的稀有度）
                if (m_ApplyAutoGenAppearRate)
                {
                    skillSelItems = P10Ext.ApplyAutoGenSkillAppearRate(
                        battle, skillSelItems, (int)rarity, luckUpgrade.ToArray(), randomSeed);
                }

                // 无视稀有度的池子（技能解锁 / 角色升级）不再消费幸运升级 → 清 0，避免 UI 显示"幸运却无效果"
                if (m_IgnoreRarity)
                {
                    for (int i = 0; i < luckUpgrade.Count; i++)
                        luckUpgrade[i] = 0;
                }
                else
                {
                    // 常规技能池：如果筛选的是基准技能 / 默认兜底卡，则不应用幸运升级
                    for (int i = 0; i < skillSelItems.Count; i++)
                    {
                        var data = battle.DataService.GetSkillSelectionData(skillSelItems[i].SkillSelectionKey);
                        if (data == null) continue;
                        if ( data.IsBaseSkill || data.IsDefault )
                        {
                            luckUpgrade[i] = 0;
                        }
                    }
                }
            }

            // 缓存幸运升级（基准技能已清零，供 AfterResponse 构造 FsSelectionDoneInfo 时填 LuckUpgradeLevel）
            BattleEventUtility.UpdateLuckUpgradeCache(luckUpgrade.ToArray());

            if (skillSelItems.Count <= 0)
            {
                UnityEngine.Debug.LogWarning("[UpgradeSkillSelectionOnly] No skill items found for rarity");
                return false;
            }

            // 生成奖券数组（upgradeMode 命中忽略列表 / TicketEnable=0 → 全 0）
            int[] tickets = P10Ext.GenerateTicketsForOptions(battle, rarity, skillSelItems.Count, randomSeed + 500, m_UpgradeMode);

            // 缓存结果
            List<IWeightIdItem> weightItems = new List<IWeightIdItem>(skillSelItems);
            BattleEventUtility.UpdateEventResultCache(0, 0, weightItems);
            BattleEventUtility.UpdateTicketsCache(tickets);

            // === 统一发送 SkillSelection 事件到 UI ===
            var arg = GameEvent.Create<GE_BattlePhase_SkillEvent>(battle.GetCurrentCmd());
            arg.skillSelectionItems = skillSelItems.ToArray();
            arg.luckUpgrade = luckUpgrade.ToArray();
            arg.tickets = tickets;
            arg.eventId = 0;
            arg.rarity = rarity;
            arg.mapId = Owner.Processor.GetMapLevelID().Value;
            // 刷新元数据：剩余次数/是否置灰与逻辑层共享池同源（UI 只展示，不自行增减）
            arg.FillRefreshInfo(battle, SupportsRefresh);
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            var returnCode = cmd.BlockReturn;

            BattleEventUtility.TryGetEventResultFromCache(0, 0, out List<IWeightIdItem> items);
            var selectedItem = (BattleSkillSelectionItem)items[returnCode % 100];

            // 通过通用接口添加技能（内部已包含 SkillHandler.AddSkillSelection + AddSelectedSkill + info 事件）
            DealAddSkill(battle, selectedItem);

            // 触发全局事件触发器（SkillSelectionDone + ThreeSelectDone）—— 技能三选一完成
            BattleEventUtility.TryGetLuckUpgradeFromCache(returnCode % 100, out int luckLevel);
            battle.TriggerThreeSelectDone(TriggerEntry.SkillSelectionDone, new FsSelectionDoneInfo {
                Kind = SelectionKind.SkillSelection,
                IsRightSelected = (returnCode % 100) == (items.Count - 1),  // 最右侧选项（三选一 = 索引 2）
                SkillSelectionKey = selectedItem.SkillSelectionKey,
                LuckUpgradeLevel = luckLevel });

            // 添加奖券
            int selectedIndex = returnCode % 100;
            if (BattleEventUtility.TryGetTicketsFromCache(selectedIndex, out int ticketCount))
            {
                battle.AddTicket(ticketCount, Owner.Processor.Data);
            }
        }

        private void DealAddSkill(FsBattleLogic battle, BattleSkillSelectionItem item)
        {
            var unitId = item.characterId;


            List<FsUnitLogic> targetUnits = new List<FsUnitLogic>();
            if (unitId.Equals(SkillSelectionData.AllPlayer))
            {
                battle.EntityService.CollectAlivePlayerUnits(targetUnits);
            }
            else
            {
                battle.EntityService.CollectUnits(targetUnits, (battle, unit) =>
                {
                    return unit.Data.Id == unitId;
                });
            }

            P10Ext.ApplySkillSelection(battle, targetUnits, item.SkillSelectionKey);
        }
    }

}
