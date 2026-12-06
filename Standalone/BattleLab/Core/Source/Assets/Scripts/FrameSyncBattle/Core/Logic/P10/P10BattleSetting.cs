using DG.Tweening.Plugins.Options;
using Game.Hotfix;
using Spine;
using System.Collections.Generic;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// 统一「升级 / 三选一」模式枚举 —— Default 升级链 / Exp 升级链 / Stat 事件链**共用同一个枚举**
    /// （原 StatSelectType 已并入本枚举；编号沿用 Stat 事件表 SelType 的既有取值，双方表值都不用迁移）。
    ///
    /// None=0            不插入升级波次（升级链专有）；Stat 侧 0（原 Default=属性三选一）落在 switch 的 default 分支，行为不变
    /// Property=1        属性三选一（Stat 侧）
    /// Skill=2           技能三选一（原 Stat SkillSelection=2；升级链原 Skill=1 现为 2）
    /// Class=3           体系/流派三选一（原 Stat ClassSelection=3；升级链原 Class=2 现为 3）
    /// SkillUnlock=4     技能解锁（候选池仅 BaseSkill==1，遵循英雄选择，无视稀有度筛选）
    /// CharacterUpgrade=5 角色升级（候选池仅 SkillLogicType==1 或 ==2，遵循英雄选择，无视稀有度）
    /// AutoGenSkill=6    自动生成技能（只出 PMO 自动生成卡：英雄+基础权重减阈值后按权重抽属性 × 稀有度模版 × PropertySelection 数值）
    /// Mixed=7           混池（同一稀有度下混合 SkillSelection 与 ClassSelection，2+1 或 1+2 随机；升级链专有，Stat 无对应）
    /// Job=8             职业技能三选一（P10BattleJobSelection，独立入口；Stat 侧 SelType=8）
    /// CharacterProperty=9 单角色随机属性三选一（**AutoGen 路线**：先随机选 1 个存活我方角色，再为该角色生成 3 张属性卡；
    ///                        候选生成/卡面/结算与 AutoGenSkill=6 同构，仅选角固定为同一角色；触发器 SinglePropertySelectionDone）
    ///
    /// —— 2026-11-25 扩充（见 Docs/specs/2026-11-25_StatProcess_SelType_单阵营单职业扩充_Plan.md）——
    /// ClassCamp11..15=11-15  单个阵营技能三选一（**值 = HeroCamp Id**，ClassType = 值 - 10；候选池硬过滤到该阵营体系卡，
    ///                        口径与 Class=3 一致；15=原住民第五色当前无卡，配置后空池跳过）
    /// JobWatch/JobSupport/JobBlade=21-23  单个职业技能三选一（→ JobType 21→守望1 / 22→赋能5 / 23→利刃6；候选池硬过滤到该职业卡，
    ///                        口径与 Job=8 一致）
    /// ⚠ 新值 11-15/21-23 仅 Stat 事件表使用（P10BattleEventStat.SelType）；升级链（P10BattleSetting.{Default/Exp/Challenge*}UpgradeMode）不接入。
    /// ⚠ 与 Combo 表（P10BattleEventCombo.事件筛选器）的 11/12/21/22/31/32 编号**不是同一体系**（不同表不同列不同语义），勿混淆。
    ///
    /// ⚠ 表值口径：P10BattleEventStat.SelType 与 P10BattleSetting.{Default/Exp/Challenge*}UpgradeMode
    /// 都按本枚举填。当前 P10BattleSetting 表只用到 0(None) 与 5(CharacterUpgrade)，无需迁移；
    /// 若后续要在该表里配技能/体系/混池，请填 2 / 3 / 7。
    /// </summary>
    public enum P10UpgradeMode
    {
        None = 0,
        Property = 1,
        Skill = 2,
        Class = 3,
        SkillUnlock = 4,
        CharacterUpgrade = 5,
        /// <summary>只出自动生成技能（见 Docs/specs/2026-09-01-PMO自动生成技能方案.md）</summary>
        AutoGenSkill = 6,
        /// <summary>混池（技能 + 体系，升级链专有）</summary>
        Mixed = 7,
        /// <summary>职业技能三选一（P10BattleJobSelection，独立入口；Stat 侧 SelType=8）</summary>
        Job = 8,
        /// <summary>单角色随机属性三选一（Stat 侧 SelType=9；AutoGen 路线：随机选 1 个角色 → 该角色 3 张属性卡；触发器 SinglePropertySelectionDone）</summary>
        CharacterProperty = 9,
        // —— 单个阵营技能三选一（Stat 侧 SelType 11-15；值 = HeroCamp Id，ClassType = 值 - 10）——
        /// <summary>擎（红暴击，HeroCamp 11 / ClassType 1）</summary>
        ClassCamp11 = 11,
        /// <summary>奥米科技（蓝大招，HeroCamp 12 / ClassType 2）</summary>
        ClassCamp12 = 12,
        /// <summary>和之南（绿恢复，HeroCamp 13 / ClassType 3）</summary>
        ClassCamp13 = 13,
        /// <summary>罗极（黄被动，HeroCamp 14 / ClassType 4）</summary>
        ClassCamp14 = 14,
        /// <summary>原住民（第五色，HeroCamp 15 / ClassType 5；当前无卡，空池跳过）</summary>
        ClassCamp15 = 15,
        // —— 单个职业技能三选一（Stat 侧 SelType 21-23 → JobType 21→守望1 / 22→赋能5 / 23→利刃6）——
        /// <summary>守望（坦克，JobType 1）</summary>
        JobWatch = 21,
        /// <summary>赋能（辅助，JobType 5）</summary>
        JobSupport = 22,
        /// <summary>利刃（输出，JobType 6）</summary>
        JobBlade = 23,
    }

    /// <summary>
    /// <see cref="P10UpgradeMode"/> 单阵营（11-15）/ 单职业（21-23）模式的判定与映射（2026-11-25 扩充，详见
    /// Docs/specs/2026-11-25_StatProcess_SelType_单阵营单职业扩充_Plan.md）。
    /// </summary>
    public static class P10UpgradeModeExtensions
    {
        /// <summary>是否为「单个阵营技能三选一」模式（11-15，值 = HeroCamp Id）。</summary>
        public static bool IsClassCampMode(this P10UpgradeMode mode)
        {
            int v = (int)mode;
            return v >= (int)P10UpgradeMode.ClassCamp11 && v <= (int)P10UpgradeMode.ClassCamp15;
        }

        /// <summary>是否为「单个职业技能三选一」模式（21-23）。</summary>
        public static bool IsSingleJobMode(this P10UpgradeMode mode)
        {
            int v = (int)mode;
            return v >= (int)P10UpgradeMode.JobWatch && v <= (int)P10UpgradeMode.JobBlade;
        }

        /// <summary>
        /// 单阵营模式（11-15）→ 目标 ClassType（= SelType - 10，与 <see cref="P10Ext.ResolveClassTypeByHeroCamp"/> 同口径）；
        /// 非阵营模式返回 <see cref="ClassSelectionClassType.None"/>。
        /// </summary>
        public static ClassSelectionClassType ToClassType(this P10UpgradeMode mode)
        {
            return mode.IsClassCampMode()
                ? P10Ext.ResolveClassTypeByHeroCamp((int)mode)
                : ClassSelectionClassType.None;
        }

        /// <summary>
        /// 单职业模式（21-23）→ 目标 JobType（21→守望1 / 22→赋能5 / 23→利刃6，非算术映射）；
        /// 非职业模式返回 <see cref="JobSelectionJobType.None"/>。
        /// </summary>
        public static JobSelectionJobType ToJobType(this P10UpgradeMode mode)
        {
            switch (mode)
            {
                case P10UpgradeMode.JobWatch: return JobSelectionJobType.Watch;
                case P10UpgradeMode.JobSupport: return JobSelectionJobType.Support;
                case P10UpgradeMode.JobBlade: return JobSelectionJobType.Blade;
                default: return JobSelectionJobType.None;
            }
        }
    }

    /// <summary>
    /// 技能三选一的候选池过滤语义（升级模式 P10UpgradeMode 的三条链路共用）：
    /// All=不过滤（现状技能三选一） / BaseSkillOnly=仅技能解锁卡（SkillSelection.SkillLogicType==1） /
    /// NonBaseSkillOnly=仅非解锁卡（SkillLogicType!=1，含 Default 与核心技能卡） /
    /// SkillAndCoreOnly=仅 SkillLogicType==1 或 2（基础技能解锁卡 + 核心技能卡，**角色升级现用池**）。
    /// 判定见 P10Ext.MatchesSkillSelectionPool。
    /// </summary>
    public enum P10SkillSelectionPool
    {
        All = 0,
        BaseSkillOnly = 1,
        /// <summary>SkillLogicType != 1（原角色升级口径，2026-xx 起角色升级改用 SkillAndCoreOnly）</summary>
        NonBaseSkillOnly = 2,
        /// <summary>SkillLogicType == 1 或 2 的并集（角色升级：基础技能解锁卡 + 核心技能卡）</summary>
        SkillAndCoreOnly = 3,
    }

    public class P10BattleSetting
    {
        ////////////////////////// Default //////////////////
        public float TransitionTime_Default = 2f;
        public float TransitionSceneMoveSpd_Default = 15f;
        public float TransitionRandomMoveDistance = 2.0f;
        public float TransitionRandomMoveFrequency = 1.0f;
        /// <summary>
        /// 【已停用】原"普攻展示窗"时长。2026-12-05 起普通攻击不再暂停任何单位，
        /// 该字段当前无消费方；保留仅为避免重导表与 bytes diff。
        /// </summary>
        public float UnitDisplayCutDurationAtk = 1.1f;

        /// <summary>
        /// 大招展示【固定暂停窗】时长（逻辑层唯一时长）。有单位放大招时，其他单位暂停该时长。
        /// 同时是大招队列推进的门槛：施法完成 + 本窗口结束，队列才会前进。
        /// 与表现层的动画时长 Fight_FinalSkillShowDuration 解耦，二者约束：动画时长 ≤ 本值。
        /// </summary>
        public float UnitDisplayCutDurationFinal = 2.5f;
        public int IsLearnFinal = 1;
        public bool IsLearnFinalBySkillSelection => IsLearnFinal == 1;
        public int IsLearnPasv = 1;
        public bool IsLearnPasvBySkillSelection => IsLearnPasv == 1;

        ///////////////////////// Fight //////////////////////////////
        public float Fight_TransitionTime = 2f;
        public float Fight_TransitionSceneMoveSpd = 15f;
        public float Fight_CallDuration = 1.0f;
        /// <summary>战前缓存 Buff 逐条施放的展示等待时长（秒），最后一条同样等待</summary>
        public float Fight_CacheBuffDisplayDuration = 1.2f;

        //////////////////////// Fight Revive（波次胜利复活） ///////////////////////////
        /// <summary>
        /// 波次胜利复活总开关（1 开 / 0 关）：玩家方战斗胜利结束一波时，已死亡但尚未被移除（IsDead 且 !IsRemoved）
        /// 的玩家单位以 Fight_ReviveHpPct 比例血量复活并继续后续波次。
        /// 表 KeyName：<c>Fight_ReviveEnable</c>。
        /// </summary>
        public int Fight_ReviveEnable = 1;
        /// <summary>波次胜利复活是否打开（0 关 / 1 开）。</summary>
        public bool Fight_ReviveEnabled => Fight_ReviveEnable == 1;
        /// <summary>复活时恢复的血量比例（相对恢复后的 HpMax 基数，含重新启用的套装加成），0.15 = 15%。
        /// 表 KeyName：<c>Fight_ReviveHpPct</c>。</summary>
        public float Fight_ReviveHpPct = 0.15f;
        /// <summary>复活登场演出保护窗时长（秒，逻辑帧驱动）：窗内抑制 Idle 等 Base 层动画请求，
        /// 防止 Birth 登场淡入被同帧的 Idle 循环动画覆盖。表 KeyName：<c>Fight_ReviveBirthHoldTime</c>。</summary>
        public float Fight_ReviveBirthHoldTime = 0.8f;

        //////////////////////// Boss Mad（狂暴战意条） ///////////////////////////
        /// <summary>战意条总开关（1 开 / 0 关）</summary>
        public int BossMadEnable = 1;
        /// <summary>每段战意条时长（秒）。段号超出数组长度时重复最后一个值：15/10/5/5/5/5...</summary>
        public float[] BossMadDurations = new float[] { 15f, 10f, 5f, 5f, 5f };
        /// <summary>玩家对敌「每一段伤害」令战意条回退的秒数</summary>
        public float BossMadDamageRollback = 0.2f;
        /// <summary>受击回退下限比例：回退后已走时长不低于「当前已走时长 × 该值」（0.5 = 一次受击最多回退到当前进度的一半）</summary>
        public float BossMadRollbackFloorRatio = 0.5f;
        /// <summary>Fight.BossMadBuff 为空时，BOSS 战的回退 BUFF key</summary>
        public string BossMadBuffDefaultBoss = "BUF_Global_BerserkCode_Boss";
        /// <summary>Fight.BossMadBuff 为空时，精英战的回退 BUFF key</summary>
        public string BossMadBuffDefaultElite = "BUF_Global_BerserkCode_Elite";

        //////////////////////// UnitLogic ///////////////////////////////

        /// <summary>
        /// 【表现层专属】大招特写动画时长。表现层自己取、自己播、自己算结束，逻辑层不读取。
        /// 约束：不得超过逻辑暂停窗 UnitDisplayCutDurationFinal（Editor 下由表现层断言告警）。
        /// </summary>
        public float Fight_FinalSkillShowDuration = 2.5f;
        public float Fight_HurtAnimDuration = 1f;

        /// <summary>死亡演出:死亡动画展示预算窗(秒)。Spine dead 实际播完更早则余量透明定格;只用于逻辑层移除上限</summary>
        public float Fight_DeathAnimWindow = 1.2f;
        /// <summary>死亡演出:死亡动画播完后到切换死亡材质的定格等待(秒)</summary>
        public float Fight_DeathFadeDelay = 0.35f;
        /// <summary>死亡演出:死亡材质 alpha 1→0 淡出时长(秒)</summary>
        public float Fight_DeathFadeDuration = 0.6f;
        /// <summary>死亡后到逻辑移除的总时长(FsEntityLogic.DeadRemoveTime 使用)</summary>
        public float Fight_DeathRemoveTime => Fight_DeathAnimWindow + Fight_DeathFadeDelay + Fight_DeathFadeDuration;

        //////////////////////// Unit Init Pos ///////////////////////////////

        static public Vector3 PlayerEular = new Vector3(0,0,0);
        static public Vector3 EnermyEular = new Vector3(0,180f,0);
        static public int MaxItemCount = 10;
        static public int UnitPerColumn = 3;


        ///////////////////////// All Begin /////////////////////////////
        public float AllBegin_ShowBeginUIDuration = 1.0f;
        // 开场 AR：全息显现动画总时长（秒），进度按 SceneAR.anim 关键帧采样。
        public float AllBegin_ARDuration = 1.2f;
        // 从 AR 开始到首个角色播放出生演出的延迟（秒）。
        public float AllBegin_UnitBirthDelay = 0.8f;
        // 相邻角色播放出生演出的入场间隔（秒）。
        public float AllBegin_UnitBirthInterval = 0.2f;

        ///////////////////////// TitleDisplay /////////////////////////////
        public float TitleDisplayShowDuration = 0.66f;
        public float TitleDisplayCloseDuration = 0.5f;

        ///////////////////////// Drop Item //////////////////////////////
        public float DropItem_TransitionTime = 2.0f;
        public float ItemShowDuration = 0.5f;
        public float ItemHideDuration = 0.5f;
        public float DropItem_ShowDuration = 0.25f;
        public float DropItem_FlyDuration = 1.5f;
        public float[] flyItemDuration = new float[] { 0.1f , 0.1f, 0.3f , 0.5f };

        /////////////////////// Buff ////////////////////////////
        /// <summary>Boss 有限控制 Buff 的时长减免比例；0.75 表示保留 25%。</summary>
        public float BossDisableDurationReduction = 0.75f;
        // public float Buff_TransitionTime = 4.0f;
        // public float Buff_ShowDuration = 1.0f;  
        // public float Buff_HideDuration = 0.5f;
        // public float BuffSeller_ShowDuration = 0.8f;
        // public float BuffSeller_HideDuration = 0.8f;

        ////////////////////// End Battle //////////////////////
        public float EndBattleDelay = 8f;

        ///////////////////// Skill ///////////////////////////
        // public float Skill_TransitionTime = 2.0f;
        // public float Skill_ShowDuration = 0.5f;
        // public float Skill_HideDuration = 1.0f;
        public int MaxSkillSelectionCount = 10;

        //////////////////// 被动计数器（叠层测试，仅 Editor） ////////////////////
        /// <summary>
        /// 叠层测试：被动计数器技能（PCA/PCS/PCC）在**被添加的瞬间**直接把计数器拉满到上限。
        /// 1 = 开 / 0 = 关（默认关）；只对**有层数上限**（PCAMaxValue &gt; 0）的计数器生效。
        ///
        /// 表 KeyName：<c>AutoFullPassiveCounter</c>。
        /// ⚠ 仅编辑器生效：读取处（FsBattleLogic.AddSkillTrigger）包在 #if UNITY_EDITOR 内，
        ///   正式包/热更 DLL 里这段会被裁掉，表里配 1 也不会生效。
        /// 开关入口：P10BattleControllerEditorJD.autoFullPassiveCounterTest（Inspector → Debug 分组）。
        /// </summary>
        public int AutoFullPassiveCounter = 0;

        /// <summary>叠层测试自动满层是否打开（0 关 / 1 开）。</summary>
        public bool IsAutoFullPassiveCounter => AutoFullPassiveCounter == 1;


        //////////////////// Damage Info ////////////////////////
        public int Damage_BasicDodge = 0;
        public int Damage_BasicCriticalPct = 50;
        public int Damage_BasicCriticalBonus = 1500;
        // 【已废弃】Damage_FactorA~D 只服务于旧防御公式 damage*A*damage*B/(damage*C+defend*D)；
        // 新公式改用下面的 DefAtkLevelCoef/Const，这 4 个字段不再被读取（保留以免导表列变动）
        public float Damage_FactorA = 1.0f;
        public float Damage_FactorB = 1.0f;
        public float Damage_FactorC = 1.0f;
        public float Damage_FactorD = 1.0f;

        /// <summary>
        /// 防御减伤公式的攻击等级系数 A（星铁口径 = 10）。表内 KeyName：<c>DefAtkLevelCoef</c>。
        /// 攻击等级项 atkTerm = 攻击等级（只取攻方等级）× A + B；减伤 = 敌防 /(敌防 + atkTerm)。
        /// </summary>
        public float DefAtkLevelCoef = 10.0f;

        /// <summary>
        /// 防御减伤公式的等级常数项 B（取值 150；星铁原版 200，这里整体压一档）。表内 KeyName：<c>DefAtkLevelConst</c>。
        /// </summary>
        public float DefAtkLevelConst = 150.0f;

        public float Damage_ShowNumberDelay = 0.05f;

        /// <summary>
        /// 目标生命相关主值伤害上限系数：当伤害主值类型为 TargetHpMax / TargetHp（目标最大生命/当前生命）时，
        /// 在「主值 × 配置倍率」之后、后续增伤/减防等修正之前，把该段伤害限制为
        /// <c>施法者生命上限 × 本系数</c>（0.5 = 50%）。表内 KeyName：<c>TargetHpDmgCapRatio</c>。
        /// </summary>
        public float TargetHpDmgCapRatio = 0.5f;

        ////////////////////// Camera Shake //////////////////////

        public int CameraShake_EnableCritOnly = 1;

        public float CameraShake_CritNormalOffsetX = 0.06f;
        public float CameraShake_CritNormalOffsetY = 0.04f;
        public float CameraShake_CritNormalDuration = 0.09f;
        public float CameraShake_CritNormalIntensity = 0.65f;

        public float CameraShake_CritFinalOffsetX = 0.12f;
        public float CameraShake_CritFinalOffsetY = 0.08f;
        public float CameraShake_CritFinalDuration = 0.15f;
        public float CameraShake_CritFinalIntensity = 1.0f;

        public float CameraShake_MaxOffset = 0.18f;
        public float CameraShake_Cooldown = 0.06f;

        public bool IsOnlyCritCameraShake => CameraShake_EnableCritOnly == 1;

        ////////////////////// Position Manager //////////////////
        public int EnablePositionManager = 1;
        // 对决组/站位系统强制开启：不再读取 BattleSetting 的 EnablePositionManager 配置。
        // 原因：正常流程(P10BattleController)读到的配置未开启，导致近战不追击、角色不走位。
        // 若后续要恢复按配置控制，改回下一行的实现即可。
        // public bool IsPositionManagerEnabled => EnablePositionManager == 1;
        public bool IsPositionManagerEnabled => true;
        public float PositionManager_DerivedDistance = 4.2f;
        public float PositionManager_MeleeApproachSpeed = 5f;
        public float PositionManager_ConfrontationYOffset = 1.75f;
        public int PositionManager_ConfrontationMaxPerSide = 3;  // 对决组每侧人数上限
        public float PositionManager_MoveBackSpeed = 5f;          // 战斗软结束时单位跑回原位的速度
        public float PositionManager_ConfrontationRadius = 2.0f;
        /// <summary>
        /// 对决组影响半径阈值：组内任一单位影响半径(Radius)超过此值，拉长 Base↔Derived 水平距离，
        /// 拉长量 = 最大影响半径 − 阈值。
        /// </summary>
        public float PositionManager_ConfrontationRadiusThreshold = 2.5f;

        ////////////////////// Range ChaseTarget //////////////////
        /// <summary>
        /// 远程单位选择追击目标时，水平（xz 平面）方向与自身朝向的最大允许夹角（度）。
        /// 超过此角度的目标被排除；如过滤后无目标，则放宽到全局随机。
        /// </summary>
        public float RangeChaseTarget_MaxAngle = 45f;

        ////////////////////// Duel Mode（英雄对决模式） //////////////////
        /// <summary>
        /// 英雄对决模式的生命系数（表内 KeyName：<c>DuelModeHpScale</c>，默认 5.0）。
        ///
        /// 生效入口：<c>P10BattleController.IsDuelMode</c>（EditorJD 同名开关）→ <c>FsBattleStartData.IsDuelMode</c>。
        /// 生效口径（仅对决模式，开关关闭时全部不生效）：
        /// 1. 双方所有单位 生命上限 × 本系数（<see cref="P10Ext"/> 单位初始化 BuildInitData）；
        /// 2. 以生命值为主值的伤害/治疗数值 ÷ 本系数
        ///    （P10PropType.SelfHpMax / SelfHpCurrent / TargetHpMax / TargetHp，见 P10Ext.CalculateBaseValue）；
        /// 3. 由生命值派生的护甲数值/护甲上限 ÷ 本系数
        ///    （P10PropType.SelfArmorMax、护甲上限 HpMax×ArmorMaxPct、按目标生命附加伤害的硬顶）。
        /// 即：百分比生命效果缩放后绝对数值与原模式一致，但相对 5 倍血量池变弱。
        /// </summary>
        public float DuelModeHpScale = 6.0f;

        /// <summary>
        /// 英雄对决模式的「获得护甲 / 获得治疗」系数（表内 KeyName：<c>DuelModeHealArmorGainScale</c>，默认 2.5）。
        /// 仅对决模式生效（<c>P10BattleController.IsDuelMode</c> → <c>FsBattleStartData.IsDuelMode</c>）：
        /// 1. 最终治疗值（技能/buff/持续回复等所有走治疗结算的获得量）× 本系数
        ///    —— 在最终治疗值计算完成后、HP 上限夹紧之前；
        /// 2. 最终护甲增加量（所有走 [ARM] 护甲结算的获得量，仅正值）× 本系数
        ///    —— 在护甲上限夹紧之前；负值（削减护甲）不受影响。
        /// 与 <see cref="DuelModeHpScale"/> 叠加：生命 ×5、生命挂钩数值 ÷5 后，最终获得量再 ×本系数。
        /// </summary>
        public float DuelModeHealArmorGainScale = 1.0f;


        ////////////////////// Mp Recover //////////////////
        public int MpRecoverFromKill = 10;
        public int MpRecoverFromDamageNormal = 10;
        public int MpRecoverFromDamageFinal = 15;

        ////////////////////// Chest //////////////////

        // public float Chest_TransitionTime = 2.6f;
        // public float Chest_ShowDuration = 0.5f;
        // public float Chest_HideDuration = 1.25f;

        // ================ P10Event 通用参数（所有 P10Event 事件共用） ================
        /// <summary>P10Event 出现时播放的特效名</summary>
        public string P10Event_AppearVFX = "VFX_P10BattleEvent_Appear";

        /// <summary>P10Event 离开时播放的特效名</summary>
        public string P10Event_LeaveVFX = "VFX_P10BattleEvent_Leave";
        /// <summary>P10Event 事件信息展示等待时长</summary>
        public float P10Event_ShowInfoTime = 0.35f;

        /// <summary>P10Event 场景滚动过渡时间</summary>
        public float P10Event_TransitionTime = 0.8f;

        /// <summary>P10Event 模型 Show 动画时长</summary>
        public float P10Event_ShowDuration = 10.0f;  // 暂时没用

        /// <summary>P10Event 结果展示时长</summary>
        public float P10Event_ResultDuration = 0.35f;

        /// <summary>P10Event 模型 Hide 动画时长</summary>
        public float P10Event_HideDuration = 0.8f;


        /// <summary>P10Event 模型出现后等待时长</summary>
        public float P10Event_AppearDuration = 0.35f;

        //////////////////// Upgrade Settings ////////////////
        public float[] UpgradeExpArray = new float[] { 100};

        public int DefaultUpgradeCount = 1;

        /// <summary>Default 升级模式（战斗后固定一次，数量见 DefaultUpgradeCount）</summary>
        public P10UpgradeMode DefaultUpgradeMode = P10UpgradeMode.Skill;
        public bool IsDefaultUpgradeEnabled => DefaultUpgradeMode != P10UpgradeMode.None;

        /// <summary>Exp 升级模式（按经验值决定次数，带升级动画）</summary>
        public P10UpgradeMode ExpUpgradeMode = P10UpgradeMode.Skill;
        public bool IsExpUpgradeEnabled => ExpUpgradeMode != P10UpgradeMode.None;

        // ---- 挑战关卡（MapLevelBattleType.ChallengeBattle）专用覆盖 ----
        // 默认 None：挑战关卡默认不插入升级波次，必须在表内显式配置才会生效
        // （表里若不配，挑战关的 Default/Exp 升级链不插入；如需沿用普通模式，把这两行配成与普通模式相同的值）。

        /// <summary>挑战关卡 Default 升级模式（默认 None = 不插入）</summary>
        public P10UpgradeMode ChallengeDefaultUpgradeMode = P10UpgradeMode.None;

        /// <summary>挑战关卡 Exp 升级模式（默认 None = 不插入）</summary>
        public P10UpgradeMode ChallengeExpUpgradeMode = P10UpgradeMode.None;

        /// <summary>
        /// 取实际生效的 Default 升级模式。入参用 MapLevelBattleType（而非 bool），
        /// 目前只有挑战关卡走专用字段，以后要按更多战斗类型分流（Boss 关等）在这里加分支即可。
        /// </summary>
        public P10UpgradeMode ResolveDefaultUpgradeMode(MapLevelBattleType battleType)
        {
            if (battleType == MapLevelBattleType.TowerBattle || battleType == MapLevelBattleType.RetiredCrisisBattle || battleType == MapLevelBattleType.TalentTowerBattle || battleType == MapLevelBattleType.ArenaBattle || battleType == MapLevelBattleType.RadarRaidBattle) return P10UpgradeMode.None;
            return UseChallengeUpgradeSetting(battleType) ? ChallengeDefaultUpgradeMode : DefaultUpgradeMode;
        }

        /// <summary>
        /// 取实际生效的 Exp 升级模式。入参用 MapLevelBattleType（扩展点同上）。
        /// </summary>
        public P10UpgradeMode ResolveExpUpgradeMode(MapLevelBattleType battleType)
        {
            if (battleType == MapLevelBattleType.TowerBattle || battleType == MapLevelBattleType.RetiredCrisisBattle || battleType == MapLevelBattleType.TalentTowerBattle || battleType == MapLevelBattleType.ArenaBattle || battleType == MapLevelBattleType.RadarRaidBattle) return P10UpgradeMode.None;
            return UseChallengeUpgradeSetting(battleType) ? ChallengeExpUpgradeMode : ExpUpgradeMode;
        }

        /// <summary>实际生效的 Default 升级是否启用（非 None 才插入升级波次）。</summary>
        public bool IsDefaultUpgradeEnabledFor(MapLevelBattleType battleType)
        {
            return ResolveDefaultUpgradeMode(battleType) != P10UpgradeMode.None;
        }

        /// <summary>实际生效的 Exp 升级是否启用（非 None 才插入升级波次）。</summary>
        public bool IsExpUpgradeEnabledFor(MapLevelBattleType battleType)
        {
            return ResolveExpUpgradeMode(battleType) != P10UpgradeMode.None;
        }

        /// <summary>
        /// 该战斗类型是否使用挑战关卡专用升级配置（当前仅 ChallengeBattle）。后续扩展点。
        /// </summary>
        public static bool UseChallengeUpgradeSetting(MapLevelBattleType battleType)
        {
            return battleType == MapLevelBattleType.ChallengeBattle;
        }

        public float[] DefaultUpgradeRarityWeight = new float[] { 100f , 100f , 0 , 0 ,0 ,0 };
        public int DefaultUpgradeBaseRarity = 1;

        //////////////// ClickGambleBeforeBattle ///////////////////
        public int ClickGambleBaseRarity = 1;
        public int ClickGambleMaxRarity = 5;
        public float[] ClickGamblePosibility = new float[] { 0.5f, 0.5f, 0.5f, 0.5f, 0.5f };
        public float[] ClickGambleEnhancementFactor = new float[] { 1.0f, 1.2f, 1.5f, 2.0f, 3.0f };

        public float ClickGambleLuckyBase = 0;
        public float ClickGambleLuckyBouncs = 5f;
        public float ClickGambleLuckyMaxRate = 800;

        public float[][] DefaultUpgradeTypeByRarity = new float[][]
        {
            new float[] { 0 , 100f , 0 , 0 ,0 ,0 },
            new float[] { 0 , 100f , 0 , 0 ,0 ,0 },
            new float[] { 0 , 100f , 0 , 0 ,0 ,0 },
            new float[] { 0 , 100f , 0 , 0 ,0 ,0 },
            new float[] { 0 , 100f , 0 , 0 ,0 ,0 },
            new float[] { 0 , 100f , 0 , 0 ,0 ,0 },
        };

        public float[] ExpUpgradeRarityWeight = new float[] { 0 , 100f , 0 , 0 ,0 ,0 };
        public int ExpUpgradeBaseRarity = 2;

        public float[] UpgradeRarityWeightLv1 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] UpgradeRarityWeightLv2 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] UpgradeRarityWeightLv3 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] UpgradeRarityWeightLv4 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] UpgradeRarityWeightLv5 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] UpgradeRarityWeightLv6 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] UpgradeRarityWeightLv7 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] UpgradeRarityWeightLv8 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] UpgradeRarityWeightLv9 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] UpgradeRarityWeightLv10 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] UpgradeRarityWeightLv11 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] UpgradeRarityWeightLv12 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };

        public float[] UpgradeRarityWeightByLevel( int level )
        {
            if ( level >= 12 )
                return UpgradeRarityWeightLv12;

            switch (level)
            {
                case 1:
                    return UpgradeRarityWeightLv1;
                case 2:
                    return UpgradeRarityWeightLv2;
                case 3:
                    return UpgradeRarityWeightLv3;
                case 4:
                    return UpgradeRarityWeightLv4;
                case 5:
                    return UpgradeRarityWeightLv5;
                case 6:
                    return UpgradeRarityWeightLv6;
                case 7:
                    return UpgradeRarityWeightLv7;
                case 8:
                    return UpgradeRarityWeightLv8;
                case 9:
                    return UpgradeRarityWeightLv9;
                case 10:
                    return UpgradeRarityWeightLv10;
                case 11:
                    return UpgradeRarityWeightLv11;
                case 12:
                    return UpgradeRarityWeightLv12;
                default:
                    return UpgradeRarityWeightLv1;
            }


        }

        // ---- 挑战关卡（MapLevelBattleType.ChallengeBattle）专用稀有度权重 ----
        // 挑战关【不继承】主线 UpgradeRarityWeightLvN，必须单独配置；
        // 未配置时默认 { 100,0,0,0,0,0 }（恒 Common）。
        // 每行 6 个值 = Common, Good, Rare, Epic, Legendary, Mythic
        // （与 P10Ext.RarityToIndex 对齐：index 0 = Common）。

        public float[] ChallengeUpgradeRarityWeightLv1 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] ChallengeUpgradeRarityWeightLv2 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] ChallengeUpgradeRarityWeightLv3 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] ChallengeUpgradeRarityWeightLv4 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] ChallengeUpgradeRarityWeightLv5 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] ChallengeUpgradeRarityWeightLv6 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] ChallengeUpgradeRarityWeightLv7 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] ChallengeUpgradeRarityWeightLv8 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] ChallengeUpgradeRarityWeightLv9 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] ChallengeUpgradeRarityWeightLv10 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] ChallengeUpgradeRarityWeightLv11 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };
        public float[] ChallengeUpgradeRarityWeightLv12 = new float[] { 100f , 0 , 0 , 0 ,0 ,0 };

        /// <summary>
        /// 挑战关按等级取稀有度权重（与 UpgradeRarityWeightByLevel 同构）。
        /// level >= 12 复用 Lv12；level < 1 走 Lv1。
        /// </summary>
        public float[] ChallengeUpgradeRarityWeightByLevel( int level )
        {
            if ( level >= 12 )
                return ChallengeUpgradeRarityWeightLv12;

            switch (level)
            {
                case 1:
                    return ChallengeUpgradeRarityWeightLv1;
                case 2:
                    return ChallengeUpgradeRarityWeightLv2;
                case 3:
                    return ChallengeUpgradeRarityWeightLv3;
                case 4:
                    return ChallengeUpgradeRarityWeightLv4;
                case 5:
                    return ChallengeUpgradeRarityWeightLv5;
                case 6:
                    return ChallengeUpgradeRarityWeightLv6;
                case 7:
                    return ChallengeUpgradeRarityWeightLv7;
                case 8:
                    return ChallengeUpgradeRarityWeightLv8;
                case 9:
                    return ChallengeUpgradeRarityWeightLv9;
                case 10:
                    return ChallengeUpgradeRarityWeightLv10;
                case 11:
                    return ChallengeUpgradeRarityWeightLv11;
                case 12:
                    return ChallengeUpgradeRarityWeightLv12;
                default:
                    return ChallengeUpgradeRarityWeightLv1;
            }
        }

        /// <summary>
        /// 取实际生效的升级稀有度权重（唯一分流点）：
        /// 挑战关卡 → ChallengeUpgradeRarityWeightByLevel；其余战斗类型 → UpgradeRarityWeightByLevel。
        /// 入参用 MapLevelBattleType（而非 bool），以后要按困难度/副本等更多维度分流，
        /// 只需在 UseChallengeUpgradeSetting 或本方法内加分支，调用点不变。
        /// </summary>
        public float[] ResolveUpgradeRarityWeight( MapLevelBattleType battleType , int level )
        {
            return UseChallengeUpgradeSetting(battleType)
                ? ChallengeUpgradeRarityWeightByLevel(level)
                : UpgradeRarityWeightByLevel(level);
        }

        public float[][] ExpUpgradeTypeByRarity = new float[][]
        {
            new float[] { 0 , 100f , 0 , 0 ,0 ,0 },
            new float[] { 0 , 100f , 0 , 0 ,0 ,0 },
            new float[] { 0 , 100f , 0 , 0 ,0 ,0 },
            new float[] { 0 , 100f , 0 , 0 ,0 ,0 },
            new float[] { 0 , 100f , 0 , 0 ,0 ,0 },
            new float[] { 0 , 100f , 0 , 0 ,0 ,0 },
        };

        //////////////////// AutoGenSkill（PMO 自动生成技能） ///////////////////
        // 详见 Docs/Daily/2026-09-01-PMO自动生成技能.md
        // 自动生成卡 = 属性池（英雄权重 + 基础行权重 - AutoGenSkillWeightThreshold：正值加权抽取 / 非正值等概率随机）
        //              × 稀有度模版索引（b） × 效果模版（a） × PropertySelection 数值反查。

        /// <summary>正常 SkillSelection 流程中，单个槽位出现自动生成技能的概率（0..1），逐槽独立掷骰</summary>
        public float AutoGenSkillAppearRate = 0f;

        /// <summary>
        /// a) 4×N 效果模版：每行 4 个系数（行间 '|'，列间 '#'），例如 "1.5#0#0#0|0.9#0.9#-0.3#0"。
        /// 系数 &gt;0 → 从正向属性池抽取；&lt;0 → 从负向属性池抽取；==0 → 空槽不生成词条。
        /// </summary>
        public float[][] AutoGenSkillEffectTemplates = new float[][] {

            new float[] { 1.6f,  0f,    0f,   0f },   // 0: 1 条正向 
            new float[] { 2.1f,  -0.7f, 0f,   0f },   // 1: 1 条正向  + 1 条负向 ×
            new float[] { 0.9f,  0.9f,  0f,   0f },   // 2: 2 条正向 
            new float[] { 1.2f,  1.2f, -0.9f, 0f },   // 3: 2 条正向 + 1 条负向
            new float[] { 1.1f,  0.6f, 0.25f,  0f },    // 4: 3 条正向 
        };

        /// <summary>
        /// b) 6×4 稀有度→模版索引：6 行（Common..Mythic），每行 4 个索引指向 AutoGenSkillEffectTemplates，-1 = 空。
        /// 一行有多个非 -1 值时随机取 1 套使用。行数不足 6 时按最后一行兜底。
        /// </summary>
        public int[][] AutoGenSkillRarityTemplateIndex = new int[][]
        {
                new int[] { 0, -1, -1, -1 },   // Common
                new int[] { 0,  1, -1, -1 },   // Good
                new int[] { 1, -1, -1, -1 },   // Rare
                new int[] { 1,  2, -1, -1 },   // Epic
                new int[] { 1, 2, 3, -1 },   // Legendary
                new int[] { 2, 3, 4, -1 },   // Mythic
        };

        /// <summary>
        /// c) 属性权重阈值：**局内权重 = 英雄行权重 + 默认（基础，Key=="0"）行权重 - 该阈值**。
        /// &gt; 0 → 进正向池并按该值加权抽取；&lt;= 0 → 进负向池（等概率随机）。
        /// 见 P10Ext.BuildAutoGenPropertyPools / BuildAutoGenSkillEntries。
        /// </summary>
        public float AutoGenSkillWeightThreshold = 4.0f;

        // 卡面标题（name）不再用固定字符串：由 BattleText.GetAutoGenSkillName(第 1 项属性) 决定
        // （P10BattleText 配 `AutoGenSkillName_{属性枚举名}` 专属名；未配置回退「属性名 + 强化」）。

        //////////////////// Adventure Settings ///////////////////
        public int Adventure_PositiveWeight = 500;

        //////////////////// Combo（二选一融合事件）Settings ///////////////////
        // 混池条目权重：角色类 50，阵营/职业类 100。
        // 语义 = 「阵营/职业类出现概率是角色类的 2 倍」；调平衡只改这两项，不改表。
        public int ComboWeightCharacter = 50;
        public int ComboWeightCampOrJob = 100;

        //////////////////// Mining ///////////////////////////
        
        public float[] MiningRateBase = new float[] { 400 , 400 , 400 , 400 , 400 , 400 };
        public float[] MiningRateLuckBonus = new float[] { 2 , 2 , 2 , 2 , 2 , 2 };
        public float[] MiningRateMax = new float[] { 800 , 800 , 800 , 800 , 800 , 800 };

        public int[] MiningMinCount = new int[] { 3 , 3 , 3 , 4 , 5 , 6 };
        public int[] MiningMaxCount = new int[] { 9 , 10 , 11 , 12 , 13 , 15 };

        public float[] MiningCritBase = new float[] { 50 , 50 , 50 , 50 , 50 , 50 };
        public float[] MiningCritLuckBonus = new float[] { 2 , 2 , 2 , 2 , 2 , 2 };
        public float[] MiningCritMax = new float[] { 300 , 300 , 300 , 300 , 300 , 300 };

        public float[] MiningRewardCountByRarity = new float[] { 1 , 1.5f , 2.0f , 3.0f  , 5.0f  , 10.0f };

        /////////////////// Exp //////////////////////////////
        public int BaseExp = 100;
        public float ExpPower = 1.2f;
        public float EliteFightExpMultiplier = 2f;
        public float BossFightExpMultiplier = 3f;

        public float ExpLevelUpAnimationDuration = 1.0f;

        /////////////////////// Armor //////////////////////////////
        /// <summary>护甲衰减系数（千分制：500 = 每个回合开始时护甲 ×0.5）</summary>
        public int ArmorDecayPct = 500;

        /// <summary>最大护甲阈值（千分制：1000 = 护甲 ≤ 生命上限 ×1.0）</summary>
        public int ArmorMaxPct = 1000;

        /////////////////////// Refresh（三选一刷新次数池）//////////////////////
        /// <summary>
        /// 刷新功能总开关。1 = 开启（默认），0 = 全局关闭：
        /// 所有三选一页都不显示刷新按钮，逻辑层也不接受 666 刷新请求（不消耗次数）。
        ///
        /// 与 <see cref="InitialRefreshCount"/> 的区别：
        /// - 本开关关掉的是「机制是否存在」——用于整体关闭该玩法（如某模式不适合刷新）；
        /// - InitialRefreshCount 只决定「本场有几次」，为 0 时按钮仍可能按
        ///   <see cref="RefreshButtonShowWhenEmpty"/> 显示为置灰态。
        /// </summary>
        public int EnableRefresh = 1;

        /// <summary>
        /// 初始刷新次数（全局共享池：Stat 事件链 + Exp 升级链所有三选一共用）。
        /// 0 = 本场默认无刷新（刷新按钮隐藏）；刷新次数卡（PMO id 83 TeamRefreshCount）可在战斗中追加。
        /// 运行期值存 FsBattleGlobalDynamicService（InitFromSetting 播种）。
        /// </summary>
        public int InitialRefreshCount = 2;

        /// <summary>
        /// 刷新重随的种子偏移步长：refreshSeed = 基础种子 + index × RoundRandSeedOffset
        /// + TotalRefreshConsumed × RefreshRandSeedOffset。
        /// TotalRefreshConsumed==0 时种子与旧版本完全一致（旧回放/旧关卡行为不变）。
        /// </summary>
        public int RefreshRandSeedOffset = 10007;

        /// <summary>
        /// 刷新次数为 0 时是否仍显示刷新按钮（置灰，点击提示「刷新次数已用完」）。
        /// 1 = 置灰常显；0 = 隐藏按钮（默认）。
        ///
        /// 【默认取 0 的原因】「要不要让玩家看见刷新这个机制」由 <see cref="EnableRefresh"/> 统一决定；
        /// 本项只回答「次数用光后按钮是否还留着」。默认隐藏，避免次数耗尽的关卡里
        /// 长期摆着一个点不出效果的灰按钮。想让玩家知道"还有机会恢复次数"时再配 1。
        /// </summary>
        public int RefreshButtonShowWhenEmpty = 1;

        ////////////////// Lucky Upgrade ////////////////////
        
        public float[] LuckyUpgradeBase = new float[] { 0 , 0 , 0 , 0 , 0 , 0 };
        public float[] LuckyUpgradeLuckyBonus = new float[] { 5f , 5f , 5f , 5f , 5f , 5f };
        public float[] LuckyUpgradePower = new float[] { 1.0f , 0.5f , 0.25f , 0.125f , .1f , 0.05f };
        public float[] LuckyUpgradeMaxRate = new float[] { 800 , 800 , 800 , 800 , 800 , 800 };

        public int InitialLucky = 10;
        public int LuckyUpgradeMaxOptionCount = 1;
        public int LuckyUpgradeMaxLevel = 1;

        /// <summary>
        /// 幸运升级**允许列表**（Default / Exp / Stat 三条链路共用，白名单）：只有命中列表的模式才生成幸运升级；
        /// 未命中 → `P10Ext.GetUpgradeOption` 直接返回全 0（不显示幸运角标、卡面稀有度也不按幸运抬升）。
        /// 判断接口：`P10Ext.IsLuckyUpgradeAllowedForUpgradeMode(battle, mode)`。
        /// 当前默认：None(0)/Property(1)/Skill(2)/AutoGenSkill(6)/Mixed(7)/CharacterProperty(9) 允许 →
        /// 等价于"Class(3) / SkillUnlock(4) / CharacterUpgrade(5) 三个模式忽略幸运升级"。
        /// 注：暂未接入表解析（UpdateSetting 无对应 case），先按此代码默认值运行；
        /// 后续要开放给策划时，新增 case "LuckyUpgradeAllowUpgradeModes" + 一个 P10UpgradeMode[] 解析方法即可。
        /// </summary>
        public P10UpgradeMode[] LuckyUpgradeAllowUpgradeModes = new P10UpgradeMode[]
        {
            P10UpgradeMode.None,            // Stat 侧 SelType=0（属性三选一，走 default 分支）
            P10UpgradeMode.Property,        // 属性三选一
            P10UpgradeMode.Skill,           // 技能三选一
            P10UpgradeMode.AutoGenSkill,    // PMO 自动生成技能
            P10UpgradeMode.Mixed,           // 混池
            P10UpgradeMode.CharacterProperty, // 单角色随机属性（AutoGen 路线，2026-11-25：允许幸运）
        };

        /////////////////// Fx Settings /////////////////////////////////
        /// 
        public float DefaultFxAutoRemoveDuration = 10.0f;


        ////////////////// Ticket Box /////////////////
        
        // 奖券系统总开关：1 开启（Process 阶段生成并传递 tickets 信息，UI 显示 Tickets 提示），0 关闭（不生成/不传递 tickets 信息）
        public int TicketEnable = 0;
        public bool IsTicketEnable => TicketEnable == 1;

        /// <summary>
        /// 奖券**允许列表**（Default / Exp / Stat 三条链路共用，白名单）：只有命中列表的模式才发奖券；
        /// 未命中 → `P10Ext.GenerateTicketsForOptions` 直接返回全 0（UI 不显示 Tickets 提示、AddTicket(0) 不改变数量）。
        /// 判断接口：`P10Ext.IsTicketAllowedForUpgradeMode(battle, mode)`。
        /// 与全局开关 <see cref="IsTicketEnable"/> **叠加**：TicketEnable=0 时全模式都不发奖券；
        /// =1 时再看本列表。
        /// 当前默认**空列表** = 全部模式都不发奖券（等价于"目前 ticket 全部类型都忽略"）。
        /// 注：暂未接入表解析（UpdateSetting 无对应 case），先按此代码默认值运行。
        /// </summary>
        public P10UpgradeMode[] TicketAllowUpgradeModes = new P10UpgradeMode[0];

        public int ticketCntMax = 9;
        public int ticketCntInit = 3;

        // 最多的产生奖券的选项数量
        public int ticketOptionCountMax = 2 ;

        // 每个选项最多产生的奖券数量
        public int ticketInSingleOptionMax = 2;

        // Tickets数量的随机权重 分别表示 0/1/2/3 奖券数量的权重
        public int[] ticketCountWeight_Lv1 = new int[] { 5 , 3 , 1, 0 };
        public int[] ticketCountWeight_Lv2 = new int[] { 5 , 3 , 1, 0 };
        public int[] ticketCountWeight_Lv3 = new int[] { 5 , 3 , 1, 0 };
        public int[] ticketCountWeight_Lv4 = new int[] { 5 , 3 , 1, 0 };
        public int[] ticketCountWeight_Lv5 = new int[] { 5 , 3 , 1, 0 };
        public int[] ticketCountWeight_Lv6 = new int[] { 5 , 3 , 1, 0 };

        public int[] ticketBoxRarityWeight = new int[] { 0 , 0 , 50, 35 , 15 , 0 };
    
        // Type : SkillSelection, StatusUpgrade , Mining , Adventure , DropItem 
        public int[] ticketBoxTypeWeight_Lv1 = new int[] { 20 , 20 , 20, 20 , 20 };
        public int[] ticketBoxTypeWeight_Lv2 = new int[] { 20 , 20 , 20, 20 , 20 };
        public int[] ticketBoxTypeWeight_Lv3 = new int[] { 30 , 30 , 60, 20 , 0 };
        public int[] ticketBoxTypeWeight_Lv4 = new int[] { 30 , 30 , 60, 20 , 0 };
        public int[] ticketBoxTypeWeight_Lv5 = new int[] { 30 , 30 , 60, 20 , 0 };
        public int[] ticketBoxTypeWeight_Lv6 = new int[] { 30 , 30 , 60, 20 , 0 };

        public float ticketRollDuration = 4f;
        public float ticketViewDuration = 1.5f;
        public int TimeBlockCountMin = 10;
        public int TimeBlockCountMax = 13;

        //////////////////// Class Upgrade ///////////////////
        // 职业升级图标：按 ClassSelectionClassType 顺序（1红暴击/2蓝大招/3绿恢复/4黄被动）填写 sprite 名，
        // 数据表 DRP10BattleSetting 中以 '#' 分隔，例如 "Icon_Class_Red#Icon_Class_Blue#Icon_Class_Green#Icon_Class_Yellow"
        public string[] ClassTypeIcons = new string[]{
            "img_head_qin",
            "img_head_omni",
            "img_head_he",
            "img_head_logic",
            "img_head_yuan"
        };

        /// <summary>
        /// 职业卡（JobSelection）的卡面英雄头像：按 <see cref="JobSelectionJobType"/> **固定顺序**填写 sprite 名，
        /// 数据表 DRP10BattleSetting 中以 '#' 分隔，顺序固定为：
        ///   [0] 1 守望（坦克） / [1] 5 赋能（辅助） / [2] 6 利刃（输出）。
        /// ⚠ JobType 的取值是 1/5/6（对齐 Hero.BattleCareerId），**不是 1/2/3**；
        ///   代码按值显式映射到下标（见 DlgSkillEventButton.GetJobTypeIconIndex），不能直接 -1。
        /// 本期先留空：留空 / 空名 / 越界 = 该职业卡不显示英雄头像（HeroIcon 隐藏），
        /// 后续只在表里补 sprite 名即自动生效，无需再改代码。
        /// </summary>
        public string[] JobTypeIcons = new string[]{
            "img_head_guard",
            "img_head_support",
            "img_head_damage",
        };

        /// <summary>
        /// 阵营 → 技能等级提升列表（campId 11..15 → 该阵营 ClassSelection 行的真实技能 Key）。
        /// 战斗初始化时由 P10DataService 从 P10BattleClassSelection 聚合；
        /// 供 Combo 22 / 后续技能升级逻辑读取（不改变原 ClassSelection 抽卡逻辑）。
        /// </summary>
        public Dictionary<int, List<string>> ClassSkillLevelUpLists = new Dictionary<int, List<string>>();

        /// <summary>
        /// 职业 → 技能等级提升列表（JobType 1/5/6 → 该职业 JobSelection 行的真实技能 Key）。
        /// 战斗初始化时由 P10DataService 从 P10BattleJobSelection 聚合。
        /// </summary>
        public Dictionary<int, List<string>> JobSkillLevelUpLists = new Dictionary<int, List<string>>();

        /// <summary>取阵营技能等级提升列表（未聚合返回空列表，不返回 null）</summary>
        public List<string> GetClassSkillLevelUpList(int campId)
        {
            return ClassSkillLevelUpLists != null && ClassSkillLevelUpLists.TryGetValue(campId, out var list)
                ? list : new List<string>();
        }

        /// <summary>取职业技能等级提升列表（未聚合返回空列表，不返回 null）</summary>
        public List<string> GetJobSkillLevelUpList(int jobType)
        {
            return JobSkillLevelUpLists != null && JobSkillLevelUpLists.TryGetValue(jobType, out var list)
                ? list : new List<string>();
        }

        /// <summary>
        /// 体系卡（ClassSelection）三选一面板内是否按 <see cref="ClassSelectionClassType"/> 去重：
        /// 1 = 同一流派（ClassType）最多出现 1 张（旧口径）；0 = 不去重，同流派可以出多张（默认）。
        /// 只影响**同一面板**的槽位分配，不改变「已拥有 / Default_ / 前置 SS」三条硬约束，
        /// 也不改变"同一张卡不重复出现"（usedKeys）。
        /// 表行缺失时取代码默认值 0；要回旧行为把表里配成 1。
        /// </summary>
        public int ClassSelectionTypeDedupe = 0;

        /// <summary>体系卡面板内是否按 ClassType 去重（1 = 去重，0 = 不去重）。</summary>
        public bool IsClassSelectionTypeDedupe => ClassSelectionTypeDedupe == 1;

        /// <summary>
        /// 体系卡（ClassSelection）的**兜底**抽卡权重列表（仅当卡面 <c>P10BattleClassSelection.SelectWeight &lt;= 0</c> 时使用）。
        /// 2026-11-20 起正表按卡面 SelectWeight 抽取：稀有度 1..6 → 25 / 100 / 200 / 400 / 800 / 1200；
        /// 本列表保留为旧数据 / 未配置行的兜底（每张卡的有效权重 = 其 RequireClassCount 对应档位）：
        ///   索引 0 = 门槛 0（通用卡）；1 = 门槛 1；2 = 门槛 2；3 = 门槛 3（专精卡）。
        ///
        /// 数据表 <c>P10BattleSetting</c> 中以 '#' 分隔，例如 "25#75#150#300"；表行缺失 / 长度不足 /
        /// 非正数时逐档回退代码默认值 25 / 75 / 150 / 300（见 `P10Ext.ResolveClassSelectionTierWeights`）。
        /// ⚠ 只决定「同级候选里哪张卡胜出」，不改变门槛定档（编队人数）、「前置 SS / 已拥有 / Layer / 同卡不重复」。
        /// ⚠ 2026-11-09 起替代旧的 `ClassSelectionFactionWeight`（HeroProperty 派系加权，已废弃）。
        /// </summary>
        public int[] ClassSelectionTierWeights = new int[] { 25, 75, 150, 300 };

        //////////////////// Job Upgrade ///////////////////
        /// <summary>
        /// 职业技能卡（JobSelection）三选一面板内是否按 <see cref="JobSelectionJobType"/> 去重：
        /// 1 = 同一职业最多出现 1 张；0 = 不去重（默认）。只影响同一面板槽位分配，
        /// 不改变「已拥有 / Default_ / 前置 SS」三条硬约束，也不改变同卡不重复。
        /// </summary>
        public int JobSelectionTypeDedupe = 0;

        /// <summary>职业技能卡面板内是否按 JobType 去重（1 = 去重，0 = 不去重）。</summary>
        public bool IsJobSelectionTypeDedupe => JobSelectionTypeDedupe == 1;

        /// <summary>
        /// 职业技能卡按「职业门槛档」抽卡的权重列表（每张卡的有效权重 = 其所属档位权重，同档内均分）：
        ///   索引 0 = 0/1 人门槛档（`RequireJobCount` 0/1，即 r1 + 中期 Buff M01–M12）；
        ///   索引 1 = 2 人门槛档（`RequireJobCount` 2，即 r3）；
        ///   索引 2 = 3 人及以上门槛档（`RequireJobCount` ≥3，即 r4）。
        ///
        /// 数据表 <c>P10BattleSetting</c> 中以 '#' 分隔，例如 "40#100#150"；表行缺失 / 长度不足 /
        /// 非正数时逐档回退代码默认值 40 / 100 / 150（见 `P10Ext.ResolveJobTierWeights`）。
        /// ⚠ 只决定「同级候选里哪张卡胜出」，不改变门槛定档（编队人数）与「前置 SS / 已拥有 / Layer / 同卡不重复」。
        /// </summary>
        public int[] JobSelectionTierWeights = new int[] { 40, 100, 150 };

        //////////////////// RollNext ///////////////////
        public float RollNextRollDuration = 1.0f;
        public int RollNextMinSwitchCount = 6;
        public int RollNextMaxSwitchCount = 10;

        //////////////////// DisplayRarity ///////////////////
        public float DisplayRarity_EnterActiveKeyDelay = 0.4f;
        public float DisplayRarity_RarityDisplayDuration = 2.0f;

        // DisplayRarity_RarityWeight 已删除（2026-11-29）：演出改为显示事件自身稀有度，不再抽 4/5/6。

        //////////////////// Text Settings ///////////////////

        public Color[] RarityColors = new Color[] { Color.white , Color.white , Color.white , Color.white , Color.white , Color.white };

        public Color CharacterColor = Color.white;
        public Color SkillColor = Color.white;
        public Color PropertyColor = Color.white;
        public Color DataColor = Color.white;
        public Color NegDataColor = Color.white;
        public Color ItemColor = Color.white;


        public Color GetColorByRarity(BattleRarity rarity )
        {
            var rarityIndex = P10Ext.RarityToIndex(rarity);
            if (RarityColors == null || RarityColors.Length <= (int)rarityIndex)
            {
                return Color.white;
            }
            return RarityColors[(int)rarityIndex];
        }

        public void ParseFloat( string input , ref float value )
        {
            if ( float.TryParse(input , out value) )
            {
                return;
            }
            value = 0;
            FsDebug.LogError($"[BattleSettings] ParseFloat {input} failed");
        }

        public void ParseInt( string input , ref int value )
        {
            if ( int.TryParse(input , out value) )
            {
                return;
            }
            value = 0;
            FsDebug.LogError($"[BattleSettings] ParseInt {input} failed");
        }

        public void ParseText( string input , ref string value )
        {
            value = input;
        }

        public void ParseVector3( string input , ref Vector3 value )
        {
            string[] values = input.Split('#');
            if ( float.TryParse(values[0] , out value.x) && float.TryParse(values[1] , out value.y) && float.TryParse(values[2] , out value.z) )
            {
                return;
            }
            value = Vector3.zero;
            FsDebug.LogError($"[BattleSettings] ParseVector3 {input} failed");
        }

        /// <summary>
        /// 解析颜色,从Html字符串解析颜色值
        /// </summary>
        /// <param name="input"></param>
        /// <param name="value"></param>
        public void ParseColor( string input , ref Color value )
        {
            if ( ColorUtility.TryParseHtmlString( "#"+input , out value) )
            {
                return;
            }
            value = Color.white;
            FsDebug.LogError($"[BattleSettings] ParseColor {input} failed");
        }

        public void ParseFloatArray( string input , ref float[] value )
        {
            string[] values = input.Split('#');
            value = new float[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                if ( float.TryParse(values[i] , out value[i]) )
                {
                    continue;
                }
                value[i] = 0;
                FsDebug.LogError($"[BattleSettings] ParseFloatArray {input} failed");
            }
        }

        public void ParseTextArray( string input , ref string[] value )
        {
            value = input.Split('#');
        }

        public void ParseIntArray( string input , ref int[] value )
        {
            string[] values = input.Split('#');
            value = new int[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                if ( int.TryParse(values[i] , out value[i]) )
                {
                    continue;
                }
                value[i] = 0;
                FsDebug.LogError($"[BattleSettings] ParseIntArray {input} failed");
            }
        }

        public void ParseColorArray( string input , ref Color[] value )
        {
            string[] values = input.Split('#');
            value = new Color[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                if ( ColorUtility.TryParseHtmlString( "#"+values[i] , out value[i]) )
                {
                    continue;
                }
                value[i] = Color.white;
                FsDebug.LogError($"[BattleSettings] ParseColorArray {input} failed");
            }
        }

        /// <summary>
        /// 多行分组解析（float）：行间用 '|' 分隔，行内用 '#' 分隔。
        /// 例："1.5#0#0#0|0.9#0.9#-0.3#0" → 2 行 × 4 列。
        /// </summary>
        public void ParseFloatArrayRows( string input , ref float[][] value )
        {
            if ( string.IsNullOrEmpty(input) )
            {
                value = new float[0][];
                return;
            }

            string[] rows = input.Split('|');
            value = new float[rows.Length][];
            for (int r = 0; r < rows.Length; r++)
            {
                ParseFloatArray(rows[r], ref value[r]);
            }
        }

        /// <summary>
        /// 多行分组解析（int）：行间用 '|' 分隔，行内用 '#' 分隔。
        /// 例："0#-1#-1#-1|0#1#-1#-1" → 2 行 × 4 列。
        /// </summary>
        public void ParseIntArrayRows( string input , ref int[][] value )
        {
            if ( string.IsNullOrEmpty(input) )
            {
                value = new int[0][];
                return;
            }

            string[] rows = input.Split('|');
            value = new int[rows.Length][];
            for (int r = 0; r < rows.Length; r++)
            {
                ParseIntArray(rows[r], ref value[r]);
            }
        }
        
        /// <summary>
        /// 战斗设置 JSON 快照（调试/日志用）：反射遍历全部 public 实例字段，**新增字段自动纳入，无需维护清单**
        /// （含 AutoGenSkill 段的 AutoGenSkillAppearRate / AutoGenSkillWeightThreshold /
        /// AutoGenSkillEffectTemplates / AutoGenSkillRarityTemplateIndex）。
        /// 数组 → 逗号拼接；交错数组 → 「字段名+行号」逐行输出。
        /// </summary>
        public string PrintBattleSettings()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("{");

            var fields = GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                AppendSettingValue(sb, fields[i].Name, fields[i].GetValue(this));
            }

            sb.Append("\n}");
            return sb.ToString();
        }

        private void AppendSettingValue(System.Text.StringBuilder sb, string key, object value)
        {
            if (value == null)
            {
                AddJsonProperty(sb, key, string.Empty, true);
                return;
            }

            if (value is string)
            {
                AddJsonProperty(sb, key, (string)value, true);
                return;
            }

            if (value is bool)
            {
                AddJsonProperty(sb, key, ((bool)value) ? 1 : 0);
                return;
            }

            if (value is float || value is int || value is long || value is double || value is short || value is byte)
            {
                AddJsonProperty(sb, key, value);
                return;
            }

            var array = value as System.Array;
            if (array == null)
            {
                // Color / Vector3 等结构体：直接取 ToString
                AddJsonProperty(sb, key, value.ToString(), true);
                return;
            }

            var elementType = value.GetType().GetElementType();
            if (elementType != null && elementType.IsArray)
            {
                // 交错数组：逐行输出「字段名+行号」（再递归进一维数组分支）
                for (int i = 0; i < array.Length; i++)
                {
                    AppendSettingValue(sb, key + i, array.GetValue(i));
                }
                return;
            }

            var line = new System.Text.StringBuilder();
            for (int i = 0; i < array.Length; i++)
            {
                if (i > 0) line.Append(",");
                line.Append(array.GetValue(i));
            }
            AddJsonProperty(sb, key, line.ToString(), true);
        }

        private void AddJsonProperty(System.Text.StringBuilder sb, string key, object value, bool isString = false, bool addComma = true)
        {
            if (sb.Length > 1) // 如果不是第一个属性，添加逗号
            {
                sb.Append(",").Append("\n");
            }
            sb.Append('"').Append(key).Append('"').Append(':');
            if (isString)
            {
                sb.Append('"').Append(value.ToString().Replace('"', '\"')).Append('"');
            }
            else
            {
                sb.Append(value.ToString());
            }
        }

        public void UpdateSetting( DRP10BattleSetting[] settings)
        {
            for (int i = 0; i < settings.Length; i++)
            {
                var setting = settings[i];
                string valueStr = setting.Value.ToString();
                switch ( setting.Key )
                {
                    // Default
                    case "TransitionTime_Default":
                        ParseFloat(valueStr, ref TransitionTime_Default);
                        break;
                    case "TransitionSceneMoveSpd_Default":
                        ParseFloat(valueStr, ref TransitionSceneMoveSpd_Default);
                        break;
                    case "TransitionRandomMoveDistance":
                        ParseFloat(valueStr, ref TransitionRandomMoveDistance);
                        break;
                    case "TransitionRandomMoveFrequency":
                        ParseFloat(valueStr, ref TransitionRandomMoveFrequency);
                        break;
                    case "UnitDisplayCutDurationAtk":
                        ParseFloat(valueStr, ref UnitDisplayCutDurationAtk);
                        break;
                    case "UnitDisplayCutDurationFinal":
                        ParseFloat(valueStr, ref UnitDisplayCutDurationFinal);
                        break;
                    // Fight
                    case "Fight_TransitionTime":
                        ParseFloat(valueStr, ref Fight_TransitionTime);
                        break;
                    case "Fight_TransitionSceneMoveSpd":
                        ParseFloat(valueStr, ref Fight_TransitionSceneMoveSpd);
                        break;
                    case "Fight_CallDuration":
                        ParseFloat(valueStr, ref Fight_CallDuration);
                        break;
                    case "Fight_CacheBuffDisplayDuration":
                        ParseFloat(valueStr, ref Fight_CacheBuffDisplayDuration);
                        break;
                    case "Fight_ReviveEnable":
                        ParseInt(valueStr, ref Fight_ReviveEnable);
                        break;
                    case "Fight_ReviveHpPct":
                        ParseFloat(valueStr, ref Fight_ReviveHpPct);
                        break;
                    case "Fight_ReviveBirthHoldTime":
                        ParseFloat(valueStr, ref Fight_ReviveBirthHoldTime);
                        break;
                    case "Fight_FinalSkillShowDuration":
                        ParseFloat(valueStr, ref Fight_FinalSkillShowDuration);
                        break;
                    case "Fight_HurtAnimDuration":
                        ParseFloat(valueStr, ref Fight_HurtAnimDuration);
                        break;
                    case "Fight_DeathAnimWindow":
                        ParseFloat(valueStr, ref Fight_DeathAnimWindow);
                        break;
                    case "Fight_DeathFadeDelay":
                        ParseFloat(valueStr, ref Fight_DeathFadeDelay);
                        break;
                    case "Fight_DeathFadeDuration":
                        ParseFloat(valueStr, ref Fight_DeathFadeDuration);
                        break;
                    // AllBegin
                    case "AllBegin_ShowBeginUIDuration":
                        ParseFloat(valueStr, ref AllBegin_ShowBeginUIDuration);
                        break;
                    case "AllBegin_ARDuration":
                        ParseFloat(valueStr, ref AllBegin_ARDuration);
                        break;
                    case "AllBegin_UnitBirthDelay":
                        ParseFloat(valueStr, ref AllBegin_UnitBirthDelay);
                        break;
                    case "AllBegin_UnitBirthInterval":
                        ParseFloat(valueStr, ref AllBegin_UnitBirthInterval);
                        break;
                    // TitleDisplay
                    case "TitleDisplayShowDuration":
                        ParseFloat(valueStr, ref TitleDisplayShowDuration);
                        break;
                    case "TitleDisplayCloseDuration":
                        ParseFloat(valueStr, ref TitleDisplayCloseDuration);
                        break;
                    // DropItem
                    case "DropItem_TransitionTime":
                        ParseFloat(valueStr, ref DropItem_TransitionTime);
                        break;
                    case "ItemShowDuration":
                        ParseFloat(valueStr, ref ItemShowDuration);
                        break;
                    case "ItemHideDuration":
                        ParseFloat(valueStr, ref ItemHideDuration);
                        break;
                    case "DropItem_ShowDuration":
                        ParseFloat(valueStr, ref DropItem_ShowDuration);
                        break;
                    case "DropItem_FlyDuration":
                        ParseFloat(valueStr, ref DropItem_FlyDuration);
                        break;
                    case "flyItemDuration":
                        ParseFloatArray(valueStr, ref flyItemDuration);
                        break;
                    // Buff
                    case nameof(BossDisableDurationReduction):
                        ParseFloat(valueStr, ref BossDisableDurationReduction);
                        break;
                    // case "Buff_TransitionTime":
                    //     ParseFloat(valueStr, ref Buff_TransitionTime);
                    //     break;
                    // case "Buff_ShowDuration":
                    //     ParseFloat(valueStr, ref Buff_ShowDuration);
                    //     break;
                    // case "Buff_HideDuration":
                    //     ParseFloat(valueStr, ref Buff_HideDuration);
                    //     break;
                    // case "BuffSeller_ShowDuration":
                    //     ParseFloat(valueStr, ref BuffSeller_ShowDuration);
                    //     break;
                    // case "BuffSeller_HideDuration":
                    //     ParseFloat(valueStr, ref BuffSeller_HideDuration);
                        // break;
                    // EndBattle
                    case "EndBattleDelay":
                        ParseFloat(valueStr, ref EndBattleDelay);
                        break;
                    // Class Upgrade
                    case "ClassTypeIcons":
                        ParseTextArray(valueStr, ref ClassTypeIcons);
                        break;
                    case "ClassSelectionTypeDedupe":
                        ParseInt(valueStr, ref ClassSelectionTypeDedupe);
                        break;
                    case "ClassSelectionTierWeights":
                        ParseIntArray(valueStr, ref ClassSelectionTierWeights);
                        break;
                    // Job Upgrade
                    case "JobTypeIcons":
                        ParseTextArray(valueStr, ref JobTypeIcons);
                        break;
                    case "JobSelectionTypeDedupe":
                        ParseInt(valueStr, ref JobSelectionTypeDedupe);
                        break;
                    case "JobSelectionTierWeights":
                        ParseIntArray(valueStr, ref JobSelectionTierWeights);
                        break;
                    // Fx Settings
                    case "DefaultFxAutoRemoveDuration":
                        ParseFloat(valueStr, ref DefaultFxAutoRemoveDuration);
                        break;
                    // // Skill
                    // case "Skill_TransitionTime":
                    //     ParseFloat(valueStr, ref Skill_TransitionTime);
                    //     break;
                    // case "Skill_ShowDuration":
                    //     ParseFloat(valueStr, ref Skill_ShowDuration);
                    //     break;
                    // case "Skill_HideDuration":
                    //     ParseFloat(valueStr, ref Skill_HideDuration);
                    //     break;
                    case "MaxSkillSelectionCount":
                        ParseInt(valueStr, ref MaxSkillSelectionCount);
                        break;
                    // 被动计数器（叠层测试，仅 Editor）；不进表时用代码默认值 0
                    case "AutoFullPassiveCounter":
                        ParseInt(valueStr, ref AutoFullPassiveCounter);
                        break;
                    // DamageInfo
                    case "Damage_BasicDodge":
                        ParseInt(valueStr, ref Damage_BasicDodge);
                        break;
                    case "Damage_BasicCriticalPct":
                        ParseInt(valueStr, ref Damage_BasicCriticalPct);
                        break;
                    case "Damage_BasicCriticalBonus":
                        ParseInt(valueStr, ref Damage_BasicCriticalBonus);
                        break;
                    case "Damage_FactorA":
                        ParseFloat(valueStr, ref Damage_FactorA);
                        break;
                    case "Damage_FactorB":
                        ParseFloat(valueStr, ref Damage_FactorB);
                        break;
                    case "Damage_FactorC":
                        ParseFloat(valueStr, ref Damage_FactorC);
                        break;
                    case "Damage_FactorD":
                        ParseFloat(valueStr, ref Damage_FactorD);
                        break;
                    case "DefAtkLevelCoef":
                        ParseFloat(valueStr, ref DefAtkLevelCoef);
                        break;
                    case "DefAtkLevelConst":
                        ParseFloat(valueStr, ref DefAtkLevelConst);
                        break;
                    case "Damage_ShowNumberDelay":
                        ParseFloat(valueStr, ref Damage_ShowNumberDelay);
                        break;
                    case "TargetHpDmgCapRatio":
                        ParseFloat(valueStr, ref TargetHpDmgCapRatio);
                        break;
                    // MpRecover
                    case "MpRecoverFromKill":
                        ParseInt(valueStr, ref MpRecoverFromKill);
                        break;
                    case "MpRecoverFromDamageNormal":
                        ParseInt(valueStr, ref MpRecoverFromDamageNormal);
                        break;
                    case "MpRecoverFromDamageFinal":
                        ParseInt(valueStr, ref MpRecoverFromDamageFinal);
                        break;
                    // // Chest
                    // case "Chest_TransitionTime":
                    //     ParseFloat(valueStr, ref Chest_TransitionTime);
                    //     break;
                    // case "Chest_ShowDuration":
                    //     ParseFloat(valueStr, ref Chest_ShowDuration);
                    //     break;
                    // case "Chest_HideDuration":
                    //     ParseFloat(valueStr, ref Chest_HideDuration);
                    //     break;
                    // P10Event 通用参数
                    case "P10Event_AppearVFX":
                        ParseText(valueStr, ref P10Event_AppearVFX);
                        break;
                    case "P10Event_LeaveVFX":
                        ParseText(valueStr, ref P10Event_LeaveVFX);
                        break;
                    case "P10Event_TransitionTime":
                        ParseFloat(valueStr, ref P10Event_TransitionTime);
                        break;
                    case "P10Event_ShowDuration":
                        ParseFloat(valueStr, ref P10Event_ShowDuration);
                        break;
                    case "P10Event_ResultDuration":
                        ParseFloat(valueStr, ref P10Event_ResultDuration);
                        break;
                    case "P10Event_HideDuration":
                        ParseFloat(valueStr, ref P10Event_HideDuration);
                        break;
                    case "P10Event_ShowInfoTime":
                        ParseFloat(valueStr, ref P10Event_ShowInfoTime);
                        break;
                    case "P10Event_AppearDuration":
                        ParseFloat(valueStr, ref P10Event_AppearDuration);
                        break;
                    // UpgradeSettings
                    case "UpgradeExpArray":
                        ParseFloatArray(valueStr, ref UpgradeExpArray);
                        break;
                    case "DefaultUpgradeRarityWeight":
                        ParseFloatArray(valueStr, ref DefaultUpgradeRarityWeight);
                        break;
                    case "ExpUpgradeRarityWeight":
                        ParseFloatArray(valueStr, ref ExpUpgradeRarityWeight);
                        break;
                    case "DefaultUpgradeCount":
                        ParseInt(valueStr, ref DefaultUpgradeCount);
                        break;
                    case "DefaultUpgradeMode":
                    {
                        int modeValue = 0;
                        ParseInt(valueStr, ref modeValue);
                        DefaultUpgradeMode = (P10UpgradeMode)modeValue;
                        break;
                    }
                    case "ExpUpgradeMode":
                    {
                        int modeValue = 0;
                        ParseInt(valueStr, ref modeValue);
                        ExpUpgradeMode = (P10UpgradeMode)modeValue;
                        break;
                    }
                    case "ChallengeDefaultUpgradeMode":
                    {
                        int modeValue = 0;
                        ParseInt(valueStr, ref modeValue);
                        ChallengeDefaultUpgradeMode = (P10UpgradeMode)modeValue;
                        break;
                    }
                    case "ChallengeExpUpgradeMode":
                    {
                        int modeValue = 0;
                        ParseInt(valueStr, ref modeValue);
                        ChallengeExpUpgradeMode = (P10UpgradeMode)modeValue;
                        break;
                    }
                    case "DefaultUpgradeBaseRarity":
                        ParseInt(valueStr, ref DefaultUpgradeBaseRarity);
                        break;
                    // ClickGambleBeforeBattle
                    case "ClickGambleBaseRarity":
                        ParseInt(valueStr, ref ClickGambleBaseRarity);
                        break;
                    case "ClickGambleMaxRarity":
                        ParseInt(valueStr, ref ClickGambleMaxRarity);
                        break;
                    case "ClickGamblePosibility":
                        ParseFloatArray(valueStr, ref ClickGamblePosibility);
                        break;
                    case "ClickGambleEnhancementFactor":
                        ParseFloatArray(valueStr, ref ClickGambleEnhancementFactor);
                        break;
                    case "ClickGambleLuckyBase":
                        ParseFloat(valueStr, ref ClickGambleLuckyBase);
                        break;
                    case "ClickGambleLuckyBouncs":
                        ParseFloat(valueStr, ref ClickGambleLuckyBouncs);
                        break;
                    case "ClickGambleLuckyMaxRate":
                        ParseFloat(valueStr, ref ClickGambleLuckyMaxRate);
                        break;
                    case "ExpUpgradeBaseRarity":
                        ParseInt(valueStr, ref ExpUpgradeBaseRarity);
                        break;
                    case "DefaultUpgradeTypeByRarity1":
                        ParseFloatArray(valueStr, ref DefaultUpgradeTypeByRarity[0]);
                        break;
                    case "DefaultUpgradeTypeByRarity2":
                        ParseFloatArray(valueStr, ref DefaultUpgradeTypeByRarity[1]);
                        break;
                    case "DefaultUpgradeTypeByRarity3":
                        ParseFloatArray(valueStr, ref DefaultUpgradeTypeByRarity[2]);
                        break;
                    case "DefaultUpgradeTypeByRarity4":
                        ParseFloatArray(valueStr, ref DefaultUpgradeTypeByRarity[3]);
                        break;
                    case "DefaultUpgradeTypeByRarity5":
                        ParseFloatArray(valueStr, ref DefaultUpgradeTypeByRarity[4]);
                        break;
                    case "DefaultUpgradeTypeByRarity6":
                        ParseFloatArray(valueStr, ref DefaultUpgradeTypeByRarity[5]);
                        break;
                    case "ExpUpgradeTypeByRarity1":
                        ParseFloatArray(valueStr, ref ExpUpgradeTypeByRarity[0]);
                        break;
                    case "ExpUpgradeTypeByRarity2":
                        ParseFloatArray(valueStr, ref ExpUpgradeTypeByRarity[1]);
                        break;
                    case "ExpUpgradeTypeByRarity3":
                        ParseFloatArray(valueStr, ref ExpUpgradeTypeByRarity[2]);
                        break;
                    case "ExpUpgradeTypeByRarity4":
                        ParseFloatArray(valueStr, ref ExpUpgradeTypeByRarity[3]);
                        break;
                    case "ExpUpgradeTypeByRarity5":
                        ParseFloatArray(valueStr, ref ExpUpgradeTypeByRarity[4]);
                        break;
                    case "ExpUpgradeTypeByRarity6":
                        ParseFloatArray(valueStr, ref ExpUpgradeTypeByRarity[5]);
                        break;
                    // AutoGenSkill（PMO 自动生成技能）
                    case "AutoGenSkillAppearRate":
                        ParseFloat(valueStr, ref AutoGenSkillAppearRate);
                        break;
                    case "AutoGenSkillEffectTemplates":
                        ParseFloatArrayRows(valueStr, ref AutoGenSkillEffectTemplates);
                        break;
                    case "AutoGenSkillRarityTemplateIndex":
                        ParseIntArrayRows(valueStr, ref AutoGenSkillRarityTemplateIndex);
                        break;
                    case "AutoGenSkillWeightThreshold":
                        ParseFloat(valueStr, ref AutoGenSkillWeightThreshold);
                        break;
                    // 卡面标题不在这里配：见 BattleText.GetAutoGenSkillName（P10BattleText 表的
                    // `AutoGenSkillUpgradeSuffix` / `AutoGenSkillName_{属性枚举名}`）
                    case "UpgradeRarityWeightLv1":
                        ParseFloatArray(valueStr, ref UpgradeRarityWeightLv1);
                        break;
                    case "UpgradeRarityWeightLv2":
                        ParseFloatArray(valueStr, ref UpgradeRarityWeightLv2);
                        break;
                    case "UpgradeRarityWeightLv3":
                        ParseFloatArray(valueStr, ref UpgradeRarityWeightLv3);
                        break;
                    case "UpgradeRarityWeightLv4":
                        ParseFloatArray(valueStr, ref UpgradeRarityWeightLv4);
                        break;
                    case "UpgradeRarityWeightLv5":
                        ParseFloatArray(valueStr, ref UpgradeRarityWeightLv5);
                        break;
                    case "UpgradeRarityWeightLv6":
                        ParseFloatArray(valueStr, ref UpgradeRarityWeightLv6);
                        break;
                    case "UpgradeRarityWeightLv7":
                        ParseFloatArray(valueStr, ref UpgradeRarityWeightLv7);
                        break;
                    case "UpgradeRarityWeightLv8":
                        ParseFloatArray(valueStr, ref UpgradeRarityWeightLv8);
                        break;
                    case "UpgradeRarityWeightLv9":
                        ParseFloatArray(valueStr, ref UpgradeRarityWeightLv9);
                        break;
                    case "UpgradeRarityWeightLv10":
                        ParseFloatArray(valueStr, ref UpgradeRarityWeightLv10);
                        break;
                    case "UpgradeRarityWeightLv11":
                        ParseFloatArray(valueStr, ref UpgradeRarityWeightLv11);
                        break;
                    case "UpgradeRarityWeightLv12":
                        ParseFloatArray(valueStr, ref UpgradeRarityWeightLv12);
                        break;
                    // 挑战关卡（ChallengeBattle）专用稀有度权重（'#' 分隔，6 值 = Common..Mythic）
                    case "ChallengeUpgradeRarityWeightLv1":
                        ParseFloatArray(valueStr, ref ChallengeUpgradeRarityWeightLv1);
                        break;
                    case "ChallengeUpgradeRarityWeightLv2":
                        ParseFloatArray(valueStr, ref ChallengeUpgradeRarityWeightLv2);
                        break;
                    case "ChallengeUpgradeRarityWeightLv3":
                        ParseFloatArray(valueStr, ref ChallengeUpgradeRarityWeightLv3);
                        break;
                    case "ChallengeUpgradeRarityWeightLv4":
                        ParseFloatArray(valueStr, ref ChallengeUpgradeRarityWeightLv4);
                        break;
                    case "ChallengeUpgradeRarityWeightLv5":
                        ParseFloatArray(valueStr, ref ChallengeUpgradeRarityWeightLv5);
                        break;
                    case "ChallengeUpgradeRarityWeightLv6":
                        ParseFloatArray(valueStr, ref ChallengeUpgradeRarityWeightLv6);
                        break;
                    case "ChallengeUpgradeRarityWeightLv7":
                        ParseFloatArray(valueStr, ref ChallengeUpgradeRarityWeightLv7);
                        break;
                    case "ChallengeUpgradeRarityWeightLv8":
                        ParseFloatArray(valueStr, ref ChallengeUpgradeRarityWeightLv8);
                        break;
                    case "ChallengeUpgradeRarityWeightLv9":
                        ParseFloatArray(valueStr, ref ChallengeUpgradeRarityWeightLv9);
                        break;
                    case "ChallengeUpgradeRarityWeightLv10":
                        ParseFloatArray(valueStr, ref ChallengeUpgradeRarityWeightLv10);
                        break;
                    case "ChallengeUpgradeRarityWeightLv11":
                        ParseFloatArray(valueStr, ref ChallengeUpgradeRarityWeightLv11);
                        break;
                    case "ChallengeUpgradeRarityWeightLv12":
                        ParseFloatArray(valueStr, ref ChallengeUpgradeRarityWeightLv12);
                        break;
                    // TextSettings
                    case "RarityColors":
                        ParseColorArray(valueStr, ref RarityColors);
                        break;
                    case "CharacterColor":
                        ParseColor(valueStr, ref CharacterColor);
                        break;
                    case "SkillColor":
                        ParseColor(valueStr, ref SkillColor);
                        break;
                    case "PropertyColor":
                        ParseColor(valueStr, ref PropertyColor);
                        break;
                    case "DataColor":
                        ParseColor(valueStr, ref DataColor);
                        break;
                                        case "NegDataColor":
                        ParseColor(valueStr, ref NegDataColor);
                        break;
                    case "ItemColor":
                        ParseColor(valueStr, ref ItemColor);
                        break;;
                    // Adventure
                    case "Adventure_PositiveWeight":
                        ParseInt(valueStr, ref Adventure_PositiveWeight);
                        break;
                    // Combo
                    case "ComboWeightCharacter":
                        ParseInt(valueStr, ref ComboWeightCharacter);
                        break;
                    case "ComboWeightCampOrJob":
                        ParseInt(valueStr, ref ComboWeightCampOrJob);
                        break;
                    // Mining
                    case "MiningRateBase":
                        ParseFloatArray(valueStr, ref MiningRateBase);
                        break;
                    case "MiningRateLuckBonus":
                        ParseFloatArray(valueStr, ref MiningRateLuckBonus);
                        break;
                    case "MiningRateMax":
                        ParseFloatArray(valueStr, ref MiningRateMax);
                        break;
                    case "MiningMinCount":
                        ParseIntArray(valueStr, ref MiningMinCount);
                        break;
                    case "MiningMaxCount":
                        ParseIntArray(valueStr, ref MiningMaxCount);
                        break;
                    case "MiningCritBase":
                        ParseFloatArray(valueStr, ref MiningCritBase);
                        break;
                    case "MiningCritLuckBonus":
                        ParseFloatArray(valueStr, ref MiningCritLuckBonus);
                        break;
                    case "MiningCritMax":
                        ParseFloatArray(valueStr, ref MiningCritMax);
                        break;
                    case "MiningRewardCountByRarity":
                        ParseFloatArray(valueStr, ref MiningRewardCountByRarity);
                        break;
                    // Exp
                    case "BaseExp":
                        ParseInt(valueStr, ref BaseExp);
                        break;
                    case "ExpPower":
                        ParseFloat(valueStr, ref ExpPower);
                        break;
                    case nameof(EliteFightExpMultiplier):
                        ParseFloat(valueStr, ref EliteFightExpMultiplier);
                        break;
                    case nameof(BossFightExpMultiplier):
                        ParseFloat(valueStr, ref BossFightExpMultiplier);
                        break;
                    case "ExpLevelUpAnimationDuration":
                        ParseFloat(valueStr, ref ExpLevelUpAnimationDuration);
                        break;
                    // Armor
                    case "ArmorDecayPct":
                        ParseInt(valueStr, ref ArmorDecayPct);
                        break;
                    case "ArmorMaxPct":
                        ParseInt(valueStr, ref ArmorMaxPct);
                        break;
                    // LuckyUpgrade
                    case "LuckyUpgradeBase":
                        ParseFloatArray(valueStr, ref LuckyUpgradeBase);
                        break;
                    case "LuckyUpgradeLuckyBonus":
                        ParseFloatArray(valueStr, ref LuckyUpgradeLuckyBonus);
                        break;
                    case "LuckyUpgradePower":
                        ParseFloatArray(valueStr, ref LuckyUpgradePower);
                        break;
                    case "LuckyUpgradeMaxRate":
                        ParseFloatArray(valueStr, ref LuckyUpgradeMaxRate);
                        break;
                    case "LuckyUpgradeMaxOptionCount":
                        ParseInt(valueStr, ref LuckyUpgradeMaxOptionCount);
                        break;
                    case "LuckyUpgradeMaxLevel":
                        ParseInt(valueStr, ref LuckyUpgradeMaxLevel);
                        break;
                    case "InitialLucky":
                        ParseInt(valueStr, ref InitialLucky);
                        break;
                    // Refresh（三选一刷新次数池）
                    case "EnableRefresh":
                        ParseInt(valueStr, ref EnableRefresh);
                        break;
                    case "InitialRefreshCount":
                        ParseInt(valueStr, ref InitialRefreshCount);
                        break;
                    case "RefreshRandSeedOffset":
                        ParseInt(valueStr, ref RefreshRandSeedOffset);
                        break;
                    case "RefreshButtonShowWhenEmpty":
                        ParseInt(valueStr, ref RefreshButtonShowWhenEmpty);
                        break;
                    // TicketBox
                    case "TicketEnable":
                        ParseInt(valueStr, ref TicketEnable);
                        break;
                    case "ticketCntMax":
                        ParseInt(valueStr, ref ticketCntMax);
                        break;
                    case "ticketCntInit":
                        ParseInt(valueStr, ref ticketCntInit);
                        break;
                    case "ticketOptionCountMax":
                        ParseInt(valueStr, ref ticketOptionCountMax);
                        break;
                    case "ticketInSingleOptionMax":
                        ParseInt(valueStr, ref ticketInSingleOptionMax);
                        break;
                    case "ticketCountWeight_Lv1":
                        ParseIntArray(valueStr, ref ticketCountWeight_Lv1);
                        break;
                    case "ticketCountWeight_Lv2":
                        ParseIntArray(valueStr, ref ticketCountWeight_Lv2);
                        break;
                    case "ticketCountWeight_Lv3":
                        ParseIntArray(valueStr, ref ticketCountWeight_Lv3);
                        break;
                    case "ticketCountWeight_Lv4":
                        ParseIntArray(valueStr, ref ticketCountWeight_Lv4);
                        break;
                    case "ticketCountWeight_Lv5":
                        ParseIntArray(valueStr, ref ticketCountWeight_Lv5);
                        break;
                    case "ticketCountWeight_Lv6":
                        ParseIntArray(valueStr, ref ticketCountWeight_Lv6);
                        break;
                    case "ticketBoxRarityWeight":
                        ParseIntArray(valueStr, ref ticketBoxRarityWeight);
                        break;
                    case "ticketBoxTypeWeight_Lv1":
                        ParseIntArray(valueStr, ref ticketBoxTypeWeight_Lv1);
                        break;
                    case "ticketBoxTypeWeight_Lv2":
                        ParseIntArray(valueStr, ref ticketBoxTypeWeight_Lv2);
                        break;
                    case "ticketBoxTypeWeight_Lv3":
                        ParseIntArray(valueStr, ref ticketBoxTypeWeight_Lv3);
                        break;
                    case "ticketBoxTypeWeight_Lv4":
                        ParseIntArray(valueStr, ref ticketBoxTypeWeight_Lv4);
                        break;
                    case "ticketBoxTypeWeight_Lv5":
                        ParseIntArray(valueStr, ref ticketBoxTypeWeight_Lv5);
                        break;
                    case "ticketBoxTypeWeight_Lv6":
                        ParseIntArray(valueStr, ref ticketBoxTypeWeight_Lv6);
                        break;
                    case "TimeBlockCountMin":
                        ParseInt(valueStr, ref TimeBlockCountMin);
                        break;
                    case "TimeBlockCountMax":
                        ParseInt(valueStr, ref TimeBlockCountMax);
                        break;
                    case "ticketRollDuration":
                        ParseFloat(valueStr, ref ticketRollDuration);
                        break;
                    case "ticketViewDuration":
                        ParseFloat(valueStr, ref ticketViewDuration);
                        break;
                    case "IsLearnFinal":
                        ParseInt(valueStr, ref IsLearnFinal);
                        break;
                    case "IsLearnPasv":
                        ParseInt(valueStr, ref IsLearnPasv);
                        break;

                    case "CameraShake_EnableCritOnly":
                        ParseInt(valueStr, ref CameraShake_EnableCritOnly);
                        break;

                    case "CameraShake_CritNormalOffsetX":
                        ParseFloat(valueStr, ref CameraShake_CritNormalOffsetX);
                        break;

                    case "CameraShake_CritNormalOffsetY":
                        ParseFloat(valueStr, ref CameraShake_CritNormalOffsetY);
                        break;

                    case "CameraShake_CritNormalDuration":
                        ParseFloat(valueStr, ref CameraShake_CritNormalDuration);
                        break;

                    case "CameraShake_CritNormalIntensity":
                        ParseFloat(valueStr, ref CameraShake_CritNormalIntensity);
                        break;

                    case "CameraShake_CritFinalOffsetX":
                        ParseFloat(valueStr, ref CameraShake_CritFinalOffsetX);
                        break;

                    case "CameraShake_CritFinalOffsetY":
                        ParseFloat(valueStr, ref CameraShake_CritFinalOffsetY);
                        break;

                    case "CameraShake_CritFinalDuration":
                        ParseFloat(valueStr, ref CameraShake_CritFinalDuration);
                        break;

                    case "CameraShake_CritFinalIntensity":
                        ParseFloat(valueStr, ref CameraShake_CritFinalIntensity);
                        break;

                    case "CameraShake_MaxOffset":
                        ParseFloat(valueStr, ref CameraShake_MaxOffset);
                        break;

                    case "CameraShake_Cooldown":
                        ParseFloat(valueStr, ref CameraShake_Cooldown);
                        break;

                    // Position Manager
                    case "EnablePositionManager":
                        ParseInt(valueStr, ref EnablePositionManager);
                        break;
                    case "PositionManager_DerivedDistance":
                        ParseFloat(valueStr, ref PositionManager_DerivedDistance);
                        break;
                    case "PositionManager_MeleeApproachSpeed":
                        ParseFloat(valueStr, ref PositionManager_MeleeApproachSpeed);
                        break;
                    case "PositionManager_ConfrontationYOffset":
                        ParseFloat(valueStr, ref PositionManager_ConfrontationYOffset);
                        break;
                    case "PositionManager_ConfrontationMaxPerSide":
                        ParseInt(valueStr, ref PositionManager_ConfrontationMaxPerSide);
                        break;
                    case "PositionManager_MoveBackSpeed":
                        ParseFloat(valueStr, ref PositionManager_MoveBackSpeed);
                        break;
                    case "PositionManager_ConfrontationRadius":
                        ParseFloat(valueStr, ref PositionManager_ConfrontationRadius);
                        break;
                    case "PositionManager_ConfrontationRadiusThreshold":
                        ParseFloat(valueStr, ref PositionManager_ConfrontationRadiusThreshold);
                        break;
                    // Range ChaseTarget
                    case "RangeChaseTarget_MaxAngle":
                        ParseFloat(valueStr, ref RangeChaseTarget_MaxAngle);
                        break;
                    // Duel Mode（英雄对决模式）
                    case "DuelModeHpScale":
                        ParseFloat(valueStr, ref DuelModeHpScale);
                        break;
                    case "DuelModeHealArmorGainScale":
                        ParseFloat(valueStr, ref DuelModeHealArmorGainScale);
                        break;

                    // RollNext
                    case "RollNextRollDuration":
                        ParseFloat(valueStr, ref RollNextRollDuration);
                        break;
                    case "RollNextMinSwitchCount":
                        ParseInt(valueStr, ref RollNextMinSwitchCount);
                        break;
                    case "RollNextMaxSwitchCount":
                        ParseInt(valueStr, ref RollNextMaxSwitchCount);
                        break;
                    // DisplayRarity
                    case "DisplayRarity_EnterActiveKeyDelay":
                        ParseFloat(valueStr, ref DisplayRarity_EnterActiveKeyDelay);
                        break;
                    case "DisplayRarity_RarityDisplayDuration":
                        ParseFloat(valueStr, ref DisplayRarity_RarityDisplayDuration);
                        break;
                    // Boss Mad（狂暴战意条）
                    case "BossMadEnable":
                        ParseInt(valueStr, ref BossMadEnable);
                        break;
                    case "BossMadDurations":
                        ParseFloatArray(valueStr, ref BossMadDurations);
                        break;
                    case "BossMadDamageRollback":
                        ParseFloat(valueStr, ref BossMadDamageRollback);
                        break;
                    case "BossMadRollbackFloorRatio":
                        ParseFloat(valueStr, ref BossMadRollbackFloorRatio);
                        break;
                    case "BossMadBuffDefaultBoss":
                        ParseText(valueStr, ref BossMadBuffDefaultBoss);
                        break;
                    case "BossMadBuffDefaultElite":
                        ParseText(valueStr, ref BossMadBuffDefaultElite);
                        break;


                }
            }

        }
    
    

    
    
    }
}
