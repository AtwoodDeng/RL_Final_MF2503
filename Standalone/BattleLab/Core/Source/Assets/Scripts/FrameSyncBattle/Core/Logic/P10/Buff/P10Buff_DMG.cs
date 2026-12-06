using UnityEngine;

namespace FrameSyncBattle
{


    public class P10BuffDataDMG : P10BuffData
    {
        public P10DamageProp P10DamageProp;
        public override void P10BuffDataParse(string config)
        {
            // var prr = P10ConfigUtils.Split2ConfigProperty(config);
            // DamageStringCfg = prr[0];
            P10DamageProp = P10DamageProp.Parse(config);
        }
    }

    /// <summary>
    /// 通用触发式伤害 Buff，支持 4 种 BuffTriggerType：
    ///   ByReceiveDamage — 持有者受到伤害时触发（监听 GE_AnyUnitCauseDamageAfter）
    ///   ByInterval       — 按固定时间间隔触发（OnFrame 中检测）
    ///   OnTurnBegin      — 回合开始时触发
    ///   OnTurnEnd        — 回合结束时触发
    /// 伤害目标通过 P10Ext.SelectTarget + Data.TargetSelector 动态选择；
    /// 受 TriggerMaxCount 次数上限约束，支持 ExtraValuePct 百分比加成。
    /// </summary>
    public class P10Buff_DMG : P10BuffBase
    {
        public const string TemplateId = "tmpl_trigger_dmg";
        public new P10BuffDataDMG Data { get; private set; }
        protected override void OnInitData(FsBattleLogic battle, BuffData data)
        {
            base.OnInitData(battle, data);
            Data = (P10BuffDataDMG) data;
        }
        
        protected override void OnAttach(FsBattleLogic battle)
        {
            base.OnAttach(battle);
            battle.LogicEventHandler.GRegist<GE_AnyUnitCauseDamageAfter>(OnAnyUnitCauseDamageAfter);
        }

        protected override void OnDeAttach(FsBattleLogic battle)
        {
            base.OnDeAttach(battle);
            battle.LogicEventHandler.GUnRegist<GE_AnyUnitCauseDamageAfter>(OnAnyUnitCauseDamageAfter);
        }

        private void OnAnyUnitCauseDamageAfter(GE_AnyUnitCauseDamageAfter evt )
        {
            if ( TriggerType !=  BuffTriggerType.ByReceiveDamage ) return;

            if ( evt.DamageInfo.Target == Ownner )
            {
#if UNITY_EDITOR
           FsBattleLogUnity.Log(evt.Battle, $"<--------------【Buff Affect】 BuffId : {Id} 持有者 : {Ownner?.DisplayName} 技能来源 :{SourceSkill?.Key} Buff类型 :{BuffType}  触发类型 :{TriggerType} 层数 :{Count} 时间 :{GetTimmer()} / {LastTime} 触发次数：{TriggerCounter} ------------------------------>");
#endif
                if ( IsTriggerCountPass() && IsIntervalTimerPass() )
                {
                    DealDmg(evt.Battle,evt.Battle.GetCurrentCmd(),evt.DamageInfo );

#if UNITY_EDITOR
           FsBattleLogUnity.Log(evt.Battle, $"<--------------【Buff Affect】 Success Deal Dmg : {Data.P10DamageProp}  ------------------------------>");
#endif
                    AddTriggerCounter();
                    ResetInternalTimer();
                }else {

#if UNITY_EDITOR
           FsBattleLogUnity.Log(evt.Battle, $"<--------------【Buff Affect】 触发失败... 触发层数 {TriggerCounter} / {TriggerMaxCount} 触发间隔 : {TriggerInterval - IntervalTimerMSInt } / {TriggerInterval} ------------------------------>");
#endif  
                    
                }
            }
        }

        public void DealDmg( FsBattleLogic battle , FsCmd cmd , FsLinkableInfo parentInfo = null )
        {
            var targets = P10Ext.SelectTarget(battle, Data.TargetSelector, Ownner, SourceSkill , parentInfo );

            foreach( var target in targets )
            {
                FsDamageInfo damageInfo = FsDamageInfo.CreateP10Damage(Source, SourceSkill, target, Data.P10DamageProp);
                damageInfo.ReportOwner = ReportOwner;
                // 表现层判型键：优先用 Buff 的 UniqueId（同类 buff 跨等级共享，
                // 例如 6 条流血配置共享 UniqueId = "BUF_black_bleeding"），为空时回退配置 Key。
                damageInfo.SourceBuffKey = string.IsNullOrEmpty(UniqueId) ? Id : UniqueId;
                damageInfo.ExtraDamageBase = Mathf.Max(0 , Count-1) * 1000;
                damageInfo.ExtraValuePct = ExtraValuePct;
                battle.ProcessDamage(damageInfo,cmd );
                FsDamageInfo.Remove(damageInfo);
            }

        }

        protected override void OnFrame(FsBattleLogic battle, float deltaTime, FsCmd cmd)
        {
            base.OnFrame(battle, deltaTime,cmd);
            if ( TriggerType == BuffTriggerType.ByInterval && IsIntervalTimerPass() )
            {
#if UNITY_EDITOR
           FsBattleLogUnity.Log(battle, $"<--------------【Buff Affect】 BuffId : {Id} 持有者 : {Ownner?.DisplayName} 技能来源 :{SourceSkill?.Key} Buff类型 :{BuffType}  触发类型 :{TriggerType} 层数 :{Count} 时间 :{GetTimmer()} / {LastTime} 触发次数：{TriggerCounter} ------------------------------>");
#endif
                
                if ( IsTriggerCountPass() )
                {
                    DealDmg(battle,cmd);
#if UNITY_EDITOR
           FsBattleLogUnity.Log(battle, $"<--------------【Buff Affect】 Success Deal Dmg : {Data.P10DamageProp}  ------------------------------>");
#endif
                    AddTriggerCounter();
                    ResetInternalTimer();
                }else {

#if UNITY_EDITOR
           FsBattleLogUnity.Log(battle, $"<--------------【Buff Affect】 触发失败... 触发层数 {TriggerCounter} / {TriggerMaxCount} 触发间隔 : {TriggerInterval - IntervalTimerMSInt } / {TriggerInterval} ------------------------------>");
#endif  
                    
                }
            }
        }

        public override void OnTurnBegin(FsBattleLogic battle, FsCmd cmd)
        {
            base.OnTurnBegin(battle, cmd);
            if ( TriggerType == BuffTriggerType.OnTurnBegin )
            {
#if UNITY_EDITOR
           FsBattleLogUnity.Log(battle, $"<--------------【Buff Affect】 BuffId : {Id} 持有者 : {Ownner?.DisplayName} 技能来源 :{SourceSkill?.Key} Buff类型 :{BuffType}  触发类型 :{TriggerType} 层数 :{Count} 时间 :{GetTimmer()} / {LastTime} 触发次数：{TriggerCounter} ------------------------------>");
#endif
                if ( IsTriggerCountPass() && IsIntervalTimerPass() )
                {
                    DealDmg(battle,cmd);
#if UNITY_EDITOR
           FsBattleLogUnity.Log(battle, $"<--------------【Buff Affect】 Success Deal Dmg : {Data.P10DamageProp}  ------------------------------>");
#endif
                    AddTriggerCounter();
                    ResetInternalTimer();
                }else {

#if UNITY_EDITOR
           FsBattleLogUnity.Log(battle, $"<--------------【Buff Affect】 触发失败... 触发层数 {TriggerCounter} / {TriggerMaxCount} 触发间隔 : {TriggerInterval - IntervalTimerMSInt } / {TriggerInterval} ------------------------------>");
#endif  
                }
            }
        }

        public override void OnTurnEnd(FsBattleLogic battle, FsCmd cmd)
        {
            base.OnTurnEnd(battle, cmd);
            if ( TriggerType == BuffTriggerType.OnTurnEnd )
            {
#if UNITY_EDITOR
           FsBattleLogUnity.Log(battle, $"<--------------【Buff Affect】 BuffId : {Id} 持有者 : {Ownner?.DisplayName} 技能来源 :{SourceSkill?.Key} Buff类型 :{BuffType}  触发类型 :{TriggerType} 层数 :{Count} 时间 :{GetTimmer()} / {LastTime} 触发次数：{TriggerCounter} ------------------------------>");
#endif
                if ( IsTriggerCountPass() && IsIntervalTimerPass() )
                {
                    DealDmg(battle,cmd);
#if UNITY_EDITOR
           FsBattleLogUnity.Log(battle, $"<--------------【Buff Affect】 成功触发造成伤害 : {Data.P10DamageProp}  ------------------------------>");
#endif
                    AddTriggerCounter();
                    ResetInternalTimer();
                }else {
     

#if UNITY_EDITOR
           FsBattleLogUnity.Log(battle, $"<--------------【Buff Affect】 触发失败... 触发层数 {TriggerCounter} / {TriggerMaxCount} 触发间隔 : {TriggerInterval - IntervalTimerMSInt } / {TriggerInterval} ------------------------------>");
#endif               
                }
                
            }
        }

        public override BuffType BuffType => BuffType.DMG;
        public override string GetEffect()
        {
            return $"DMG: {Data.P10DamageProp}";
        }
    }
}
