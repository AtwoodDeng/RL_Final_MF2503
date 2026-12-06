namespace FrameSyncBattle
{

    public enum ParameterCalculationType
    {
        None = 999,
        UseA=0, //直接使用A
        Multiply=1, //(X*A+B)

        Exp =2, //(A^X+B)

        MultiplyOT = 3, // (X*A*0.001+B)

        MultiplyAC = 4, // v2: A * C，C=持有技能计数器(无计数器登记的技能=1)
        MultiplyCounter = 5, // v2: (X*A + B) * C，C=持有技能计数器(无计数器登记的技能=1)
    }

    public enum DamageInfoModifierTarget
    {
        None = 0,
        DamagePct = 1,  // 修改伤害倍率
        DmgCnt = 2,   // 修改伤害数量
        DmgAdd = 3,   // 额外伤害，百分比
        ExtraCriticalPct = 4,
        ExtraCriticalBonus = 5,
        ExtraAccurate = 6,
        ExtraDamageBase = 7, // 额外主值，百分比
        ExtraPhysicsDmgPct = 8, // 额外物理增伤
        ExtraMagicDmgPct = 9, // 额外魔法增伤
        ExtraAllDmgPct = 10, // 额外全系增伤
        ExtraEffectAccurate = 11, // 额外效果命中
        // 阶梯修改伤害
        ModifyDamageByStep = 12,

        // 直接数值增加（绝对数值，叠加到每段基础伤害上，参与后续防御/增伤/暴击计算）
        DirectValueAdd = 13,

        // 额外治疗效果增加
        ExtraCauseHealPct = 14,
        // 额外防御
        ExtraDefend = 21,
        // 额外魔法防御
        ExtraMagicDefend = 22,
        // 额外抗暴
        ExtraCriticalPctDef = 23,
        // 额外闪避
        ExtraDodge = 24,
        // 额外物理抵抗
        ExtraPhysicsDefPct = 25,
        // 额外魔法抵抗
        ExtraMagicDefPct = 26,
        // 额外全系抵抗
        ExtraAllDefPct = 27,
        // 额外防御降低（百分比属性，千分制：1000=100%=完全无视防御）
        ExtraDefReduce = 28,
        // 额外获疗增加
        ExtraGetHealPct = 29,
        // 额外怒气恢复
        // ExtraMpRecover = 30,
        // 额外每段伤害怒气恢复
        // ExtraMpRecoverPerDmg = 31,
        // 自身倍率修改，这个是可以修改伤害/恢复的
        ExtraSelfValue = 32,

        // 开关类（>=201）：标记型修改，非数值叠加；A=1 打标记
        // 超级暴击标记：结算时以超出 80% 的暴击率独立二次判定超级暴击，触发后该段暴击伤害按平方计算
        SuperCritMark = 201,
        // 法术增伤指数（累加型，非开关，千分制）：累加到本次伤害的 MagicIncExp 上（默认 1000=1.0=正常，
        // 例如 +500 表示指数变为 1.5，魔法增伤倍率按该指数放大）
        MagicIncExpAdd = 202,
        // 自身额外怒气恢复倍率
        // ExtraMpRecoverRate = 33,  // 已废弃：怒气恢复倍率由 MPU 配置实现（FsMpUseInfo.CreateSkillMPUse → MPUseStep.Calculate 结算），不走 DMO 修改

        // AtkAsArmor = 101, // 已废弃：护甲获得由 ARM 配置实现（FsArmorInfo.CreateP10Armor → ProcessArmor 结算），不走 DMO 修改
        // DefAsArmor = 102,   // 已废弃：护甲获得由 ARM 配置实现（FsArmorInfo.CreateP10Armor → ProcessArmor 结算），不走 DMO 修改
        // HpMaxAsArmor = 103, // 已废弃：同上，护甲主值由 ARM 配置的 BaseValuePropType 指定，不走 DMO 修改
    }

    public enum FsBattleUnityParamType
    {
        Zero = 0,
        IfDmgCriticalAttack = 10,
        DmgCriticalAttackCnt = 11,
        IfTargetBleed = 101,
        TargetBleedCount = 102,
        TargetHealthGreater50 = 1001,   // 目标生命高于50%：目标 HpPercent >= 0.5 返回 1，否则 0
        TargetLightingCount = 1002,
        AtkSpdDifferenceBetweenSourceAndTarget = 1003,
        BadEffectCount = 1004,
        GoodEffectCount = 1005,
        TargetHealthPercent = 1006, // 目标生命百分比（返回目标最大生命值绝对值）
        CurrentDmgSegmentCount = 1007,   // 当前伤害段数（返回 FsDamageInfo.DmgCnt = InitDmgCnt + ExtraDmgCnt）
        LogicDistanceBetweenSourceAndTarget = 1008,   // 来源与目标的逻辑距离（按走廊列号 GetGridCol 之差，取值 0..5；source/target 任一为空返回 0）
        TargetTrojanCount = 1009,   // 目标身上【木马】(BUF_CSL_Heal_MaliciousCode) 的当前层数（无该 buff → 返回 0）

        SourceMagicIncPctGreaterThan40 = 2001,   // 来源法术增伤>40%：(施法者 MagicDmgPct + 本次伤害 ExtraMagicDmgPct) − (目标 MagicDefPct + 本次伤害 ExtraMagicDefPct) 之差 >400 返回1，否则返回0（口径与法术伤害结算的 magicAdd 一致）

        SourcePhysicsIncPctPer30 = 2002,   // 来源物理增伤每 30% 返回 1（倍数）：有效物理增伤(千分制) = (施法者 PhysicsDmgPct + 本次伤害 ExtraPhysicsDmgPct) − (目标 PhysicsDefPct + 本次伤害 ExtraPhysicsDefPct)，除以 300 向下取整；不足 300 或为负返回 0

        SourceMagicIncPctGreaterThan80 = 2003,   // 来源法术增伤>80%：口径与 2001 完全一致，仅阈值 400 → 800（>800 返回1，否则0）

        SourceSkillDamagePctLessThan50 = 2004,   // 来源技能自身伤害倍率 < 50%：取本次伤害的配置倍率 FsDamageInfo.VarPct（[DMG] 第 2 段，千分制，DMO 增伤走 ExtraValuePct 不改它），0 < VarPct < 500 返回1，否则0（含 VarPct<=0 的治疗/负倍率伤害恒不命中）

        AffectCritRate = 2113,

        IsFriend01 = 3001, // 是友军返回1，否则返回0
        IsFriendPN = 3002,  // 是友军返回1，否则返回-1
        IsEnemy01 = 3003,   // 是敌军返回1，否则返回0
        IsEnemyPN = 3004,   // 是敌军返回1，否则返回-1

        SourceHasArmor = 40004, // 来源是否有护甲（source.ArmorCurrent>0 返回1，否则返回0；source 为 null 返回0）

        SourceArmorLevel = 40005, // 来源护甲档数 = clamp(⌊ArmorCurrent × 10 / HpMax⌋, 0, 10)：每满 10% 最大生命值的护甲为 1 档、不足 1 档不计；护甲 0 或 HpMax<=0 返回 0

        TargetHasArmor = 40006, // 目标是否有护甲（target.ArmorCurrent>0 返回1，否则返回0；target 为 null 返回0）。与 SourceHasArmor=40004 互为「来源/目标」版本

        SourceArmorCurrent = 40007, // 来源当前护甲绝对值（非负）；source 为空返回0，用于基于当前护甲的附加伤害

        TeamMagicAttack = 1012, // 来源所属队伍中所有存活单位的魔法攻击力之和（口径与主值类型 TeamMagicAtk=102 完全一致，两处共用 GetTeamMagicAtk）；source 为 null 返回 0
        TargetBadEffectCountGE3 = 1013, // 目标负面效果数量 >= 3 返回 1，否则返回 0（口径与 BadEffectCount=1004 同源：同一个 GetBadEffectCount，仅加阈值比较）；target 为 null 返回 0

        SourceGroupAliveEnemyCountEQ1 = 1014, // 来源所在【对抗组】内的存活敌方单位数 == 1 返回 1，否则返回 0（口径与 8 号筛选器「对阵组」一致：来源未归入任何对抗组时回退为"全场敌人"）；source 为 null 返回 0

        TargetBleedCountGE5 = 1015, // 目标流血层数 >= 5 返回 1，否则返回 0（层数口径与 TargetBleedCount=102 完全同源：按流血施加者 = source 统计）

        ParentDamageTargetBleedCount = 1016, // 父级伤害事件的被击目标流血层数：沿 info 链上溯到最近的 FsDamageInfo，取其 Target 按该次伤害的来源统计流血层数；无父级伤害 / 无目标返回 0

        TargetBleedCountAnySource = 1017, // 目标流血层数（**忽略来源**）：按流血 buff 的【独立组 UniqueId】取当前实例层数，不按施放者过滤；无该 buff 返回 0

        TargetBleedCountAnySourceGE5 = 1018, // 目标流血层数（忽略来源，按 UniqueId）≥ 5 返回 1，否则 0

        BadEffectKindCount = 1019, // 目标负面效果【种类数】：按种类去重，同种不同来源/不同等级/普通·强化变体只算 1 种，层数忽略（口径 = FsUnitLogic.GetBadEffectKindCount，分类见 FsBuffEffectKind）；与实例数 BadEffectCount=1004 互不影响；target 为 null 返回 0

        // 目标负面效果【种类数】>= 2 返回 1，否则 0（口径与 BadEffectKindCount=1019 同源：同一个 GetBadEffectKindCount，
        // 仅加阈值比较；种类去重规则同上）；target 为 null 返回 0。
        // 用于「目标身负至少 2 种负面时，额外提高 X%」类条件增伤（见 REQ_blue_技能修正_engine §2）。
        // 编号说明：1020/1021 已被 REQ_XParam_TargetHasBadGoodBuff_engine（TargetHasBadEffect/TargetHasGoodEffect）预留，
        // 1022/1023 已被占用（ParentDamageTargetBadEffectLayerCount / SourceBadEffectCount），故取 1024。
        TargetBadEffectKindCountGE2 = 1024,

        // 父级伤害事件的被击目标当前减益 Buff 总层数（沿 info 父链找最近 FsDamageInfo，取其 Target 的
        // GetBadEffectLayerCount；无父级伤害 / 无目标返回 0）。Buff 上下文与伤害上下文都可用。
        ParentDamageTargetBadEffectLayerCount = 1022,

        // 伤害来源（攻击者）的负面效果【实例数】（口径与目标侧 BadEffectCount=1004 同源，对象换成 source）；
        // source 为空返回 0。用于「受到伤害时，伤害来源每有一个负面效果，受到伤害降低 X%」类被动。
        SourceBadEffectCount = 1023,

        SourceAttackSpeed = 1011, // 来源的攻击速度（千分制，1000 = 100%）：source 为空返回 0

        DamageIsDot = 2005, // 本次伤害带 IsDotDamage 标签（持续伤害/Dot）返回 1，否则 0；非伤害上下文返回 0
    }

    public struct FsDamageModifierConfig
    {
        // 定义一个长度为5 的array
        public FsDamageModifier[] damageModifier;

        public bool IsNull()
        {
            return damageModifier == null || damageModifier.Length == 0;
        }

        static public FsDamageModifierConfig ParseToDamageModifierConfig( string config )
        {
            FsDamageModifierConfig data = new();

            if ( string.IsNullOrEmpty(config))
                return data;

            var configData = P10ConfigUtils.P10ParseConfig(config,P10ConfigUtils.P10DamageModifyConfigTag);

            if ( configData == null || configData.Length == 0 )
            {
                FsDebug.LogError($"FsDamageModifierConfig Parse Error: {config}");
                return data;
            }

            data.damageModifier = new FsDamageModifier[configData.Length];
            for (int i = 0; i < configData.Length; i++)
            {
                data.damageModifier[i] = FsDamageModifier.ParseToDamageModifier(configData[i]);
            }

            return data;
        }
    }

    public struct FsDamageModifier
    {
        public string modifierStr;
        public ParameterCalculationType modifierType;
        public DamageInfoModifierTarget modifierTarget;
        public FsBattleUnityParamType paramXType;
        public int valueA;
        public int valueB;

        public void Reset()
        {
            modifierStr = string.Empty;
            modifierType = ParameterCalculationType.UseA;
            modifierTarget = DamageInfoModifierTarget.None;
            paramXType = FsBattleUnityParamType.Zero;
            valueA = 0;
            valueB = 0;
        }

        
        public static FsDamageModifier ParseToDamageModifier( string config )
        {
            FsDamageModifier data = new FsDamageModifier();
            if ( config.Contains("|"))
            {
                FsDebug.LogError($"DamageModifier Config Error : {config} , Can not contain |");
                return data;
            }
            if ( !string.IsNullOrEmpty(config))
            {
                var configData = config.Split("#");
                if ( configData.Length == 2 )
                {
                    data.modifierTarget = (DamageInfoModifierTarget)int.Parse(configData[0]);
                    data.modifierType = ParameterCalculationType.UseA;
                    data.paramXType = FsBattleUnityParamType.Zero;
                    data.valueA = int.Parse(configData[1]);
                    data.valueB = 0;
                }
                else if (configData.Length == 5)
                {
                    data.modifierTarget = (DamageInfoModifierTarget)int.Parse(configData[0]);
                    data.modifierType = (ParameterCalculationType)int.Parse(configData[1]);
                    data.paramXType = (FsBattleUnityParamType)int.Parse(configData[2]);
                    data.valueA = int.Parse(configData[3]);
                    data.valueB = int.Parse(configData[4]);
                }else {
                    FsDebug.LogError($"DamageModifier Config Error : {config} , Length must be 2 or 5");
                }
            }

            return data;

        }

    }






}
