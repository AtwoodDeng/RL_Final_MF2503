
using System.Collections.Generic;
using Game.Hotfix;
using UnityEngine;

namespace FrameSyncBattle
{
    public interface IP10SkillEffectNodeCreator
    {
        IP10SkillEffectNode Create(string key, string config);
    }
    
    public interface IP10TargetSelectorCreator
    {
        IP10TargetSelect Create(string key, string config);
    }

    public class IP10TypeFactory : IP10SkillEffectNodeCreator, IP10TargetSelectorCreator
    {
        public P10TypeKeyFactory Factory = new P10TypeKeyFactory();
        
        IP10SkillEffectNode IP10SkillEffectNodeCreator.Create(string key, string config)
        {
            return Factory.Create(key) as IP10SkillEffectNode;
        }
        IP10TargetSelect IP10TargetSelectorCreator.Create(string key, string config)
        {
            return Factory.Create(key) as IP10TargetSelect;
        }
    }
    
    
    public class P10DataService
    {
        public FsBattleDataService DataService { get; private set; }
        
        public P10DataService(FsBattleDataService dataService,IP10DataCfgProvide provide)
        {
            this.DataService = dataService;
            var factory = new IP10TypeFactory();
            P10SENodeFactory = factory;
            IP10TargetSelectorFactory = factory;
            ConfigDataConvertInit(provide);
        }
        protected IP10SkillEffectNodeCreator P10SENodeFactory { get; private set; }

        protected IP10TargetSelectorCreator IP10TargetSelectorFactory { get; private set; }

        public IP10SkillEffectNode CreateP10SENode(FsBattleLogic battle,string key, string config)
        {
            var node = P10SENodeFactory.Create(key, config);
            if (node == null)
            {
                node = new P10SENode_Error();
                FsDebug.LogError($"技能节点实例化异常 {key},{config}");
            }

            node.InitP10NodeConfig(battle, key, config);
            return node;
        }

        public IP10TargetSelect CreateP10Selector(FsBattleLogic battle,string key, string config)
        {
            var node = IP10TargetSelectorFactory.Create(key, config);
            if (node == null)
                node = new P10SkillErrorSelector();
            node.InitTargetSelectConfig(battle,key,config);
            return node;
        }


        #region 需要二次引用的
        
        protected Dictionary<string, P10MissileData> MissileDataMap = new();
        public P10MissileData GetMissileCfg(string key)
        {
            return MissileDataMap[key];
        }

        /// <summary>MissileId → BulletInfo 索引，用于子弹节点直接获取类型化配置</summary>
        protected Dictionary<string, FsBattleSkillParameterData_DefaultSkill.BulletInfo> MissileBulletInfoMap = new();
        public FsBattleSkillParameterData_DefaultSkill.BulletInfo GetMissileBulletInfo(string missileId)
        {
            return MissileBulletInfoMap.TryGetValue(missileId, out var info) ? info : null;
        }
        
        protected Dictionary<string, P10MoverData> MoverDataMap = new();
        public P10MoverData GetMoverCfg(string key)
        {
            return MoverDataMap[key];
        }
        #endregion
        
        /// <summary>
        /// 把P10数据实例化成Fs战斗数据
        /// </summary>
        private void ConfigDataConvertInit(IP10DataCfgProvide provide)
        {
            if (provide == null) return;
            foreach (var config in provide.GetMissiles())
            {
                MissileDataMap.Add(config.Key,config.Warp());
            }
            foreach (var config in provide.GetMovers())
            {
                MoverDataMap.Add(config.Key,config.Warp());
            }
            //buff
            //注册BuffId指向具体Buff类
            this.DataService.RecordFactoryType(P10Buff_Stun.TemplateId,typeof(P10Buff_Stun));
            this.DataService.RecordFactoryType(P10Buff_Dot.TemplateId,typeof(P10Buff_Dot));
            this.DataService.RecordFactoryType(P10Buff_Property.TemplateId,typeof(P10Buff_Property));
            this.DataService.RecordFactoryType(P10Buff_DMG.TemplateId,typeof(P10Buff_DMG));
            this.DataService.RecordFactoryType(P10Buff_Lighting.TemplateId,typeof(P10Buff_Lighting));
            this.DataService.RecordFactoryType(P10Buff_Taunt.TemplateId,typeof(P10Buff_Taunt));
            this.DataService.RecordFactoryType(P10Buff_Disable.TemplateId,typeof(P10Buff_Disable));
            foreach (var config in provide.GetBuffs())
            {
                var data = config.Parse2BuffData();
                this.DataService.RecordBuffData(data,true);
            }

            // 配表静态校验：CoverCheckType 若填了未实现的值，运行时只能降级处理（见 BuffBase.GetBuffRuntimeKey），
            // 冲突判定会与配置预期不符且难以察觉，因此在这里提前把问题报出来。
            ValidateBuffCoverCheckTypes(provide.GetBuffs());
            //单位
            var unitRows = provide.GetUnits();
            var statusBarPlacements = P10Ext.ResolveStatusBarPlacements(unitRows);
            for (int i = 0; i < unitRows.Length; ++i)
            {
                var unitData = unitRows[i].Parse2FsUnitData();
                unitData.StatusBarPlacement = statusBarPlacements[i];
                this.DataService.RecordUnitTypeData(unitData,true);
            }

            // UnityEngine.Debug.Log($"注册 技能选择");
            BattleSetting = new P10BattleSetting();
            BattleSetting.UpdateSetting(provide.GetBattleSettings());

            //技能选择
            foreach (var config in provide.GetSkillSelections())
            {
                var data = config.Parse2SkillSelectionData();
                if ( !data.Enable ) continue;

                this.DataService.RecordSkillSelectionData(data,true);
                {
                    var skillData = P10Ext.CreateSkillForSkillSelection( data , 0 );
                    if ( skillData != null )
                    {
                        // UnityEngine.Debug.Log($"创建技能选择技能 {skillData.Id} {skillData.Name}  ");
                        this.DataService.RecordSkillParameterData(skillData, true);
                        switch( skillData.EffectType )
                        {
                            case SkillEffectType.ModifyDamage:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillDamageInfoModifier));
                                break;
                            case SkillEffectType.CastBuff:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillBuffCaster));
                                break;
                            case SkillEffectType.ModifyBuff:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillBuffModifier));
                                break;
                            case SkillEffectType.ModifySingleBuff:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillSingleBuffModifier));
                                break;
                            case SkillEffectType.TeamProperty:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillTeamProperty));
                                break;
                            case SkillEffectType.Property:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillProperty));
                                break;
                        }
                    }

                    var skillDataSec = P10Ext.CreateSkillForSkillSelection( data , 1 );
                    if ( skillDataSec != null )
                    {
                        // UnityEngine.Debug.Log($"创建技能选择技能 Sec {skillDataSec.Id} {skillDataSec.Name}  ");
                        this.DataService.RecordSkillParameterData(skillDataSec, true);

                        switch( skillDataSec.EffectType )
                        {
                            case SkillEffectType.ModifyDamage:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillDamageInfoModifier));
                                break;
                            case SkillEffectType.CastBuff:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillBuffCaster));
                                break;
                            case SkillEffectType.ModifyBuff:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillBuffModifier));
                                break;
                            case SkillEffectType.ModifySingleBuff:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillSingleBuffModifier));
                                break;
                            case SkillEffectType.TeamProperty:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillTeamProperty));
                                break;
                            case SkillEffectType.Property:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillProperty));
                                break;
                        }
                        
                    }
                }
            }
            // 触发器
            foreach (var config in provide.GetTriggers())
            {
                var data = config.Parse2TriggerData();
                this.DataService.RecordTriggerData(data,true);
                // this.DataService.RecordFactoryType(data.TriggerId,typeof(SkillTrigger));
            }

            // 冒险
            foreach (var config in provide.GetAdventures())
            {
                var data = config.Parse2PropertyAdventureData();
                this.DataService.RecordAdventureData(data, true);
            }

            // P10战斗事件_Adventure
            foreach (var config in provide.GetBattleEventAdventures())
            {
                var data = config.Parse2P10BattleEvent_AdventureData();
                if (data != null)
                    this.DataService.RecordBattleEventAdventureData(data, true);
            }

            // 经验配置
            foreach (var config in provide.GetBattleExps())
            {
                var data = config.Parse2BattleExpData();
                this.DataService.RecordBattleExpData(data, true);
            }

            // 挖掘奖励配置
            foreach (var config in provide.GetMiningRewards())
            {
                var data = config.Parse2BattleMiningRewardData();
                this.DataService.RecordMiningRewardData(data, true);
            }

            // 英雄属性过滤
            foreach (var config in provide.GetHeroPropertyFilters())
            {
                var data = config.Parse2BattleHeroPropertyFilterData();
                this.DataService.RecordBattleHeroPropertyFilterData(data, true);
            }

            // P10战斗事件_Fight
            foreach (var config in provide.GetBattleEventFights())
            {
                var data = config.Parse2P10BattleEvent_FightData();
                if (data != null)
                    this.DataService.RecordBattleEventFightData(data, true);
            }

            // P10战斗事件_Loot
            foreach (var config in provide.GetBattleEventLoots())
            {
                var data = config.Parse2P10BattleEvent_LootData();
                if (data != null)
                    this.DataService.RecordBattleEventLootData(data, true);
            }

            // P10战斗事件_Pact
            foreach (var config in provide.GetBattleEventPacts())
            {
                var data = config.Parse2P10BattleEvent_PactData();
                if (data != null)
                    this.DataService.RecordBattleEventPactData(data, true);
            }

            // P10战斗事件_Scout
            foreach (var config in provide.GetBattleEventScouts())
            {
                var data = config.Parse2P10BattleEvent_ScoutData();
                if (data != null)
                    this.DataService.RecordBattleEventScoutData(data, true);
            }

            // P10战斗事件_Stat
            foreach (var config in provide.GetBattleEventStats())
            {
                var data = config.Parse2P10BattleEvent_StatData();
                if (data != null)
                    this.DataService.RecordBattleEventStatData(data, true);
            }

            // P10战斗事件_Mining
            foreach (var config in provide.GetBattleEventMinings())
            {
                var data = config.Parse2P10BattleEvent_MiningData();
                if (data != null)
                    this.DataService.RecordBattleEventMiningData(data, true);
            }

            // P10战斗事件_Combo（二选一融合）
            foreach (var config in provide.GetBattleEventCombos())
            {
                var data = config.Parse2P10BattleEvent_ComboData();
                if (data != null)
                    this.DataService.RecordBattleEventComboData(data, true);
            }

            // 属性选择
            foreach (var config in provide.GetPropertySelections())
            {
                var data = config.Parse2PropertySelectionData();
                if ( !data.Enable ) continue;

                this.DataService.RecordSkillSelectionData(data, true);
                {
                    var skillData = P10Ext.CreateSkillForSkillSelection( data , 0 );
                    if ( skillData != null )
                    {
                        this.DataService.RecordSkillParameterData(skillData, true);
                        switch( skillData.EffectType )
                        {
                            case SkillEffectType.TeamProperty:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillTeamProperty));
                                break;
                        }
                    }

                    var skillDataSec = P10Ext.CreateSkillForSkillSelection( data , 1 );
                    if ( skillDataSec != null )
                    {
                        this.DataService.RecordSkillParameterData(skillDataSec, true);

                        switch( skillDataSec.EffectType )
                        {
                            case SkillEffectType.TeamProperty:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillTeamProperty));
                                break;
                        }
                    }
                }
            }

            // 职业选择
            foreach (var config in provide.GetClassSelections())
            {
                var data = config.Parse2ClassSelectionData();
                if ( !data.Enable ) continue;

                AddClassSkillLevelUpSkills(data);

                this.DataService.RecordSkillSelectionData(data, true);
                {
                    var skillData = P10Ext.CreateSkillForSkillSelection( data , 0 );
                    if ( skillData != null )
                    {
                        this.DataService.RecordSkillParameterData(skillData, true);
                        switch( skillData.EffectType )
                        {
                            case SkillEffectType.ModifyDamage:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillDamageInfoModifier));
                                break;
                            case SkillEffectType.CastBuff:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillBuffCaster));
                                break;
                            case SkillEffectType.ModifyBuff:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillBuffModifier));
                                break;
                            case SkillEffectType.ModifySingleBuff:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillSingleBuffModifier));
                                break;
                            case SkillEffectType.TeamProperty:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillTeamProperty));
                                break;
                            case SkillEffectType.Property:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillProperty));
                                break;
                        }
                    }

                    var skillDataSec = P10Ext.CreateSkillForSkillSelection( data , 1 );
                    if ( skillDataSec != null )
                    {
                        this.DataService.RecordSkillParameterData(skillDataSec, true);

                        switch( skillDataSec.EffectType )
                        {
                            case SkillEffectType.ModifyDamage:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillDamageInfoModifier));
                                break;
                            case SkillEffectType.CastBuff:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillBuffCaster));
                                break;
                            case SkillEffectType.ModifyBuff:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillBuffModifier));
                                break;
                            case SkillEffectType.ModifySingleBuff:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillSingleBuffModifier));
                                break;
                            case SkillEffectType.TeamProperty:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillTeamProperty));
                                break;
                            case SkillEffectType.Property:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillProperty));
                                break;
                        }
                    }
                }
            }

            // 职业技能选择（P10BattleJobSelection）：与体系卡同构，独立数据与独立事件入口
            foreach (var config in provide.GetJobSelections())
            {
                var data = config.Parse2JobSelectionData();
                if ( !data.Enable ) continue;

                AddJobSkillLevelUpSkills(data);
                this.DataService.RecordSkillSelectionData(data, true);
                {
                    var skillData = P10Ext.CreateSkillForSkillSelection( data , 0 );
                    if ( skillData != null )
                    {
                        this.DataService.RecordSkillParameterData(skillData, true);
                        switch( skillData.EffectType )
                        {
                            case SkillEffectType.ModifyDamage:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillDamageInfoModifier));
                                break;
                            case SkillEffectType.CastBuff:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillBuffCaster));
                                break;
                            case SkillEffectType.ModifyBuff:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillBuffModifier));
                                break;
                            case SkillEffectType.ModifySingleBuff:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillSingleBuffModifier));
                                break;
                            case SkillEffectType.TeamProperty:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillTeamProperty));
                                break;
                            case SkillEffectType.Property:
                                this.DataService.RecordFactoryType(skillData.Key, typeof(SkillProperty));
                                break;
                        }
                    }

                    var skillDataSec = P10Ext.CreateSkillForSkillSelection( data , 1 );
                    if ( skillDataSec != null )
                    {
                        this.DataService.RecordSkillParameterData(skillDataSec, true);

                        switch( skillDataSec.EffectType )
                        {
                            case SkillEffectType.ModifyDamage:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillDamageInfoModifier));
                                break;
                            case SkillEffectType.CastBuff:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillBuffCaster));
                                break;
                            case SkillEffectType.ModifyBuff:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillBuffModifier));
                                break;
                            case SkillEffectType.ModifySingleBuff:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillSingleBuffModifier));
                                break;
                            case SkillEffectType.TeamProperty:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillTeamProperty));
                                break;
                            case SkillEffectType.Property:
                                this.DataService.RecordFactoryType(skillDataSec.Key, typeof(SkillProperty));
                                break;
                        }
                    }
                }
            }

            // 技能参数
            foreach (var config in provide.GetSkillParameters())
            {
                var data = config.Parse2BattleSkillParameterData_DefaultSkill();
                this.DataService.RecordSkillParameterData(data, true);

                // 构建 GroupKey → 第一个 SkillKey 的回退映射
                if (!string.IsNullOrEmpty(data.GroupKey))
                    this.DataService.RecordGroupKeyFirstSkill(data.GroupKey, data.Key);

                // 构建 MissileId → BulletInfo 索引
                if (!string.IsNullOrEmpty(data.MissileKey) && data.BulletData != null)
                {
                    MissileBulletInfoMap[data.MissileKey] = data.BulletData;
                }
                if (!string.IsNullOrEmpty(data.MissileKeySec) && data.BulletDataSec != null)
                {
                    MissileBulletInfoMap[data.MissileKeySec] = data.BulletDataSec;
                }

                switch( data.SkillType )
                {
                    case P10BattleSkillType.TeamPassive:
                        this.DataService.RecordFactoryType(data.Key,
                            data.PassiveData?.ActionTemplate == "act_property"
                                ? typeof(P10PassiveSkill_Aura) : typeof(P10PassiveSkill));
                        break;
                    case P10BattleSkillType.Passive:
                        // act_team_property（团队资源一次性施放）→ 纯 P10PassiveSkill（触发时一次性施加，无 OnAdd 预施/回退）
                        // act_property（单位属性）→ 带 PropertyModifyConfig 即 P10PassiveSkill_Property（现有全带计数器，行为不变）
                        var passiveData = data.PassiveData;
                        bool isTeamProperty = passiveData != null && passiveData.ActionTemplate == "act_team_property";
                        this.DataService.RecordFactoryType(data.Key,
                            !isTeamProperty && passiveData != null && !passiveData.PropertyModifyConfig.IsNull()
                                ? typeof(P10PassiveSkill_Property)
                                : typeof(P10PassiveSkill));
                        break;
                    case P10BattleSkillType.Attack:
                    case P10BattleSkillType.Final:
                        this.DataService.RecordFactoryType(data.Key,typeof(P10Skill));
                        break;
                    case P10BattleSkillType.TeamPassiveSkill:
                    case P10BattleSkillType.PassiveSkill:
                        this.DataService.RecordFactoryType(data.Key,typeof(P10PassiveDamageCastSkill));
                        break;
                    default:
                        this.DataService.RecordFactoryType(data.Key,typeof(P10Skill));
                        break;
                }

            }

            // 构建 AttachToKey 反向索引（必须在所有 RecordSkillParameterData 完成后）
            this.DataService.BuildAttachToSkillMap();

            // [SKI] 技能施放引用校验（具体技能 Key / 技能组 Key 二选一可解析；仅日志，不改行为）
            this.DataService.ValidateSkillCastRefs();

            // 需要在所有技能参数初始化完成之后进行
            foreach (var config in provide.GetSkills())
            {
                var data = config.Parse2SkillData();
                var paraData = this.DataService.GetSkillParameterData(data.Key);
                if ( paraData == null )
                    continue;
                this.DataService.RecordSkillData(data,true);

                
                // 用 FsBattleSkillParameterData.GroupKey 作为权威来源记录 Group 映射
                if (!string.IsNullOrEmpty(data.GroupKey))
                {
                    this.DataService.RecordSkillDataByGroup(data.GroupKey, data, true);
                }
            }

            // 构建 HeroStarGroupSkillMap: DRHeroStarSkill × P10BattleSkillParameter → (groupKey, heroId, starLv) → skillKey
            {
                var heroStarSkills = provide.GetHeroStarSkills();
                if (heroStarSkills != null)
                {
                    foreach (var row in heroStarSkills)
                    {
                        for (int i = 0; i < row.SkillCount; i++)
                        {
                            var skillKey = row.GetSkillAt(i);
                            if (string.IsNullOrEmpty(skillKey)) continue;

                            var paramData = this.DataService.GetSkillParameterData(skillKey);
                            if (paramData == null || string.IsNullOrEmpty(paramData.GroupKey)) continue;

                            this.DataService.RecordHeroStarGroupSkill(paramData.GroupKey, row.HeroID, row.StarLv, skillKey);
                        }
                    }
                }
            }

            // 加载P10战斗事件子表缓存
            DataService.LoadP10BattleEventSubTableCache();

            // 伤害来源细分索引（须在所有技能参数载入完成之后）：
            //   团队技能 key → 流派色（权威 = P10BattleClassSelection.ClassType，只取 tmpl_new_skill 行）
            //   个人三选一升级卡授予的技能集合 → 角色升级技能被动
            // 供 FsDamageInfo.BindSkill（伤害标签/来源细分）与 TriggerSkillFilter 细分筛选器共用。
            P10SkillSourceClassifier.BuildIndex(
                provide.GetClassSelections(),
                provide.GetSkillSelections(),
                provide.GetSkillParameters());

            // 英雄 Id 索引（同上：须在配置载入完成后）：供「绑定英雄的角色技能」判定（TRI 20007）。
            // 用 HeroStarSkill.HeroID 作权威英雄集合，避免把 HeroId 列填了怪物 Id 的怪物技能误判成角色技能。
            P10SkillSourceClassifier.BuildHeroIndex(provide.GetHeroStarSkills());
        }

        /// <summary>
        /// 校验 Buff 表的 CoverCheckType 是否为已实现值。
        ///
        /// 背景：<see cref="BuffBase.GetBuffRuntimeKey"/> 只实现了 Key(1)/Key_Source(2)/UniqueId(4)。
        /// 填 3(Key_Source_Other) 或 0(None) 时无法生成 RuntimeKey，运行时会降级为 Key 语义并逐次报错。
        /// 这里在开局前一次性把所有问题行列出来，避免战斗中途才逐条暴露。
        /// </summary>
        private static void ValidateBuffCoverCheckTypes(DRP10BattleBuff[] buffs)
        {
            if (buffs == null) return;

            var invalid = new List<string>();
            for (int i = 0; i < buffs.Length; i++)
            {
                var config = buffs[i];
                if (config == null) continue;

                var coverCheckType = (BuffCoverCheckType)config.CoverCheckType;
                if (BuffBase.IsSupportedCoverCheckType(coverCheckType)) continue;

                invalid.Add($"{config.Key}(Id={config.Id})={config.CoverCheckType}");
            }

            if (invalid.Count == 0) return;

            FsDebug.LogError(
                $"[P10BattleBuff] 发现 {invalid.Count} 条 Buff 配置使用了未实现的 CoverCheckType，" +
                $"战斗中会降级为 Key 语义（同 Key 互相覆盖）：{string.Join("，", invalid)}。" +
                $"可用值：Key(1)/Key_Source(2)/UniqueId(4)。");
        }

        /// <summary>
        /// 把阵营选择行里的真实技能 Key 聚合到 P10BattleSetting.ClassSkillLevelUpLists。
        /// 只做运行时缓存，不改变 ClassSelection 抽卡/生效逻辑。
        /// </summary>
        private void AddClassSkillLevelUpSkills(ClassSelectionData data)
        {
            if (data == null || data.ClassType == ClassSelectionClassType.None) return;
            int campId = 10 + (int)data.ClassType;
            AddSkillKeys(BattleSetting.ClassSkillLevelUpLists, campId, data);
        }

        /// <summary>把职业选择行里的真实技能 Key 聚合到 P10BattleSetting.JobSkillLevelUpLists。</summary>
        private void AddJobSkillLevelUpSkills(JobSelectionData data)
        {
            if (data == null || data.JobType == JobSelectionJobType.None) return;
            AddSkillKeys(BattleSetting.JobSkillLevelUpLists, (int)data.JobType, data);
        }

        private static void AddSkillKeys(
            Dictionary<int, List<string>> dict, int key, SkillSelectionData data)
        {
            if (dict == null || data == null) return;
            if (!dict.TryGetValue(key, out var list))
            {
                list = new List<string>();
                dict[key] = list;
            }

            AddSkillList(list, data.skillData.skillList);
            AddSkillList(list, data.skillDataSec.skillList);
        }

        private static void AddSkillList(List<string> list, string[] skillKeys)
        {
            if (list == null || skillKeys == null) return;
            for (int i = 0; i < skillKeys.Length; i++)
            {
                string k = skillKeys[i];
                if (string.IsNullOrEmpty(k)) continue;
                if (!list.Contains(k)) list.Add(k);
            }
        }

        protected P10BattleSetting BattleSetting = new();
        public P10BattleSetting GetBattleSetting()
        {
            return BattleSetting;
        }

    }
}
