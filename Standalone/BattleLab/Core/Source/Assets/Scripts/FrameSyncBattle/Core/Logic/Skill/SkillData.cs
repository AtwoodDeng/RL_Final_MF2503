namespace FrameSyncBattle
{
    public enum SkillEffectType
    {
        None,
        DefaultSkill,
        ModifyDamage,
        CastBuff,
        Property,
        TeamProperty,
        ModifyBuff,
        ModifySingleBuff,
        SkillUse,
    }
    /// <summary>
    /// 技能静态数据 来自配置
    /// </summary>
    public class SkillAnimationData
    {
        public string Key;
        public string GroupKey;
        public string Name;
        virtual public SkillEffectType EffectType => SkillEffectType.None;
    }
    
    // public class SkillData_ModifyDamage : SkillAnimationData
    // {
    //     public string targetSkill;
    //     public string targetSkill1;
    //     public string targetSkill2;
    //     public string targetSkill3;

    //     public FsDamageModifierConfig damageModifierConfig; 

    //     public bool IsTargetSkill( string skillKey )
    //     {
    //         return skillKey == targetSkill || skillKey == targetSkill1 || skillKey == targetSkill2 || skillKey == targetSkill3;
    //     }
    //     public override SkillEffectType EffectType => SkillEffectType.ModifyDamage;

    // }

    // public class SkillData_CastBuff : SkillAnimationData
    // {
    //     public string targetSkill;
    //     public string targetSkill1;
    //     public string targetSkill2;
    //     public string targetSkill3;

    //     public FsBuffModifierConfig castBuffModifierConfig;

    //     public bool IsSelectedSkill( string skillKey )
    //     {
    //         return skillKey == targetSkill || skillKey == targetSkill1 || skillKey == targetSkill2 || skillKey == targetSkill3;
    //     }
    //     public override SkillEffectType EffectType => SkillEffectType.CastBuff;

    // }

    // public class SkillData_BuffModify : SkillAnimationData
    // {
    //     public FsBuffModifierConfig BuffModifyConfig;
    //     public override SkillEffectType EffectType => SkillEffectType.ModifyBuff;
    // }

    // public class SkillData_SingleBuffModify : SkillAnimationData
    // {
    //     public FsSingleBuffModifierConfig SingleBuffModifyConfig;
    //     public override SkillEffectType EffectType => SkillEffectType.ModifySingleBuff;
    // }

    // public class SkillData_TeamProperty : SkillAnimationData
    // {
    //     public FsUnitPropertyModifyConfig propertyModifyConfig;
    //     public override SkillEffectType EffectType => SkillEffectType.TeamProperty;
        
    // }

}