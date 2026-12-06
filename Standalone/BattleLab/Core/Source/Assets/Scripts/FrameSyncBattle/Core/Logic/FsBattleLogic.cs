using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.Hotfix;
using UnityEngine;
using Random = System.Random;

namespace FrameSyncBattle
{

    public enum RelationShip
    {
        Friend,
        Enemy,
        Neutral,
    }

    public enum FsWavePhase
    {
        None = 0 ,
        TransitionEnter = 10,
        Default = 20,
        Fight = 30,
        Event = 40,
        System = 50,
        End = 100,
    }

    public enum FsBattleTransitionPhase
    {
        None = 0,
        TransitionEnterStart = 10,
        TransitionEnter = 11,
        TransitionEnterEnd = 12,
    }


    public class FsEntityService
    {
        public FsEntityService(FsBattleLogic battle)
        {
            this.RefBattle = battle;
        }
        
        public FsBattleLogic RefBattle { get; private set; }

        //小心被错误操作
        public List<FsUnitLogic> Units { get; private set; }= new();

        public List<FsBattleItemLogic> Items { get; private set; }= new();
        public List<FsFxEntityLogic> Fx { get; private set; }= new();

        public Dictionary<int, FsEntityLogic> EntitiesMap = new();

        public FsBattleSceneMapLogic Scene { get; private set; }

        public FsUnitLogic FindUnitByCharacterId( string id )
        {
            return Units.Find(x => x.Data.Id.Equals(id));
        }
        
        public void UpdateEntityCache(FsEntityLogic entity, bool isAdd)
        {
            if (isAdd)
            {
                EntitiesMap.Add(entity.Id, entity);
                if (entity is FsUnitLogic unit)
                {
                    if (!unit.IsTeamHost) Units.Add(unit);
                }

                if (entity is FsBattleSceneMapLogic scene)
                {
                    Scene = scene;
                }
                if (entity is FsBattleItemLogic item)
                {
                    Items.Add(item);
                }
                if (entity is FsFxEntityLogic fx)
                {
                    Fx.Add(fx);
                }
            }
            else
            {
                EntitiesMap.Remove(entity.Id);
                if (entity is FsUnitLogic unit)
                {
                    Units.Remove(unit);
                }
                if (entity is FsBattleSceneMapLogic scene)
                {
                    Scene = null;
                }
                if (entity is FsBattleItemLogic item)
                {
                    Items.Remove(item);
                }
                if (entity is FsFxEntityLogic fx)
                {
                    Fx.Remove(fx);
                }
            }
        }

        protected readonly List<FsUnitLogic> TempList = new();

        public FsUnitLogic GetUnitById( string unitId )
        {
            return Units.Find(x => x.Data.Id.Equals(unitId));
        }

        
        public ICollection<FsFxEntityLogic> CollectFx(ICollection<FsFxEntityLogic> container, Func<FsBattleLogic, FsFxEntityLogic, bool> filter = null)
        {
            if (filter != null)
            {
                foreach (var unit in Fx)
                {
                    if (filter.Invoke(RefBattle, unit) == false) continue;
                    container.Add(unit);
                }
            }
            else
            {
                foreach (var unit in Fx)
                {
                    container.Add(unit);
                }
            }
            return container;
        }
        
        public ICollection<FsUnitLogic> CollectUnits(ICollection<FsUnitLogic> container, Func<FsBattleLogic, FsUnitLogic, bool> filter = null)
        {
            if (filter != null)
            {
                foreach (var unit in Units)
                {
                    if (filter.Invoke(RefBattle, unit) == false) continue;
                    container.Add(unit);
                }
            }
            else
            {
                foreach (var unit in Units)
                {
                    container.Add(unit);
                }
            }
            return container;
        }

        public ICollection<FsUnitLogic> CollectPlayerUnits(ICollection<FsUnitLogic> container)
        {
            return CollectUnits(container, (battle, unit) => unit.EntityType == FsEntityType.Unit && unit.TeamID == BattleUnitTeam.Player);
        }
        public ICollection<FsUnitLogic> CollectAlivePlayerUnits(ICollection<FsUnitLogic> container)
        {
            return CollectUnits(container, (battle, unit) => unit.EntityType == FsEntityType.Unit && unit.TeamID == BattleUnitTeam.Player && unit.IsLive());
        }



        public ICollection<FsUnitLogic> CollectEnemyUnits(ICollection<FsUnitLogic> container)
        {
            return CollectUnits(container, (battle, unit) => unit.EntityType == FsEntityType.Unit && unit.TeamID == BattleUnitTeam.Enermy);
        }

        public ICollection<FsUnitLogic> CollectUnitsWithSameTeam(ICollection<FsUnitLogic> container, FsUnitLogic unit)
        {
            return CollectUnits(container, (battle, u) => u.EntityType == FsEntityType.Unit && u.TeamID == unit.TeamID);
        }
        public ICollection<FsUnitLogic> CollectUnitsWithDifferentTeam(ICollection<FsUnitLogic> container, FsUnitLogic unit)
        {
            return CollectUnits(container, (battle, u) => u.EntityType == FsEntityType.Unit && u.TeamID != unit.TeamID);
        }
        
        
        public ICollection<FsUnitLogic> CollectUnitsInPositionRange2D(ICollection<FsUnitLogic> container, Vector3 position, float range,
            Func<FsBattleLogic, FsUnitLogic, bool> filter)
        {
            TempList.Clear();
            var aoiList = TempList;
            foreach (var unit in Units)
            {
                if (DistanceUtils.DistanceBetween2D(unit, position, true) <= range)
                {
                    aoiList.Add(unit);
                }
            }

            foreach (var unit in aoiList)
            {
                if (filter.Invoke(RefBattle, unit) == false) continue;
                container.Add(unit);
            }

            TempList.Clear();
            return container;
        }

        public ICollection<FsBattleItemLogic> CollectItems(ICollection<FsBattleItemLogic> container, Func<FsBattleLogic, FsBattleItemLogic, bool> filter = null)
        {
            if (filter != null)
            {
                foreach (var item in Items)
                {
                    if (filter.Invoke(RefBattle, item) == false) continue;
                    container.Add(item);
                }
            }
            else
            {
                foreach (var item in Items)
                {
                    container.Add(item);
                }
            }
            return container;
        }



        /// <summary>
        /// 目标对象是否能被作为AI目标
        /// </summary>
        /// <param name="source"></param>
        /// <param name="target"></param>
        /// <returns></returns>
        public bool IsEntityValidTobeTargeted(FsUnitLogic source, FsUnitLogic target)
        {
            if (source == null) return false;
            if (target == null) return false;
            if (target.IsDead || target.IsRemoved) return false;
            return true;
        }

        #region 获取敌对关系

        public RelationShip GetRelationship(FsUnitLogic source, FsUnitLogic target)
        {
            return GetRelationship(source.TeamID, target.TeamID);
        }

        public RelationShip GetRelationship(BattleUnitTeam source, BattleUnitTeam target)
        {
            if (IsFriend(source, target)) return RelationShip.Friend;
            if (IsEnermy(source, target)) return RelationShip.Enemy;
            if (IsNeutral(source, target)) return RelationShip.Neutral;
            return 0;
        }

        public bool IsFriend(BattleUnitTeam sourceTeam, BattleUnitTeam targetTeam)
        {
            return sourceTeam == targetTeam;
        }

        public bool IsEnermy(BattleUnitTeam sourceTeam, BattleUnitTeam targetTeam)
        {
            return sourceTeam != targetTeam;
        }

        public bool IsNeutral(BattleUnitTeam sourceTeam, BattleUnitTeam targetTeam)
        {
            return sourceTeam == BattleUnitTeam.Neutral || targetTeam == BattleUnitTeam.Neutral;
        }

        public bool IsFriend(BattleUnitTeam sourceTeam, FsUnitLogic target)
        {
            return IsFriend(sourceTeam, target.TeamID);
        }

        public bool IsEnermy(BattleUnitTeam sourceTeam, FsUnitLogic target)
        {
            return IsEnermy(sourceTeam, target.TeamID);
        }

        public bool IsNeutral(BattleUnitTeam sourceTeam, FsUnitLogic target)
        {
            return IsNeutral(sourceTeam, target.TeamID);
        }

        public bool IsFriend(FsUnitLogic source, FsUnitLogic target)
        {
            return IsFriend(source.TeamID, target.TeamID);
        }

        public bool IsEnemy(FsUnitLogic source, FsUnitLogic target)
        {
            return IsEnermy(source.TeamID, target.TeamID);
        }

        public bool IsNeutral(FsUnitLogic source, FsUnitLogic target)
        {
            return IsNeutral(source.TeamID, target.TeamID);
        }

        #endregion

    }


    /// <summary>
    /// 奖券服务
    /// 负责管理奖券数量，提供添加、消耗、查询等接口
    /// </summary>
    public class FsTicketService
    {
        public FsTicketService(FsBattleLogic battle)
        {
            this.RefBattle = battle;
            TicketCount = 0;
        }

        public FsBattleLogic RefBattle { get; private set; }

        /// <summary>当前奖券数量</summary>
        public int TicketCount { get; private set; }

        /// <summary>
        /// 获取当前奖券数量
        /// </summary>
        public int GetTicketCount()
        {
            return TicketCount;
        }

        /// <summary>
        /// 添加奖券，检查是否溢出，如溢出则插入 TicketBoxUpgrade 波次
        /// </summary>
        /// <param name="count">添加的奖券数量</param>
        /// <param name="currentWaveData">当前波次数据，用于获取 MapLevelId 和 WaveIndex</param>
        public void AddTicket(int count, IWaveData currentWaveData)
        {
            if (count <= 0) return;
            TicketCount += count;

            // 检查奖券是否已满
            if (IsTicketFull())
            {
                var setting = RefBattle.P10DataService.GetBattleSetting();
                int maxTicket = setting.ticketCntMax;

                // 奖券数量减去 MaxTicket
                TicketCount -= maxTicket;

                // 从父 WaveData 继承 MapLevelId、WaveIndex、RandSeed 创建 TicketBoxUpgrade
                int ticketBoxIndex = Game.Hotfix.BattleEventUtility.GetAndIncrementTicketBoxCount();

                // 插入 TicketBoxUpgrade 波次（延迟插入）
                var ticketBoxWave = WaveData_TicketBoxUpgrade.CreateByParent(currentWaveData, ticketBoxIndex);
                RefBattle.ProcessorHelper.AddWave(ticketBoxWave);
            }
        }

        /// <summary>
        /// 测试奖券是否已满（超过 ticketCntMax）
        /// </summary>
        /// <returns>true 表示奖券已满，可以进入 TicketBoxUpgrade</returns>
        public bool IsTicketFull()
        {
            var setting = RefBattle.P10DataService.GetBattleSetting();
            return TicketCount >= setting.ticketCntMax;
        }

        /// <summary>
        /// 消耗奖券（进入 TicketBoxUpgrade 时调用）
        /// </summary>
        /// <param name="count">消耗的奖券数量</param>
        public void ConsumeTicket(int count)
        {
            if (count <= 0) return;
            TicketCount = Mathf.Max(0, TicketCount - count);
        }

        /// <summary>
        /// 初始化奖券数量（从配置中读取初始值）
        /// </summary>
        public void InitFromSetting()
        {
            var setting = RefBattle.P10DataService.GetBattleSetting();
            TicketCount = setting.ticketCntInit;
        }
    }


    #region SkillSelection加权选择服务

    /// <summary>
    /// 自动生成技能（PMO 自动生成卡）的数值反查项：来自 P10BattlePropertySelection 行。
    /// </summary>
    public struct AutoGenPropertyValue
    {
        /// <summary>加成方式（沿用原行：数值属性 Pct / 百分比属性 Add）</summary>
        public NumericOperation Op;
        /// <summary>千分制数值（显示口径 = 值 ×0.1%）</summary>
        public int Value;
        /// <summary>来源 PropertySelection 行 Key（日志溯源用）</summary>
        public string SourceKey;
    }

    /// <summary>
    /// SkillSelection加权选择服务
    /// 负责管理友方属性权重池和TeamProperty技能缓存
    /// </summary>
    public class FsSkillSelectionService
    {
        public FsSkillSelectionService(FsBattleLogic battle)
        {
            RefBattle = battle;
        }

        private FsBattleLogic RefBattle { get; set; }

        /// <summary>
        /// 友方属性升级权重池
        /// Key: 属性类型, Value: 累计权重
        /// </summary>
        public Dictionary<FsUnitPropertyType, int> FriendPropertyWeightPool { get; private set; }

        // 2026-11-09：原 FriendClassWeightPool（P10BattleHeroPropertyFilter 的 Crit/Ulta/Heal/Pasv 派系权重池）
        // 已废弃；体系卡 2026-11-20 起优先按卡面 SelectWeight（稀有度 1..6 → 25/100/200/400/800/1200）抽取，
        // 卡面未配置时回退「阵营人口门槛档位权重」（见 P10Ext.GetClassCardWeight / ResolveClassSelectionTierWeights）。

        /// <summary>
        /// 已缓存的 TeamProperty 类型技能列表（按稀有度分类）
        /// Key: 稀有度等级 (BattleRarity), Value: 该稀有度下的技能列表
        /// </summary>
        public Dictionary<BattleRarity, List<SkillSelectionData>> CachedTeamPropertySkillsByRarity { get; private set; }

        /// <summary>
        /// 自动生成技能数值反查索引（战斗开始前构建）：
        /// 属性 → 稀有度 → (加成方式, 千分制数值)。
        /// 命中与否 = 该属性「可不可自动生成」的唯一判据（团队属性 / 全系增伤减伤等无行属性自然被剔除）。
        /// </summary>
        public Dictionary<FsUnitPropertyType, Dictionary<BattleRarity, AutoGenPropertyValue>> AutoGenPropertyValueIndex { get; private set; }

        /// <summary>
        /// 初始化 BuffSelection 加权选择系统
        /// 在战斗开始时调用，构建权重池和缓存技能
        /// </summary>
        public void Init()
        {
            FriendPropertyWeightPool = new Dictionary<FsUnitPropertyType, int>();
            CachedTeamPropertySkillsByRarity = new Dictionary<BattleRarity, List<SkillSelectionData>>();
            AutoGenPropertyValueIndex = new Dictionary<FsUnitPropertyType, Dictionary<BattleRarity, AutoGenPropertyValue>>();

            for (int i = 1; i <= (int)BattleRarity.Mythic; i++)
            {
                CachedTeamPropertySkillsByRarity[(BattleRarity)i] = new List<SkillSelectionData>();
            }

            BuildFriendPropertyWeightPool();
            CacheTeamPropertySkills();
            BuildAutoGenPropertyValueIndex();
        }

        /// <summary>
        /// 构建「自动生成技能」数值反查索引（战斗开始前，与 CacheTeamPropertySkills 同批）。
        /// 数据源 = 所有 PropertySelection 行（Enable 已在注册时过滤）。
        /// 行识别（兼容 AffectType=1/2/5 三种配置）：TemplateType 为 PMO 类，且
        /// （SSType 为 TeamPropertySkill/TeamPropertyUpgrade，或 PropertyRef 已配置）。
        /// 同一 (属性, 稀有度) 多行冲突时：按 row.Key 升序首写优先，并打一条 Warning 列出全部冲突行。
        /// </summary>
        private void BuildAutoGenPropertyValueIndex()
        {
            var rows = RefBattle.DataService.GetAllSkillSelectionDatas();
            if (rows == null) return;

            var conflicts = new List<string>();

            // 按 Key 升序保证「首写优先」结果稳定（不依赖字典遍历顺序）
            foreach (var ssData in rows.Where(x => x != null).OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                if (ssData.Rarity < BattleRarity.Common) continue;

                // ⚠ 跳过引擎的「空属性提升」降级占位行（Default_TeamPropertyN，EffectConfig 恒为 [PMO]{20#1#0}）。
                // 它们每个稀有度都有一行、属性与真实数值行相同，若不排除会在下面的「首写优先」中按 Key 升序抢占
                // （"Default_…" < "Team…"），使该属性反查值变成 0 → 生成的词条值也是 0 被丢弃，
                // 表现为「模版里有 N 个正向槽，但只出了 M<N 个词条」。
                if (ssData.IsDefaultKey) continue;

                if (!IsAutoGenValueSourceRow(ssData)) continue;
                if (!P10ConfigUtils.IsConfigMatch(ssData.skillData.effectConfig, P10ConfigUtils.P10PropertyModifyConfigTag)) continue;

                var config = FsUnitPropertyModifyConfig.Parse(ssData.skillData.effectConfig);
                if (config.modifiers == null) continue;

                for (int i = 0; i < config.modifiers.Length; i++)
                {
                    var modifier = config.modifiers[i];
                    if (modifier.Property == FsUnitPropertyType.None) continue;

                    // 0 值无法产生有效词条（值 × 系数 仍为 0 → 被丢弃），且会遮蔽同属性同稀有度的真实数值
                    if (modifier.Value == 0) continue;

                    if (!AutoGenPropertyValueIndex.TryGetValue(modifier.Property, out var byRarity))
                    {
                        byRarity = new Dictionary<BattleRarity, AutoGenPropertyValue>();
                        AutoGenPropertyValueIndex.Add(modifier.Property, byRarity);
                    }

                    if (byRarity.TryGetValue(ssData.Rarity, out var exist))
                    {
                        if (exist.Value != modifier.Value || exist.Op != modifier.OpType)
                        {
                            conflicts.Add($"{modifier.Property}@{ssData.Rarity}: 保留 {exist.SourceKey}({exist.Value}) 忽略 {ssData.Key}({modifier.Value})");
                        }
                        continue;
                    }

                    byRarity.Add(ssData.Rarity, new AutoGenPropertyValue
                    {
                        Op = modifier.OpType,
                        Value = modifier.Value,
                        SourceKey = ssData.Key,
                    });
                }
            }

            if (conflicts.Count > 0)
            {
                UnityEngine.Debug.LogWarning($"[AutoGenSkill] PropertySelection 数值反查存在 {conflicts.Count} 处 (属性,稀有度) 冲突（首写优先，按 Key 升序）：\n{string.Join("\n", conflicts)}");
            }
        }

        /// <summary>
        /// 该 Selection 行是否可作为自动生成技能的数值来源（PropertySelection 行判定）。
        /// 兼容 AffectType=1(Self)/2(AllFriendUnit)/5(TeamUpgrade) 三种配置：
        /// 行的主模板为 PMO 类，且（SSType 已是团队属性技能，或 PropertyRef 列已配置）。
        /// SkillSelection / ClassSelection 行的 PropertyRef 恒为 None 且 SSType 不同 → 自然排除。
        /// </summary>
        private static bool IsAutoGenValueSourceRow(SkillSelectionData ssData)
        {
            if (ssData == null) return false;

            var template = ssData.skillData.TemplateType;
            if (template != SkillSelectionTemplate.PropertySkill
                && template != SkillSelectionTemplate.TeamPropertySkill
                && template != SkillSelectionTemplate.TeamPropertyUpgrade)
                return false;

            if (ssData.SSType == SkillSelectionType.TeamPropertySkill
                || ssData.SSType == SkillSelectionType.TeamPropertyUpgrade)
                return true;

            return ssData.PropertyRef != FsUnitPropertyType.None;
        }

        /// <summary>
        /// 自动生成技能数值反查：命中返回 true。
        /// </summary>
        public bool TryGetAutoGenPropertyValue(FsUnitPropertyType property, BattleRarity rarity,
            out NumericOperation op, out int value)
        {
            op = NumericOperation.Add;
            value = 0;
            if (AutoGenPropertyValueIndex == null) return false;
            if (!AutoGenPropertyValueIndex.TryGetValue(property, out var byRarity)) return false;
            if (!byRarity.TryGetValue(rarity, out var data)) return false;

            op = data.Op;
            value = data.Value;
            return true;
        }

        /// <summary>
        /// 构建友方属性权重池
        /// 权重池 = Default (Id=="0") 权重 + Σ(每个存活友方英雄的权重)
        /// </summary>
        private void BuildFriendPropertyWeightPool()
        {
            var defaultData = RefBattle.DataService.GetDefaultBattleHeroPropertyFilterData();
            if (defaultData != null)
            {
                foreach (var kvp in defaultData.PropertyDict)
                {
                    AddToWeightPool(kvp.Key, kvp.Value);
                }
            }

            var aliveUnits = new List<FsUnitLogic>();
            RefBattle.EntityService.CollectAlivePlayerUnits(aliveUnits);

            foreach (var unit in aliveUnits)
            {
                if (unit.TeamID != BattleUnitTeam.Player || !unit.IsLive())
                    continue;

                var heroData = RefBattle.DataService.GetBattleHeroPropertyFilterData(unit.Data.Id);
                if (heroData != null && heroData.PropertyDict.Count > 0)
                {
                    foreach (var kvp in heroData.PropertyDict)
                    {
                        AddToWeightPool(kvp.Key, kvp.Value);
                    }
                }
            }
        }

        private void AddToWeightPool(FsUnitPropertyType propertyType, int weight)
        {
            if (weight <= 0) return;

            if (FriendPropertyWeightPool.ContainsKey(propertyType))
                FriendPropertyWeightPool[propertyType] += weight;
            else
                FriendPropertyWeightPool[propertyType] = weight;
        }

        private void RemoveFromWeightPool(FsUnitPropertyType propertyType, int weight)
        {
            if (weight <= 0) return;

            if (FriendPropertyWeightPool.ContainsKey(propertyType))
                FriendPropertyWeightPool[propertyType] = Math.Max(0, FriendPropertyWeightPool[propertyType] - weight);
        }

        private void CacheTeamPropertySkills()
        {
            var allTeamPropertyDatas = RefBattle.DataService.GetAllTeamPropertySkillSelectionDatas();

            foreach (var ssData in allTeamPropertyDatas)
            {
                var rarity = (BattleRarity)ssData.Level;

                if (CachedTeamPropertySkillsByRarity.ContainsKey(rarity))
                {
                    if (!CachedTeamPropertySkillsByRarity[rarity].Exists(x => x.Key == ssData.Key))
                    {
                        CachedTeamPropertySkillsByRarity[rarity].Add(ssData);
                    }
                }
            }
        }

        /// <summary>
        /// 更新权重池（单位死亡时调用）
        /// </summary>
        public void OnUnitDead(FsUnitLogic unit)
        {
            if (unit == null || unit.TeamID != BattleUnitTeam.Player)
                return;

            var heroData = RefBattle.DataService.GetBattleHeroPropertyFilterData(unit.Data.Id);
            if (heroData != null)
            {
                foreach (var kvp in heroData.PropertyDict)
                    RemoveFromWeightPool(kvp.Key, kvp.Value);
            }
        }

        /// <summary>
        /// 更新权重池（单位复活时调用）
        /// </summary>
        public void OnUnitRevive(FsUnitLogic unit)
        {
            if (unit == null || unit.TeamID != BattleUnitTeam.Player)
                return;

            var heroData = RefBattle.DataService.GetBattleHeroPropertyFilterData(unit.Data.Id);
            if (heroData != null)
            {
                foreach (var kvp in heroData.PropertyDict)
                    AddToWeightPool(kvp.Key, kvp.Value);
            }
        }

        /// <summary>
        /// 加权随机选择属性类型
        /// </summary>
        public FsUnitPropertyType SelectPropertyByWeight(Random random)
        {
            if (FriendPropertyWeightPool.Count == 0)
                return FsUnitPropertyType.None;

            var totalWeight = 0;
            foreach (var kvp in FriendPropertyWeightPool)
                totalWeight += kvp.Value;

            if (totalWeight <= 0)
                return FsUnitPropertyType.None;

            int roll = random.Next(0, totalWeight);
            int cumulative = 0;

            foreach (var kvp in FriendPropertyWeightPool)
            {
                cumulative += kvp.Value;
                if (roll < cumulative)
                    return kvp.Key;
            }

            return FriendPropertyWeightPool.Keys.Last();
        }

        /// <summary>
        /// 从缓存的技能中获取指定稀有度的 TeamProperty 技能
        /// </summary>
        public List<SkillSelectionData> GetCachedTeamPropertySkills(BattleRarity rarity)
        {
            if (CachedTeamPropertySkillsByRarity.TryGetValue(rarity, out var list))
                return list;
            return new List<SkillSelectionData>();
        }
    }

    #endregion
    public enum FsBattlePlayState
    {
        WaitStart,
        Play,
        Pause,
        End,
    }


    public partial class FsBattleLogic
    {
        public string GetGameStateMsg()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($">>>>>>>>>>GameState  GameFrame:{FrameIndex}<<<<<<<<<<");
            sb.AppendLine($"===Units===");
            foreach (var entity in EntityService.CollectUnits(new List<FsUnitLogic>()))
            {
                sb.AppendLine(entity.DebugMsg());
            }
            sb.AppendLine($"===Units===");
            return sb.ToString();
        }

        /// <summary>
        /// 波次胜利复活：把本波死亡且挂起复活（PendingRelive，未 Remove）的玩家单位统一复活。
        ///
        /// 调用时机：Fight_WinWaitAllUnit 全部就绪、切换到 Relive 演出状态之前（WinWait.OnLeave 前的统一入口），
        /// 保证 GE_BattlePhase_FinishFight、BattleEnd 触发器、AfterFightService.OnAfterFight、
        /// GE_BattlePhase_FinishWave 看到的都是复活后的阵容，复活单位正常收到波次末清理。
        /// 单位侧细节（15% 血量、套装 ReEnable、Birth 登场 + 保护窗、权重池回加）由 FsUnitLogic.SetRelive 完成。
        /// 开关关闭或无挂起单位时为空操作，不影响现网行为。
        /// </summary>
        public void ReviveDeadPlayersOnWaveEnd(FsCmd cmd)
        {
            var pending = new List<FsUnitLogic>();
            foreach (var unit in EntityService.Units)
            {
                if (unit.IsDead && unit.PendingRelive && !unit.IsRemoved
                    && unit.TeamID == BattleUnitTeam.Player)
                    pending.Add(unit);
            }
            foreach (var unit in pending)
                unit.SetRelive(this);
#if UNITY_EDITOR
            if (pending.Count > 0)
                FsBattleLogUnity.Log(this, $"★★★【波次复活】复活玩家单位 x{pending.Count}：{string.Join(", ", pending.Select(u => $"{(u.Data?.Id ?? u.Id.ToString())}"))}", BattleLogType.BattlePhase);
#endif
        }

    }
    
    public partial class FsBattleLogic
    {
        public FsEntityService EntityService { get; private set; }

        /// <summary>
        /// 战斗全局动态参数服务（Lucky / Exp / Armor 等）。
        /// 由原 FsLuckyAndExpService 合并而来。
        /// </summary>
        public FsBattleGlobalDynamicService GlobalDynamicService { get; private set; }

        public FsTicketService TicketService { get; private set; }

        public FsSkillSelectionService SkillSelectionService { get; private set; }

        public FsBattlePositionManager PositionManager { get; private set; }

        public IAfterFightService AfterFightService { get; private set; }

        public DisplayCutService DisplayCutService { get; private set; }

        public FsBossMadService BossMadService { get; private set; }

        /// <summary>Adventure [BBUF] 战前施放 Buff 缓存服务。</summary>
        public FsBattleBuffCacheService BuffCacheService { get; private set; }

        /// <summary>Adventure [EADD] 后续波次追加敌方单位缓存（整局累积，无持续场数）。</summary>
        public FsBattleEnemyAddService EnemyAddService { get; private set; }


        /// <summary>当前战斗的赌博结果（增强系数）</summary>
        public BattleGambleResult CurrentGambleResult { get; private set; }

        public void SetGambleResult(BattleGambleResult result)
        {
            CurrentGambleResult = result;
        }

        public BattleGambleResult GetGambleResult()
        {
            return CurrentGambleResult ?? BattleGambleResult.Create();
        }

        public void ReleaseGambleResult()
        {
            CurrentGambleResult = null;
        }

        public int EntityIdGenerator { get; private set; }
        //public GameEventHandler EventHandler { get; private set; } = new GameEventHandler();

        protected FsLinkedList<FsEntityLogic> Entities = new();

        /// <summary>仅在开战时调用：对决模式按波次种子打乱单位轮询，非单位实体保留原位置。</summary>
        public void ShuffleDuelUnitUpdateOrder(int waveSeed)
        {
            if (!IsDuelMode) return;

            var slots = new List<LinkedListNode<FsEntityLogic>>();
            var units = new List<FsUnitLogic>();
            for (var node = Entities.First; node != null; node = node.Next)
            {
                if (node.Value is FsUnitLogic unit && !unit.IsTeamHost)
                {
                    slots.Add(node);
                    units.Add(unit);
                }
            }

            // 2026-11-27：先恢复稳定输入顺序，再用独立随机源洗牌；不消耗战斗主随机序列。
            units.Sort((a, b) => a.Id.CompareTo(b.Id));
            int shuffleSeed = unchecked(waveSeed ^ 0x5D17A3);
            var random = new Random(shuffleSeed);
            for (int i = units.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                var temp = units[i];
                units[i] = units[j];
                units[j] = temp;
            }

            // 直接替换单位槽位，保持场景、队伍宿主、子弹等实体的槽位不变。
            for (int i = 0; i < slots.Count; i++) slots[i].Value = units[i];
            EntityService.Units.Clear();
            EntityService.Units.AddRange(units);
            FsBattleLogUnity.Log(this,
                $"[DuelUnitUpdateOrder] waveSeed={waveSeed} shuffleSeed={shuffleSeed} order={string.Join(",", units.Select(u => $"{u.Id}:{u.TeamID}"))}",
                BattleLogType.BattlePhase);
        }

        public List<SkillSelectionData> GetCachedTeamPropertySkills(BattleRarity rarity)
        {
            return SkillSelectionService.GetCachedTeamPropertySkills(rarity);
        }

        public Dictionary<FsUnitPropertyType, int> GetFriendPropertyWeightPool() 
        { 
            return SkillSelectionService.FriendPropertyWeightPool; 
        }

        /// <summary>
        /// 自动生成技能数值反查（战斗开始前由 FsSkillSelectionService.Init 构建）。
        /// 命中 = 该属性在该稀有度下可自动生成。
        /// </summary>
        public bool TryGetAutoGenPropertyValue(FsUnitPropertyType property, BattleRarity rarity,
            out NumericOperation op, out int value)
        {
            return SkillSelectionService.TryGetAutoGenPropertyValue(property, rarity, out op, out value);
        }

        /// <summary>自动生成技能数值反查索引（只读，供调试工具/日志；未 Init 时可能为 null）</summary>
        public Dictionary<FsUnitPropertyType, Dictionary<BattleRarity, AutoGenPropertyValue>> GetAutoGenPropertyValueIndex()
        {
            return SkillSelectionService.AutoGenPropertyValueIndex;
        }

        
        virtual public FsFxEntityLogic CreateFxEntity(
            string fx,
            float scale,
            Vector3 pos,
            Vector3 euler , 
            bool autoPlay = true,
            float autoRemoveTime = -1f
            )
        {
            return null;
        }
        
        virtual public FsBuffFxEntityLogic CreateBuffFx
        (FsUnitLogic owner, BuffBase buff)
        {
            return null;
        }

        virtual public FsStatBuffFxEntityLogic CreateStatBuffFx
        (FsUnitLogic owner, FsUnitPropertyModify modifier, string fx, float scale, Vector3 pos, Vector3 euler, Vector3 offset = default, bool autoPlay = true, float autoRemoveTime = -1f)
        {
            return null;
        }

        /// <summary>
        /// 技能获得特效：与 CreateStatBuffFx 同渲染链（FsStatBuffFxView / FsPropertyBuffPlayer），
        /// 但图标显示传入的技能 icon（IconName）而非属性类型图标。
        /// </summary>
        virtual public FsStatBuffFxEntityLogic CreateSkillBuffFx
        (FsUnitLogic owner, string iconName, string fx, float scale, Vector3 pos, Vector3 euler, Vector3 offset = default, bool autoPlay = true, float autoRemoveTime = -1f)
        {
            return null;
        }

        virtual public FsFxEntityLogic CreateFxEntity(
            FsUnitLogic attachUnit,
            string fxBoneRef,
            float offsetX,
            float offsetY,
            string fx,
            float scale,
            bool autoPlay = true,
            P10SkillEffectCastType castType = P10SkillEffectCastType.None,
            FsUnitLogic targetUnit = null,
            float AutoRemoveTime = -1f ){ return null ; }

        /// <summary>
        /// 在场景中创建一个 EventObj（带 Show / Hide 动画的场景对象，如 Loot Model、出现/离开 VFX）。
        /// 与 CreateFxEntity 的区别：返回值是 FsBattleEventObjLogic（继承 FsBattleSceneEntityLogic），
        /// 其生命周期由 GE_BattlePhase_EventResolve / GE_BattlePhase_FinishWave 驱动走 Hide 动画后被 Remove。
        /// 真实实现位于 FsBattleGame，FSM / 纯逻辑分支中不要直接 AddEntity，统一走这个入口。
        /// </summary>
        virtual public FsBattleEventObjLogic CreateSceneEntity(
            string viewModel,
            Vector3 pos,
            Vector3 euler,
            FsBattleEventObjData initData)
        {
            return null;
        }

        virtual public T AddEntity<T>(BattleUnitTeam team,FsEntityType entityType,Vector3 pos,Vector3 euler, object initData) where T : FsEntityLogic, new()
        {
            EntityIdGenerator++;//ID增长
            var entity = new T();
            entity.SetPosition(pos).SetEuler(euler);
            entity.Init(this, team,entityType, initData);
            entity.OnCreate(this);
            Entities.Add(entity);
            EntityService.UpdateEntityCache(entity,true);
            if (entity is FsUnitLogic unit && unit.IsFormationUnit && PositionManager is { IsEnabled: true })
                PositionManager.OnUnitSpawned(unit);
            if (entity is FsUnitLogic createdUnit && !createdUnit.IsTeamHost)
                QueueUnitSkillInitialization(createdUnit);
            return entity;
        }

        public void RemoveEntity(FsEntityLogic entity)
        {
            if (!Entities.Remove(entity)) return;
            EntityService.UpdateEntityCache(entity,false);
            if (entity is FsUnitLogic removedUnit && !removedUnit.IsTeamHost)
                RefreshAuraMembers();
            entity.OnRemove(this);
        }

        public void CleanEntity()
        {
            ClearTeamSkillRuntime();
            foreach (var entity in Entities)
            {
                RemoveEntity(entity);
            }
        }

    }

    public delegate void OnBattleEndEvent(FsBattleLogic battle,int winTeam);


    public enum BattleUnitTeam
    {
        None = 0,
        Player = 1,
        Enermy = 2,
        Enermy2 = 3,
        Neutral = 99,
    }

    public enum BattleRowType
    {
        None = 0 ,
        FixedLocation = 1,
        Auto = 2,
    }

    public partial class FsBattleLogic
    {
        public const int PlayerTeam = 1;
        public const int EnemyTeam = 2;
        
        public OnBattleEndEvent OnBattleEnd { get; set; }
        
        public bool IsReplayMode { get; private set; } = false;
        public int RandomSeed { get; private set; }
        public Random RandomGen { get; private set; }
        
        public FsBattleStartData StartData { get; private set; }

        /// <summary>Whole-battle damage results; frozen before the final result event is raised.</summary>
        public BattleDamageStatistics DamageStatistics { get; } = new BattleDamageStatistics();

        /// <summary>是否英雄对决模式（由 <see cref="FsBattleStartData.IsDuelMode"/> 下发）。</summary>
        public bool IsDuelMode => StartData != null && StartData.IsDuelMode;

        /// <summary>
        /// 英雄对决模式的生命系数：&gt;1 时单位生命上限放大、生命挂钩数值（伤害/治疗/护甲上限等）同比缩小。
        /// 非对决模式 / P10DataService 未就位 / 表值非法时返回 1（等价于原逻辑，不做任何缩放）。
        /// </summary>
        public float DuelHpScale
        {
            get
            {
                if (StartData == null || !StartData.IsDuelMode)
                    return 1f;

                var setting = P10DataService?.GetBattleSetting();
                float scale = setting != null ? setting.DuelModeHpScale : 1f;
                return scale > 0f ? scale : 1f;
            }
        }

        /// <summary>
        /// 英雄对决模式的「获得护甲 / 获得治疗」系数：
        /// 最终治疗获得量、最终护甲获得量（仅正值）乘以本系数。
        /// 非对决模式 / P10DataService 未就位 / 表值非法（&lt;=0）时返回 1（不缩放）。
        /// </summary>
        public float DuelHealArmorGainScale
        {
            get
            {
                if (StartData == null || !StartData.IsDuelMode)
                    return 1f;

                var setting = P10DataService?.GetBattleSetting();
                float scale = setting != null ? setting.DuelModeHealArmorGainScale : 1f;
                return scale > 0f ? scale : 1f;
            }
        }

        // public FsAutoBattleAI AutoBattleAI { get; private set; }
        /**负责基础战斗相关的Data数据存取*/
        public FsBattleDataService DataService { get; private set; }
        /**P10主要负责配置化战斗效果的支持*/
        public P10DataService P10DataService { get; private set; }
        public FsBattlePlayState PlayState { get; private set; }
        public GameEventHandler<FsBattleEvent> LogicEventHandler { get; private set; }
        public IFsBattleGameBlock GameBlock { get; protected set; }

        /// <summary>
        /// 预计算的技能选择数据缓存，key = unitId，value = 该英雄所有可用的SkillSelectionData
        /// 在InitStartData()中初始化，之后只读
        /// </summary>
        private Dictionary<string, List<SkillSelectionDataWithUnit>> _skillSelectionCache;

        /// <summary>
        /// 按 unitId 分类的技能选择缓存，key = unitId，value = 该角色所有可用的 SkillSelectionData
        /// </summary>
        private Dictionary<string, List<SkillSelectionData>> _skillSelectionCacheByUnitId;

        /// <summary>
        /// Default 技能（降级用），key = BattleRarity
        /// </summary>
        private Dictionary<BattleRarity, List<SkillSelectionData>> _defaultSkillsByRarity;

        /// <summary>
        /// Default 属性提升 Buff（降级用），key = BattleRarity
        /// </summary>
        private Dictionary<BattleRarity, List<SkillSelectionData>> _defaultBuffByRarity;

        /// <summary>
        /// 记录已选择的技能 Key（用于 CalculateCharacterWeights 权重计算）
        /// </summary>
        private HashSet<string> _selectedSkillKeys;

        private float m_playSpeed = 1.0f;
        public float PlaySpeed => m_playSpeed;

        public bool IsInFight=> GetBattlePhase() == FsWavePhase.Fight;

        // 设置战斗的全局播放速度
        // 会影响战斗中的子弹，特效，动画等
        public void SetPlaySpeed(float speed)
        {
            m_playSpeed = speed;
        }

        /// <summary>
        /// 交互选择策略（默认 null = 不启用，行为与改造前完全一致）。
        ///
        /// 约定：Core **不会**自动调用策略，也不改变 <see cref="PopEventBlock"/> 的既有流程；
        /// 由宿主在交互块出现时主动调用（Unity 各页 TryAutoPlay / BattleLab 的 Host-driven 应答），
        /// 拿到 returnCode 后按各自既有路径回包（Unity: FireFinishEventArgs；Harness: cmd.BlockReturn）。
        /// 实现见 Core/Logic/Policy/（Random/RarityFirst/HeroFirst/Fixed）。
        /// </summary>
        public ISelectionPolicy SelectionPolicy { get; set; }

        /// <summary>
        /// 决策记录出口（默认 null = 不记录）。宿主把它接到 JSONL/日志即可；
        /// Core 只在宿主完成一次选择后透传，不做任何自动落盘。
        /// </summary>
        public System.Action<FsPolicyDecisionRecord> DecisionSink { get; set; }

        /// <summary>
        /// 处理waveData阻塞逻辑
        /// 只有Game中才有实际实现
        /// </summary>
        /// <param name="waveData"></param>
        public virtual void PopEventBlock(IFsBattleWaveProcessor processor)
        {
        }

        public FsBattleLogic()
        {
            
        }
        /**当前波次下标*/
        //public int WaveIndex { get; private set; }
        
        //public IWaveData CurrentWave
        //{
        //    get
        //    {
        //        if (WaveIndex >= StartData.WaveDataList.Count)
        //            return null;
        //        return StartData.WaveDataList[WaveIndex];
        //    }
        //}

        #region  GetData 

        public IWaveData CurrentWaveData
        {
            get {
                return ProcessorHelper?.GetCurrentWaveData();
                //if ( fsBattleWaveDataList == null )
                //    return null;
                //return fsBattleWaveDataList.GetCurrentWaveData();
            }
        }

        #endregion

        public FsBattleWaveProcessorHelper ProcessorHelper { get; private set; }
        //public FsBattleWaveDataList fsBattleWaveDataList { get; private set; }

        #region 对外数据接口

        public FsWavePhase GetBattlePhase()
        {
            if ( ProcessorHelper == null || ProcessorHelper.CurrentProcessor == null )
                return FsWavePhase.None;

            return ProcessorHelper.CurrentProcessor.GetCurrentPhase();
        }

        #endregion

        #region  生命周期相关
        protected virtual void CommonInit()
        {
            DamageStatistics.Reset();
            equipmentSetActionSequence = 0;
            LogicEventHandler = new GameEventHandler<FsBattleEvent>();
            // WaveIndex = 0;
            WinTeam = 0;
            PlayState = FsBattlePlayState.WaitStart;
            // AutoBattleAI = new FsAutoBattleAI();
            EntityService = new FsEntityService(this);
            GlobalDynamicService = new FsBattleGlobalDynamicService(this);
            TicketService = new FsTicketService(this);
            SkillSelectionService = new FsSkillSelectionService(this);
            BuffCacheService = new FsBattleBuffCacheService(this);
            EnemyAddService = new FsBattleEnemyAddService(this);
            AfterFightService = new AfterFightService_Default(this);
            DisplayCutService = new DisplayCutService(this);
            BossMadService = new FsBossMadService();
            PositionManager = new FsBattlePositionManager(this);
            dropItemConfig.Clear();

            //外部提供
            //DataService = new FsBattleDataService();
            //P10DataService = new P10DataService(DataService,null);
        }

        /// <summary>
        /// 初始化波次和Processor， 必须在 InitStartData() 之后调用
        /// 这里会添加初始和结尾波次
        /// </summary>
        public void InitWaveAndProcessor(FsBattleStartData startData)
        {
            ProcessorHelper = new FsBattleWaveProcessorHelper(this, startData.BigMapData, startData.WaveDataList);

        }
        
        /// <summary>
        /// 基础初始化
        /// </summary>
        /// <param name="fps"></param>
        /// <param name="seed"></param>
        /// <returns></returns>
        public FsBattleLogic Init(int fps,int seed)
        {
            CommonInit();
            IsReplayMode = false;
            Fps = fps;
            RandomSeed = seed;
            RandomGen = new Random(RandomSeed);
            //replay save init
            ReplaySave = new FsBattleReplay();
            return this;
        }

        public FsBattleLogic InitByReplay(FsBattleReplay replay)
        {
            CommonInit();
            IsReplayMode = true;
            this.Fps = replay.Fps;
            this.RandomSeed = replay.Seed;
            this.RandomGen = new Random(RandomSeed);
            ReplaySave = null;
            Replay = replay;
            return this;
        }
        
        /// <summary>
        /// 初始化战斗实体
        /// </summary>
        /// <param name="startData"></param>
        /// <returns></returns>
        public FsBattleLogic InitStartData(FsBattleStartData startData)
        {
            // 触发器护栏：每场战斗重置递归深度 / 单帧预算告警状态
            ResetTriggerGuards();

            this.RemainHealingRes = startData.HealingRes;
            clearingTeamSkills = false;
            StartData = startData;
            DamageStatistics.BeginBattle();
            BeginUnitInitializationBatch();

            // 注册全局事件触发器（ClassSkillSelected / SkillSelectionDone / PropertySelectionDone / ThreeSelectDone / AdventureSelectDone / BattleStart / BattleEnd）
            RegisterGlobalEventTriggers();

            var scene = AddEntity<FsBattleSceneMapLogic>(0, FsEntityType.Scene, Vector3.zero, new Vector3(0,0,0), startData.SceneName);
            //player battle units init
            foreach (var startUnitData in startData.PlayerTeamUnits)
            {
                var ap = this.DataService.GetTeamIndexPoint(BattleUnitTeam.Player, startUnitData.positionID);
                var initData = startUnitData.GetInitData(this.DataService, DuelHpScale);
                var unit = this.AddEntity<FsUnitLogic>(BattleUnitTeam.Player, FsEntityType.Unit,ap.Position,ap.Euler, initData);
                int slotId = ((int)startUnitData.positionID.Row - 1) * 3 + startUnitData.positionID.Index;
                DamageStatistics.RegisterHero(unit, unit.HeroId, slotId);
                unit.WaitingForInitialBirth = true;
                // unit.SetCustomData("InitPosId",startUnitData.positionID);
            }

            GetOrCreateTeamHost(BattleUnitTeam.Player);
            InstallPendingUnitSkills();

            // 预计算技能选择数据缓存（Unit创建完毕之后）
            PrecomputeSkillSelectionCache();

            // 【EditorJD 预置 SS】全局"已选"账播种 + 战斗级团队 SS 应用。
            // 必须在 PrecomputeSkillSelectionCache() 之后：该方法内部会 new HashSet 重置 _selectedSkillKeys（见本文件 :1230）。
            ApplyInitSkillSelections(startData);
            EndUnitInitializationBatch();

            // 初始化 SkillSelection 加权选择系统
            SkillSelectionService.Init();

            StartData = startData;
            ReplaySave?.Init(this.Fps,this.RandomSeed,StartData);

            // 其他需要使用StartData 初始化的模块
            InitWaveAndProcessor(startData);

            AfterFightService?.InitStartData(startData);

            // 全局动态参数（Lucky / Exp / Armor）的播种已移至 InitService（需 P10DataService 就位）

            
            // Init Battle Factor 
            return this;
        }

        public FsBattleLogic InitService(FsBattleDataService service,P10DataService p10DataService)
        {
            this.DataService = service;
            this.P10DataService = p10DataService;


            FsBattleLogic.BasicDodge = P10DataService.GetBattleSetting().Damage_BasicDodge;
            FsBattleLogic.BasicCriticalPct = P10DataService.GetBattleSetting().Damage_BasicCriticalPct;
            FsBattleLogic.BasicCriticalBonus = P10DataService.GetBattleSetting().Damage_BasicCriticalBonus;
            FsBattleLogic.FactorA = P10DataService.GetBattleSetting().Damage_FactorA;
            FsBattleLogic.FactorB = P10DataService.GetBattleSetting().Damage_FactorB;
            FsBattleLogic.FactorC = P10DataService.GetBattleSetting().Damage_FactorC;
            FsBattleLogic.FactorD = P10DataService.GetBattleSetting().Damage_FactorD;
            FsBattleLogic.DefAtkLevelCoef = P10DataService.GetBattleSetting().DefAtkLevelCoef;
            FsBattleLogic.DefAtkLevelConst = P10DataService.GetBattleSetting().DefAtkLevelConst;

            TicketService.InitFromSetting();

            // 全局动态参数（Lucky / Exp / Armor）播种：必须在 P10DataService 就位之后
            GlobalDynamicService.InitFromSetting();

            PositionManager.IsEnabled = P10DataService.GetBattleSetting().IsPositionManagerEnabled;
            // 校验日志：确认站位系统总开关最终生效值（代码已强制开启，battleSetting 的 EnablePositionManager 字段不再控制开关）
            FsBattleLogUnity.Log(this,
                $"【PositionManager 校验】总开关 IsPositionManagerEnabled={PositionManager.IsEnabled}（配置字段 EnablePositionManager={P10DataService.GetBattleSetting().EnablePositionManager}）",
                BattleLogType.BattlePhase);
            if (PositionManager.IsEnabled)
                PositionManager.InitializeGroups();
            else
                FsBattleLogUnity.Log(this, "【PositionManager 校验】总开关关闭：不初始化对决组（若远程出现此日志说明代码/热更未生效）", BattleLogType.BattlePhase);

            return this;
        }

        /// <summary>
        /// 预计算所有英雄的可用技能选择数据并缓存
        /// 在InitStartData()中调用，Unit创建完毕之后
        /// 缓存结构：
        /// - _skillSelectionCache: 按 unitId 组织，用于角色选择后的技能过滤
        /// - _defaultSkillsByRarity: Default技能降级用
        /// </summary>
        private void PrecomputeSkillSelectionCache()
        {
            // 初始化按 unitId 的缓存（保留原有逻辑）
            _skillSelectionCache = new Dictionary<string, List<SkillSelectionDataWithUnit>>();
            _skillSelectionCacheByUnitId = new Dictionary<string, List<SkillSelectionData>>();
            _defaultSkillsByRarity = new Dictionary<BattleRarity, List<SkillSelectionData>>();
            _defaultBuffByRarity = new Dictionary<BattleRarity, List<SkillSelectionData>>();

            // 初始化已选择技能记录
            _selectedSkillKeys = new HashSet<string>();

            // 初始化各稀有度的列表（default skills 仍然按 rarity 存储，用于降级）
            for (int i = 1; i <= (int)BattleRarity.Mythic; i++)
            {
                _defaultSkillsByRarity[(BattleRarity)i] = new List<SkillSelectionData>();
                _defaultBuffByRarity[(BattleRarity)i] = new List<SkillSelectionData>();
            }

            // 1. 收集所有友方存活英雄
            var allAliveUnits = new List<FsUnitLogic>();
            EntityService.CollectAlivePlayerUnits(allAliveUnits);

            // 2. 获取所有可用的 SkillSelectionData
            var allSkillSelectionDatas = DataService.GetAllSkillSelectionDatas();

            // 收集所有存活玩家的 UnitId 集合，用于按 UnitRef 过滤
            var aliveUnitIds = new HashSet<string>();
            foreach (var unit in allAliveUnits)
            {
                if (unit.IsLive())
                {
                    aliveUnitIds.Add(unit.Data.Id);
                }
            }

            // 3. 遍历所有技能，按 unitId 分组（排除 Default 技能）
            foreach (var ssData in allSkillSelectionDatas)
            {
                if ( ssData == null ) continue;
                // 标记是否为 Default 技能
                if (ssData.IsDefault)
                {
                    if ( ssData.IsDefaultSkill)
                    {
                        if (_defaultSkillsByRarity.ContainsKey(ssData.Rarity))
                        {

                            _defaultSkillsByRarity[ssData.Rarity].Add(ssData);
                        }
                    }
                    else
                    {
                        // Default 属性提升 Buff
                        if (_defaultBuffByRarity.ContainsKey(ssData.Rarity))
                        {
                            _defaultBuffByRarity[ssData.Rarity].Add(ssData);
                        }
                    }
                    continue; // Default 技能不加入 unitId 缓存
                }

                // 筛选条件：UnitRef 匹配存活玩家（AllPlayer/AllParent 视为全局技能，不加入缓存）
                if (ssData.UnitRef == SkillSelectionData.AllPlayer || ssData.UnitRef == SkillSelectionData.AllParent)
                    continue;

                if (!aliveUnitIds.Contains(ssData.UnitRef))
                    continue;

                if ( !ssData.Enable )
                    continue;

                // 加入缓存
                if (_skillSelectionCacheByUnitId.ContainsKey(ssData.UnitRef))
                {
                    _skillSelectionCacheByUnitId[ssData.UnitRef].Add(ssData);
                }
                else
                {
                    _skillSelectionCacheByUnitId[ssData.UnitRef] = new List<SkillSelectionData>() { ssData };
                }

            }



            // 4. 保留原有按 unitId 的缓存逻辑（用于角色选择）
            foreach (var unit in allAliveUnits)
            {
                if (unit.TeamID != BattleUnitTeam.Player || !unit.IsLive())
                    continue;

                var unitId = unit.Data.Id;
                if (_skillSelectionCache.ContainsKey(unitId))
                    continue;

                var datas = new List<SkillSelectionDataWithUnit>();
                foreach (var ssData in allSkillSelectionDatas)
                {
                    if (ssData.UnitRef == unitId)
                    {
                        datas.Add(new SkillSelectionDataWithUnit()
                        {
                            SSData = ssData,
                            unitId = unitId,
                        });
                    }
                }

                _skillSelectionCache[unitId] = datas;
            }

            // 5. 缓存 ALL_PLAYER 类型的全局技能
            var globalDatas = new List<SkillSelectionDataWithUnit>();
            globalDatas.AddRange(DataService.GetSkillSelectionDataByParent(SkillSelectionData.AllParent).Select(x => new SkillSelectionDataWithUnit()
            {
                SSData = x,
                unitId = SkillSelectionData.AllPlayer,
            }));
            _skillSelectionCache[SkillSelectionData.AllPlayer] = globalDatas;

            // // 5b. 填充 _skillSelectionCacheByUnitId（使用 SkillSelectionData 而非 SkillSelectionDataWithUnit）
            // foreach (var kvp in _skillSelectionCache)
            // {
            //     var unitId = kvp.Key;
            //     var skillsWithUnit = kvp.Value;
            //     var skills = skillsWithUnit.Select(x => x.SSData).ToList();
            //     _skillSelectionCacheByUnitId[unitId] = skills;
            // }
            // UnityEngine.Debug.Log($"[PrecomputeSkillSelection] Built _skillSelectionCacheByUnitId with {_skillSelectionCacheByUnitId.Count} entries");

        }

        /// <summary>
        /// 获取预计算的技能选择数据缓存
        /// </summary>
        /// <returns>key=unitId, value=该英雄所有可用的SkillSelectionDataWithUnit列表</returns>
        public Dictionary<string, List<SkillSelectionDataWithUnit>> GetSkillSelectionCache()
        {
            return _skillSelectionCache ?? new Dictionary<string, List<SkillSelectionDataWithUnit>>();
        }

        /// <summary>
        /// 获取预计算的技能选择数据缓存（按unitId索引）
        /// </summary>
        /// <returns>key=unitId, value=该英雄所有可用的SkillSelectionData列表</returns>
        public Dictionary<string, List<SkillSelectionData>> GetSkillSelectionCacheByUnitId()
        {
            return _skillSelectionCacheByUnitId ?? new Dictionary<string, List<SkillSelectionData>>();
        }

        /// <summary>
        /// 获取指定稀有度的 Default 技能列表（用于降级）
        /// </summary>
        /// <param name="rarity">稀有度</param>
        /// <returns>Default 技能列表</returns>
        public List<SkillSelectionData> GetDefaultSkillsByRarity(BattleRarity rarity)
        {
            if (_defaultSkillsByRarity != null && _defaultSkillsByRarity.ContainsKey(rarity))
                return _defaultSkillsByRarity[rarity];
            return new List<SkillSelectionData>();
        }

        /// <summary>
        /// 获取指定稀有度的 Default 属性提升 Buff 列表（用于降级）
        /// </summary>
        /// <param name="rarity">稀有度</param>
        /// <returns>Default Buff 列表</returns>
        public List<SkillSelectionData> GetDefaultBuffByRarity(BattleRarity rarity)
        {
            if (_defaultBuffByRarity != null && _defaultBuffByRarity.ContainsKey(rarity))
                return _defaultBuffByRarity[rarity];
            return new List<SkillSelectionData>();
        }

        

        /// <summary>
        /// 记录已选择的技能（用于 CalculateCharacterWeights 权重计算）
        /// </summary>
        /// <param name="skillKey">技能 Key</param>
        public void AddSelectedSkill(string skillKey)
        {
            if (_selectedSkillKeys == null)
                _selectedSkillKeys = new HashSet<string>();
            _selectedSkillKeys.Add(skillKey);
        }

        /// <summary>
        /// 获取已选择技能的 Key 集合
        /// </summary>
        /// <returns>已选择技能的 Key 集合</returns>
        public HashSet<string> GetSelectedSkillKeys()
        {
            return _selectedSkillKeys ?? new HashSet<string>();
        }

        public bool HasSelectedSkill( string skillSelectionKey )
        {
            return _selectedSkillKeys?.Contains(skillSelectionKey) ?? true;
        }


        public void StartBattle()
        {
            PlayState = FsBattlePlayState.Play;

            RegisterEvent();

            // 流程耗时：战斗总时长从这里开始计（纯旁路，不影响战斗逻辑）
            FsBattleFlowTimer.OnBattleStart(this);
        }

        public void RegisterEvent()
        {
            LogicEventHandler.GRegist<GE_BattlePhaseUnitRequestFinalSkill>(OnRequestFinalSkill);
            LogicEventHandler.GRegist<GE_AnyUnitCastSkill>(OnCastSkill);
            LogicEventHandler.GRegist<GE_AnyUnitFinishSkill>(OnFinishSkill);
            LogicEventHandler.GRegist<GE_AnyUnitEndCastSkill>(OnEndCastSkill);
            LogicEventHandler.GRegist<GE_BattlePhaseUnitDead>(OnUnitDead);
            LogicEventHandler.GRegist<GE_AnyUnit_PreCastSkill>(OnUnitPreCastSkill);

            LogicEventHandler.GRegist<GE_AnyUnitCastSkillBefore>(OnCastSkillBefore);
            LogicEventHandler.GRegist<GE_AnyUnitCastSkillAfter>(OnCastSkillAfter);

            LogicEventHandler.GRegist<GE_AnyUnitCauseDamageBeforeStepI>(OnCauseDamageBeforeStepI);
            LogicEventHandler.GRegist<GE_AnyUnitCauseDamageBeforeStepII>(OnCauseDamageBeforeStepII);
            LogicEventHandler.GRegist<GE_AnyUnitDealDamageBefore>(OnReceiveDamageBefore);
            LogicEventHandler.GRegist<GE_AnyUnitCauseDamageAfter>(OnCauseDamageAfter);
            LogicEventHandler.GRegist<GE_AnyUnitCauseDamageFinsh>(OnCauseDamageFinish);
            LogicEventHandler.GRegist<GE_AnyUnitDealSingelDamageBefore>(OnDealSingleDamageBefore);
            LogicEventHandler.GRegist<GE_AnyUnitCauseSingleDamageFinish>(OnCauseSingleDamageFinish);
            LogicEventHandler.GRegist<GE_AnyUnitBeKilled>(OnBeKilled);
            LogicEventHandler.GRegist<GE_AnyUnitArmorBroken>(OnArmorBroken);     // 护甲被击破（入口 7 D7，伤害族特例）

            LogicEventHandler.GRegist<GE_AnyUnitHealBefore>(OnHealBefore);
            LogicEventHandler.GRegist<GE_AnyUnitReceiveHealBefore>(OnReceiveHealBefore);
            LogicEventHandler.GRegist<GE_AnyUnitHealAfter>(OnHealAfter);

            LogicEventHandler.GRegist<GE_AnyUnitArmorBefore>(OnArmorBefore);     // 护甲结算前（GE_AnyUnitArmorBefore）
            LogicEventHandler.GRegist<GE_AnyUnitArmorAfter>(OnArmorAfter);       // 护甲结算后（GE_AnyUnitArmorAfter）

            LogicEventHandler.GRegist<GE_AnyUnitCastBuffBeforeStepB1>(OnCastBuffBeforeStepB1);
            LogicEventHandler.GRegist<GE_AnyUnitCastBuffBeforeB2>(OnCastBuffBeforeB2);
            LogicEventHandler.GRegist<GE_AnyUnitCastBuffAfterB3>(OnCastBuffAfterB3);
            LogicEventHandler.GRegist<GE_AnyUnitCastSingleBuffBeforeCheck>(OnSingleBuffBeforeCheck);
            LogicEventHandler.GRegist<GE_AnyUnitCastSingleAfterCheck>(OnSingleBuffAfterCheck);
            LogicEventHandler.GRegist<GE_AnyUnitCastSingleBuffBeforeAdd>(OnSingleBuffBeforeAdd);
            LogicEventHandler.GRegist<GE_AnyUnitCastSingleBuffAfterAdd>(OnSingleBuffAfterAdd);

            LogicEventHandler.GRegist<GE_AnyUnitMpUseBefore>(OnUseMpBefore);
            LogicEventHandler.GRegist<GE_AnyUnitMpUseAfter>(OnUseMpAfter);


            LogicEventHandler.GRegist<GE_BattlePhase_FinishWave>(OnFinishWave);
            LogicEventHandler.GRegist<GE_BattlePhase_FinishFight>(OnFinishFight);
            
            LogicEventHandler.GRegist<GE_BattlePhase_SoftFinishFight>(OnSoftFinishFight);
            LogicEventHandler.GRegist<GE_BattlePhase_BattleEndInGame>(OnEndBattleInGame);

            // Register AnyUnitGameEvent for Record
            for (int i = 0; i < GameEventSet.AnyUnitGameEventList.Count; i++)
            {
                var type = GameEventSet.AnyUnitGameEventList[i];
                LogicEventHandler.GRegist(type, OnRecordAnyUnitEvent);
            }
            
            // Register BattlePhaseGameEvent for Record
            for (int i = 0; i < GameEventSet.BattlePhaseGameEventList.Count; i++)
            {
                var type = GameEventSet.BattlePhaseGameEventList[i];
                LogicEventHandler.GRegist(type, OnRecordBattlePhaseEvent);
            }

        }

        public void UnRegisterEvent()
        {
            LogicEventHandler.GUnRegist<GE_BattlePhaseUnitRequestFinalSkill>(OnRequestFinalSkill);
            LogicEventHandler.GUnRegist<GE_AnyUnitCastSkill>(OnCastSkill);
            LogicEventHandler.GUnRegist<GE_AnyUnitFinishSkill>(OnFinishSkill);
            LogicEventHandler.GUnRegist<GE_AnyUnitEndCastSkill>(OnEndCastSkill);
            LogicEventHandler.GUnRegist<GE_BattlePhaseUnitDead>(OnUnitDead);
            LogicEventHandler.GUnRegist<GE_AnyUnit_PreCastSkill>(OnUnitPreCastSkill);


            LogicEventHandler.GUnRegist<GE_AnyUnitCastSkillBefore>(OnCastSkillBefore);
            LogicEventHandler.GUnRegist<GE_AnyUnitCastSkillAfter>(OnCastSkillAfter);
            
            LogicEventHandler.GUnRegist<GE_AnyUnitCauseDamageBeforeStepI>(OnCauseDamageBeforeStepI);
            LogicEventHandler.GUnRegist<GE_AnyUnitCauseDamageBeforeStepII>(OnCauseDamageBeforeStepII);
            LogicEventHandler.GUnRegist<GE_AnyUnitDealDamageBefore>(OnReceiveDamageBefore);
            LogicEventHandler.GUnRegist<GE_AnyUnitCauseDamageAfter>(OnCauseDamageAfter);
            LogicEventHandler.GUnRegist<GE_AnyUnitCauseDamageFinsh>(OnCauseDamageFinish);
            LogicEventHandler.GUnRegist<GE_AnyUnitDealSingelDamageBefore>(OnDealSingleDamageBefore);
            LogicEventHandler.GUnRegist<GE_AnyUnitCauseSingleDamageFinish>(OnCauseSingleDamageFinish);
            LogicEventHandler.GUnRegist<GE_AnyUnitBeKilled>(OnBeKilled);
            LogicEventHandler.GUnRegist<GE_AnyUnitArmorBroken>(OnArmorBroken);

            LogicEventHandler.GUnRegist<GE_AnyUnitHealBefore>(OnHealBefore);
            LogicEventHandler.GUnRegist<GE_AnyUnitReceiveHealBefore>(OnReceiveHealBefore);
            LogicEventHandler.GUnRegist<GE_AnyUnitHealAfter>(OnHealAfter);

            LogicEventHandler.GUnRegist<GE_AnyUnitArmorBefore>(OnArmorBefore);
            LogicEventHandler.GUnRegist<GE_AnyUnitArmorAfter>(OnArmorAfter);
            
            LogicEventHandler.GUnRegist<GE_AnyUnitCastBuffBeforeStepB1>(OnCastBuffBeforeStepB1);
            LogicEventHandler.GUnRegist<GE_AnyUnitCastBuffBeforeB2>(OnCastBuffBeforeB2);
            LogicEventHandler.GUnRegist<GE_AnyUnitCastBuffAfterB3>(OnCastBuffAfterB3);
            LogicEventHandler.GUnRegist<GE_AnyUnitCastSingleBuffBeforeCheck>(OnSingleBuffBeforeCheck);
            LogicEventHandler.GUnRegist<GE_AnyUnitCastSingleAfterCheck>(OnSingleBuffAfterCheck);
            LogicEventHandler.GUnRegist<GE_AnyUnitCastSingleBuffBeforeAdd>(OnSingleBuffBeforeAdd);
            LogicEventHandler.GUnRegist<GE_AnyUnitCastSingleBuffAfterAdd>(OnSingleBuffAfterAdd);

            LogicEventHandler.GUnRegist<GE_AnyUnitMpUseBefore>(OnUseMpBefore);
            LogicEventHandler.GUnRegist<GE_AnyUnitMpUseAfter>(OnUseMpAfter);


            LogicEventHandler.GUnRegist<GE_BattlePhase_FinishWave>(OnFinishWave);
            LogicEventHandler.GUnRegist<GE_BattlePhase_FinishFight>(OnFinishFight);
            LogicEventHandler.GUnRegist<GE_BattlePhase_SoftFinishFight>(OnSoftFinishFight);
            LogicEventHandler.GUnRegist<GE_BattlePhase_BattleEndInGame>(OnEndBattleInGame);
            
            // UnRegister AnyUnitGameEvent for Record
            for (int i = 0; i < GameEventSet.AnyUnitGameEventList.Count; i++)
            {
                var type = GameEventSet.AnyUnitGameEventList[i];
                LogicEventHandler.GUnRegist(type, OnRecordAnyUnitEvent);
            }

            // UnRegister BattlePhaseGameEvent for Record
            for (int i = 0; i < GameEventSet.BattlePhaseGameEventList.Count; i++)
            {
                var type = GameEventSet.BattlePhaseGameEventList[i];
                LogicEventHandler.GUnRegist(type, OnRecordBattlePhaseEvent);
            }
        }

        private void OnEndBattleInGame(GE_BattlePhase_BattleEndInGame e)
        {
            if (e.Abandoned)
                FinalBattleEndInGame(EnemyTeam);
            else
                FinalBattleEndInGame();
        }

        #region TriggerRelated

        private void TriggersDealDamage( TriggerEntry entry , FsDamageInfo dmgInfo )
        {
            if ( dmgInfo== null ) return;
            if ( dmgInfo.GetTarget() == null ) return;

            if ( dmgInfo.GetSource() != null && !dmgInfo.GetSource().IsDead )
            {
                var sourceTriggers = dmgInfo.GetSource().GetTriggerAsSource(entry);

                if ( sourceTriggers != null )
                foreach ( var trigger in sourceTriggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), dmgInfo);
                }
            }

            if ( dmgInfo.GetTarget() != null && !dmgInfo.GetTarget().IsDead )
            {
                var targetTriggers = dmgInfo.GetTarget().GetTriggerAsTarget(entry);

                if ( targetTriggers != null )
                foreach ( var trigger in targetTriggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), dmgInfo);
                   
                }
            }

            {
                var triggers = GetGlobalTriggers(entry);

                if ( triggers != null )
                foreach ( var trigger in triggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), dmgInfo);
                }
            }
        }

        private void TriggersDealSingleDamage( TriggerEntry entry , FsDamageSingleInfo singleInfo )
        {
            if ( singleInfo== null ) return;
            if ( singleInfo.GetTarget() == null ) return;

            if ( singleInfo.GetSource() != null && !singleInfo.GetSource().IsDead )
            {
                var sourceTriggers = singleInfo.GetSource().GetTriggerAsSource(entry);

                if ( sourceTriggers != null )
                foreach ( var trigger in sourceTriggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), singleInfo);
                }
            }

            if ( singleInfo.GetTarget() != null && !singleInfo.GetTarget().IsDead )
            {
                var targetTriggers = singleInfo.GetTarget().GetTriggerAsTarget(entry);

                if ( targetTriggers != null )
                foreach ( var trigger in targetTriggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), singleInfo);
                }
            }

            {
                var triggers = GetGlobalTriggers(entry);

                if ( triggers != null )
                foreach ( var trigger in triggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), singleInfo);
                }
            }
        }


        private void TriggersDealBuff( TriggerEntry entry , FsDamageInfo dmgInfo , FsBuffCastInfo buffInfo )
        {
            if ( buffInfo== null ) return;
            if ( buffInfo.Target == null ) return;

            if ( buffInfo.GetSource() != null && !buffInfo.GetSource().IsDead )
            {
                var sourceTriggers = buffInfo.GetSource().GetTriggerAsSource(entry);
                if ( sourceTriggers != null )
                foreach ( var trigger in sourceTriggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), buffInfo);
                }
            }

            if ( buffInfo.GetTarget() != null && !buffInfo.GetTarget().IsDead )
            {
                var targetTriggers = buffInfo.GetTarget().GetTriggerAsTarget(entry);
                
                if ( targetTriggers != null )
                foreach ( var trigger in targetTriggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), buffInfo);
                }
            }

            {
                var triggers = GetGlobalTriggers(entry);

                if ( triggers != null )
                foreach ( var trigger in triggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), buffInfo);
                }
            }
        }


        private void TriggersDealUseMp( TriggerEntry entry , FsMpUseInfo mpUseInfo )
        {
            if ( mpUseInfo== null ) return;
            if ( mpUseInfo.GetTarget() == null ) return;

            if ( mpUseInfo.GetSource() != null && !mpUseInfo.GetSource().IsDead )
            {
                var sourceTriggers = mpUseInfo.GetSource().GetTriggerAsSource(entry);
                if ( sourceTriggers != null )
                foreach ( var trigger in sourceTriggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), mpUseInfo);
                }
            }

            if ( mpUseInfo.GetTarget() != null && !mpUseInfo.GetTarget().IsDead )
            {
                var targetTriggers = mpUseInfo.GetTarget().GetTriggerAsTarget(entry);

                if ( targetTriggers != null )
                foreach ( var trigger in targetTriggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), mpUseInfo);
                }
            }

            {
                var triggers = GetGlobalTriggers(entry);

                if ( triggers != null )
                foreach ( var trigger in triggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), mpUseInfo);
                }
            }
        }

        
        private void TriggersSkillUse( TriggerEntry entry , FsSkillUseInfo skillUseInfo )
        {
            if ( skillUseInfo== null ) return;

            if ( skillUseInfo.GetSource() != null && !skillUseInfo.GetSource().IsDead )
            {
                var sourceTriggers = skillUseInfo.GetSource().GetTriggerAsSource(entry);
                if ( sourceTriggers != null )
                foreach ( var trigger in sourceTriggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), skillUseInfo);
                }
            }

            var target = skillUseInfo.GetTarget();
            if ( target != null && !target.IsDead )
            {
                var targetTriggers = target.GetTriggerAsTarget(entry);

                if ( targetTriggers != null )
                foreach ( var trigger in targetTriggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), skillUseInfo);
                }
            }

            {
                var triggers = GetGlobalTriggers(entry);

                if ( triggers != null )
                foreach ( var trigger in triggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), skillUseInfo);
                }
            }
        }

        private void OnCastSkillBefore(GE_AnyUnitCastSkillBefore e)
        {
            TriggersSkillUse(TriggerEntry.BeforeCastSkill, e.SkillUseInfo);
        }

        private void OnCastSkillAfter(GE_AnyUnitCastSkillAfter e)
        {
            TriggersSkillUse(TriggerEntry.AfterCastSkill, e.SkillUseInfo);
        }


        private void OnCauseDamageBeforeStepI(GE_AnyUnitCauseDamageBeforeStepI e)
        {
            TriggersDealDamage(TriggerEntry.BeforeDamageI, e.DamageInfo);

        }

        private void OnCauseDamageBeforeStepII(GE_AnyUnitCauseDamageBeforeStepII e)
        {
            TriggersDealDamage(TriggerEntry.BeforeDamageII, e.DamageInfo);
        }

        private void OnReceiveDamageBefore(GE_AnyUnitDealDamageBefore e )
        {
            TriggersDealDamage(TriggerEntry.BeforeReceiveDamage, e.DamageInfo);
        }

        private void OnCauseDamageAfter(GE_AnyUnitCauseDamageAfter e)
        {
            TriggersDealDamage(TriggerEntry.AfterDamageI, e.DamageInfo);
        }

        private void OnCauseDamageFinish(GE_AnyUnitCauseDamageFinsh e)
        {
            TriggersDealDamage(TriggerEntry.AfterDamageII, e.DamageInfo);
        }

        private void OnDealSingleDamageBefore(GE_AnyUnitDealSingelDamageBefore e)
        {
            if (e.SingleDamageInfo != null)
            {
                TriggersDealSingleDamage(TriggerEntry.BeforeSingleDamage, e.SingleDamageInfo);
            }
        }

        private void OnCauseSingleDamageFinish(GE_AnyUnitCauseSingleDamageFinish e)
        {
            if (e.SingleDamageInfo != null)
            {
                TriggersDealSingleDamage(TriggerEntry.AfterSingleDamage, e.SingleDamageInfo);
                BossMadService.OnPlayerDamageSingle(this, e.SingleDamageInfo);
            }
        }

        private void OnBeKilled(GE_AnyUnitBeKilled e)
        {
            TriggersDealDamage(TriggerEntry.UnitBeKilled, e.DamageInfo);
        }

        /// <summary>
        /// 护甲被击破（入口 7 D7）：payload 复用伤害事件上下文（FsDamageInfo）
        /// Source = 击破者，Target = 被破甲单位；条件检查走 CheckDamage，与击杀事件同构
        /// </summary>
        private void OnArmorBroken(GE_AnyUnitArmorBroken e)
        {
            TriggersDealDamage(TriggerEntry.ArmorBroken, e.DamageInfo);
        }

        private void OnHealBefore(GE_AnyUnitHealBefore e)
        {
            TriggersDealDamage(TriggerEntry.BeforeHeal, e.DamageInfo);
        }

        private void OnReceiveHealBefore(GE_AnyUnitReceiveHealBefore e)
        {
            TriggersDealDamage(TriggerEntry.BeforeReceiveHeal, e.DamageInfo);
        }

        private void OnHealAfter(GE_AnyUnitHealAfter e)
        {
            TriggersDealDamage(TriggerEntry.AfterHeal, e.DamageInfo);
        }

        private void OnArmorBefore(GE_AnyUnitArmorBefore e)
        {
            TriggersDealArmor(TriggerEntry.BeforeArmor, e.ArmorInfo);
        }

        private void OnArmorAfter(GE_AnyUnitArmorAfter e)
        {
            TriggersDealArmor(TriggerEntry.AfterArmor, e.ArmorInfo);
        }

        private void TriggersDealArmor( TriggerEntry entry , FsArmorInfo armorInfo )
        {
            if ( armorInfo == null ) return;
            if ( armorInfo.Target == null ) return;

            if ( armorInfo.Source != null && !armorInfo.Source.IsDead )
            {
                var sourceTriggers = armorInfo.Source.GetTriggerAsSource(entry);

                if ( sourceTriggers != null )
                foreach ( var trigger in sourceTriggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), armorInfo);
                }
            }

            if ( armorInfo.Target != null && !armorInfo.Target.IsDead )
            {
                var targetTriggers = armorInfo.Target.GetTriggerAsTarget(entry);

                if ( targetTriggers != null )
                foreach ( var trigger in targetTriggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), armorInfo);
                }
            }

            {
                var triggers = GetGlobalTriggers(entry);

                if ( triggers != null )
                foreach ( var trigger in triggers )
                {
                    var result = trigger.DealTrigger(this, GetCurrentCmd(), armorInfo);
                }
            }
        }

        private void OnCastBuffBeforeStepB1(GE_AnyUnitCastBuffBeforeStepB1 e )
        {
            TriggersDealBuff(TriggerEntry.BeforeCastBuffB1, e.DamageInfo, e.BuffInfo);
        }

        private void OnCastBuffBeforeB2(GE_AnyUnitCastBuffBeforeB2 e )
        {
            TriggersDealBuff(TriggerEntry.BeforeCastBuffB2, e.DamageInfo, e.BuffInfo);
        }

        private void OnCastBuffAfterB3(GE_AnyUnitCastBuffAfterB3 e)
        {
            TriggersDealBuff(TriggerEntry.AfterCastBuffB3, e.DamageInfo, e.BuffInfo);
        }

        private void TriggersDealSingleBuff(TriggerEntry entry, FsBuffCastInfo buffInfo, FsBuffSingleCasterInfo singleBuffInfo)
        {
            if (singleBuffInfo == null) return;
            if ( singleBuffInfo.GetTarget() == null ) return;

            if (singleBuffInfo.GetSource() != null && !singleBuffInfo.GetSource().IsDead )
            {
                var sourceTriggers = singleBuffInfo.GetSource().GetTriggerAsSource(entry);

                if ( sourceTriggers != null )
                foreach (var trigger in sourceTriggers)
                {
                    trigger.DealTrigger(this, GetCurrentCmd(), singleBuffInfo);
                }
            }

            if (singleBuffInfo.GetTarget() != null && !singleBuffInfo.GetTarget().IsDead )
            {
                var targetTriggers = singleBuffInfo.GetTarget().GetTriggerAsTarget(entry);

                if ( targetTriggers != null )
                foreach (var trigger in targetTriggers)
                {
                    trigger.DealTrigger(this, GetCurrentCmd(), singleBuffInfo);
                }
            }

            {
                var triggers = GetGlobalTriggers(entry);

                if ( triggers != null )
                foreach (var trigger in triggers)
                {
                    trigger.DealTrigger(this, GetCurrentCmd(), singleBuffInfo);
                }
            }
        }

        private void OnSingleBuffBeforeCheck(GE_AnyUnitCastSingleBuffBeforeCheck e)
        {
            TriggersDealSingleBuff(TriggerEntry.BeforeSingleBuffCheck, null, e.SingleBuffInfo);
        }

        private void OnSingleBuffAfterCheck(GE_AnyUnitCastSingleAfterCheck e)
        {
            TriggersDealSingleBuff(TriggerEntry.AfterSingleBuffCheck, null, e.SingleBuffInfo);
        }

        private void OnSingleBuffBeforeAdd(GE_AnyUnitCastSingleBuffBeforeAdd e)
        {
            TriggersDealSingleBuff(TriggerEntry.BeforeSingleBuffAdd, null, e.SingleBuffInfo);
        }

        private void OnSingleBuffAfterAdd(GE_AnyUnitCastSingleBuffAfterAdd e)
        {
            TriggersDealSingleBuff(TriggerEntry.AfterSingleBuffAdd, null, e.SingleBuffInfo);
        }

        private void OnUseMpBefore(GE_AnyUnitMpUseBefore e)
        {
            TriggersDealUseMp(TriggerEntry.BeforeUseMp, e.MpUseInfo);
        }

        private void OnUseMpAfter(GE_AnyUnitMpUseAfter e)
        {
            TriggersDealUseMp(TriggerEntry.AfterUseMp, e.MpUseInfo);
        }

#endregion

        #region  LuckyAndExp


        public int GetLucky()
        {
            return GlobalDynamicService.GetLucky();
        }

        public int GainExp(int exp)
        {
            int oldLevel = GlobalDynamicService.GetLevel();
            int oldExp = GlobalDynamicService.GetExp();

            int levelUpCount = GlobalDynamicService.GainExp(exp);

            if (levelUpCount > 0)
            {
                BattleEventUtility.UpdateExpLevelUpCache(
                    fromLevel: oldLevel,
                    toLevel: GlobalDynamicService.GetLevel(),
                    fromExp: oldExp,
                    toExp: GlobalDynamicService.GetExp()
                );
            }

            return levelUpCount;
        }

        public int GetLevel()
        {
            return GlobalDynamicService.GetLevel();
        }

        
        public void GetTeamUpgrade(BattleSkillSelectionItem skillSelection , IWaveData waveData )
        {
            // 1. 获取 SkillSelectionData
            var ssData = DataService.GetSkillSelectionData(skillSelection.SkillSelectionKey);
            if (ssData == null)
            {
                UnityEngine.Debug.LogWarning($"[GetTeamUpgrade] SkillSelectionData not found: {skillSelection.SkillSelectionKey}");
                return;
            }

            // 2. 解析 effectConfig 获取修改值
            var modifyConfig = FsUnitPropertyModifyConfig.Parse(ssData.skillData.effectConfig);
            if (modifyConfig.modifiers == null || modifyConfig.modifiers.Length == 0)
            {
                UnityEngine.Debug.LogWarning($"[GetTeamUpgrade] No modifiers found for: {skillSelection.SkillSelectionKey}");
                return;
            }

            int value = modifyConfig.modifiers[0].Value;

            // 3. 根据 PropertyRef 处理不同类型
            switch (ssData.PropertyRef)
            {
                case FsUnitPropertyType.TeamLucky:
                    GlobalDynamicService.AddLucky(value);
                    break;

                case FsUnitPropertyType.TeamExperience:
                    int levelUpCount = GainExp(value);
                    if (QueueExpUpgradeWaves(waveData, levelUpCount) > 0)
                        ProcessorHelper.ApplyAddWave();
                    break;

                case FsUnitPropertyType.TeamLevel:
                    for (int i = 0; i < value; i++)
                    {
                        GlobalDynamicService.AddLevel(1);
                    }

                    break;

                default:
                    UnityEngine.Debug.LogWarning($"[GetTeamUpgrade] Unknown PropertyRef: {ssData.PropertyRef}");
                    break;
            }
        }

        /// <summary>
        /// 应用单个团队属性修改（TeamLucky / TeamExperience / TeamLevel）
        /// 参考 GetTeamUpgrade 的 switch 逻辑，输入为 FsUnitPropertyModify
        /// </summary>
        public void ApplyTeamPropertyModify(FsUnitPropertyModify modify)
        {
            switch (modify.Property)
            {
                case FsUnitPropertyType.TeamLucky:
                    GlobalDynamicService.AddLucky(modify.Value);
                    break;

                case FsUnitPropertyType.TeamExperience:
                    // 只累计经验；在奖励事件结束、战斗胜利或经验卡结算时检查升级。
                    GlobalDynamicService.GainExp(modify.Value, checkLevelUp: false);
                    break;

                case FsUnitPropertyType.TeamLevel:
                    for (int i = 0; i < modify.Value; i++)
                    {
                        GlobalDynamicService.AddLevel(1);
                    }
                    break;

                case FsUnitPropertyType.ExpGainPct:
                    GlobalDynamicService.AddExpGainPct(modify.Value);
                    break;

                case FsUnitPropertyType.TeamRefreshCount:
                    GlobalDynamicService.AddRefreshCount(modify.Value);
                    break;

                case FsUnitPropertyType.LuckyUpOptionCount:
                    GlobalDynamicService.AddLuckyUpOptionCount(modify.Value);
                    break;

                case FsUnitPropertyType.LuckyUpMaxLevel:
                    GlobalDynamicService.AddLuckyUpMaxLevel(modify.Value);
                    break;

                default:
                    UnityEngine.Debug.LogWarning($"[ApplyTeamPropertyModify] Unknown team property: {modify.Property}");
                    break;
            }
        }

        /// <summary>
        /// 按已结算的升级次数排队，不再次扣经验，也不提交队列。
        /// 调用方必须传入 GainExp 返回的次数，并在合适的结算时机 ApplyAddWave。
        /// </summary>
        public int QueueExpUpgradeWaves(IWaveData parentWave, int levelUpCount, int seedIndexBase = 0)
        {
            if (levelUpCount <= 0 || parentWave == null || ProcessorHelper == null)
                return 0;

            if (!P10DataService.GetBattleSetting().IsExpUpgradeEnabledFor(P10Ext.GetBattleType(this)))
                return 0;

            for (int i = 0; i < levelUpCount; i++)
            {
                var expUpgradeWave = WaveData_UpgradeExp.CreateByParent(parentWave, seedIndexBase + i);
                ProcessorHelper.AddWave(expUpgradeWave);
            }

            return levelUpCount;
        }

        /// <summary>
        /// 检查此前通过 PMO 累积、但尚未结算的团队经验，并在达到阈值时立即插入经验升级波次。
        /// 奖励事件结果展示完成后使用该入口；返回升级次数，不是排队数。
        /// </summary>
        public int ResolvePendingExpLevelUps(IWaveData waveData)
        {
            int levelUpCount = GainExp(0);
            if (QueueExpUpgradeWaves(waveData, levelUpCount) > 0)
                ProcessorHelper.ApplyAddWave();
            return levelUpCount;
        }

        #endregion

        #region Ticket

        /// <summary>
        /// 获取当前奖券数量
        /// </summary>
        public int GetTicketCount()
        {
            return TicketService.GetTicketCount();
        }

        /// <summary>
        /// 添加奖券（委托给 TicketService）
        /// </summary>
        /// <param name="count">添加的奖券数量</param>
        /// <param name="currentWaveData">当前波次数据，用于获取 MapLevelId 和 WaveIndex</param>
        public void AddTicket(int count, IWaveData currentWaveData)
        {
            TicketService.AddTicket(count, currentWaveData);
        }

        /// <summary>
        /// 测试奖券是否已满（超过 ticketCntMax）
        /// </summary>
        /// <returns>true 表示奖券已满，可以进入 TicketBoxUpgrade</returns>
        public bool IsTicketFull()
        {
            return TicketService.IsTicketFull();
        }

        /// <summary>
        /// 消耗奖券（进入 TicketBoxUpgrade 时调用）
        /// </summary>
        /// <param name="count">消耗的奖券数量</param>
        public void ConsumeTicket(int count)
        {
            TicketService.ConsumeTicket(count);
        }

        #endregion

        private void OnRecordAnyUnitEvent(FsBattleEvent e)
        {
            if ( IsReplayMode )
            {
                var check = Replay.CheckEvent(e.Cmd.LogicFrameIndex, e);
                if ( !check )
                {
                    FsDebug.LogError($"[Replay] Event Check Error!: FrameIndex:{e.Cmd.LogicFrameIndex}, EventType:{e.GetType()}, type cannot found in this frame");
                } else
                {
                    FsDebug.LogWarning($"[Replay] Event Check: FrameIndex:{e.Cmd.LogicFrameIndex}, EventType:{e.GetType()}. Check pass...");
                }
            }else
            {
                ReplaySave?.SaveEvent(e);
            }
        }

        private void OnRecordBattlePhaseEvent(FsBattleEvent e)
        {
            if ( IsReplayMode )
            {
                var check = Replay.CheckEvent(e.Cmd.LogicFrameIndex, e , true);
                if ( !check )
                {
                    FsDebug.LogError($"[Replay] Event Check Error!: FrameIndex:{e.Cmd.LogicFrameIndex}, EventType:{e.GetType()}, type cannot found in this frame");
                } else
                {
                    FsDebug.LogWarning($"[Replay] Event Check: FrameIndex:{e.Cmd.LogicFrameIndex}, EventType:{e.GetType()}. Check pass...");
                }
            }else
            {
                ReplaySave?.SaveEvent(e,true);
            }
        }

        private void OnFinishSkill(GE_AnyUnitFinishSkill e)
        {
            if ( !IsInFight ) return;
            if ( e.Source == null ) return;
            if ( e.Skill == null ) return;

        }

        
        private void OnUnitDead(GE_BattlePhaseUnitDead evt)
        {
            // UnityEngine.Debug.Log($"On Unit Dead | {evt.Unit} | {currentFinalSkill.unit }");

            if ( evt.Unit == null ) return;

            if ( !currentFinalSkill.IsEmpty() )
            {
                if ( currentFinalSkill.unit.Id == evt.Unit.Id )
                {
                    currentFinalSkill.CheckAndMarkDeath(true);
                }
            }

            // 更新 SkillSelection 权重池
            SkillSelectionService.OnUnitDead(evt.Unit);

            // 解除近战锁定
            PositionManager?.OnUnitDead(evt.Unit);
        }

        private void OnUnitPreCastSkill(GE_AnyUnit_PreCastSkill evt)
        {
            if ( DisplayCutService != null )
                DisplayCutService.OnUnitCastSkill(evt.Source, evt.Skill);

        }

        private void OnFinishFight(GE_BattlePhase_FinishFight e)
        {
            OnFinishFight();
        }

        virtual public void OnFinishFight()
        {
            // 修复：对决(波次战斗)结束时不再解散常驻对决组壳。
            // DisbandAllGroups 会清空 12 个壳与锚点映射，而整个战斗生命周期不会再调用 InitializeGroups，
            // 导致 P10 多波次对局中"第一场对决之后"刷出的单位全部无组可归 → 近战不追击、原地攻击动画。
            // 改为与波次结束一致：清空组内成员并把存活单位按位置重新归组（组壳保持常驻）。
            PositionManager?.OnWaveEnd();
        }

        private void OnSoftFinishFight( GE_BattlePhase_SoftFinishFight e )
        {
            DisplayCutService.OnFightSoftEnd( e.winTeam , e.Cmd);
            StopAndCleanFinalSkill();
        }

        private void OnFinishWave(GE_BattlePhase_FinishWave e)
        {
            foreach (var host in teamHosts.Values)
                host.SkillHandler.CleanOnWaveEnd(this, GetCurrentCmd());
            BattleEventUtility.OnWaveClear();
            PositionManager?.OnWaveEnd();

            // BBUF 缓存结算：只在真实战斗（WaveData_Enemies）波结束时结算。
            // P10BattleEvent(Battle) 会插入一个继承同一 WaveIndex 的 WaveData_Enemies，其 FinishWave
            // 在开场施放 Buff 之后触发；wrapper 波非 Enemies、不会提前结算，因此无需按 WaveIndex 去重。
            if (CurrentWaveData?.WaveType == FsBattleWaveType.Enemies)
            {
                BuffCacheService?.OnRealBattleFinish();
            }
        }

        public void Pause()
        {
            if (PlayState == FsBattlePlayState.Play)
                PlayState = FsBattlePlayState.Pause;
        }

        public void Resume()
        {
            if (PlayState == FsBattlePlayState.Pause)
                PlayState = FsBattlePlayState.Play;
        }
        
        virtual public void EndBattleForce( int winTeam = 0 )
        {
            // 守卫前置：战斗已结束时直接返回，不允许任何重入调用
            // （如结算弹窗等待期间误触撤退）覆盖已确定的 WinTeam。
            if (PlayState == FsBattlePlayState.End) return;
            WinTeam = winTeam;
            PlayState = FsBattlePlayState.End;

            DamageStatistics.Freeze();

            
            var evt = GameEvent.Create<GE_BattlePhase_FinalBattle>(GetCurrentCmd());
            evt.winTeam = (winTeam == FsBattleLogic.PlayerTeam) ? FsBattleWave_Team.PlayerTeam : 
            ((winTeam == FsBattleLogic.EnemyTeam) ? FsBattleWave_Team.EnermyTeam :  FsBattleWave_Team.None);
            evt.RaiseToBattle(this);
            evt.Recycle();

            UnRegisterEvent();

            // 流程耗时：强制/中断结束也要收尾（未闭合的 Wave 与交互等待一并输出）
            ClearEquipmentSetEffects();
            FsBattleFlowTimer.OnBattleEnd(this, WinTeam, true);

            // TODO : 弹出失败界面？
            OnBattleEnd?.Invoke(this,WinTeam);
            // FsDebug.Log(this.GetGameStateMsg());

        }

        virtual public void ProcessEndBattleInGame( int winTeam)
        {
            // 守卫前置：重复调用不覆盖已确定的胜负结果
            if (PlayState == FsBattlePlayState.End) return;
            WinTeam = winTeam;

            DamageStatistics.Freeze();
            var evt = GameEvent.Create<GE_BattlePhase_FinalBattle>(GetCurrentCmd());
            evt.winTeam = (winTeam == FsBattleLogic.PlayerTeam) ? FsBattleWave_Team.PlayerTeam : 
            ((winTeam == FsBattleLogic.EnemyTeam) ? FsBattleWave_Team.EnermyTeam :  FsBattleWave_Team.None);
            evt.RaiseToBattle(this);
            evt.Recycle();

            PlayState = FsBattlePlayState.End;
        }

        private void ClearEquipmentSetEffects()
        {
            foreach (var unit in EntityService.CollectUnits(new List<FsUnitLogic>()))
                unit.EquipmentSets?.Clear();
        }

        virtual public void FinalBattleEndInGame()
        {
            FinalBattleEndInGame(WinTeam);
        }

        private void FinalBattleEndInGame(int resultTeam)
        {
            BossMadService?.Stop(this);
            UnRegisterEvent();
            ClearEquipmentSetEffects();

            // 流程耗时：正常结算收尾（与 EndBattleForce 二选一，内部保证只收尾一次）
            FsBattleFlowTimer.OnBattleEnd(this, resultTeam, false);

            OnBattleEnd?.Invoke(this, resultTeam);
        }

        #endregion

        #region 逻辑帧相关
        public float LogicTime { get; private set; }
        protected float Accumulator { get; private set; }
        public int FrameIndex { get; private set; }
        public int Fps { get; private set; }
        /// <summary>
        /// 每帧间隔 as deltaTime
        /// </summary>
        private float FrameLength
        {
            get
            {
                return 1f / Fps;
            }
        }

        protected FsCmd m_cmd;
        protected void SyncCmd( FsCmd cmd )
        {
            // 如果cmd 不是空并且已经更新
            if ( cmd != null && ( m_cmd == null || m_cmd.LogicFrameIndex != cmd.LogicFrameIndex ) )
            {
                // 那么把值复制到m_cmd
                m_cmd = new FsCmd(cmd);
            }
        }

        public float GetFrameDeltaTime( FsCmd cmd = null )
        {
            if ( cmd == null && m_cmd != null )
                return GetFrameDeltaTime(m_cmd);

            return FrameLength * cmd.battlePlaySpeed;

        }



        /// <summary>
        /// Cmd In Real Time ( not work in Replay Mode )
        /// </summary>
        public FsCmd Cmd => m_cmd;

        public FsCmd GetCurrentCmd()
        {
            if ( IsReplayMode )
            {
                return Cmd;
            }else{
                return Cmd;
            }
        }

        #endregion

        #region 多操作合并
        protected List<FsCmd> SubmitCmdCache = new();
        /*从缓存操作中合并操作得到一个逻辑帧操作*/
        private FsCmd MergeCmdList(List<FsCmd> cmdList)
        {
            //因为逻辑帧远低于渲染帧率
            //为了正确响应操作手感 要对逻辑帧时缓存的所有操作进行处理 返回一个满足手感调优后的操作对象
            //否则比如按下按键的响应经常会丢
            var cmd = new FsCmd();
            //逻辑帧之前任意一帧按下的按键都会保留
            foreach (var fsCmd in cmdList)
            {
                cmd.Buttons |= fsCmd.Buttons;
                if(fsCmd.ButtonContains(FsButton.Fire))
                    cmd.FireYaw = fsCmd.FireYaw;
                if(fsCmd.BlockReturn > 0 )
                    cmd.BlockReturn = fsCmd.BlockReturn;
            }
            cmd.LogicFrameIndex = FrameIndex;
            return cmd;
        }
        #endregion

        #region 录像重播
        
        
        /// <summary>
        /// 如果不为空 说明本次战斗开启了记录
        /// </summary>
        public FsBattleReplay ReplaySave { get; private set; }
        
        /// <summary>
        /// 正在使用的录像数据
        /// </summary>
        public FsBattleReplay Replay { get; private set; }

        public int ReplayCmdIndex = 0;
        public FsCmd GetFrameReplayCmd(int logicFrame)
        {
            for (int i = ReplayCmdIndex; i < Replay.Cmds.Count; i++)
            {
                var cmd = Replay.Cmds[i];
                if (cmd.LogicFrameIndex == logicFrame)
                {
                    ReplayCmdIndex = i + 1;
                    return cmd;
                }
            }
            return null;
        }
        /// <summary>
        /// 重播的方式驱动战斗逻辑更新
        /// </summary>
        /// <param name="deltaTime"></param>
        /// <returns></returns>
        public int ReplayUpdate(float deltaTime, FsCmd cmd )
        {
            //整体逻辑与Update相同 主要是操作是来自记录而不是输入提供
            int logicFrames = 0;
            var past = deltaTime;
            #region 推进游戏逻辑帧
            Accumulator += past;

            var frameLength = GetFrameDeltaTime(cmd);
            while (Accumulator >= frameLength)
            {
                FsCmd replayCmd = GetFrameReplayCmd(FrameIndex);
                SyncCmd(replayCmd);

                bool isReplayEnd = replayCmd == null;
                if (isReplayEnd)
                {
                    FsDebug.Log("REPLAY END!");
                    EndBattleForce();
                    break;
                }
                Accumulator -= frameLength;
                GameLogicFrame(replayCmd);
                FrameIndex++;
                LogicTime += frameLength;
                logicFrames++;
            }
            #endregion
            return logicFrames;
        }
        #endregion

        // 记录整个Battle运行的结果,在游戏运行中请不要设置
        public int WinTeam { get; private set; }
        
        #region 游戏Update逻辑

        
        /// <summary>
        /// 驱动战斗逻辑更新
        /// </summary>
        /// <param name="realGameDeltaTime"></param>
        /// <param name="inputCmd"></param>
        /// <returns></returns>
        public int Update(float realGameDeltaTime,FsCmd inputCmd)
        {
            //float需要保证不同平台计算精准性
            int logicFramesCount = 0;
            var past = realGameDeltaTime;
            SubmitCmdCache.Add(inputCmd);

            var frameLength = GetFrameDeltaTime(inputCmd);
            #region 推进游戏逻辑帧
            Accumulator += past;
            while (Accumulator >= frameLength)
            {
                // 战斗结束后立即停止推进逻辑帧：此时 ProcessorHelper.m_currentProcessor 已被清空，
                // 继续推进会返回 ErrorResult，走 DealProcesserResult 的 isError 分支调用
                // EndBattleForce(0)，把已确定的 WinTeam 覆盖成 0，导致通关被误判为失败。
                if (PlayState != FsBattlePlayState.Play) break;

                var cmd = MergeCmdList(SubmitCmdCache);
                SubmitCmdCache.Clear();
                Accumulator -= frameLength;
                ReplaySave?.SaveCmd(cmd);
                SyncCmd(cmd);
                GameLogicFrame(cmd);
                FrameIndex++;
                LogicTime += frameLength;
                logicFramesCount++;
            }
            #endregion
            return logicFramesCount;
        }


        public void ProcessLogicEntity( FsCmd cmd )
        {
            // TODO : 逻辑帧处理放在 wave processor 里？
            var p = (this, cmd);
            Entities.RefForEach(ref p, ((logic, param) =>
            {
                logic.LogicFrame(param.Item1, param.cmd);
            }));
        }

        public void ProcessProcessor( FsCmd cmd )
        {
            var result = ProcessorHelper.ProcessFrame(this, cmd);
            DealProcesserResult(result);
        }


        protected virtual void GameLogicFrame(FsCmd cmd)
        {
            // 触发器护栏：重置本帧触发计数（递归深度由 P10Trigger 的 try/finally 归零，这里兜底）
            ResetTriggerFrameGuards();

            // Update DisplayCutService only during Fight phase
            ProcessLogicEntity(cmd);
            ProcessFinalSkill(cmd);
            ProcessProcessor(cmd);
            ProcessDisplayCut(cmd);
        }

        public void ProcessDisplayCut(FsCmd cmd)
        {
           bool inFight = ProcessorHelper.CurrentProcessor != null &&
                ProcessorHelper.CurrentProcessor.GetCurrentPhase() == FsWavePhase.Fight;

           if (inFight)
           {
                DisplayCutService.Update(cmd);
                return;
           }

           // 2026-12-05：离开战斗相位时强制收窗，而不是"不 Update"。
           // 否则窗口计时会冻结并跨波次残留，把下一波开局几秒吃掉。
           DisplayCutService.ForceEnd(cmd);
        }

        /// <summary>
        /// 能成功返回进入下一波次，返回true，否则返回false
        /// </summary>
        /// <returns></returns>
        protected bool ProcessNextWave()
        {
            //return fsBattleWaveDataList.ProcessNextWave() != null;
            return ProcessorHelper.ProcessNextWave();
        }

        protected void ProcessKillAllWaves( )
        {
            ProcessorHelper.KillAllWaves();
        }


        protected void DealProcesserResult( FsBattleWaveProcessResult result )
        {
            if (result.hasResult)
            {
                bool isEndBattle = false;
                bool isError = false;
                int winTeam = 0;

                bool nextWaveResult = false;
                // TODO : Deal supply as a wave 

                switch (result.resultType)
                {
                    case FsBattleWave_ResultType.FinishEventInteract:
                    case FsBattleWave_ResultType.NextWave:
                        {
                            nextWaveResult = ProcessNextWave();
                        }
                        break;
                    case FsBattleWave_ResultType.BattleResult:
                        if (result.winTeam == FsBattleWave_Team.EnermyTeam)
                        {
                            winTeam = FsBattleLogic.EnemyTeam;
                            ProcessKillAllWaves();
                            nextWaveResult = true;
                            isEndBattle = true;
                        }
                        else if (result.winTeam == FsBattleWave_Team.PlayerTeam)
                        {
                            nextWaveResult = ProcessNextWave();
                        }else{
                            FsDebug.LogError("FsBattle Wave Error: WinTeam is None");
                            isEndBattle = true;
                        isError = true;
                        }
                        break;
                    case FsBattleWave_ResultType.Error:
                        FsDebug.LogError("FsBattle Wave Error: " + result.resultType);
                        isEndBattle = true;
                        isError = true;
                        break;
                }

                if ( nextWaveResult == false )  // no next wave 
                {
                    isEndBattle = true;
                    winTeam = FsBattleLogic.PlayerTeam;
                }

                if ( isEndBattle )
                {
                    // EndBattle(winTeam);
                    if ( isError )
                    {
                        // TODO : deal with error
                        EndBattleForce(0);
                    }else
                    {
                        if ( IsReplayMode )
                        {
                            EndBattleForce(winTeam);
                        }else // in real Game 
                        {
                            ProcessEndBattleInGame(winTeam);
                        }
                    }
                }
            }
        }

        #endregion

        #region 游戏操作接口

        public bool IsInFightAndNoWinner => IsInFight && GetWinTeamID() == 0;

        /// <summary>事件过渡的存活判定；不依赖事件阶段不存在的敌人，也不把 TeamHost 当作生还者。</summary>
        public bool HasLivingPlayerUnits()
        {
            foreach (var unit in EntityService.Units)
                if (unit.EntityType == FsEntityType.Unit && unit.TeamID == BattleUnitTeam.Player
                    && !unit.IsRemoved && !unit.IsDead && unit.HpCurrent > 0)
                    return true;
            return false;
        }

        /// <summary>事件全部效果提交后的死亡结算；不在单个属性变化回调里处理临时的零血状态。</summary>
        public void SettleEventPlayerDeaths()
        {
            var units = new List<FsUnitLogic>(EntityService.Units);
            foreach (var unit in units)
                if (unit.EntityType == FsEntityType.Unit && unit.TeamID == BattleUnitTeam.Player
                    && !unit.IsRemoved && !unit.IsDead && unit.IsLogicallyDead)
                    unit.SetDead(this, GetCurrentCmd());
        }

        public int GetWinTeamID()
        {
            int winTeam = 0;
            int pcount = 0;
            int ecount = 0;
            foreach (var unit in  EntityService.Units)
            {
                // 存活判定必须以 IsDead 为准，不能用 IsRemoved：
                // 波次胜利复活把死亡玩家挂起（PendingRelive → SuppressDeathRemove），尸体会一直留在
                // EntityService.Units 里永不 Remove；若按 IsRemoved 统计，玩家全灭后 pcount 永远 > 0，
                // 敌人胜永远判不出来 → 战斗卡在 Fight、GEV_FinalBattle 不发、失败页不显示。
                if (unit.IsRemoved || unit.IsDead) continue;

                if (unit.TeamID == BattleUnitTeam.Player)
                    pcount++;
                if (unit.TeamID == BattleUnitTeam.Enermy )
                    ecount++;
            }

            if (pcount == 0)
            {
                winTeam = FsBattleLogic.EnemyTeam;
            }
            if (ecount == 0)
            {
                winTeam = FsBattleLogic.PlayerTeam;
            }

            return winTeam;

        }

        #endregion

        #region  Debug

        #if UNITY_EDITOR
        virtual public void DebugGUI()
        {
            var p = this;
            float offset = 800;
            Entities.RefForEach(ref p, ((logic, param) =>
            {
                offset += logic.DebugGUI(this,offset)+5;
            }));

            if ( ProcessorHelper != null )
                ProcessorHelper.DebugGUI();
                
            DebugFinalSkillGUI();

        }
        #endif

        #endregion

        // /**和下一波相遇时间 场景滚动时间*/
        // public const float TransitionEnemyTime = 2f;
        // /**场景滚动速度*/
        // public const float TransitionSceneMoveSpd = 3f;
        /**剩余血量补给资源*/
        public int RemainHealingRes { get; private set; }
        protected void ProcessSupplyLogic()
        {
            //进行一次补给
            if (RemainHealingRes > 0)
            {
                //补给 不算做治疗流程 直接补充血量
                foreach (var unit in EntityService.Units)
                {
                    if (unit.IsDead == false && unit.TeamID == BattleUnitTeam.Player)
                    {
                        RemainHealingRes = unit.UseHealRes(this, RemainHealingRes);
                        if (RemainHealingRes <= 0)
                            break;
                    }
                }
                FsDebug.Log($"补给完毕 剩余补给 {RemainHealingRes}");
            }
        }
        
        
    }


    public class FsBattleReplay
    {
        public int Fps;
        public int Seed;
        public FsBattleStartData StartData;
        public List<FsCmd> Cmds;

        public Dictionary<int,List<FsBattleEvent>> events;
        public Dictionary<int,List<FsBattleEvent>> phaseEvents;

        public void Init(int fps,int seed,FsBattleStartData startData)
        {
            this.Fps = fps;
            this.Seed = seed;
            this.StartData = startData;
            this.Cmds = new List<FsCmd>();
            this.events = new Dictionary<int, List<FsBattleEvent>>();
            this.phaseEvents = new Dictionary<int, List<FsBattleEvent>>();

            
        }
        
        
        public void SaveCmd(FsCmd cmd)
        {
            Cmds.Add(cmd);
        }

        public void SaveEvent(FsBattleEvent evt,bool isPhase=false)
        {
            if ( isPhase )
            {
                if ( phaseEvents.TryGetValue(evt.Cmd.LogicFrameIndex,out var list) == false )
                {
                    list = new List<FsBattleEvent>();
                    phaseEvents.Add(evt.Cmd.LogicFrameIndex,list);
                }
                list.Add(evt);
            }else
            {
                if ( events.TryGetValue(evt.Cmd.LogicFrameIndex, out var list) == false )
                {
                    list = new List<FsBattleEvent>();
                    events.Add(evt.Cmd.LogicFrameIndex, list);
                }
                list.Add(evt);
            }
        }

        public bool CheckEvent( int frameIndex,FsBattleEvent evt,bool isPhase=false )
        {

            if ( isPhase )
            {
                if ( phaseEvents.TryGetValue(frameIndex,out var list) == false )
                {
                    return false;
                }
                return list.Find(x => x.GetType() == evt.GetType()) != null;
            }else
            {
                if ( events.TryGetValue(frameIndex, out var list) == false )
                {
                    return false;
                }
                return list.Find(x => x.GetType() == evt.GetType()) != null;
            }
        }

    }
}
