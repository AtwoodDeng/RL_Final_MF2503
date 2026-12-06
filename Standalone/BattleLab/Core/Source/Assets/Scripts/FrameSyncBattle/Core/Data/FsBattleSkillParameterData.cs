using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// 子弹效果类型 — 由 DamageCfg 列的 [XXX] 前缀自动判定
    /// </summary>
    public enum BulletEffectType
    {
        None = 0,
        DMG = 1,   // [DMG] — 伤害
        MPU = 2,   // [MPU] — MP 恢复/削减
        ARM = 3,   // [ARM] — 护甲获得/削减
    }

    /// <summary>
    /// 技能参数数据 - P10BattleSkillParameter
    /// </summary>
    public class FsBattleSkillParameterData
    {
        public static  string ALL_SKILL_TARGET = "ALL";
        
        public string Key;  // Skill Key（string 类型）
        public string GroupKey; // Group Key
        public string AttachToKey; // 连接的技能
        public string HeroId;
        public string Name;
        public string Desc;
        public string Icon;
        public float Cooldown;
        public int AddMp;
        public int CostMp;
        public P10BattleSkillType SkillType;
        public string SkillSubKey;
        virtual public SkillEffectType EffectType => SkillEffectType.None;

        public bool IsTeamSkill => SkillType == P10BattleSkillType.TeamPassive || SkillType == P10BattleSkillType.TeamPassiveSkill;
        public bool IsStackSkill => SkillType == P10BattleSkillType.PassiveSkill || SkillType == P10BattleSkillType.TeamPassiveSkill;
        public bool IsPassive => IsTeamSkill || SkillType == P10BattleSkillType.PassiveSkill || SkillType == P10BattleSkillType.Passive;
        public bool IsAttack => SkillType == P10BattleSkillType.Attack;
        public bool IsFinalSkill => SkillType == P10BattleSkillType.Final;
        virtual public bool IsOffensive => false;


        virtual public FsTargetSelector GetTargetSelector(){
            return new FsTargetSelector();
        }
    }

    public class FsBattleSkillParameterData_DefaultSkill : FsBattleSkillParameterData
    {
        override public SkillEffectType EffectType => SkillEffectType.DefaultSkill;
        override public bool IsOffensive => (IsAttack || IsFinalSkill)
            && BulletData?.EffectType == BulletEffectType.DMG
            // 伤害倍率为负 = 结算阶段判定为治疗（FsDamageInfo.IsHeal => Damage < 0），
            // 例如铃音大招 SKI_idol_fin [DMG]{3#-120#...}：虽是大招 + DMG 子弹，但语义是治疗，
            // 不能算进攻技能，否则会被嘲讽优先等「进攻向」筛选误伤。
            && BulletData.DamageCfg != null && BulletData.DamageCfg.VarPct > 0;

        public override FsTargetSelector GetTargetSelector()
        {
            return BulletData?.TargetSelectorCfg ?? BulletDataSec?.TargetSelectorCfg ?? new FsTargetSelector();
        }

        /// <summary>关联子弹 Id（主）</summary>
        public string MissileKey;
        /// <summary>子弹信息（主：DamageCfg / DamageModifierCfg / BuffCfg）</summary>
        public BulletInfo BulletData;

        /// <summary>关联子弹 Id（次）</summary>
        public string MissileKeySec;
        /// <summary>子弹信息（次：DamageCfgSec / DamageModifierCfgSec / BuffCfgSec / TargetSelectorCfgSec）</summary>
        public BulletInfo BulletDataSec;

        /// <summary>被动信息</summary>
        public PassiveInfo PassiveData;

        /// <summary>
        /// 子弹信息子类
        /// 将 DamageCfg / DamageModifierCfg / BuffCfg / TargetSelectorCfgSec 转为对应的 Config 类
        /// </summary>
        public class BulletInfo
        {
            /// <summary>子弹效果类型（由 DamageCfg 的 [XXX] 前缀自动判定）</summary>
            public BulletEffectType EffectType;
            /// <summary>伤害配置 [DMG]（EffectType == DMG 时有效）</summary>
            public P10DamageProp DamageCfg;
            /// <summary>MP 使用配置 [MPU]（EffectType == MPU 时有效，raw string 由 FsMpUseInfo.CreateSkillMPUse 解析）</summary>
            public string MPUseCfg;
            /// <summary>护甲配置 [ARM]（EffectType == ARM 时有效，raw string 由 FsArmorInfo.CreateP10Armor 解析）</summary>
            public string ArmorCfg;
            /// <summary>伤害修正配置 [DMO]</summary>
            public FsDamageModifierConfig DamageModifierCfg;
            /// <summary>Buff 施放配置 [BUF]</summary>
            public FsBuffCasterConfig BuffCfg;
            /// <summary>目标选择器配置 [TAR]</summary>
            public FsTargetSelector TargetSelectorCfg;
            /// <summary>是否配置了目标选择器（区分“未配置 TAR”与“配置为默认值”）</summary>
            public bool HasTargetSelector;
            public string Key;
            /// <summary>每个目标发射的子弹数量（空/0=1，上限 20）</summary>
            public int Count = 1;

            public void ParseFrom(string key , string damageCfg, string damageModifierCfg, string buffCfg, string targetSelectorCfg, string missileCount = null)
            {
                this.Key = key;
                // 每个目标发射数量：空/0=1，上限 20（防配错导致同帧实体爆炸）
                if (!string.IsNullOrEmpty(missileCount) && int.TryParse(missileCount.Trim(), out int cnt))
                    Count = cnt > 1 ? (cnt > 20 ? 20 : cnt) : 1;
                if (!string.IsNullOrEmpty(damageCfg))
                {
                    // 根据 [XXX] 前缀自动判定子弹效果类型
                    if (damageCfg.StartsWith("[" + P10ConfigUtils.P10DamageConfigTag + "]"))
                    {
                        EffectType = BulletEffectType.DMG;
                        DamageCfg = P10DamageProp.Parse(damageCfg);
                    }
                    else if (damageCfg.StartsWith("[" + P10ConfigUtils.P10MPUseConfigTag + "]"))
                    {
                        EffectType = BulletEffectType.MPU;
                        MPUseCfg = damageCfg;
                    }
                    else if (damageCfg.StartsWith("[" + P10ConfigUtils.P10ArmorConfigTag + "]"))
                    {
                        EffectType = BulletEffectType.ARM;
                        ArmorCfg = damageCfg;
                    }
                }
                if (!string.IsNullOrEmpty(damageModifierCfg))
                    DamageModifierCfg = FsDamageModifierConfig.ParseToDamageModifierConfig(damageModifierCfg);
                if (!string.IsNullOrEmpty(buffCfg))
                    BuffCfg = FsBuffCasterConfig.Parse(buffCfg);
                if (!string.IsNullOrEmpty(targetSelectorCfg))
                {
                    TargetSelectorCfg = FsTargetSelector.Parse(targetSelectorCfg);
                    HasTargetSelector = true;
                }
            }
        }

        /// <summary>
        /// 被动技能子类（参考 P10TriggerData）
        /// 将 TriggerConditionConfig / ActionEffectConfig 转为对应的 Config 类
        /// ActionTemplate 从 ActionEffectConfig 的 tag 前缀自动识别
        /// </summary>
        public class PassiveInfo
        {
            /// <summary>触发器条件配置 [TRI]</summary>
            public TriggerConditionData TriggerConditionConfig;
            /// <summary>行为模板（如 act_mod_dmg / act_buff / act_skill / act_mp / act_armor）</summary>
            public string ActionTemplate;
            /// <summary>行为效果配置原始字符串</summary>
            public string ActionEffectConfig;
            /// <summary>行为目标选择器原始字符串 [TAR]</summary>
            public string ActionTargetSelector;
            /// <summary>行为目标选择器（解析后）</summary>
            public FsTargetSelector TargetSelector;
            /// <summary>行为规则配置 [ACT_RUL]</summary>
            public string TriggerRuleConfig;

            // 以下根据 ActionTemplate 选择解析
            /// <summary>伤害修正配置（act_mod_dmg）</summary>
            public FsDamageModifierConfig DamageModifierConfig;
            /// <summary>Buff 施放配置（act_buff）</summary>
            public FsBuffCasterConfig BuffCasterConfig;
            /// <summary>技能施放信息（act_skill）</summary>
            public FsSkillCastInfoConfig SkillCastInfoConfig;
            /// <summary>MP 使用配置（act_mp）</summary>
            public string MPUseConfig;
            /// <summary>护甲配置（act_armor）</summary>
            public string ArmorConfig;
            /// <summary>Buff 修改配置（act_mod_buff）</summary>
            public FsBuffModifierConfig BuffModifierConfig;
            /// <summary>SingleBuff 修改配置（act_mod_single_buff）</summary>
            public FsSingleBuffModifierConfig SingleBuffModifierConfig;
            /// <summary>属性修改配置（act_property，3 段 [PMO]）</summary>
            public FsUnitPropertyModifyConfig PropertyModifyConfig;
            /// <summary>行为规则枚举 [ACT_RUL]</summary>
            public TriggerActionRuleConfig TriggerRule;

            // ────── 被动计数器（PCA/PCS/PCC）──────
            /// <summary>[PCA] 段存在 ⇒ 启用计数器方案（PCA 为空则整套不生效）</summary>
            public bool PCAEnabled;
            /// <summary>PCA 内嵌 [TRI]{...}（为空 = 无递增触发，仅初始化 counter）</summary>
            public string PCATriConfig;
            /// <summary>PCA 内嵌 [TRU]{...}（可选，计数器递增触发规则/概率；为空=必然触发）</summary>
            public string PCATruConfig;
            public int PCAAddAmount = 1;     // 每次增加量
            public int PCAInitialValue;      // 初始值
            public int PCAMaxValue;          // 最大值（0 = 无限）

            /// <summary>[PCS] 段存在 ⇒ 启用递减触发器</summary>
            public bool PCSEnabled;
            /// <summary>PCS 内嵌 [TRI]{...}（必需）</summary>
            public string PCSTriConfig;
            /// <summary>PCS 内嵌 [TRU]{...}（可选，计数器递减触发规则/概率；为空=必然触发）</summary>
            public string PCSTruConfig;
            public int PCSSubAmount = 1;     // 每次减少量
            public int PCSMinValue;          // 最小值

            /// <summary>[PCC] 消费量（>0 = 主 Action 触发时消费）</summary>
            public int PCCConsumeAmount;

            public void Parse(string triggerConditionConfig, string triggerRuleConfig, string actionTemplate, string actionEffectConfig, string actionTargetSelector,
                string passiveskillCounterAdd = null, string passiveskillCounterSubstract = null, string passiveskillCounterConsume = null)
            {
                ActionTemplate = actionTemplate;
                ActionEffectConfig = actionEffectConfig;
                ActionTargetSelector = actionTargetSelector;
                TriggerRuleConfig = triggerRuleConfig;

                // 解析触发器条件
                if (!string.IsNullOrEmpty(triggerConditionConfig))
                {
                    TriggerConditionConfig = new TriggerConditionData();
                    TriggerConditionConfig.Parse(triggerConditionConfig);
                } else {
                    TriggerConditionConfig = TriggerConditionData.Default;
                }


                if ( !string.IsNullOrEmpty(triggerRuleConfig))
                {
                    TriggerRule = TriggerActionRuleConfig.Parse(triggerRuleConfig);
                } else {
                    TriggerRule = TriggerActionRuleConfig.Always;
                }

                // 独立计数器列（[PCA]/[PCS]/[PCC]）合并到 ActionEffectConfig，顶层 | 分隔，统一走 Split2TagSegments 解析
                string mergedActionEffect = actionEffectConfig;
                if (!string.IsNullOrEmpty(passiveskillCounterAdd))
                    mergedActionEffect = string.IsNullOrEmpty(mergedActionEffect) ? passiveskillCounterAdd : mergedActionEffect + "|" + passiveskillCounterAdd;
                if (!string.IsNullOrEmpty(passiveskillCounterSubstract))
                    mergedActionEffect = string.IsNullOrEmpty(mergedActionEffect) ? passiveskillCounterSubstract : mergedActionEffect + "|" + passiveskillCounterSubstract;
                if (!string.IsNullOrEmpty(passiveskillCounterConsume))
                    mergedActionEffect = string.IsNullOrEmpty(mergedActionEffect) ? passiveskillCounterConsume : mergedActionEffect + "|" + passiveskillCounterConsume;

                // ── 被动计数器分段解析：按 [PCA]/[PCS]/[PCC] 拆出，并取主 Action 段 ──
                string mainActionConfig = null;
                if (!string.IsNullOrEmpty(mergedActionEffect))
                {
                    var segments = P10ConfigUtils.Split2TagSegments(mergedActionEffect);
                    foreach (var seg in segments)
                    {
                        if (seg.Tag == P10ConfigUtils.p10PCATag) ParsePCA(seg.Inner);
                        else if (seg.Tag == P10ConfigUtils.p10PCSTag) ParsePCS(seg.Inner);
                        else if (seg.Tag == P10ConfigUtils.p10PCCTag) ParsePCC(seg.Inner);
                        else if (mainActionConfig == null) mainActionConfig = seg.Full;
                    }
                }
                // 主 Action 段（单段配置时退化为整串，行为不变）
                string actionToParse = mainActionConfig ?? actionEffectConfig;
                if (!string.IsNullOrEmpty(actionToParse))
                {
                    // 写入 ActionEffectConfig，供下游 TriggerActionData(PassiveInfo) 以干净的主段解析（避免 [PCA]/[PCC] 后缀污染 DMO 解析）
                    ActionEffectConfig = actionToParse;
                    ParseActionByTemplate(actionToParse);
                }

                // 解析目标选择器
                if (!string.IsNullOrEmpty(actionTargetSelector))
                {
                    TargetSelector = FsTargetSelector.Parse(actionTargetSelector);
                } else {
                    TargetSelector = FsTargetSelector.Default;
                }

            }

            // ────── PCA/PCS/PCC 段解析 ──────
            private void ParsePCA(string inner)
            {
                PCAEnabled = true;
                P10ConfigUtils.ParseCounterInner(inner, out string triConfig, out string truConfig, out string[] restFields);
                PCATriConfig = triConfig;                 // 完整 [TRI]{...} 或 null（空=仅初始化计数器，无递增触发）
                PCATruConfig = truConfig;                 // 完整 [TRU]{...} 或 null（空=必然触发）
                PCAAddAmount = restFields.ParseInt(0, 1);
                PCAInitialValue = restFields.ParseInt(1, 0);
                PCAMaxValue = restFields.ParseInt(2, 0);
            }

            private void ParsePCS(string inner)
            {
                PCSEnabled = true;
                P10ConfigUtils.ParseCounterInner(inner, out string triConfig, out string truConfig, out string[] restFields);
                PCSTriConfig = triConfig;                 // 完整 [TRI]{...}
                PCSTruConfig = truConfig;                 // 完整 [TRU]{...} 或 null（空=必然触发）
                PCSSubAmount = restFields.ParseInt(0, 1);
                PCSMinValue = restFields.ParseInt(1, 0);
            }

            private void ParsePCC(string inner)
            {
                PCCConsumeAmount = 0;
                if (string.IsNullOrEmpty(inner)) return;
                int.TryParse(inner.Trim(), out PCCConsumeAmount);
            }

            private string DetectActionTemplate(string config)
            {
                if (string.IsNullOrEmpty(config)) return null;
                if (config.StartsWith("[" + P10ConfigUtils.P10DamageModifyConfigTag + "]")) return "act_mod_dmg";
                if (config.StartsWith("[" + P10ConfigUtils.P10BuffModifyConfigTag + "]")) return "act_mod_buff";
                if (config.StartsWith("[" + P10ConfigUtils.P10SingleBuffModifyConfigTag + "]")) return "act_mod_single_buff";
                if (config.StartsWith("[" + P10ConfigUtils.P10BuffCastConfigTag + "]")) return "act_buff";
                if (config.StartsWith("[" + P10ConfigUtils.P10SkillCastConfigTag + "]")) return "act_skill";
                if (config.StartsWith("[" + P10ConfigUtils.P10MPUseConfigTag + "]")) return "act_mp";
                if (config.StartsWith("[" + P10ConfigUtils.P10ArmorConfigTag + "]")) return "act_armor";
                if (config.StartsWith("[" + P10ConfigUtils.P10PropertyModifyConfigTag + "]")) return "act_property";
                return null;
            }

            private void ParseActionByTemplate(string actionEffectConfig)
            {
                switch (ActionTemplate)
                {
                    case "act_mod_dmg":
                        DamageModifierConfig = FsDamageModifierConfig.ParseToDamageModifierConfig(actionEffectConfig);
                        break;
                    case "act_mod_buff":
                        BuffModifierConfig = FsBuffModifierConfig.ParseToBuffModifierConfig(actionEffectConfig);
                        break;
                    case "act_mod_single_buff":
                        SingleBuffModifierConfig = FsSingleBuffModifierConfig.Parse(actionEffectConfig);
                        break;
                    case "act_buff":
                        BuffCasterConfig = FsBuffCasterConfig.Parse(actionEffectConfig);
                        break;
                    case "act_buff_dmg":
                        BuffCasterConfig = FsBuffCasterConfig.Parse(actionEffectConfig);
                        break;
                    case "act_skill":
                        SkillCastInfoConfig = FsSkillCastInfoConfig.Parse(actionEffectConfig);
                        break;
                    case "act_skill_yellow":
                        SkillCastInfoConfig = FsSkillCastInfoConfig.Parse(actionEffectConfig);
                        break;
                    case "act_mp":
                        MPUseConfig = actionEffectConfig;
                        break;
                    case "act_armor":
                        ArmorConfig = actionEffectConfig;
                        break;
                    case "act_property":
                        PropertyModifyConfig = FsUnitPropertyModifyConfig.Parse(actionEffectConfig);
                        break;
                    case "act_team_property":
                        PropertyModifyConfig = FsUnitPropertyModifyConfig.Parse(actionEffectConfig);
                        break;
                }
            }
        }
    }

    
    public class FsSkillParameterData_TeamProperty : FsBattleSkillParameterData
    {
        public FsUnitPropertyModifyConfig propertyModifyConfig;
        public override SkillEffectType EffectType => SkillEffectType.TeamProperty;
    }

    public class FsSkillParameterData_Property : FsBattleSkillParameterData
    {
        public FsUnitPropertyModifyConfig propertyModifyConfig;
        public override SkillEffectType EffectType => SkillEffectType.Property;
    }


    /// <summary>
    /// 技能目标单位数据基类（用于 ModifyDamage、CastBuff、BuffModify、SingleBuffModify）
    /// 统一管理 targetSkill、targetSkillList 和 IsTargetSkill 逻辑
    /// </summary>
    public class FsSkillParameterData_SingleUnit : FsBattleSkillParameterData
    {
        public string targetSkill;
        public string[] targetSkillList;

        /// <summary>
        /// 判断传入的 skillKey 是否为目标技能
        /// 1. 先尝试将 targetSkillList 中的每个元素作为 GroupKey 解析
        /// 2. 解析成功则用解析结果匹配
        /// 3. 解析失败则用原始值匹配
        /// </summary>
        public bool IsTargetSkill(FsBattleLogic battle, FsUnitLogic owner, string skillKey)
        {
            if (targetSkillList == null || targetSkillList.Length == 0)
                return false;

            // ALL_SKILL_TARGET 特殊处理
            if (targetSkill == ALL_SKILL_TARGET)
                return true;

            var heroId = owner.HeroId;
            var star = owner.Property.Get(FsUnitPropertyType.Star);

            foreach (var target in targetSkillList)
            {
                if (string.IsNullOrEmpty(target))
                    continue;

                // 1. 先尝试作为 GroupKey 解析
                var resolved = battle.DataService.ResolveSkillKeyByGroup(target, heroId, star);
                if (!string.IsNullOrEmpty(resolved))
                {
                    if (resolved == skillKey)
                        return true;
                }

                // 2. 回退到直接匹配
                if (target == skillKey)
                    return true;
            }

            return false;
        }
    }

    public class FsSkillParameterData_ModifyDamage : FsSkillParameterData_SingleUnit
    {
        public FsDamageModifierConfig damageModifierConfig;
        public override SkillEffectType EffectType => SkillEffectType.ModifyDamage;
    }

    public class FsSkillParameterData_CastBuff : FsSkillParameterData_SingleUnit
    {
        public FsBuffCasterConfig BuffCasterConfig;
        public override SkillEffectType EffectType => SkillEffectType.CastBuff;
    }

    public class FsSkillParameterData_BuffModify : FsSkillParameterData_SingleUnit
    {
        public FsBuffModifierConfig BuffModifierConfig;

        public bool IsMatchKeyAny(string buffKey)
        {
            for (int i = 0; i < BuffModifierConfig.buffModifiers.Length; i++)
            {
                if (BuffModifierConfig.buffModifiers[i].buffKey == buffKey || BuffModifierConfig.buffModifiers[i].buffKey == FsBuffModifier.ALL)
                    return true;
            }
            return false;
        }

        public override SkillEffectType EffectType => SkillEffectType.ModifyBuff;
    }

    public class FsSkillParameterData_SingleBuffModify : FsSkillParameterData_SingleUnit
    {
        public FsSingleBuffModifierConfig SingleBuffModifierConfig;

        public bool IsMatchKeyAny(string buffKey)
        {
            for (int i = 0; i < SingleBuffModifierConfig.singleBuffModifiers.Length; i++)
            {
                if (SingleBuffModifierConfig.singleBuffModifiers[i].buffKey == buffKey || SingleBuffModifierConfig.singleBuffModifiers[i].buffKey == FsBuffModifier.ALL)
                    return true;
            }
            return false;
        }

        public override SkillEffectType EffectType => SkillEffectType.ModifySingleBuff;
    }

}
