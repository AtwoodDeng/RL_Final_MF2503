using System.Collections.Generic;
using Game.Hotfix;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// 职业技能升级状态（Job Upgrade）
    /// 按 P10BattleJobSelection 抽取 3 个职业卡选项（不按稀有度筛选；前置 SS + 编队职业人数定档，
    /// 0–1 人 → 0/1 门槛档、2 人 → 2 人档、≥3 人 → 3 人档；槽内按档位权重加权），
    /// UI 复用 DlgSkillEventUI；选中后全体存活 Player Unit 获得对应技能。
    /// 与 <see cref="FsBattleWave_ClassUpgrade_State"/> 同构，数据/事件/去重维度为 JobType。
    /// </summary>
    public class FsBattleWave_JobUpgrade_State : FsBattleWave_WaitUIReply_State
    {
        public FsBattleWave_JobUpgrade_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
        }

        protected override bool SupportsRefresh { get { return true; } }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var randomSeed = Owner.Processor.GetWaveRandomSeed();

            // 刷新重随：同一轮内换种子重抽（稀有度仍取缓存，不重摇品质）。
            // TotalRefreshConsumed 为整场累计消耗数，回放时由同一 BlockReturn 序列重演，种子必然一致；
            // 为 0 时退化为原来的波次种子（旧回放逐位兼容）。
            var refreshUsed = battle.GlobalDynamicService != null ? battle.GlobalDynamicService.GetTotalRefreshConsumed() : 0;
            if (refreshUsed != 0)
            {
                var refreshSeedOffset = battle.P10DataService != null ? battle.P10DataService.GetBattleSetting().RefreshRandSeedOffset : 0;
                randomSeed += refreshUsed * refreshSeedOffset;
            }

            // 稀有度仅用于 UI 展示/奖券口径；Job 池本身不按稀有度筛选
            var cache = BattleEventUtility.GetUpgradeSelectionCache();
            var rarity = (BattleRarity)cache.Rarity;
            if (cache.Rarity <= 0)
            {
                rarity = P10Ext.SelectUpgradeRarity(battle, isDefaultUpgrade: true, randomSeed);
                var baseRarity = P10Ext.GetBaseRarity(battle, isDefaultUpgrade: true);
                if (baseRarity > rarity)
                    rarity = baseRarity;
                BattleEventUtility.UpdateUpgradeSelectionCache(rarity: (int)rarity);
            }

            // 幸运升级/奖券：Job 不在 allow 列表内 → 全 0（与体系卡一致），仍调用以保持长度契约
            var luckUpgrade = P10Ext.GetUpgradeOption(battle, rarity, randomSeed, P10UpgradeMode.Job);
            List<BattleSkillSelectionItem> jobItems = P10Ext.GetJobSelectionItemsByParent(battle, randomSeed);

            if (jobItems.Count <= 0)
            {
                Debug.LogWarning("[JobUpgrade] No job items found");
                return false;
            }

            int[] tickets = P10Ext.GenerateTicketsForOptions(battle, rarity, jobItems.Count, randomSeed + 600, P10UpgradeMode.Job);

            List<IWeightIdItem> weightItems = new List<IWeightIdItem>(jobItems);
            BattleEventUtility.UpdateEventResultCache(0, 0, weightItems);
            BattleEventUtility.UpdateTicketsCache(tickets);

            var arg = GameEvent.Create<GE_BattlePhase_JobUpgradeEvent>(battle.GetCurrentCmd());
            arg.skillSelectionItems = jobItems.ToArray();
            arg.luckUpgrade = luckUpgrade.ToArray();
            arg.tickets = tickets;
            arg.eventId = 0;
            arg.mapId = Owner.Processor.GetMapLevelID().Value;
            arg.rarity = rarity;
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
            int selectedIndex = returnCode % 100;

            // 全体存活 Player Unit 获得技能（内部 AddSkillSelection + AddSelectedSkill + SkillEventResolve）
            List<FsUnitLogic> jobUnits = new List<FsUnitLogic>();
            battle.EntityService.CollectAlivePlayerUnits(jobUnits);
            P10Ext.ApplySkillSelection(battle, jobUnits, selectedItem.SkillSelectionKey);

            // 全局事件触发器（JobSkillSelected + ThreeSelectDone）—— 职业技能选择完成，携带 JobType
            var jobData = battle.DataService.GetSkillSelectionData(selectedItem.SkillSelectionKey) as JobSelectionData;
            battle.TriggerThreeSelectDone(TriggerEntry.JobSkillSelected, new FsSelectionDoneInfo {
                Kind = SelectionKind.JobSelection,
                IsRightSelected = selectedIndex == (items.Count - 1),
                SkillSelectionKey = selectedItem.SkillSelectionKey,
                JobType = jobData?.JobType ?? JobSelectionJobType.None });

            // 奖券（默认白名单为空 → 全 0，保留既有机制）
            if (BattleEventUtility.TryGetTicketsFromCache(selectedIndex, out int ticketCount))
            {
                battle.AddTicket(ticketCount, Owner.Processor.Data);
            }

            var arg = GameEvent.Create<GE_BattlePhase_JobUpgradeResolve>(battle.GetCurrentCmd());
            arg.eventId = 0;
            arg.mapId = Owner.Processor.GetMapLevelID().Value;
            arg.skillSelectionKey = selectedItem.SkillSelectionKey;
            arg.RaiseToBattle(battle);
            arg.Recycle();
        }
    }
}
