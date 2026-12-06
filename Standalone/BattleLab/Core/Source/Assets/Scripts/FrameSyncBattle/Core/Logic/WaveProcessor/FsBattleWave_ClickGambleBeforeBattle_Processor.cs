using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework.Fsm;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// 战前赌博波次Processor
    ///
    /// 流程：
    /// WaitAllPlayer
    ///   → ClickGambleState（发送初始UI事件，等待UI交互完成）
    ///       → UI内部处理继续/停止/确认逻辑
    ///       → UI返回最终稀有度（returnCode = rarity + 100）
    ///   → FinishState（创建BattleGambleResult）
    ///
    /// 在每个敌人波次前插入，玩家通过UI选择继续或停止，获得对应稀有度的增强系数
    /// </summary>
    public class FsBattleWave_ClickGambleBeforeBattle_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_ClickGambleBeforeBattle_WaitAllPlayer_State);
        }

        public override string GetProcessorName()
        {
            return "ClickGambleBeforeBattle";
        }

        override public FsWavePhase GetCurrentPhase()
        {
            return FsWavePhase.Event;
        }

        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();

            var waitAllUnit = new FsBattleWave_ClickGambleBeforeBattle_WaitAllPlayer_State(this, battle);
            var moveStart = new FsBattleWave_MoveStart_State(this, battle);
            var clickGamble = new FsBattleWave_ClickGambleBeforeBattle_ClickState(this, battle);
            var addBuff = new FsBattleWave_AddClickGambleBuff_State(this,battle);
            var finish = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

            // WaitAllPlayer → ClickGambleState → FinishState
            waitAllUnit.SetNext(moveStart);
            moveStart.SetNext(battle, clickGamble , 0.2f);
            clickGamble.SetNext(addBuff);
            addBuff.SetNext(finish);

            sl.Add(waitAllUnit);
            sl.Add(moveStart);
            sl.Add(clickGamble);
            sl.Add(addBuff);
            sl.Add(finish);

            return sl;
        }

        override public string GetEventBlockKey()
        {
            if (fsmManager.Fsm.CurrentState is FsBattleWave_WaitUIReply_State state)
                return state.GetEventBlockKey();
            return "EventBlock";
        }
    }

    /// <summary>
    /// 等待所有玩家单位停止移动
    /// </summary>
    public class FsBattleWave_ClickGambleBeforeBattle_WaitAllPlayer_State : FsBattleWave_WaitAllPlayer_State
    {
        public FsBattleWave_ClickGambleBeforeBattle_WaitAllPlayer_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
        }
    }

    /// <summary>
    /// 发送初始UI事件，等待玩家完成所有交互
    ///
    /// BeforePopGameBlock: 读取 BaseRarity/MaxRarity，发送初始UI事件
    /// AfterResponse: 读取 cmd.BlockReturn % 100 得到最终稀有度，存入缓存
    /// </summary>
    public class FsBattleWave_ClickGambleBeforeBattle_ClickState : FsBattleWave_WaitUIReply_State
    {
        public FsBattleWave_ClickGambleBeforeBattle_ClickState(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
            SetEventBlockKey("ClickGambleBeforeBattle");
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var randomSeed = Owner.Processor.GetWaveRandomSeed();

            // 1. 从 P10BattleSetting 读取 BaseRarity 和 MaxRarity
            var baseRarity = P10Ext.GetClickGambleBaseRarity(battle);
            var maxRarity = P10Ext.GetClickGambleMaxRarity(battle);
            var successProbs = CalculateSuccessProbabilities(battle);
            var enhancementRates = new List<float>(battle.P10DataService.GetBattleSetting().ClickGambleEnhancementFactor).ToArray();
            var luckyUpgradeRate = P10Ext.GetClickGambleLuckyRate(battle);

            // 2. 发送初始UI事件
            var arg = GameEvent.Create<GE_BattlePhase_ClickGambleBeforeBattle>(battle.GetCurrentCmd());
            arg.BaseRarity = baseRarity;
            arg.SuccessProbabilities = successProbs;
            arg.EnhancementRate = enhancementRates;
            arg.MaxRarity = maxRarity;
            arg.LuckyUpgradeRate = luckyUpgradeRate * 1000f;
            arg.RaiseToBattle(battle);
            arg.Recycle();

            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            // UI交互完成，cmd.BlockReturn = 最终稀有度 + 100
            // 读取最终稀有度：returnCode % 100
            int finalRarityIndex = cmd.BlockReturn % 100;
            var finalRarity = P10Ext.RarityIndexToRarity(finalRarityIndex-1);
            
            float enhancementFactor = GetEnhancementFactorByRarity(finalRarity);

            var gambleResult = new BattleGambleResult()
            {
                Rarity = finalRarity,
                EnhancementFactor = enhancementFactor
            };
            battle.SetGambleResult(gambleResult);

        }

        private float GetEnhancementFactorByRarity(BattleRarity rarity)
        {
            int rarityIndex = P10Ext.RarityToIndex(rarity);
            return P10Ext.GetGambleEnhancementFactor(battle, rarityIndex);
        }
        private float[] CalculateSuccessProbabilities(FsBattleLogic battle)
        {
            // 索引0→升级到Rare的概率, 1→Epic, 2→Legendary, 3→Mythic
            float[] probs = new float[4];
            for (int i = 0; i < probs.Length; i++)
            {
                probs[i] = P10Ext.GetGambleSuccessProbability(battle, i);
            }
            return probs;
        }
    }

    
    /// <summary>
    /// 增加点击赌注 buff 状态
    /// 用途：在战斗正式开始前进行战前准备
    ///
    /// 行为：
    /// - 根据 GambleResult.Rarity 从 ClickGambleBuffKeys 获取对应的 buff key
    /// - 给全体存活 Player 单位施加对应的 buff
    /// - 使用 AlwaysTrue 条件，下一帧立即进入 Fight 状态
    ///
    /// Source 为 null（系统来源），buff 数据由 BuffData 表配置决定
    /// </summary>
    public class FsBattleWave_AddClickGambleBuff_State : FsBattleWave_State
    {
        public FsBattleWave_AddClickGambleBuff_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
        }

        /// <summary>
        /// 是否已经执行过战前检查
        /// </summary>
        bool isChecked = false;

        /// <summary>
        /// 设置下一个状态（使用 AlwaysTrue 条件，立即转换）
        /// </summary>
        public bool SetNext(FsBattleWave_State nextState)
        {
            AddCondition(new FsBattleAlwaysTrueCondition<FsBattleWave_AddClickGambleBuff_State>(this), nextState);
            return true;
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            isChecked = false;
            base.OnEnter(fsm);
        }

        public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            if (!isChecked)
            {
                var gambleResult = battle.GetGambleResult();
                if (gambleResult != null && gambleResult.Rarity >= BattleRarity.Common)
                {
                    int index = P10Ext.RarityToIndex(gambleResult.Rarity);
                    if (index >= 0 && index < FsBuffSingleCasterInfo.ClickGambleBuffKeys.Length)
                    {
                        string buffKey = FsBuffSingleCasterInfo.ClickGambleBuffKeys[index];

                        var units = new List<FsUnitLogic>();
                        battle.EntityService.CollectAlivePlayerUnits(units);

                        if (units.Count > 0)
                        {
                            var castInfo = FsBuffCastInfo.Create();
                            castInfo.Source = null;
                            castInfo.SourceSkill = null;
                            castInfo.Target = null;
                            castInfo.BuffCnt = 1;
                            castInfo.castBuffResult = new FsBuffInfoProcessTag[1];

                            foreach (var unit in units)
                            {
                                var buffCaster = new FsBuffCaster { buffKey = buffKey };
                                var buffInfo = FsBuffSingleCasterInfo.Create(battle, null, unit, buffCaster, 0, castInfo);
                                FsBuffSingleCasterInfo.SetupBuffCasterInfo(battle, buffInfo, buffCaster);
                                unit.AddBuff(battle, cmd, castInfo, buffInfo);
                                FsBuffSingleCasterInfo.Remove(buffInfo);
                            }

                            FsBuffCastInfo.Remove(castInfo);

                        }
                    }
                }
                isChecked = true;
            }

            return base.ProcessFrame(battle, cmd);
        }
    }

}
