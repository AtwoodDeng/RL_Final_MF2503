using Game.Hotfix;
using PassiveInfo = FrameSyncBattle.FsBattleSkillParameterData_DefaultSkill.PassiveInfo;


namespace FrameSyncBattle
{

    public class TriggerActionCastSkillYellowData : TriggerActionData
    {

        public FsSkillCastInfoConfig SkillCastInfoConfig;
        public TriggerActionCastSkillYellowData( DRP10BattleTrigger config ) : base(config)
        {
        }

        public TriggerActionCastSkillYellowData(PassiveInfo info) : base(info)
        {
        }

        public override void P10TriggerDataParse(string actionCfg, string selectorCfg)
        {
            SkillCastInfoConfig = FsSkillCastInfoConfig.Parse(actionCfg);

        }

        public override string ToString()
        {
            return $"CastSkillYellow {SkillCastInfoConfig}";
        }

        override public ActionType GetActionType()
        {
            return ActionType.CastSkillYellow;
        }
    }

    public class TriggerActionor_CastSkillYellow : TriggerActionor
    {
        protected TriggerActionCastSkillYellowData m_Data;
        protected FsUnitLogic m_Unit;

        protected SkillCaster[] skillCaster;
        protected SkillBase parentSkill;
        protected FsTargetSelector parentSelector;
        protected FsTargetSelector randTargetSelector;
        public TriggerActionor_CastSkillYellow(FsBattleLogic battle, TriggerActionCastSkillYellowData data , FsUnitLogic unit , SkillBase parentSkill) 
        {
            m_Data = data;
            m_Unit = unit;

            skillCaster = new SkillCaster[m_Data.SkillCastInfoConfig.skillCastInfo.Length];
            for (int i = 0; i < skillCaster.Length; i++)
            {
                skillCaster[i] = SkillCaster.CreateSkillCaster(battle, m_Data.SkillCastInfoConfig.skillCastInfo[i]);
            }
            this.parentSkill = parentSkill;

            randTargetSelector = FsTargetSelector.Parse("[TAR]{1#1#1#1}");
            parentSelector = FsTargetSelector.Parse("[TAR]{5#1#1#0}");
        }

        public override void Deal(FsBattleLogic battle, FsCmd cmd, TriggerResult result, FsLinkableInfo parentInfo)
        {
            // Break（禁止被动触发）兜底：TriggerYellow 直接施放被动，不经过 TriggerBase 的
            // 单位 CanPassive 检查；这里按被动技能拥有者再拦一次，避免眩目期间仍放出被动。
            var passiveOwner = parentSkill != null ? parentSkill.Owner : m_Unit;
            if (passiveOwner == null || !passiveOwner.CanPassive())
            {
                return;
            }

            // cast skill
            if ( result.IsPass )
            {
                var nextTargets = P10Ext.SelectTarget(battle,randTargetSelector,parentInfo.GetSource(),parentSkill,parentInfo);
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle,$"@@@@@@@@@@@@【TriggerYellow进行【闪电标记】转移】 (来自技能{parentSkill?.Key??""}) {string.Join(",",m_Data.SkillCastInfoConfig.skillCastInfo)}@@@@@@@@@@@@@");
#endif
                var LightingBuffKey = FsBuffSingleCasterInfo.LightingBuffKey;
                var buffCount = parentInfo.GetTarget()?.GetBuffCount(battle,LightingBuffKey,parentInfo.GetSource())?? 0;



                if (buffCount > 0)
                {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle,$"@@@@@@@@@@@@【TriggerYellow 移除闪电标记】 (来自技能{parentSkill?.Key??""}) {string.Join(",",m_Data.SkillCastInfoConfig.skillCastInfo)}@@@@@@@@@@@@@");
#endif
                    var rmBuffConfig = FsBuffCasterConfig.Parse("[BUF]{"+LightingBuffKey+"#3#0#0#-999#0}");
                    P10Ext.CastBuff(battle, cmd, parentInfo, m_Unit, parentSkill, rmBuffConfig, parentSelector, result.ReportOwner);
                    
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle,$"@@@@@@@@@@@@【TriggerYellow 重新添加闪电标记】 (来自技能{parentSkill?.Key??""}) {string.Join(",",m_Data.SkillCastInfoConfig.skillCastInfo)}@@@@@@@@@@@@@");
#endif
                    var buffConfig = FsBuffCasterConfig.Parse("[BUF]{"+LightingBuffKey+"#3#0#0#"+buffCount+"#0}");
                    foreach (var target in nextTargets)
                    {
                        
                        var buffInfo = P10Ext.CreateBuffCastInfo(battle, m_Unit, target, buffConfig , parentInfo, parentSkill);
                        if (buffInfo == null) continue;
                        buffInfo.ReportOwner = result.ReportOwner;
                        

                        battle.ProcessBuff(  buffInfo, cmd , false , false);
                        
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle,$"@@@@@@@@@@@@【TriggerYellow进行[技能施放]】 (来自技能{parentSkill?.Key??""}) {string.Join(",",m_Data.SkillCastInfoConfig.skillCastInfo)}@@@@@@@@@@@@@");
#endif
                        // 非池化链快照：buffInfo 是池化对象，异步施放技能的伤害回调需经快照上溯识别触发技能
                        var chain = FsChainSnapshot.Build(buffInfo, parentSkill, m_Unit, result.ReportOwner);
                        for (int i = 0; i < skillCaster.Length; i++)
                        {


                            skillCaster[i].CastPasvSkill(battle, cmd, m_Unit, chain);
                        }

                        FsBuffCastInfo.Remove(buffInfo);
                        
                    }
                    

                }

            }
        }
        public override void OnRemove(FsBattleLogic battle)
        {
            m_Data = null;
        }

    }
}
