using System;
using System.Linq;
using UnityEngine;
using Game.Hotfix;

namespace FrameSyncBattle
{
    // ========================================================================
    // 护甲相关枚举
    // ========================================================================

    /// <summary>
    /// 护甲类型
    /// </summary>
    public enum ArmorType
    {
        None = 0,       // 无
        Skill = 1,      // 来自技能
    }

    /// <summary>
    /// 护甲标签（位标志）
    /// 用于标识护甲的来源类型
    /// </summary>
    [Flags]
    public enum FsArmorInfoTag
    {
        None = 0,
        IsAtk = 1 << 0,        // 攻击技能附加护甲
        IsFinal = 1 << 1,      // 大招（怒气技能）护甲
        IsPassive = 1 << 2,    // 被动技能护甲
        IgnoreSource = 1 << 4,      // 忽略来源
    }

    /// <summary>
    /// 护甲结算步骤
    /// 定义护甲结算的各个阶段
    /// </summary>
    public enum FsArmorStep
    {
        Init = 1,           // 初始化
        Before = 10,        // 护甲结算前（事件触发）
        Calculate = 20,     // 护甲计算中（数值计算）
        After = 30,         // 护甲应用后（事件触发）
        Finish = 40,        // 护甲结算完成（事件触发）
    }

    // ========================================================================
    // FsArmorInfo 护甲信息类
    // ========================================================================

    /// <summary>
    /// 护甲信息类 - 用于存储和计算护甲相关数据
    /// 使用对象池模式管理实例
    /// </summary>
    public class FsArmorInfo : FsLinkableInfo
    {
        
        #region  LinkableInfo

        public override LinkableInfoType GetInfoType()
        {
            return LinkableInfoType.Armor;
        }

        public override FsUnitLogic GetTarget()
        {
            return Target;
        }

        override public FsUnitLogic GetSource()
        {
            return Source;
        }

        public override string GetSourceSkillId()
        {
            return Skill != null ? Skill.Key : null;
        }

        #endregion

        #region ========== 数据字段 ==========

        public SkillBase Skill;                 // 施加护甲的技能
        public FsUnitLogic Source;              // 护甲来源单位
        public FsUnitLogic Target;              // 护甲目标单位
        public int ArmorBaseValue;              // 护甲基础值（从 BaseValuePropType 计算得出）
        public int ExtraBaseValueAdd;           // 额外护甲主值增加
        public int ValuePct;                    // 护甲倍率 (1000 = 100%)
        public P10PropType BaseValuePropType;   // 护甲主值计算类型
        public int ExtraSelfDefense;            // 额外自身防御
        public int ExtraValuePct;               // 额外护甲倍率 (1000 = 100%)
        public int ValueAdd;                    // 护甲增加倍率 (1000 = 100%)
        public FsArmorInfoTag Tags;             // 类型标签
        public FsArmorStep ArmorStep;           // 当前结算步骤
        public int FinalArmor;                  // 最终护甲值

        #endregion

        #region ========== 数据接口 ==========

        /// <summary>
        /// 获取最终护甲值
        /// </summary>
        public int GetFinalArmor() => FinalArmor;

        /// <summary>
        /// 设置护甲结算步骤
        /// </summary>
        public void SetArmorStep(FsArmorStep step) => ArmorStep = step;

        /// <summary>
        /// 获取当前护甲结算步骤
        /// </summary>
        public FsArmorStep GetArmorStep() => ArmorStep;

        /// <summary>
        /// 检查是否包含指定标签
        /// </summary>
        public bool HasTags(FsArmorInfoTag target) => (Tags & target) > 0;

        /// <summary>
        /// 获取护甲信息的副本
        /// </summary>
        public FsArmorInfo GetCopy()
        {
            FsArmorInfo info = FsArmorInfo.Create();
            info.CopyFrom(this);
            return info;
        }

        /// <summary>
        /// 初始化所有字段
        /// </summary>
        public void Init()
        {
            Skill = null;
            Source = null;
            Target = null;
            ArmorBaseValue = 0;
            ValuePct = 0;
            ExtraSelfDefense = 0;
            ExtraValuePct = 0;
            ValueAdd = 0;
            Tags = FsArmorInfoTag.None;
            ArmorStep = FsArmorStep.Init;
            FinalArmor = 0;
        }

        /// <summary>
        /// 绑定技能并设置相应的标签
        /// 根据技能子类型自动设置 IsAtkArmor、IsFinalArmor 或 IsPassiveArmor 标签
        /// </summary>
        public FsArmorInfo BindSkill(SkillBase skill)
        {
            this.Skill = skill;
            // 清空技能相关标签
            this.Tags &= ~(FsArmorInfoTag.IsAtk | FsArmorInfoTag.IsPassive | FsArmorInfoTag.IsFinal);

            if (skill != null && skill.SkillParamData != null)
            {
                if (skill.IsPassive)
                {
                    this.Tags |= FsArmorInfoTag.IsPassive;
                }
                else if (skill.SkillType == P10BattleSkillType.Final)
                {
                    this.Tags |= FsArmorInfoTag.IsFinal;
                }
                else if (skill.SkillType == P10BattleSkillType.Attack)
                {
                    this.Tags |= FsArmorInfoTag.IsAtk;
                }
            }
            return this;
        }

        #endregion

        #region 创建/消除 ArmorInfo

        private FsArmorInfo()
        {
            Init();
        }

        public static FsArmorInfo Create()
        {
            var result = Pool.Allocate();
            result.Init();
            return result;
        }

        public static void Remove(FsArmorInfo info)
        {
            Pool.Recycle(info);
        }

        private static readonly FsArmorInfo Default = new FsArmorInfo();

        private void Reset()
        {
            ResetLink();
            CopyFrom(Default);
        }

        public void CopyFrom(FsArmorInfo target)
        {
            this.Skill = target.Skill;
            this.Source = target.Source;
            this.ReportOwner = target.ReportOwner;
            this.Target = target.Target;
            this.ArmorBaseValue = target.ArmorBaseValue;
            this.ExtraBaseValueAdd = target.ExtraBaseValueAdd;
            this.ValuePct = target.ValuePct;
            this.BaseValuePropType = target.BaseValuePropType;
            this.ExtraSelfDefense = target.ExtraSelfDefense;
            this.ExtraValuePct = target.ExtraValuePct;
            this.ValueAdd = target.ValueAdd;
            this.Tags = target.Tags;
            this.ArmorStep = target.ArmorStep;
            this.FinalArmor = target.FinalArmor;
        }

        #endregion

        #region Pool

        private static readonly Pool<FsArmorInfo> Pool = new SimplePool<FsArmorInfo>(FactoryMethod, ResetMethod);

        private static void ResetMethod(FsArmorInfo obj)
        {
            obj.Reset();
        }

        private static FsArmorInfo FactoryMethod()
        {
            return new FsArmorInfo();
        }

        #endregion

        #region 全局创建接口

        /// <summary>
        /// 创建护甲信息（失败返回空）
        /// </summary>
        public static FsArmorInfo CreateP10Armor(FsUnitLogic source, FsUnitLogic target, string p10ArmorConfig , FsLinkableInfo parentInfo = null)
        {
            var parseCfg =P10ConfigUtils.P10ParseConfig(p10ArmorConfig,P10ConfigUtils.P10ArmorConfigTag);

            if ( parseCfg == null || parseCfg.Length != 1)
            {
                FsDebug.LogError($"P10ArmorInfo Parse Error: " + p10ArmorConfig );
                return null;
            }
                
            var prr = P10ConfigUtils.Split2ConfigProperty(parseCfg[0]);

            var info = new FsArmorInfo
            {
                Source = source,
                Target = target,
                BaseValuePropType = (P10PropType) int.Parse(prr[0]),
                ValuePct = int.Parse(prr[1]),
                Tags = (FsArmorInfoTag)int.Parse(prr[2])
            };
            info.SetParentInfo(parentInfo);
            return info;
        }


        #endregion
    }


    public partial class FsBattleLogic{

        /// <summary>
        /// 处理护甲增加（新的工作流）
        /// </summary>
        public void ProcessArmor(FsArmorInfo info, FsCmd cmd, string armorModifierCfg = "", FsBuffCasterConfig buffCfg = default)
        {
            if (info.Target == null || info.Target.IsDead || info.Target.IsRemoved)
            {
                // 早退路径也回收 info，保证 info 生命周期完全由 ProcessArmor 管理（调用方不得再 Remove，避免池内重复引用）
                FsArmorInfo.Remove(info);
                return;
            }

            info.SetArmorStep(FsArmorStep.Init);

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"$>>>>>>>>>>>>【护甲结算-开始】技能{info.Skill?.Key} 来源{info.Source?.DisplayName??""} 目标{info.Target?.DisplayName}<<<<<<<<<<<<<$");
#endif

            // 初始计算基础护甲值
            if (info.Source != null)
            {
                info.ArmorBaseValue = P10Ext.CalculateBaseValue(this, info.Source, info.Target, info.BaseValuePropType , info.parentInfo);
            }

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"基础护甲值：{info.ArmorBaseValue}");
#endif

            // 如果有护甲修改配置，进行处理
            if (!string.IsNullOrEmpty(armorModifierCfg))
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"[护甲修改配置] {armorModifierCfg}");
#endif
                // TODO: 解析 armorModifierCfg 并修改护甲值
            }

#if UNITY_EDITOR
                FsBattleLogUnity.Log(this,$"<----------------------------【护甲结算 阶段A1】---------------------------->");
#endif
            // 护甲结算前事件
            info.SetArmorStep(FsArmorStep.Before);
            {
                var evt = GameEvent.Create<GE_AnyUnitArmorBefore>(cmd);
                evt.ArmorInfo = info;
                evt.RaiseToBattle(this);
                evt.Recycle();
            }

#if UNITY_EDITOR
                FsBattleLogUnity.Log(this,$"<----------------------------【护甲结算 阶段A2】---------------------------->");
#endif
            info.Source?.EquipmentSets?.ModifyArmor(info);
            // 护甲计算
            info.SetArmorStep(FsArmorStep.Calculate);
            
            var armor = (float)info.ArmorBaseValue;
        
            if ( info.BaseValuePropType == P10PropType.SelfDef)
            {
                armor += info.ExtraSelfDefense;
            }
#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"护甲主值：{info.ArmorBaseValue}");
#endif
            armor *= ( 1000f + info.ExtraBaseValueAdd) * 0.001f;

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"额外护甲主值系数：{info.ExtraBaseValueAdd} 修改后护甲主值：{armor}");
#endif

            armor *= (info.ValuePct + info.ExtraValuePct) * 0.001f;

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"护甲系数：{info.ValuePct + info.ExtraValuePct} 修改后护甲主值：{armor}");
#endif
            armor *= Mathf.Max(0.0f , 1000f + info.ValueAdd ) * 0.001f;

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"护甲增加值：{info.ValueAdd} 修改后护甲主值：{armor}");
#endif
            // 受疗(GetHealPct)影响护甲获得：仅正值护甲受目标受疗属性影响（负值削甲不变），
            // 与治疗结算口径一致（千分制：属性 GetHealPct 直接加到 1000 基准上）。
            if ( armor > 0f && info.Target != null )
            {
                var armorGainPct = 1000f + info.Target.Property.Get(FsUnitPropertyType.GetHealPct);
#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"受疗影响护甲：受疗系数 {armorGainPct}‰ 修改后护甲主值：{armor * Mathf.Max(0f, armorGainPct) * 0.001f}");
#endif
                armor *= Mathf.Max(0f, armorGainPct) * 0.001f;
            }
            // 护甲最小为 1（保留符号：削减护甲场景飘字显示 -N 不受影响，仅避免 0 值）
            var finalArmor = Mathf.FloorToInt( FsResearchModifier.Armor(info, armor) );
            // 英雄对决模式：获得护甲系数（仅正值护甲增加量 × 系数；负值削减护甲不受影响）
            if ( finalArmor > 0 && IsDuelMode )
                finalArmor = Mathf.FloorToInt( finalArmor * DuelHealArmorGainScale );
            info.FinalArmor = finalArmor == 0 ? ( armor < 0 ? -1 : 1 ) : finalArmor;

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"计算后最终护甲值：{info.FinalArmor}");
#endif

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"结算前目标护甲：{info.Target.ArmorCurrent}");
#endif
            // 施放 Buff（如果配置了）
            if (!buffCfg.IsNull())
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"<----------------------------【护甲Buff施放 {buffCfg}】技能{info.Skill?.Key} ---------------------------->");
#endif
                var buffInfo = P10Ext.CreateBuffCastInfo(this, info.Source, info.Target, buffCfg, info, info.Skill);
                if (buffInfo != null)
                {
                    ProcessBuff(buffInfo, cmd);
                }
            }

            // 应用护甲到目标
            var equipmentArmorBefore = info.Target.ArmorCurrent;
            info.Target.ReceiveArmor(info);
            info.Source?.EquipmentSets?.AfterArmor(info, equipmentArmorBefore);

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"结算后目标护甲：{info.Target.ArmorCurrent}");
#endif


#if UNITY_EDITOR
                FsBattleLogUnity.Log(this,$"<----------------------------【护甲结算 阶段A3】---------------------------->");
#endif
            // 护甲应用后事件
            info.SetArmorStep(FsArmorStep.After);
            {
                var evt = GameEvent.Create<GE_AnyUnitArmorAfter>(cmd);
                evt.ArmorInfo = info;
                evt.RaiseToBattle(this);
                evt.Recycle();
            }

#if UNITY_EDITOR
                FsBattleLogUnity.Log(this,$"<----------------------------【护甲结算 阶段A3】---------------------------->");
#endif
            // 护甲结算完成
            info.SetArmorStep(FsArmorStep.Finish);
            {
                var evt = GameEvent.Create<GE_AnyUnitArmorFinish>(cmd);
                evt.ArmorInfo = info;
                evt.RaiseToBattle(this);
                evt.Recycle();
            }

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"$>>>>>>>>>>>>【护甲结算-结束】技能{info.Skill?.Key} 来源{info.Source?.DisplayName??""} 目标{info.Target?.DisplayName}<<<<<<<<<<<<<<<<<<<<<<<<<<$");
#endif

            FsArmorInfo.Remove(info);
        }

    }

}
