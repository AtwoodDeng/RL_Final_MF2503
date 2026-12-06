namespace FrameSyncBattle
{

    public class P10BuffDataDot : P10BuffData
    {
        public P10DamageProp P10DamageProp;

        public override void P10BuffDataParse(string config)
        {
            // var prr = P10ConfigUtils.Split2ConfigProperty(config);
            // DamageStringCfg = prr[0];
            P10DamageProp = P10DamageProp.Parse(config);
        }
    }

    public class P10Buff_Dot : P10BuffBase
    {
        public const string TemplateId = "tmpl_buff_dot";
        public new P10BuffDataDot Data { get; private set; }
        protected override void OnInitData(FsBattleLogic battle, BuffData data)
        {
            base.OnInitData(battle, data);
            Data = (P10BuffDataDot) data;
        }

        protected float NextDotTime;
        
        protected override void OnAttach(FsBattleLogic battle)
        {
            base.OnAttach(battle);
            NextDotTime = battle.LogicTime + Data.TriggerInterval * 0.001f;
        }

        protected override void OnDeAttach(FsBattleLogic battle)
        {
            base.OnDeAttach(battle);
        }

        protected override void OnFrame(FsBattleLogic battle, float deltaTime, FsCmd cmd)
        {
            base.OnFrame(battle, deltaTime,cmd);
            if ( battle.LogicTime > NextDotTime )
            {
                NextDotTime = battle.LogicTime + Data.TriggerInterval * 0.001f;
                FsDamageInfo damageInfo = FsDamageInfo.CreateP10Damage(Source, SourceSkill, Ownner, Data.P10DamageProp);
                damageInfo.ReportOwner = ReportOwner;
                // 表现层判型键：优先用 Buff 的 UniqueId（同类 buff 跨等级共享），为空时回退配置 Key。
                damageInfo.SourceBuffKey = string.IsNullOrEmpty(UniqueId) ? Id : UniqueId;
                damageInfo.ExtraDamageBase = (Count-1) * 1000;
                battle.ProcessDamage(damageInfo,cmd);
                FsDamageInfo.Remove(damageInfo);
            }
        }

        public override BuffType BuffType => BuffType.Dot;
        public override string GetEffect()
        {
            return $"Dot: {Data.P10DamageProp}";
        }
    }
}
