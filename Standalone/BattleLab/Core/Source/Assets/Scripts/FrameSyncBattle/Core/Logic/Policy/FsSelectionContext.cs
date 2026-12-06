using System.Collections.Generic;

namespace FrameSyncBattle
{
    /// <summary>
    /// 一次交互决策的输入（观测快照）。纯 Core 数据，不含 UI/引擎类型。
    ///
    /// 数据来源约定（由 <see cref="FsSelectionContextBuilder"/> 装配）：
    /// - 候选：由页面/宿主在"候选已生成"之后传入（Core 的 BeforePopGameBlock 先写缓存再 PopEventBlock，
    ///   所以策略被调用时候选一定已就绪）；
    /// - 战斗态（AliveCount / AliveHpPct / SelectedSkillKeys / WaveIndex / MapLevelId）：由 Core API 直接读取；
    /// - 不采集"未来信息"（Mining 预生成成功序列、Scout 成功队列、随机种子），避免观测泄漏。
    /// </summary>
    public sealed class FsSelectionContext
    {
        /// <summary>决策种类（决定 returnCode 的编码方式）。</summary>
        public FsSelectionKind Kind = FsSelectionKind.Select;

        /// <summary>处理器名（如 "P10BattleEvent_Stat"），用于日志与路由核对。</summary>
        public string ProcessorName;

        /// <summary>FSM 事件块键（如 "P10BattleEvent_Stat_Block"）；路由表按它判定种类。</summary>
        public string BlockKey;

        /// <summary>当前波次内第几轮（0 基；多轮三选一/Scout 用）。</summary>
        public int RoundIndex;

        /// <summary>本轮总轮数（&lt;=1 表示单轮）。</summary>
        public int TotalCount = 1;

        /// <summary>事件 Id（Stat/Adventure/Pact/Scout 有；升级链为 0）。</summary>
        public long EventId;

        /// <summary>关卡 Id（来自 IWaveData.MapLevelId.Value；无波次数据时为 0）。</summary>
        public long MapLevelId;

        /// <summary>当前波次序号（IWaveData.WaveIndex；无波次数据时为 -1）。</summary>
        public int WaveIndex = -1;

        /// <summary>本次交互实际使用的稀有度（一律取 GE 的 UsedRarity，不自行重算）。</summary>
        public int UsedRarity;

        /// <summary>候选快照（按 slot 升序；可能为空 = 无候选/纯确认）。</summary>
        public List<FsSelectionOption> Options = new List<FsSelectionOption>();

        /// <summary>队伍存活生命百分比 [0,1]（存活单位 HpCurrent 之和 / HpMax 之和）。</summary>
        public float AliveHpPct;

        /// <summary>存活玩家单位数。</summary>
        public int AliveCount;

        /// <summary>已选卡 key 快照（battle.GetSelectedSkillKeys() 的拷贝，默认空数组不为 null）。</summary>
        public string[] SelectedSkillKeys = new string[0];

        /// <summary>决策发生时的逻辑帧号（用于 DecisionRecord；不属于观测特征）。</summary>
        public int Frame;

        /// <summary>候选数（0 表示无候选）。</summary>
        public int OptionCount
        {
            get { return Options == null ? 0 : Options.Count; }
        }

        /// <summary>可选候选数。</summary>
        public int SelectableCount
        {
            get
            {
                if (Options == null) return 0;
                int n = 0;
                for (int i = 0; i < Options.Count; i++)
                {
                    if (Options[i] != null && Options[i].Selectable) n++;
                }
                return n;
            }
        }

        /// <summary>安全取候选（越界/空返回 null）。</summary>
        public FsSelectionOption GetOption(int slot)
        {
            if (Options == null || slot < 0 || slot >= Options.Count) return null;
            return Options[slot];
        }

        /// <summary>是否"无真实决策"（无候选或全部不可选）。</summary>
        public bool HasNoChoice
        {
            get { return SelectableCount == 0; }
        }
    }
}
