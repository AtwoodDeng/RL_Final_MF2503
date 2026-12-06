using Game.Hotfix;
using GameFramework.Data;
using GameFramework.Fsm;
using PassiveInfo = FrameSyncBattle.FsBattleSkillParameterData_DefaultSkill.PassiveInfo;

namespace FrameSyncBattle
{

    public enum TriggerEntry
    {

        /// <summary>
        /// 无
        /// </summary>
        None = 0,
        /// <summary>
        /// 造成伤害前 I 阶段
        /// </summary>
        BeforeDamageI = 1,
        BeforeDamageII = 2,
        BeforeReceiveDamage = 3,
        AfterDamageI = 4,
        AfterDamageII = 5,
        UnitBeKilled = 6,

        /// <summary>
        /// D7 护甲被击破（GE_AnyUnitArmorBroken）—— 伤害族特例，与 UnitBeKilled 同层
        /// 【触发时机】某次伤害结算把目标护甲从 &gt; 0 打到 &lt;= 0 之后（护甲/HP 已落地，早于 D4 伤害后结算与死亡结算）
        /// 【语义】Source = 击破者（该次伤害的来源单位，通常是敌人），Target = 被破甲单位
        /// 【不触发】负值 [ARM] 削减、回合开始护甲衰减、ClearArmor 清甲（均非伤害路径）
        /// </summary>
        ArmorBroken = 7,

        BeforeHeal = 21,
        BeforeReceiveHeal = 22,
        AfterHeal = 23,

        BeforeCastBuffB1 = 30,
        BeforeCastBuffB2 = 31,
        AfterCastBuffB3 = 32,
        
        BeforeSingleBuffCheck = 33,
        AfterSingleBuffCheck = 34,
        BeforeSingleBuffAdd = 35,
        AfterSingleBuffAdd = 36,

        BeforeUseMp = 41,
        AfterUseMp = 42,

        BeforeCastSkill = 51,
        AfterCastSkill = 52,

        // Single Damage 
        BeforeSingleDamage = 61,
        AfterSingleDamage = 62,

        // 全局事件入口（不绑定单位/技能）
        ClassSkillSelected = 70,   // 流派（职业）三选一完成
        SkillSelectionDone = 71,   // 技能三选一完成
        PropertySelectionDone = 72,   // 属性三选一完成
        ThreeSelectDone = 73,      // 三选一完成, 包含了流派，技能，属性 
        JobSkillSelected = 74,     // 职业技能（JobSelection）三选一完成
        /// <summary>
        /// 单角色属性三选一完成（AutoGen=6 / CharacterProperty=9 共用）：
        /// 卡绑定单个角色、结算只作用于该角色，区别于全队属性入口 PropertySelectionDone=72。
        /// </summary>
        SinglePropertySelectionDone = 75,
        AdventureSelectDone = 81,  // 冒险选择完成
        BattleStart = 91,          // 每波战斗开始
        BattleEnd = 92,            // 每波战斗结束

        // 护甲触发入口（单位级，值在 100 之后，与全局事件 70-92 区分；参考治疗 21-23）
        BeforeArmor = 101,         // 护甲结算前（GE_AnyUnitArmorBefore，对应 BeforeHeal=21）
        AfterArmor = 102,          // 护甲结算后（GE_AnyUnitArmorAfter，对应 AfterHeal=23）


    }

    public enum TriggerSkillFilter
    {
        /// <summary>
        /// 无
        /// </summary>
        None = 0,
        /// <summary>
        /// 总是触发
        /// </summary>
        Always = 1,

        /// <summary>
        /// 是否攻击技能
        /// </summary>
        IsAttackSkill = 11,
        /// <summary>
        /// 是否是大招技能
        /// </summary>
        IsFinalSkill = 12,
        /// <summary>
        /// 是否是大招技能
        /// </summary>
        IsAttackOrFinalSkill = 13,
        /// <summary>
        /// 是否是被动技能
        /// </summary>
        IsPassiveSkill = 14,

        // —— 来源细分筛选器（被动再细分，见 P10SkillSourceKind）——
        // 15~17 = 角色块（base / 升级 / 并集），18~22 = 团队块（不限色 / 红 / 蓝 / 绿 / 黄）。
        /// <summary>
        /// 技能为角色base技能被动（英雄原生被动，含解锁卡解锁出来的原生被动）
        /// </summary>
        IsCharacterBasePassive = 15,
        /// <summary>
        /// 技能为角色升级技能被动（个人三选一升级卡授予的被动）
        /// </summary>
        IsCharacterUpgradePassive = 16,
        /// <summary>
        /// 技能为角色技能被动 = 15 ∪ 16（不限 base / 升级）
        /// </summary>
        IsCharacterSkillPassive = 17,
        /// <summary>
        /// 技能为团队被动（任意流派色）
        /// </summary>
        IsTeamPassive = 18,
        /// <summary>
        /// 技能为团队红被动（暴击）
        /// </summary>
        IsTeamRedPassive = 19,
        /// <summary>
        /// 技能为团队蓝被动（大招）
        /// </summary>
        IsTeamBluePassive = 20,
        /// <summary>
        /// 技能为团队绿被动（恢复）
        /// </summary>
        IsTeamGreenPassive = 21,
        /// <summary>
        /// 技能为团队黄被动（被动）
        /// </summary>
        IsTeamYellowPassive = 22,
        /// <summary>
        /// 技能为角色技能 = 普通攻击 ∪ 大招 ∪ 角色被动(base) ∪ 角色升级被动 —— **不含团队/流派被动**（SKI_CSL_*）。
        /// 【判定口径】走 P10SkillSourceClassifier（与伤害标签同源，团队色权威 = ClassSelection.ClassType）：
        ///             NormalAttack / FinalSkill / CharacterBasePassive / CharacterUpgradePassive 命中，TeamPassive* 不命中。
        /// 【典型用途】「只有角色自身技能造成伤害时才结算」的效果：既有 1（总是）会连流派被动一起放行，
        ///             11/12 只盖普攻/大招，14 只盖被动，都无法一次覆盖「普攻+大招+角色被动」并排除流派被动。
        /// </summary>
        IsCharacterSkill = 23,

        /// <summary>
        /// 技能为自动修复（SKI_CSL_Heal_Repair）—— 与 IsGhostAttack 同族的「特定技能」筛选器，按 Skill Key 写死比对。
        /// 【典型用途】绿恢复「自动修复+·持续治疗」：自动修复被施放后才给自己挂持续治疗，
        ///             用「任何技能后」(1) 无法排除其它技能，需按具体技能 Key 筛选。
        /// </summary>
        IsAutoRepairSkill = 31,

        /// <summary> 
        /// 是否是 ghost_atk 技能。
        /// 原值 21；全表扫描确认 26 张 P10 表中 SkillFilter 列与 [TRI] 配置第 3 段均无 21 引用，
        /// 为让 15~22 成为连续的「被动细分块」而改为 20001。
        /// 注意：TriggerTypeSpecialCondition 里的 2xxxx 是**另一个字段**（TypeSpecialFilter）的取值，两者不冲突。
        /// </summary>
        IsGhostAttack = 20001,

        /// <summary>
        /// 技能为【口袋闪电】（SKI_CSL_Pass_PocketLightning）—— 与 IsAutoRepairSkill 同族的「特定技能」筛选器，按 Skill Key 写死比对。
        /// 【典型用途】黄被动「口袋闪电+」：只放大口袋闪电自身的伤害（DMO 按被动计数器成长），
        ///             不放大迷你斩击 / 角色被动 / 普攻 / 大招；「口袋闪电++」用它判断"口袋闪电造成伤害后"再追加相邻溅射。
        /// 【为什么需要】tmpl_mod_dmg 生成的修正技能能定向指定技能但不注册被动计数器，现有筛选器又只能按技能类型/来源细分过滤。
        /// 【注意】TriggerTypeSpecialCondition 里的 20002 是「减益 buff」，属**另一个字段**（TypeSpecialFilter），两者不冲突。
        /// </summary>
        IsPocketLightning = 20002,
    }

    public enum TriggerUnitCondition
    {
        None = 0 ,
        Always = 1,
        HealthLess50 = 2,

        /// <summary>
        /// 目标无护甲（Target.ArmorCurrent &lt;= 0）—— 与系统参数 X=40004「来源是否有护甲」同源口径、互为反向
        /// 【判定对象】事件的目标单位（护甲入口 101/102 即本次被结算护甲的那个单位）
        /// 【典型用途】大招发甲时只给"当前无护甲"的队友追加护甲：入口 101（护甲结算前）逐目标判定，
        ///             且该事件早于本次 ReceiveArmor，读到的是"本体发甲之前"的护甲值
        /// 【空目标】目标为 null 时按既有约定直接判过（见 TriggerConditionor.DoUnitConditionCheck 早退）
        /// </summary>
        NoArmor = 3,

        /// <summary>
        /// 目标满血（Target.HpPercent &gt;= 1.0）
        /// 【判定对象】事件的目标单位（治疗入口 23 即本次被治疗的友方单位，Hp 已结算完毕）
        /// 【空目标】目标为 null 时按既有约定直接判过
        /// </summary>
        HealthFull = 4,

        /// <summary>
        /// 目标位于前排（当前有效行 == Front）
        /// 【判定对象】事件的目标单位（伤害入口 4/5 即本次受击单位）
        /// 【行口径】取 PositionManager.GetEffectiveRow：入对抗组时为组锚点行，未入组为自身阵位；
        ///           PositionManager 为空时回退 unit.PositionID.Row
        /// 【典型用途】「友方前排受到普攻/大招伤害后」类触发器：入口 4/5 + 单位筛选 32（友方作为目标）+ 本单位条件
        /// 【空目标】目标为 null 时按既有约定直接判过（见 TriggerConditionor.DoUnitConditionCheck 早退）
        /// </summary>
        TargetInFrontRow = 5,

        /// <summary>
        /// 事件来源位于前排（当前有效行 == Front）
        /// 【判定对象】事件的来源单位（伤害入口 4/5 即造成伤害的英雄/召唤物）
        /// 【行口径】与 TargetInFrontRow 一致，取 PositionManager.GetEffectiveRow
        /// 【典型用途】「友方前排单位造成伤害后」类触发器：入口 5 + 单位筛选 33（其他友方作为来源）+ 本单位条件
        /// 【特殊】本条件在 CheckDamage/CheckSingleDamage 中由来源单位特判，DoUnitConditionCheck 只收到目标时返回 false
        /// </summary>
        SourceInFrontRow = 6,

        /// <summary>
        /// 伤害来源持有【机甲化】（BUF_CSL_Crit_Bless）：本次伤害的来源单位身上存在该 Buff（≥1 层）即通过。
        /// 【判定对象】事件来源（攻击者）——伤害路径在 CheckDamage / CheckSingleDamage 中由来源特判取 dmgInfo.Source；
        ///            其他入口 DoUnitConditionCheck 只收到目标 → 恒 false。
        /// 【典型用途】红暴击「钢铁之幸++」：持有【机甲化】的单位暴击时，本次伤害物理增伤 +60%
        ///            （入口 3 D3 + 本条件 + 10004 暴击）。
        /// 【写死 Key 先例】与 20006 木马、技能筛选 31 自动修复同族；机甲化改名/改 Key 时须同步
        ///            FsBuffSingleCasterInfo.CritMechaBuffKey。
        /// </summary>
        SourceHoldsMechaBuff = 7,

        /// <summary>
        /// 伤害来源持有【星空】（BUF_CSL_Ulta_Judgment 或升级版 BUF_CSL_Ulta_Judgment_Lv2，≥1 层即通过）。
        /// 【判定对象】事件来源（攻击者）——伤害路径在 CheckDamage / CheckSingleDamage 中由来源特判；
        ///            其他入口 DoUnitConditionCheck 只收到目标 → 恒 false。
        /// 【典型用途】蓝大招「星空++」：友方持有星空时，其魔法伤害法术增伤指数 +0.6
        ///            （入口 1 D1 + 单位筛选 31 友方作为来源 + 本条件 + act_mod_dmg [DMO]{202#600}）。
        /// 【写死 Key 先例】与 7 机甲化同族；星空改名/改 Key 时须同步 TriggerConditionor。
        /// </summary>
        SourceHoldsStar = 8,
    }

    
    public enum TriggerTypeSpecialCondition
    {
        None = 0 ,
        AlwaysTrue = 1,

        Damage_IsPhysics = 10001,
        Damage_IsMagic = 10002,
        Damage_IsHoly = 10003,
        Damage_IsCrit = 10004,
        Damage_IsMiss = 10005,
        Damage_IsDot = 10006,   // 新增：伤害带 IsDotDamage 标签（持续伤害/Dot）

        Damage_CastBleedingBuff = 10010,

        DamageHitCountGE5 = 10011,   // 新增：当前一次伤害结算的段数 >= 5（DmgCnt = InitDmgCnt + ExtraDmgCnt，与 DMO X 参数 1007 同口径）

        /// <summary>
        /// 本次伤害由【木马】（BUF_CSL_Heal_MaliciousCode）打出：取 FsDamageInfo.SourceBuffKey（DOT 跳伤判型键，
        /// 优先 Buff UniqueId、为空回退 Buff Key）与 FsBuffSingleCasterInfo.TrojanBuffKey 比对，把木马 DOT 与流血/中毒等其它 DOT 区分开。
        /// 【与 10010 的区别】Damage_CastBleedingBuff(10010) 判的是「本次伤害结算成功施加了流血 buff」，
        /// 不是「伤害由流血打出」；本条件判的是后者。
        /// 【入口】伤害类（1~6 走本条件；61/62 单段伤害走 DoSingleDamageSpecialCheck 的同名分支）。
        /// </summary>
        Damage_FromTrojanBuff = 10012,
        // 普通感染的持续伤害；各等级 Buff 共用 UniqueId = BUF_nurse_poison。
        Damage_FromNurseInfection = 10015,

        /// <summary>
        /// 本次伤害的目标处于【眩晕】状态。
        /// 【判定口径】目标 StateFlags 同时持有 Disarm + Root + Silence（即 tmpl_stun 的挂载组合），
        ///             与 P10Buff_Stun.OnAttach 同源，避免把单独的定身/沉默误判为眩晕。
        /// 【入口】伤害类（1~6）走 DoDamageSpecialCheck；单段伤害 61/62 走 DoSingleDamageSpecialCheck。
        /// </summary>
        TargetIsStunned = 10016,

        // 本次结算总段数 >= 3，包含 DMO 加段；需要最终段数时挂伤害前 II（入口 2）。
        DamageHitCountGE3 = 10014,

        // Buff 相关事件 

        Buff_IsGoodBuff = 20001,
        Buff_IsBadBuff = 20002,
        Buff_IsLighting = 20003,
        /// <summary>
        /// 本次施放的单个 Buff，其【独立组 UniqueId】在本次施加**前**已存在于目标身上
        /// （即"重复施加 / 叠层"；首次施加不触发；独立组为空恒为 false）。
        /// 判定时机：入口 35（BeforeSingleBuffAdd）——成功判定已通过、新 Buff 尚未入账；
        /// 入口 34 在成功判定之前（未命中也会通过），入口 36 时新 Buff 已入账（恒为 true），均不适用。
        /// </summary>
        Buff_ReapplySameGroup = 20004,

        /// <summary>
        /// 本次施放的单个 Buff 的 Key 属于 blue（黑客）的【缺陷】之一
        /// （BUF_blue_A/B/C，及「缺陷植入+·加深」经 [SBM] 修改类型 8 重定向出的强化版 BUF_blue_A/B/C_pow，
        /// 见 FsBuffSingleCasterInfo.BlueDefectBuffKeys）。
        /// 判定时机：仅对单个 Buff 类入口（33/34/35/36）有意义；其他入口恒返回 false。
        /// </summary>
        Buff_IsBlueDefect = 20005,

        /// <summary>
        /// 本次施加的单个 Buff 就是【木马】（`BUF_CSL_Heal_MaliciousCode`）。
        /// 判定：singleBuffInfo.FinalBuffKey == FsBuffSingleCasterInfo.TrojanBuffKey（与 20003 Lighting 同族的"某具体 buff"比对）。
        /// 【入口】单 buff 类入口 33/34/35/36；⚠️ 33/34 在**成功率判定之前**（未命中也会通过），
        /// 判"确实挂上了木马"请用 35（成功判定后、入账前）或 36（已入账）。仅单 buff 路径有效。
        /// </summary>
        Buff_IsTrojan = 20006,

        /// <summary>
        /// 本次施加的 Buff 为**有害**（BuffFlagTags.IsBad，口径同 20002）**且**其来源技能是**角色技能**。
        /// 【角色技能口径】= 普通攻击 ∪ 大招 ∪ 角色被动(base/升级)，且技能必须**绑定英雄**
        ///   （技能参数 HeroId 命中英雄表 HeroStarSkill.HeroID）；因此团队/流派技能（HeroId=0）、
        ///   怪物技能（HeroId=怪物 ID，不在英雄表）、事件/契约类无归属技能均**不命中**。
        ///   判定统一走 P10SkillSourceClassifier（与伤害标签同源）。
        /// 【无技能来源】SourceSkill 为空（战前 Buff、系统/装备直接施加）→ 不命中。
        /// 【入口】Buff 类 31/32 与单个 Buff 类 33~36 均有效；⚠️ 与 20002 同样，33/34 在成功率判定之前
        ///   （未命中也会通过），判「确实挂上了」请用 35/36。
        /// </summary>
        Buff_IsBadFromCharacterSkill = 20007,

        /// <summary>
        /// 「来源持有由本技能拥有者施加的 Buff」：本次伤害的来源单位（攻击者）身上存在任意一条
        /// Buff.Source == 本技能 Owner 的有效 Buff，且本次伤害为物理伤害。
        /// 【判定对象】伤害事件的 Source（攻击者）与 Skill.Owner（施加 Buff 的施法者）
        /// 【入口】伤害类（1~6）；非伤害入口恒为 false
        /// 【典型用途】铃音「星梦演唱会+·助演」：持有铃音 Buff 的友方造成物理伤害时铃音回能
        /// </summary>
        Damage_SourceHoldsBuffFromOwner = 20008,

        /// <summary>
        /// 本次施加的单个 Buff 就是【野性记忆】（BUF_CSL_Crit_Claw_Phys）。
        /// 判定：singleBuffInfo.FinalBuffKey == FsBuffSingleCasterInfo.CritMarkBuffKey
        ///       （与 20003 Lighting / 20006 木马同族的「某具体 buff」写死 Key 比对；FinalBuffKey 为 SBM 改写后的 key）。
        /// 【入口】单 buff 类入口 33/34/35/36；⚠️ 33/34 在**成功率判定之前**（未命中也会通过），
        ///         判"确实挂上了野性记忆"请用 35（成功判定后、入账前）或 36（已入账）。仅单 Buff 路径有效。
        /// 【典型用途】红暴击「野性记忆++」：印记施加/刷新时，给目标挂 Boost Buff（攻速+35%、暴击+35%）。
        /// </summary>
        Buff_IsCritMark = 20009,

        /// <summary>
        /// 本次施加的单个 Buff 是【蠕虫病毒】（BUF_worm_virus），且目标当前层数已达 MaxLayerCount。
        /// 判定：singleBuffInfo.FinalBuffKey == FsBuffSingleCasterInfo.WormVirusBuffKey，
        ///       且 Target.GetBuffCountByUniqueId(BuffData.UniqueId) >= BuffData.MaxLayerCount。
        /// 【入口】单 buff 类入口 35（BeforeSingleBuffAdd：成功判定后、新 Buff 入账前）；
        ///         36 时新 Buff 已入账，层数饱和会恒为 true，不适用。
        /// 【用途】教皇副本被动 II：友方施加【蠕虫病毒】满层溢出时回血 + 获得【病毒提升】。
        /// </summary>
        Buff_IsWormVirusAtMaxLayer = 20010,

        // MP 相关事件
        UseMP_IsRecoverSkill = 30001,
        UseMP_IsUseSkill = 30002,
        /// <summary>
        /// 【命名遗留，勿按字面理解】实际判定的是「因击杀恢复法力」（MpUseType.RecoverFromKill = 13）。
        /// 为保持现网配置行为不变，此处只澄清注释，判定逻辑不动。
        /// </summary>
        UseMP_IsSkillExtraRecover = 30003,

        // ── 「获得能量」（回能）判定：30004~30007（纯新增，不影响 30001~30003）──

        /// <summary>
        /// 任意「获得能量」：RecoverFromSkillResume(11) / RecoverFromSkillEffect(12) / RecoverFromKill(13) / RecoverFromDamage(14)。
        /// 【互斥】不含 UseForSkillCost(1)（施放技能消耗）与 UseByBuff(2)。
        /// 【入口】41（BeforeUseMp）、42（AfterUseMp）均有效。
        /// 【配表提示】「我获得能量」用单位筛选 22（SelfAsTarget）；13/14 的 Source 不是收能者（且 13 的 Source 已阵亡），
        ///              用 21（SelfAsSource）会收不到这两类。
        /// </summary>
        UseMP_IsRecoverAny = 30004,
        /// <summary>
        /// 因技能效果恢复法力：MpUseType.RecoverFromSkillEffect(12)，
        /// 即 [MPU] 结算的那一笔（act_mp 动作 / 主动技能子弹命中）。
        /// 【入口】41、42 均有效。
        /// </summary>
        UseMP_IsRecoverSkillEffect = 30005,
        /// <summary>
        /// 因受伤恢复法力：MpUseType.RecoverFromDamage(14)（受击回能，数值取自战斗设置 MpRecoverFromDamageNormal/Final）。
        /// 【结算归属】Source = 攻击者，Target = 受击者（收能者）→ 监听方需用单位筛选 22（SelfAsTarget）。
        /// </summary>
        UseMP_IsRecoverDamage = 30006,
        /// <summary>
        /// 「确实获得了能量」= 回能系（11/12/13/14）且本次实际回能 finalMp &gt; 0。
        /// 【为什么与 30004 合并语义】TRI 只有一个特殊条件槽，写不出「30004 且 正值」；
        ///   需要排除「被清零 / 被夹到 0 的回能」时用本条件。
        /// 【入口 41 恒为 false】入口 41（BeforeUseMp）时数值尚未计算（finalMp = 0），仅在入口 42（AfterUseMp）判定有效。
        /// </summary>
        UseMP_IsRecoverPositive = 30007,

        // 护甲相关事件
        Armor_IsAtk = 40001,
        Armor_IsFinal = 40002,
        Armor_IsPassive = 40003,
        // 仅护甲结算后判定正值发放；不是上限截断后的实际入账增量。
        Armor_IsPositiveGrant = 40004,

        // 全局事件特殊条件
        Selection_SkillSelection_Right = 50001,  // SkillSelection 选择右侧选项
        Selection_Adventure_Risk      = 50002,  // Adventure 选择冒险/risk 选项
        Selection_SkillSelection_LuckyUpgrade = 50003,  // SkillSelection 选择了幸运升级选项（LuckUpgradeLevel > 0）

        // 流派选择（ClassSelection）颜色特殊条件
        Selection_Class_Red   = 50011,  // 流派选择选了红幸运（ClassSelectionClassType.RedCrit）
        Selection_Class_Blue  = 50012,  // 流派选择选了蓝大招（BlueUltimate）
        Selection_Class_Green = 50013,  // 流派选择选了绿治疗（GreenRecovery）
        Selection_Class_Yellow = 50014, // 流派选择选了黄被动（YellowPassive）

        BattleEnd_WinTeam_Player      = 51003,  // 战斗结束，玩家胜利
        BattleEnd_WinTeam_Enermy      = 51004,  // 战斗结束，敌人胜利

        // 计数器相关事件
        Counter_ReachedMax = 70001,   // 被动计数器达到最大（counter >= max，且 max > 0）
        
    }

    /// <summary>
    /// 触发器触发来源类别判断
    /// </summary>
    public enum TriggerUnitFilter
    {
        /// <summary>
        /// 无
        /// </summary>
        None = 0,
        /// <summary>
        /// 所有单位
        /// </summary>
        All = 1,
        /// <summary>
        /// 自身
        /// </summary>
        SelfAsSource = 21,
        SelfAsTarget = 22,
        // 自身施放且目标为友方；例如 AfterHeal 排除给敌人的治疗。
        SelfAsSourceAndFriendAsTarget = 23,
        /// <summary>
        /// 友方
        /// </summary>
        FriendAsSource = 31,
        FriendAsTarget = 32,
        OtherFriendAsSource = 33,
        OtherFriendAsTarget = 34,
        /// <summary>
        /// 敌方
        /// </summary>
        EnermyAsSource = 41,
        EnermyAsTarget = 42,
    }

    // public enum TriggerRule
    // {
    //     /// <summary>
    //     /// 无
    //     /// </summary>
    //     None = 0,
    //     Always = 1,
    //     /// <summary>
    //     /// 概率
    //     /// </summary>
    //     Poperbility = 2,
    //     Counter = 3,
    // }

    public enum ActionType
    {
        None = 0,
        CastBuff = 1,
        CastSkill = 2,
        CastSkillByDamage = 3,
        CastBuffByDamage = 15,
        UseMp = 4,
        Armor = 5,
        ModifyDamage = 11,
        ModifyUseMp = 12,
        ModifyBuff = 13,
        ModifySingleBuff = 14,
        CastSkillYellow = 20,
        PassiveCounter = 21,   // v2: 被动计数器 (PCA 递增 / PCS 递减)，由 TriggerPassiveCounterData 携带 amount/mode
        ApplyProperty = 22,    // 全局事件：给角色附加 TeamProperty 技能（属性修改）
        ApplyPropertyConfig = 23, // 被动技能 act_property：施放属性修改 PMO（[PMO] 3 段）
        ApplyTeamProperty = 24,   // 团队资源一次性施放（act_team_property）：直调 ApplyTeamPropertyModify
    }

    
    public interface IP10TriggerConfigParse
    {
        void P10TriggerDataParse(string config);
    }

    public struct TriggerConditionData
    {
        public TriggerEntry TriggerEntry { get; set; }
        public TriggerUnitFilter UnitFilter { get; set; }
        public TriggerSkillFilter TriggerSkillFilter { get; set; }
        public TriggerUnitCondition TriggerUnitCondition { get; set; }
        public TriggerTypeSpecialCondition TriggerTypeSpecialCondition { get; set; }

        public override string ToString()
        {
            return $"TriggerEntry: {TriggerEntry}, UnitFilter: {UnitFilter}, TriggerSkillFilter: {TriggerSkillFilter}, TriggerUnitCondition: {TriggerUnitCondition}, TriggerTypeSpecialCondition: {TriggerTypeSpecialCondition}";
        }

        // public TriggerRule TriggerRule { get; set; }
        // public int RuleInt1 { get; set; }

        public static TriggerConditionData Default = new TriggerConditionData(){
            TriggerEntry = TriggerEntry.None,
            UnitFilter = TriggerUnitFilter.None,
            TriggerSkillFilter = TriggerSkillFilter.None,
            TriggerUnitCondition = TriggerUnitCondition.None,
            TriggerTypeSpecialCondition = TriggerTypeSpecialCondition.None,
        };
         public void Parse( DRP10BattleTrigger triggerConfig )
        {
            if ( !string.IsNullOrEmpty( triggerConfig.TriggerConditionConfig) )
            {
                Parse(triggerConfig.TriggerConditionConfig);
            }else
            {
                UnitFilter = (TriggerUnitFilter)triggerConfig.UnitFilter;
                TriggerEntry = (TriggerEntry)triggerConfig.TriggerEntry;
                TriggerSkillFilter = (TriggerSkillFilter)triggerConfig.SkillFilter;
                TriggerUnitCondition = (TriggerUnitCondition)triggerConfig.UnitCondition;
                TriggerTypeSpecialCondition = (TriggerTypeSpecialCondition)triggerConfig.TypeSpecialFilter;
                // TriggerRule = (TriggerRule)triggerConfig.Rule;
                // RuleInt1 = triggerConfig.RuleInt1;
            }
        }

        public void Parse( string triggerConfig )
        {
            var trigger = P10ConfigUtils.P10ParseConfig(triggerConfig,P10ConfigUtils.p10TriggerConditionConfigTag);

            if ( trigger == null || trigger.Length != 1 )
            {
                FsDebug.LogError($"TriggerConditionData Parse Error: {triggerConfig}");
                return;
            }

            var tmp = P10ConfigUtils.Split2ConfigProperty(trigger[0]);

            TriggerEntry = (TriggerEntry)int.Parse(tmp[0]);
            UnitFilter = (TriggerUnitFilter)int.Parse(tmp[1]);
            TriggerSkillFilter = (TriggerSkillFilter)int.Parse(tmp[2]);
            TriggerUnitCondition = (TriggerUnitCondition)int.Parse(tmp[3]);
            TriggerTypeSpecialCondition = (TriggerTypeSpecialCondition)int.Parse(tmp[4]);
            
            // var tmp = triggerConfig.Split('#');
            // TriggerEntry = (TriggerEntry)int.Parse(tmp[0]);
            // UnitFilter = (TriggerUnitFilter)int.Parse(tmp[1]);
            // TriggerSkillFilter = (TriggerSkillFilter)int.Parse(tmp[2]);
            // TriggerUnitCondition = (TriggerUnitCondition)int.Parse(tmp[3]);
            // TriggerTypeSpecialCondition = (TriggerTypeSpecialCondition)int.Parse(tmp[4]);
        }

        public static TriggerConditionData CreateBeforeDamage()
        {
            return new TriggerConditionData
            {
                TriggerEntry = TriggerEntry.BeforeDamageI,
                UnitFilter = TriggerUnitFilter.SelfAsSource,
                TriggerSkillFilter = TriggerSkillFilter.Always,
                TriggerUnitCondition = TriggerUnitCondition.Always,
                TriggerTypeSpecialCondition = TriggerTypeSpecialCondition.AlwaysTrue,
                // TriggerRule = TriggerRule.None,
                // RuleInt1 = 0,
            };
        }

    }

    public class TriggerActionData
    {
        public string ActionConfig { get; set; }
        public string SelectorConfig { get ; set; }

        public override string ToString()
        {
            return $"ActionConfig: {ActionConfig}, SelectorConfig: {SelectorConfig}";
        }

        /// <summary>无参构造（供派生类自定义构造使用，如 TriggerPassiveCounterData）</summary>
        protected TriggerActionData() { }

        public TriggerActionData( DRP10BattleTrigger config )
        {
            ActionConfig = config.ActionEffectConfig;
            SelectorConfig = config.ActionTargetSelector;
            P10TriggerDataParse(ActionConfig,SelectorConfig);
        }

        public TriggerActionData(PassiveInfo info)
        {
            ActionConfig = info?.ActionEffectConfig;
            SelectorConfig = info?.ActionTargetSelector;
            if (!string.IsNullOrEmpty(ActionConfig))
                P10TriggerDataParse(ActionConfig, SelectorConfig);
        }

        virtual public void P10TriggerDataParse( string actionCfg , string selectorCfg )
        {

        }
        virtual public ActionType GetActionType()
        {
            return ActionType.None;
        }
    }

    /// <summary>
    /// 被动计数器行为数据 — 由 PCA/PCS 段驱动，对持有技能计数器做 +amount / -amount。
    /// 对应 ActionType.PassiveCounter。
    /// </summary>
    public class TriggerPassiveCounterData : TriggerActionData
    {
        /// <summary>每次增减量</summary>
        public int Amount;
        /// <summary>true = 递增(PCA)，false = 递减(PCS)</summary>
        public bool IsAdd;

        public TriggerPassiveCounterData(int amount, bool isAdd) : base()
        {
            Amount = amount;
            IsAdd = isAdd;
        }

        public override ActionType GetActionType() => ActionType.PassiveCounter;
    }

    public class TriggerDamageModifyData : TriggerActionData
    {
        public FsDamageModifierConfig DamageModifierConfig;

        public TriggerDamageModifyData( DRP10BattleTrigger config ) : base(config)
        {
        }

        public TriggerDamageModifyData(PassiveInfo info) : base(info)
        {
        }

        public override void P10TriggerDataParse(string actionCfg, string selectorCfg)
        {
            base.P10TriggerDataParse(actionCfg, selectorCfg);
            DamageModifierConfig = FsDamageModifierConfig.ParseToDamageModifierConfig(actionCfg);
        }

        public override ActionType GetActionType()
        {
            return ActionType.ModifyDamage;
        }
    }

    public class TriggerModifyBuffData : TriggerActionData
    {
        public FsSingleBuffModifier BuffModifier;

        public TriggerModifyBuffData( DRP10BattleTrigger config ) : base(config)
        {
        }

        public override void P10TriggerDataParse(string actionCfg, string selectorCfg)
        {
            base.P10TriggerDataParse(actionCfg, selectorCfg);
            BuffModifier = FsSingleBuffModifier.Parse(actionCfg);
        }

        public override ActionType GetActionType()
        {
            return ActionType.ModifyBuff;
        }
    }

    /// <summary>
    /// Buff层级修改数据 — 使用 FsBuffModifierConfig (标签 [BMO])
    /// 对应 ActionType.ModifyBuff / act_mod_buff
    /// </summary>
    public class TriggerBuffModData : TriggerActionData
    {
        public FsBuffModifierConfig BuffModifierConfig;

        public TriggerBuffModData(DRP10BattleTrigger config) : base(config) { }

        public TriggerBuffModData(PassiveInfo info) : base(info)
        {
        }

        public override void P10TriggerDataParse(string actionCfg, string selectorCfg)
        {
            base.P10TriggerDataParse(actionCfg, selectorCfg);
            BuffModifierConfig = FsBuffModifierConfig.ParseToBuffModifierConfig(actionCfg);
        }

        public override ActionType GetActionType() => ActionType.ModifyBuff;
    }

    /// <summary>
    /// SingleBuff层级修改数据 — 使用 FsSingleBuffModifierConfig (标签 [SBM])
    /// 对应 ActionType.ModifySingleBuff / act_mod_single_buff
    /// </summary>
    public class TriggerSingleBuffModData : TriggerActionData
    {
        public FsSingleBuffModifierConfig SingleBuffModifierConfig;

        public TriggerSingleBuffModData(DRP10BattleTrigger config) : base(config) { 
        }

        public TriggerSingleBuffModData(PassiveInfo info) : base(info)
        {
        }

        public override void P10TriggerDataParse(string actionCfg, string selectorCfg)
        {
            base.P10TriggerDataParse(actionCfg, selectorCfg);
            SingleBuffModifierConfig = FsSingleBuffModifierConfig.Parse(actionCfg);
        }

        public override ActionType GetActionType() => ActionType.ModifySingleBuff;
    }
    
    public class TriggerActionUseMpData : TriggerActionData
    {
        public string MPUseConfig;
        public FsTargetSelector TargetSelector;

        public TriggerActionUseMpData( DRP10BattleTrigger config ) : base(config)
        {
        }

        public TriggerActionUseMpData(PassiveInfo info) : base(info)
        {
        }

        public override void P10TriggerDataParse(string actionCfg, string selectorCfg)
        {
            base.P10TriggerDataParse(actionCfg, selectorCfg);
            MPUseConfig = actionCfg;
            if (!string.IsNullOrEmpty(selectorCfg))
            {
                TargetSelector = FsTargetSelector.Parse(selectorCfg);
            }
        }

        public override ActionType GetActionType()
        {
            return ActionType.UseMp;
        }
    }

    public class TriggerActionArmorData : TriggerActionData
    {
        public string ArmorConfig;
        public FsTargetSelector TargetSelector;

        public TriggerActionArmorData( DRP10BattleTrigger config ) : base(config)
        {
        }

        public TriggerActionArmorData(PassiveInfo info) : base(info)
        {
        }

        public override void P10TriggerDataParse(string actionCfg, string selectorCfg)
        {
            base.P10TriggerDataParse(actionCfg, selectorCfg);
            ArmorConfig = actionCfg;
            if (!string.IsNullOrEmpty(selectorCfg))
            {
                TargetSelector = FsTargetSelector.Parse(selectorCfg);
            }
        }

        public override ActionType GetActionType()
        {
            return ActionType.Armor;
        }

    }

    public class TriggerActionCastBuffData : TriggerActionData
    {
        public FsBuffCasterConfig BuffCasterConfig;
        public FsTargetSelector TargetSelector;

        public TriggerActionCastBuffData( DRP10BattleTrigger config ) : base(config)
        {
        }

        public TriggerActionCastBuffData(PassiveInfo info) : base(info)
        {
        }

        public override void P10TriggerDataParse(string actionCfg, string selectorCfg)
        {
            base.P10TriggerDataParse(actionCfg, selectorCfg);
            BuffCasterConfig = FsBuffCasterConfig.Parse(actionCfg);
            if (!string.IsNullOrEmpty(selectorCfg))
            {
                TargetSelector = FsTargetSelector.Parse(selectorCfg);
            }
        }

        public override ActionType GetActionType()
        {
            return ActionType.CastBuff;
        }
    }

    public class TriggerActionCastSkillData : TriggerActionData
    {
        public FsSkillCastInfoConfig SkillCastInfoConfig;
        public TriggerActionCastSkillData( DRP10BattleTrigger config ) : base(config)
        {
        }

        public TriggerActionCastSkillData(PassiveInfo info) : base(info)
        {
        }

        public override void P10TriggerDataParse(string actionCfg, string selectorCfg)
        {
            SkillCastInfoConfig = FsSkillCastInfoConfig.Parse(actionCfg);
       }
        override public ActionType GetActionType()
        {
            return ActionType.CastSkill;
        }
    }

    

    public class TriggerActionCastSkillByDamageData : TriggerActionData
    {

        public FsSkillCastInfoConfig SkillCastInfoConfig;
        public FsTargetSelector TargetSelector;
        public TriggerActionCastSkillByDamageData( DRP10BattleTrigger config ) : base(config)
        {
        }

        public TriggerActionCastSkillByDamageData(PassiveInfo info) : base(info)
        {
        }

        public override void P10TriggerDataParse(string actionCfg, string selectorCfg)
        {
            SkillCastInfoConfig = FsSkillCastInfoConfig.Parse(actionCfg);
            if (!string.IsNullOrEmpty(selectorCfg))
            {
                TargetSelector = FsTargetSelector.Parse(selectorCfg);
            }
        }
        override public ActionType GetActionType()
        {
            return ActionType.CastSkillByDamage;
        }
    }

    /// <summary>
    /// 根据伤害施放Buff的触发器行为数据
    /// 对应 ActionType.CastBuffByDamage / act_buff_bmg
    /// </summary>
    public class TriggerActionCastBuffByDamageData : TriggerActionData
    {
        public FsBuffCasterConfig BuffCasterConfig;

        public TriggerActionCastBuffByDamageData(DRP10BattleTrigger config) : base(config)
        {
        }

        public TriggerActionCastBuffByDamageData(PassiveInfo info) : base(info)
        {
        }

        public override void P10TriggerDataParse(string actionCfg, string selectorCfg)
        {
            base.P10TriggerDataParse(actionCfg, selectorCfg);
            BuffCasterConfig = FsBuffCasterConfig.Parse(actionCfg);
        }

        override public ActionType GetActionType()
        {
            return ActionType.CastBuffByDamage;
        }
    }
    /// <summary>
    /// 全局事件「属性修改」行为数据 — ActionEffectConfig 存技能 key
    /// 对应 ActionType.ApplyProperty / act_property
    /// </summary>
    public class TriggerActionPropertyData : TriggerActionData
    {
        public string SkillKey;

        public TriggerActionPropertyData(DRP10BattleTrigger config) : base(config)
        {
        }

        public override void P10TriggerDataParse(string actionCfg, string selectorCfg)
        {
            base.P10TriggerDataParse(actionCfg, selectorCfg);
            SkillKey = actionCfg;   // ActionEffectConfig = 技能 key
        }

        public override ActionType GetActionType() => ActionType.ApplyProperty;
    }

    /// <summary>
    /// 被动技能「属性修改」行为数据 — 解析 ActionEffectConfig 中的 [PMO]（3 段）与 [TAR]。
    /// 对应 ActionType.ApplyPropertyConfig / act_property（被动技能路径）。
    /// 与全局事件 TriggerActionPropertyData（ActionEffectConfig=技能 key）语义不同、路径隔离。
    /// </summary>
    public class TriggerActionPropertyConfigData : TriggerActionData
    {
        public FsUnitPropertyModifyConfig PropertyModifyConfig;
        public FsTargetSelector TargetSelector;

        public TriggerActionPropertyConfigData(DRP10BattleTrigger config) : base(config)
        {
        }

        public TriggerActionPropertyConfigData(PassiveInfo info) : base(info)
        {
        }

        public override void P10TriggerDataParse(string actionCfg, string selectorCfg)
        {
            base.P10TriggerDataParse(actionCfg, selectorCfg);
            PropertyModifyConfig = FsUnitPropertyModifyConfig.Parse(actionCfg);
            if (!string.IsNullOrEmpty(selectorCfg))
            {
                TargetSelector = FsTargetSelector.Parse(selectorCfg);
            }
            else
            {
                // 未配 TAR 时兜底 Default（SelectTarget 安全返回空目标，避免空引用）
                TargetSelector = FsTargetSelector.Default;
            }
        }

        public override ActionType GetActionType()
        {
            return ActionType.ApplyPropertyConfig;
        }
    }

    /// <summary>
    /// 团队资源「属性修改」行为数据 — 解析 ActionEffectConfig 中的 [PMO]，无目标选择器。
    /// 对应 ActionType.ApplyTeamProperty / act_team_property。
    /// </summary>
    public class TriggerActionTeamPropertyData : TriggerActionData
    {
        public FsUnitPropertyModifyConfig PropertyModifyConfig;

        public TriggerActionTeamPropertyData(DRP10BattleTrigger config) : base(config)
        {
        }

        public TriggerActionTeamPropertyData(PassiveInfo info) : base(info)
        {
        }

        public override void P10TriggerDataParse(string actionCfg, string selectorCfg)
        {
            base.P10TriggerDataParse(actionCfg, selectorCfg);
            PropertyModifyConfig = FsUnitPropertyModifyConfig.Parse(actionCfg);
        }

        public override ActionType GetActionType()
        {
            return ActionType.ApplyTeamProperty;
        }
    }

    /// <summary>
    /// 战斗触发器数据
    /// </summary>
    public class P10TriggerData
    {
        public long Id { get; set; }
        public string TriggerKey { get; set; }
        // public TriggerEntry TriggerEntry { get; set; }
        // public TriggerSource TriggerSourceFilter { get; set; }
        public TriggerEntry TriggerEntry => conditionData.TriggerEntry;
        public TriggerUnitFilter TriggerUnitFilter => conditionData.UnitFilter;

        public TriggerConditionData conditionData;

        public ActionType DealType => actionData.GetActionType();
        public string ActionTemplate { get; set; }
        public TriggerActionData actionData;
        public TriggerActionRuleConfig actionRule;


        public override string ToString()
        {
            return $"Id: {Id}, TriggerKey: {TriggerKey}, Condition: {conditionData}, Action: {actionData}, Rule: {actionRule}";
        }
        public void Reset()
        {
            actionData = null;
        }

        public void SetupConditionData(DRP10BattleTrigger triggerConfig)
        {
            conditionData.Parse(triggerConfig);
        }

        public void SetupConditionData(PassiveInfo passiveInfo)
        {
            if (passiveInfo?.TriggerConditionConfig != null)
            {
                conditionData = passiveInfo.TriggerConditionConfig;
            }
        }

        public void SetupActionData(DRP10BattleTrigger triggerConfig)
        {
            this.ActionTemplate = triggerConfig.ActionTemplate;
            if ( "act_mod_dmg".Equals(ActionTemplate))
            {
                actionData = new TriggerDamageModifyData(triggerConfig);
            } else if ( "act_mod_buff".Equals(ActionTemplate))
            {
                actionData = new TriggerBuffModData(triggerConfig);
            } else if ( "act_mod_single_buff".Equals(ActionTemplate))
            {
                actionData = new TriggerSingleBuffModData(triggerConfig);
            } else if ( "act_skill".Equals(ActionTemplate))
            {
                actionData = new TriggerActionCastSkillData(triggerConfig);
            } else if ( "act_skill_yellow".Equals(ActionTemplate))
            {
                actionData = new TriggerActionCastSkillYellowData(triggerConfig);
            } else if ( "act_skill_bmg".Equals(ActionTemplate))
            {
                actionData = new TriggerActionCastSkillByDamageData(triggerConfig);
            }
            else if ("act_buff_bmg".Equals(ActionTemplate))
            {
                actionData = new TriggerActionCastBuffByDamageData(triggerConfig);
            }
            else if ( "act_buff".Equals(ActionTemplate))
            {
                actionData = new TriggerActionCastBuffData(triggerConfig);
            } else if ( "act_mp".Equals(ActionTemplate))
            {
                actionData = new TriggerActionUseMpData(triggerConfig);
            } else if ( "act_armor".Equals(ActionTemplate))
            {
                actionData = new TriggerActionArmorData(triggerConfig);
            }
            else if ( "act_property".Equals(ActionTemplate))
            {
                actionData = new TriggerActionPropertyData(triggerConfig);
            }
            else if ("act_team_property".Equals(ActionTemplate))
            {
                actionData = new TriggerActionTeamPropertyData(triggerConfig);
            }
            else
            {
                actionData = new TriggerActionData(triggerConfig);
            }

        }

        public void SetupActionData(PassiveInfo passiveInfo)
        {
            if (passiveInfo == null) return;

            this.ActionTemplate = passiveInfo.ActionTemplate;

            switch (ActionTemplate)
            {
                case "act_mod_dmg":
                    actionData = new TriggerDamageModifyData(passiveInfo);
                    break;
                case "act_mod_buff":
                    actionData = new TriggerBuffModData(passiveInfo);
                    break;
                case "act_mod_single_buff":
                    actionData = new TriggerSingleBuffModData(passiveInfo);
                    break;
                case "act_skill":
                    actionData = new TriggerActionCastSkillData(passiveInfo);
                    break;
                case "act_skill_yellow":
                    actionData = new TriggerActionCastSkillYellowData(passiveInfo);
                    break;
                case "act_skill_dmg":
                    actionData = new TriggerActionCastSkillByDamageData(passiveInfo);
                    break;
                case "act_buff_dmg":
                    actionData = new TriggerActionCastBuffByDamageData(passiveInfo);
                    break;
                case "act_buff":
                    actionData = new TriggerActionCastBuffData(passiveInfo);
                    break;
                case "act_mp":
                    actionData = new TriggerActionUseMpData(passiveInfo);
                    break;
                case "act_armor":
                    actionData = new TriggerActionArmorData(passiveInfo);
                    break;
                case "act_property":
                    actionData = new TriggerActionPropertyConfigData(passiveInfo);
                    break;
                case "act_team_property":
                    actionData = new TriggerActionTeamPropertyData(passiveInfo);
                    break;
                default:
                    actionData = new TriggerActionData(passiveInfo);
                    break;
            }
        }

        public void SetupActionRule(PassiveInfo passiveInfo)
        {
            if (passiveInfo != null && !string.IsNullOrEmpty(passiveInfo.TriggerRuleConfig))
            {
                actionRule = TriggerActionRuleConfig.Parse(passiveInfo.TriggerRuleConfig);
            }
        }
    }

    /// <summary>
    /// 全局事件触发器辅助：入口判定 + 动作白名单
    /// </summary>
    public static class P10GlobalEventTrigger
    {
        /// <summary>是否全局事件入口（不绑定单位/技能）</summary>
        public static bool IsGlobalEventEntry(TriggerEntry e)
        {
            return e == TriggerEntry.ClassSkillSelected
                || e == TriggerEntry.JobSkillSelected
                || e == TriggerEntry.SkillSelectionDone
                || e == TriggerEntry.PropertySelectionDone
                || e == TriggerEntry.SinglePropertySelectionDone
                || e == TriggerEntry.ThreeSelectDone
                || e == TriggerEntry.AdventureSelectDone
                || e == TriggerEntry.BattleStart
                || e == TriggerEntry.BattleEnd;
        }

        /// <summary>是否受限动作（全局事件仅支持 act_property）</summary>
        public static bool IsRestrictedAction(string actionTemplate)
        {
            return !"act_property".Equals(actionTemplate);
        }
    }

}
