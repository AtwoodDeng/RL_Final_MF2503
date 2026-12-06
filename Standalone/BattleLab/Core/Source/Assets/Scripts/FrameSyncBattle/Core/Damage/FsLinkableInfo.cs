using System;
using UnityEngine;

namespace FrameSyncBattle
{
    public enum LinkableInfoType
    {
        None = 0,
        Damage = 1,
        Armor = 2,
        MpUse = 3,
        Buff = 4,
        Skill = 5,

        BuffSingleCaster = 100,
        DamageSingle = 101,

        SelectionDone = 102,  // 全局事件：选择完成（三选一/冒险）
        BattlePhase = 103,    // 全局事件：战斗阶段（开始/结束）
    }
    public class FsLinkableInfo
    {
        public virtual LinkableInfoType GetInfoType()
        {
            return LinkableInfoType.None;
        }

        public FsLinkableInfo parentInfo;
        // Live report attribution survives delayed impacts without retaining a pooled trigger event.
        public FsUnitLogic ReportOwner;
        public int infoDepth = 0;

        public FsDamageInfo GetParentDamageInfo()
        {
            if ( parentInfo == null || parentInfo.GetInfoType() != LinkableInfoType.Damage )
                return null;

            return parentInfo as FsDamageInfo;
        }

        public int GetInfoDepth()
        {
            return infoDepth;
        }

        public void SetParentInfo( FsLinkableInfo pInfo )
        {
            parentInfo = pInfo;
            ReportOwner = pInfo?.ReportOwner;
            if ( pInfo != null )
                infoDepth = parentInfo.infoDepth + 1;
        }

        /// <summary>
        /// 重置链引用（池化对象回收时调用）。若不清空 parentInfo，回收后的对象仍持有旧链引用，
        /// 复用后可能使 parentInfo 链成环，导致 FsChainSnapshot.Build / DoParentLinkCheck 上溯时死循环直至内存溢出。
        /// </summary>
        protected void ResetLink()
        {
            parentInfo = null;
            ReportOwner = null;
            infoDepth = 0;
        }

        public FsLinkableInfo GetParentInfo() 
        {
            return parentInfo;
        }

        virtual public FsUnitLogic GetTarget()
        {
            return null;
        }

        virtual public FsUnitLogic GetSource()
        {
            return null;
        }
        
        virtual public string GetSourceSkillId()
        {
            return null;
        }
    }

    /// <summary>全局事件-选择类型</summary>
    public enum SelectionKind { SkillSelection, Adventure, ClassSelection, PropertySelection, JobSelection }

    /// <summary>全局事件-战斗阶段类型</summary>
    public enum BattlePhaseKind { BattleStart, BattleEnd }

    /// <summary>选择完成事件信息（三选一/冒险/流派选择）</summary>
    public class FsSelectionDoneInfo : FsLinkableInfo
    {
        public SelectionKind Kind;
        public bool IsRightSelected;     // 是否选了右侧选项（SkillSelection 用）
        public bool IsAdventureOption;   // 是否选了冒险/risk 选项（Adventure 用）
        public int LuckUpgradeLevel;                     // 所选选项的幸运升级等级（>0 = 幸运升级选项，SkillSelection 用）
        public ClassSelectionClassType ClassType;        // 所选流派类型（ClassSelection 用）
        public JobSelectionJobType JobType;              // 所选职业技能类型（JobSelection 用）
        // 事件专属负载
        public string AdventureId;
        public string SkillSelectionKey;

        public override LinkableInfoType GetInfoType() => LinkableInfoType.SelectionDone;
    }

    /// <summary>战斗阶段事件信息（BattleStart/BattleEnd）</summary>
    public class FsBattlePhaseInfo : FsLinkableInfo
    {
        public BattlePhaseKind Kind;
        public FsBattleWave_Team WinTeam; // 当前胜负队伍（BattleEnd 有效；BattleStart 一般为 None）

        public override LinkableInfoType GetInfoType() => LinkableInfoType.BattlePhase;
    }

}
