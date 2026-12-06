using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using System.Text.RegularExpressions;
using System;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10Ext 分块（partial）：技能数值获取：CalculateBaseValue，按属性类型、技能参数与上下文求战斗内取值。
    /// 由 P10Ext.cs 按功能区拆分而来（原行 570 - 690），代码内容未做改动。
    /// </summary>
    public static partial class P10Ext
    {
        #region 技能数值获取
        static public int CalculateBaseValue(FsBattleLogic battle, FsUnitLogic Source, FsUnitLogic Target , P10PropType propType , FsLinkableInfo parentInfo )
        {
            int baseValue = 0;
            //按文档上来看 只有类型1才有计算防御 其他流程貌似没看到?
            switch (propType)
            {
                case P10PropType.SelfAttack:
                    if ( Source != null )
                        baseValue = Source.Property.Get(FsUnitPropertyType.Attack);
                    else
                        baseValue = 0;
                    break;
                case P10PropType.SelfDef:
                    if ( Source != null )
                        baseValue = Source.Property.Get(FsUnitPropertyType.Defend);
                    else
                        baseValue = 0;
                    break;
                case P10PropType.SelfMagicAttack:
                    if ( Source != null )
                        baseValue = Source.Property.Get(FsUnitPropertyType.MagicAttack);
                    else
                        baseValue = 0;
                    break;
                case P10PropType.SelfMagicDef:
                    if ( Source != null )
                        baseValue = Source.Property.Get(FsUnitPropertyType.MagicDefend);
                    else
                        baseValue = 0;
                    break;
                case P10PropType.SelfMpMax:
                    if ( Source != null )
                        baseValue = Source.MpMax;
                    else
                        baseValue = 0;
                    break;
                case P10PropType.SelfHpMax:
                    if ( Source != null )
                        baseValue = Source.HpMax;
                    else
                        baseValue = 0;
                    break;
                case P10PropType.SelfHpCurrent:
                    if ( Source != null )
                        baseValue = Source.HpCurrent;
                    else
                        baseValue = 0;
                    break;
                case P10PropType.SelfArmor:
                    // 自身当前护甲（挡墙护甲）：与 X=40004 判定用的 ArmorCurrent 同源，按结算时点取值
                    if ( Source != null )
                        baseValue = Source.ArmorCurrent;
                    else
                        baseValue = 0;
                    break;
                case P10PropType.SelfArmorMax:
                    {
                        // 自身护甲上限 = HpMax × 护甲上限系数(千分制)，口径同 FsBattleGlobalDynamicService.ApplyArmorCap
                        if ( Source == null )
                        {
                            baseValue = 0;
                            break;
                        }
                        int armorMaxPct = battle != null && battle.GlobalDynamicService != null
                            ? battle.GlobalDynamicService.GetArmorMaxPct()
                            : FsBattleGlobalDynamicService.DefaultArmorMaxPct;
                        baseValue = (int)( (long)Source.HpMax * armorMaxPct / 1000L );
                        break;
                    }
                case P10PropType.TargetHpMax:
                    if ( Target != null )
                        baseValue = Target.HpMax;
                    else
                        baseValue = 0;
                    break;
                case P10PropType.TargetHp:
                    if ( Target != null )
                        baseValue = Target.HpCurrent;
                    else
                        baseValue = 0;
                    break;
                case P10PropType.FixedValue:
                    // 固定值，返回 1 作为基础值，然后通过 VarPct 进行缩放
                    baseValue = 1000;
                    break;
                case P10PropType.TargetOpponentPhysicsLevel:
                    {
                        List<FsUnitLogic> units = new List<FsUnitLogic>();
                        battle.EntityService.CollectUnitsWithDifferentTeam(units, Target);
                        int maxLevel = 1;
                        foreach (var unit in units)
                        {
                            {
                                maxLevel = Mathf.Max(maxLevel, unit.Property.Get(FsUnitPropertyType.Level));
                            }
                        }
                        baseValue = maxLevel;
                        break;
                    }
                case P10PropType.TeamMagicAtk:
                    // 口径与系统参数 X=1012（TeamMagicAttack）共用同一实现，避免两处漂移
                    baseValue = GetTeamMagicAtk(battle, Source);
                    break;
                case P10PropType.TeamAtk:
                    {
                        if ( Source == null )
                            break;
                        List<FsUnitLogic> teamUnits = new List<FsUnitLogic>();
                        battle.EntityService.CollectUnits(teamUnits, (battle, u) => u.EntityType == FsEntityType.Unit && u.TeamID == Source.TeamID && u.IsLive());
                        int teamAtk = 0;
                        foreach (var u in teamUnits)
                        {
                            teamAtk += u.Property.Get(FsUnitPropertyType.Attack);
                        }
                        baseValue = teamAtk;
                        break;
                    }
                case P10PropType.TargetBadEffectCount:
                    // 目标负面效果数量（与系统参数 X=1004 BadEffectCount 同源：同一个 GetBadEffectCount）；
                    // Target 为空返回 0。供 [MPU] 按 debuff 数量缩放回能等使用。
                    baseValue = Target?.GetBadEffectCount(battle) ?? 0;
                    break;
                case P10PropType.TargetBadEffectKindCount:
                    // 目标负面效果【种类数】（与系统参数 X=1019 BadEffectKindCount 同源：同一个 GetBadEffectKindCount）；
                    // 同种不同来源/不同等级/普通·强化变体只算 1 种，层数忽略；Target 为空返回 0。供 [MPU] 按负面种类回能等使用。
                    baseValue = Target?.GetBadEffectKindCount(battle) ?? 0;
                    break;
                case P10PropType.ParentTargetBadEffectCount:
                    // 父级伤害事件的被击目标负面效果【实例数】：口径与 TargetBadEffectCount(104) 完全同源
                    // （同一个 GetBadEffectCount），对象取 parentInfo（触发本次事件的 FsDamageInfo）的 Target，
                    // 而不是技能选择器选出的 Target。用于 [MPU] 这类「效果落在自己身上、数值按被打敌人负面数」的配置；
                    // 非伤害父级 / 父级为空返回 0（见 REQ_blue_技能修正_engine §1）。
                    if ( parentInfo == null || parentInfo.GetInfoType() != LinkableInfoType.Damage )
                        break;
                    baseValue = ( parentInfo as FsDamageInfo )?.Target?.GetBadEffectCount(battle) ?? 0;
                    break;
                case P10PropType.TeamLevel:
                    {
                        // 团队等级 = 来源所属队伍中所有存活单位的等级之和（口径与主值类型 TeamAtk=103 同族，仅把攻击换成 Level）。
                        // 注意：与 FsUnitPropertyType.TeamLevel(=81，团队升级等级) 不是一回事，本处按"存活单位等级求和"取。
                        if ( Source == null || battle == null )
                            break;
                        List<FsUnitLogic> teamUnits = new List<FsUnitLogic>();
                        battle.EntityService.CollectUnits(teamUnits, (battle, u) => u.EntityType == FsEntityType.Unit && u.TeamID == Source.TeamID && u.IsLive());
                        int teamLevel = 0;
                        foreach (var u in teamUnits)
                        {
                            teamLevel += u.Property.Get(FsUnitPropertyType.Level);
                        }
                        baseValue = teamLevel;
                        break;
                    }
                case P10PropType.TeamHpMaxSum:
                    {
                        // 我方存活单位最大生命值之和（口径与 TeamAtk=103 / TeamLevel=112 同族，仅累加字段换成 HpMax）。
                        // 只统计 EntityType==Unit 的存活单位（排除队伍虚拟宿主）；Source 为空 / battle 为空返回 0；
                        // 用 long 做中间量，避免多单位 int.Max 累加溢出。
                        if ( Source == null || battle == null )
                            break;
                        List<FsUnitLogic> teamUnits = new List<FsUnitLogic>();
                        battle.EntityService.CollectUnits(teamUnits, (battle, u) => u.EntityType == FsEntityType.Unit && u.TeamID == Source.TeamID && u.IsLive());
                        long teamHpMax = 0;
                        foreach (var u in teamUnits)
                        {
                            teamHpMax += u.HpMax;
                        }
                        baseValue = (int)Mathf.Min( teamHpMax , int.MaxValue );
                        break;
                    }
                case P10PropType.ParentDamgeCount:
                {
                    if ( parentInfo == null || parentInfo.GetInfoType() != LinkableInfoType.Damage )
                        return 0;
                    return ( parentInfo as FsDamageInfo).GetHitDamageCount();
                }
                default:
                    break;
            }

            // 英雄对决模式：以生命值/生命派生的主值同比缩放。
            // 生命上限已 × DuelHpScale，这里主值 ÷ DuelHpScale —— 百分比生命类伤害/治疗/护甲的
            // 绝对数值与原模式保持一致（例：回 5% 最大生命 → 5% × (5×Hp / 5) = 原 5% × Hp）。
            if ( baseValue > 0 && battle != null && IsHpDerivedPropType( propType ) )
            {
                float duelScale = battle.DuelHpScale;
                if ( duelScale > 0f && !Mathf.Approximately( duelScale , 1f ) )
                    baseValue = Mathf.Max( 1 , Mathf.RoundToInt( baseValue / duelScale ) );
            }

            return baseValue;
        }

        /// <summary>
        /// 该主值类型是否以生命值为基数（英雄对决模式下需按 <see cref="FsBattleLogic.DuelHpScale"/> 同比缩放）。
        /// 含护甲上限（HpMax × 护甲上限千分比派生）。
        /// </summary>
        static bool IsHpDerivedPropType( P10PropType propType )
        {
            switch ( propType )
            {
                case P10PropType.SelfHpMax:
                case P10PropType.SelfHpCurrent:
                case P10PropType.TargetHpMax:
                case P10PropType.TargetHp:
                case P10PropType.SelfArmorMax:
                case P10PropType.TeamHpMaxSum:
                    return true;
                default:
                    return false;
            }
        }

        #endregion 
    }
}
