using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework.Fsm;
using UnityEngine;


namespace FrameSyncBattle
{
    public class FsBattleWave_ExpUpgrade_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_WaitAllPlayer_State);
        }

        public override string GetProcessorName()
        {
            return "ExpUpgrade";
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
            var rarity = P10Ext.SelectUpgradeRarity(battle, isDefaultUpgrade: false, randomSeed);
            var baseRarity = P10Ext.GetBaseRarity(battle, isDefaultUpgrade: false);
            if (baseRarity > rarity)
                rarity = baseRarity;

            // 升级模式按战斗类型分流：ChallengeBattle 用 ChallengeExpUpgradeMode（默认 None），其余用 ExpUpgradeMode
            // 提前到标题设置之前解析：TitleDisplay 标题按升级模式取值
            var setting = battle.P10DataService.GetBattleSetting();
            var battleType = P10Ext.GetBattleType(battle);
            var upgradeMode = setting.ResolveExpUpgradeMode(battleType);

            // 标题文案：按 P10UpgradeMode 取值（含挑战关分流），空则回退 UpgradeName
            titleDisplay.SetData(rarity, P10Ext.GetUpgradeModeTitle(upgradeMode), "");

            // ExpLevelUp state (selects rarity in BeforePopGameBlock, then optionally shows level-up UI)
            var expLevelUp = new FsBattleWave_ExpLevelUpState(this, battle);

            FsBattleWave_WaitUIReply_State upgradeSelection;
            switch (upgradeMode)
            {
                case P10UpgradeMode.Class:
                    // 体系三选一：本层派系卡不够时回退到"全部派系技能（不限层）"补位，前置 SS 仍必须满足
                    upgradeSelection = new FsBattleWave_ClassUpgrade_State(this, battle);
                    break;
                case P10UpgradeMode.Job:
                    // 职业技能三选一：前置 SS + 编队职业人数定档（0–1/2/≥3 人 → 0/2/3 门槛档），不回退放宽前置
                    upgradeSelection = new FsBattleWave_JobUpgrade_State(this, battle);
                    break;
                case P10UpgradeMode.Mixed:
                    upgradeSelection = new FsBattleWave_UpgradeMixed_State(this, battle);
                    break;
                case P10UpgradeMode.SkillUnlock:
                    // 技能解锁：仅 SkillLogicType==1，遵循英雄选择，无视稀有度
                    upgradeSelection = new FsBattleWave_UpgradeSkillSelection_State(
                        this, battle, P10SkillSelectionPool.BaseSkillOnly, ignoreRarity: true, upgradeMode: upgradeMode);
                    break;
                case P10UpgradeMode.CharacterUpgrade:
                    // 角色升级：仅 SkillLogicType==1 或 ==2（解锁卡 + 核心卡），遵循英雄选择，无视稀有度
                    upgradeSelection = new FsBattleWave_UpgradeSkillSelection_State(
                        this, battle, P10SkillSelectionPool.SkillAndCoreOnly, ignoreRarity: true, upgradeMode: upgradeMode);
                    break;
                case P10UpgradeMode.AutoGenSkill:
                    // PMO 自动生成技能：只出自动生成卡（英雄独立规划，与技能池无关）
                    upgradeSelection = new FsBattleWave_UpgradeSkillSelection_State(
                        this, battle, forceAutoGenOnly: true, upgradeMode: upgradeMode);
                    break;
                default: // Skill（None 不应进本处理器；异常值兜底为技能三选一）
                    upgradeSelection = new FsBattleWave_UpgradeSkillSelection_State(
                        this, battle, applyAutoGenAppearRate: true, upgradeMode: upgradeMode);
                    break;
            }

            var skillResolve = new FsBattleWave_SkillSelection_Resolve_State(this, battle);

            // Finish state
            var finishWave = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);
                        
            // State transitions
            waitAllUnit.SetNext(expLevelUp);
            expLevelUp.SetNext(titleDisplay);
            titleDisplay.SetNext(upgradeSelection);
            upgradeSelection.SetNext(titleDisplayClose);
            titleDisplayClose.SetNext(skillResolve);
            skillResolve.SetNext(finishWave, 0);

            // Add all states
            sl.Add(waitAllUnit);
            sl.Add(titleDisplay);
            sl.Add(titleDisplayClose);
            sl.Add(expLevelUp);
            sl.Add(upgradeSelection);
            sl.Add(skillResolve);
            sl.Add(finishWave);


            return sl;
        }


        override public string GetEventBlockKey()
        {
            // return current states event block key
            if ( fsmManager.Fsm.CurrentState is FsBattleWave_WaitUIReply_State state )
                return state.GetEventBlockKey();
            return "EventBlock";
        }

        /// <summary>
        /// 经验升级展示状态
        /// 检查 BattleEventUtility.ExpLevelUpCache，如果有升级且未展示则弹出经验升级UI，否则直接进入下一状态
        /// </summary>
        private class FsBattleWave_ExpLevelUpState : FsBattleWave_WaitUIReply_State
        {
            public FsBattleWave_ExpLevelUpState(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
            {
            }

            protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
            {
                // 选择稀有度并缓存（无论是否展示升级UI都需要，供下游 UpgradeBuff 使用）
                var randomSeed = Owner.Processor.GetWaveRandomSeed();
                var rarity = P10Ext.SelectUpgradeRarity(battle, false, randomSeed);
                var baseRarity = P10Ext.GetBaseRarity(battle, false);
                if (baseRarity > rarity)
                    rarity = baseRarity;
                BattleEventUtility.UpdateUpgradeSelectionCache(rarity: (int)rarity);

                var cache = BattleEventUtility.GetExpLevelUpCache();

                // 如果有升级且尚未展示，则发送事件
                if (cache.HasLevelUp && !cache.HasShown)
                {

                    var arg = GameEvent.Create<GE_BattlePhase_ExpLevelUp>(battle.GetCurrentCmd());
                    arg.FromLevel = cache.FromLevel;
                    arg.ToLevel = cache.ToLevel;
                    arg.FromExp = cache.FromExp;
                    arg.ToExp = cache.ToExp;
                    arg.RaiseToBattle(battle);
                    arg.Recycle();

                    BattleEventUtility.MarkExpLevelUpAsShown();
                    return base.BeforePopGameBlock(battle, cmd);
                }

                // 否则直接进入下一状态（不弹UI）
                return false;
            }

            protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
            {
            }
        }
    }

}