using System;
using UnityEngine;

namespace FrameSyncBattle
{
    public class FsDamageSingleInfo : FsLinkableInfo
    {
        #region LinkableInfo

        public override LinkableInfoType GetInfoType()
        {
            return LinkableInfoType.DamageSingle;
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
            return Skill?.Key;
        }

        #endregion

        #region Data

        public FsDamageInfo ParentDamageInfo;
        public FsUnitLogic Source;
        public FsUnitLogic Target;
        public SkillBase Skill;
        public int SegmentIndex;
        public float FinalDamage;
        public FsDamageInfoProcessTag ProcessTags;
        public FsDamageType DamageType;

        #endregion


        #region  API

        public bool HasProcessTags( FsDamageInfoProcessTag targetTag )
        {
            return (ProcessTags & targetTag) > 0;
        }

        public bool HasBuff( FsBattleLogic battle, string buffKey )
        {
            if ( ParentDamageInfo == null )
                return false;
            return ParentDamageInfo.HasBuffAtIndex(battle,buffKey,SegmentIndex);
        }


        #endregion

        #region Init

        public void Init(FsDamageInfo parent, int segmentIndex)
        {
            ParentDamageInfo = parent;
            ReportOwner = parent?.ReportOwner;
            SegmentIndex = segmentIndex;

            if (parent != null)
            {
                Source = parent.Source;
                Target = parent.Target;
                Skill = parent.Skill;
                DamageType = parent.DamageType;
                FinalDamage = parent.FinalDamageList != null && segmentIndex < parent.FinalDamageList.Length
                    ? parent.FinalDamageList[segmentIndex]
                    : 0f;
                ProcessTags = parent.ProcessTagsList != null && segmentIndex < parent.ProcessTagsList.Length
                    ? parent.ProcessTagsList[segmentIndex]
                    : 0;
            }
            else
            {
                Source = null;
                Target = null;
                Skill = null;
                DamageType = FsDamageType.Physics;
                FinalDamage = 0f;
                ProcessTags = 0;
            }
        }

        #endregion

        #region Copy

        public FsDamageSingleInfo GetCopy()
        {
            FsDamageSingleInfo info = Create();
            info.CopyFrom(this);
            return info;
        }

        public void CopyFrom(FsDamageSingleInfo target)
        {
            ParentDamageInfo = target.ParentDamageInfo;
            ReportOwner = target.ReportOwner;
            Source = target.Source;
            Target = target.Target;
            Skill = target.Skill;
            SegmentIndex = target.SegmentIndex;
            FinalDamage = target.FinalDamage;
            ProcessTags = target.ProcessTags;
            DamageType = target.DamageType;
        }

        #endregion

        #region Reset

        public void Reset()
        {
            ResetLink();
            ParentDamageInfo = null;
            Source = null;
            Target = null;
            Skill = null;
            SegmentIndex = 0;
            FinalDamage = 0f;
            ProcessTags = 0;
            DamageType = FsDamageType.Physics;
        }

        #endregion

        #region Pool

        private static readonly Pool<FsDamageSingleInfo> Pool = new SimplePool<FsDamageSingleInfo>(FactoryMethod, ResetMethod);

        private static void ResetMethod(FsDamageSingleInfo obj)
        {
            obj.Reset();
        }

        private static FsDamageSingleInfo FactoryMethod()
        {
            return new FsDamageSingleInfo();
        }

        public static FsDamageSingleInfo Create()
        {
            return Pool.Allocate();
        }

        public static FsDamageSingleInfo Create(FsDamageInfo parent, int segmentIndex)
        {
            var info = Create();
            info.Init(parent, segmentIndex);
            return info;
        }

        public static void Remove(FsDamageSingleInfo info)
        {
            Pool.Recycle(info);
        }

        private static readonly FsDamageSingleInfo Default = new FsDamageSingleInfo();

        #endregion
    }
}
