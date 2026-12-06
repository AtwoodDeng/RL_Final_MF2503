using System;
using System.Collections.Generic;
using Game.Hotfix;
using GameFramework.Fsm;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10战斗事件_Stat Processor
    ///
    /// 流程（按事件 Model 是否为空分支）：
    /// 有 Model: P10EventEnter → WaitAllPlayer → MoveTransition → SpawnSceneEntity → UIStatPage → Stat_State → BuffResolve → FinishEvent
    /// 无 Model: P10EventEnter → WaitAllPlayer → MoveStart → UIStatPage → Stat_State → BuffResolve → FinishEvent
    ///
    /// Stat_State 复用 Buff 选择流程：
    /// - 直接计算稀有度（不从缓存读取）
    /// - 获取幸运升级和 Buff 选项
    /// - 发送 GE_BattlePhase_BuffEvent 到 UI
    /// - 玩家选择后应用 Buff 到实体
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Stat_Processor : FsBattleWave_Processor_Base
    {
        public override Type GetStartState(FsBattleLogic battle)
        {
            return typeof(FsBattleWave_P10EventEnter_State);
        }

        public override string GetProcessorName()
        {
            return "P10BattleEvent_Stat";
        }

        public override List<FsmState<FsBattleWave_StateManager>> GetStateList(FsBattleLogic battle)
        {
            var sl = new List<FsmState<FsBattleWave_StateManager>>();

            var setting = battle.P10DataService.GetBattleSetting();

            var p10EventEnter = new FsBattleWave_P10EventEnter_State(this, battle);
            var waitAllUnit = new FsBattleWave_WaitAllPlayer_State(this, battle);
            var moveTrans = new FsBattleWave_MoveTransition_State(this, battle);
            var moveStart = new FsBattleWave_MoveStart_State(this, battle);
            var spawnSceneEntity = new FsBattleWave_P10BattleEvent_SpawnSceneEntity_State(this, battle);
            var bcUShowInfo = new FsBattleWave_P10BattleEvent_BCUShowInfo_State(this, battle);
            var nextWaveBtnUIReply = new FsBattleWave_NextWaveButtonUIReply_State(this, battle);
            var statState = new FsBattleWave_P10BattleEvent_Stat_State(this, battle);
            var buffResolve = new FsBattleWave_BuffEvent_Resolve_State(this, battle);
            var resolveSceneEntity = new FsBattleWave_P10BattleEvent_ResolveState(this, battle);
            var finishEvent = new FsBattleWave_FinishWave_FinishEvent_State(this, battle);

            nextWaveBtnUIReply.SetEventBlockKey("P10BattleEvent_Stat_NextWaveBtn_Block");
            statState.SetEventBlockKey("P10BattleEvent_Stat_Block");
            resolveSceneEntity.SetHasModel(true);

            // Model 检查: 从 DR EventModel 列读取，为空则走短路径
            var p10Wave = this.Data as WaveData_P10BattleEvent;
            string eventModel = FsBattleWave_P10BattleEvent_SpawnSceneEntity_State.GetEventModel(battle, p10Wave);
            bool hasModel = !string.IsNullOrEmpty(eventModel);

            // 同一波内多次三选一：次数来自 DRP10BattleEventStat.Count（表列「选择次数」，默认 1 = 现状单次）。
            // Count <= 1 时 RepeatUIReply 只跑一轮，行为与旧版单次三选一完全一致（纯增量）。
            var statData = p10Wave != null ? battle.DataService.GetBattleEventStatData(p10Wave.EventIndex) : null;
            int statSelectCount = statData != null ? UnityEngine.Mathf.Max(1, statData.Count) : 1;
            statState.SetRepeatTime(statSelectCount);


            p10EventEnter.SetNext(waitAllUnit);
            waitAllUnit.SetNext(bcUShowInfo);

            if (hasModel)
            {
                bcUShowInfo.SetNext(moveTrans);
                moveTrans.SetNext(battle, spawnSceneEntity, setting.P10Event_TransitionTime);
                spawnSceneEntity.SetNext(nextWaveBtnUIReply);
                nextWaveBtnUIReply.SetNext(statState);
            }
            else
            {
                bcUShowInfo.SetNext(moveStart);
                moveStart.SetNext(battle, nextWaveBtnUIReply);
                nextWaveBtnUIReply.SetNext(statState);
            }

            statState.SetNext(buffResolve);
            if (hasModel)
            {
                buffResolve.SetNext(resolveSceneEntity, 0);
                resolveSceneEntity.SetNext(finishEvent, setting.P10Event_ResultDuration);
            }
            else
            {
                buffResolve.SetNext(finishEvent, 0);
            }

            sl.Add(p10EventEnter);
            sl.Add(waitAllUnit);
            sl.Add(moveTrans);
            sl.Add(moveStart);
            sl.Add(spawnSceneEntity);
            sl.Add(bcUShowInfo);
            sl.Add(nextWaveBtnUIReply);
            sl.Add(statState);
            sl.Add(buffResolve);
            sl.Add(resolveSceneEntity);
            sl.Add(finishEvent);

            return sl;
        }

        public override string GetEventBlockKey()
        {
            if (fsmManager.Fsm.CurrentState is FsBattleWave_WaitUIReply_State state)
                return state.GetEventBlockKey();
            return "EventBlock";
        }
    }



    /// <summary>
    /// P10 Battle Event Stat State - 属性事件（复用 Buff 选择流程）
    ///
    /// 与 UpgradeBuff_State 的区别：
    /// - 稀有度直接计算（参考 UpgradeSkillSelectionOnly_State），不从缓存读取
    /// - 使用 isDefaultUpgrade: false（P10 事件上下文）
    ///
    /// 同一波内多次三选一（继承 RepeatUIReply，参考 Scout / 旧 BuffEvent_ShowUI_State）：
    /// - 轮次总数 = DRP10BattleEventStat.Count（表列「选择次数」，处理器 SetRepeatTime 传入）
    /// - 每轮 BeforePopGameBlock 重新抽卡 + 重发 GE，AfterResponse 结算本轮后由基类 NextState() 决定
    ///   是回到自身再来一轮（index &lt; MaxRepeatCount）还是切到 buffResolve 收尾
    /// - 第 1 轮（index == 0）随机种子与单次三选一完全一致；第 2 轮起按 RoundRandSeedOffset 错开
    ///
    /// 流程：
    /// BeforePopGameBlock: 计算稀有度 → 获取幸运升级 → 获取三选一候选 → 生成奖券 → 发送 GE_BattlePhase_BattleEventUIStatPage（带轮次）
    /// AfterResponse: 获取选中项 → 应用到实体 → 添加奖券 → 发送 GE_BattlePhase_BuffEventResolve（最后一轮后收尾）
    /// </summary>
    public class FsBattleWave_P10BattleEvent_Stat_State : FsBattleWave_RepeatUIReply_State
    {
        /// <summary>
        /// 同一波内多轮三选一时的轮次种子偏移（与 Scout 的 RandSeedOffset 同量级）。
        /// 只作用于第 2 轮及以后：保证 Count == 1 时随机结果与旧版逐位一致（向后兼容），
        /// 同时避免同一波内每轮抽到一模一样的候选（属性池无跨轮去重，种子相同必然重复）。
        /// </summary>
        private const int RoundRandSeedOffset = 7919;

        /// <summary>本次 Stat 事件的三选一类型（BeforePopGameBlock 时按 StatData.SelType 确定）</summary>
        private P10UpgradeMode m_SelType = P10UpgradeMode.None;

        /// <summary>本次 Stat 事件的筛选层级（-1 = 不筛选；BeforePopGameBlock 时按 StatData.Layer 确定）</summary>
        private int m_Layer = -1;

        /// <summary>本次 Stat 事件选择后的结算文案，来自 P10BattleEventStat.ResultDesc。</summary>
        private string m_ResultDesc = string.Empty;

        /// <summary>本次 Stat 事件的稀有度来源（BeforePopGameBlock 时按 StatData.RarityUsage 确定）</summary>
        private RarityUsageType m_RarityUsage = RarityUsageType.Event;

        /// <summary>本次 Stat 事件实际使用的稀有度（按 RarityUsage 解析后缓存，供 UI 背景/分析共用）</summary>
        private BattleRarity m_UsedRarity = BattleRarity.Common;

        /// <summary>事件行 Key（DRP10BattleEventStat.Key；BeforePopGameBlock 时缓存，供【事件结算】行使用）</summary>
        private string m_EventKey = string.Empty;

        /// <summary>本轮结算实际生效的效果摘要（结算过程中累积，结束时一次性输出【事件结算】行）</summary>
        private readonly List<string> m_SettleEffects = new List<string>();

        /// <summary>
        /// 本次是「刷新重随」pop：跳过稀有度解析，复用 <see cref="m_UsedRarity"/> 与已缓存的稀有度。
        ///
        /// 【为什么必须复用】Stat 事件的稀有度在首次弹出时已经按 RarityUsage 解析并
        /// UpdateUpgradeSelectionCache 缓存下来（上锁文件 LockedRarity / System 稀有度 /
        /// 表配稀有度）。刷新只应重摇「候选与幸运」，不应把已经定好的基础品质重新摇一遍，
        /// 否则同一轮三选一会出现「刷新后品质跳变」——玩家视角是越刷越赚，且与升级链
        /// （稀有度来自缓存、刷新不重置）的语义不一致。
        ///
        /// 生命周期：OnRefreshReroll 置 true → 下一次 BeforePopGameBlock 消费一次 → NextState 清零。
        /// </summary>
        private bool m_SkipRarityResolve = false;

        /// <summary>
        /// SelType=9（单角色随机属性）同一事件 Count 多轮：本事件已出过卡的角色。
        /// 下一轮优先从剩余角色里选（剔除后为空 → P10Ext 回退全池，允许重复）。
        /// </summary>
        private readonly HashSet<string> m_SelectedCharactersThisEvent = new HashSet<string>();

        /// <summary>SelType=9：每轮最终锁定的角色（刷新重抽不换人，只重抽该角色的 3 张卡）。</summary>
        private readonly Dictionary<int, string> m_RoundCharacterIds = new Dictionary<int, string>();

        public FsBattleWave_P10BattleEvent_Stat_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
            SetEventBlockKey("P10BattleEvent_Stat");
        }

        /// <summary>Stat 事件链支持三选一刷新（消耗全局共享刷新次数池）。</summary>
        protected override bool SupportsRefresh { get { return true; } }

        /// <summary>
        /// 刷新重随：复用已解析的基础稀有度与缓存，只重摇幸运升级与候选。
        ///
        /// 注意这里**不**重置 index —— 刷新是同一轮的重新抽取，不是新一轮选择。
        /// </summary>
        protected override void OnRefreshReroll(FsBattleLogic battle, FsCmd cmd)
        {
            m_SkipRarityResolve = true;
        }

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            // 本次 pop 是否来自「刷新重随」（消费后下面稀有度分支会清零）。
            bool isRefreshReroll = m_SkipRarityResolve;
            // 同一波内连续多次三选一：index = 本轮序号（0 起），MaxRepeatCount = 表里配的 Count。
            // 第 1 轮沿用波次种子，第 2 轮起按轮次偏移（否则每轮候选完全相同）。
            //
            // 刷新重随（三选一「刷新」按钮）在同一 index 内重抽：只靠 TotalRefreshConsumed 错开种子。
            // TotalRefreshConsumed 是整场累计消耗数（只增不减、每场从 0 起），
            // 回放时由同一 BlockReturn 序列（若干次 666 + 最终选择）重演出同一个值，
            // 因此实时/回放种子天然一致。全部为 0 时退化为原来的 baseSeed（旧回放逐位兼容）。
            var refreshUsed = battle.GlobalDynamicService != null ? battle.GlobalDynamicService.GetTotalRefreshConsumed() : 0;
            var refreshSeedOffset = battle.P10DataService != null ? battle.P10DataService.GetBattleSetting().RefreshRandSeedOffset : 0;
            var baseSeed = Owner.Processor.GetWaveRandomSeed();
            var randomSeed = baseSeed;
            if (index != 0)
            {
                randomSeed += index * RoundRandSeedOffset;
            }
            if (refreshUsed != 0)
            {
                randomSeed += refreshUsed * refreshSeedOffset;
            }

            var p10EventWave = Owner.Processor.Data as WaveData_P10BattleEvent;
            var eventId = p10EventWave != null ? p10EventWave.EventIndex : new BattleWaveEventID(0);
            var mapId = Owner.Processor.GetMapLevelID();

            // 获取 StatData 和 eventId（从 WaveData 的 EventIndex 取），确定三选一类型
            var statData = battle.DataService.GetBattleEventStatData(eventId);

            if (statData == null)
            {
                m_SelType = P10UpgradeMode.None;
                UnityEngine.Debug.LogError($"[P10BattleEvent_Stat][Trace] ② StatData 缺失: eventId={eventId.Value} → 回落 SelType=Default / Layer=-1 / Rarity=Common / RarityUsage=Event。请检查 DRP10BattleEventStat 是否存在该行");
            }
            else
            {
                m_SelType = statData.SelType;
            }

            // 记录筛选层级（-1 = 不筛选；statData 缺失时回落 -1，兼容旧数据）
            m_Layer = statData != null ? statData.Layer : -1;
            m_ResultDesc = statData != null ? statData.ResultDesc ?? string.Empty : string.Empty;
            m_EventKey = statData != null ? (statData.Key ?? string.Empty) : string.Empty;

            // 稀有度来源由 StatData.RarityUsage 决定（0 = 事件稀有度 / 1 = 系统稀有度），见 ResolveRarity
            m_RarityUsage = statData != null ? statData.RarityUsage : RarityUsageType.Event;

            BattleRarity rarity;
            if (m_SkipRarityResolve)
            {
                // 刷新重随：复用首轮已解析并缓存的基础品质，不重摇。
                // （m_UsedRarity 就是首轮结果；UpgradeSelectionCache 也已经是同一个值，
                //   这里既不 ResolveRarity 也不 UpdateUpgradeSelectionCache，避免品质跳变。）
                rarity = m_UsedRarity;
                m_SkipRarityResolve = false;
            }
            else
            {
                rarity = ResolveRarity(battle, statData, randomSeed, p10EventWave);
                m_UsedRarity = rarity;

                bool useSystemRarity = m_RarityUsage == RarityUsageType.System;
                if (statData != null && !useSystemRarity && (int)statData.RarityUsage != (int)RarityUsageType.Event)
                {
                    UnityEngine.Debug.LogWarning($"[P10BattleEvent_Stat][Trace] ③ RarityUsage={statData.RarityUsage}({(int)statData.RarityUsage}) 非法（仅支持 0=事件稀有度 / 1=系统稀有度）→ 已按事件稀有度处理，请检查配置表");
                }

                // 缓存稀有度
                BattleEventUtility.UpdateUpgradeSelectionCache(rarity: (int)rarity);
            }

            // 幸运升级：layer == -1（无层筛选）通常保留幸运升级；layer != -1（按层筛选）时固定全 0，三张卡统一按事件稀有度生成；
            // SkillUnlock（技能解锁）/ CharacterUpgrade（角色升级）无视稀有度，幸运升级无意义 → 同样固定全 0，避免 UI 显示"幸运却无效果"；
            // 单阵营（11-15）/ 单职业（21-23）卡池与 Class(3)/Job(8) 同口径不吃幸运 → 同样固定全 0（白名单本就不含这些模式，此处显式清零保证 Trace 日志与 UI 一致）
            var luckUpgrade = P10Ext.GetUpgradeOption(battle, rarity, randomSeed, m_SelType);

            string luckClampReason = null;
            // AutoGenSkill / CharacterProperty 不使用 Layer 筛选（无表行 / 属性卡池无层筛选）。固定品质事件只要 Layer=-1 也保留幸运升级；
            // 弹窗边框会按候选品质减去 luckyLevel 后的基础品质显示。
            if (m_Layer != -1 && m_SelType != P10UpgradeMode.AutoGenSkill && m_SelType != P10UpgradeMode.CharacterProperty)
                luckClampReason = $"layer={m_Layer}≠-1（按层筛选，三张卡统一按事件稀有度生成）";
            else if (m_SelType == P10UpgradeMode.SkillUnlock)
                luckClampReason = "SkillUnlock（无视稀有度，幸运升级无意义）";
            else if (m_SelType == P10UpgradeMode.CharacterUpgrade)
                luckClampReason = "CharacterUpgrade（无视稀有度，幸运升级无意义）";
            else if (m_SelType.IsClassCampMode() || m_SelType.IsSingleJobMode())
                luckClampReason = "ClassCamp/Job（单阵营/单职业卡池不吃幸运，与 Class=3/Job=8 同口径）";

            if (luckClampReason != null)
            {
                for (int i = 0; i < luckUpgrade.Count; i++)
                    luckUpgrade[i] = 0;
            }

            // ④ 幸运升级 + 数量校验：GetSkillSelectionByCharacterV2 要求 luckUpgrade.Length == selectCount，否则直接返回空候选
            var selectCount = Cfg.Ins.Battle.GetSkillSelectionCount();
            if (luckUpgrade.Count != selectCount)
            {
                UnityEngine.Debug.LogError($"[P10BattleEvent_Stat][Trace] ④ 数量不匹配: luckUpgrade.Length={luckUpgrade.Count} != SelectCount={selectCount} → SkillSelection/SkillUnlock/CharacterUpgrade 三个分支会直接返回空候选（V2 内部已 LogError）");
            }

            // 缓存幸运升级（供 AfterResponse 构造 FsSelectionDoneInfo 时填 LuckUpgradeLevel）
            BattleEventUtility.UpdateLuckUpgradeCache(luckUpgrade.ToArray());

            // 根据稀有度和幸运升级获取三选一候选
            // （按 SelType 切换：0/1=属性 2=技能 3=体系 4=技能解锁 5=角色升级 6=AutoGen 8=职业技能
            //   9=单角色随机属性（AutoGen 路线） 11-15=单阵营体系卡（值 = HeroCamp Id） 21-23=单个职业技能卡（→ JobType 1/5/6）；
            //   4/5 与升级模式侧共用 P10Ext 的同一对接口，行为完全一致）

            // 候选接口会"就地"修改传入的幸运数组（某英雄没有目标品质合法牌时把该位清零），
            // 这里单独开一份数组传入，调用后与缓存值对比即可看出"实际生效的幸运"与"UI 显示的幸运"是否一致。
            int[] luckForCall = luckUpgrade.ToArray();

            // SelType=9 同一事件 Count 多轮轮换 / 刷新锁定：
            // - 首轮且不是刷新 → 清空本事件的已选角色；
            // - 同一 index 重入（刷新）→ 锁定该轮已选角色，只重抽该角色的 3 张卡（不换人）；
            // - 其余轮次 → 排除本事件已出过卡的角色（剩余为空时 P10Ext 内部回退全池 = 允许重复）。
            string lockedCharacterId = null;
            ICollection<string> excludedCharacterIds = null;
            if (m_SelType == P10UpgradeMode.CharacterProperty)
            {
                if (index == 0 && !isRefreshReroll)
                {
                    m_SelectedCharactersThisEvent.Clear();
                    m_RoundCharacterIds.Clear();
                }
                if (m_RoundCharacterIds.TryGetValue(index, out string locked))
                {
                    lockedCharacterId = locked;
                }
                else
                {
                    excludedCharacterIds = m_SelectedCharactersThisEvent;
                }
            }

            List<BattleSkillSelectionItem> selItems;
            switch (m_SelType)
            {
                case P10UpgradeMode.Skill:
                    selItems = P10Ext.GetSkillSelectionItemByRarity(battle, (int)rarity, randomSeed, luckForCall, m_Layer);
                    // 正常技能池：按 BattleSetting.AutoGenSkillAppearRate 逐槽概率替换为 PMO 自动生成卡
                    selItems = P10Ext.ApplyAutoGenSkillAppearRate(battle, selItems, (int)rarity, luckForCall, randomSeed);
                    break;
                case P10UpgradeMode.AutoGenSkill:
                    // 自动生成技能：只出 PMO 自动生成卡（英雄独立规划，与技能池是否有合法牌无关）
                    selItems = P10Ext.GetAutoGenSelectionItemsByRarity(battle, (int)rarity, randomSeed, luckForCall, m_Layer);
                    break;
                case P10UpgradeMode.CharacterProperty:
                    // 单角色随机属性三选一（SelType=9，AutoGen 路线）：先随机选 1 个存活我方角色，再为该角色生成 3 张 AutoGen 属性卡
                    //（三张卡 characterId 相同、结算只作用该角色；品质走等级稀有度表；逐槽基础+幸运；保证张数）
                    // Count 多轮：每轮换一个本事件尚未出过卡的角色；刷新重抽锁定同一角色。
                    selItems = P10Ext.GetSingleCharacterAutoGenItemsEx(battle, (int)rarity, randomSeed, luckForCall, m_Layer,
                        excludedCharacterIds, lockedCharacterId, out string pickedCharacterId);
                    if (!string.IsNullOrEmpty(pickedCharacterId))
                    {
                        m_RoundCharacterIds[index] = pickedCharacterId;
                        m_SelectedCharactersThisEvent.Add(pickedCharacterId);
                    }
                    break;
                case P10UpgradeMode.Class:
                    // 体系三选一：不按稀有度筛选，主池按 ParentSkill=SS 前置筛选（同 P10Ext.HasClassSelectionParentSsPicked）；
                    // 本层派系卡不够时回退到"全部派系技能（不限层）"补位；是否按 ClassType（流派）去重由
                    // BattleSetting.ClassSelectionTypeDedupe 控制（1 = 同流派最多 1 张；0/缺省 = 不去重，可出多张）；前置 SS 始终必须满足
                    selItems = P10Ext.GetClassSelectionItemsByParent(battle, randomSeed, m_Layer);
                    break;
                case P10UpgradeMode.Job:
                    // 职业技能三选一：不按稀有度筛选；前置 SS 必须满足 + 编队职业人数定档
                    //（0–1 人 → 0/1 门槛档、2 人 → 2 人档、≥3 人 → 3 人档；低档不参与）；
                    // 槽内按 BattleSetting.JobSelectionTierWeights 档位权重加权，JobType 去重由 JobSelectionTypeDedupe 控制
                    selItems = P10Ext.GetJobSelectionItemsByParent(battle, randomSeed, m_Layer);
                    break;
                case P10UpgradeMode.ClassCamp11:
                case P10UpgradeMode.ClassCamp12:
                case P10UpgradeMode.ClassCamp13:
                case P10UpgradeMode.ClassCamp14:
                case P10UpgradeMode.ClassCamp15:
                {
                    // 单个阵营技能三选一（SelType 11-15，值 = HeroCamp Id → ClassType = 值 - 10）：
                    // 候选池硬过滤到该阵营体系卡（前置 SS / 阵营人口门槛 / Layer 照旧，ClassType 去重强制关闭）；
                    // 该阵营无可用卡（含 ClassType=5 当前无卡）→ 空候选 → 本轮跳过
                    var campClassType = m_SelType.ToClassType();
                    if (campClassType == ClassSelectionClassType.None)
                    {
                        UnityEngine.Debug.LogError($"[P10BattleEvent_Stat] 阵营 SelType={(int)m_SelType} 无法映射 ClassType → 本轮不出卡（请检查 SelType 11-15 取值）");
                        selItems = new List<BattleSkillSelectionItem>();
                    }
                    else
                    {
                        selItems = P10Ext.GetClassSelectionItemsByParent(battle, randomSeed, m_Layer, filterClassType: campClassType);
                    }
                    break;
                }
                case P10UpgradeMode.JobWatch:
                case P10UpgradeMode.JobSupport:
                case P10UpgradeMode.JobBlade:
                {
                    // 单个职业技能三选一（SelType 21-23 → JobType 21→守望1 / 22→赋能5 / 23→利刃6）：
                    // 候选池硬过滤到该职业卡（前置 SS / 编队职业人数定档 / Layer 照旧，JobType 去重强制关闭）；
                    // 该职业无可用卡 → 空候选 → 本轮跳过
                    var singleJobType = m_SelType.ToJobType();
                    if (singleJobType == JobSelectionJobType.None)
                    {
                        UnityEngine.Debug.LogError($"[P10BattleEvent_Stat] 职业 SelType={(int)m_SelType} 无法映射 JobType → 本轮不出卡（请检查 SelType 21-23 取值）");
                        selItems = new List<BattleSkillSelectionItem>();
                    }
                    else
                    {
                        selItems = P10Ext.GetJobSelectionItemsByParent(battle, randomSeed, m_Layer, filterJobType: singleJobType);
                    }
                    break;
                }
                case P10UpgradeMode.SkillUnlock:
                    // 技能解锁：仅 SkillLogicType==1，遵循英雄选择，无视稀有度（与 P10UpgradeMode.SkillUnlock 同一公用实现）
                    selItems = P10Ext.GetSkillUnlockItemsByCharacter(battle, (int)rarity, randomSeed, luckForCall, m_Layer);
                    break;
                case P10UpgradeMode.CharacterUpgrade:
                    // 角色升级：仅 SkillLogicType==1 或 ==2（解锁卡 + 核心卡），遵循英雄选择，无视稀有度（与升级链同一公用实现）
                    selItems = P10Ext.GetCharacterUpgradeItemsByCharacter(battle, (int)rarity, randomSeed, luckForCall, m_Layer);
                    break;
                default:
                    // 属性（Default/Property）——使用加权选择
                    selItems = P10Ext.GetWeightedTeamPropertyItemsByRarity(battle, (int)rarity, randomSeed, luckForCall, m_Layer);
                    break;
            }

            // ⑥ 候选结果逐项自检：技能数据是否存在 / 稀有度是否符合本次目标 / characterId 在场上能否落到单位
            for (int i = 0; i < luckForCall.Length && i < luckUpgrade.Count; i++)
            {
                if (luckForCall[i] != luckUpgrade[i])
                {
                    UnityEngine.Debug.LogWarning($"[P10BattleEvent_Stat][Trace] ⑥ 幸运位被候选接口内部清零: index={i}, 传入/缓存={luckUpgrade[i]} → 实际生效={luckForCall[i]}（该英雄没有目标品质的合法牌；UI 幸运显示取的是缓存值，如需一致需在调用后回写 UpdateLuckUpgradeCache）");
                }
            }

            LogSelectionItems(battle, selItems, rarity, luckForCall);

            if (selItems.Count <= 0)
            {
                UnityEngine.Debug.LogWarning($"[P10BattleEvent_Stat] No {m_SelType} items found for rarity (rarity={(int)rarity}({rarity}), RarityUsage={m_RarityUsage}, layer={m_Layer}, luck=[{string.Join(",", luckUpgrade)}]) → 第 {index + 1}/{MaxRepeatCount} 轮不弹出三选一（本轮跳过，剩余轮次继续）");
                return false;
            }

            // 生成奖券数组（m_SelType 命中忽略列表 / TicketEnable=0 → 全 0）
            int[] tickets = P10Ext.GenerateTicketsForOptions(battle, rarity, selItems.Count, randomSeed + 600, m_SelType);

            // 缓存结果
            List<IWeightIdItem> weightItems = new List<IWeightIdItem>(selItems);
            BattleEventUtility.UpdateEventResultCache(0, 0, weightItems);
            BattleEventUtility.UpdateTicketsCache(tickets);

            if (tickets.Length != selItems.Count)
            {
                UnityEngine.Debug.LogError($"[P10BattleEvent_Stat][Trace] ⑦ 奖券数量与候选数量不一致: tickets={tickets.Length}, items={selItems.Count} → AfterResponse 取奖券会越界/取错");
            }

            // 发送 StatPage 选择事件（信息展示 + 三选一选择合并到 StatPage）
            // RoundIndex / TotalCount 供 UI 显示"剩余抉择次数"，TotalCount <= 1 时 UI 隐藏该块
            var arg = GameEvent.Create<GE_BattlePhase_BattleEventUIStatPage>(battle.GetCurrentCmd());
            arg.MapId = Owner.Processor.GetMapLevelID();
            arg.EventId = eventId;
            arg.StatData = statData;
            arg.UsedRarity = m_UsedRarity;
            arg.skillSelectionItems = selItems.ToArray();
            arg.luckUpgrade = luckUpgrade.ToArray();
            arg.tickets = tickets;
            arg.RoundIndex = index;
            arg.TotalCount = MaxRepeatCount;
            // 刷新元数据：剩余次数/是否置灰与逻辑层共享池同源（UI 只展示，不自行增减）
            arg.FillRefreshInfo(battle, SupportsRefresh);
            arg.RaiseToBattle(battle);
            arg.Recycle();


            return base.BeforePopGameBlock(battle, cmd);
        }

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            var returnCode = cmd.BlockReturn;

            // 事件结算摘要（本轮）：结算过程中累积效果，结束时统一输出一行
            m_SettleEffects.Clear();
            var p10WaveForSettle = Owner.Processor.Data as WaveData_P10BattleEvent;
            int settleEventId = p10WaveForSettle != null ? p10WaveForSettle.EventIndex.Value : 0;
            string settleTargets = P10EventSettleLog.TargetsAll;

            // ⑧ 结算入参自检：选中项必须是 ⑥ 打印过的候选之一，索引对齐才能保证"选的=给的"
            int selectedIndex = returnCode % 100;
            BattleEventUtility.TryGetEventResultFromCache(0, 0, out List<IWeightIdItem> items);
            if (items == null || selectedIndex < 0 || selectedIndex >= items.Count)
            {
                UnityEngine.Debug.LogError($"[P10BattleEvent_Stat][Trace] ⑧ 候选缓存异常: 候选数={(items == null ? -1 : items.Count)}, SelectedIndex={selectedIndex}（BlockReturn={returnCode}）→ UI 回传值与 ⑤/⑥ 生成的候选不匹配，本次结算中止");
                // 结算中止也留一行【事件结算】，避免日志分析时"本轮凭空消失"
                P10EventSettleLog.ReportForWave(battle, Owner.Processor.Data,
                    P10EventSettleLog.MechanismOf(Owner.Processor.Data, "Stat"), settleEventId, m_EventKey,
                    index + 1, MaxRepeatCount,
                    $"slot={selectedIndex}",
                    $"结算中止(候选缓存异常,候选数={(items == null ? -1 : items.Count)})",
                    P10EventSettleLog.TargetsNone,
                    $"blockReturn={returnCode}");
                return;
            }

            var selectedItem = (BattleSkillSelectionItem)items[selectedIndex];

            // 按 SelType 分支：应用 + 全局触发器 + resolve
            // （SkillUnlock / CharacterUpgrade 与 SkillSelection 走同一套结算：按 characterId 应用 + SkillSelectionDone 触发器；
            //   AutoGenSkill 同样落在 characterId 对应的英雄单位上，因此与技能卡共用同一分支）
            switch (m_SelType)
            {
                case P10UpgradeMode.Skill:
                case P10UpgradeMode.SkillUnlock:
                case P10UpgradeMode.CharacterUpgrade:
                {
                    // 技能三选一：按 characterId 收集目标单位（ALL_PLAYER → 全体存活 Player Unit）
                    var unitId = selectedItem.characterId;
                    List<FsUnitLogic> targetUnits = new List<FsUnitLogic>();
                    if (unitId == SkillSelectionData.AllPlayer)
                    {
                        battle.EntityService.CollectAlivePlayerUnits(targetUnits);
                    }
                    else
                    {
                        battle.EntityService.CollectUnits(targetUnits, (battleLogic, unit) => unit.Data.Id == unitId);
                    }
                    UnityEngine.Debug.Log($"[P10BattleEvent_Stat][Trace] ⑧ 目标单位: characterId={(unitId ?? "<null>")}, 命中单位数={targetUnits.Count}{(targetUnits.Count == 0 ? " ← 技能不会生效（check characterId 是否为空/已阵亡）" : "")}");
                    if (targetUnits.Count == 0)
                    {
                        UnityEngine.Debug.LogWarning($"[P10BattleEvent_Stat][Trace] ⑧ 无目标单位: key={selectedItem.SkillSelectionKey}, characterId={(string.IsNullOrEmpty(unitId) ? "<空(Default兜底卡)>" : unitId)} → ApplySkillSelection 为空转，玩家选择后看不到效果");
                    }

                    // 内部已自动发送 GE_BattlePhase_SkillEventResolve，无需手动 resolve
                    var skillSelectionData = battle.DataService.GetSkillSelectionData(selectedItem.SkillSelectionKey);
                    if (skillSelectionData == null)
                    {
                        UnityEngine.Debug.LogError($"[P10BattleEvent_Stat][Trace] ⑧ SkillSelectionData 缺失: key={selectedItem.SkillSelectionKey} → 本次结算无实际效果");
                    }
                    P10Ext.ApplySkillSelection(battle, targetUnits, selectedItem.SkillSelectionKey, BuildResultDesc(skillSelectionData?.name ?? ""));
                    settleTargets = P10EventSettleLog.DescribeTargets(targetUnits);
                    m_SettleEffects.Add(P10EventSettleLog.DescribeSkill(selectedItem.SkillSelectionKey, skillSelectionData?.name));

                    // 触发全局事件触发器（SkillSelectionDone + ThreeSelectDone）—— 技能三选一完成
                    BattleEventUtility.TryGetLuckUpgradeFromCache(selectedIndex, out int luckLevel);
                    battle.TriggerThreeSelectDone(TriggerEntry.SkillSelectionDone, new FsSelectionDoneInfo {
                        Kind = SelectionKind.SkillSelection,
                        IsRightSelected = selectedIndex == (items.Count - 1),  // 最右侧选项
                        SkillSelectionKey = selectedItem.SkillSelectionKey,
                        LuckUpgradeLevel = luckLevel });
                    break;
                }
                case P10UpgradeMode.AutoGenSkill:
                case P10UpgradeMode.CharacterProperty:
                {
                    // AutoGen / 单角色随机属性（SelType=9）：卡绑定单个角色（characterId），结算只作用于该角色；
                    // 触发器 = SinglePropertySelectionDone（2026-11-25 新增，AutoGen 与 SelType=9 共用；仍发 ThreeSelectDone）
                    var singleUnitId = selectedItem.characterId;
                    List<FsUnitLogic> singleUnits = new List<FsUnitLogic>();
                    if (singleUnitId == SkillSelectionData.AllPlayer)
                    {
                        battle.EntityService.CollectAlivePlayerUnits(singleUnits);
                    }
                    else
                    {
                        battle.EntityService.CollectUnits(singleUnits, (battleLogic, unit) => unit.Data.Id == singleUnitId);
                    }
                    UnityEngine.Debug.Log($"[P10BattleEvent_Stat][Trace] ⑧ 单角色属性目标: characterId={(singleUnitId ?? "<null>")}, 命中单位数={singleUnits.Count}{(singleUnits.Count == 0 ? " ← 属性不会生效（check characterId 是否为空/已阵亡）" : "")}");
                    if (singleUnits.Count == 0)
                    {
                        UnityEngine.Debug.LogWarning($"[P10BattleEvent_Stat][Trace] ⑧ 单角色属性无目标单位: key={selectedItem.SkillSelectionKey}, characterId={(string.IsNullOrEmpty(singleUnitId) ? "<空>" : singleUnitId)} → ApplySkillSelection 为空转，玩家选择后看不到效果");
                    }

                    var singleSkillData = battle.DataService.GetSkillSelectionData(selectedItem.SkillSelectionKey);
                    if (singleSkillData == null)
                    {
                        UnityEngine.Debug.LogError($"[P10BattleEvent_Stat][Trace] ⑧ SkillSelectionData 缺失: key={selectedItem.SkillSelectionKey} → 本次结算无实际效果");
                    }
                    P10Ext.ApplySkillSelection(battle, singleUnits, selectedItem.SkillSelectionKey, BuildResultDesc(singleSkillData?.name ?? ""));
                    settleTargets = P10EventSettleLog.DescribeTargets(singleUnits);
                    m_SettleEffects.Add(P10EventSettleLog.DescribeSkill(selectedItem.SkillSelectionKey, singleSkillData?.name));

                    // 触发全局事件触发器（SinglePropertySelectionDone + ThreeSelectDone）—— 单角色属性三选一完成
                    BattleEventUtility.TryGetLuckUpgradeFromCache(selectedIndex, out int singleLuckLevel);
                    battle.TriggerThreeSelectDone(TriggerEntry.SinglePropertySelectionDone, new FsSelectionDoneInfo {
                        Kind = SelectionKind.PropertySelection,
                        IsRightSelected = selectedIndex == (items.Count - 1),  // 最右侧选项
                        SkillSelectionKey = selectedItem.SkillSelectionKey,
                        LuckUpgradeLevel = singleLuckLevel });
                    break;
                }
                case P10UpgradeMode.Class:
                case P10UpgradeMode.ClassCamp11:
                case P10UpgradeMode.ClassCamp12:
                case P10UpgradeMode.ClassCamp13:
                case P10UpgradeMode.ClassCamp14:
                case P10UpgradeMode.ClassCamp15:
                {
                    // 体系/阵营三选一：全体存活 Player Unit 获得技能
                    //（单阵营 11-15 与通用 Class 同口径结算；FsSelectionDoneInfo.ClassType 取卡面实际阵营 = 事件行指定阵营）
                    List<FsUnitLogic> classUnits = new List<FsUnitLogic>();
                    battle.EntityService.CollectAlivePlayerUnits(classUnits);
                    var classSelectionData = battle.DataService.GetSkillSelectionData(selectedItem.SkillSelectionKey);
                    P10Ext.ApplySkillSelection(battle, classUnits, selectedItem.SkillSelectionKey, BuildResultDesc(classSelectionData?.name ?? ""));
                    settleTargets = P10EventSettleLog.DescribeTargets(classUnits);
                    m_SettleEffects.Add(P10EventSettleLog.DescribeSkill(selectedItem.SkillSelectionKey, classSelectionData?.name));

                    // 触发全局事件触发器（ClassSkillSelected + ThreeSelectDone）—— 流派选择完成，携带所选流派类型
                    var classData = battle.DataService.GetSkillSelectionData(selectedItem.SkillSelectionKey) as ClassSelectionData;
                    battle.TriggerThreeSelectDone(TriggerEntry.ClassSkillSelected, new FsSelectionDoneInfo {
                        Kind = SelectionKind.ClassSelection,
                        IsRightSelected = selectedIndex == (items.Count - 1),  // 最右侧选项
                        SkillSelectionKey = selectedItem.SkillSelectionKey,
                        ClassType = classData?.ClassType ?? ClassSelectionClassType.None });

                    var classArg = GameEvent.Create<GE_BattlePhase_ClassUpgradeResolve>(battle.GetCurrentCmd());
                    classArg.eventId = 0;
                    classArg.mapId = Owner.Processor.GetMapLevelID().Value;
                    classArg.skillSelectionKey = selectedItem.SkillSelectionKey;
                    classArg.RaiseToBattle(battle);
                    classArg.Recycle();
                    break;
                }
                case P10UpgradeMode.Job:
                case P10UpgradeMode.JobWatch:
                case P10UpgradeMode.JobSupport:
                case P10UpgradeMode.JobBlade:
                {
                    // 职业技能三选一：全体存活 Player Unit 获得技能
                    //（单职业 21-23 与通用 Job 同口径结算；FsSelectionDoneInfo.JobType 取卡面实际职业 = 事件行指定职业）
                    List<FsUnitLogic> jobUnits = new List<FsUnitLogic>();
                    battle.EntityService.CollectAlivePlayerUnits(jobUnits);
                    var jobSelectionData = battle.DataService.GetSkillSelectionData(selectedItem.SkillSelectionKey);
                    P10Ext.ApplySkillSelection(battle, jobUnits, selectedItem.SkillSelectionKey, BuildResultDesc(jobSelectionData?.name ?? ""));
                    settleTargets = P10EventSettleLog.DescribeTargets(jobUnits);
                    m_SettleEffects.Add(P10EventSettleLog.DescribeSkill(selectedItem.SkillSelectionKey, jobSelectionData?.name));

                    // 触发全局事件触发器（JobSkillSelected + ThreeSelectDone）—— 职业技能选择完成，携带所选 JobType
                    var jobData = battle.DataService.GetSkillSelectionData(selectedItem.SkillSelectionKey) as JobSelectionData;
                    battle.TriggerThreeSelectDone(TriggerEntry.JobSkillSelected, new FsSelectionDoneInfo {
                        Kind = SelectionKind.JobSelection,
                        IsRightSelected = selectedIndex == (items.Count - 1),
                        SkillSelectionKey = selectedItem.SkillSelectionKey,
                        JobType = jobData?.JobType ?? JobSelectionJobType.None });

                    var jobArg = GameEvent.Create<GE_BattlePhase_JobUpgradeResolve>(battle.GetCurrentCmd());
                    jobArg.eventId = 0;
                    jobArg.mapId = Owner.Processor.GetMapLevelID().Value;
                    jobArg.skillSelectionKey = selectedItem.SkillSelectionKey;
                    jobArg.RaiseToBattle(battle);
                    jobArg.Recycle();
                    break;
                }
                default:
                {
                    // 属性三选一（Default/Property）：属性 PMO 应用 + PropertySelectionDone + BuffEventResolve（现状）
                    AddSkillSelectionToAllEntities(battle, selectedItem);
                    // 属性卡：PMO 描述由 ApplyPropertyModifierFromSkillData 累积；若模板未产出任何 PMO，则回退成"获得技能"
                    if (m_SettleEffects.Count == 0)
                        m_SettleEffects.Add(P10EventSettleLog.DescribeSkill(selectedItem.SkillSelectionKey));

                    // 触发全局事件触发器（PropertySelectionDone + ThreeSelectDone）—— 属性三选一完成
                    battle.TriggerThreeSelectDone(TriggerEntry.PropertySelectionDone, new FsSelectionDoneInfo {
                        Kind = SelectionKind.PropertySelection,
                        IsRightSelected = selectedIndex == (items.Count - 1),  // 最右侧选项
                        SkillSelectionKey = selectedItem.SkillSelectionKey });

                    var arg = GameEvent.Create<GE_BattlePhase_BuffEventResolve>(battle.GetCurrentCmd());
                    arg.eventId = 0;
                    arg.mapId = Owner.Processor.GetMapLevelID().Value;
                    arg.skillSelectionKey = selectedItem.SkillSelectionKey;
                    arg.RaiseToBattle(battle);
                    arg.Recycle();
                    break;
                }
            }

            // 添加奖券（所有类型通用）
            if (BattleEventUtility.TryGetTicketsFromCache(selectedIndex, out int ticketCount))
            {
                battle.AddTicket(ticketCount, Owner.Processor.Data);
            }
            else
            {
                UnityEngine.Debug.LogWarning($"[P10BattleEvent_Stat][Trace] ⑧ 奖券缓存读取失败: index={selectedIndex}（超出 ⑦ 中写入的奖券数组长度）→ 本次不发奖券");
            }

            // 【事件结算】本轮摘要：一行一条，字段顺序固定（机制/事件Id/事件Key/波次/轮次/选择/效果/目标/详情）
            var selectedData = battle.DataService.GetSkillSelectionData(selectedItem);
            // 刷新次数：本轮的刷新不是"选择"，不进 Select 字段，单独拼进详情，避免日志误读成多选了一轮
            var refreshNote = string.Empty;
            if (battle.GlobalDynamicService != null && battle.GlobalDynamicService.GetTotalRefreshConsumed() > 0)
            {
                refreshNote = $" refreshTotal={battle.GlobalDynamicService.GetTotalRefreshConsumed()}"
                    + $" refreshLeft={battle.GlobalDynamicService.GetRefreshCount()}";
            }
            P10EventSettleLog.ReportForWave(battle, Owner.Processor.Data,
                P10EventSettleLog.MechanismOf(Owner.Processor.Data, "Stat"), settleEventId, m_EventKey,
                index + 1, MaxRepeatCount,
                $"slot={selectedIndex} key={selectedItem.SkillSelectionKey}",
                P10EventSettleLog.Join(m_SettleEffects.ToArray()),
                settleTargets,
                $"selType={m_SelType}({(int)m_SelType}) rarity={(int)m_UsedRarity} ssKey={(selectedData != null ? selectedData.Key : string.Empty)}{refreshNote}");
        }

        /// <summary>
        /// 按 StatData.RarityUsage 解析本次三选一使用的稀有度：
        /// - RarityUsageType.Event（0）：直接取事件行配置 DRP10BattleEventStat.Rarity（与事件表现/UI 背景一致）
        /// - RarityUsageType.System（1）：走系统随机链 —— P10Ext.SelectUpgradeRarity 权重随机（按战斗类型/等级分流）
        ///   ⚠ 2026-11-26：属性提升类 SelType（0/1/6/9）**去掉** GetBaseRarity 保底下限，品质只由权重随机决定；
        ///   技能/体系/职业/单阵营等非属性类仍保留 ExpUpgradeBaseRarity 下限保护。
        /// statData 缺失或配置值非法时回落事件稀有度（statData 缺失 → Common），保证不炸且行为可预期
        /// </summary>
        private BattleRarity ResolveRarity(FsBattleLogic battle, FsP10BattleEventStatData statData, int randomSeed,
            WaveData_P10BattleEvent p10EventWave)
        {
            if (statData == null)
                return BattleRarity.Common;

            // 上锁文件已经先抽出紫/金/红品质；最终三选一必须使用同一个基础品质。
            if (p10EventWave != null && p10EventWave.HasLockedRarity)
                return p10EventWave.LockedRarity;

            if (statData.RarityUsage == RarityUsageType.System)
            {
                var sysRarity = P10Ext.SelectUpgradeRarity(battle, isDefaultUpgrade: false, randomSeed);

                // 属性提升（0/1/6/9）：不叠保底，避免低等级时属性卡被强制抬到 Good。
                if (IsPropertyUpgradeMode(statData.SelType))
                    return sysRarity;

                var baseRarity = P10Ext.GetBaseRarity(battle, isDefaultUpgrade: false);
                return baseRarity > sysRarity ? baseRarity : sysRarity;
            }

            return (BattleRarity)UnityEngine.Mathf.Clamp((int)statData.Rarity, (int)BattleRarity.Common, (int)BattleRarity.Mythic);
        }

        /// <summary>属性提升类 SelType：0 属性 / 1 属性 / 6 自动生成属性卡 / 9 单角色属性。</summary>
        private static bool IsPropertyUpgradeMode(P10UpgradeMode mode)
        {
            return mode == P10UpgradeMode.None
                || mode == P10UpgradeMode.Property
                || mode == P10UpgradeMode.AutoGenSkill
                || mode == P10UpgradeMode.CharacterProperty;
        }

        /// <summary>
        /// 逐项打印候选并自检，确认三选一"正常使用"：
        /// 1) SkillSelectionData 是否存在（缺失则选项点了没效果）
        /// 2) 候选池语义是否串池（SkillUnlock 只出 SkillLogicType==1，CharacterUpgrade 只出 1 或 2）
        /// 3) 选项稀有度与本次目标稀有度是否一致（SkillUnlock / CharacterUpgrade 无视稀有度 → 只做信息打印，不计告警；含幸运升级逐位推算）
        /// 4) characterId 能否落到场上单位（角色升级/技能解锁按 characterId 结算，空 = Default 兜底卡 → 结算时 0 目标）
        /// </summary>
        private void LogSelectionItems(FsBattleLogic battle, List<BattleSkillSelectionItem> items, BattleRarity baseRarity, int[] luckUpgrade)
        {
            // 只有"按英雄出卡"的三类池子需要校验稀有度/目标单位；属性卡（PMO 加权）不适用
            bool heroPool = m_SelType == P10UpgradeMode.Skill
                            || m_SelType == P10UpgradeMode.SkillUnlock
                            || m_SelType == P10UpgradeMode.CharacterUpgrade;
            // SkillUnlock / CharacterUpgrade 走 ignoreRarity=true（候选不受稀有度约束）→ 稀有度不一致不算异常
            bool rarityConstrained = m_SelType == P10UpgradeMode.Skill;

            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var ssData = battle.DataService.GetSkillSelectionData(item);

                int optionLuck = luckUpgrade != null && i < luckUpgrade.Length ? luckUpgrade[i] : 0;
                var expectedRarity = (BattleRarity)UnityEngine.Mathf.Clamp((int)baseRarity + optionLuck, (int)BattleRarity.Common, (int)BattleRarity.Mythic);

                if (m_SelType == P10UpgradeMode.AutoGenSkill || m_SelType == P10UpgradeMode.CharacterProperty)
                {
                    // 自动生成卡是运行时虚拟行（表内不存在）：不存在"串池/稀有度不符"问题，
                    // 只需确认它已注册进 DataService（未注册 = 选中后无任何效果）。
                    if (ssData == null)
                    {
                        UnityEngine.Debug.LogError($"[P10BattleEvent_Stat][Trace] ⑥[{i}] 自动生成卡未注册: key={item.SkillSelectionKey} → 该选项被选择后不会产生任何效果");
                    }
                    continue;
                }

                if (!heroPool)
                    continue;

                if (ssData == null)
                {
                    UnityEngine.Debug.LogError($"[P10BattleEvent_Stat][Trace] ⑥[{i}] SkillSelectionData 缺失: key={item.SkillSelectionKey} → 该选项被选择后不会产生任何效果，请检查技能选择配置");
                }
                else
                {
                    // 候选池语义：技能解锁池只允许 SkillLogicType==1，角色升级池只允许 SkillLogicType==1 或 ==2
                    if (m_SelType == P10UpgradeMode.SkillUnlock && !ssData.IsBaseSkill)
                    {
                        UnityEngine.Debug.LogError($"[P10BattleEvent_Stat][Trace] ⑥[{i}] 技能解锁池串池: key={item.SkillSelectionKey}, 期望 SkillLogicType==1，实际 LogicType={(int)ssData.LogicType}（应为 0）");
                    }
                    else if (m_SelType == P10UpgradeMode.CharacterUpgrade
                             && ssData.LogicType != P10SkillLogicType.BaseSkill
                             && ssData.LogicType != P10SkillLogicType.CoreSkill)
                    {
                        UnityEngine.Debug.LogError($"[P10BattleEvent_Stat][Trace] ⑥[{i}] 角色升级池串池: key={item.SkillSelectionKey}, 期望 SkillLogicType==1 或 ==2，实际 LogicType={(int)ssData.LogicType}（应为 0）");
                    }

                    if (item.SkillLogicType != (int)ssData.LogicType)
                    {
                        UnityEngine.Debug.LogWarning($"[P10BattleEvent_Stat][Trace] ⑥[{i}] item.SkillLogicType={item.SkillLogicType} 与配置 SkillLogicType={(int)ssData.LogicType} 不一致（Default 兜底卡恒填 0），key={item.SkillSelectionKey}");
                    }

                    if (rarityConstrained && (int)ssData.Rarity != (int)expectedRarity)
                    {
                        UnityEngine.Debug.LogWarning($"[P10BattleEvent_Stat][Trace] ⑥[{i}] 稀有度与期望不一致: 实际={(int)ssData.Rarity}({ssData.Rarity}), 期望={(int)expectedRarity}({expectedRarity})（层筛选/兜底池可能命中其它稀有度，确认是否符合预期）");
                    }
                }

                if (string.IsNullOrEmpty(item.characterId))
                {
                    UnityEngine.Debug.LogWarning($"[P10BattleEvent_Stat][Trace] ⑥[{i}] characterId 为空（Default 兜底卡）: key={item.SkillSelectionKey} → AfterResponse 按 characterId 收集目标单位为 0 个，选择后技能不会生效");
                }
            }
        }

        private string BuildResultDesc(string selectedName, string fallbackDesc = "")
        {
            if (string.IsNullOrEmpty(m_ResultDesc)) return fallbackDesc ?? "";
            return m_ResultDesc.Replace("{selectedName}", selectedName ?? "").Replace("{selectedProp}", selectedName ?? "");
        }

        private void AddSkillSelectionToAllEntities(FsBattleLogic battle, BattleSkillSelectionItem item)
        {
            // 直接翻译 BattleSkillSelectionItem → SkillSelectionData → PropertyModifier → ApplyPropertyModifierConfig
            var ssData = battle.DataService.GetSkillSelectionData(item);
            if (ssData == null)
            {
                UnityEngine.Debug.LogWarning($"[P10BattleEvent_Stat] SkillSelectionData not found: {item.SkillSelectionKey}");
                return;
            }

            // 处理主技能数据 (skillData)
            ApplyPropertyModifierFromSkillData(battle, ssData.skillData, ssData);

            // 处理副技能数据 (skillDataSec)
            ApplyPropertyModifierFromSkillData(battle, ssData.skillDataSec, ssData);
        }

        private void ApplyPropertyModifierFromSkillData(FsBattleLogic battle, SS_SkillData skillData, SkillSelectionData ssData)
        {
            if (string.IsNullOrEmpty(skillData.effectConfig))
            {
                UnityEngine.Debug.Log($"[P10BattleEvent_Stat][Trace] ⑧ 属性应用跳过: key={skillData.SkillKey}, 原因=<effectConfig 为空>, template={skillData.TemplateType}");
                return;
            }

            // 仅处理 PropertySkill / TeamPropertySkill 模板
            if (skillData.TemplateType != SkillSelectionTemplate.PropertySkill
                && skillData.TemplateType != SkillSelectionTemplate.TeamPropertySkill)
            {
                return;
            }

            var config = FsUnitPropertyModifyConfig.Parse(skillData.effectConfig);
            if (config.modifiers == null || config.modifiers.Length == 0)
            {
                UnityEngine.Debug.LogWarning($"[P10BattleEvent_Stat][Trace] ⑧ 属性应用跳过: key={skillData.SkillKey}, 原因=<effectConfig 解析出 0 条 modifiers>, effectConfig=\"{skillData.effectConfig}\"");
                return;
            }

            // 【事件结算】效果摘要：与真正下发的 PMO 同源（此处解析出的 config）
            m_SettleEffects.Add(P10EventSettleLog.DescribePmo(config));

            var info = new P10EventInfo
            {
                Key = skillData.SkillKey,
                Title = ssData.name ?? "",
                Desc = BuildResultDesc(ssData.name ?? "", ssData.desc ?? ""),
                Icon = ssData.icon ?? "",
            };
            P10Ext.ApplyP10BattlePMO(battle, config, info);
        }
    }
}
