using System.Linq;

namespace FrameSyncBattle
{

    public class P10BuffDataProperty : P10BuffData
    {
        public FsUnitPropertyModifyConfig Config;
        public override void P10BuffDataParse(string config)
        {
            Config = FsUnitPropertyModifyConfig.Parse(config);
        }

        public override void CopyFrom(BuffData other)
        {
            base.CopyFrom(other);

            if ( other is P10BuffDataProperty propertyOther )
            {
                this.CopyFrom(propertyOther);
            }
        }
        
        public void CopyFrom(P10BuffDataProperty other)
        {
            base.CopyFrom(other);

            this.Config = FsUnitPropertyModifyConfig.Clone(other.Config);
        }
    }
    
    public class P10Buff_Property : P10BuffBase
    {
        public const string TemplateId = "tmpl_buff_property";
        public new P10BuffDataProperty Data { get; private set; }

        /// <summary>
        /// 属性里"实际含了多少层"，与 <see cref="BuffBase.Count"/> 解耦。
        ///
        /// 为什么不能直接用 Count：SoftRemove 在 Buff 到期时会先把 Count 扣成 0 再走移除，
        /// OnDeAttach 若按 Count 回退就会退 0（历史缺陷：BUF_CSL_Crit_Charge 的 +400% 攻速永久残留）。
        /// 本字段只由 施加(OnAttach) / 层数变化(OnLayerChanged) 增减，是最可靠的"待回退量"。
        /// </summary>
        private int m_appliedLayer;

        protected override void OnInitData(FsBattleLogic battle, BuffData data)
        {
            base.OnInitData(battle, data);
            Data = (P10BuffDataProperty) data;
        }

        protected override void OnAttach(FsBattleLogic battle)
        {
            base.OnAttach(battle);

#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle, $"【属性Buff附加】({Data.Id}) 目标{Ownner?.DisplayName}");
#endif

            foreach (var modify in Data.Config.modifiers)
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $"附加前属性 {modify.Property}  值: {Ownner.Property.Get(modify.Property)}");
#endif
                var delta = (modify.Value + ExtraValuePct) * this.Count;
                Ownner.Property.Modify(modify.Property,modify.OpType,modify.Lv, delta);
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $"附加后属性 {modify.Property}  值: {Ownner.Property.Get(modify.Property)}");
#endif
            }

            m_appliedLayer = this.Count;
            RaiseGainPropertyBuff(battle, this.Count, isRefresh: false);
        }

        /// <summary>
        /// 层数发生实际变化（施放叠层/削减、到期衰减）→ 属性同步增减，并维护账本。
        /// 这是本类**唯一**的层数驱动效果出口；不要在各处自行按 Count 施加。
        /// </summary>
        protected override void OnLayerChanged(FsBattleLogic battle, int delta)
        {
            base.OnLayerChanged(battle, delta);
            if (delta == 0) return;

#if UNITY_EDITOR
            // 到期衰减/施放削减的属性变化落在这里（不再走 OnRefresh），战斗日志需要能看到前后值
            FsBattleLogUnity.Log(battle, $"【属性层数变化】({Data.Id}) 目标{Ownner?.DisplayName} 层数{delta:+#;-#;0} 账本{m_appliedLayer}");
#endif

            foreach (var modify in Data.Config.modifiers)
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $"变化前属性 {modify.Property}  值: {Ownner.Property.Get(modify.Property)}");
#endif
                var value = (modify.Value + ExtraValuePct) * delta;
                Ownner.Property.Modify(modify.Property, modify.OpType, modify.Lv, value);
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle, $"变化后属性 {modify.Property}  值: {Ownner.Property.Get(modify.Property)}");
#endif
            }

            m_appliedLayer += delta;

            // 飘字口径（沿用 2026-09-23_属性Buff计数器飘字_Plan 的 T2/T3）：
            //   层数削减（含到期衰减掉层，Count 仍 > 0）→ 飘（isRefresh）；
            //   整条移除导致的回归（Count 已为 0）→ 按 IsRemoval 上报，表现层默认不显示。
            // 说明：OnAttach / Refresh 之后 Count 恒 >= 1（GetValidCount 下限为 1），
            // 因此这里 Count == 0 只可能来自 SoftRemove 的"硬移除"分支。
            bool isRemoval = this.Count == 0;
            RaiseGainPropertyBuff(battle, delta, isRefresh: !isRemoval, isRemoval: isRemoval);
        }

        protected override void OnRefresh(FsBattleLogic battle, AddBuffRequest data, int changeCnt)
        {
            base.OnRefresh(battle, data, changeCnt);
            // 属性施加已统一到 OnLayerChanged（Refresh 会调用它）。此处不再改属性，避免双重施加。
        }

        /// <summary>把「本次真正生效的属性增量」快照成事件，交给表现层飘字。</summary>
        private void RaiseGainPropertyBuff(FsBattleLogic battle, int cnt, bool isRefresh, bool isRemoval = false)
        {
            if (battle == null || Ownner == null) return;
            if (Data?.Config.modifiers == null || Data.Config.modifiers.Length == 0) return;
            if (cnt == 0) return;   // 无净变化不飘（cnt<0 是层数削减/移除，照常飘负向）

            // 惰性构造：无有效增量时不产生 GC
            FsUnitPropertyModify[] deltas = null;
            for (int i = 0; i < Data.Config.modifiers.Length; i++)
            {
                var m = Data.Config.modifiers[i];

                // 只飘 Add / Pct。Cover(2) 是「覆盖语义」、CounterAdd(3)/CounterPct(4) 属被动计数器
                // （tmpl_buff_property 不会走它们，TranslatePropertyModify 也无法表达），三者统一跳过。
                if (m.OpType != NumericOperation.Add && m.OpType != NumericOperation.Pct) continue;

                int v = (m.Value + ExtraValuePct) * cnt;
                if (v == 0) continue;

                deltas ??= new FsUnitPropertyModify[Data.Config.modifiers.Length];
                deltas[i] = new FsUnitPropertyModify { Property = m.Property, OpType = m.OpType, Lv = m.Lv, Value = v };
            }
            if (deltas == null) return;

            // 统一发包口（全工程唯一 GameEvent.Create<GE_AnyUnitGainPropertyBuff>）
            P10Ext.RaiseGainPropertyBuffEvent(battle, Ownner, deltas,
                key: Data.Id, layer: this.Count, isRefresh: isRefresh, isRemoval: isRemoval,
                buffUniqueId: Data.UniqueId);
        }

        protected override void OnDeAttach(FsBattleLogic battle)
        {
            base.OnDeAttach(battle);
            
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle, $"【属性Buff移除】({Data.Id}) 目标{Ownner?.DisplayName}");
#endif

            // 按【账本】回退，而不是按 Count：SoftRemove 在到期时会把 Count 扣成 0 再走移除，
            // 若按 Count 回退就会退 0。正常情况下层数已在到期/削减时通过 OnLayerChanged 同步回退，
            // 此处 m_appliedLayer 通常为 0；若仍有剩余（死亡/强制清空等路径）在这里一次性还清。
            if (m_appliedLayer != 0)
            {
                foreach (var modify in Data.Config.modifiers)
                {
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle, $"移除前属性 {modify.Property}  值: {Ownner.Property.Get(modify.Property)}");
#endif
                    var delta = -(modify.Value + ExtraValuePct) * m_appliedLayer;
                    Ownner.Property.Modify(modify.Property,modify.OpType,modify.Lv, delta);
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle, $"移除后属性 {modify.Property}  值: {Ownner.Property.Get(modify.Property)}");
#endif
                }
            }

            // 移除导致的属性回归：仍发事件（IsRemoval=true），由表现层 m_FlyPropertyBuffOnRemoval 决定是否显示（默认不显示）
            RaiseGainPropertyBuff(battle, -m_appliedLayer, isRefresh: false, isRemoval: true);
            m_appliedLayer = 0;
        }

        public override BuffType BuffType => BuffType.Property;
        public override string GetEffect()
        {
            return $"Property: {Data.Config} ExtraValue {ExtraValuePct}";
        }
    }
}