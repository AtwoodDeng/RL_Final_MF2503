using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Hotfix
{
    public class BattleText
    {
        #region 稀有度
        public string RarityNameLv1;
        public string RarityNameLv2;
        public string RarityNameLv3;
        public string RarityNameLv4;
        public string RarityNameLv5;
        public string RarityNameLv6;

        /// <summary>稀有度破解成功整句（Language 101700118~123），按稀有度分句，避免代码拼词。</summary>
        public string RarityFileCrackSuccessLv1;
        public string RarityFileCrackSuccessLv2;
        public string RarityFileCrackSuccessLv3;
        public string RarityFileCrackSuccessLv4;
        public string RarityFileCrackSuccessLv5;
        public string RarityFileCrackSuccessLv6;

        public string GetRarityName(BattleRarity rarity)
        {
            switch (rarity)
            {
                case BattleRarity.Common:
                    return RarityNameLv1;
                case BattleRarity.Good:
                    return RarityNameLv2;
                case BattleRarity.Rare:
                    return RarityNameLv3;
                case BattleRarity.Epic:
                    return RarityNameLv4;
                case BattleRarity.Legendary:
                    return RarityNameLv5;
                case BattleRarity.Mythic:
                    return RarityNameLv6;
                default:
                    return string.Empty;
            }
        }

        /// <summary>
        /// 获取「XX文件破解成功！」整句（Language 101700118~123，按稀有度单独配置）。
        /// 表里未配置时返回空串，由调用方兜底。
        /// </summary>
        public string GetRarityFileCrackSuccessText(BattleRarity rarity)
        {
            switch (rarity)
            {
                case BattleRarity.Common:
                    return RarityFileCrackSuccessLv1;
                case BattleRarity.Good:
                    return RarityFileCrackSuccessLv2;
                case BattleRarity.Rare:
                    return RarityFileCrackSuccessLv3;
                case BattleRarity.Epic:
                    return RarityFileCrackSuccessLv4;
                case BattleRarity.Legendary:
                    return RarityFileCrackSuccessLv5;
                case BattleRarity.Mythic:
                    return RarityFileCrackSuccessLv6;
                default:
                    return string.Empty;
            }
        }

        #endregion

        #region 升级名字
        public string UpgradeName;
        public string SkillSelectionName;
        public string StatusUpgradeName;
        public string MiningName;
        public string AdventureName;
        public string DropItemName;

        public string TicketBoxName;

        // 升级波次 TitleDisplay 标题：按 P10UpgradeMode 取值（Default / Exp 两条链路共用）
        public string SkillUpgradeTitle = "技能提升";            // P10UpgradeMode.Skill（技能三选一）
        public string ClassUpgradeTitle = "团队升级";            // P10UpgradeMode.Class（体系三选一）
        public string MixedUpgradeTitle = "混合提升";            // P10UpgradeMode.Mixed（技能+体系混池）
        public string SkillUnlockTitle = "技能解锁";             // P10UpgradeMode.SkillUnlock
        public string CharacterUpgradeTitle = "角色升级";        // P10UpgradeMode.CharacterUpgrade
        public string AutoGenSkillUpgradeTitle = "英雄强化";     // P10UpgradeMode.AutoGenSkill（破解满后的英雄强化）
        public string JobUpgradeTitle = "职业提升";              // P10UpgradeMode.Job（职业技能三选一）

        public string GetUpgradeTypeName(BattleUpgradeType upgradeType)
        {
            switch (upgradeType)
            {
                case BattleUpgradeType.SkillSelection:
                    return SkillSelectionName;
                case BattleUpgradeType.StatusUpgrade:
                    return StatusUpgradeName;
                case BattleUpgradeType.Mining:
                    return MiningName;
                case BattleUpgradeType.Adventure:
                    return AdventureName;
                case BattleUpgradeType.DropItem:
                    return DropItemName;
                case BattleUpgradeType.TicketBox:
                    return TicketBoxName;
                default:
                    return string.Empty;
            }
        }

        #endregion

        #region 属性

        public string AttackName;
        public string DefenseName;
        public string MagicAttackName;
        public string MagicDefenseName;
        public string MaxHpName;
        public string MaxMpName;
        public string AttackSpdPctName;
        public string AttackIntervalName;
        public string PhysicsDmgPctName;
        public string PhysicsDefPctName;
        public string MagicDmgPctName;
        public string MagicDefPctName;
        public string AllDmgPctName;
        public string AllDefPctName;
        public string CriticalPctName;
        public string CriticalBonusPctName;
        public string CriticalPctDefName;

        public string AccuratePctName;
        public string DodgePctName;
        public string CauseHealPctName;
        public string GetHealPctName;
        public string EffectAccuratePctName;
        public string EffectDefPctName;
        public string MpRecoverRateName;
        public string LevelName;

        public string TeamExperienceName;
        public string TeamExpLevelName;
        public string ExpGainPctName = "破解效率";
        public string TeamLuckyName;
        public string StarName;

        /// <summary>
        /// 团队属性「刷新次数」(TeamRefreshCount=83) 的显示名。
        /// 用于 PMO 飘字 / 自动生成卡标题（GetPropertyNameByType）。
        /// 可在 `P10BattleText` 表用 Key = `TeamRefreshCountName`（Value = 语言 id）覆盖/本地化。
        /// </summary>
        public string TeamRefreshCountName = "刷新次数";

        /// <summary>
        /// 团队属性「幸运选项数」(LuckyUpOptionCount=84) 的显示名。
        /// 用途：PMO 飘字 / {prop} 属性名（GetPropertyNameByType）。
        /// 可在 `P10BattleText` 表用 Key = `LuckyUpOptionCountName`（Value = 语言 id）覆盖/本地化
        /// （当前表值 = 84「幸运选项」）。
        /// </summary>
        public string LuckyUpOptionCountName = "幸运选项";

        /// <summary>
        /// 团队属性「幸运升级等级上限」(LuckyUpMaxLevel=85) 的显示名。
        /// 用途：PMO 飘字 / {prop} 属性名（GetPropertyNameByType）。
        /// 可在 `P10BattleText` 表用 Key = `LuckyUpMaxLevelName`（Value = 语言 id）覆盖/本地化
        /// （当前表值 = 85「幸运升级」）。
        /// </summary>
        public string LuckyUpMaxLevelName = "幸运升级";



        public string NextWaveButtonText = "解析";
        public string NextWaveButtonActiveKeyText = "上锁文件!";
        public string NextWaveButtonActiveKeySecText = "破解中";
        public string NextWaveButtonRarityConfirmText = "确认";
        public string DisplayRarityActiveKeyText = "发现上锁文件";
        public string NextWaveBattleText = "迎战敌人";
        public string WaveTipsText = "---- 进度 {wave} / {maxWave} ----";

        /// <summary>
        /// StatPage 多次抉择（同一波内连续多次三选一）的「剩余抉择次数」文案模板。
        /// {0} = 剩余抉择次数（含当前这一轮）；只想显示数字就把整串配成 {0}。
        /// 可在 `P10BattleText` 表用 Key = `StatPageRemainSelectCountText`（Value = 语言 id）覆盖/本地化。
        /// </summary>
        public string StatPageRemainSelectCountText = "剩余抉择次数：{0}";

        /// <summary>
        /// 三选一「刷新」按钮旁的剩余刷新次数文案模板。
        /// {0} = 整场战斗共享的剩余刷新次数（TeamProperty.TeamRefreshCount 池）。
        /// 可在 `P10BattleText` 表用 Key = `RefreshRemainCountText`（Value = 语言 id）覆盖/本地化。
        /// </summary>
        public string RefreshRemainCountText = "剩余刷新次数：{0}";

        /// <summary>
        /// 三选一「刷新」按钮文案（按钮上的 Label）。
        /// 可在 `P10BattleText` 表用 Key = `RefreshButtonText`（Value = 语言 id）覆盖/本地化。
        /// </summary>
        public string RefreshButtonText = "刷新";

        /// <summary>
        /// 刷新次数已耗尽时点击/悬停的提示文案（RefreshButtonShowWhenEmpty=1 时用于置灰按钮）。
        /// 可在 `P10BattleText` 表用 Key = `RefreshNoCountTips`（Value = 语言 id）覆盖/本地化。
        /// </summary>
        public string RefreshNoCountTips = "刷新次数已用完";

        public string DefalutItemTips = "获得了{item}";
        public string DefaultPropertyTips = "{prop}提升了{effect%}";
        public string DefaultSkillTips = "{name}获得了技能{skill}";
        /// <summary>全队获得技能时 {name} 使用的名字（本地化可覆盖）</summary>
        public string TeamGainName = "全队";

        /// <summary>隐藏物品在 desc 中的占位名（聊天流奖励列表不显示真实名称时使用）</summary>
        public string HiddenItemName = "???";

        public string GetPropertyNameByType(FsUnitPropertyType property)
        {
            switch (property)
            {
                case FsUnitPropertyType.HpMax:
                    return MaxHpName;
                case FsUnitPropertyType.MpMax:
                    return MaxMpName;
                case FsUnitPropertyType.Attack:
                    return AttackName;
                case FsUnitPropertyType.Defend:
                    return DefenseName;
                case FsUnitPropertyType.MagicAttack:
                    return MagicAttackName;
                case FsUnitPropertyType.MagicDefend:
                    return MagicDefenseName;
                case FsUnitPropertyType.PhysicsDmgPct:
                    return PhysicsDmgPctName;
                case FsUnitPropertyType.PhysicsDefPct:
                    return PhysicsDefPctName;
                case FsUnitPropertyType.MagicDmgPct:
                    return MagicDmgPctName;
                case FsUnitPropertyType.MagicDefPct:
                    return MagicDefPctName;
                case FsUnitPropertyType.AllDmgPct:
                    return AllDmgPctName;
                case FsUnitPropertyType.AllDefPct:
                    return AllDefPctName;
                case FsUnitPropertyType.AttackSpdPct:
                    return AttackSpdPctName;
                case FsUnitPropertyType.AttackInterval:
                    return AttackIntervalName;
                case FsUnitPropertyType.CriticalPct:
                    return CriticalPctName;
                case FsUnitPropertyType.CriticalBonusPct:
                    return CriticalBonusPctName;
                case FsUnitPropertyType.CriticalPctDef:
                    return CriticalPctDefName;
                case FsUnitPropertyType.AccuratePct:
                    return AccuratePctName;
                case FsUnitPropertyType.DodgePct:
                    return DodgePctName;
                case FsUnitPropertyType.CauseHealPct:
                    return CauseHealPctName;
                case FsUnitPropertyType.GetHealPct:
                    return GetHealPctName;
                case FsUnitPropertyType.EffectAccuratePct:
                    return EffectAccuratePctName;
                case FsUnitPropertyType.EffectDefPct:
                    return EffectDefPctName;
                case FsUnitPropertyType.MpRecoverRate:
                    return MpRecoverRateName;
                case FsUnitPropertyType.Level:
                    return LevelName;
                case FsUnitPropertyType.Star:
                    return StarName;
                case FsUnitPropertyType.TeamExperience:
                    return TeamExperienceName;
                case FsUnitPropertyType.ExpGainPct:
                    return ExpGainPctName;
                case FsUnitPropertyType.TeamLevel:
                    return TeamExpLevelName;
                case FsUnitPropertyType.TeamLucky:
                    return TeamLuckyName;
                case FsUnitPropertyType.TeamRefreshCount:
                    return TeamRefreshCountName;
                case FsUnitPropertyType.LuckyUpOptionCount:
                    return LuckyUpOptionCountName;
                case FsUnitPropertyType.LuckyUpMaxLevel:
                    return LuckyUpMaxLevelName;
                default:
                    return string.Empty;
            }
        }

        #endregion

        #region PMO 自动生成技能（AutoGenSkill）卡面标题

        /// <summary>
        /// 自动生成卡标题的后缀（默认「强化」）。
        /// 可在 `P10BattleText` 表用 Key = `AutoGenSkillUpgradeSuffix`（Value = 语言 id）覆盖，例如改成「提升」。
        /// </summary>
        public string AutoGenSkillUpgradeSuffix = "强化";

        /// <summary>
        /// 按属性配置的自动生成卡标题（Key = `AutoGenSkillName_{属性枚举名}`，如 `AutoGenSkillName_MagicAttack`）。
        /// 未配置的属性回退「属性名 + 后缀」。
        /// </summary>
        private readonly Dictionary<FsUnitPropertyType, string> _autoGenSkillNameByProperty = new Dictionary<FsUnitPropertyType, string>();

        /// <summary>
        /// 自动生成卡标题（按**第 1 项正向属性**变化）：
        /// 1) 该属性在 `P10BattleText` 配了 `AutoGenSkillName_{属性枚举名}` → 用专属名；
        /// 2) 否则回退 `属性名 + AutoGenSkillUpgradeSuffix`（默认「属性名 + 强化」）——
        ///    `shortPropertyName` 由调用方（`P10Ext.GetPropertyShortName`）传入**简化属性名**
        ///    （Language 表 40..66：物攻 / 法攻 / 暴击 / 生命 …），为空时才用完整属性名；
        /// 3) 属性名本身也是空串（BattleText 未配该属性名）→ 只回退后缀。
        /// </summary>
        public string GetAutoGenSkillName(FsUnitPropertyType property, string shortPropertyName = null)
        {
            if (_autoGenSkillNameByProperty.TryGetValue(property, out var custom) && !string.IsNullOrEmpty(custom))
                return custom;

            var propertyName = !string.IsNullOrEmpty(shortPropertyName)
                ? shortPropertyName
                : GetPropertyNameByType(property);

            if (string.IsNullOrEmpty(propertyName))
                return AutoGenSkillUpgradeSuffix;

            return propertyName + AutoGenSkillUpgradeSuffix;
        }

        /// <summary>按属性覆盖自动生成卡标题（由 UpdateText 从 `AutoGenSkillName_*` 行写入；供单测/调试直接设值）</summary>
        public void SetAutoGenSkillName(FsUnitPropertyType property, string name)
        {
            if (string.IsNullOrEmpty(name)) _autoGenSkillNameByProperty.Remove(property);
            else _autoGenSkillNameByProperty[property] = name;
        }

        #endregion

        #region 技能类型名称

        public string SkillTypeNameNone;
        public string SkillTypeNameAttack;
        public string SkillTypeNameFinal;
        public string SkillTypeNamePassive;
        public string SkillTypeNamePassiveSkill;
        public string SkillTypeNameWorkSkill;

        public string GetSkillTypeName(P10BattleSkillType type)
        {
            switch (type)
            {
                case P10BattleSkillType.None:
                    return SkillTypeNameNone;
                case P10BattleSkillType.Attack:
                    return SkillTypeNameAttack;
                case P10BattleSkillType.Final:
                    return SkillTypeNameFinal;
                case P10BattleSkillType.TeamPassive:
                    return "团队被动";
                case P10BattleSkillType.TeamPassiveSkill:
                    return "团队触发型被动";
                case P10BattleSkillType.Passive:
                    return SkillTypeNamePassive;
                case P10BattleSkillType.PassiveSkill:
                    return SkillTypeNamePassiveSkill;
                case P10BattleSkillType.WorkSkill:
                    return SkillTypeNameWorkSkill;
                default:
                    return string.Empty;
            }
        }

        #endregion

        #region 奇遇（Adventure）选项 / 结果
        // key 见 P10BattleText 表；注释中的 Language 为迁移前的硬编码 languageId（2026-09-23 迁入 BattleText）。
        // 默认值为中文兜底：P10BattleText 未配该 key 时沿用，保证行为不变。

        /// <summary>选项：全体生命恢复{effect%}</summary>
        public string AdventureOptionLifeRestore = "全体<color=#FFA800>生命恢复{effect%}</color>";          // Language 123014015
        /// <summary>选项：全体生命上限+{effect%}</summary>
        public string AdventureOptionHpMax = "全体<color=#FFA800>生命上限+{effect%}</color>";               // Language 123014016
        /// <summary>选项：全体生命上限-{effect%}</summary>
        public string AdventureOptionHpMaxNegative = "全体<color=#FF2200>生命上限-{effect%}</color>";       // Language 123014019
        /// <summary>选项：多属性（增益）</summary>
        public string AdventureOptionPositiveMulti = "全体<color=#FFA800>{prop}+{effect%}，{prop1}+{effect1%}</color>";  // Language 122001006
        /// <summary>选项：多属性（减益）</summary>
        public string AdventureOptionNegativeMulti = "全体<color=#FF2200>{prop}{effect%}，{prop1}{effect1%}</color>";     // Language 122001007
        /// <summary>选项：单属性（增益）</summary>
        public string AdventureOptionPositiveSingle = "全体<color=#FFA800>{prop}+{effect%}</color>";        // Language 122001008
        /// <summary>选项：单属性（减益）</summary>
        public string AdventureOptionNegativeSingle = "全体<color=#FF2200>{prop}{effect%}</color>";         // Language 122001009

        /// <summary>结果：生命恢复{effect%}</summary>
        public string AdventureResultLifeRestore = "<color=#FFA800>生命恢复{effect%}</color>";              // Language 123014017
        /// <summary>结果：生命上限+{effect%}</summary>
        public string AdventureResultHpMax = "<color=#FFA800>生命上限+{effect%}</color>";                   // Language 123014018
        /// <summary>结果：生命上限-{effect%}</summary>
        public string AdventureResultHpMaxNegative = "<color=#FF2200>生命上限-{effect%}</color>";           // Language 123014020

        /// <summary>结果：DMG 伤害方向</summary>
        public string AdventureResultLifeLoss = "全体生命受到伤害{effect%}";                                // Language 123020004（新增）
        /// <summary>结果：BBUF 战前施放；{buffdesc} 由 Buff 表展开填充</summary>
        public string AdventureResultBbuf = "下场战斗全队获得 {buffdesc}";                                   // Language 123020005（新增）

        #endregion


        public void UpdateText(DRP10BattleText[] settings)
        {
            foreach (var item in settings)
            {
                switch (item.Key)
                {
                    case "RarityNameLv1":
                        RarityNameLv1 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "RarityNameLv2":
                        RarityNameLv2 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "RarityNameLv3":
                        RarityNameLv3 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "RarityNameLv4":
                        RarityNameLv4 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "RarityNameLv5":
                        RarityNameLv5 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "RarityNameLv6":
                        RarityNameLv6 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "RarityFileCrackSuccessLv1":
                        RarityFileCrackSuccessLv1 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "RarityFileCrackSuccessLv2":
                        RarityFileCrackSuccessLv2 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "RarityFileCrackSuccessLv3":
                        RarityFileCrackSuccessLv3 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "RarityFileCrackSuccessLv4":
                        RarityFileCrackSuccessLv4 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "RarityFileCrackSuccessLv5":
                        RarityFileCrackSuccessLv5 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "RarityFileCrackSuccessLv6":
                        RarityFileCrackSuccessLv6 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "UpgradeName":
                        UpgradeName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "SkillSelectionName":
                        SkillSelectionName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "StatusUpgradeName":
                        StatusUpgradeName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "MiningName":
                        MiningName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AdventureName":
                        AdventureName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "DropItemName":
                        DropItemName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "TicketBoxName":
                        TicketBoxName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "SkillUpgradeTitle":
                        SkillUpgradeTitle = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "ClassUpgradeTitle":
                        ClassUpgradeTitle = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "MixedUpgradeTitle":
                        MixedUpgradeTitle = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "SkillUnlockTitle":
                        SkillUnlockTitle = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "CharacterUpgradeTitle":
                        CharacterUpgradeTitle = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AutoGenSkillUpgradeTitle":
                        AutoGenSkillUpgradeTitle = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "JobUpgradeTitle":
                        JobUpgradeTitle = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AttackName":
                        AttackName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "DefenseName":
                        DefenseName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "MagicAttackName":
                        MagicAttackName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "MagicDefenseName":
                        MagicDefenseName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "MaxHpName":
                        MaxHpName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "MaxMpName":
                        MaxMpName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AttackSpdPctName":
                        AttackSpdPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AttackIntervalName":
                        AttackIntervalName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "PhysicsDmgPctName":
                        PhysicsDmgPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "PhysicsDefPctName":
                        PhysicsDefPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "MagicDmgPctName":
                        MagicDmgPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "MagicDefPctName":
                        MagicDefPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AllDmgPctName":
                        AllDmgPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AllDefPctName":
                        AllDefPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "CriticalPctName":
                        CriticalPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "CriticalBonusPctName":
                        CriticalBonusPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "CriticalPctDefName":
                        CriticalPctDefName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AccuratePctName":
                        AccuratePctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "DodgePctName":
                        DodgePctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "CauseHealPctName":
                        CauseHealPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "GetHealPctName":
                        GetHealPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "EffectAccuratePctName":
                        EffectAccuratePctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "EffectDefPctName":
                        EffectDefPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "MpRecoverRateName":
                        MpRecoverRateName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "LevelName":
                        LevelName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "StarName":
                        StarName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "TeamExperienceName":
                        TeamExperienceName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "TeamExpLevelName":
                        TeamExpLevelName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "ExpGainPctName":
                        ExpGainPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "TeamLuckyName":
                        TeamLuckyName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "TeamRefreshCountName":
                        TeamRefreshCountName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "LuckyUpOptionCountName":
                        LuckyUpOptionCountName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "LuckyUpMaxLevelName":
                        LuckyUpMaxLevelName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "SkillTypeNameOther":
                        SkillTypeNameNone = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "SkillTypeNameAttack":
                        SkillTypeNameAttack = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "SkillTypeNameFinal":
                        SkillTypeNameFinal = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "SkillTypeNamePassive":
                        SkillTypeNamePassive = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "SkillTypeNamePassiveSkill":
                        SkillTypeNamePassiveSkill = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "SkillTypeNameWorkSkill":
                        SkillTypeNameWorkSkill = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "NextWaveButtonText":
                        NextWaveButtonText = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "NextWaveButtonActiveKeyText":
                        NextWaveButtonActiveKeyText = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "DisplayRarityActiveKeyText":
                        DisplayRarityActiveKeyText = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "NextWaveBattleText":
                        NextWaveBattleText = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "WaveTipsText" :
                        WaveTipsText = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "StatPageRemainSelectCountText":
                        StatPageRemainSelectCountText = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "RefreshRemainCountText":
                        RefreshRemainCountText = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "RefreshButtonText":
                        RefreshButtonText = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "RefreshNoCountTips":
                        RefreshNoCountTips = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "DefalutItemTips":
                        DefalutItemTips = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "DefaultPropertyTips":
                        DefaultPropertyTips = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "DefaultSkillTips":
                        DefaultSkillTips = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "TeamGainName":
                        TeamGainName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "HiddenItemName":
                        HiddenItemName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AutoGenSkillUpgradeSuffix":
                        AutoGenSkillUpgradeSuffix = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    // ── 奇遇（Adventure）选项 / 结果（2026-09-23 由硬编码 languageId 迁入）──
                    case "AdventureOptionLifeRestore":
                        AdventureOptionLifeRestore = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AdventureOptionHpMax":
                        AdventureOptionHpMax = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AdventureOptionHpMaxNegative":
                        AdventureOptionHpMaxNegative = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AdventureOptionPositiveMulti":
                        AdventureOptionPositiveMulti = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AdventureOptionNegativeMulti":
                        AdventureOptionNegativeMulti = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AdventureOptionPositiveSingle":
                        AdventureOptionPositiveSingle = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AdventureOptionNegativeSingle":
                        AdventureOptionNegativeSingle = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AdventureResultLifeRestore":
                        AdventureResultLifeRestore = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AdventureResultHpMax":
                        AdventureResultHpMax = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AdventureResultHpMaxNegative":
                        AdventureResultHpMaxNegative = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AdventureResultLifeLoss":
                        AdventureResultLifeLoss = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    case "AdventureResultBbuf":
                        AdventureResultBbuf = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
                        break;
                    default:
                        // PMO 自动生成技能卡标题：Key = "AutoGenSkillName_{FsUnitPropertyType 枚举名}"
                        // （每个属性各配一个；未配的属性回退「属性名 + AutoGenSkillUpgradeSuffix」）
                        if (!string.IsNullOrEmpty(item.Key)
                            && item.Key.StartsWith("AutoGenSkillName_", StringComparison.Ordinal))
                        {
                            var propertyName = item.Key.Substring("AutoGenSkillName_".Length);
                            if (Enum.TryParse<FsUnitPropertyType>(propertyName, out var autoGenProperty))
                            {
                                SetAutoGenSkillName(autoGenProperty, DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value)));
                            }
                        }
                        break;
                }
            }
        }

    }
}
