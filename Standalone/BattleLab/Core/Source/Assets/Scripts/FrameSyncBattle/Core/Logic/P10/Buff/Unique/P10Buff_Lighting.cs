using System.Linq;

namespace FrameSyncBattle
{

    public class P10BuffDataLighting : P10BuffData
    {
        public const string TemplateId = "tmpl_buff_lighting";
        public override void P10BuffDataParse(string config)
        {
        }

        public override void CopyFrom(BuffData other)
        {
            base.CopyFrom(other);

            if ( other is P10BuffDataLighting propertyOther )
            {
                this.CopyFrom(propertyOther);
            }
        }

        public void CopyFrom(P10BuffDataLighting other)
        {
            base.CopyFrom(other);
        }
    }

    public class P10Buff_Lighting : P10BuffBase
    {
        public const string TemplateId = "tmpl_buff_lighting";
        public new P10BuffDataLighting Data { get; private set; }

        protected override void OnInitData(FsBattleLogic battle, BuffData data)
        {
            base.OnInitData(battle, data);
            Data = (P10BuffDataLighting) data;
        }

        protected override void OnAttach(FsBattleLogic battle)
        {
            base.OnAttach(battle);

#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle, $"【闪电标记附加】({Data.Id}) 目标{Ownner?.DisplayName} 层数 {Count}");
#endif

        }

        protected override void OnRefresh(FsBattleLogic battle, AddBuffRequest data, int changeCnt)
        {
            base.OnRefresh(battle, data, changeCnt);

            
        }

        protected override void OnDeAttach(FsBattleLogic battle)
        {
            base.OnDeAttach(battle);

#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle, $"【光照Buff移除】({Data.Id}) 目标{Ownner?.DisplayName} 层数 {Count}");
#endif
        }

        public override BuffType BuffType => BuffType.Lighting;
        public override string GetEffect()
        {
            return $"Lighting: Count {Count}";
        }
    }
}
