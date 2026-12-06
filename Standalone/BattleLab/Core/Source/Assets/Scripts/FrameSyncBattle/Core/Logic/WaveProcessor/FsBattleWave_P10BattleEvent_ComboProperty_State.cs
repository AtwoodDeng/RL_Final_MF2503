using System.Collections.Generic;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// 阶段 2：三选一（选具体卡）。
    ///
    /// BeforePopGameBlock：
    ///   ① 从 Processor 读阶段 1 结果（类型 + 目标 + 最终品质）
    ///      · 读不到 → 直接跳过本阶段（不卡死）
    ///   ② 算幸运升级档位（**先掷骰**）：12/22/32 属性卡真掷骰（Property 模式）；
    ///      11/21/31 技能卡恒 0（2026-11-25 需求方口径）
    ///   ③ 按 Type 取 3 张卡（属性卡带 luck 生成：卡面品质/模版/数值 = 基础+luck）：
    ///      11 → GetCharacterUpgradeItemsByCharacter（过滤 characterId）
    ///      12 → BuildComboAutoGenCards（英雄权重 + luck）
    ///      21 → GetClassSelectionItemsByParent（过滤 ClassType）
    ///      22 → BuildComboAutoGenCards（阵营权重 + luck）
    ///      31 → GetJobSelectionItemsByParent（过滤 JobType）
    ///      32 → BuildComboAutoGenCards（职业权重 + luck）
    ///   ④ **不发奖券**（tickets 恒空）
    ///   ⑤ 发 GE（Phase = 2）
    ///
    /// 0 张 → 跳过本阶段（Warn + 不应用效果）；1~2 张照常显示。
    ///
    /// AfterResponse：
    ///   与发牌同种子同口径重算（先幸运后出卡），按 Type 分派应用（§4.7）：
    ///     11/21/31 → ApplySkillSelection（技能链路）
    ///     12/22/32 → ApplyComboPMOToUnits（属性链路，定向 PMO；数值已含幸运提升）
    /// </summary>
    public class FsBattleWave_P10BattleEvent_ComboProperty_State : FsBattleWave_RepeatUIReply_State
    {
        private const int RoundRandSeedOffset = 7919;
        private const int Phase2SeedOffset = 50000;

        private FsComboPoolEntry m_Entry;

        public FsBattleWave_P10BattleEvent_ComboProperty_State(IFsBattleWaveProcessor processor, FsBattleLogic battle)
            : base(processor, battle)
        {
            SetEventBlockKey("P10BattleEvent_ComboProperty");
        }

        /// <summary>阶段 2 支持刷新（消耗全局刷新次数池）</summary>
        protected override bool SupportsRefresh { get { return true; } }

        private FsBattleWave_P10BattleEvent_Combo_Processor ComboProcessor
            => Owner != null ? Owner.Processor as FsBattleWave_P10BattleEvent_Combo_Processor : null;

        protected override bool BeforePopGameBlock(FsBattleLogic battle, FsCmd cmd)
        {
            var p10Wave = Owner.Processor.Data as WaveData_P10BattleEvent;
            if (p10Wave == null) return false;

            var proc = ComboProcessor;
            if (proc == null || proc.Phase1Entry == null)
            {
                UnityEngine.Debug.LogError("[P10BattleEvent_Combo] 阶段2 读不到阶段1 结果 → 跳过本阶段（不卡死）");
                return false;
            }

            // 每轮重新出卡前先清掉上一轮的候选缓存，避免 0 卡轮次误用旧缓存结算。
            proc.Phase2Items = null;
            proc.Phase2Luck = null;

            m_Entry = proc.Phase1Entry;
            var rarity = proc.Phase1Rarity;
            var comboData = battle.DataService.GetBattleEventComboData(p10Wave.EventIndex);

            int seed = GetWaveSeed(Owner.Processor.Data) + Phase2SeedOffset + index * RoundRandSeedOffset;
            // 刷新重随：TotalRefreshConsumed 只增不减，回放时由同一 BlockReturn 序列重演，种子必然一致。
            int refreshUsed = battle.GlobalDynamicService != null ? battle.GlobalDynamicService.GetTotalRefreshConsumed() : 0;
            var setting = battle.P10DataService != null ? battle.P10DataService.GetBattleSetting() : null;
            int refreshSeedOffset = setting != null ? setting.RefreshRandSeedOffset : 0;
            seed += refreshUsed * refreshSeedOffset;

            // ③ 幸运升级档位：**出卡之前**掷骰（12/22/32 属性卡吃幸运数值；11/21/31 技能卡恒 0）。
            //    （2026-11-25 修复：原实现先出卡后掷骰，luck 只送 UI 不进数值 → 角标/动画说谎。）
            var luck = BuildLuckUpgrade(battle, m_Entry, rarity, seed, 3);

            var items = BuildPhase2Items(battle, m_Entry, rarity, seed, luck);
            if (items == null || items.Count == 0)
            {
                // 计划 §4.5：运行时仍生成 0 张时不能停在空页面。
                // 当前实现先保证「关页 + 继续推进」；完整的「降级直接生效」需要策划定义每种 Type 的生效口径。
                UnityEngine.Debug.LogWarning($"[P10BattleEvent_Combo] 阶段2 无可用卡: {m_Entry} rarity={rarity} " +
                                             "→ 通知 UI 关闭阶段1 页面，并跳过本阶段（不应用效果，不卡死不空屏）");
                FirePhase2EmptyEvent(battle, p10Wave, comboData, proc, rarity);
                return false;
            }

            // 幸运档位按实际卡数对齐（16 张卡以内；Stat 用 Cfg.Ins.Battle.GetSkillSelectionCount()）
            var luckAligned = new int[items.Count];
            for (int i = 0; i < items.Count; i++)
                luckAligned[i] = (luck != null && i < luck.Length) ? luck[i] : 0;

            // 缓存本轮候选+幸运：AfterResponse 必须结算「同一份」数据。
            // Type 11 的候选生成内部会 RecordSkillSelectionOffer（DDA），重算会改变权重 → 显示≠生效。
            proc.Phase2Items = items;
            proc.Phase2Luck = luckAligned;

            var arg = GameEvent.Create<GE_BattlePhase_BattleEventUIComboPage>(battle.GetCurrentCmd());
            arg.MapId = Owner.Processor.GetMapLevelID();
            arg.EventId = p10Wave.EventIndex;
            arg.ComboData = comboData;
            arg.Phase = 2;
            arg.BaseRarity = proc.Phase1BaseRarity;
            arg.UsedRarity = rarity;
            arg.SubOptions = items.ToArray();
            arg.LuckUpgradeLevels = luckAligned;
            arg.ComboType = m_Entry.Type;
            arg.RoundIndex = index;
            arg.TotalCount = MaxRepeatCount > 0 ? MaxRepeatCount : 1;
            FillComboRefreshInfo(battle, arg, SupportsRefresh);
            arg.RaiseToBattle(battle);
            arg.Recycle();

            UnityEngine.Debug.Log($"[P10BattleEvent_Combo] 阶段2 出卡: {m_Entry} rarity={rarity} count={items.Count} " +
                   $"luck=[{string.Join(",", luckAligned)}]（无奖券）");

            return base.BeforePopGameBlock(battle, cmd);
        }

        /// <summary>
        /// 阶段 2 无卡可出时，发一次“空候选”页面事件，让 UI 关闭阶段 1 打开的页面
        /// （当前工程没有通用的“关某页”事件，复用同一 GE 的空 SubOptions 作为关闭信号）。
        /// </summary>
        private void FirePhase2EmptyEvent(
            FsBattleLogic battle,
            WaveData_P10BattleEvent p10Wave,
            FsP10BattleEventComboData comboData,
            FsBattleWave_P10BattleEvent_Combo_Processor proc,
            BattleRarity rarity)
        {
            var arg = GameEvent.Create<GE_BattlePhase_BattleEventUIComboPage>(battle.GetCurrentCmd());
            arg.MapId = Owner.Processor.GetMapLevelID();
            arg.EventId = p10Wave.EventIndex;
            arg.ComboData = comboData;
            arg.Phase = 2;
            arg.BaseRarity = proc.Phase1BaseRarity;
            arg.UsedRarity = rarity;
            arg.ComboType = m_Entry != null ? m_Entry.Type : 0;
            arg.SubOptions = System.Array.Empty<BattleSkillSelectionItem>();
            arg.LuckUpgradeLevels = System.Array.Empty<int>();
            arg.RoundIndex = index;
            arg.TotalCount = MaxRepeatCount > 0 ? MaxRepeatCount : 1;
            FillComboRefreshInfo(battle, arg, SupportsRefresh);
            arg.RaiseToBattle(battle);
            arg.Recycle();
        }

        /// <summary>
        /// 把刷新的全局共享池快照写进 Combo GE（阶段 2 三选一刷新）。
        /// 与 Stat/Skill 的 FillRefreshInfo 同口径：EnableRefresh 总开关 + 剩余次数 + 0 次常显。
        /// </summary>
        private static void FillComboRefreshInfo(
            FsBattleLogic battle, GE_BattlePhase_BattleEventUIComboPage arg, bool supported)
        {
            var setting = battle != null && battle.P10DataService != null
                ? battle.P10DataService.GetBattleSetting()
                : null;
            bool globallyEnabled = setting == null || setting.EnableRefresh == 1;

            arg.refreshSupported = supported && globallyEnabled;
            arg.refreshRemainCount = battle != null && battle.GlobalDynamicService != null
                ? battle.GlobalDynamicService.GetRefreshCount()
                : 0;
            arg.refreshShowWhenEmpty = setting != null && setting.RefreshButtonShowWhenEmpty == 1;
        }

        // ==================== 取卡（按 Type 分派） ====================

        /// <summary>
        /// 取 3 张阶段 2 候选卡。luckUpgrade 仅对属性类（12/22/32）生效：传入
        /// <see cref="P10Ext.BuildComboAutoGenCards"/>，卡面品质/模版/数值按「基础 + luck」生成；
        /// 技能类（11/21/31）本就不按幸运出卡（BuildLuckUpgrade 已按 Type 清零，这里不再传）。
        /// </summary>
        private List<BattleSkillSelectionItem> BuildPhase2Items(
            FsBattleLogic battle, FsComboPoolEntry entry, BattleRarity rarity, int seed, int[] luckUpgrade = null)
        {
            var result = new List<BattleSkillSelectionItem>();

            switch (entry.Type)
            {
                case P10Ext.ComboType_CharacterSkill:
                    {
                        // Combo 11 的语义是「该角色」的技能升级三选一：
                        // 旧实现取全英雄候选再按 characterId 过滤，而 V2 默认“不同英雄各 1 张”，
                        // 过滤后最多只剩 1 张。改为单角色模式：只从该角色池出卡、允许同角色多槽位。
                        // ⚠ V2 内部第一行就读 luckUpgrade.Length：必须传「长度 = SelectCount」的零数组。
                        var luckForCall = new int[Cfg.Ins.Battle.GetSkillSelectionCount()];
                        result = P10Ext.GetCharacterUpgradeItemsForCharacter(
                            battle, entry.TargetCharacterId, (int)rarity, seed, luckForCall, -1);
                        if (result == null) result = new List<BattleSkillSelectionItem>();
                        break;
                    }

                case P10Ext.ComboType_CharacterProperty:
                    {
                        var unit = FindFirstAliveByCharacter(battle, entry.TargetCharacterId);
                        if (unit != null)
                        {
                            // 12 角色属性升级：卡面 Icon = 英雄普攻图标、HeroIcon = 英雄技能头像，
                            // 与 Stat SelType=6 / Hero 三选一同口径；负向池不启用（保持角色专属正向）。
                            result = P10Ext.BuildComboAutoGenCards(
                                battle, unit, null, rarity, seed, 3, luckUpgrade,
                                includeNegativePool: false, useHeroNormalAttackIcon: true);
                        }
                        break;
                    }

                case P10Ext.ComboType_CampSkill:
                    {
                        // 2026-11-25 起接口已支持 filterClassType（Stat 已用）：
                        // 先按阵营硬过滤再逐槽抽取，避免「先抽 3 张再过滤」导致 0~1 张。
                        var wantClass = P10Ext.ResolveClassTypeByHeroCamp(entry.TargetId);
                        if (wantClass == ClassSelectionClassType.None)
                        {
                            UnityEngine.Debug.LogError($"[P10BattleEvent_Combo] 阵营技能 Type=21 TargetId={entry.TargetId} 无法映射 ClassType → 本阶段 0 张");
                            break;
                        }

                        var all = P10Ext.GetClassSelectionItemsByParent(
                            battle, seed, -1, 3, dedupeClassType: null, filterClassType: wantClass);
                        if (all != null) result.AddRange(all);
                        break;
                    }

                case P10Ext.ComboType_CampProperty:
                    {
                        var weights = P10Ext.GetComboWeightRow(battle,
                            P10Ext.ComboCampWeightKeyPrefix + entry.TargetId);
                        var unit = FindFirstAliveByCamp(battle, entry.TargetId);
                        if (weights != null && unit != null)
                            result = P10Ext.BuildComboAutoGenCards(battle, unit, weights, rarity, seed, 3, luckUpgrade);
                        break;
                    }

                case P10Ext.ComboType_JobSkill:
                    {
                        // 2026-11-25 起接口已支持 filterJobType（Stat 已用）：池级硬过滤后再抽 3 张。
                        var wantJob = (JobSelectionJobType)entry.TargetId;
                        if (wantJob == JobSelectionJobType.None)
                        {
                            UnityEngine.Debug.LogError($"[P10BattleEvent_Combo] 职业技能 Type=31 TargetId={entry.TargetId} 无法映射 JobType → 本阶段 0 张");
                            break;
                        }

                        var all = P10Ext.GetJobSelectionItemsByParent(
                            battle, seed, -1, 3, dedupeJobType: null, filterJobType: wantJob);
                        if (all != null) result.AddRange(all);
                        break;
                    }

                case P10Ext.ComboType_JobProperty:
                    {
                        var weights = P10Ext.GetComboWeightRow(battle,
                            P10Ext.ComboJobWeightKeyPrefix + entry.TargetId);
                        var unit = FindFirstAliveByJob(battle, entry.TargetId);
                        if (weights != null && unit != null)
                        {
                            // 32 职业属性升级：ComboJob_* 行里的职业属性 = 正向词条；
                            // 其余属性 = 负向词条（AutoGen 标准池，物理/法术互斥、团队属性排除）。
                            result = P10Ext.BuildComboAutoGenCards(
                                battle, unit, weights, rarity, seed, 3, luckUpgrade, includeNegativePool: true);
                        }
                        break;
                    }

                default:
                    UnityEngine.Debug.LogError($"[P10BattleEvent_Combo] 阶段2 未知 Type={entry.Type}");
                    break;
            }

            for (int i = 0; i < result.Count; i++) result[i].Id = i;
            return result;
        }

        /// <summary>
        /// Combo 阶段 2 幸运升级档位（2026-11-25 需求方口径）：
        /// - Type 12/22/32（属性卡）吃幸运：调 GetUpgradeOption(Property) 真掷骰，
        ///   且在**出卡之前**计算（出卡/结算同种子同口径消费，数值真实生效）；
        /// - Type 11/21/31（技能卡）不吃：恒全 0（11=角色升级池本就 ignoreRarity、21/31=体系/职业
        ///   本就被幸运白名单排除；清零同时消除"技能卡显示幸运角标却无效果"的误显示）。
        /// </summary>
        private static int[] BuildLuckUpgrade(FsBattleLogic battle, FsComboPoolEntry entry, BattleRarity rarity, int seed, int count)
        {
            var result = new int[count];

            if (!IsComboPropertyType(entry)) return result;

            // 属性类语义 → P10UpgradeMode.Property（该枚举没有 Default）
            var luck = P10Ext.GetUpgradeOption(battle, rarity, seed, P10UpgradeMode.Property);
            for (int i = 0; i < count; i++)
                result[i] = (luck != null && i < luck.Count) ? luck[i] : 0;
            return result;
        }

        /// <summary>是否属性类条目（12 单角色属性 / 22 阵营属性 / 32 职业属性）——只有这些吃幸运升级</summary>
        private static bool IsComboPropertyType(FsComboPoolEntry entry)
        {
            if (entry == null) return false;
            return entry.Type == P10Ext.ComboType_CharacterProperty
                || entry.Type == P10Ext.ComboType_CampProperty
                || entry.Type == P10Ext.ComboType_JobProperty;
        }

        // ==================== 单位查找（基准单位） ====================

        private static FsUnitLogic FindFirstAliveByCharacter(FsBattleLogic battle, string characterId)
        {
            var list = new List<FsUnitLogic>();
            P10Ext.CollectAlivePlayerUnitsOfCharacter(battle, characterId, list);
            return list.Count > 0 ? list[0] : null;
        }

        private static FsUnitLogic FindFirstAliveByCamp(FsBattleLogic battle, int campId)
        {
            var list = new List<FsUnitLogic>();
            P10Ext.CollectAlivePlayerUnitsOfCamp(battle, campId, list);
            return list.Count > 0 ? list[0] : null;
        }

        private static FsUnitLogic FindFirstAliveByJob(FsBattleLogic battle, int jobType)
        {
            var list = new List<FsUnitLogic>();
            P10Ext.CollectAlivePlayerUnitsOfJob(battle, jobType, list);
            return list.Count > 0 ? list[0] : null;
        }

        // ==================== 结算 ====================

        protected override void AfterResponse(FsBattleLogic battle, FsCmd cmd)
        {
            int selectedIndex = cmd.BlockReturn % 100;

            var proc = ComboProcessor;
            var entry = proc != null ? proc.Phase1Entry : m_Entry;
            if (entry == null)
            {
                UnityEngine.Debug.LogError("[P10BattleEvent_Combo] 阶段2 结算时 entry 为空 → 中止");
                return;
            }

            var p10Wave = Owner.Processor.Data as WaveData_P10BattleEvent;

            // 结算必须使用 BeforePopGameBlock 缓存的同一份候选/幸运，不能重算：
            // Type 11 的候选生成内部有 RecordSkillSelectionOffer（DDA）副作用，
            // 重算会改变权重，导致「显示的卡 ≠ 结算的卡」。
            var items = proc != null ? proc.Phase2Items : null;
            var luck = proc != null ? proc.Phase2Luck : null;

            if (items == null || selectedIndex < 0 || selectedIndex >= items.Count)
            {
                UnityEngine.Debug.LogError($"[P10BattleEvent_Combo] 阶段2 选中索引越界: idx={selectedIndex} " +
                                           $"候选数={(items == null ? -1 : items.Count)}（缓存缺失或与 UI 不同步）→ 中止");
                return;
            }

            var item = items[selectedIndex];
            int selectedLuck = (luck != null && selectedIndex < luck.Length) ? luck[selectedIndex] : 0;
            ApplySelectedCard(battle, entry, item, p10Wave, selectedLuck);

            // 本轮缓存已消费，避免下一轮/下一事件误用。
            if (proc != null)
            {
                proc.Phase2Items = null;
                proc.Phase2Luck = null;
            }
        }

        /// <summary>按 Type 分派应用（§4.7）；selectedLuck = 选中槽位的幸运加级（仅属性类 12/22/32 有意义）</summary>
        private void ApplySelectedCard(
            FsBattleLogic battle, FsComboPoolEntry entry, BattleSkillSelectionItem item, WaveData_P10BattleEvent wave, int selectedLuck = 0)
        {
            var comboData = wave != null ? battle.DataService.GetBattleEventComboData(wave.EventIndex) : null;
            var resultDesc = BuildResultDesc(battle, item, comboData != null ? comboData.ResultDesc : null);
            int eventId = wave != null ? wave.EventIndex.Value : 0;
            long mapId = Owner.Processor.GetMapLevelID().Value;

            var targets = new List<FsUnitLogic>();

            switch (entry.Type)
            {
                // ---------- 技能链路 ----------
                case P10Ext.ComboType_CharacterSkill:
                    {
                        P10Ext.CollectAlivePlayerUnitsOfCharacter(battle, entry.TargetCharacterId, targets);
                        ApplySkillCard(battle, item, targets, resultDesc);
                        // ⚠ ApplySkillSelection 内部已发 GE_BattlePhase_SkillEventResolve，这里**不重复发**
                        battle.TriggerThreeSelectDone(TriggerEntry.SkillSelectionDone, new FsSelectionDoneInfo
                        {
                            Kind = SelectionKind.SkillSelection,
                            SkillSelectionKey = item.SkillSelectionKey,
                            LuckUpgradeLevel = 0,
                        });
                        break;
                    }

                case P10Ext.ComboType_CampSkill:
                    {
                        battle.EntityService.CollectAlivePlayerUnits(targets);
                        var classData = battle.DataService.GetSkillSelectionData(item.SkillSelectionKey) as ClassSelectionData;
                        ApplySkillCard(battle, item, targets, resultDesc);
                        battle.TriggerThreeSelectDone(TriggerEntry.ClassSkillSelected, new FsSelectionDoneInfo
                        {
                            Kind = SelectionKind.ClassSelection,
                            SkillSelectionKey = item.SkillSelectionKey,
                            ClassType = classData != null ? classData.ClassType : P10Ext.ResolveClassTypeByHeroCamp(entry.TargetId),
                        });
                        RaiseClassUpgradeResolve(battle, eventId, mapId, item.SkillSelectionKey);
                        break;
                    }

                case P10Ext.ComboType_JobSkill:
                    {
                        battle.EntityService.CollectAlivePlayerUnits(targets);
                        var jobData = battle.DataService.GetSkillSelectionData(item.SkillSelectionKey) as JobSelectionData;
                        ApplySkillCard(battle, item, targets, resultDesc);
                        battle.TriggerThreeSelectDone(TriggerEntry.JobSkillSelected, new FsSelectionDoneInfo
                        {
                            Kind = SelectionKind.JobSelection,
                            SkillSelectionKey = item.SkillSelectionKey,
                            JobType = jobData != null ? jobData.JobType : (JobSelectionJobType)entry.TargetId,
                        });
                        RaiseJobUpgradeResolve(battle, eventId, mapId, item.SkillSelectionKey);
                        break;
                    }

                // ---------- 属性链路（AutoGen 虚拟卡 → 定向 PMO） ----------
                case P10Ext.ComboType_CharacterProperty:
                    P10Ext.CollectAlivePlayerUnitsOfCharacter(battle, entry.TargetCharacterId, targets);
                    ApplyPropertyCard(battle, item, targets, resultDesc, eventId, mapId, selectedLuck);
                    break;

                case P10Ext.ComboType_CampProperty:
                    P10Ext.CollectAlivePlayerUnitsOfCamp(battle, entry.TargetId, targets);
                    ApplyPropertyCard(battle, item, targets, resultDesc, eventId, mapId, selectedLuck);
                    break;

                case P10Ext.ComboType_JobProperty:
                    {
                        // 2026-11-25 需求：32 是「全体属性升级」（参考 PropertyUpgrade），
                        // 目标 = 全体存活我方；ComboJob_* 行只决定正向属性池，
                        // 其余属性进负向池（见 BuildComboAutoGenCards includeNegativePool）。
                        battle.EntityService.CollectAlivePlayerUnits(targets);
                        ApplyPropertyCard(battle, item, targets, resultDesc, eventId, mapId, selectedLuck);
                        break;
                    }

                default:
                    UnityEngine.Debug.LogError($"[P10BattleEvent_Combo] 应用时未知 Type={entry.Type}");
                    break;
            }
        }

        private static void ApplySkillCard(
            FsBattleLogic battle, BattleSkillSelectionItem item,
            List<FsUnitLogic> targets, string resultDesc)
        {
            if (targets == null || targets.Count == 0)
            {
                UnityEngine.Debug.LogWarning($"[P10BattleEvent_Combo] 技能卡 key={item.SkillSelectionKey} 目标单位为空 → 跳过应用");
                return;
            }
            // ApplySkillSelection 内部会自行发 SkillEventResolve 等事件，这里不重复发
            P10Ext.ApplySkillSelection(battle, targets, item.SkillSelectionKey, resultDesc);
        }

        private static void ApplyPropertyCard(
            FsBattleLogic battle, BattleSkillSelectionItem item,
            List<FsUnitLogic> targets, string resultDesc, int eventId, long mapId, int selectedLuck = 0)
        {
            // ⚠ AutoGen 卡没有 P10BattlePropertySelection 表行，
            //   PMO 配置来自卡自己的 skillData.effectConfig（生成时已按「基础+幸运」品质拼好并注册）。
            var ssData = battle.DataService.GetSkillSelectionData(item.SkillSelectionKey);
            if (ssData == null || ssData.skillData.effectConfig == null)
            {
                UnityEngine.Debug.LogError($"[P10BattleEvent_Combo] 属性卡 key={item.SkillSelectionKey} 找不到 ssData/effectConfig → 跳过");
                return;
            }

            var config = FsUnitPropertyModifyConfig.Parse(ssData.skillData.effectConfig);

            var info = new P10EventInfo
            {
                Key = item.SkillSelectionKey,
                Title = ssData.name,
                Desc = string.IsNullOrEmpty(resultDesc) ? ssData.desc : resultDesc,
                Icon = ssData.icon,
            };

            // 定向 PMO（既有 ApplyP10BattlePMO 无目标参数，不改它 —— 用新接口）
            P10Ext.ApplyComboPMOToUnits(battle, config, info, targets);

            // 触发器带真实幸运级（2026-11-25：12/22/32 幸运数值已接通；50003 仅判 SkillSelection kind，
            // 属性卡扩展统计时可直接用 LuckUpgradeLevel，此处先如实上报）
            battle.TriggerThreeSelectDone(TriggerEntry.PropertySelectionDone, new FsSelectionDoneInfo
            {
                Kind = SelectionKind.PropertySelection,
                SkillSelectionKey = item.SkillSelectionKey,
                LuckUpgradeLevel = selectedLuck,
            });

            var evt = GameEvent.Create<GE_BattlePhase_BuffEventResolve>(battle.GetCurrentCmd());
            evt.eventId = eventId;
            evt.mapId = mapId;
            evt.skillSelectionKey = item.SkillSelectionKey;
            evt.RaiseToBattle(battle);
            evt.Recycle();
        }

        private static void RaiseClassUpgradeResolve(FsBattleLogic battle, int eventId, long mapId, string key)
        {
            var e = GameEvent.Create<GE_BattlePhase_ClassUpgradeResolve>(battle.GetCurrentCmd());
            e.eventId = eventId;
            e.mapId = mapId;
            e.skillSelectionKey = key;
            e.RaiseToBattle(battle);
            e.Recycle();
        }

        private static void RaiseJobUpgradeResolve(FsBattleLogic battle, int eventId, long mapId, string key)
        {
            var e = GameEvent.Create<GE_BattlePhase_JobUpgradeResolve>(battle.GetCurrentCmd());
            e.eventId = eventId;
            e.mapId = mapId;
            e.skillSelectionKey = key;
            e.RaiseToBattle(battle);
            e.Recycle();
        }

        /// <summary>
        /// 结算文案模板替换（与 Stat 的 BuildResultDesc 同口径）：
        /// Combo 表的 ResultDesc 里含 {selectedName}/{selectedProp}，必须替换成选中卡名，
        /// 否则结算面板会直接显示字面占位符。
        /// </summary>
        private static string BuildResultDesc(FsBattleLogic battle, BattleSkillSelectionItem item, string template)
        {
            if (string.IsNullOrEmpty(template)) return string.Empty;

            var ssData = (battle != null && item != null) ? battle.DataService.GetSkillSelectionData(item) : null;
            string selectedName = ssData != null ? (ssData.name ?? string.Empty) : string.Empty;

            return template
                .Replace("{selectedName}", selectedName)
                .Replace("{selectedProp}", selectedName);
        }

        private static int GetWaveSeed(IWaveData data)
        {
            return data != null ? data.RandSeed : 0;
        }
    }
}