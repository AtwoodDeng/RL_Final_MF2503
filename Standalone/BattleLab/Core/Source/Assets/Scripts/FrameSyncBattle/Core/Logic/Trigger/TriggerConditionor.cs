

using Game.Hotfix;

namespace FrameSyncBattle
{

    public abstract class TriggerConditionor
    {
        // public abstract TriggerResult CheckBuff(FsBattleLogic battle, FsDamageInfo dmgInfo, FsBuffCastInfo buffInfo );
        public abstract TriggerResult Check(FsBattleLogic battle, FsLinkableInfo parentInfo );
        public abstract void OnRemove( FsBattleLogic battle );
    }

    public class TriggerConditionorSkill : TriggerConditionor
    {
        private TriggerConditionData ConditionData;
        /// <summary>关联的 Unit（用于 Break 检查等）</summary>
        public FsUnitLogic Unit { get; private set; }
        /// <summary>关联的技能（用于 PCC 消费钩子等访问计数器）</summary>
        public SkillBase Skill { get; private set; }

        public override string ToString()
        {
            return $"TriggerConditionorSkill: {Skill.Key} {Unit?.DisplayName} {ConditionData}";
        }
        public TriggerConditionorSkill( FsUnitLogic unit, SkillBase skill ,TriggerConditionData conditionData)
        {
            this.Unit = unit;
            this.Skill = skill;
            this.ConditionData = conditionData;
        }

        public const int MaxParentLinkDepth = 256;

        public bool DoParentLinkCheck( FsLinkableInfo parentInfo )
        {
            FsLinkableInfo searchInfo = parentInfo;

            if ( Skill == null || string.IsNullOrEmpty( Skill.Key ) ) return true;

            int visited = 0;
            while( searchInfo != null )
            {
                // 异常长链或成环时拒绝触发；快照额外追加的标记也计入上限。
                if (visited++ >= MaxParentLinkDepth) return false;
                if ( searchInfo.GetSourceSkillId() == Skill.Key && searchInfo.GetSource() == Unit )
                    return false;
                searchInfo = searchInfo.parentInfo;
            }
            return true;
        }

        public bool DoUnitFilterCheck(FsBattleLogic battle, FsUnitLogic source , FsUnitLogic target , TriggerUnitFilter unitFilter)
        {
            switch ( unitFilter )
            {
                case TriggerUnitFilter.None:
                    return false;
                case TriggerUnitFilter.All:
                    return true;
                case TriggerUnitFilter.SelfAsSource:
                    if ( source == null ) return false;
                    return Unit == source;
                case TriggerUnitFilter.SelfAsTarget:
                    return Unit == target;
                case TriggerUnitFilter.SelfAsSourceAndFriendAsTarget:
                    return Unit != null && source == Unit && target != null
                        && battle.EntityService.IsFriend(Unit.TeamID, target.TeamID);
                case TriggerUnitFilter.EnermyAsSource:
                    if ( source == null ) return false;
                    return battle.EntityService.IsEnermy(Unit.TeamID, source.TeamID);
                case TriggerUnitFilter.FriendAsSource:
                    if ( source == null ) return false;
                    return battle.EntityService.IsFriend(Unit.TeamID, source.TeamID);
                case TriggerUnitFilter.OtherFriendAsSource:
                    if ( source == null ) return false;
                    return battle.EntityService.IsFriend(Unit.TeamID, source.TeamID) && Unit != source;
                case TriggerUnitFilter.FriendAsTarget:
                    return battle.EntityService.IsFriend(Unit.TeamID, target.TeamID);
                case TriggerUnitFilter.OtherFriendAsTarget:
                    return battle.EntityService.IsFriend(Unit.TeamID, target.TeamID) && Unit != target;
                case TriggerUnitFilter.EnermyAsTarget:
                    return battle.EntityService.IsEnermy(Unit.TeamID, target.TeamID);
            }
            return false;
        }

        
        public bool DoSkillCheck( FsBattleLogic battle , SkillBase skill , TriggerSkillFilter skillFilter)
        {
            if ( skill == null )
                return true;

            switch(skillFilter)
            {
                case TriggerSkillFilter.None:
                    return false;
                case TriggerSkillFilter.Always:
                    return true;
                case TriggerSkillFilter.IsAttackSkill:
                    return skill.SkillType == P10BattleSkillType.Attack;
                case TriggerSkillFilter.IsFinalSkill:
                    return skill.SkillType == P10BattleSkillType.Final;
                case TriggerSkillFilter.IsAttackOrFinalSkill:
                    return skill.SkillType == P10BattleSkillType.Attack || skill.SkillType == P10BattleSkillType.Final;
                case TriggerSkillFilter.IsPassiveSkill:
                    // 被动(3) 与 会触发技能的被动(4, 被动+子弹) 均视为被动，否则 SkillType=4 的被动伤害无法被"技能为被动"筛选器匹配
                    return skill.IsPassive;

                // —— 来源细分（被动再细分：角色base / 角色升级 / 团队·红蓝绿黄）——
                // 归属依据与伤害标签一致，统一走 P10SkillSourceClassifier（团队色权威 = ClassSelection.ClassType）。
                case TriggerSkillFilter.IsCharacterBasePassive:
                    return ClassifySourceKind(skill) == P10SkillSourceKind.CharacterBasePassive;
                case TriggerSkillFilter.IsCharacterUpgradePassive:
                    return ClassifySourceKind(skill) == P10SkillSourceKind.CharacterUpgradePassive;
                case TriggerSkillFilter.IsCharacterSkillPassive:
                    // 15 ∪ 16：不限 base / 升级
                    return ClassifySourceKind(skill).IsCharacterPassiveKind();
                case TriggerSkillFilter.IsTeamPassive:
                    return ClassifySourceKind(skill).IsTeamPassive();
                case TriggerSkillFilter.IsTeamRedPassive:
                    return ClassifySourceKind(skill) == P10SkillSourceKind.TeamPassiveRed;
                case TriggerSkillFilter.IsTeamBluePassive:
                    return ClassifySourceKind(skill) == P10SkillSourceKind.TeamPassiveBlue;
                case TriggerSkillFilter.IsTeamGreenPassive:
                    return ClassifySourceKind(skill) == P10SkillSourceKind.TeamPassiveGreen;
                case TriggerSkillFilter.IsTeamYellowPassive:
                    return ClassifySourceKind(skill) == P10SkillSourceKind.TeamPassiveYellow;

                case TriggerSkillFilter.IsCharacterSkill:
                    // 角色技能 = 普攻 ∪ 大招 ∪ 角色被动(base/升级)；**团队技能一律不算**
                    // （统一口径见 P10SkillSourceClassifier.IsCharacterSkill，与伤害标签同源）
                    return P10SkillSourceClassifier.IsCharacterSkill(skill);

                case TriggerSkillFilter.IsAutoRepairSkill:
                    // 特定技能筛选（按 Skill Key 写死，同 IsGhostAttack 的 SubKey 比对先例）
                    return skill.Key == "SKI_CSL_Heal_Repair";

                case TriggerSkillFilter.IsGhostAttack:
                    return skill.SkillSubKey == "ghost_atk";

                case TriggerSkillFilter.IsPocketLightning:
                    // 特定技能筛选（按 Skill Key 写死，同 IsAutoRepairSkill 先例）
                    return skill.Key == "SKI_CSL_Pass_PocketLightning";
                default:
                    return false;
            }
        }

        /// <summary>来源细分归类（与伤害标签同源）。</summary>
        private static P10SkillSourceKind ClassifySourceKind(SkillBase skill)
        {
            if (skill == null)
                return P10SkillSourceKind.None;

            return P10SkillSourceClassifier.Classify(skill.Key, skill.SkillType);
        }
        
        
        public bool DoUnitConditionCheck( FsBattleLogic battle , FsUnitLogic unit , TriggerUnitCondition unitCondition)
        {
            if ( unit == null )
                return true;

            switch( unitCondition )
            {
                case TriggerUnitCondition.None:
                    return false;
                case TriggerUnitCondition.Always:
                    return true;
                case TriggerUnitCondition.HealthLess50:
                    return unit.HpPercent <= 0.5f;
                case TriggerUnitCondition.HealthFull:
                    return unit.HpPercent >= 1f;
                case TriggerUnitCondition.NoArmor:
                    // 目标无护甲：与系统参数 X=40004（来源是否有护甲）同源口径，互为反向。
                    // 护甲入口 101/102 判的是 armorInfo.Target，即本次被结算护甲的单位。
                    return unit.ArmorCurrent <= 0;
                case TriggerUnitCondition.TargetInFrontRow:
                    // 目标位于前排：取当前有效行（入对抗组=组锚点行，未入组=自身阵位）；
                    // PositionManager 为空时回退 unit.PositionID.Row。
                    if (battle == null || battle.PositionManager == null)
                        return unit.PositionID.Row == BattlePositionRow.Front;
                    return battle.PositionManager.GetEffectiveRow(unit) == BattlePositionRow.Front;

                case TriggerUnitCondition.SourceInFrontRow:
                    // 来源位于前排：DoUnitConditionCheck 只收到事件目标，无法判断来源；
                    // 伤害路径在 CheckDamage/CheckSingleDamage 中用 DoSourceFrontRowCheck 特判。
                    return false;

                default:
                    return false;
            }
        }

        /// <summary>
        /// 判定事件来源（造成伤害的单位）是否位于前排。
        /// 行口径与 TargetInFrontRow 一致：入对抗组取组锚点行，未入组取自身阵位。
        /// </summary>
        public bool DoSourceFrontRowCheck(FsBattleLogic battle, FsUnitLogic source)
        {
            if (source == null)
                return false;
            if (battle == null || battle.PositionManager == null)
                return source.PositionID.Row == BattlePositionRow.Front;
            return battle.PositionManager.GetEffectiveRow(source) == BattlePositionRow.Front;
        }

        /// <summary>
        /// 判定事件来源（造成伤害的单位）是否持有指定 Buff（≥1 层）。
        /// 【典型用途】单位状态筛选器 7：伤害来源持有【机甲化】（钢铁之幸++）。
        /// Buff 不存在 / 来源为空 / 来源已退场（Handler 已释放）均返回 false，不报错。
        /// </summary>
        public bool DoSourceHoldsBuffCheck(FsBattleLogic battle, FsUnitLogic source, string buffKey)
        {
            if (battle == null || source == null || string.IsNullOrEmpty(buffKey))
                return false;
            return source.BuffHandler != null && source.BuffHandler.HasBuff(battle, buffKey);
        }

        /// <summary>
        /// 伤害路径的单位状态筛选：先处理「判定对象为来源」的条件，其余仍按事件目标判定（与原三目写法等价）。
        /// 新增来源类条件只需在这里加一个 case，CheckDamage / CheckSingleDamage 无需重复改动。
        /// </summary>
        private bool DoDamageUnitConditionCheck(FsBattleLogic battle, FsUnitLogic source, FsUnitLogic target)
        {
            switch (ConditionData.TriggerUnitCondition)
            {
                case TriggerUnitCondition.SourceInFrontRow:
                    return DoSourceFrontRowCheck(battle, source);
                case TriggerUnitCondition.SourceHoldsMechaBuff:
                    return DoSourceHoldsBuffCheck(battle, source, FsBuffSingleCasterInfo.CritMechaBuffKey);
                case TriggerUnitCondition.SourceHoldsStar:
                    return DoSourceHoldsBuffCheck(battle, source, "BUF_CSL_Ulta_Judgment")
                        || DoSourceHoldsBuffCheck(battle, source, "BUF_CSL_Ulta_Judgment_Lv2");
                default:
                    return DoUnitConditionCheck(battle, target, ConditionData.TriggerUnitCondition);
            }
        }

        /// <summary>
        /// 目标是否处于眩晕：读取独立眩晕状态（FsUnitStateFlag.Stun）。
        /// 2026-12-01 起不再用 Disarm + Root + Silence 组合推断，避免三种控制互相误判。
        /// </summary>
        public static bool IsStunned(FsUnitLogic unit)
        {
            if (unit == null || unit.StateFlags == null)
                return false;
            return unit.StateFlags.HasAnyState(FsUnitStateFlag.Stun);
        }

        
        public bool DoDamageSpecialCheck( FsBattleLogic battle , FsDamageInfo damageInfo , TriggerTypeSpecialCondition typeSpecialCondition)
        {
            switch(typeSpecialCondition)
            {
                case TriggerTypeSpecialCondition.None:
                    return false;
                case TriggerTypeSpecialCondition.AlwaysTrue:
                    return true;
                case TriggerTypeSpecialCondition.Damage_IsPhysics:
                    return damageInfo.DamageType == FsDamageType.Physics;
                case TriggerTypeSpecialCondition.Damage_IsMagic:
                    return damageInfo.DamageType == FsDamageType.Magic;
                case TriggerTypeSpecialCondition.Damage_IsHoly:
                    return damageInfo.DamageType == FsDamageType.Holy;
                case TriggerTypeSpecialCondition.Damage_IsCrit:
                    return damageInfo.GetCriticalDamageCount() > 0;
                case TriggerTypeSpecialCondition.Damage_IsMiss:
                    return damageInfo.GetMissDamageCount() > 0;
                case TriggerTypeSpecialCondition.Damage_IsDot:
                    return damageInfo.HasTags(FsDamageInfoTag.IsDotDamage);
                case TriggerTypeSpecialCondition.Damage_CastBleedingBuff:
                    var buffKey = FsBuffSingleCasterInfo.BleedingBuffKey;
                    // 兼容 BUF_black_bleeding_lv2/3... 等级变体：按 UniqueId/GroupId 判族。
                    return damageInfo.HasBuffFamily(battle, buffKey);
                case TriggerTypeSpecialCondition.DamageHitCountGE5:
                    // 当前一次伤害结算的总段数 > 5（DmgCnt = InitDmgCnt + ExtraDmgCnt，含 DMO 额外段数；与 DMO X 参数 1007 同口径）
                    return damageInfo.DmgCnt >= 5;
                case TriggerTypeSpecialCondition.DamageHitCountGE3:
                    return damageInfo != null && damageInfo.DmgCnt >= 3;
                case TriggerTypeSpecialCondition.Damage_FromTrojanBuff:
                    // 本次伤害由【木马】(BUF_CSL_Heal_MaliciousCode) 打出：
                    // SourceBuffKey 是 DOT 跳伤判型键（优先 Buff UniqueId、为空回退 Buff Key），木马 UniqueId 为空 → 等于 Buff Key。
                    // 与 10010（本次伤害成功施加了流血 buff）不同，本条件判"伤害由该 buff 打出"。
                    return damageInfo.SourceBuffKey == FsBuffSingleCasterInfo.TrojanBuffKey;
                case TriggerTypeSpecialCondition.Counter_ReachedMax:
                    // 持有技能的被动计数器达到上限才放行（未配 PCA 的技能 counter 恒为 0，恒不满足）
                    return Skill != null && Skill.GetPassiveCounter() >= Skill.GetPassiveCounterMax() && Skill.GetPassiveCounterMax() > 0;
                case TriggerTypeSpecialCondition.Damage_FromNurseInfection:
                    return damageInfo != null && damageInfo.SourceBuffKey == "BUF_nurse_poison";
                case TriggerTypeSpecialCondition.TargetIsStunned:
                    return damageInfo != null && IsStunned(damageInfo.Target);
                case TriggerTypeSpecialCondition.Damage_SourceHoldsBuffFromOwner:
                    // 来源（攻击者）持有由本技能拥有者施加的 Buff，且本次伤害为物理伤害
                    if (damageInfo == null || damageInfo.DamageType != FsDamageType.Physics)
                        return false;
                    var buffOwner = Skill?.Owner;
                    var attacker = damageInfo.Source;
                    if (buffOwner == null || attacker == null || attacker.BuffHandler == null)
                        return false;
                    bool holds = false;
                    attacker.BuffHandler.ForEachBuff((buff) =>
                    {
                        if (buff.Source == buffOwner) holds = true;
                    });
                    return holds;
                default : 
                    return false;
            }
        }


        
        public bool DoSingleDamageSpecialCheck( FsBattleLogic battle , FsDamageSingleInfo singleDamageInfo , TriggerTypeSpecialCondition typeSpecialCondition)
        {
            switch(typeSpecialCondition)
            {
                case TriggerTypeSpecialCondition.None:
                    return false;
                case TriggerTypeSpecialCondition.AlwaysTrue:
                    return true;
                case TriggerTypeSpecialCondition.Damage_IsPhysics:
                    return singleDamageInfo.DamageType == FsDamageType.Physics;
                case TriggerTypeSpecialCondition.Damage_IsMagic:
                    return singleDamageInfo.DamageType == FsDamageType.Magic;
                case TriggerTypeSpecialCondition.Damage_IsHoly:
                    return singleDamageInfo.DamageType == FsDamageType.Holy;
                case TriggerTypeSpecialCondition.Damage_IsCrit:
                    return singleDamageInfo.HasProcessTags(FsDamageInfoProcessTag.IsCritical);
                case TriggerTypeSpecialCondition.Damage_IsMiss:
                    return singleDamageInfo.HasProcessTags(FsDamageInfoProcessTag.IsMiss);
                case TriggerTypeSpecialCondition.Damage_CastBleedingBuff:
                    {
                        var buffKey = FsBuffSingleCasterInfo.BleedingBuffKey;
                        return singleDamageInfo.HasBuff(battle,buffKey);
                    }
                case TriggerTypeSpecialCondition.Damage_FromTrojanBuff:
                    // 单段伤害路径（入口 61/62）：取父伤害的 SourceBuffKey 比对（口径同 DoDamageSpecialCheck 的 10012）
                    return singleDamageInfo.ParentDamageInfo != null
                        && singleDamageInfo.ParentDamageInfo.SourceBuffKey == FsBuffSingleCasterInfo.TrojanBuffKey;
                case TriggerTypeSpecialCondition.Damage_FromNurseInfection:
                    return singleDamageInfo != null && singleDamageInfo.ParentDamageInfo != null
                        && singleDamageInfo.ParentDamageInfo.SourceBuffKey == "BUF_nurse_poison";
                case TriggerTypeSpecialCondition.TargetIsStunned:
                    return singleDamageInfo != null && IsStunned(singleDamageInfo.Target);
                default : 
                    return false;
            }
        }

        public bool DoBuffSpecialCheck( FsBattleLogic battle , FsBuffCastInfo buffCastInfo , TriggerTypeSpecialCondition typeSpecialCondition )
        {
            switch(typeSpecialCondition)
            {
                case TriggerTypeSpecialCondition.None:
                    return false;
                case TriggerTypeSpecialCondition.AlwaysTrue:
                    return true;
                case TriggerTypeSpecialCondition.Buff_IsBadBuff:
                    return buffCastInfo.IsBadBuff( battle );
                case TriggerTypeSpecialCondition.Buff_IsGoodBuff:
                    return buffCastInfo.IsGoodBuff( battle );
                case TriggerTypeSpecialCondition.Buff_IsBadFromCharacterSkill:
                    // 有害（口径同 20002）且来源技能是「绑定英雄的角色技能」（团队流派/怪物/事件技能不算）
                    return buffCastInfo.IsBadBuff( battle )
                        && P10SkillSourceClassifier.IsHeroBoundCharacterSkill(buffCastInfo.SourceSkill);
                default :
                    return false;
            }
        }

        public bool DoSingleBuffSpecialCheck(FsBattleLogic battle, FsBuffSingleCasterInfo singleBuffInfo, TriggerTypeSpecialCondition typeSpecialCondition)
        {
            switch (typeSpecialCondition)
            {
                case TriggerTypeSpecialCondition.None:
                    return false;
                case TriggerTypeSpecialCondition.AlwaysTrue:
                    return true;
                case TriggerTypeSpecialCondition.Buff_IsBadBuff:
                    return singleBuffInfo.GetIsBadBuff(battle);
                case TriggerTypeSpecialCondition.Buff_IsGoodBuff:
                    return singleBuffInfo.GetIsGoodBuff(battle);
                case TriggerTypeSpecialCondition.Buff_IsBadFromCharacterSkill:
                    // 有害（口径同 20002）且来源技能是「绑定英雄的角色技能」（团队流派/怪物/事件技能不算）
                    return singleBuffInfo.GetIsBadBuff(battle)
                        && P10SkillSourceClassifier.IsHeroBoundCharacterSkill(singleBuffInfo.SourceSkill);
                case TriggerTypeSpecialCondition.Buff_IsLighting:
                    return singleBuffInfo.FinalBuffKey != null && singleBuffInfo.FinalBuffKey == FsBuffSingleCasterInfo.LightingBuffKey;
                case TriggerTypeSpecialCondition.Buff_ReapplySameGroup:
                    // 重复施加：本次 Buff 的独立组（UniqueId）在本次施加前已存在于目标身上
                    // （需挂在入口 35 BeforeSingleBuffAdd：成功判定后、新 Buff 入账前）
                    return singleBuffInfo.IsReapplySameUniqueId(battle);
                case TriggerTypeSpecialCondition.Buff_IsBlueDefect:
                    // 本次施加的 buffKey 是 blue（黑客）的【缺陷】之一（原始版或强化版）；
                    // FinalBuffKey 为空 / 非缺陷 → false（不误触发）
                    return FsBuffSingleCasterInfo.IsBlueDefect(singleBuffInfo.FinalBuffKey);
                case TriggerTypeSpecialCondition.Buff_IsTrojan:
                    // 本次施加的单个 buff 就是【木马】（与 20003 Lighting 同族的写死 Key 比对）；
                    // FinalBuffKey 为 SBM 改写后的 key（入口 34/35/36），为空 → false
                    return singleBuffInfo.FinalBuffKey != null && singleBuffInfo.FinalBuffKey == FsBuffSingleCasterInfo.TrojanBuffKey;
                case TriggerTypeSpecialCondition.Buff_IsCritMark:
                    // 本次施加的单个 buff 就是【野性记忆】（红暴击 20009；与 20006 木马同族的写死 Key 比对）；
                    // FinalBuffKey 为 SBM 改写后的 key（入口 34/35/36），为空 → false
                    return singleBuffInfo.FinalBuffKey != null && singleBuffInfo.FinalBuffKey == FsBuffSingleCasterInfo.CritMarkBuffKey;
                case TriggerTypeSpecialCondition.Buff_IsWormVirusAtMaxLayer:
                {
                    // 本次施加的单个 buff 是【蠕虫病毒】，且目标在施加前的层数已达 MaxLayerCount
                    // （入口 35：成功判定后、新 Buff 入账前；36 时已入账会恒真，不适用）。
                    if (battle == null
                        || singleBuffInfo.Target == null
                        || singleBuffInfo.FinalBuffKey == null
                        || singleBuffInfo.FinalBuffKey != FsBuffSingleCasterInfo.WormVirusBuffKey)
                    {
                        return false;
                    }

                    var wormVirusData = battle.DataService.GetBuffData(FsBuffSingleCasterInfo.WormVirusBuffKey);
                    if (wormVirusData == null)
                        return false;

                    return singleBuffInfo.Target.GetBuffCountByUniqueId(wormVirusData.UniqueId)
                           >= wormVirusData.MaxLayerCount;
                }
                default:
                    return false;
            }
        }

        /// <summary>
        /// 是否「获得能量」类结算：RecoverFromSkillResume(11) / RecoverFromSkillEffect(12) /
        /// RecoverFromKill(13) / RecoverFromDamage(14)；与消耗类（UseForSkillCost 1 / UseByBuff 2）互斥。
        /// </summary>
        public static bool IsMpRecoverType( MpUseType type )
        {
            return type == MpUseType.RecoverFromSkillResume
                || type == MpUseType.RecoverFromSkillEffect
                || type == MpUseType.RecoverFromKill
                || type == MpUseType.RecoverFromDamage;
        }

        public bool DoUseMpSpecialCheck( FsBattleLogic battle , FsMpUseInfo mpInfo , TriggerTypeSpecialCondition typeSpecialCondition )
        {
            switch(typeSpecialCondition)
            {
                case TriggerTypeSpecialCondition.None:
                    return false;
                case TriggerTypeSpecialCondition.AlwaysTrue:
                    return true;
                case TriggerTypeSpecialCondition.UseMP_IsRecoverSkill:
                    return mpInfo.Type == MpUseType.RecoverFromSkillResume;
                case TriggerTypeSpecialCondition.UseMP_IsUseSkill:
                    return mpInfo.Type == MpUseType.UseForSkillCost;
                case TriggerTypeSpecialCondition.UseMP_IsSkillExtraRecover:
                    // 命名遗留：实际只判定「因击杀恢复法力」；维持既有行为不变
                    return mpInfo.Type == MpUseType.RecoverFromKill;

                // ── 「获得能量」判定（30004~30007）：纯新增分支，不影响上面 30001~30003 ──
                case TriggerTypeSpecialCondition.UseMP_IsRecoverAny:
                    return IsMpRecoverType( mpInfo.Type );
                case TriggerTypeSpecialCondition.UseMP_IsRecoverSkillEffect:
                    return mpInfo.Type == MpUseType.RecoverFromSkillEffect;
                case TriggerTypeSpecialCondition.UseMP_IsRecoverDamage:
                    return mpInfo.Type == MpUseType.RecoverFromDamage;
                case TriggerTypeSpecialCondition.UseMP_IsRecoverPositive:
                    // 回能系且本次实际回能 > 0；入口 41 数值尚未计算（finalMp = 0）→ 恒 false，仅入口 42 有意义
                    return IsMpRecoverType( mpInfo.Type ) && mpInfo.GetMpChange() > 0;
                default : 
                    return false;
            }
        }

        public bool DoArmorSpecialCheck( FsBattleLogic battle , FsArmorInfo armorInfo , TriggerTypeSpecialCondition typeSpecialCondition )
        {
            switch(typeSpecialCondition)
            {
                case TriggerTypeSpecialCondition.None:
                    return false;
                case TriggerTypeSpecialCondition.AlwaysTrue:
                    return true;
                case TriggerTypeSpecialCondition.Armor_IsAtk:
                    return armorInfo.Skill?.SkillType == P10BattleSkillType.Attack;
                case TriggerTypeSpecialCondition.Armor_IsFinal:
                    return armorInfo.Skill?.SkillType == P10BattleSkillType.Final;
                case TriggerTypeSpecialCondition.Armor_IsPassive:
                    return armorInfo.Skill?.IsPassive == true;
                case TriggerTypeSpecialCondition.Armor_IsPositiveGrant:
                    return armorInfo != null && armorInfo.ArmorStep == FsArmorStep.After
                        && armorInfo.FinalArmor > 0;
                default : 
                    return false;
            }
        }

        
        public bool DoSkillUseSpecialCheck( FsBattleLogic battle , FsSkillUseInfo skillUseInfo , TriggerTypeSpecialCondition typeSpecialCondition )
        {
            switch(typeSpecialCondition)
            {
                case TriggerTypeSpecialCondition.None:
                    return false;
                case TriggerTypeSpecialCondition.AlwaysTrue:
                    return true;
                default : 
                    return false;
            }
        }
        public override TriggerResult Check(FsBattleLogic battle, FsLinkableInfo parentInfo)
        {
            if ( parentInfo.GetInfoType() == LinkableInfoType.Damage )
            {
                return CheckDamage(battle, parentInfo as FsDamageInfo);
            }
            else if ( parentInfo.GetInfoType() == LinkableInfoType.MpUse )
            {
                return CheckUseMp(battle, parentInfo as FsMpUseInfo);
            }else if ( parentInfo.GetInfoType() == LinkableInfoType.Armor)
            {
                return CheckArmor(battle, parentInfo as FsArmorInfo);
            }else if ( parentInfo.GetInfoType() == LinkableInfoType.Buff)
            {
                return CheckBuff(battle, parentInfo as FsBuffCastInfo);
            }else if ( parentInfo.GetInfoType() == LinkableInfoType.BuffSingleCaster)
            {
                return CheckSingleBuff(battle, parentInfo as FsBuffSingleCasterInfo);
            }else if ( parentInfo.GetInfoType() == LinkableInfoType.DamageSingle)
            {
                return CheckSingleDamage(battle, parentInfo as FsDamageSingleInfo);
            }else if ( parentInfo.GetInfoType() == LinkableInfoType.Skill)
            {
                return CheckSkillUse(battle, parentInfo as FsSkillUseInfo);
            }
            else
            {
                return TriggerResult.GetFail();
            }
        }

        public  TriggerResult CheckDamage(FsBattleLogic battle, FsDamageInfo dmgInfo)
        {
            var unitFilterResult = DoUnitFilterCheck(battle, dmgInfo.Source , dmgInfo.Target , ConditionData.UnitFilter);
            var skillResult = DoSkillCheck(battle, dmgInfo.Skill, ConditionData.TriggerSkillFilter);
            var unitCheckResult = DoDamageUnitConditionCheck(battle, dmgInfo.Source, dmgInfo.Target);
            var specialResult = DoDamageSpecialCheck(battle, dmgInfo, ConditionData.TriggerTypeSpecialCondition);
            var parentLinkResult = DoParentLinkCheck(dmgInfo);

#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,$"【条件检查】伤害检查 ({Skill.Key})  目标 {dmgInfo.Target?.Id} 来源 {dmgInfo.Source?.Id} | 检查结果: {skillResult & unitFilterResult & unitCheckResult & specialResult & parentLinkResult} | 技能检查 {skillResult} 单位筛选 {unitFilterResult} 单位条件 {unitCheckResult} 特殊条件 {specialResult} 链检查 {parentLinkResult}");
#endif 
            return TriggerResult.GetResult(unitFilterResult,skillResult,unitCheckResult,specialResult,parentLinkResult);
            
        }

        
        public  TriggerResult CheckSkillUse(FsBattleLogic battle, FsSkillUseInfo skillInfo)
        {
            var skillResult = DoSkillCheck(battle, skillInfo.Skill, ConditionData.TriggerSkillFilter);
            var unitFilterResult = DoUnitFilterCheck(battle, skillInfo.GetSource() , skillInfo.GetTarget() , ConditionData.UnitFilter);
            var unitCheckResult = DoUnitConditionCheck(battle, skillInfo.GetTarget() , ConditionData.TriggerUnitCondition);
            var specialResult = DoSkillUseSpecialCheck(battle, skillInfo, ConditionData.TriggerTypeSpecialCondition);
            var parentLinkResult = DoParentLinkCheck(skillInfo);
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle,$"【条件检查】使用技能 ({Skill.Key})  来源 {skillInfo.Source?.Id} | 检查结果: {skillResult & unitFilterResult & unitCheckResult & specialResult & parentLinkResult} | 技能检查 {skillResult} 单位筛选 {unitFilterResult} 单位条件 {unitCheckResult} 特殊条件 {specialResult} 链检查 {parentLinkResult}" );
#endif 
            return TriggerResult.GetResult(unitFilterResult,skillResult,unitCheckResult,specialResult,parentLinkResult);
        }

        public  TriggerResult CheckBuff(FsBattleLogic battle, FsBuffCastInfo buffInfo)
        {
            var skillResult = DoSkillCheck(battle, buffInfo.GetParentDamageInfo()?.Skill, ConditionData.TriggerSkillFilter);
            var unitFilterResult = DoUnitFilterCheck(battle, buffInfo.Source , buffInfo.Target , ConditionData.UnitFilter);
            var unitCheckResult = DoUnitConditionCheck(battle, buffInfo.Target, ConditionData.TriggerUnitCondition);
            var specialResult = DoBuffSpecialCheck(battle, buffInfo, ConditionData.TriggerTypeSpecialCondition);
            var parentLinkResult = DoParentLinkCheck(buffInfo);
#if UNITY_EDITOR
                FsBattleLogUnity.Log(battle,$"【条件检查】BUFF检查 ({Skill.Key})  目标 {buffInfo.Target?.Id} 来源 {buffInfo.Source?.Id} | 检查结果: {skillResult & unitFilterResult & unitCheckResult & specialResult} | 技能检查 {skillResult} 单位筛选 {unitFilterResult} 单位条件 {unitCheckResult} 特殊条件 {specialResult} 链检查 {parentLinkResult}" );
#endif 
            return TriggerResult.GetResult(unitFilterResult,skillResult,unitCheckResult,specialResult,parentLinkResult);
        }

        public  TriggerResult CheckSingleBuff(FsBattleLogic battle, FsBuffSingleCasterInfo singleBuffInfo)
        {
            var skillResult = DoSkillCheck(battle, singleBuffInfo.SourceSkill, ConditionData.TriggerSkillFilter);
            var unitFilterResult = DoUnitFilterCheck(battle, singleBuffInfo.Source, singleBuffInfo.Target, ConditionData.UnitFilter);
            var unitCheckResult = DoUnitConditionCheck(battle, singleBuffInfo.Target, ConditionData.TriggerUnitCondition);
            var specialResult = DoSingleBuffSpecialCheck(battle, singleBuffInfo, ConditionData.TriggerTypeSpecialCondition);
            var parentLinkResult = DoParentLinkCheck(singleBuffInfo);
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle, $"【条件检查】SingleBuff检查 ({Skill.Key}) 目标 {singleBuffInfo.Target?.Id} 来源 {singleBuffInfo.Source?.Id} | 检查结果: {skillResult & unitFilterResult & unitCheckResult & specialResult & parentLinkResult} | 技能检查 {skillResult} 单位筛选 {unitFilterResult} 单位条件 {unitCheckResult} 特殊条件 {specialResult} 链检查 {parentLinkResult}");
#endif
            return TriggerResult.GetResult(unitFilterResult, skillResult, unitCheckResult, specialResult, parentLinkResult);
        }

        public TriggerResult CheckSingleDamage(FsBattleLogic battle, FsDamageSingleInfo singleDamageInfo)
        {
            var skillResult = DoSkillCheck(battle, singleDamageInfo.Skill, ConditionData.TriggerSkillFilter);
            var unitFilterResult = DoUnitFilterCheck(battle, singleDamageInfo.Source, singleDamageInfo.Target, ConditionData.UnitFilter);
            var unitCheckResult = DoDamageUnitConditionCheck(battle, singleDamageInfo.Source, singleDamageInfo.Target);
            var specialResult = DoSingleDamageSpecialCheck(battle, singleDamageInfo, ConditionData.TriggerTypeSpecialCondition);
            var parentLinkResult = DoParentLinkCheck(singleDamageInfo);
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle, $"【条件检查】SingleDamage检查 ({Skill.Key}) 目标 {singleDamageInfo.Target?.Id} 来源 {singleDamageInfo.Source?.Id} | 检查结果: {skillResult & unitFilterResult & unitCheckResult & specialResult & parentLinkResult} | 技能检查 {skillResult} 单位筛选 {unitFilterResult} 单位条件 {unitCheckResult} 特殊条件 {specialResult} 链检查 {parentLinkResult}");
#endif
            return TriggerResult.GetResult(unitFilterResult, skillResult, unitCheckResult, specialResult, parentLinkResult);
        }

        public  TriggerResult CheckUseMp(FsBattleLogic battle, FsMpUseInfo mpInfo)
        {
            var unitFilterResult = DoUnitFilterCheck(battle, mpInfo.Source , mpInfo.Target , ConditionData.UnitFilter);
            var skillResult = DoSkillCheck(battle, mpInfo.Skill, ConditionData.TriggerSkillFilter);
            var unitCheckResult = DoUnitConditionCheck(battle, mpInfo.Target, ConditionData.TriggerUnitCondition);
            var specialResult = DoUseMpSpecialCheck(battle, mpInfo, ConditionData.TriggerTypeSpecialCondition);
            var parentLinkResult = DoParentLinkCheck(mpInfo);
            
            
            #if UNITY_EDITOR
                FsBattleLogUnity.Log(battle,$"【条件检查】MP使用检查 ({Skill.Key}) 目标 {mpInfo.Target?.Id} 来源 {mpInfo.Source?.Id} | 检查结果: {skillResult & unitFilterResult & unitCheckResult & specialResult & parentLinkResult} | 技能检查 {skillResult} 单位筛选 {unitFilterResult} 单位条件 {unitCheckResult} 特殊条件 {specialResult} 链检查 {parentLinkResult}");
            #endif 
            
            // UnityEngine.Debug.Log($"[Trigger UseMP]Check UseMP Result {skillResult}  UnitFilterResult {unitFilterResult} UnitCheckResult {unitCheckResult} SpecialResult {specialResult} Target {mpInfo.Target?.Id}");
            return TriggerResult.GetResult(unitFilterResult,skillResult,unitCheckResult,specialResult,parentLinkResult);
        }

        public  TriggerResult CheckArmor( FsBattleLogic battle , FsArmorInfo armorInfo )
        {
            var unitFilterResult = DoUnitFilterCheck(battle, armorInfo.Source , armorInfo.Target , ConditionData.UnitFilter);
            var skillResult = DoSkillCheck(battle, armorInfo.Skill, ConditionData.TriggerSkillFilter);
            var unitCheckResult = DoUnitConditionCheck(battle, armorInfo.Target, ConditionData.TriggerUnitCondition);
            var specialResult = DoArmorSpecialCheck(battle, armorInfo, ConditionData.TriggerTypeSpecialCondition);
            var parentLinkResult = DoParentLinkCheck(armorInfo);
            
            #if UNITY_EDITOR
                FsBattleLogUnity.Log(battle,$"【条件检查】护甲检查 ({Skill.Key}) 目标 {armorInfo.Target?.Id} 来源 {armorInfo.Source?.Id} | 检查结果: {skillResult & unitFilterResult & unitCheckResult & specialResult & parentLinkResult} |  技能检查 {skillResult} 单位筛选 {unitFilterResult} 单位条件 {unitCheckResult} 特殊条件 {specialResult} 链检查 {parentLinkResult}");
            #endif 
            return TriggerResult.GetResult(unitFilterResult,skillResult,unitCheckResult,specialResult,parentLinkResult);
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            Unit = null;
            Skill = null;
        }

    }

    /// <summary>
    /// 全局事件条件器：不持有 Unit/Skill，仅做特殊条件筛选。
    /// UnitFilter / SkillFilter / UnitCondition / ParentLink 一律判通过。
    /// </summary>
    public class TriggerConditionorGlobalEvent : TriggerConditionor
    {
        private TriggerConditionData ConditionData;

        public TriggerConditionorGlobalEvent(TriggerConditionData data)
        {
            ConditionData = data;
        }

        public override TriggerResult Check(FsBattleLogic battle, FsLinkableInfo parentInfo)
        {
            bool specialPass;
            switch (ConditionData.TriggerTypeSpecialCondition)
            {
                case TriggerTypeSpecialCondition.None:
                    specialPass = false;
                    break;
                case TriggerTypeSpecialCondition.AlwaysTrue:
                    specialPass = true;
                    break;
                case TriggerTypeSpecialCondition.Selection_SkillSelection_Right:
                case TriggerTypeSpecialCondition.Selection_Adventure_Risk:
                case TriggerTypeSpecialCondition.Selection_SkillSelection_LuckyUpgrade:
                case TriggerTypeSpecialCondition.Selection_Class_Red:
                case TriggerTypeSpecialCondition.Selection_Class_Blue:
                case TriggerTypeSpecialCondition.Selection_Class_Green:
                case TriggerTypeSpecialCondition.Selection_Class_Yellow:
                    specialPass = DoSelectionSpecialCheck(battle, parentInfo as FsSelectionDoneInfo, ConditionData.TriggerTypeSpecialCondition);
                    break;
                case TriggerTypeSpecialCondition.BattleEnd_WinTeam_Player:
                case TriggerTypeSpecialCondition.BattleEnd_WinTeam_Enermy:
                    specialPass = DoBattlePhaseSpecialCheck(battle, parentInfo as FsBattlePhaseInfo, ConditionData.TriggerTypeSpecialCondition);
                    break;
                default:
                    specialPass = false;
                    break;
            }

            // 单位/技能/单位状态/链：全局事件一律通过；仅特殊条件参与
            return TriggerResult.GetResult(true, true, true, specialPass, true);
        }

        public override void OnRemove(FsBattleLogic battle)
        {
        }

        public bool DoSelectionSpecialCheck(FsBattleLogic battle, FsSelectionDoneInfo info, TriggerTypeSpecialCondition c)
        {
            switch (c)
            {
                case TriggerTypeSpecialCondition.Selection_SkillSelection_Right:
                    return info != null && info.Kind == SelectionKind.SkillSelection && info.IsRightSelected;
                case TriggerTypeSpecialCondition.Selection_Adventure_Risk:
                    return info != null && info.Kind == SelectionKind.Adventure && info.IsAdventureOption;
                case TriggerTypeSpecialCondition.Selection_SkillSelection_LuckyUpgrade:
                    return info != null && info.Kind == SelectionKind.SkillSelection && info.LuckUpgradeLevel > 0;
                case TriggerTypeSpecialCondition.Selection_Class_Red:
                    return info != null && info.Kind == SelectionKind.ClassSelection && info.ClassType == ClassSelectionClassType.RedCrit;
                case TriggerTypeSpecialCondition.Selection_Class_Blue:
                    return info != null && info.Kind == SelectionKind.ClassSelection && info.ClassType == ClassSelectionClassType.BlueUltimate;
                case TriggerTypeSpecialCondition.Selection_Class_Green:
                    return info != null && info.Kind == SelectionKind.ClassSelection && info.ClassType == ClassSelectionClassType.GreenRecovery;
                case TriggerTypeSpecialCondition.Selection_Class_Yellow:
                    return info != null && info.Kind == SelectionKind.ClassSelection && info.ClassType == ClassSelectionClassType.YellowPassive;
                default:
                    return false;
            }
        }

        public bool DoBattlePhaseSpecialCheck(FsBattleLogic battle, FsBattlePhaseInfo info, TriggerTypeSpecialCondition c)
        {
            if (info == null) return false;
            switch (c)
            {
                case TriggerTypeSpecialCondition.BattleEnd_WinTeam_Player:
                    return info.Kind == BattlePhaseKind.BattleEnd && info.WinTeam == FsBattleWave_Team.PlayerTeam;
                case TriggerTypeSpecialCondition.BattleEnd_WinTeam_Enermy:
                    return info.Kind == BattlePhaseKind.BattleEnd && info.WinTeam == FsBattleWave_Team.EnermyTeam;
                default:
                    return false;
            }
        }
    }

}
