namespace FrameSyncBattle
{
    /// <summary>
    /// 一次交互中的一个候选（只承载"做决策需要的信息"，不含 UI 状态）。
    ///
    /// 关键约定：
    /// - <see cref="Key"/> 是**持久身份**（跨表版本/跨局可追溯），格式由
    ///   <see cref="FsSelectionContextBuilder"/> 组合为 <c>eventId:layer:candidateKey[:charId]</c>；
    ///   <see cref="Slot"/> 只是"本次决策内的位置"，用于复现 returnCode，不可持久化。
    /// - <see cref="EnumChoice"/> 场景下 <see cref="Slot"/> 存放**枚举值**（不是序号），
    ///   <see cref="Key"/> 存放枚举名（如 "SkillSelection"），便于日志阅读。
    /// - <see cref="Binary"/> 仅用于标注 Adventure/Pact/Scout 这类"左右二选一"，
    ///   wire 编码与普通 Select(k=2) 完全一致（100/101），只影响日志与 UI 手法。
    /// </summary>
    public sealed class FsSelectionOption
    {
        /// <summary>本次决策内的候选位置（0 基）；EnumChoice 场景存放枚举值。</summary>
        public int Slot;

        /// <summary>持久身份 key（稳定、可跨版本对齐；见类型注释）。</summary>
        public string Key;

        /// <summary>作用角色：""=兜底卡，"ALL_PLAYER"=全体玩家，"TEAM"=队伍；其余为 characterId。</summary>
        public string CharacterId;

        /// <summary>候选层（SkillSelectionData.Layer；-1/0 表示不筛层）。</summary>
        public int Layer;

        /// <summary>技能逻辑类型（0=默认 1=基础技能 2=核心技能；对齐 BattleSkillSelectionItem.SkillLogicType）。</summary>
        public int SkillLogicType;

        /// <summary>卡面稀有度（BattleRarity 的整数值）。</summary>
        public int Rarity;

        /// <summary>幸运升级加级（GE 下发的 luckUpgrade[i]）。</summary>
        public int LuckLevel;

        /// <summary>本槽奖券数（GE 下发的 tickets[i]）。</summary>
        public int Ticket;

        /// <summary>权重（候选自带 Weight，可用于策略打分；默认 1）。</summary>
        public int Weight = 1;

        /// <summary>是否可选（Core 可判定条件：数据非空 + 目标角色在场；false 的槽位策略不得选）。</summary>
        public bool Selectable = true;

        /// <summary>是否属于"左右二选一"（Adventure/Pact/Scout）。</summary>
        public bool Binary;

        public FsSelectionOption()
        {
        }

        public FsSelectionOption(int slot, string key, string characterId, int rarity)
        {
            Slot = slot;
            Key = key;
            CharacterId = characterId;
            Rarity = rarity;
        }

        /// <summary>是否有可用 key（空 key 会让 hash/对拍失去意义）。</summary>
        public bool HasKey
        {
            get { return !string.IsNullOrEmpty(Key); }
        }

        public override string ToString()
        {
            return "slot=" + Slot + " key=" + (Key ?? "<null>") + " char=" + (CharacterId ?? "<null>") +
                   " rarity=" + Rarity + " selectable=" + Selectable;
        }
    }
}
