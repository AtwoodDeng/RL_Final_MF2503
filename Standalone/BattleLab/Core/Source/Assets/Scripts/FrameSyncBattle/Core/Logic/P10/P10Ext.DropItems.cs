using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using System.Text.RegularExpressions;
using System;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10Ext 分块（partial）：技能选择落地到单位，以及掉落物品解析、飞入动画与场景实体生成。
    /// 由 P10Ext.cs 按功能区拆分而来（原行 1646 - 2107），代码内容未做改动。
    /// </summary>
    public static partial class P10Ext
    {
        /// <summary>
        /// 把 SS 落地到目标单位集合。
        ///
        /// 【施加上限由调用方决定】本方法不自己收集单位：传**单元素列表** = 只对该单位生效（EditorJD 隔离预置）；
        /// 传全体存活玩家单位 = 全员生效（生产三选一 / 体系卡）。
        /// 内部只额外做一件事：**团队属性技能整队只加首个单位**（避免按单位重复施加，如探索 82 效率 2 单位 ×2 = +400）。
        ///
        /// 开局（单位创建 / InitStartData）调用是安全的：此时 `battle.Cmd` 为 null，
        /// <c>GameEventExtend.RaiseToBattle</c> 会拦下事件不派发，且 <c>GameEvent.Create</c> 已对 null cmd 兜底。
        /// </summary>
        public static void ApplySkillSelection(FsBattleLogic battle, List<FsUnitLogic> units, string skillSelectionKey, string resultDesc = "")
        {
            ApplySkillSelection(battle, units, skillSelectionKey, resultDesc, null);
        }

        /// <summary>
        /// 结算 Class 卡及其一次性奖励。预抽列表为空时按空结果结算；仅 null 允许现场抽取。
        /// 返回实际发放的内层奖励，供 Adventure 结算展示使用。
        /// </summary>
        public static List<BattleSkillSelectionItem> ApplySkillSelection(FsBattleLogic battle, List<FsUnitLogic> units,
            string skillSelectionKey, string resultDesc, IReadOnlyList<BattleSkillSelectionItem> cachedClassSkillObtainRewards)
        {
            if (units == null || units.Count == 0 || string.IsNullOrEmpty(skillSelectionKey))
            {
                UnityEngine.Debug.LogWarning($"[ApplySkillSelection] 参数无效，跳过: units={units?.Count ?? 0}, skillSelectionKey={skillSelectionKey ?? "null"}");
                return new List<BattleSkillSelectionItem>();
            }

            var ssData = battle.DataService.GetSkillSelectionData(skillSelectionKey);
            bool hasClassRewards = HasClassSkillObtainSlot(ssData);
            if (hasClassRewards && battle.GetSelectedSkillKeys().Contains(skillSelectionKey))
            {
                P10Log($"[Class][SSEL] 重复提交，跳过: key={skillSelectionKey}");
                return new List<BattleSkillSelectionItem>();
            }

            var classRewards = cachedClassSkillObtainRewards;
            if (hasClassRewards)
            {
                var main = ReadClassSkillObtainSlot(ssData, ssData.skillData, true);
                var secondary = ReadClassSkillObtainSlot(ssData, ssData.skillDataSec, true);
                if (main == null && secondary == null)
                    classRewards = null;
                else if (classRewards == null)
                    classRewards = DrawClassSkillObtainRewards(battle, ssData.Key, battle.RandomSeed, main, secondary);
            }

            var name = ssData?.name ?? "";
            var desc = Cfg.Ins.Battle.BattleText.DefaultSkillTips;
            var icon = ssData?.icon ?? "";

            P10Log($"[ApplySkillSelection] Key={skillSelectionKey}, Name={name}, Rarity={ssData?.Rarity}, SSType={ssData?.SSType}, AffectRange={ssData?.affectRange}, UnitCount={units.Count}");
            P10Log($"[ApplySkillSelection] SkillData: TemplateType={ssData?.skillData.TemplateType}, SkillKey={ssData?.skillData.SkillKey}, SkillRef={ssData?.skillData.skillRef}");
            P10Log($"[ApplySkillSelection] SkillDataSec: TemplateType={ssData?.skillDataSec.TemplateType}, SkillKey={ssData?.skillDataSec.SkillKey}, SkillRef={ssData?.skillDataSec.skillRef}");
            for (int i = 0; i < units.Count; i++)
            {
                P10Log($"[ApplySkillSelection]   TargetUnit[{i}]: Id={units[i].Id}, ViewModel={units[i].ViewModel}, HeroId={units[i].HeroId}");
            }

            // 在 SkillHandler 之前检查：本次选择是否包含团队属性技能槽
            // （tmpl_team_prop_skill→SkillTeamProperty；或 tmpl_prop 但其 modifier 携带团队属性 77/80/81/82）
            // 一次性奖励槽由队伍层结算。纯奖励卡无需挂到单位或创建虚拟宿主；
            // 混合卡保留普通技能挂载，SkillHandler 会跳过一次性奖励槽。
            bool hasUnitEffects = !hasClassRewards || HasOtherClassSelectionEffects(ssData);
            bool hasTeamProp = hasUnitEffects && ssData != null && (IsTeamPropertySkill(ssData.skillData) || IsTeamPropertySkill(ssData.skillDataSec));

            // 团队属性技能整队只加一次：仅首个单位添加（apply/revert 对称），其余单位跳过；
            // 普通技能每个单位都添加。（参照 AddSkillSelectionToAllEntities 的 Team 分支走 GetTeamUpgrade 一次性语义）
            //
            // R3：全队发放时把**队伍虚拟宿主**也纳入挂载目标（追加在末尾，保证上面的 units[0] 折叠语义不变）。
            // 目的：以 [TRI] SelfAsSource(21) 表达"自身被动伤害提高"这类个人被动，在宿主身上也有一份，
            // 从而能命中宿主打出的团队技能伤害（如迷你斩击）。团队技能本身靠 SkillType 路由挂宿主，
            // 个人被动则"每个单位一份 + 宿主一份"，两份互不干扰。
            // 单位级隔离预置（EditorJD 传单元素列表）不追加宿主，保持"只对本单位生效"。
            List<FsUnitLogic> applyTargets = units;
            if (hasUnitEffects && !hasTeamProp && units.Count > 1)
            {
                var teamHost = battle.GetOrCreateTeamHost(units[0].TeamID);
                if (teamHost != null)
                {
                    applyTargets = new List<FsUnitLogic>(units.Count + 1);
                    applyTargets.AddRange(units);
                    applyTargets.Add(teamHost);
                }
            }

            int addCount = !hasUnitEffects ? 0 : hasTeamProp ? 1 : applyTargets.Count;
            for (int i = 0; i < addCount; i++)
            {
                applyTargets[i].SkillHandler.AddSkillSelection(battle, skillSelectionKey);
                P10Log($"[ApplySkillSelection] SkillHandler.AddSkillSelection done for unit: {applyTargets[i].Id}");
            }
            if (hasTeamProp && units.Count > 1)
                P10Log($"[ApplySkillSelection] 团队属性技能整队只加一次，已跳过 {units.Count - 1} 个单位");
            else if (applyTargets.Count > units.Count)
                P10Log($"[ApplySkillSelection] 全队发放：已额外给队伍虚拟宿主挂载（host id={applyTargets[applyTargets.Count - 1].Id}）");

            // 标记技能已被选择（全局账：key 级 HashSet，无单位维度）
            battle.AddSelectedSkill(skillSelectionKey);
            battle.RecordSkillSelectionPicked(skillSelectionKey);
            P10Log($"[ApplySkillSelection] AddSelectedSkill done: {skillSelectionKey}");

#if UNITY_EDITOR
            foreach (var unit in units)
            {
                FsBattleLogUnity.Log(battle, $"★★★【技能选择-添加】单位: {unit.Id} ({unit.ViewModel}) 获得技能: {skillSelectionKey} ({name})");
            }
#endif

            // 发送 info 事件通知 UI（参考 ApplyP10BattlePMO 的 info 发送模式）
            // 注：战斗开始前 battle.Cmd 为 null，事件会被 GameEventExtend.RaiseToBattle 统一拦下（初始化阶段不派发），
            //     此处无需再判空；GameEvent.Create 也已对 null cmd 做兜底，不会 NRE。
            var evt = GameEvent.Create<GE_BattlePhase_SkillEventResolve>(battle.GetCurrentCmd());
            evt.skillSelectionKey = skillSelectionKey;
            evt.characterId = units.Count > 0 ? units[0].Data.Id : "";
            evt.units = units;
            evt.ResultDesc = resultDesc ?? "";
            evt.RaiseToBattle(battle);
            P10Log($"[ApplySkillSelection] GE_BattlePhase_SkillEventResolve raised, skillSelectionKey={skillSelectionKey}, characterId={evt.characterId}, units.Count={units.Count}");
            evt.Recycle();

            if (!hasClassRewards || classRewards == null || classRewards.Count == 0)
                return new List<BattleSkillSelectionItem>();

            // 个人奖励使用原有单目标发放，不触发额外的三选一完成事件。
            var rewardsToApply = classRewards as IList<BattleSkillSelectionItem> ?? new List<BattleSkillSelectionItem>(classRewards);
            return ApplyUltimateUnlockRewards(battle, rewardsToApply);
        }

        /// <summary>
        /// 判断技能选择槽是否为团队属性技能（SkillTeamProperty）。
        /// 保留此入口以免影响 hasTeamProp 折叠语义；实现统一收敛到 <see cref="IsTeamResourceSlot"/>。
        /// </summary>
        private static bool IsTeamPropertySkill(SS_SkillData slot)
        {
            return IsTeamResourceSlot(slot, out _);
        }

        /// <summary>
        /// 团队资源槽判定（**唯一口径**）：命中返回 true，并回传具体团队资源属性。
        ///
        /// 两个消费者：
        /// 1. <see cref="IsTeamPropertySkill"/> → <see cref="ApplySkillSelection"/> 的"整队只加一次"折叠（生产语义，必须保留）；
        /// 2. <c>P10BattleControllerEditorJD</c> 的**编辑器侧隔离校验**（添加 SS 时拦截，运行期不做业务拦截）。
        ///
        /// 口径 = tmpl_team_prop_skill 模板，或 tmpl_prop 且其 [PMO] modifier 携带团队属性（77/80/81/82，见
        /// <see cref="FsUnitPropertyModify.IsTeamProperty"/>）。<b>只看 SS 自身的两个模板槽</b>，不做"被授予技能
        /// 被动里带团队资源"的递归（见规划 §4.7.5，属已知有意不处理项）。
        /// </summary>
        internal static bool IsTeamResourceSlot(SS_SkillData slot, out FsUnitPropertyType teamProperty)
        {
            teamProperty = FsUnitPropertyType.None;

            if (slot.TemplateType == SkillSelectionTemplate.TeamPropertySkill)
            {
                // 模板本身即"团队属性技能"：尽力取出具体属性用于日志，取不到也照常判定为团队资源
                TryPickTeamProperty(slot.effectConfig, out teamProperty);
                return true;
            }

            if (slot.TemplateType == SkillSelectionTemplate.PropertySkill && !string.IsNullOrEmpty(slot.effectConfig))
            {
                var cfg = FsUnitPropertyModifyConfig.Parse(slot.effectConfig);
                if (cfg.modifiers != null)
                {
                    for (int i = 0; i < cfg.modifiers.Length; i++)
                    {
                        if (cfg.modifiers[i].IsTeamProperty)
                        {
                            teamProperty = cfg.modifiers[i].Property;
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        /// <summary>从 [PMO] 配置里取出第一个团队资源属性（仅用于日志；非 PMO / 解析不到 → None）。</summary>
        private static void TryPickTeamProperty(string effectConfig, out FsUnitPropertyType teamProperty)
        {
            teamProperty = FsUnitPropertyType.None;
            if (!P10ConfigUtils.IsConfigMatch(effectConfig, P10ConfigUtils.P10PropertyModifyConfigTag)) return;

            // 容错：本方法只为日志服务，解析异常绝不能回灌到 hasTeamProp 判定（原实现不解析，行为保持不变）
            try
            {
                var cfg = FsUnitPropertyModifyConfig.Parse(effectConfig);
                if (cfg.modifiers == null) return;
                for (int i = 0; i < cfg.modifiers.Length; i++)
                {
                    if (cfg.modifiers[i].IsTeamProperty)
                    {
                        teamProperty = cfg.modifiers[i].Property;
                        return;
                    }
                }
            }
            catch (System.Exception e)
            {
                UnityEngine.Debug.LogWarning($"[EditorJD-InitSS] 团队资源属性解析失败（仅影响日志）: config={effectConfig}, err={e.Message}");
            }
        }


        /// <summary>
        /// 内部辅助：解析 rewardStr → 返回 FsBattleItemConfig + 构建 ItemInfo 列表
        /// Version A / B 共用，确保只解析一次
        /// </summary>
        private static (FsBattleItemConfig config, List<ItemInfo> itemList) ParseAndBuildItemList(
            string rewardStr, int randSeed)
        {
            var config = ParseRewardToBattleItemConfig(rewardStr, randSeed);
            var itemList = new List<ItemInfo>();

            if (config == null || config.items == null || config.items.Count == 0)
                return (config, itemList);

            foreach (var kv in config.items)
            {
                itemList.Add(new ItemInfo
                {
                    ItemId = kv.Value.itemId,
                    Count = kv.Value.count,
                });
            }
            return (config, itemList);
        }

        /// <summary>
        /// 解析 rewardStr → apply 到逻辑 → 直接构建 DisplayData 并发送飞入事件
        ///
        /// 适用于 Loot / Scout 等不需要在场景中停留展示物品的流程。
        /// 物品从 startPosition 直接飞向背包。
        /// </summary>
        /// <summary>
        /// 掉落物飞行起点基准（与掉落飞行统一规则）：
        /// - hasModel == true  → 以 EventObjPoint(eventObjPoint) 为基准（圆内散开在外层按 index/radius 完成）；
        /// - hasModel == false → 走 ItemDropPoints 配置点（DataService.GetItemDropPoint 越界取模、未配置回退 EventObjPoint）。
        /// hasModel 由调用方根据 wave 数据（如 lootData.HasModel）显式传入，使“是否有 model”在调用处可见。
        /// </summary>
        private static Vector3 GetDropBasePosition(FsBattleLogic battle, int index, Vector3 eventObjPoint, bool hasModel)
        {
            if (hasModel)
                return eventObjPoint;
            return battle.DataService.GetItemDropPoint(index).Position;
        }

        public static void ApplyDropItemsWithFlyIn(
            FsBattleLogic battle,
            string rewardStr,
            int randSeed,
            P10EventInfo info,
            Vector3 startPosition,
            float radius = 0f,
            bool hasModel = false)
        {
            if (string.IsNullOrEmpty(rewardStr))
            {
                Debug.LogWarning("[P10Ext.ApplyDropItemsWithFlyIn] rewardStr is null or empty, skip");
                return;
            }

            // 1. 解析
            var (config, itemList) = ParseAndBuildItemList(rewardStr, randSeed);
            if (itemList.Count == 0)
            {
                return;
            }

            // 2. 应用到逻辑层
            foreach (var kv in config.items)
            {
                battle.AddDropItem(kv.Key, kv.Value.count);
            }

#if UNITY_EDITOR
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"★★★【掉落物品】事件: {info?.Title ?? ""} (Key: {info?.Key ?? ""})");
                foreach (var kv in config.items)
                    sb.AppendLine($"  ItemId={kv.Value.itemId} Count={kv.Value.count}");
                FsBattleLogUnity.Log(battle, sb.ToString().TrimEnd());
            }
#endif

            // 3. 构建 DisplayData（含散布计算）
            var displayData = new List<ObtainItemDisplayData>(config.items.Count);
            var rng = new System.Random(randSeed);
            int idx = 0;
            foreach (var kv in config.items)
            {
                var startPos = GetDropBasePosition(battle, idx, startPosition, hasModel);
                if (config.items.Count > 1)
                {
                    var angle = (float)(2.0 * System.Math.PI * idx / config.items.Count);
                    var dist = (float)(rng.NextDouble() * radius);
                    startPos += new Vector3(
                        Mathf.Cos(angle) * dist,
                        Mathf.Sin(angle) * dist,
                        0f);
                }
                displayData.Add(new ObtainItemDisplayData
                {
                    itemData = new FsBattleItem(kv.Value.itemId, kv.Value.count),
                    startPosition = startPos,
                    isHidden = false,
                });
                idx++;
            }

            // 4. 发送统一事件（携带 DisplayData 触发飞入动画）
            var evt = GameEvent.Create<GE_BattlePhase_ApplyDropItem>(battle.GetCurrentCmd());
            evt.Title = info?.Title ?? "";
            evt.Desc = info?.Desc ?? Cfg.Ins.Battle.BattleText.DefalutItemTips;
            evt.Items = itemList;
            evt.DisplayData = displayData;
            evt.ShowFly = true; // 直接飞入
            evt.RaiseToBattle(battle);
            evt.Recycle();

        }

        /// <summary>
        /// 应用已确定的物品列表 → 应用到逻辑 → 构建 DisplayData 并发送飞入事件
        ///
        /// 与 ApplyDropItemsWithFlyIn 的区别：直接接收已解析好的物品列表（itemId + count），
        /// 不做 rewardStr 解析。适用于 Mining 等「物品在逻辑层已逐个确定」的流程。
        /// 物品从 startPosition 直接飞向背包。
        /// </summary>
        public static void ApplyDropItemListWithFlyIn(
            FsBattleLogic battle,
            List<FsBattleItem> items,
            int randSeed,
            P10EventInfo info,
            Vector3 startPosition,
            float radius = 0f,
            bool hasModel = false)
        {
            if (items == null || items.Count == 0)
            {
                Debug.LogWarning("[P10Ext.ApplyDropItemListWithFlyIn] items is null or empty, skip");
                return;
            }

            // 0. 合并相同物品（itemId → 总数量）
            var mergedCountMap = new Dictionary<int, int>();
            foreach (var item in items)
            {
                if (item.itemId <= 0) continue;
                if (mergedCountMap.TryGetValue(item.itemId, out var count))
                    mergedCountMap[item.itemId] = count + item.count;
                else
                    mergedCountMap[item.itemId] = item.count;
            }

            var mergedItems = new List<FsBattleItem>(mergedCountMap.Count);
            foreach (var kv in mergedCountMap)
                mergedItems.Add(new FsBattleItem(kv.Key, kv.Value));

            if (mergedItems.Count == 0)
            {
                Debug.LogWarning("[P10Ext.ApplyDropItemListWithFlyIn] no valid items after merge, skip");
                return;
            }

            // 1. 应用到逻辑层 + 构建 ItemInfo 列表
            var itemList = new List<ItemInfo>(mergedItems.Count);
            foreach (var item in mergedItems)
            {
                battle.AddDropItem(item.itemId, item.count);
                itemList.Add(new ItemInfo { ItemId = item.itemId, Count = item.count });
            }

#if UNITY_EDITOR
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"★★★【掉落物品】事件: {info?.Title ?? ""} (Key: {info?.Key ?? ""})");
                foreach (var item in mergedItems)
                    sb.AppendLine($"  ItemId={item.itemId} Count={item.count}");
                FsBattleLogUnity.Log(battle, sb.ToString().TrimEnd());
            }
#endif

            // 2. 构建 DisplayData（含散布计算）
            var displayData = new List<ObtainItemDisplayData>(mergedItems.Count);
            var rng = new System.Random(randSeed);
            for (int idx = 0; idx < mergedItems.Count; idx++)
            {
                var startPos = GetDropBasePosition(battle, idx, startPosition, hasModel);
                if (mergedItems.Count > 1)
                {
                    var angle = (float)(2.0 * System.Math.PI * idx / mergedItems.Count);
                    var dist = (float)(rng.NextDouble() * radius);
                    startPos += new Vector3(
                        Mathf.Cos(angle) * dist,
                        Mathf.Sin(angle) * dist,
                        0f);
                }
                displayData.Add(new ObtainItemDisplayData
                {
                    itemData = new FsBattleItem(mergedItems[idx].itemId, mergedItems[idx].count),
                    startPosition = startPos,
                    isHidden = false,
                });
            }

            // 3. 发送统一事件（携带 DisplayData 触发飞入动画）
            var evt = GameEvent.Create<GE_BattlePhase_ApplyDropItem>(battle.GetCurrentCmd());
            evt.Title = info?.Title ?? "";
            evt.Desc = info?.Desc ?? Cfg.Ins.Battle.BattleText.DefalutItemTips;
            evt.Items = itemList;
            evt.DisplayData = displayData;
            evt.ShowFly = true; // 直接飞入
            evt.RaiseToBattle(battle);
            evt.Recycle();

        }

        /// <summary>
        /// 解析 rewardStr → apply 到逻辑 → 在场景中生成 FsBattleItemLogic 实体
        ///
        /// 适用于 AfterBattleDrop 等需要「场景中先展示物品 → 再飞入背包」的流程。
        /// 飞入动画由后续的 GE_BattlePhase_DropItemCollect 事件驱动。
        ///
        /// 一次调用完成：解析 + 逻辑应用 + 场景实体生成。
        /// </summary>
        public static FsBattleDropSceneResult ApplyAndSpawnDropItems(
            FsBattleLogic battle,
            string rewardStr,
            int randSeed,
            P10EventInfo info,
            FsBattleDropSpawnConfig config = null)
        {
            var result = new FsBattleDropSceneResult();
            result.Items = new List<FsBattleItem>();
            result.SpawnedEntities = new List<FsBattleItemLogic>();
            result.Title = info?.Title ?? "";
            result.Desc = info?.Desc ?? Cfg.Ins.Battle.BattleText.DefalutItemTips;

            if (string.IsNullOrEmpty(rewardStr))
            {
                Debug.LogWarning("[P10Ext.ApplyAndSpawnDropItems] rewardStr is null or empty, skip");
                return result;
            }

            if (config == null)
                config = new FsBattleDropSpawnConfig();

            // 1. 解析
            var (parsedConfig, itemList) = ParseAndBuildItemList(rewardStr, randSeed);
            if (itemList.Count == 0)
            {
                return result;
            }

            // 2. 应用到逻辑层：普通奖励进入实际掉落，BossRewards只作为六选一候选
            foreach (var kv in parsedConfig.items)
            {
                if (!config.IsBoss)
                    battle.AddDropItem(kv.Key, kv.Value.count);

                result.Items.Add(new FsBattleItem(kv.Key, kv.Value.count));
            }
            
            // 3. 构建 DisplayData（聊天流奖励列表取 isHidden；飞入由 Collect_State 驱动，故 ShowFly=false）
            var displayData = new List<ObtainItemDisplayData>(parsedConfig.items.Count);
            int ddIdx = 0;
            foreach (var kv in parsedConfig.items)
            {
                var ap = battle.DataService.GetItemDropPoint(ddIdx);
                displayData.Add(new ObtainItemDisplayData
                {
                    itemData = new FsBattleItem(kv.Value.itemId, kv.Value.count),
                    startPosition = ap.Position,
                    isHidden = config.IsBoss,
                });
                ddIdx++;
            }

            // 4. 发 UI 事件（聊天流消息 + DisplayData，飞入由 Collect_State 负责）
            var evt = GameEvent.Create<GE_BattlePhase_ApplyDropItem>(battle.GetCurrentCmd());
            evt.Title = result.Title;
            evt.Desc = result.Desc;
            evt.Items = itemList;
            evt.DisplayData = displayData;
            evt.ShowFly = false; // 场景物品飞入由 DropItemCollect 事件驱动
            evt.RaiseToBattle(battle);
            evt.Recycle();

            // 5. 生成场景实体
            var setting = battle.P10DataService.GetBattleSetting();
            int posIndex = 1;
            foreach (var kv in parsedConfig.items)
            {
                // 物品掉落点：使用 FsBattleLocationUnity 中配置的 Transform 引用（烘焙进 DataService），按索引取，超界自动取模。
                var dropIdx = posIndex - 1; // 0-based，对应 FsBattleLocationUnity 配置的掉落点顺序
                var ap = battle.DataService.GetItemDropPoint(dropIdx);
                var posID = new BattlePositionID(config.StartPositionId.Row, posIndex++);

                Sprite itemSprite;
                if (config.IsBoss)
                {
                    var quaBgName = DataUtility.GetCfg.ItemsData.GetHiddenImg(kv.Value.itemId);
                    itemSprite = SpriteUtility.GetSprite(quaBgName);
                }
                else
                {
                    var imgName = DataUtility.GetCfg.ItemsData.GetImgName(kv.Value.itemId);
                    itemSprite = SpriteUtility.GetSprite(imgName);
                }

                var itemBattleData = new FsBattleItemData
                {
                    ItemSprite = itemSprite,
                    ItemId = kv.Value.itemId,
                    ItemCount = kv.Value.count,
                    showDuration = setting.ItemShowDuration,
                    hideDuration = setting.ItemHideDuration,
                    isHidden = config.IsBoss,
                };

                var entity = battle.AddEntity<FsBattleItemLogic>(
                    BattleUnitTeam.None, FsEntityType.Scene,
                    ap.Position, ap.Euler, itemBattleData);

                result.SpawnedEntities.Add(entity);
                posIndex += config.PositionIdStep;
            }

            return result;
        }


        // public static SkillData_ModifyDamage Parse2SkillData_ModifyDamage(this DRP10BattleSkillSelection skillSelectionConfig , bool useSec = false)
        // {
        //     var data = new SkillData_ModifyDamage();
        //     data.Id = "SS_" + skillSelectionConfig.Key + (useSec ? "Sec" : "");
        //     data.SubType = SkillSubType.HeroPassiveSkill;
        //     data.CoolDown = 0;
        //     // data.CastRange = 0;
        //     data.CostMp = 0;
        //     data.Name = skillSelectionConfig.Name;
        //     data.Desc = skillSelectionConfig.Desc;
        //     data.Icon = skillSelectionConfig.Icon;

        //     if ( !useSec )
        //     {
        //         data.targetSkill = skillSelectionConfig.SkillRefSec;
        //         var skills = data.targetSkill.Split("|");
        //         if ( skills.Length > 0 )
        //             data.targetSkill1 = skills[0];
        //         if ( skills.Length > 1 )
        //             data.targetSkill2 = skills[1];
        //         if ( skills.Length > 2 )
        //             data.targetSkill3 = skills[2];

        //         var effect = skillSelectionConfig.EffectConfig;

        //         data.damageModifier = FsDamageModifier.ParseToDamageModifier(effect);
        //     } else {
        //         data.targetSkill = skillSelectionConfig.SkillRefSec;
        //         var skillsSec = data.targetSkill.Split("|");
        //         if ( skillsSec.Length > 0 )
        //             data.targetSkill1 = skillsSec[0];
        //         if ( skillsSec.Length > 1 )
        //             data.targetSkill2 = skillsSec[1];
        //         if ( skillsSec.Length > 2 )
        //             data.targetSkill3 = skillsSec[2];

        //         var effectSec = skillSelectionConfig.EffectConfigSec;

        //         data.damageModifier = FsDamageModifier.ParseToDamageModifier(effectSec);
        //     }

        //     return data;
        // }


    }
}
