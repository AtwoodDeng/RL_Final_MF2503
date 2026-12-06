using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Hotfix;

namespace FrameSyncBattle
{

    public enum SkillTargetType
    {
        None=0,
        Unit,
        Point,
    }

    /// <summary>
    /// 注意技能逻辑规范
    /// 技能效果都要在[StartEffect] 到 [EndEffect] 3个状态里写
    /// </summary>
    public enum SkillFlow
    {
        None,
        /**开始施法*/
        StartCast,
        /**开始效果 持续状态*/
        StartEffect,
        /**释放效果中 持续状态*/
        Affecting,
        /**结束效果 持续状态*/
        EndEffect,
        /**结束施法*/
        EndCast,
        /**最终阶段 施法种打断时会直接进入*/
        Finish,
    }


    public class SkillBase
    {
        public string Key => SkillParamData.Key;
        public string GroupKey => SkillParamData?.GroupKey;
        public FsBattleSkillParameterData SkillParamData { get; private set; }

        /// <summary>被动技能 FX 帧去重：同一逻辑帧内同一技能只允许播一次特效，返回 true 表示本次可播。</summary>
        public int LastFxFrame = -1;
        public bool CanPlayFxThisFrame(FsBattleLogic battle)
        {
            if (LastFxFrame == battle.FrameIndex) return false;
            LastFxFrame = battle.FrameIndex;
            return true;
        }

        /// <summary>
        /// 该触发成功是否播放被动来源特效。默认仅主触发器（非计数器动作）成功时播；
        /// 子类可覆写——如 P10PassiveSkill_Property（属性随计数器增减刷新）改为计数器触发时播。
        /// </summary>
        public virtual bool ShouldPlayTriggerFx(P10TriggerData data)
        {
            return data?.actionData?.GetActionType() != ActionType.PassiveCounter;
        }

        /// <summary>触发成功后由 Trigger 分发的特效入口：是否播由 ShouldPlayTriggerFx 决定，每技能每帧去重。特效实现在 Skill 侧，不依赖触发类型。</summary>
        public void OnTriggerFx(FsBattleLogic battle, FsLinkableInfo info, P10TriggerData data)
        {
            if (!ShouldPlayTriggerFx(data)) return;
            if (!CanPlayFxThisFrame(battle)) return;
            P10Ext.PlayPassiveSkillFx(battle, Owner, P10Ext.ResolveTriggerFxTarget(info), Key, GroupKey);
        }
        public SkillFlow State { get; protected set; }
        public SkillHandler Handler{ get; protected set; }
        public FsUnitLogic Owner => Handler.Owner;


        protected FsCmd currentCmd;
        public virtual void OnInit(FsBattleLogic battle, SkillHandler handler, FsBattleSkillParameterData skillData )
        {
            Handler = handler;
            SkillParamData = skillData;
            CoolDown = SkillParamData.Cooldown;
        }
        
        public virtual void OnAdd(FsBattleLogic battle)
        {

        }

        public virtual void OnRemove(FsBattleLogic battle)
        {
            battle.RemoveSkillTriggers(this);
        }

        public virtual void Stop(FsBattleLogic battle)
        {
            if (State == SkillFlow.None || State == SkillFlow.Finish) return;//技能没开始或者已经结束了
            //直接进入结束
            ChangeFlowState(battle,SkillFlow.Finish);
        }

        /// <summary>
        /// 打断当前技能施放（用于死亡等情况）
        /// 与 Stop() 的区别是：InterruptCast 会强制打断并清理状态
        /// </summary>
        public virtual void InterruptCast(FsBattleLogic battle, FsCmd cmd)
        {
            if (State == SkillFlow.None || State == SkillFlow.Finish)
                return;

            // 强制进入结束流程
            ChangeFlowState(battle, SkillFlow.Finish);
        }

        #region 技能对象属性 基础属性来自Data 但是技能在游戏过程中属性还会变化
        
        public float CastRange { get; protected set; }
        public float CoolDown { get; protected set; }
        public float CoolDownTimer { get; protected set; }
        public float CoolDownPercent
        {
            get
            {
                if (CoolDownTimer <= 0 || CoolDown <= 0) return 0;
                return CoolDownTimer / CoolDown;
            }
            set => CoolDownTimer = value * CoolDown;
        }
        public void ResetCoolDown()
        {
            CoolDownTimer = CoolDown;
        }

        public int CostMp => SkillParamData.CostMp ;
        public int AddMp => SkillParamData.AddMp ;
        public P10BattleSkillType SkillType => SkillParamData.SkillType;
        public string SkillSubKey => SkillParamData.SkillSubKey;
        public bool IsTeamSkill => SkillParamData.IsTeamSkill;
        public bool IsPassive => SkillParamData.IsPassive;
        public bool IsFinalSkill => SkillType == P10BattleSkillType.Final;
        public bool IsAttackSkill => SkillType == P10BattleSkillType.Attack;

        public bool IsStackSkill => SkillParamData.IsStackSkill;

        /// <summary>进攻技能：Attack/Final 且主子弹 DamageCfg 为 [DMG]</summary>
        public bool IsOffensiveSkill => SkillParamData.IsOffensive;

        /// <summary>攻速倍率因子，默认为 1.0。P10Skill 在 StartCast 时设置为 owner 的攻速因子。</summary>
        public float AttackSpeedFactor { get; protected set; } = 1.0f;

        public FsTargetSelector GetTargetSelector(){return SkillParamData.GetTargetSelector();}



        #endregion

        #region 被动计数器（PCA/PCS/PCC）
        // 被动计数器：PCA 递增 / PCS 递减 / PCC 消费。计数器挂在技能实例上，随技能消亡。
        private int m_PassiveCounter;
        private int m_CounterMax;
        private int m_CounterMin;
        private bool m_CounterConfigRegistered;
        private int m_PCCConsumeAmount;

        /// <summary>本技能是否登记了被动计数器（v2 MultiplyCounter 兜底判断用）</summary>
        public bool HasPassiveCounter() => m_CounterConfigRegistered;

        /// <summary>PCC 主 Action 触发时的消费量（>0 表示启用消费）</summary>
        public int PCCConsumeAmount => m_PCCConsumeAmount;

        /// <summary>登记计数器配置（仅生效一次）。initial 初始值；max 上限(0=无限)；min 下限。</summary>
        public void RegisterCounterConfig(int initial, int max, int min)
        {
            if (m_CounterConfigRegistered) return;
            m_PassiveCounter = initial;
            m_CounterMax = max;
            m_CounterMin = min;
            m_CounterConfigRegistered = true;
        }

        /// <summary>设置 PCC 消费量（来自 PassiveInfo.PCCConsumeAmount）</summary>
        public void SetPCCConsumeAmount(int amount) { m_PCCConsumeAmount = amount; }

        /// <summary>读取当前计数器值</summary>
        public int GetPassiveCounter() => m_PassiveCounter;

        /// <summary>读取计数器上限（0 表示无限）</summary>
        public int GetPassiveCounterMax() => m_CounterMax;

        /// <summary>
        /// 叠层测试用：把计数器直接置为上限（max &gt; 0 才生效），返回是否真的置满。
        ///
        /// 刻意**不走** virtual AddPassiveCounter / RefreshByCounter：本方法只在 OnInit 阶段
        /// （P10PassiveSkill*.OnInit → FsBattleLogic.AddSkillTrigger，早于 OnAdd 的属性施加）调用，
        /// 此时还没有任何属性被施加，不需要回退/重施，也避免子类的刷新逻辑误触发。
        /// </summary>
        public bool SetPassiveCounterToMax()
        {
            if (!m_CounterConfigRegistered) return false;
            if (m_CounterMax <= 0) return false;
            m_PassiveCounter = Mathf.Max(m_CounterMax, m_CounterMin);
            return true;
        }

        /// <summary>计数器 +amount（PCA）。封顶/封底，无配置不生效。</summary>
        public virtual void AddPassiveCounter(int amount)
        {
            if (!m_CounterConfigRegistered) return;
            m_PassiveCounter += amount;
            if (m_CounterMax > 0 && m_PassiveCounter > m_CounterMax) m_PassiveCounter = m_CounterMax;
            if (m_PassiveCounter < m_CounterMin) m_PassiveCounter = m_CounterMin;
        }

        /// <summary>计数器 -amount（PCS）。封顶/封底，无配置不生效。</summary>
        public virtual void SubPassiveCounter(int amount)
        {
            if (!m_CounterConfigRegistered) return;
            m_PassiveCounter -= amount;
            if (m_PassiveCounter < m_CounterMin) m_PassiveCounter = m_CounterMin;
            if (m_CounterMax > 0 && m_PassiveCounter > m_CounterMax) m_PassiveCounter = m_CounterMax;
        }

        /// <summary>消费 amount 层，返回实际消费量（不越界）。PCC 在 DealTrigger 中调用。</summary>
        public virtual int ConsumePassiveCounter(int amount)
        {
            if (!m_CounterConfigRegistered) return 0;
            int consumed = Mathf.Min(amount, m_PassiveCounter);
            m_PassiveCounter -= consumed;
            if (m_PassiveCounter < m_CounterMin) m_PassiveCounter = m_CounterMin;
            return consumed;
        }
        #endregion

        #region 释放条件

        public bool IsCasting()
        {
            return State is SkillFlow.StartCast or SkillFlow.StartEffect or SkillFlow.Affecting or SkillFlow.EndEffect;
        }
        public bool CheckCoolDown()
        {
            return CoolDownTimer <= 0;
        }
        public bool CheckResources()
        {
            return Owner.MpCurrent >= CostMp;
        }

        /// <summary>
        /// 是否能启动技能命令。
        /// 2026-12-01 控制状态解耦：
        ///  · 沉默（Silence）只禁大招，不再拦普通攻击与被动；
        ///  · 眩晕（Stun）是独立状态，只限制主动技能（普攻/大招），不限制被动；
        ///  · 禁被动只由 Break 控制，见 CanPassive。
        /// </summary>
        public virtual bool IsReadyToStartCastSkill( )
        {
            // if (Data.IsPassive && ignorePassive) return false;
            if (!CheckCoolDown() || !CheckResources()) return false;
            if (IsFinalSkill && Owner.StateFlags.HasAnyState(FsUnitStateFlag.Silence)) return false;
            if (!IsPassive && Owner.StateFlags.HasAnyState(FsUnitStateFlag.Stun)) return false;
            return true;
        }

        /// <summary>
        /// 命令是否有效 (目标是否匹配 距离是否满足等)
        /// </summary>
        /// <returns></returns>
        public virtual bool IsOrderValid()
        {
            return true;
        }

        #endregion
        
        #region Cast
        // public Vector3 CastPoint { get; protected set; }
        // public FsUnitLogic CastTarget { get; protected set; }

        public SkillCastOrder currentCastOrder;
        public Vector3 TargetPoint{
            get {
                var targetPoint = Vector3.zero;
                foreach( var target in currentCastOrder.CastTargets)
                {
                    targetPoint += target.Position;
                }
                if ( currentCastOrder.CastTargets.Count > 0 )
                    targetPoint /= currentCastOrder.CastTargets.Count;
                return targetPoint;
            }
        }
        public void ResetCastCoolDown()
        {
            this.CoolDownTimer = this.CoolDown;
        }
        
        public virtual bool TryCastAuto(FsBattleLogic battle)
        {
            if (IsReadyToStartCastSkill() == false) return false;
            //auto set target
            
            return true;
        }

        protected List<SkillCastOrder> CastOrders = new List<SkillCastOrder>();



        /// <summary>
        /// 错误情况返回false
        /// </summary>
        /// <param name="battle"></param>
        /// <param name="order"></param>
        /// <returns></returns>

        public virtual bool TryCast(FsBattleLogic battle,SkillCastOrder order)
        {
            // Break（禁止被动触发）最终兜底：所有被动施放最终都经过这里，
            // 不依赖具体触发链是否经过 TriggerBase / CastPasvSkill 的检查。
            if (IsPassive && Owner != null && !Owner.CanPassive())
            {
                return false;
            }

            if ( IsStackSkill )
            {
                CastOrders.Add( order );


                if ( !IsCasting() )
                {
                    ChangeFlowState(battle, SkillFlow.StartCast);
                }
                return true;
            } else {
                currentCastOrder = order;
                ChangeFlowState(battle, SkillFlow.StartCast);
                return true;
            }
        }

        // public virtual bool TryCast(FsBattleLogic battle)
        // {
        //     if ( Data.IsPassive )
        //     {
        //         CastOrders.Add(new SkillCastOrder(Data.Id));
                
        //         if ( !IsCasting() )
        //         {
        //             ChangeFlowState(battle, SkillFlow.StartCast);
        //         }
        //         return true;
        //     } else
        //     {
        //         ChangeFlowState(battle, SkillFlow.StartCast);
        //         return true;
        //     }
        // }
        // public virtual bool TryCast(FsBattleLogic battle,Vector3 target)
        // {
        //     if ( Data.IsPassive )
        //     {
        //         CastOrders.Add(new SkillCastOrder(Data.Id,target));
        //         if ( !IsCasting() )
        //         {
        //             ChangeFlowState(battle, SkillFlow.StartCast);
        //         }
        //         return true;
        //     }else
        //     {
        //         CastPoint = target;
        //         ChangeFlowState(battle, SkillFlow.StartCast);
        //         return true;
        //     }
        // }
        
        // public virtual bool TryCast(FsBattleLogic battle,FsUnitLogic target)
        // {
        //     if ( Data.IsPassive )
        //     {
        //         CastOrders.Add(new SkillCastOrder(Data.Id,target));
                
        //         if ( !IsCasting() )
        //         {
        //             ChangeFlowState(battle, SkillFlow.StartCast);
        //         }
        //         return true;
        //     }else
        //     {
        //         CastTarget = target;
        //         ChangeFlowState(battle, SkillFlow.StartCast);
        //         return true;
        //     }
        // }
        #endregion
        
        public float StateTimer { get; private set; }


        public void UpdateCoolDownTimer(FsBattleLogic battle, FsCmd cmd)
        {
            //running cool down
            if (CoolDownTimer > 0)
            {
                CoolDownTimer -= battle.GetFrameDeltaTime(cmd);
                CoolDownTimer = Mathf.Max(0,CoolDownTimer);
            }

        }

        public void LogicFrame(FsBattleLogic battle, FsCmd cmd)
        {
            currentCmd = new FsCmd(cmd);
            StateTimer += battle.GetFrameDeltaTime(cmd) * AttackSpeedFactor;
            //change state
            while (true)
            {
                var pre = State;
                var next = OnFlowStateFrame(battle, cmd);
                if (pre == next)
                    break;
                ChangeFlowState(battle, next);
            }
            //check interrupt
            if (IsSkillEffectRange(battle, State) && CheckInterrupt(battle))
            {
                Stop(battle);
            }
        }

        /// <summary>
        /// 检查效果流程中打断条件
        /// </summary>
        /// <param name="battle"></param>
        /// <returns></returns>
        protected virtual bool CheckInterrupt(FsBattleLogic battle)
        {
            return Owner.IsDead;
        }

        protected void ChangeFlowState(FsBattleLogic battle,SkillFlow state)
        {
            if (State != state)
            {
                var pre = State;
                State = state;
                StateTimer = 0;
                OnEnterFlowState(battle,pre);
            }
        }

        protected virtual bool IsSkillEffectRange(FsBattleLogic battle,SkillFlow checkState)
        {
            return checkState >= SkillFlow.StartEffect && checkState <= SkillFlow.EndEffect;
        }
        
        protected virtual void OnEnterFlowState(FsBattleLogic battle, SkillFlow preState)
        {
            if (State == SkillFlow.Finish && IsSkillEffectRange(battle,preState))
            {
                StopLastEffect(battle,preState);
            }
        }
        
        /// <summary>
        /// 取消一些持续施法的技能效果 比如持续的暴风雨 应该停下
        /// </summary>
        /// <param name="battle"></param>
        /// <param name="preState"></param>
        protected virtual void StopLastEffect(FsBattleLogic battle, SkillFlow preState)
        {
            
        }
        
        protected virtual SkillFlow OnFlowStateFrame(FsBattleLogic battle, FsCmd cmd)
        {
            return State;
        }

        public virtual void CleanOnWaveEnd(FsBattleLogic battle, FsCmd cmd )
        {
            CoolDownTimer = 0;
            StateTimer = 0;
            Stop(battle);

        }
    }
}
