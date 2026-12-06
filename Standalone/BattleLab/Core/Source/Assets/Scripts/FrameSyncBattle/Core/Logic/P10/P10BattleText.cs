// using Game.Hotfix;
// using UnityEngine;
//
// namespace FrameSyncBattle
// {
//     public class P10BattleText
//     {
//         #region 稀有度
//          public string RarityNameLv1;
//          public string RarityNameLv2;
//          public string RarityNameLv3;
//          public string RarityNameLv4;
//          public string RarityNameLv5;
//          public string RarityNameLv6;
//
//          public string GetRarityName( BattleRarity rarity)
//          {
//              switch (rarity)
//              {
//                  case BattleRarity.Common:
//                      return RarityNameLv1;
//                  case BattleRarity.Good:
//                      return RarityNameLv2;
//                  case BattleRarity.Rare:
//                      return RarityNameLv3;
//                  case BattleRarity.Epic:
//                      return RarityNameLv4;
//                  case BattleRarity.Legendary:
//                      return RarityNameLv5;
//                  case BattleRarity.Mythic:
//                      return RarityNameLv6;
//                  default:
//                      return string.Empty;
//              }
//          }
//
//         #endregion
//
//         #region 升级名字
//          public string UpgradeName;
//          public string SkillSelectionName;
//          public string StatusUpgradeName;
//          public string MiningName;
//          public string AdventureName;
//          public string DropItemName;
//
//          public string TicketBoxName;
//
//          public string GetUpgradeTypeName( BattleUpgradeType upgradeType)
//          {
//              switch (upgradeType)
//              {
//                  case BattleUpgradeType.SkillSelection:
//                      return SkillSelectionName;
//                  case BattleUpgradeType.StatusUpgrade:
//                      return StatusUpgradeName;
//                  case BattleUpgradeType.Mining:
//                      return MiningName;
//                  case BattleUpgradeType.Adventure:
//                      return AdventureName;
//                  case BattleUpgradeType.DropItem:
//                      return DropItemName;
//                 case BattleUpgradeType.TicketBox:
//                     return TicketBoxName;
//                  default:
//                      return string.Empty;
//              }
//          }
//
//         #endregion
//
//         #region 属性
//
//         public string AttackName;
//         public string DefenseName;
//         public string MagicAttackName;
//         public string MagicDefenseName;
//         public string MaxHpName;
//         public string MaxMpName;
//         public string AttackSpdPctName;
//         public string AttackIntervalName;
//         public string PhysicsDmgPctName;
//         public string PhysicsDefPctName;
//         public string MagicDmgPctName;
//         public string MagicDefPctName;
//         public string AllDmgPctName;
//         public string AllDefPctName;
//         public string CriticalPctName;
//         public string CriticalBonusPctName;
//         public string CriticalPctDefName;
//
//         public string AccuratePctName;
//         public string DodgePctName;
//         public string CauseHealPctName;
//         public string GetHealPctName;
//         public string EffectAccuratePctName;
//         public string EffectDefPctName;
//         public string MpRecoverRateName;
//         public string LevelName;
//
//         public string TeamExperienceName;
//         public string TeamExpLevelName;
//         public string TeamLuckyName;
//         public string StarName;
//
//
//
//         public string NextWaveButtonText = "搜索下一波";
//         public string BattleText = "迎战敌人";
//
//         public string GetPropertyNameByType( FsUnitPropertyType property )
//         {
//             switch (property)
//             {
//                 case FsUnitPropertyType.HpMax:
//                     return MaxHpName;
//                 case FsUnitPropertyType.MpMax:
//                     return MaxMpName;
//                 case FsUnitPropertyType.Attack:
//                     return AttackName;
//                 case FsUnitPropertyType.Defend:
//                     return DefenseName;
//                 case FsUnitPropertyType.MagicAttack:
//                     return MagicAttackName;
//                 case FsUnitPropertyType.MagicDefend:
//                     return MagicDefenseName;
//                 case FsUnitPropertyType.PhysicsDmgPct:
//                     return PhysicsDmgPctName;
//                 case FsUnitPropertyType.PhysicsDefPct:
//                     return PhysicsDefPctName;
//                 case FsUnitPropertyType.MagicDmgPct:
//                     return MagicDmgPctName;
//                 case FsUnitPropertyType.MagicDefPct:
//                     return MagicDefPctName;
//                 case FsUnitPropertyType.AllDmgPct:
//                     return AllDmgPctName;
//                 case FsUnitPropertyType.AllDefPct:
//                     return AllDefPctName;
//                 case FsUnitPropertyType.AttackSpdPct:
//                     return AttackSpdPctName;
//                 case FsUnitPropertyType.AttackInterval:
//                     return AttackIntervalName;
//                 case FsUnitPropertyType.CriticalPct:
//                     return CriticalPctName;
//                 case FsUnitPropertyType.CriticalBonusPct:
//                     return CriticalBonusPctName;
//                 case FsUnitPropertyType.CriticalPctDef:
//                     return CriticalPctDefName;
//                 case FsUnitPropertyType.AccuratePct:
//                     return AccuratePctName;
//                 case FsUnitPropertyType.DodgePct:
//                     return DodgePctName;
//                 case FsUnitPropertyType.CauseHealPct:
//                     return CauseHealPctName;
//                 case FsUnitPropertyType.GetHealPct:
//                     return GetHealPctName;
//                 case FsUnitPropertyType.EffectAccuratePct:
//                     return EffectAccuratePctName;
//                 case FsUnitPropertyType.EffectDefPct:
//                     return EffectDefPctName;
//                 case FsUnitPropertyType.MpRecoverRate:
//                     return MpRecoverRateName;
//                 case FsUnitPropertyType.Level:
//                     return LevelName;
//                 case FsUnitPropertyType.Star:
//                     return StarName;
//                 case FsUnitPropertyType.TeamExperience:
//                     return TeamExperienceName;
//                 case FsUnitPropertyType.TeamLevel:
//                     return TeamExpLevelName;
//                 case FsUnitPropertyType.TeamLucky:
//                     return TeamLuckyName;
//                 default:
//                     return string.Empty;
//             }
//         }
//
//         #endregion
//
//         #region 技能类型名称
//
//         public string SkillTypeNameNone;
//         public string SkillTypeNameAttack;
//         public string SkillTypeNameFinal;
//         public string SkillTypeNamePassive;
//         public string SkillTypeNamePassiveSkill;
//         public string SkillTypeNameWorkSkill;
//
//         public string GetSkillTypeName(P10BattleSkillType type)
//         {
//             switch (type)
//             {
//                 case P10BattleSkillType.None:
//                     return SkillTypeNameNone;
//                 case P10BattleSkillType.Attack:
//                     return SkillTypeNameAttack;
//                 case P10BattleSkillType.Final:
//                     return SkillTypeNameFinal;
//                 case P10BattleSkillType.Passive:
//                     return SkillTypeNamePassive;
//                 case P10BattleSkillType.PassiveSkill:
//                     return SkillTypeNamePassiveSkill;
//                 case P10BattleSkillType.WorkSkill:
//                     return SkillTypeNameWorkSkill;
//                 default:
//                     return string.Empty;
//             }
//         }
//
//         #endregion
//
//
//         public void UpdateText( DRP10BattleText[] settings)
//         {
//             foreach (var item in settings)
//             {
//                 switch (item.Key)
//                 {
//                     case "RarityNameLv1":
//                         RarityNameLv1 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "RarityNameLv2":
//                         RarityNameLv2 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "RarityNameLv3":
//                         RarityNameLv3 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "RarityNameLv4":
//                         RarityNameLv4 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "RarityNameLv5":
//                         RarityNameLv5 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "RarityNameLv6":
//                         RarityNameLv6 = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "UpgradeName":
//                         UpgradeName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "SkillSelectionName":
//                         SkillSelectionName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "StatusUpgradeName":
//                         StatusUpgradeName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "MiningName":
//                         MiningName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "AdventureName":
//                         AdventureName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "DropItemName":
//                         DropItemName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "TicketBoxName":
//                         TicketBoxName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "AttackName":
//                         AttackName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "DefenseName":
//                         DefenseName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "MagicAttackName":
//                         MagicAttackName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "MagicDefenseName":
//                         MagicDefenseName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "MaxHpName":
//                         MaxHpName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "MaxMpName":
//                         MaxMpName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "AttackSpdPctName":
//                         AttackSpdPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "AttackIntervalName":
//                         AttackIntervalName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "PhysicsDmgPctName":
//                         PhysicsDmgPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "PhysicsDefPctName":
//                         PhysicsDefPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "MagicDmgPctName":
//                         MagicDmgPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "MagicDefPctName":
//                         MagicDefPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "AllDmgPctName":
//                         AllDmgPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "AllDefPctName":
//                         AllDefPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "CriticalPctName":
//                         CriticalPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "CriticalBonusPctName":
//                         CriticalBonusPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "CriticalPctDefName":
//                         CriticalPctDefName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "AccuratePctName":
//                         AccuratePctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "DodgePctName":
//                         DodgePctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "CauseHealPctName":
//                         CauseHealPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "GetHealPctName":
//                         GetHealPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "EffectAccuratePctName":
//                         EffectAccuratePctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "EffectDefPctName":
//                         EffectDefPctName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "MpRecoverRateName":
//                         MpRecoverRateName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "LevelName":
//                         LevelName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "StarName":
//                         StarName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "TeamExperienceName":
//                         TeamExperienceName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "TeamExpLevelName":
//                         TeamExpLevelName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "TeamLuckyName":
//                         TeamLuckyName = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "SkillTypeNameOther":
//                         SkillTypeNameNone = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "SkillTypeNameAttack":
//                         SkillTypeNameAttack = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "SkillTypeNameFinal":
//                         SkillTypeNameFinal = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "SkillTypeNamePassive":
//                         SkillTypeNamePassive = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "SkillTypeNamePassiveSkill":
//                         SkillTypeNamePassiveSkill = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                     case "SkillTypeNameWorkSkill":
//                         SkillTypeNameWorkSkill = DataUtility.GetCfg.LanguageData.GetStr(long.Parse(item.Value));
//                         break;
//                 }
//             }
//         }
//
//     }
// }
