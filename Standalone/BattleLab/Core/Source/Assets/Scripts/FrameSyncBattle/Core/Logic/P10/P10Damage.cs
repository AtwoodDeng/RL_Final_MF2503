using System;
using System.Collections.Generic;

namespace FrameSyncBattle
{
    
    public class P10DamageProp
    {
        /**伤害计算类型*/
        // public P10DamagePropType VarType;
        public P10PropType PropType;
        /**伤害计算倍率 100%=1000*/
        public int VarPct;
        /**伤害次数*/
        public int DmgCnt;
        /**伤害类型*/
        public FsDamageType DamageType;
        /**伤害标签*/
        public FsDamageInfoTag Tags;

        private static readonly Dictionary<string, P10DamageProp> Cache = new();
        
        public static P10DamageProp Parse(string p10CfgString)
        {
            //string 可以缓存 防止一直创建
            if (Cache.TryGetValue(p10CfgString, out var cfg) == false)
            {
                cfg = new P10DamageProp();
                var cfgData = P10ConfigUtils.P10ParseConfig(p10CfgString,P10ConfigUtils.P10DamageConfigTag);
                
                if ( cfgData == null || !(cfgData.Length == 1) )
                {
                    FsDebug.LogError($"P10DamageProp Parse Error: {p10CfgString}");
                    return cfg;
                }
                
                {

                    var prr = P10ConfigUtils.Split2ConfigProperty(cfgData[0]);

                    if ( prr.Length != 5 )
                    {
                        FsDebug.LogError($"P10DamageProp Parse Error: {p10CfgString}");
                        return cfg;
                    }
                    cfg.PropType = (P10PropType) int.Parse(prr[0]);
                    cfg.VarPct = int.Parse(prr[1]);
                    cfg.DmgCnt = int.Parse(prr[2]);
                    cfg.DamageType = (FsDamageType) int.Parse(prr[3]);
                    cfg.Tags = (FsDamageInfoTag) int.Parse(prr[4]);
                }

                //cache
                Cache.Add(p10CfgString,cfg);
            }
            return cfg;
        }

        public override string ToString()
        {
            return $"P10DamageProp: {PropType} {VarPct} {DmgCnt} {DamageType}";
        }
    }


    public enum P10PropType
    {
        /**不进行伤害*/
        None = 0,
        /**自身攻击*/
        SelfAttack = 1,
        /**自身防御*/
        SelfDef = 2,
        /**自身最大血量*/
        SelfHpMax = 3,
        /**自身当前血量*/
        SelfHpCurrent = 4,
        /**目标最大血量*/
        TargetHpMax = 5,
        /**目标当前血量*/
        TargetHp = 6,
        /**自身魔法攻击*/
        SelfMagicAttack = 7,
        /**自身魔法防御*/
        SelfMagicDef = 8,
        /**自身最大能量(MP)*/
        SelfMpMax = 9,
        /**固定值*/
        FixedValue = 10,
        /**自身当前护甲（挡墙护甲）：取施法者自身 ArmorCurrent，与触发器/系统参数 X=40004 判定同源*/
        SelfArmor = 12,
        /**自身护甲上限：HpMax × 护甲上限系数(千分制)，口径同 FsBattleGlobalDynamicService.ApplyArmorCap*/
        SelfArmorMax = 13,
        // 目标对方单位最高等级
        TargetOpponentPhysicsLevel = 101,
        // 全队魔法攻击力（我方全体存活单位魔攻之和）
        TeamMagicAtk = 102,
        // 全队物理攻击力（我方全体存活单位攻击之和）
        TeamAtk = 103,
        /**目标负面效果数量：取 Target.GetBadEffectCount(battle)（与系统参数 X=1004 BadEffectCount 同源口径），供 [MPU] 按 debuff 数量缩放等使用*/
        TargetBadEffectCount = 104,
        /**目标负面效果【种类数】：取 Target.GetBadEffectKindCount(battle)（与系统参数 X=1019 BadEffectKindCount 同源口径）。
         * 按种类去重：同种不同来源/不同等级/普通·强化变体只算 1 种，层数忽略。供 [MPU] 按负面种类回能等使用；实例数仍用 104。*/
        TargetBadEffectKindCount = 105,
        /**父级事件目标的负面效果数量：取 parentInfo.GetTarget().GetBadEffectCount(battle)，
         * 口径与 104 完全同源（同一个 GetBadEffectCount），只是取值对象换成**父级事件的目标**，
         * 而不是技能选择器选出的目标。
         * 解决「效果落在自己身上、数值却要按被打敌人的负面数成长」的冲突：
         * 例如 [MPU] 普攻回能必须让 ActionTargetSelector=[TAR]{4}(自己) 才能给自己回蓝，
         * 但主值要用 104 时取的是 {TAR} 目标(=自己) 的负面数，恒为 0；改用 106 即按父级伤害事件的目标取。*/
        ParentTargetBadEffectCount = 106,
        ParentDamgeCount = 111,
        /**团队等级：来源所属队伍中**所有存活单位**的等级之和（口径与主值类型 TeamAtk=103 同族，仅把攻击换成 Level；Source 为空返回 0）。
         * 注意与 FsUnitPropertyType.TeamLevel(=81，团队升级等级/GlobalDynamicService.GetLevel()) 不是一回事。*/
        TeamLevel = 112,
        /**我方存活单位最大生命值之和：来源所属队伍中**所有存活单位**（仅 EntityType==Unit，不含队伍虚拟宿主）的 HpMax 之和。
         * 口径与 TeamAtk=103 / TeamLevel=112 同族，仅累加字段换成 HpMax；Source 为空 / battle 为空返回 0。
         * 英雄对决模式按 DuelHpScale 缩放（见 P10Ext.IsHpDerivedPropType）；不纳入 TargetHpDmgCapRatio 上限。*/
        TeamHpMaxSum = 113,
    }
    

    
    // [Obsolete("P10DamagePropType 已被弃用，请使用 P10PropType")]
    // public enum P10DamagePropType
    // {
    //     /**自身攻击*/
    //     SelfAttack = 1,
    //     /**自身血量*/
    //     SelfHpMax=2,
    //     /**目标当前血量*/
    //     TargetHp=3,
    //     /**目标最大生命值*/
    //     TargetHpMax=4,
    //     /**自身防御力*/
    //     SelfDef=5,
    //     // 我方物理角色最高等级
    //     TargetOpponentPhysicsLevel = 101,
    // }
    
    // public class P10DamageProxy : IFsDamageProxy
    // {
    //     #region 配置
    //     /**
    //      * 计算类型
    //      * 1攻击	
    //      * 2自身血量上限
    //      * 3目标当前血量
    //      * 4目标血量上限
    //      * 5自身防御
    //     */
    //     public P10PropType VarType;
    //     /**系数倍率 100%=1000*/
    //     public int VarPct;
    //     #endregion
    //     private P10DamageProxy(){}
        
    //     // public static P10DamageProxy Create(P10PropType type, int pct)
    //     // {
    //     //     P10DamageProxy p = new P10DamageProxy();
    //     //     p.VarType = type;
    //     //     p.VarPct = pct;
    //     //     return p;
    //     // }

    //     // public void Calculate(FsBattleLogic battle, ref FsDamageInfo info)
    //     // {
    //     //     //按文档上来看 只有类型1才有计算防御 其他流程貌似没看到?
    //     //     switch (VarType)
    //     //     {
    //     //         case P10DamagePropType.SelfAttack:
    //     //             info.DamageBase = info.Source.Property.Get(FsUnitPropertyType.Attack);
    //     //             // value = (int) (value * VarPct/1000f);
    //     //             break;
    //     //         case P10DamagePropType.SelfHpMax:
    //     //             info.DamageBase = info.Source.HpMax;
    //     //             break;
    //     //         case P10DamagePropType.TargetHp:
    //     //             info.DamageBase = info.Target.HpCurrent;
    //     //             break;
    //     //         case P10DamagePropType.TargetHpMax:
    //     //             info.DamageBase = info.Target.HpMax;
    //     //             break;
    //     //         case P10DamagePropType.SelfDef:
    //     //             info.DamageBase = info.Source.Property.Get(FsUnitPropertyType.Defend);
    //     //             break;
    //     //         case P10DamagePropType.TargetOpponentPhysicsLevel:
    //     //             {
    //     //                 List<FsUnitLogic> units = new List<FsUnitLogic>();
    //     //                 battle.EntityService.CollectUnitsWithDifferentTeam(units, info.Target);
    //     //                 int maxLevel = 1;
    //     //                 foreach (var unit in units)
    //     //                 {
    //     //                     {
    //     //                         maxLevel = Math.Max(maxLevel, unit.Property.Get(FsUnitPropertyType.Level));
    //     //                     }
    //     //                 }
    //     //                 info.DamageBase = maxLevel;
    //     //                 break;
    //     //             }
    //     //         default:
    //     //             throw new ArgumentOutOfRangeException();
    //     //     }

    //     //     info.ValuePct = VarPct*0.001f;
    //     // }
    // }
}