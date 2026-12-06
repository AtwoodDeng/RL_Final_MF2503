namespace FrameSyncBattle
{
    /// <summary>
    /// Buff 数据 — 禁用类型，存储解析 [DIS]{X} 后的状态标记
    /// </summary>
    public class P10BuffDataDisable : P10BuffData
    {
        /// <summary>已映射到 FsUnitStateFlag 的禁用标记组合</summary>
        public FsUnitStateFlag DisableFlags;

        public override void P10BuffDataParse(string config)
        {
            if (!string.IsNullOrEmpty(config))
            {
                var disableConfig = FsBuffDisableConfig.Parse(config);
                DisableFlags = disableConfig.ToStateFlags();
            }
        }

        public override void CopyFrom(BuffData other)
        {
            base.CopyFrom(other);
            if (other is P10BuffDataDisable otherDisable)
            {
                DisableFlags = otherDisable.DisableFlags;
            }
        }
    }

    /// <summary>
    /// 禁用 Buff — 根据 [DIS]{X} 配置给目标挂载对应的 FsUnitStateFlag
    ///
    /// 配置格式：[DIS]{1|2|3|4}
    ///   1 = Disarm  → 禁止攻击 (CanAttack=false → Strategy 跳过 AttackSkill)
    ///   2 = Silence → 禁止施法 (CanCast=false → Strategy 跳过 FinalSkill)
    ///   3 = Root    → 禁止移动 (CanMove=false → Strategy 跳过 ChaseObject)
    ///   4 = Break   → 禁止被动 (CanPassive=false → Trigger 不执行)
    /// </summary>
    public class P10Buff_Disable : P10BuffBase
    {
        public const string TemplateId = "tmpl_buff_disable";
        public new P10BuffDataDisable Data { get; private set; }

        protected override void OnInitData(FsBattleLogic battle, BuffData data)
        {
            base.OnInitData(battle, data);
            Data = (P10BuffDataDisable)data;
        }

        protected override void OnAttach(FsBattleLogic battle)
        {
            base.OnAttach(battle);
            if (Data != null && Data.DisableFlags != 0)
            {
                Ownner.StateFlags.Attach(Data.DisableFlags);
            }
        }

        protected override void OnRefresh(FsBattleLogic battle, AddBuffRequest data, int changeCnt)
        {
            base.OnRefresh(battle, data, changeCnt);
            // 层数变化时无需额外处理 — StateFlags 用 counter 管理，Attach/Detach 已处理引用计数
        }

        protected override void OnDeAttach(FsBattleLogic battle)
        {
            base.OnDeAttach(battle);
            if (Data != null && Data.DisableFlags != 0)
            {
                Ownner.StateFlags.Detach(Data.DisableFlags);
            }
        }

        public override string GetEffect()
        {
            if (Data != null)
                return $"Disable: {Data.DisableFlags}";
            return "Disable";
        }
    }
}