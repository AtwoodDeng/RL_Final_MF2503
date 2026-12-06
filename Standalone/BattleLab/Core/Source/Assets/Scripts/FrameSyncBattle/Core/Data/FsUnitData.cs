using Game.Hotfix;
using System;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>主体顶部使用模型本地坐标，双条下沿到该点的间距使用世界单位。</summary>
    public readonly struct FsStatusBarPlacement
    {
        public readonly Vector3 LocalAnchor;
        public readonly float Gap;

        public FsStatusBarPlacement(float x, float y, float gap)
        {
            LocalAnchor = new Vector3(x, y, 0f);
            Gap = gap;
        }
    }

    public class FsEntityInitData
    {
    }

    public class FsBulletInitData : FsEntityInitData
    {
        public FsUnitLogic Owner;
        public Vector3 MoveEuler;
        public float FlySpeed;
        public float LifeTime;
    }

    /// <summary>
    /// 实际构造一个单位对象的时候所需要的数据
    /// </summary>
    public class FsUnitInitData : FsEntityInitData
    {
        public string Id;
        public string Model;
        public string Name;
        public string Icon;
        public float ModelScale = 1f;
        public FsStatusBarPlacement? StatusBarPlacement;
        public string AttackDataId;
        public string[] InitSkills;
        public string[] InitSkillGroups;

        /// <summary>预置 SS（SkillSelection / ClassSelection 表 Key）。由 <see cref="FsUnitAdditionalSkillData"/> 透传；施加范围 = 本单位。</summary>
        public string[] InitSkillSelections;

        public string TargetInfo;
        public int ChaseType;
        /// <summary>P10BattleUnit.Tag：玩家 1~99 / 怪物 101+（101 普通 / 102 精英 / 103 BOSS）。</summary>
        public int Tag;
        public FsUnitPropertyData PropertyData;
        public BattlePositionID PositionID;
        /// <summary>
        /// Runtime summon attribution. Set to the creating unit; nested summons may point to another
        /// summon. Leave null for ordinary formation units, enemies and unowned environment effects.
        /// </summary>
        public FsUnitLogic DamageOwner;
        public string DeathVFX;
        public bool ResearchBoss;
        public bool ResearchPlayerOwned;
        public bool ResearchDefenseSnapshot;
        // Battle-start snapshot: equipment effects never depend on live inventory during replay.
        public EquipmentSetEffectDefinition[] EquipmentSetEffects;
        public bool EquipmentIsPhysicalAttack;
        public bool EquipmentAttackTypeCaptured;

        public FsUnitInitData SetPropertyData(FsUnitPropertyData propertyData)
        {
            this.PropertyData = propertyData;
            return this;
        }

        public FsUnitInitData SetPositionID(BattlePositionID positionID)
        {
            this.PositionID = positionID;
            return this;
        }

        public FsUnitInitData SetUnitType(FsUnitTypeData unitTypeData)
        {
            this.Id = unitTypeData.Id;
            this.Model = unitTypeData.Model;
            this.StatusBarPlacement = unitTypeData.StatusBarPlacement;
            this.Name = unitTypeData.Name;
            this.Icon = unitTypeData.Icon;
            this.ModelScale = 1f;
            this.TargetInfo = unitTypeData.TargetInfo;
            this.InitSkills = new string[unitTypeData.InitSkills.Length];
            Array.Copy(unitTypeData.InitSkills, this.InitSkills, this.InitSkills.Length);
            this.InitSkillGroups = new string[unitTypeData.InitSkillGroups.Length];
            Array.Copy(unitTypeData.InitSkillGroups, this.InitSkillGroups, this.InitSkillGroups.Length);
            // 预置 SS 不属于"单位类型配置"，在此初始化为空（随后由 FsUnitAdditionalSkillData 覆盖）
            this.InitSkillSelections = new string[0];
            this.ChaseType = unitTypeData.ChaseType;
            this.Tag = unitTypeData.Tag;
            this.DeathVFX = unitTypeData.DeathVFX;
            return this;
        }

        /// <summary>
        /// 合并额外技能到现有技能列表末尾
        /// </summary>
        public FsUnitInitData MergeExtraSkills(string[] extraSkills)
        {
            if (extraSkills == null || extraSkills.Length == 0) return this;
            var merged = new string[InitSkills.Length + extraSkills.Length];
            Array.Copy(InitSkills, 0, merged, 0, InitSkills.Length);
            Array.Copy(extraSkills, 0, merged, InitSkills.Length, extraSkills.Length);
            this.InitSkills = merged;
            return this;
        }

        /// <summary>
        /// 合并额外技能组到现有技能组列表末尾
        /// </summary>
        public FsUnitInitData MergeExtraSkillGroups(string[] extraSkillGroups)
        {
            if (extraSkillGroups == null || extraSkillGroups.Length == 0) return this;
            var merged = new string[InitSkillGroups.Length + extraSkillGroups.Length];
            Array.Copy(InitSkillGroups, 0, merged, 0, InitSkillGroups.Length);
            Array.Copy(extraSkillGroups, 0, merged, InitSkillGroups.Length, extraSkillGroups.Length);
            this.InitSkillGroups = merged;
            return this;
        }

        // /// <summary>
        // /// </summary>
        // /// <param name="otherSkill"></param>
        // /// <returns></returns>
        // public FsUnitInitData MergeSkills(string[] otherSkill)
        // {
        //     if (otherSkill == null) return this;
        //     string[] skills = new string[InitSkills.Length + otherSkill.Length];
        //     Array.Copy(InitSkills, 0, skills, 0, this.InitSkills.Length);
        //     Array.Copy(otherSkill, 0, skills, InitSkills.Length, otherSkill.Length);
        //     this.InitSkills = skills;
        //     return this;
        // }
    }

    public class FsUnitPropertyData
    {
        public int[] ResearchEffects;
        public int Level;
        public int HpMax;
        public int MpMax;
        public int Attack;
        public int MagicAttack;
        public int AttackInterval;
        public float HurtInterval;
        /**unit:m*/
        public float AttackRange;
        public int AttackSpeed;
        public int CriticalPct;
        public int CriticalBonus;
        public int CriticalPctDef;
        public int Accurate;
        public int Dodge;
        public int Defend;
        public int MagicDefend;
        public int PhysicsDmgPct;
        public int PhysicsDefPct;
        public int MagicDmgPct;
        public int MagicDefPct;
        public int AllDmgPct;
        public int AllDefPct;
        public int CauseHealPct;
        public int GetHealPct;
        public int EffectAccuratePct;
        public int EffectDefPct;
        public int MpRecoverRate;
        public int Star;
        /**unit:m*/
        public float MoveSpeed;

        public FsUnitPropertyData GetCopy()
        {
            return (FsUnitPropertyData) this.MemberwiseClone();
        }
        
    }

    /// <summary>
    /// 单位类型绑定的基础数据
    /// </summary>
    public class FsUnitTypeData
    {
        public string Id;
        public string Model;
        public FsStatusBarPlacement? StatusBarPlacement;
        public string Name;
        public string Icon;
        // public string AttackDataId;
        public string TargetInfo;
        public string[] InitSkills;
        public string[] InitSkillGroups;
        public int ChaseType;
        /// <summary>P10BattleUnit.Tag：玩家 1~99 / 怪物 101+（101 普通 / 102 精英 / 103 BOSS）。</summary>
        public int Tag;
        public string DeathVFX;

        // public FsUnitInitData ToInitData(FsUnitOverrideData overrideData = null)
        // {
        //     FsUnitInitData initData = new FsUnitInitData();
        //     initData.Id = Id;
        //     initData.Model = Model;
        //     initData.Name = Name;
        //     initData.Icon = Icon;
        //     initData.ModelScale = 1f;
        //     initData.TargetInfo = this.TargetInfo;
        //     initData.InitSkills = this.InitSkills;
        //     initData.InitSkillGroups = this.InitSkillGroups;
        //     // initData.AttackDataId = this.AttackDataId;
        //     if (overrideData != null)
        //     {
        //         // if (overrideData.ExtraSkills != null)
        //         //     initData.MergeSkills(overrideData.ExtraSkills);
        //         if (overrideData.OverridePropertyData != null)
        //             initData.PropertyData = overrideData.OverridePropertyData;
        //     }
        //     return initData;
        // }
    }
}
