using System;
using UnityEngine;

namespace FrameSyncBattle
{
    public enum SkillUseType
    {
        None = 0,
        BeforeCast = 1,
        AfterCast = 2,
    }

    public class FsSkillUseInfo : FsLinkableInfo
    {
        #region  LinkableInfo
        public override LinkableInfoType GetInfoType()
        {
            return LinkableInfoType.Skill;
        }

        public override FsUnitLogic GetTarget()
        {
            if ( Order != null && Order.CastTargets != null && Order.CastTargets.Count == 1 )
            {
                return Order.CastTargets[0];
            }

            return null;
        }

        public override FsUnitLogic GetSource()
        {
            return Source;
        }

        public override string GetSourceSkillId()
        {
            return Skill != null ? Skill.Key : null;
        }

        #endregion

        public SkillUseType Type { get; set; }

        public SkillBase Skill { get; set; }

        public FsUnitLogic Source;

        public SkillCastOrder Order;

        /// <summary>
        /// 初始化所有字段
        /// </summary>
        public void Init()
        {
            Type = SkillUseType.None;
            Skill = null;
            Source = null;
        }


        public FsSkillUseInfo BindSkill(SkillBase skill)
        {
            Skill = skill;
            return this;
        }


        #region 创建/回收

        private FsSkillUseInfo()
        {
            Init();
        }

        public static FsSkillUseInfo Create()
        {
            var result = Pool.Allocate();
            result.Init();
            return result;
        }
        public static FsSkillUseInfo Create(SkillUseType type,  SkillBase skill, SkillCastOrder order, FsLinkableInfo parentInfo = null)
        {
            var info = Create();
            info.Type = type;
            info.Skill = skill;
            info.Source = skill.Owner;
            info.Order = order;
            info.ReportOwner = order?.parentSnapshot?.ReportOwner ?? parentInfo?.ReportOwner;
            return info;
        }

        private static readonly FsSkillUseInfo Default = new FsSkillUseInfo();
        private void Reset()
        {
            ResetLink();
            CopyFrom(Default);
        }

        public void CopyFrom(FsSkillUseInfo target)
        {
            this.Type = target.Type;
            this.Skill = target.Skill;
            this.Source = target.Source;
            this.ReportOwner = target.ReportOwner;
        }

        #endregion

        
        #region Pool

        private static readonly Pool<FsSkillUseInfo> Pool = new SimplePool<FsSkillUseInfo>(FactoryMethod, ResetMethod);

        private static void ResetMethod(FsSkillUseInfo obj)
        {
            obj.Reset();
        }

        private static FsSkillUseInfo FactoryMethod()
        {
            return new FsSkillUseInfo();
        }

        #endregion
    }


    public partial class FsBattleLogic
    {
        public void ProcessBattleSkillUseInfo(FsSkillUseInfo info , FsCmd cmd )
        {
#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"$>>>>>>>>>>>>>>>>>>>>>>>>【技能施放】 类型{info.Type} 技能{info.Skill?.Key} 技能来源{info.Source?.DisplayName ?? ""} <<<<<<<<<<<<<<<<<<<$");
#endif

            if ( info.Type == SkillUseType.BeforeCast )
            {
                var evtI = GameEvent.Create<GE_AnyUnitCastSkillBefore>(cmd);
                evtI.SkillUseInfo = info;
                evtI.RaiseToBattle(this);
                evtI.Recycle();
            } else if ( info.Type == SkillUseType.AfterCast )
            {
                var evtI = GameEvent.Create<GE_AnyUnitCastSkillAfter>(cmd);
                evtI.SkillUseInfo = info;
                evtI.RaiseToBattle(this);
                evtI.Recycle();
            }

        }

    }
}
