using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /**伤害类型*/
    public enum FsDamageType
    {
        /**物理*/
        Physics=1,
        /**魔法*/
        Magic=2,
        /**神圣*/
        Holy=3,
    }
    
    /// <summary>
    /// 伤害标签
    /// </summary>
    [Flags]
    public enum FsDamageInfoTag
    {
        None = 0,//无标签
        //类型标记
        IsPassiveSkill = 1<<0,//被动技能伤害
        IsSkillAttack = 1<<1,//技能攻击
        IsFinalSkill = 1<<2,//怒气技能攻击 实际上他可能也是普通攻击或者技能攻击
        IsDotDamage = 1<<3,//是持续伤害
        IgnoreSource = 1<<4,//忽略施法者来源

        //来源细分标记（与上面三个粗粒度位**同时**置位，旧读取方不受影响）
        //细分口径见 P10SkillSourceKind；团队位与色位同时置、角色「角色技能被动」并集位与具体位同时置，
        //便于「团队被动·不限色」「角色技能被动·不限 base/升级」匹配。
        IsCharacterBasePassive = 1<<5,//角色base技能被动（英雄原生被动）
        IsCharacterUpgradePassive = 1<<6,//角色升级技能被动（个人三选一卡授予）
        IsCharacterSkillPassive = 1<<7,//角色技能被动（= 上两位的并集）
        IsTeamPassive = 1<<8,//团队被动（任意流派色）
        IsTeamRedPassive = 1<<9,//团队红被动（暴击）
        IsTeamBluePassive = 1<<10,//团队蓝被动（大招）
        IsTeamGreenPassive = 1<<11,//团队绿被动（恢复）
        IsTeamYellowPassive = 1<<12,//团队黄被动（被动）
    }
    /// <summary>
    /// 伤害结算标签
    /// </summary>
    [Flags]
    public enum FsDamageInfoProcessTag
    {
        None = 0,//无标签
        IsCritical = 1<<0,//是暴击伤害
        IsMiss = 1<< 1,//闪避了
        IsReflect = 1<<2,//是反射伤害
        IsHeal = 1<<3,//是治疗
        IsSuperCritical = 1<<4,//是超级暴击伤害（暴击倍率平方）
    }
    

    public interface IFsDamageProxy
    {
        /// <summary>
        /// Calculate Damage Bae and Damage Pct
        /// </summary>
        /// <param name="battle"></param>
        /// <param name="info"></param>
        void Calculate(FsBattleLogic battle, ref FsDamageInfo info);
    }

    public enum FsDamageStep
    {
        Init = 1,
        /// <summary>
        /// 伤害结算前 D1
        /// </summary>
        BeforeI = 2,
        /// <summary>
        /// 伤害结算前 D2
        /// </summary>
        BeforeII = 3,
        /// <summary>
        /// 计算具体的伤害数值阶段
        /// </summary>
        Calculate = 4,
        /// <summary>
        /// 施放buff阶段
        /// </summary>
        CastBuff = 11,
        /// <summary>
        /// 伤害结算后
        /// </summary>
        
        /// <summary>
        /// 接受伤害阶段
        /// </summary>
        ReceiveDamage = 21,
        After = 22,
        Finish = 23,
        Dead = 31,
    }
    
    /// <summary>
    /// 一次伤害信息
    /// </summary>
    public class FsDamageInfo : FsLinkableInfo
    {
        #region  LinkableInfo

        public override LinkableInfoType GetInfoType()
        {
            return LinkableInfoType.Damage;
        }

        public override FsUnitLogic GetTarget()
        {
            return Target;
        }
        public override FsUnitLogic GetSource()
        {
            return Source;
        }

        public override string GetSourceSkillId()
        {
            // 事件代价、场景效果等直接伤害没有技能来源。
            // 触发器沿 parentInfo 链检查来源时应把它视为“无技能”，而不是抛空引用。
            return Skill?.Key;
        }

        #endregion

        #region  Damage Info 数据
        /**造成伤害的技能*/
        public SkillBase Skill;
        /**伤害来源*/
        public FsUnitLogic Source;

        internal FsUnitLogic GetReportSource()
        {
            // Team passives can borrow the attacker's combat Source when applying a buff.
            var caster = Skill?.Handler?.Owner;
            if (caster != null && ReportOwner != null && caster.TeamID != ReportOwner.TeamID)
                return caster;
            return ReportOwner ?? (caster != null && caster.IsTeamHost ? caster : Source);
        }
        /**伤害目标*/
        public FsUnitLogic Target;
        /**伤害类型*/
        public FsDamageType DamageType;
        /**伤害计算代理 如果有 则使用该对象结果作为Damage值*/
        // public IFsDamageProxy DamageProxy;
        // 伤害主值，由Damage Proxy结果覆盖
        public float DamageBase;
        // 增加了修改值后的主值
        public float MainValue => (int) ( DamageBase * Mathf.Max( 0.0f, 1.0f + ExtraDamageBase * 0.001f ) );

        public P10PropType DamageBasePropType;
        public EquipmentSetActionContext EquipmentAction;
        public int VarPct;
        // 伤害倍率，由技能处获得
        public float ValuePct => ( VarPct + ExtraSelfValue ) * 0.001f;

        // 自身倍率修改，这个是可以修改伤害/恢复的
        public int ExtraSelfValue;
        // 本次攻击的由倍率得出的基础伤害值
        public int Damage{ 
            get{
            if ( ValuePct > 0 )
                return (int) ( MainValue * ( ValuePct + Mathf.Abs(ExtraValuePct) * 0.001f) * Mathf.Max( 0.0f, 1.0f + ValueAdd * 0.001f));
            else 
                return (int) ( MainValue * ( ValuePct - Mathf.Abs(ExtraValuePct) * 0.001f) * Mathf.Max( 0.0f, 1.0f + ValueAdd * 0.001f));
            }
        }
        /// <summary>伤害段数上限：所有“段数相关”的计数（DMO2 加段、X=1007 取值等）统一按此上限封顶</summary>
        public const int MaxDmgCnt = 10;

        // 伤害次数（段数上限 10）
        public int DmgCnt => Mathf.Min(InitDmgCnt + ExtraDmgCnt, MaxDmgCnt);


        public int InitDmgCnt;
        public int ExtraDmgCnt;

        // 是否已经计算过命中暴击
        public bool IsAccuAndCritProcessed;

        // 额外的伤害系数
        public int ExtraValuePct;
        // 用于记录伤害修改(百分比)
        public int ValueAdd;
        // 直接数值增加（绝对数值，叠加到每段基础伤害上，参与后续防御/增伤/暴击计算）
        public int ExtraFlatDamage;
        // 本次攻击的额外暴击率 1000unit
        public int ExtraCriticalPct;
        // 本次攻击的额外爆伤 1000unit
        public int ExtraCriticalBonus;
        // 本次攻击额外命中 1000unit
        public int ExtraAccurate;
        // 本次攻击额外主值（百分比）
        public int ExtraDamageBase;
        // 本次攻击额外物理增伤
        public int ExtraPhysicsDmgPct;
        // 本次攻击额外魔法增伤
        public int ExtraMagicDmgPct;
        // 本次攻击额外全系增伤
        public int ExtraAllDmgPct;
        // 本次攻击额外效果命中
        public int ExtraEffectAccurate;
        // 阶梯伤害修正值
        public int DamageAddByStep;
        // 额外治疗增加
        public int ExtraCauseHealPct;
        // 额外防御
        public int ExtraDefend;
        // 额外魔法防御
        public int ExtraMagicDefend;
        // 额外抗暴
        public int ExtraCriticalPctDef;
        // 额外闪避
        public int ExtraDodge;
        // 额外物理抵抗
        public int ExtraPhysicsDefPct;
        // 额外魔法抵抗
        public int ExtraMagicDefPct;
        // 额外全系抵抗
        public int ExtraAllDefPct;
        // 额外防御降低（百分比属性，千分制：1000=100%=完全无视防御；物理/魔法防御均按此比例降低）
        public int ExtraDefReduce;
        // 额外效果抵抗
        public int ExtraEffectDefPct;
        // 额外获疗增加
        public int ExtraGetHealPct;
        // 超级暴击标记（开关类 DMO 201 写入，A=1 打标记：结算时以超出 SuperCritOverflowBasePct(80%) 的暴击率独立二次判定，触发后该段暴击伤害按平方计算）
        public int SuperCritMark;

        /// <summary>
        /// 超级暴击溢出基准（千分制）：暴击率超过该值后，超出部分作为超级暴击的独立二次判定概率。
        /// 80% = 800。本值为引擎硬编码基准，不参与 StartBattle 的表驱动覆盖（对比 FsBattleLogic.BasicCriticalPct）。
        /// </summary>
        public const int SuperCritOverflowBasePct = 800;
        // 法术增伤指数（DMO 202 累加写入，千分制：1000=1.0=正常，1500=1.5 表示法术增伤倍率的 1.5 次方。
        // 仅本次伤害、不跨伤害累积）
        public const int MagicIncExpBase = 1000;
        public int MagicIncExp = MagicIncExpBase;

        public int ExtraSourceMpRecover;
        public int ExtraMpSourceRecoverPerDmg;

        public int ExtraTargetArmor;

        // 已废弃：DMO AtkAsArmor/DefAsArmor/HpMaxAsArmor 已注释，护甲改由 ARM 配置实现
        // public int ExtraSourceArmor;



        // 通用攻击流程中的index
        public int SourceAttackIndex;
        // 类型标签
        public FsDamageInfoTag Tags;
        /// <summary>
        /// 来源细分类型（普通攻击/大招/角色base技能被动/角色升级技能被动/团队被动·红蓝绿黄），
        /// 由 <see cref="BindSkill"/> 按技能 key + SkillType 归类（见 P10SkillSourceClassifier）。
        /// 同时会落到 <see cref="Tags"/> 的细分位上，这里保留单值便于日志/统计/调试直接读取。
        /// 仅用于表现与筛选，不参与任何伤害数值计算。
        /// </summary>
        public P10SkillSourceKind SourceKind;
        // 结算标签
        public FsDamageInfoProcessTag ProcessTags;
        public FsDamageStep DamageStep;

        // 结算标签
        public FsDamageInfoProcessTag[] ProcessTagsList;

        public float[] FinalDamageList;

        public List<FsBuffCastInfo> buffInfoList = new List<FsBuffCastInfo>();

        /// <summary>
        /// 直接造成这段伤害的 Buff 配置 Key（DOT 跳伤 / 触发式伤害 Buff 在生成伤害时写入）。
        /// 仅用于表现层判定（飘字类型），不参与任何伤害数值计算。
        /// 注意：是 BuffData.Id（如 "BUF_black_bleeding"），不是 RuntimeKey。
        /// 由 CopyFrom 复制，Reset 时经 CopyFrom(Default) 自动清空，池化安全。
        /// </summary>
        public string SourceBuffKey;

        #endregion

        #region 数据接口

        public int GetBadBuffCount( FsBattleLogic battle )
        {
            int count = 0;
            for (int j = 0; j < buffInfoList.Count; j++)
            {
                if (buffInfoList[j].IsBadBuff(battle))
                {
                    count += buffInfoList[j].GetCastCount();
                }
            }
            return count;
        }

        public bool CastBadBuff( FsBattleLogic battle , int index )
        {
            for (int j = 0; j < buffInfoList.Count; j++)
            {
                if (buffInfoList[j].IsBadBuff(battle))
                {
                    if ( buffInfoList[j].GetIsCast(index))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public int GetGoodBuffCount( FsBattleLogic battle )
        {
            int count = 0;
            for (int j = 0; j < buffInfoList.Count; j++)
            {
                if (buffInfoList[j].IsGoodBuff(battle))
                {
                    count += buffInfoList[j].GetCastCount();
                }
            }
            return count;
        }

        public bool CastGoodBuff( FsBattleLogic battle , int index )
        {
            for (int j = 0; j < buffInfoList.Count; j++)
            {
                if (buffInfoList[j].IsBadBuff(battle))
                {
                    if ( buffInfoList[j].GetIsCast(index))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// 检查是否成功挂上了指定 buffKey 的 buff
        /// 遍历所有 buffInfoList，检查是否有任意一个 buff 成功 cast 了指定 buffKey
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="buffKey">要检查的 buffKey</param>
        /// <returns>如果成功挂上指定 buff 返回 true，否则返回 false</returns>
        public bool HasBuff( FsBattleLogic battle, string buffKey )
        {
            for (int j = 0; j < buffInfoList.Count; j++)
            {
                if (buffInfoList[j].HasBuff(buffKey))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 检查本次伤害是否成功挂上了与 baseBuffKey 同族（UniqueId/GroupId 相同）的 Buff。
        /// 供 [TRI] 10010「本次伤害成功施加流血」使用，兼容 BUF_black_bleeding_lv2/3... 等级变体。
        /// </summary>
        public bool HasBuffFamily( FsBattleLogic battle, string baseBuffKey )
        {
            for (int j = 0; j < buffInfoList.Count; j++)
            {
                if (buffInfoList[j].HasBuffFamily(battle, baseBuffKey))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 检查指定 buffInfoList 是否成功挂上了指定 buffKey 的 buff
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="index">要检查的 buffInfoList 索引</param>
        /// <param name="buffKey">要检查的 buffKey</param>
        /// <returns>如果成功挂上指定 buff 返回 true，否则返回 false</returns>
        public bool HasBuffAtIndex(  FsBattleLogic battle, string buffKey  , int index )
        {
            if ( index < 0 || index >= buffInfoList.Count )
                return false;
            return buffInfoList[index].HasBuff(buffKey);
        }

        public FsDamageInfo BindAttackIndex(int data)
        {
            this.SourceAttackIndex = data;
            return this;
        }

        private FsDamageInfo BindSkill(SkillBase skill)
        {
            this.Skill = skill;
            // 清空来源标签位（粗粒度 3 位 + 来源细分位）
            this.Tags &= ~(FsDamageInfoTag.IsPassiveSkill | FsDamageInfoTag.IsSkillAttack | FsDamageInfoTag.IsFinalSkill
                | FsDamageInfoTag.IsCharacterBasePassive | FsDamageInfoTag.IsCharacterUpgradePassive | FsDamageInfoTag.IsCharacterSkillPassive
                | FsDamageInfoTag.IsTeamPassive | FsDamageInfoTag.IsTeamRedPassive | FsDamageInfoTag.IsTeamBluePassive
                | FsDamageInfoTag.IsTeamGreenPassive | FsDamageInfoTag.IsTeamYellowPassive);
            this.SourceKind = P10SkillSourceKind.None;
            if (skill != null && skill.SkillParamData != null)
            {
                // 来源细分（被动再细分到 角色base技能被动 / 角色升级技能被动 / 团队被动·红蓝绿黄）
                this.SourceKind = P10SkillSourceClassifier.Classify(skill.Key, skill.SkillType);
                this.Tags |= ToDamageInfoTag(this.SourceKind);

                if (skill.IsFinalSkill)
                {
                    this.Tags |= FsDamageInfoTag.IsFinalSkill;
                }
                else if (skill.SkillType == P10BattleSkillType.Attack)
                {
                    // 普通攻击，保持兼容
                    this.Tags |= FsDamageInfoTag.IsSkillAttack;
                }
                else if ( skill.IsPassive )
                {
                    // 被动技能
                    this.Tags |= FsDamageInfoTag.IsPassiveSkill;
                }
                else
                {
                    // 其他技能类型，标记为技能攻击
                    this.Tags |= FsDamageInfoTag.IsSkillAttack;
                }
            }
            return this;
        }

        /// <summary>来源细分类型 → 伤害标签位（团队位与色位同时置；角色并集位与 base/升级位同时置）。</summary>
        private static FsDamageInfoTag ToDamageInfoTag(P10SkillSourceKind kind)
        {
            switch (kind)
            {
                case P10SkillSourceKind.CharacterBasePassive:
                    return FsDamageInfoTag.IsCharacterBasePassive | FsDamageInfoTag.IsCharacterSkillPassive;
                case P10SkillSourceKind.CharacterUpgradePassive:
                    return FsDamageInfoTag.IsCharacterUpgradePassive | FsDamageInfoTag.IsCharacterSkillPassive;
                case P10SkillSourceKind.TeamPassiveRed:
                    return FsDamageInfoTag.IsTeamPassive | FsDamageInfoTag.IsTeamRedPassive;
                case P10SkillSourceKind.TeamPassiveBlue:
                    return FsDamageInfoTag.IsTeamPassive | FsDamageInfoTag.IsTeamBluePassive;
                case P10SkillSourceKind.TeamPassiveGreen:
                    return FsDamageInfoTag.IsTeamPassive | FsDamageInfoTag.IsTeamGreenPassive;
                case P10SkillSourceKind.TeamPassiveYellow:
                    return FsDamageInfoTag.IsTeamPassive | FsDamageInfoTag.IsTeamYellowPassive;
                case P10SkillSourceKind.TeamPassive:
                    return FsDamageInfoTag.IsTeamPassive;
                default:
                    return FsDamageInfoTag.None;
            }
        }

        public void SetDamageStep( FsDamageStep step)
        {
            DamageStep = step;
        }
        public FsDamageStep GetDamageStep()
        {
            return DamageStep;
        }

        public bool HasProcessed()
        {
            return IsAccuAndCritProcessed;
        }
        public bool HasTags(FsDamageInfoTag target)
        {
            return (Tags & target) > 0;
        }
        public bool HasProcessTags(FsDamageInfoProcessTag target)
        {
            return (ProcessTags & target) > 0;
        }
        public bool HasProcessTags( int index , FsDamageInfoProcessTag targetTag )
        {
            if ( ProcessTagsList == null || index < 0 || index >= ProcessTagsList.Length  )
            {
                return false;
            }
            return (ProcessTagsList[index] & targetTag) > 0;
        }

        public bool IsHeal()
        {
            return Damage < 0;
        }
        /// <summary>
        /// 获取命中伤害个数
        /// </summary>
        /// <returns> 命中伤害个数 </returns>
        public int GetHitDamageCount()
        {
            int hitCnt = 0;
            for (int i = 0; i < ProcessTagsList.Length; i++)
            {
                if ( !HasProcessTags(i, FsDamageInfoProcessTag.IsMiss))
                {
                    hitCnt++;
                }
            }
            return hitCnt;
        }

        /// <summary>
        /// 获取暴击伤害个数
        /// </summary>
        /// <returns> 暴击伤害个数 </returns>
        public int GetCriticalDamageCount()
        {
            int criticalCnt = 0;
            for (int i = 0; i < ProcessTagsList.Length; i++)
            {
                if (HasProcessTags(i, FsDamageInfoProcessTag.IsCritical))
                {
                    criticalCnt++;
                }
            }
            return criticalCnt;
        }

        /// <summary>
        /// 获取未命中伤害个数
        /// </summary>
        /// <returns> 未命中伤害个数 </returns>
        public int GetMissDamageCount()
        {
            int missCnt = 0;
            for (int i = 0; i < ProcessTagsList.Length; i++)
            {
                if (HasProcessTags(i, FsDamageInfoProcessTag.IsMiss))
                {
                    missCnt++;
                }
            }
            return missCnt;
        }


        #endregion

        #region 创建/消除 DamageInfo
        private FsDamageInfo()
        {
            this.buffInfoList = new List<FsBuffCastInfo>();
        }

        public void Init()
        {
            this.buffInfoList = new List<FsBuffCastInfo>();
            IsAccuAndCritProcessed = false;

        }

        public FsDamageInfo GetCopy()
        {
            FsDamageInfo info = FsDamageInfo.Create();
            // FsDamageInfo info = new FsDamageInfo();
            info.CopyFrom(this);
            return info;
        }
        public void CopyFrom(FsDamageInfo target)
        {
            this.Skill = target.Skill;
            this.EquipmentAction = target.EquipmentAction;
            this.Source = target.Source;
            this.ReportOwner = target.ReportOwner;
            this.Target = target.Target;
            this.DamageType = target.DamageType;
            // this.DamageProxy = target.DamageProxy;
            this.DamageBase = target.DamageBase;
            // this.ValuePct = target.ValuePct;
            this.ValueAdd = target.ValueAdd;
            this.ExtraFlatDamage = target.ExtraFlatDamage;
            this.InitDmgCnt = target.InitDmgCnt;
            this.VarPct = target.VarPct;
            
            this.ExtraDmgCnt = target.ExtraDmgCnt;
            this.ExtraSelfValue = target.ExtraSelfValue;
            this.ExtraValuePct = target.ExtraValuePct;
            this.ExtraCriticalPct = target.ExtraCriticalPct;
            this.ExtraCriticalBonus = target.ExtraCriticalBonus;
            this.ExtraAccurate = target.ExtraAccurate;
            this.ExtraDamageBase = target.ExtraDamageBase;
            this.ExtraPhysicsDmgPct = target.ExtraPhysicsDmgPct;
            this.ExtraMagicDmgPct = target.ExtraMagicDmgPct;
            this.ExtraAllDmgPct = target.ExtraAllDmgPct;
            this.ExtraEffectAccurate = target.ExtraEffectAccurate;
            this.DamageAddByStep = target.DamageAddByStep;
            this.ExtraCauseHealPct = target.ExtraCauseHealPct;
            this.ExtraDefend = target.ExtraDefend;
            this.ExtraMagicDefend = target.ExtraMagicDefend;
            this.ExtraCriticalPctDef = target.ExtraCriticalPctDef;
            this.ExtraDodge = target.ExtraDodge;
            this.ExtraPhysicsDefPct = target.ExtraPhysicsDefPct;
            this.ExtraMagicDefPct = target.ExtraMagicDefPct;
            this.ExtraAllDefPct = target.ExtraAllDefPct;
            this.ExtraDefReduce = target.ExtraDefReduce;
            this.SuperCritMark = target.SuperCritMark;
            this.MagicIncExp = target.MagicIncExp;

            this.Tags = target.Tags;
            this.SourceKind = target.SourceKind;
            this.ProcessTags = target.ProcessTags;
            this.SourceAttackIndex = target.SourceAttackIndex;
            this.SourceBuffKey = target.SourceBuffKey;

            if (target.ProcessTagsList != null)
            {
                this.ProcessTagsList = new FsDamageInfoProcessTag[target.ProcessTagsList.Length];
                Array.Copy(target.ProcessTagsList, this.ProcessTagsList, target.ProcessTagsList.Length);
            }
            if ( target.FinalDamageList != null )
            {
                this.FinalDamageList = new float[target.FinalDamageList.Length];
                Array.Copy(target.FinalDamageList, this.FinalDamageList, target.FinalDamageList.Length);
            }
            if ( target.buffInfoList != null )
            {
                this.buffInfoList = new List<FsBuffCastInfo>();
                for ( int i = 0; i < target.buffInfoList.Count; ++i )
                {
                    if ( target.buffInfoList[i] != null )
                    {
                        this.buffInfoList.Add( target.buffInfoList[i].GetCopy());
                    }
                }
            }
        }

        public void AddBuff(FsBuffCastInfo buffInfo)
        {
            this.buffInfoList.Add(buffInfo);
        }

        public static FsDamageInfo Create()
        {
            var result = Pool.Allocate();
            result.Init();
            return result;
        }
        
        public static void Remove(FsDamageInfo info)
        {
            info.ClearBuff();
            Pool.Recycle(info);
        }
        
        private static readonly FsDamageInfo Default = new FsDamageInfo();
        
        private void Reset()
        {
            ResetLink();
            this.buffInfoList.Clear();
            this.CopyFrom(Default);
        }

        public void ClearBuff()
        {
            for ( int i = buffInfoList.Count - 1; i >= 0; --i )
            {
                if ( buffInfoList[i] != null )
                {
                    FsBuffCastInfo.Remove(buffInfoList[i]);
                }
                this.buffInfoList.RemoveAt(i);
            }
            this.buffInfoList.Clear();
        }

        #endregion

        #region Pool
        
        private static readonly Pool<FsDamageInfo> Pool = new SimplePool<FsDamageInfo>(FactoryMethod, ResetMethod);
        private static void ResetMethod(FsDamageInfo obj)
        {
            obj.ClearBuff();
            obj.Reset();
        }
        private static FsDamageInfo FactoryMethod()
        {
            return new();
        }

        #endregion

        #region 全局创建接口
        // /// <summary>
        // /// 创建基础攻击伤害
        // /// </summary>
        // /// <param name="source"></param>
        // /// <param name="target"></param>
        // /// <param name="pct"></param>
        // /// <returns></returns>
        // [Obsolete("请使用 CreateP10Damage 来创建基础攻击伤害")]
        // public static FsDamageInfo CreateAttackDamage(FsUnitLogic source, FsUnitLogic target,float pct)
        // {
        //     FsDamageInfo info = FsDamageInfo.Create();
        //     info.Source = source;
        //     info.Target = target;
        //     // info.DamageProxy = null;
        //     // info.Damage = (int) (source.Property.Get(FsUnitPropertyType.Attack) * pct);
        //     info.DamageBasePropType = P10PropType.SelfAttack;
        //     info.DamageBase = source.Property.Get(FsUnitPropertyType.Attack);
        //     info.VarPct = (int)(pct * 1000);
        //     info.DmgCnt = 1;
        //     info.DamageType = FsDamageType.Physics;
        //     // info.Tags |= FsDamageInfoTag.NormalAttack;
        //     return info;
        // }

        // /// <summary>
        // /// 创建技能伤害
        // /// </summary>
        // /// <param name="source"></param>
        // /// <param name="target"></param>
        // /// <param name="pct"></param>
        // /// <returns></returns>
        // [Obsolete("请使用 CreateP10Damage 来创建技能伤害")]
        // public static FsDamageInfo CreateSkillDamage(FsUnitLogic source, FsUnitLogic target, float pct)
        // {
        //     FsDamageInfo info = FsDamageInfo.Create();
        //     info.Source = source;
        //     info.Target = target;
        //     info.DamageBasePropType = P10PropType.SelfAttack;
        //     info.DamageBase = source.Property.Get(FsUnitPropertyType.Attack);
        //     info.ValueAdd = 0;
        //     info.DmgCnt = 1;
        //     info.DamageType = FsDamageType.Physics;
        //     info.Tags |= FsDamageInfoTag.IsSkillAttack;
        //     return info;
        // }
        
        /// <summary>
        /// 使用已解析的 P10DamageProp 创建P10伤害（跳过字符串解析）
        /// </summary>
        public static FsDamageInfo CreateP10Damage(FsUnitLogic source, SkillBase sourceSkill, FsUnitLogic target, P10DamageProp prop, FsLinkableInfo parentInfo = null)
        {
            FsDamageInfo info = FsDamageInfo.Create();
            info.Source = source;
            info.Skill = sourceSkill;
            info.EquipmentAction = (sourceSkill as P10Skill)?.EquipmentAction;
            info.Target = target;
            info.Tags = prop.Tags;
            info.DamageType = prop.DamageType;
            info.DamageBasePropType = prop.PropType;
            info.VarPct = prop.VarPct;
            info.InitDmgCnt = prop.DmgCnt;

            info.SetParentInfo(parentInfo);
            info.BindSkill(sourceSkill);
            return info;
        }
        #endregion


        #region 内部操作

        public void ProcessAccuracyAndCritical( FsBattleLogic battle )
        {
            if ( Target == null || Target.IsDead || Target.IsRemoved) return;
            
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$">【闪避暴击测试】开始闪避测试和暴击测试，共有{this.DmgCnt}段伤害");
#endif
            var accurate = 0;
            var dodge = Target.Property.Get(FsUnitPropertyType.DodgePct) + ExtraDodge;
            if ( Source != null )
            {
                accurate += Source.Property.Get(FsUnitPropertyType.AccuratePct) + ExtraAccurate;
            }
            var accurateVar = 1000 + accurate - dodge - FsBattleLogic.BasicDodge;


            if ( HasTags(FsDamageInfoTag.IsDotDamage) ) // Dot 自动成功
                accurateVar = 100000;
            
            var criticalPct = FsBattleLogic.BasicCriticalPct;
            var criticalBonus = FsBattleLogic.BasicCriticalBonus;
            if ( Source != null )
            {
                criticalPct += Source.Property.Get(FsUnitPropertyType.CriticalPct) + ExtraCriticalPct;
                criticalBonus += Source.Property.Get(FsUnitPropertyType.CriticalBonusPct) + ExtraCriticalBonus;
            }

            //暴击率抵抗
            if ( Target != null )
                criticalPct -= Target.Property.Get(FsUnitPropertyType.CriticalPctDef) + ExtraCriticalPctDef;

            if ( HasTags(FsDamageInfoTag.IsDotDamage) )  // Dot 自动失败
            {
                criticalPct = 0;
            }

            for ( int i = 0; i < DmgCnt; ++i )
            {
                var randA = battle.RandomGen.Next(1000);
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$">|【闪避测试】第{i}段伤害: 随机数{randA} 闪避阈值{accurateVar}(大于阈值成功) 是否成功 ：{randA >= accurateVar}");
#endif
                if ( accurateVar < 1000 &&  randA >= accurateVar )
                {
                    ProcessTagsList[i] |= FsDamageInfoProcessTag.IsMiss;
                    FinalDamageList[i] = 0;
                    ProcessTags |= FsDamageInfoProcessTag.IsMiss;          
                }
                else
                {
                    var randPct = battle.RandomGen.Next(1000);
                    
#if UNITY_EDITOR
                        FsBattleLogUnity.Log(battle,$">||【暴击测试】第{i}段伤害：随机数{randPct} 暴击率{criticalPct} 暴击伤害{criticalBonus} 是否成功 ：{randPct < criticalPct}");
#endif
                    if ( criticalPct > 0 && criticalBonus > 0 && randPct < criticalPct )
                    {
                        ProcessTagsList[i] |= FsDamageInfoProcessTag.IsCritical;
                        ProcessTags |= FsDamageInfoProcessTag.IsCritical;
                    }

                    // 超级暴击：打标记且暴击率超过基准(80%)时，以超出部分独立二次判定；触发时同时视为普通暴击成功
                    if ( SuperCritMark > 0 && criticalPct > SuperCritOverflowBasePct )
                    {
                        var extraCrit = criticalPct - SuperCritOverflowBasePct;
                        var randSuper = battle.RandomGen.Next(1000);
#if UNITY_EDITOR
                        FsBattleLogUnity.Log(battle,$">|||【超级暴击测试】第{i}段伤害：随机数{randSuper} 超级暴击率{extraCrit}(基准{SuperCritOverflowBasePct}) 是否成功 ：{randSuper < extraCrit}");
#endif
                        if ( randSuper < extraCrit )
                        {
                            ProcessTagsList[i] |= FsDamageInfoProcessTag.IsCritical;
                            ProcessTagsList[i] |= FsDamageInfoProcessTag.IsSuperCritical;
                            ProcessTags |= FsDamageInfoProcessTag.IsCritical;
                            ProcessTags |= FsDamageInfoProcessTag.IsSuperCritical;
                        }
                    }
                }
            }

            IsAccuAndCritProcessed = true;
        }

        /// <summary>
        /// 防御减伤的「攻击等级项」= 攻击等级 × A + B
        /// （A/B = <see cref="FsBattleLogic.DefAtkLevelCoef"/> / <see cref="FsBattleLogic.DefAtkLevelConst"/>，默认 10 / 150）。
        ///
        /// 攻击等级**只取攻击方单位等级**（星铁口径），不与防守方取 max。
        /// 无攻击方（环境/剧本伤害）时等级按 0 计，atkTerm 退化为常数 B。
        /// 因此当前怪物恒 Lv1 时其攻击的 atkTerm = 10×1+150 = 160（怪物等级接入后自动变成真实等级）。
        /// 返回值下限 1，防止 A/B 被误配成 0 时除零。
        /// </summary>
        public static float GetDefenseAtkTerm(FsDamageInfo info)
        {
            var atkLevel = ( info != null && info.Source != null )
                ? info.Source.Property.Get(FsUnitPropertyType.Level)
                : 0;

            var atkTerm = atkLevel * FsBattleLogic.DefAtkLevelCoef + FsBattleLogic.DefAtkLevelConst;
            return Mathf.Max(1f, atkTerm);
        }

        public void CalculateFinalDamage(FsBattleLogic battle )
        {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle,$"【最终伤害计算】开始最终伤害计算, 共有{this.DmgCnt}段伤害");
#endif
            for ( int i = 0; i < DmgCnt; ++i )
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle,$"-|【最终伤害计算】第{i}段伤害 伤害值 {Damage}");
#endif

                if ( HasProcessTags(i , FsDamageInfoProcessTag.IsMiss))
                {
                    FinalDamageList[i] = 0;
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"--|闪避，最终伤害值 0 ");
#endif
                    continue;
                }

                
                var damage = 1.0f * ( Damage + ExtraFlatDamage) * Mathf.Pow(1.0f + DamageAddByStep * 0.001f, i);
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle,$"---|阶梯伤害计算后伤害为{damage}");
#endif

                var damage1 = damage;

                // 防御减伤的「攻击等级项」：atkTerm = 攻击等级 × A + B
                // （A/B 取 P10BattleSetting 的 DefAtkLevelCoef / DefAtkLevelConst，默认 10 / 150）
                var atkTerm = GetDefenseAtkTerm(this);

                if ( !HasTags(FsDamageInfoTag.IsDotDamage) )  // dot 不用计算防御
                {
                    // 不同攻击类型的防御计算（星铁口径）：伤害 × atkTerm /(敌防 + atkTerm)
                    if ( DamageType == FsDamageType.Physics )
                    {
                        var defend = (int)((Target.Property.Get(FsUnitPropertyType.Defend) + ExtraDefend)
                                           * (1000 - Mathf.Clamp(ExtraDefReduce, 0, 1000)) * 0.001f);
                        damage1 = (int)( damage * atkTerm /
                                           ( defend + atkTerm ) );
                                            
#if UNITY_EDITOR
                        FsBattleLogUnity.Log(battle,$"---|物理防御，伤害计算后伤害为{damage1} , 其中 物理防御值{defend} 防御降低{ExtraDefReduce} 攻击等级项{atkTerm}");
#endif
                    }
                    else if ( DamageType == FsDamageType.Magic )
                    {
                        var defend = (int)((Target.Property.Get(FsUnitPropertyType.MagicDefend) + ExtraMagicDefend)
                                           * (1000 - Mathf.Clamp(ExtraDefReduce, 0, 1000)) * 0.001f);
                        damage1 = (int)( damage * atkTerm /
                                            ( defend + atkTerm ) );
#if UNITY_EDITOR
                        FsBattleLogUnity.Log(battle,$"---|魔法防御，伤害计算后伤害为{damage1} , 其中 魔法防御值{defend} 防御降低{ExtraDefReduce} 攻击等级项{atkTerm}");
#endif
                    }
                    else if ( DamageType == FsDamageType.Holy )
                    {
                        damage1 = damage;
#if UNITY_EDITOR
                        FsBattleLogUnity.Log(battle,$"---|神圣伤害，不计算防御，伤害计算后伤害为{damage1}");
#endif
                    }
                }


                var damage2 = damage1;

                // Dot 要计算增伤吗?
                // 不同攻击类型的伤害增加计算
                if ( DamageType == FsDamageType.Physics )
                {
                    var physicsAdd = 0;
                    if ( Source != null )
                        physicsAdd += Source.Property.Get(FsUnitPropertyType.PhysicsDmgPct) + ExtraPhysicsDmgPct;
                    physicsAdd -= Target.Property.Get(FsUnitPropertyType.PhysicsDefPct) + ExtraPhysicsDefPct;

                    var allAdd = 0;
                    if ( Source != null )
                        allAdd += Source.Property.Get(FsUnitPropertyType.AllDmgPct) + ExtraAllDmgPct;
                    allAdd -= Target.Property.Get(FsUnitPropertyType.AllDefPct) + ExtraAllDefPct;

                    damage2 = damage1 * Mathf.Max(1, 1000 + physicsAdd) * 0.001f
                        * Mathf.Max(1, 1000 + allAdd) * 0.001f;

#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"---|物理增伤，伤害计算后伤害为{damage2} , 其中 物理伤害增加{physicsAdd} 全系增伤{allAdd}");
#endif
                }
                else if ( DamageType == FsDamageType.Magic )
                {
                    var magicAdd = 0;
                    if ( Source != null )
                        magicAdd += Source.Property.Get(FsUnitPropertyType.MagicDmgPct) + ExtraMagicDmgPct;
                    magicAdd -= Target.Property.Get(FsUnitPropertyType.MagicDefPct) + ExtraMagicDefPct;

                    var allAdd = 0;
                    if ( Source != null )
                        allAdd += Source.Property.Get(FsUnitPropertyType.AllDmgPct) + ExtraAllDmgPct;
                    allAdd -= Target.Property.Get(FsUnitPropertyType.AllDefPct) + ExtraAllDefPct;

                    damage2 = damage1 * Mathf.Pow(Mathf.Max(1, 1000 + magicAdd) * 0.001f, MagicIncExp * 0.001f)
                        * Mathf.Max(1, 1000 + allAdd) * 0.001f;

#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"---|魔法增伤，伤害计算后伤害为{damage2} , 其中 魔法伤害增加{magicAdd} 全系增伤{allAdd}");
#endif
                }
                else if ( DamageType == FsDamageType.Holy )
                {
                    var allAdd = 0;
                    if ( Source != null )
                        allAdd += Source.Property.Get(FsUnitPropertyType.AllDmgPct) + ExtraAllDmgPct;
                    allAdd -= Target.Property.Get(FsUnitPropertyType.AllDefPct) + ExtraAllDefPct;

                    damage2 = damage1 * Mathf.Max(1, 1000 + allAdd) * 0.001f;

#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"---|圣神增伤，伤害计算后伤害为{damage2} , 全系增伤{allAdd}");
#endif
                }

                //暴击计算
                var damage3 = damage2;

                // Dot 不用计算暴击
                // 超级暴击优先：暴击伤害倍率平方（千分制归一，1500 -> 2250）
                if ( !HasTags(FsDamageInfoTag.IsDotDamage) && HasProcessTags(i,FsDamageInfoProcessTag.IsSuperCritical ))
                {
                    var criticalBonus = FsBattleLogic.BasicCriticalBonus;
                    if ( Source != null )
                    {
                        criticalBonus += Source.Property.Get(FsUnitPropertyType.CriticalBonusPct) + ExtraCriticalBonus + (Source.EquipmentSets?.GetSegmentCriticalBonus(this, i) ?? 0);
                    }

                    damage3 = damage2 * ( criticalBonus * criticalBonus / 1000 ) * 0.001f;

#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"---|超级暴击伤害，伤害计算后伤害为{damage3} , 暴击值{criticalBonus}");
#endif
                }
                else if ( !HasTags(FsDamageInfoTag.IsDotDamage) && HasProcessTags(i,FsDamageInfoProcessTag.IsCritical ))
                {
                    var criticalBonus = FsBattleLogic.BasicCriticalBonus;
                    if ( Source != null )
                    {
                        criticalBonus += Source.Property.Get(FsUnitPropertyType.CriticalBonusPct) + ExtraCriticalBonus + (Source.EquipmentSets?.GetSegmentCriticalBonus(this, i) ?? 0);
                    }

                    damage3 = damage2 * criticalBonus * 0.001f;

#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle,$"---|暴击伤害，伤害计算后伤害为{damage3} , 暴击值{criticalBonus}");
#endif
                }

                // 非闪避段每段伤害最少为 1（防御公式在低攻高防时会把 <1 的结果截断为 0，飘字显示 0）
                FinalDamageList[i] = Mathf.Max(1f, Mathf.Floor(FsResearchModifier.Damage(this, i, damage3)));

#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle,$"***|【最终伤害计算】第{i}段伤害 伤害值 {FinalDamageList[i]}|***");
#endif
            }
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle,$"【最终伤害计算】最终伤害为{FinalDamageList.Sum()}");
#endif
        }

        public void CalculateFinalHeal(FsBattleLogic battle )
        {
            //治疗处理
            var heal = 1.0f * Math.Abs(Damage);
            var healPct = 1000f;
            // 注意：healPct 是千分制（1000=100%），属性本身也是千分制，必须用 Get 取原值；
            // 之前用 GetAsFloat（/1000 转成小数）会导致治疗加成/受疗降低几乎无效。
            if ( Source != null )
                healPct += Source.Property.Get(FsUnitPropertyType.CauseHealPct) + ExtraCauseHealPct;

            healPct += Target.Property.Get(FsUnitPropertyType.GetHealPct) + ExtraGetHealPct;
            // info.Target.HpCurrent += (int)(heal * healPct);
            healPct *= 0.001f;

            // 英雄对决模式：获得治疗系数（最终治疗值 × 系数，在 HP 上限夹紧之前生效）
            float gainScale = battle != null && battle.IsDuelMode ? battle.DuelHealArmorGainScale : 1f;

            for ( int i = 0; i < DmgCnt; ++i )
            {
                // 每段治疗最少为 1（避免低治疗量被截断为 0 导致飘字显示 0）
                var finalHeal = Mathf.Max( 1f, FsResearchModifier.Heal(this, ( heal * healPct ) * Mathf.Pow(1.0f + DamageAddByStep * 0.001f, i)) );
                if ( gainScale != 1f )
                    finalHeal *= gainScale;
                FinalDamageList[i] = finalHeal;
                ProcessTagsList[i] |= FsDamageInfoProcessTag.IsHeal;
            }


        }

        #endregion
    }
    
    public partial class FsBattleLogic
    {
        /// <summary>
        /// 这些参数会在 Start Battle 阶段被覆盖 （详见 FsBattleLogic.StartBattle）
        /// </summary>
        /**基础闪避值 100%=1000*/
        public static int BasicDodge = 0;
        public static int BasicCriticalPct = 50;
        public static int BasicCriticalBonus = 1500;

        // 【已废弃】旧防御公式的 4 个系数：新公式改用 DefAtkLevelCoef/Const，这四个不再被读取
        public static float FactorA = 1;
        public static float FactorB = 1;
        public static float FactorC = 1;
        public static float FactorD = 1;

        /// <summary>防御减伤公式的攻击等级系数 A（atkTerm = 攻击等级 × A + B）</summary>
        public static float DefAtkLevelCoef = 10f;
        /// <summary>防御减伤公式的等级常数项 B</summary>
        public static float DefAtkLevelConst = 150f;

        /// <summary>
        /// 处理伤害函数
        /// </summary>
        /// <param name="info"></param>
        /// <summary>
        /// 处理伤害（使用已解析的类型化配置，跳过字符串解析）
        /// </summary>
        public void ProcessDamage(FsDamageInfo info, FsCmd cmd, FsDamageModifierConfig damageModifierCfg, FsBuffCasterConfig buffCfg)
        {
            if (info.Target == null || info.Target.IsDead || info.Target.IsRemoved) return;

            // 不进行伤害，直接返回
            if ( info.DamageBasePropType == P10PropType.None ) return; 

            info.SetDamageStep(FsDamageStep.Init);

            if (info.HasTags(FsDamageInfoTag.IgnoreSource))
            {
                info.ReportOwner ??= info.Source;
                info.Source = null;
            }

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"$>>>>>>>>>>>>>>>>>>>>>>>>【伤害结算-开始】 技能{info.Skill?.Key} 伤害来源{info.Source?.DisplayName ?? ""} 伤害目标{info.Target?.DisplayName}<<<<<<<<<<<<<<<<<<<$");
#endif
            // 计算主值
            info.DamageBase = P10Ext.CalculateBaseValue(this, info.Source, info.Target, info.DamageBasePropType, info.parentInfo);

            // 目标生命相关主值伤害上限（BattleSetting.TargetHpDmgCapRatio）：
            // 在「主值 × 配置倍率」之后、后续 DMO 增伤/减防之前，直接把该段伤害限制到「施法者生命上限 × 系数」。
            // 对 TargetHpMax / TargetHp 两类主值通用，避免「按目标生命上限」的伤害在高血目标上无限放大。
            if ( info.Source != null
                 && ( info.DamageBasePropType == P10PropType.TargetHpMax || info.DamageBasePropType == P10PropType.TargetHp )
                 && info.VarPct > 0 )
            {
                var setting = P10DataService?.GetBattleSetting();
                if ( setting != null && setting.TargetHpDmgCapRatio > 0f )
                {
                    // 英雄对决模式：施法者生命上限已 × DuelHpScale，封顶值同比 ÷ 该系数，保持原模式的封顶强度。
                    float duelScale = DuelHpScale;
                    float cap = info.Source.Property.Get( FsUnitPropertyType.HpMax ) / duelScale * setting.TargetHpDmgCapRatio;
                    float varPct = info.VarPct * 0.001f;
                    float raw = info.DamageBase * varPct;
                    if ( raw > cap )
                    {
                        info.DamageBase = cap / varPct;
#if UNITY_EDITOR
                        FsBattleLogUnity.Log(this,
                            $"【目标生命主值上限】技能{info.Skill?.Key} 主值×倍率 {raw:0.#} > 上限 {cap:0.#}（施法者生命上限 × {setting.TargetHpDmgCapRatio:P0}）→ 主值限制为 {info.DamageBase:0.#}");
#endif
                    }
                }
            }

#if UNITY_EDITOR
            P10BattleAuditTrace.BeginDamage(this, info);
#endif

            if ( !damageModifierCfg.IsNull())
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"<----------------------------【技能自带伤害修改 (typed)】---------------------------->");
#endif
                P10Ext.ModifyDamageInfo(this, info, info.Skill, damageModifierCfg);
            }


#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"<----------------------------【伤害结算 阶段D1】技能{info.Skill?.Key} ---------------------------->");
#endif
            info.SetDamageStep(FsDamageStep.BeforeI);
            var evtI = GameEvent.Create<GE_AnyUnitCauseDamageBeforeStepI>(cmd);
            evtI.DamageInfo = info;
            evtI.RaiseToBattle(this);
            evtI.Recycle();
            
#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"技能{info.Skill?.Key}  基础伤害主值 ({info.DamageBasePropType}) {info.DamageBase}(=> {info.MainValue}) 伤害系数 {info.ValuePct}(+{info.ExtraValuePct * 0.001f}) 伤害值 {info.Damage}");
#endif

            bool isHeal = info.IsHeal();
            info.Source?.EquipmentSets?.ModifyDamage(info);
            if (!isHeal)
                info.Target?.EquipmentSets?.ModifyIncomingDamage(info);

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"技能{info.Skill?.Key} 判定是否为治疗 {isHeal}");
#endif
            if (isHeal)
            {
                info.ProcessTags |= FsDamageInfoProcessTag.IsHeal;

#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"<----------------------------【伤害结算 阶段D2】技能{info.Skill?.Key} ---------------------------->");
#endif
                info.SetDamageStep(FsDamageStep.BeforeII);

                var evtII = GameEvent.Create<GE_AnyUnitCauseDamageBeforeStepII>(cmd);
                evtII.DamageInfo = info;
                evtII.RaiseToBattle(this);
                evtII.Recycle();

                {
                    var evt = GameEvent.Create<GE_AnyUnitHealBefore>(cmd);
                    evt.DamageInfo = info;
                    evt.RaiseToBattle(this);
                    evt.Recycle();
                }

                info.FinalDamageList = new float[info.DmgCnt];
                info.ProcessTagsList = new FsDamageInfoProcessTag[info.DmgCnt];

                info.CalculateFinalHeal(this);
                
                if (!buffCfg.IsNull())
                {
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(this, $"进行技能[自带Buff施放] {buffCfg}");
#endif
                    P10Ext.CastBuffByDmg(this, cmd, info, buffCfg , info.Skill);
                }
                

#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"<----------------------------【治疗前阶段】技能{info.Skill?.Key} ---------------------------->");
#endif
                {
                    var evt = GameEvent.Create<GE_AnyUnitReceiveHealBefore>(cmd);
                    evt.DamageInfo = info;
                    evt.RaiseToBattle(this);
                    evt.Recycle();
                }

                info.CalculateFinalHeal(this);

                
#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"<|||||||||||||| 【治疗结算】技能{info.Skill?.Key} |||||||||||||||||>");
                FsBattleLogUnity.Log(this, $"治疗值 {string.Join(",",info.FinalDamageList)}");
                FsBattleLogUnity.Log(this, $"治疗总值 {info.FinalDamageList.Sum()}");
                FsBattleLogUnity.Log(this, $"治疗前目标总生命值 {info.Target.HpCurrent}");
                P10BattleAuditTrace.CaptureBeforeApply(this, info);
#endif

                var equipmentHpBeforeHeal = info.Target.HpCurrent;
                info.Target.ReceiveHeal(info);
                DamageStatistics.RecordHealing(info.GetReportSource(), info.Target, equipmentHpBeforeHeal);
                info.Source?.EquipmentSets?.AfterHeal(info, equipmentHpBeforeHeal);
                
                
#if UNITY_EDITOR
                P10BattleAuditTrace.Complete(this, info);
                FsBattleLogUnity.Log(this, $"治疗后目标总生命值 {info.Target.HpCurrent}");
                FsBattleLogUnity.Log(this, $"<|||||||||||||| 【治疗结算】技能{info.Skill?.Key} |||||||||||||||||>");
#endif

#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"<----------------------------【治疗后阶段】技能{info.Skill?.Key} ---------------------------->");
#endif
                var healAfterEvt = GameEvent.Create<GE_AnyUnitHealAfter>(cmd);
                healAfterEvt.DamageInfo = info;
                healAfterEvt.RaiseToBattle(this);
                healAfterEvt.Recycle();

                info.Target.OnHeal(this, info);

#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"$>>>>>>>>>>>>>>>>【伤害结算-结束】 技能{info.Skill?.Key} 伤害来源{info.Source?.DisplayName ?? ""} 伤害目标{info.Target?.DisplayName}<<<<<<<<<<<<<<<<<<<<<<<<<<$");
#endif
            }
            else
            {
#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"<----------------------------【伤害结算 阶段D2】技能{info.Skill?.Key} ---------------------------->");
#endif
                info.SetDamageStep(FsDamageStep.BeforeII);

                var evtII = GameEvent.Create<GE_AnyUnitCauseDamageBeforeStepII>(cmd);
                evtII.DamageInfo = info;
                evtII.RaiseToBattle(this);
                evtII.Recycle();

                info.SetDamageStep(FsDamageStep.Calculate);

                info.FinalDamageList = new float[info.DmgCnt];
                info.ProcessTagsList = new FsDamageInfoProcessTag[info.DmgCnt];

                info.ProcessAccuracyAndCritical(this);

                info.SetDamageStep(FsDamageStep.CastBuff);

                if (!buffCfg.IsNull())
                {
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(this, $"<----------------------------【技能自带buff结算 {buffCfg}】技能{info.Skill?.Key} ---------------------------->");
#endif
                    P10Ext.CastBuffByDmg(this, cmd, info, buffCfg , info.Skill);
                }
#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"<----------------------------【伤害结算 阶段D3】技能{info.Skill?.Key} ---------------------------->");
#endif

                info.SetDamageStep(FsDamageStep.ReceiveDamage);
                var dmgDealBeforeEvt = GameEvent.Create<GE_AnyUnitDealDamageBefore>(cmd);
                dmgDealBeforeEvt.DamageInfo = info;
                dmgDealBeforeEvt.RaiseToBattle(this);
                dmgDealBeforeEvt.Recycle();

                info.CalculateFinalDamage(this);

                var singleDamageInfoList = new List<FsDamageSingleInfo>();
#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"<----------------------------【单段伤害结算】技能{info.Skill?.Key} ---------------------------->");
#endif
                for (int i = 0; i < info.DmgCnt; ++i)
                {
                    var singleInfo = FsDamageSingleInfo.Create(info, i);
                    singleDamageInfoList.Add(singleInfo);
                    var singleDmgEvt = GameEvent.Create<GE_AnyUnitDealSingelDamageBefore>(cmd);
                    singleDmgEvt.DamageInfo = info;
                    singleDmgEvt.SingleDamageInfo = singleInfo;
                    singleDmgEvt.RaiseToBattle(this);
                    singleDmgEvt.Recycle();
                }

#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"<||||||||||||||||||||||||||【伤害结算 接受伤害 】技能{info.Skill?.Key} |||||||||||||||||||||||||||>");
#endif
                for (int i = 0; i < info.DmgCnt; ++i)
                {
                    if (info.HasProcessTags(i, FsDamageInfoProcessTag.IsMiss))
                    {
#if UNITY_EDITOR
                        FsBattleLogUnity.Log(this, $"第{i}段伤害：闪避!伤害值{info.FinalDamageList[i]}");
#endif
                    }
                    else if (info.HasProcessTags(i, FsDamageInfoProcessTag.IsCritical))
                    {
#if UNITY_EDITOR
                        FsBattleLogUnity.Log(this, $"第{i}段伤害：暴击！伤害值{info.FinalDamageList[i]}");
#endif
                    }
                    else
                    {
#if UNITY_EDITOR
                        FsBattleLogUnity.Log(this, $"第{i}段伤害：伤害值{info.FinalDamageList[i]}");
#endif
                    }
                }

#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"总伤害值为 {info.FinalDamageList.Sum()}");
                FsBattleLogUnity.Log(this, $"结算前目标生命值 {info.Target.HpCurrent}");
                P10BattleAuditTrace.CaptureBeforeApply(this, info);
#endif

                // 破甲判定快照：必须在 ReceiveDamage 之前取护甲值。
                // 死亡流程（OnCheckDead → SetDead/ClearArmor）会把护甲清零，之后再读 ArmorCurrent
                // 就分不清"被伤害击破"与"死亡清甲"，因此快照与判定都必须早于死亡结算。
                var armorBeforeReceiveDamage = info.Target.ArmorCurrent;
                var equipmentHpBeforeDamage = info.Target.HpCurrent;

                info.Target.ReceiveDamage(info);
                DamageStatistics.RecordDamage(info, equipmentHpBeforeDamage, armorBeforeReceiveDamage);
                info.Source?.EquipmentSets?.AfterDamage(info, equipmentHpBeforeDamage, armorBeforeReceiveDamage);
                info.Target?.EquipmentSets?.AfterDamageTaken(info, equipmentHpBeforeDamage, armorBeforeReceiveDamage);

                // 入口 7 D7 护甲被击破（GE_AnyUnitArmorBroken）：本次伤害把目标护甲从 >0 打到 <=0。
                // 【时机】护甲/HP 已落地，早于 D4 伤害后结算（GE_AnyUnitCauseDamageAfter）与死亡结算。
                // 【语义】Source = 击破者（本次伤害来源），Target = 被破甲单位。
                // 【去重】同一次伤害内护甲归 0 后不会回正 ⇒ 多段扣甲只会跨 0 一次，无需额外去重。
                // 【不覆盖】负值 [ARM] 削减、回合开始护甲衰减、ClearArmor 清甲（均非伤害路径）。
                if (armorBeforeReceiveDamage > 0 && info.Target.ArmorCurrent <= 0)
                {
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(this, $"<----------------------------【伤害结算 D4-破甲】技能{info.Skill?.Key} 目标{info.Target?.DisplayName} 护甲 {armorBeforeReceiveDamage} → {info.Target.ArmorCurrent} 击破者{info.Source?.DisplayName ?? ""} ---------------------------->");
#endif
                    var armorBrokenEvt = GameEvent.Create<GE_AnyUnitArmorBroken>(cmd);
                    armorBrokenEvt.DamageInfo = info;
                    armorBrokenEvt.RaiseToBattle(this);
                    armorBrokenEvt.Recycle();
                }

#if UNITY_EDITOR
                P10BattleAuditTrace.Complete(this, info);
                FsBattleLogUnity.Log(this, $"结算后目标生命值 {info.Target.HpCurrent}");
                FsBattleLogUnity.Log(this, $"<|||||||||||||||||||||||||||【伤害结算 接受伤害】技能{info.Skill?.Key} |||||||||||||||||||||||||||>");

                FsBattleLogUnity.Log(this, $"<----------------------------【伤害结算 D4】技能{info.Skill?.Key} ---------------------------->");
#endif
                info.SetDamageStep(FsDamageStep.After);

                var dmgAfterEvt = GameEvent.Create<GE_AnyUnitCauseDamageAfter>(cmd);
                dmgAfterEvt.DamageInfo = info;
                dmgAfterEvt.RaiseToBattle(this);
                dmgAfterEvt.Recycle();

#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"<----------------------------【受击恢复MP】技能{info.Skill?.Key} ------------------------------>");
#endif
                if (info.Target != null && info.Skill != null)
                {
                    var mpRecover = info.Skill.IsFinalSkill ? P10DataService.GetBattleSetting().MpRecoverFromDamageFinal : P10DataService.GetBattleSetting().MpRecoverFromDamageNormal;
                    if (mpRecover > 0)
                    {
                        var mpUseInfo = FsMpUseInfo.Create(MpUseType.RecoverFromDamage, info.Skill, mpRecover, info.Source, info.Target);
                        // info 生命周期由 ProcessMpUse 统一管理（内部已回收），调用方不再 Remove，避免池内重复引用
                        ProcessMpUse(mpUseInfo, cmd);
                    }
                }

                info.SetDamageStep(FsDamageStep.Finish);

#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"<----------------------------【伤害结算 D5】技能{info.Skill?.Key} ------------------------------>");
#endif
                for (int i = 0; i < singleDamageInfoList.Count; ++i)
                {
                    var singleInfo = singleDamageInfoList[i];
                    var singleFinishEvt = GameEvent.Create<GE_AnyUnitCauseSingleDamageFinish>(cmd);
                    singleFinishEvt.DamageInfo = info;
                    singleFinishEvt.SingleDamageInfo = singleInfo;
                    singleFinishEvt.RaiseToBattle(this);
                    singleFinishEvt.Recycle();
                }

                for (int i = 0; i < singleDamageInfoList.Count; ++i)
                {
                    FsDamageSingleInfo.Remove(singleDamageInfoList[i]);
                }

                var dmgFinshEvt = GameEvent.Create<GE_AnyUnitCauseDamageFinsh>(cmd);
                dmgFinshEvt.DamageInfo = info;
                dmgFinshEvt.RaiseToBattle(this);
                dmgFinshEvt.Recycle();

                bool isAllMiss = true;
                for (int i = 0; i < info.DmgCnt; ++i)
                {
                    if (!info.HasProcessTags(i, FsDamageInfoProcessTag.IsMiss))
                    {
                        isAllMiss = false;
                        break;
                    }
                }

                if (!isAllMiss)
                {
                    info.Target.OnCheckDead(this, cmd, info);
                }

                if (info.Target.IsDead)
                {
                    info.SetDamageStep(FsDamageStep.Dead);

                    if (info.Source != null && info.Skill != null)
                    {
                        var mpRecover = P10DataService.GetBattleSetting().MpRecoverFromKill;
                        if (mpRecover > 0)
                        {
                            ProcessMpUse(FsMpUseInfo.Create(MpUseType.RecoverFromKill, info.Skill, mpRecover, info.Target, info.Source), cmd);
                        }
                    }
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(this, $"<----------------------------【伤害结算 D6】死亡结算 技能{info.Skill?.Key} -------------------------------->");
#endif
                    var killEvt = GameEvent.Create<GE_AnyUnitBeKilled>(cmd);
                    killEvt.DamageInfo = info;
                    killEvt.RaiseToBattle(this);
                    killEvt.Recycle();
                }

#if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"$>>>>>>>>>>>>>>>>【伤害结算-结束】 技能{info.Skill?.Key} 伤害来源{info.Source?.DisplayName ?? ""} 伤害目标{info.Target?.DisplayName}<<<<<<<<<<<<<<<<<<<<<<<<<<$");
#endif
            }
        }

        /// <summary>
        /// 处理伤害函数（原始字符串版本）
        /// </summary>
        public void ProcessDamage(FsDamageInfo info , FsCmd cmd , string damageModifierCfg = "" , string buffCfg = "" )
        {
            var damageConfig = FsDamageModifierConfig.ParseToDamageModifierConfig(damageModifierCfg);
            var buffConfig = FsBuffCasterConfig.Parse(buffCfg);
            ProcessDamage(info,cmd,damageConfig,buffConfig);
        }
    
    
    }

}
