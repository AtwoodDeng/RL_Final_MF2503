using System;
using UnityEngine;
using Game.Hotfix;

namespace FrameSyncBattle
{
    public enum MpUseType
    {
        None = 0,
        // 使用技能消费法力
        UseForSkillCost = 1,
        // 因为buff消耗法力
        UseByBuff = 2,
        // 使用技能恢复法力
        RecoverFromSkillResume = 11,
        // 因为技能效果恢复法力
        RecoverFromSkillEffect = 12,
        // 因为击杀恢复法力
        RecoverFromKill = 13,
        // 因为受伤恢复法力
        RecoverFromDamage = 14,
    }

    public enum MPUseStep
    {
        None = 0,
        Init = 1,
        /// <summary>
        /// 法力使用前
        /// </summary>
        Before = 2,
        
        /// <summary>
        /// 计算阶段
        /// </summary>
        Calculate = 3,
        /// <summary>
        /// 法力使用后
        /// </summary>
        After = 4,

    }

    /// <summary>
    /// 法力使用标签（位标志）
    /// 用于标识法力使用的来源类型
    /// </summary>
    [Flags]
    public enum FsMPUseInfoTag
    {
        None = 0,
        IsAtk = 1 << 0,        // 攻击技能消耗法力
        IsFinal = 1 << 1,      // 大招（怒气技能）消耗法力
        IsPassive = 1 << 2,    // 被动技能消耗法力
        IgnoreSource = 1 << 4,      // 忽略来源
    }

    public class FsMpUseInfo : FsLinkableInfo
    {

        #region  LinkableInfo
        public override LinkableInfoType GetInfoType()
        {
            return LinkableInfoType.MpUse;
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
            // 父链检查可能遇到无技能来源的 MP 变化，null 安全。
            return Skill != null ? Skill.Key : null;
        }

        #endregion

        #region 数据字段

        // 法力使用类型
        public MpUseType Type { get; set; } = MpUseType.None;

        // 恢复法力的技能
        public SkillBase Skill;

        // 恢复来源
        public FsUnitLogic Source;

        // 恢复目标
        public FsUnitLogic Target;

        public MPUseStep Step { get; set; } = MPUseStep.None;

        public int Mp { get; set; } = 0;

        public int baseValue = 0;
        public P10PropType BaseValuePropType;

        public int ValuePct = 0;

        public int ExtraValueAdd = 0 ;

        public int ExtraValueAddPct = 0 ;
        public int finalMp = 0  ;
        public int ExtraMpRecoverRate;

        public FsMPUseInfoTag Tags { get; set; } = FsMPUseInfoTag.None;

        #endregion

        #region 数据接口

        /// <summary>
        /// 获取法力变化值
        /// </summary>
        public int GetMpChange()
        {
            if (Type == MpUseType.UseForSkillCost || Type == MpUseType.UseByBuff)
            {
                return -finalMp;
            }
            else
            {
                return finalMp;
            }
        }

        /// <summary>
        /// 设置法力使用步骤
        /// </summary>
        public void SetStep(MPUseStep step) => Step = step;

        /// <summary>
        /// 获取当前法力使用步骤
        /// </summary>
        public MPUseStep GetStep() => Step;

        /// <summary>
        /// 初始化所有字段
        /// </summary>
        public void Init()
        {
            Type = MpUseType.None;
            Skill = null;
            Source = null;
            Target = null;
            Step = MPUseStep.None;
            Mp = 0;
            ExtraValueAdd = 0;
            ExtraValueAddPct = 0;
            finalMp = 0;
            ExtraMpRecoverRate = 0;
        }

        #endregion

        #region 技能绑定
        
        public FsMpUseInfo BindSkill(SkillBase skill)
        {
            this.Skill = skill;
            // 清空前三位的Tag (IsPassiveSkill, IsSkillAttack, IsFinalSkill)
            this.Tags &= ~(FsMPUseInfoTag.IsPassive | FsMPUseInfoTag.IsAtk | FsMPUseInfoTag.IsFinal);
            if (skill != null && skill.SkillParamData != null)
            {
                if (skill.IsFinalSkill)
                {
                    this.Tags |= FsMPUseInfoTag.IsFinal;
                }
                else if (skill.SkillType == P10BattleSkillType.Attack)
                {
                    // 普通攻击，保持兼容
                    this.Tags |= FsMPUseInfoTag.IsAtk;
                }
                else if ( skill.IsPassive )
                {
                    // 被动技能
                    this.Tags |= FsMPUseInfoTag.IsPassive;
                }
                else
                {
                    // 其他技能类型，标记为技能攻击
                    this.Tags |= FsMPUseInfoTag.IsAtk;
                }
            }
            return this;

        }

        #endregion

        #region 创建/回收

        private FsMpUseInfo()
        {
            Init();
        }

        public static FsMpUseInfo Create()
        {
            var result = Pool.Allocate();
            result.Init();
            return result;
        }
        public static FsMpUseInfo Create(MpUseType type,  SkillBase skill, int MP, FsUnitLogic source, FsUnitLogic target, FsLinkableInfo parentInfo = null)
        {
            var info = Create();
            info.Type = type;
            info.Skill = skill;
            info.BaseValuePropType = P10PropType.FixedValue;
            info.ValuePct = MP;
            info.Source = source;
            info.Target = target;
            info.SetParentInfo(parentInfo);
            return info;
        }
        
        public static FsMpUseInfo CreateSkillMPUse( SkillBase skill, FsUnitLogic source, FsUnitLogic target, string mpConfig, FsLinkableInfo parentInfo = null)
        {
            var parseCfg =P10ConfigUtils.P10ParseConfig(mpConfig,P10ConfigUtils.P10MPUseConfigTag);

            if ( parseCfg == null || parseCfg.Length != 1)
            {
                FsDebug.LogError($"P10MpUseInfo Parse Error: " + mpConfig );
                return null;
            }
                
            var prr = P10ConfigUtils.Split2ConfigProperty(parseCfg[0]);

            var info = Create();
            info.Type = MpUseType.RecoverFromSkillEffect;
            info.Skill = skill;
            info.BaseValuePropType = (P10PropType) int.Parse(prr[0]);
            info.ValuePct = int.Parse(prr[1]);
            info.Tags = (FsMPUseInfoTag) int.Parse(prr[2]);
            info.Source = source;
            info.Target = target;
            info.SetParentInfo(parentInfo);
            return info;
        }

        public static void Remove(FsMpUseInfo info)
        {
            Pool.Recycle(info);
        }

        private static readonly FsMpUseInfo Default = new FsMpUseInfo();

        private void Reset()
        {
            ResetLink();
            CopyFrom(Default);
        }

        public void CopyFrom(FsMpUseInfo target)
        {
            this.Type = target.Type;
            this.Skill = target.Skill;
            this.Source = target.Source;
            this.ReportOwner = target.ReportOwner;
            this.Target = target.Target;
            this.Step = target.Step;
            this.Mp = target.Mp;
            this.baseValue = target.baseValue;
            this.BaseValuePropType = target.BaseValuePropType;
            this.ValuePct = target.ValuePct;
            this.ExtraValueAdd = target.ExtraValueAdd;
            this.ExtraValueAddPct = target.ExtraValueAddPct;
            this.finalMp = target.finalMp;
            this.ExtraMpRecoverRate = target.ExtraMpRecoverRate;
            this.Tags = target.Tags;
        }

        public FsMpUseInfo GetCopy()
        {
            var copy = Create();
            copy.CopyFrom(this);
            return copy;
        }

        #endregion

        #region Pool

        private static readonly Pool<FsMpUseInfo> Pool = new SimplePool<FsMpUseInfo>(FactoryMethod, ResetMethod);

        private static void ResetMethod(FsMpUseInfo obj)
        {
            obj.Reset();
        }

        private static FsMpUseInfo FactoryMethod()
        {
            return new FsMpUseInfo();
        }

        #endregion
    }


    public partial class FsBattleLogic
    {
        public void ProcessMpUse( FsMpUseInfo info , FsCmd cmd , FsBuffCasterConfig buffCfg = default)
        {
            if ( info.Target == null || info.Target.IsDead || info.Target.IsRemoved )
            {
                // 早退路径也回收 info，保证 info 生命周期完全由 ProcessMpUse 管理（调用方不得再 Remove，避免池内重复引用）
                FsMpUseInfo.Remove(info);
                return;
            }

#if UNITY_EDITOR
                FsBattleLogUnity.Log(this,$"【法力使用】开始处理法力使用, 目标{info.Target.DisplayName} 技能{info.Skill?.Key} 类型{info.Type}");
#endif

#if UNITY_EDITOR
                FsBattleLogUnity.Log(this,$"<----------------------------【法力使用 阶段M1】---------------------------->");
#endif
            info.Step = MPUseStep.Before;
            var mpBeforeEvt = GameEvent.Create<GE_AnyUnitMpUseBefore>(cmd);
            mpBeforeEvt.MpUseInfo = info;
            mpBeforeEvt.RaiseToBattle(this);
            mpBeforeEvt.Recycle();

#if UNITY_EDITOR
                FsBattleLogUnity.Log(this,$"<----------------------------【法力使用 阶段M2】---------------------------->");
#endif 
            info.Step = MPUseStep.Calculate;
            // 计算Mp使用

            // 初始计算MP回复
            if (info.Source != null)
            {
                info.baseValue = P10Ext.CalculateBaseValue(this, info.Source, info.Target, info.BaseValuePropType , info.parentInfo );
                info.Mp = Mathf.FloorToInt( 1.0f * Mathf.Max( 0 , info.baseValue ) * info.ValuePct * 0.001f);
            }
#if UNITY_EDITOR
            FsBattleLogUnity.Log(this,$"【计算法力恢复值】");
            FsBattleLogUnity.Log(this,$"法力主值{info.baseValue} 系数 {info.ValuePct} 基础恢复值 {info.Mp}");
#endif
            var mp = (float)(info.Mp + info.ExtraValueAdd);

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this,$"法力恢复额外主值{info.ExtraValueAdd} 结算后法力恢复值{mp}");
#endif   
            mp *= Mathf.Max( 0.0f, 1.0f + info.ExtraValueAddPct * 0.001f );
            
#if UNITY_EDITOR
            FsBattleLogUnity.Log(this,$"法力恢复额外系数{info.ExtraValueAddPct} 结算后法力恢复值{mp}");
#endif   
            info.finalMp = Mathf.RoundToInt(mp);

            // 怒气恢复效率只影响恢复，不影响技能或Buff消耗
            if (info.Type != MpUseType.UseForSkillCost && info.Type != MpUseType.UseByBuff)
            {
                int mpRecoverRate = info.Target.Property.Get(FsUnitPropertyType.MpRecoverRate) + info.ExtraMpRecoverRate;
                info.finalMp = Mathf.RoundToInt(info.finalMp * (1000 + mpRecoverRate) * 0.001f);
            }

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this,$"总法力恢复值为 {info.GetMpChange() }");
            FsBattleLogUnity.Log(this,$"结算前目标({info.Target.DisplayName})法力值 {info.Target.MpCurrent}");
#endif
            // 施放 Buff（如果配置了）
            if (!buffCfg.IsNull())
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"<----------------------------【MP Buff施放 {buffCfg}】技能{info.Skill?.Key} ---------------------------->");
#endif
                var buffInfo = P10Ext.CreateBuffCastInfo(this, info.Source, info.Target, buffCfg, info, info.Skill);
                if (buffInfo != null)
                {
                    ProcessBuff(buffInfo, cmd);
                }
            }

            info.Target.ReceiveMp(info);

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this,$"结算后目标({info.Target.DisplayName})法力值 {info.Target.MpCurrent}");
#endif

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this,$"<----------------------------【法力使用 阶段M3】---------------------------->");
#endif 
            info.Step = MPUseStep.After;
            var mpAfterEvt = GameEvent.Create<GE_AnyUnitMpUseAfter>(cmd);
            mpAfterEvt.MpUseInfo = info;
            mpAfterEvt.RaiseToBattle(this);
            mpAfterEvt.Recycle();

            FsMpUseInfo.Remove(info);
        }

    }


}
