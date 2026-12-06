using Game.Hotfix;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FrameSyncBattle
{
    public partial class FsUnitLogic : FsEntityLogic
    {
        
        public string DisplayName => $"({PositionID.Display}){TeamID}-{ViewModel}";
        public bool IsTeamHost => EntityType == FsEntityType.TeamHost;
        public virtual bool IsTargetable => !IsTeamHost && !IsRemoved;
        public virtual bool IsFormationUnit => !IsTeamHost;
        private bool initialSkillsInstalled;
        /// <summary>
        /// 负面效果【种类】计数的复用集合：GetBadEffectKindCount 每次调用先清空再填。
        /// 遍历过程只读 Buff 数据、不回调战斗逻辑，因此不会重入。
        /// </summary>
        private readonly HashSet<string> badEffectKindScratch = new HashSet<string>();
        public FsUnitInitData Data => InitData as FsUnitInitData;
        /// <summary>开场阵容等待 AR State 发出出生请求，期间仅隐藏表现，不停止逻辑。</summary>
        public bool WaitingForInitialBirth { get; set; }

        /// <summary>
        /// 复活登场演出保护窗标志：SetRelive 置 true，LogicFrame 按 Fight_ReliveBirthHoldTime 计时后清除。
        /// 窗口期内 BState_Idle 等 Base 层 Enter 的 Idle 循环动画请求被抑制，
        /// 防止 Birth 登场淡入被同帧 Idle 覆盖（FsSpinePlayer 非出生动画会 KillSpawnedBirthFx）。
        /// </summary>
        public bool WaitingForReliveBirth { get; set; }

        /// <summary>复活登场保护窗剩余时长（逻辑帧驱动，秒）。</summary>
        public float ReliveBirthHoldTimer { get; set; }

        /// <summary>
        /// 波次胜利复活挂起标记：死亡瞬间若满足复活门槛（开关开 + 多波 PvE + 玩家方）则置 true，
        /// LogicFrame 的 DeadTimer→Remove 分支据此跳过移除（尸体表现照常淡出），等待 WinWait 结束后的统一复活。
        /// 复活执行或战斗收尾 CleanEntity 时清除。
        /// </summary>
        public bool PendingRelive { get; set; }
        /// <summary>
        /// 当前单位对应的英雄/怪物配置 Id。
        /// 编辑器占位单位（例如 Default、idol）以及配置缺失时的兜底单位可能使用非数字 Id，
        /// 这些单位没有可用于配表查询的 HeroId，统一返回 0。
        /// </summary>
        public int HeroId
        {
            get
            {
                return Data != null && int.TryParse(Data.Id, out var heroId) ? heroId : 0;
            }
        }
        public FsUnitTypeData TypeData { get; protected set; }
        public EquipmentSetRuntime EquipmentSets { get; private set; }
        /// <summary>活着的单位（英雄）场景滚动时保持世界位置，死亡后随场景移走</summary>
        public override bool KeepWorldPositionOnSceneRoll => !IsDead;

        /// <summary>波次胜利复活挂起的尸体不移除，等待 WinWait 结束后的统一复活</summary>
        protected override bool SuppressDeathRemove => PendingRelive;

        #region Property

        public float GetAttackRange()
        {
            return Property.Get(FsUnitPropertyType.AttackRange)/100f;
        }

        public float GetAttackInterval()
        {
            return 0.001f * Property.Get(FsUnitPropertyType.AttackInterval);
        }

        public float GetAttackSpeed()
        {
            return 0.001f * Property.Get(FsUnitPropertyType.AttackSpdPct);
        }

        public float GetFinalAttackInterval()
        {
            float attackInterval = GetAttackInterval();
            float attackSpeed = GetAttackSpeed();
            float finalAttackInterval = attackInterval / Mathf.Clamp(1f + attackSpeed , 0.2f, 5f);

            // [BattleLab 测试钩子] 我方单位攻击循环减量（默认 0 = 不生效）
            if (P10TestTuning.AttackIntervalDeltaMs > 0 && TeamID == BattleUnitTeam.Player)
            {
                finalAttackInterval = Mathf.Max(0.1f,
                    finalAttackInterval - P10TestTuning.AttackIntervalDeltaMs * 0.001f);
            }

            return finalAttackInterval;
        }

        /// <summary>
        /// 攻速倍率因子，用于动画播放和技能节点计时加速。
        /// 与 GetFinalAttackInterval() 使用相同的 clamp 范围 [0.2, 5.0]。
        /// 1.0 = 正常速度，2.0 = 双倍速（+100% 攻速加成）。
        /// </summary>
        public float GetAttackSpeedFactor()
        {
            float attackSpeed = GetAttackSpeed();
            return Mathf.Clamp(1f + attackSpeed, 0.2f, 5f);
        }

        public float GetHurtInterval()
        {
            // 目前看来受伤动画都是1.0秒，这个参数后续需要填表更新
            float HurtAnimDuration = RefBattle.P10DataService.GetBattleSetting().Fight_HurtAnimDuration;
            return HurtAnimDuration;
            //return Data.PropertyData.HurtInterval;
        }

        public Vector3 GetLocalPosition2World( Vector3 LocalPos )
        {
            // var defaultRot = Quaternion.Euler( TeamID == BattleUnitTeam.Player? P10BattleSetting.PlayerEular : P10BattleSetting.EnermyEular);
            var defaultRot = Quaternion.Euler(Euler);
            var worldPos = Position + defaultRot * LocalPos;
            return worldPos;
        }

        //受击体积半径
        public float Radius = 0.25f;
        public Vector3 HitOffsetWorld = Vector3.zero;

        public BattlePositionID PositionID { get; private set; }

        /// <summary>
        /// 单位的当前逻辑位置。
        /// 默认等于自身 (PositionID, TeamID)；进入对抗组后同步为组锚点；离开后恢复。
        /// </summary>
        public UnitLogicPosition RealTimeUnitLogicPosition { get; internal set; }

        public ChaseType ChaseType => (ChaseType)Data.ChaseType;
        public bool IsMelee => ChaseType == ChaseType.Melee;
        /// <summary>P10BattleUnit.Tag：玩家 1~99 / 怪物 101+（101 普通 / 102 精英 / 103 BOSS）。</summary>
        public int Tag => Data != null ? Data.Tag : 0;

        private bool m_IsPause;
        public bool IsPause => m_IsPause;

        public bool BeHitCheck(Vector3 hitPoint, float radius)
        {
            return DistanceUtils.DistanceBetween(this.GetBeHitPosition(),hitPoint) <= this.Radius + radius;
        }

        public Vector3 GetBeHitPosition()
        {
            return GetLocalPosition2World(HitOffsetWorld);
        }

        public Vector3 GetBeHitLocalPosition()
        {
            return HitOffsetWorld;
        }

        public Vector3 GetTopPositionWorld()
        {
            return GetLocalPosition2World(HitOffsetWorld ) + Vector3.up * Radius;
        }

        public Vector3 GetTopPositionLocal()
        {
            return Vector3.up * Radius;
        }

        // public Vector3 GetInitPosition()
        // {
        //     var posID = (BattlePositionID)GetCustomData("InitPosId");
        //     var posAngle = FsBattleUnity.Instance.Battle.DataService.GetTeamIndexPoint(TeamID,posID);
        //     return posAngle.Position;
        // }

        // 竞技场或显式启用英雄对决时，双方共用大招展示与队列等待流程。
        public bool DisplayFinalSkill => TeamID == BattleUnitTeam.Player
            || (TeamID == BattleUnitTeam.Enermy && RefBattle != null
                && (RefBattle.IsDuelMode
                    || RefBattle.StartData?.BigMapData?.BattleType == MapLevelBattleType.ArenaBattle));
        
        #endregion

        protected Dictionary<string, object> CustomData { get; private set; } = new Dictionary<string, object>();

        public object GetCustomData(string key)
        {
            CustomData.TryGetValue(key, out var value);
            return value;
        }

        public void SetCustomData(string key, object value)
        {
            if (CustomData.ContainsKey(key))
                CustomData.Remove(key);
            if(value!=null)
                CustomData.Add(key,value);
        }
        
        public override void Init(FsBattleLogic battle, BattleUnitTeam team, FsEntityType entityType, object initData)
        {
            WaitingForInitialBirth = false;
            base.Init(battle, team, entityType, initData);
            SetModel(Data.Model, Data.ModelScale);
            // 单位统一死亡移除时间:默认 2s,优先读取 P10BattleSetting 死亡演出公式(动画窗+0.5+淡出)
            DeadRemoveTime = 2f;
            try
            {
                var p10Setting = battle?.P10DataService?.GetBattleSetting();
                if (p10Setting != null && p10Setting.Fight_DeathRemoveTime > 0f)
                    DeadRemoveTime = p10Setting.Fight_DeathRemoveTime;
            }
            catch (Exception e)
            {
                FsDebug.LogWarning($"[FsUnitLogic] init DeadRemoveTime failed:{e.Message}");
            }
            PositionID = Data.PositionID;
            RealTimeUnitLogicPosition = new UnitLogicPosition(PositionID, TeamID);

            InitStatus(Data.PropertyData);
            if (IsTeamHost)
            {
                SkillHandler = new SkillHandler_V2(this);
                TargetSelectAI = new UnitTargetSelectAI(SelectTargetRx.Enemy, SelectTargetSort.Near);
                return;
            }
            //--attack
            // if (!string.IsNullOrEmpty(Data.AttackDataId))
            // {
            //     var unitAttackData = battle.DataService.GetAttackData(Data.AttackDataId);
            //     if(unitAttackData!=null)
            //         NormalAttack = new NormalAttackHandler(this, Data.PropertyData.AttackInterval,unitAttackData);
            // }
            //--move
            MoveService = new FsSimpleMoveService(this);
            MoveService.UpdateMoveSpeed(Property.GetAsFloat(FsUnitPropertyType.MoveSpeed,100f));
            MoverHandler = new FsUnitMoveHandler_V2();

            BuffHandler = new BuffHandler(this);
            SkillHandler = new SkillHandler_V2(this);

            UnitAI = new FsUnitAI_V2(battle,this);
            // Every unit can receive a teammate's equipment grant, even without its own set.
            EquipmentSets = new EquipmentSetRuntime(battle, this, Data.EquipmentSetEffects);
            // Strategy's Initialization Must be called after UnitAI 
            strategyAI = FsUnitStrategyAIFactory.CreateStrategyAI(this, battle);
            // GameAI = battle.AutoBattleAI;

            // 配置受击偏移
            if (!string.IsNullOrEmpty(Data.TargetInfo))
            {
                P10Ext.ParseToHitOffset(Data.TargetInfo, ref HitOffsetWorld, ref Radius);
            }

            // 按 ChaseType 派发不同 AI：Melee 走对抗组版本，Range 走水平角度过滤版本
            TargetSelectAI = IsMelee
                ? (UnitTargetSelectAI)new MeleeChaseTargetSelectAI(SelectTargetRx.Enemy, SelectTargetSort.Near)
                : new RangeChaseTargetSelectAI(SelectTargetRx.Enemy, SelectTargetSort.Near);
        }

        /// <summary>
        /// 施加「预置 SS」（EditorJD 单位面板填写，见 Docs/specs/2026-09-27_EditorJD预置SkillSelection_Plan.md §4.7）。
        ///
        /// **隔离由调用方决定**：给 <see cref="P10Ext.ApplySkillSelection"/> 传**单元素 units 列表**即"只对本单位生效"，
        /// 不需要额外 scope 参数；团队属性技能"整队只加一次"的折叠在单元素列表下自然等价。
        ///
        /// 业务校验已前移到 **EditorController 添加 SS 侧**
        /// （P10BattleControllerEditorJD.SanitizeInitSkillSelections：Key 不存在 / 团队资源卡不支持隔离 → 那里报错并剔除）；
        /// 此处只做解析与单位内去重。
        ///
        /// 全局"已选"账由 <see cref="P10Ext.ApplySkillSelection"/> 顺带写入，但开局单位创建早于
        /// PrecomputeSkillSelectionCache（该处会重置账本），因此由 <see cref="FsBattleLogic"/> 在该步之后统一播种（规划 §5-C2）。
        /// </summary>
        internal void InstallInitialSkills(FsBattleLogic battle)
        {
            if (initialSkillsInstalled || IsTeamHost || IsRemoved) return;
            initialSkillsInstalled = true;
            // 竞技场、普通爬塔、天赋点爬塔：已按真实星级解锁的英雄原生技能直接生效，不依赖局内三选一。
            // HeroStarSkill 是原生技能的权威来源；P10BattleUnit 可能缺某些被动组或仍指向旧版本。
            var battleType = battle.StartData?.BigMapData?.BattleType ?? MapLevelBattleType.None;
            bool useNativeStarSkills = battleType == MapLevelBattleType.ArenaBattle
                || battleType == MapLevelBattleType.TowerBattle
                || battleType == MapLevelBattleType.TalentTowerBattle;
            int starLevel = Property.Get(FsUnitPropertyType.Star);
            var nativeSkillViews = useNativeStarSkills && HeroId > 0
                ? DataUtility.GetCfg.HeroStarSkillData.GetSkillView(HeroId, starLevel)
                : null;
            var nativeGroupKeys = new HashSet<string>();
            if (nativeSkillViews != null)
            {
                foreach (var view in nativeSkillViews)
                {
                    if (view == null || string.IsNullOrEmpty(view.SkillKey)) continue;
                    var skill = battle.DataService.GetSkillParameterData(view.SkillKey);
                    if (skill == null)
                    {
                        if (view.IsUnlocked) FsDebug.LogWarning($"[NativeSkill] 找不到技能配置：Hero={HeroId}, Star={starLevel}, SkillKey={view.SkillKey}");
                        continue;
                    }
                    if (!skill.IsAttack && !skill.IsFinalSkill && !skill.IsPassive) continue;
                    if (!string.IsNullOrEmpty(skill.GroupKey)) nativeGroupKeys.Add(skill.GroupKey);
                }
            }

            // 其它模式完全沿用旧初始化；三个指定模式只由 HeroStarSkill 决定原生技能的版本和解锁星级。
            if (Data.InitSkills != null)
            {
                foreach (var skillId in Data.InitSkills)
                {
                    var data = (FsBattleSkillParameterData_DefaultSkill)battle.DataService.GetSkillParameterData(skillId);
                    if (data == null)
                    {
                        // 此前这里静默跳过：技能参数缺失时怪物会站着不动且没有任何日志，难以排查。
                        FsDebug.LogError($"NotFind SkillParameterData {skillId}（单位 {Data.Id} 安装初始技能失败，请检查 P10BattleSkillParameter 表是否包含该 Key 且运行时表数据已重新生成）");
                        continue;
                    }
                    if (!string.IsNullOrEmpty(data.GroupKey) && nativeGroupKeys.Contains(data.GroupKey)) continue;
                    SkillHandler.AddSkillByData(battle, data);
                }
            }

            if (Data.InitSkillGroups != null)
            {
                foreach (var skillGroupId in Data.InitSkillGroups)
                {
                    if (nativeGroupKeys.Contains(skillGroupId)) continue;
                    SkillHandler.AddInitSkillGroup(battle, skillGroupId, HeroId, starLevel);
                }
            }

            if (nativeSkillViews != null)
            {
                foreach (var view in nativeSkillViews)
                {
                    if (view == null || !view.IsUnlocked || string.IsNullOrEmpty(view.SkillKey)) continue;
                    var skill = battle.DataService.GetSkillParameterData(view.SkillKey);
                    if (skill == null || (!skill.IsAttack && !skill.IsFinalSkill && !skill.IsPassive)) continue;
                    SkillHandler.AddSkillByData(battle, skill);
                    if (!string.IsNullOrEmpty(skill.GroupKey)) SkillHandler.ConsumedSkillGroups.Add(skill.GroupKey);
                }
            }

            // 添加预置 SS（SkillSelection / ClassSelection）：EditorJD 单位面板填写，默认隔离模式（只对本单位生效）
            ApplyInitSkillSelections(battle);

            
        }

        private void ApplyInitSkillSelections(FsBattleLogic battle)
        {
            var keys = Data?.InitSkillSelections;
            if (keys == null || keys.Length == 0) return;
            if (battle?.DataService == null) return;

            var appliedThisUnit = new HashSet<string>();

            for (int i = 0; i < keys.Length; i++)
            {
                var raw = keys[i];
                if (string.IsNullOrWhiteSpace(raw)) continue;
                var key = raw.Trim();

                var ssData = battle.DataService.GetSkillSelectionData(key);
                if (ssData == null && key.StartsWith("SS_"))
                    ssData = battle.DataService.GetSkillSelectionData(key.Substring(3));

                if (ssData == null)
                {
                    UnityEngine.Debug.LogError(
                        $"[EditorJD-InitSS] 找不到 SS Key: {key}（单位 {Data.Id}）。请检查：" +
                        $"① Key 与表里是否一致；② 该行 Enable 是否为 1（Enable=0 的行不会注册进战斗数据）；③ 是否多写了 SS_ 前缀");
                    continue;
                }

                // 单位内去重（按解析后的规范 Key，兼容 CSL_X 与 SS_CSL_X 写法混用）
                if (!appliedThisUnit.Add(ssData.Key))
                {
                    UnityEngine.Debug.Log($"[EditorJD-InitSS] {ssData.Key} 在本单位重复填写，跳过（单位 {Data.Id}）");
                    continue;
                }

                // 个人卡归属提示：UnitRef 与本单位的单位 Id 不一致（仍按编辑器语义施加）
                if (!string.IsNullOrEmpty(ssData.UnitRef)
                    && ssData.UnitRef != Data.Id
                    && ssData.UnitRef != SkillSelectionData.AllPlayer
                    && ssData.UnitRef != SkillSelectionData.Team)
                {
                    UnityEngine.Debug.LogWarning(
                        $"[EditorJD-InitSS] {ssData.Key} 的 UnitRef={ssData.UnitRef} 与单位 {Data.Id} 不一致（仍按编辑器语义施加）");
                }

                // 施加：单元素 units 列表 = 只给本单位（隔离）
                P10Ext.ApplySkillSelection(battle, new List<FsUnitLogic> { this }, ssData.Key);
                UnityEngine.Debug.Log($"[EditorJD-InitSS][隔离模式] 仅对 unit {Data.Id} 生效：{ssData.Key}");

                // 全队卡填在单位字段里：语义提醒（线上是全队，这里只给本单位）
                if (ssData is ClassSelectionData || ssData.affectRange == SkillSelectionAffectRange.AllFriendUnit)
                {
                    var kind = ssData is ClassSelectionData ? "ClassSelection" : "AllFriendUnit";
                    UnityEngine.Debug.LogWarning(
                        $"[EditorJD-InitSS] {ssData.Key} 原本是全队卡（{kind}），当前为 Editor 隔离模式：仅对 unit {Data.Id} 生效；" +
                        $"线上全员语义请填 InitTeamSkillSelectionKeys");
                }
            }
        }

        protected override void LogicUpdate(FsBattleLogic battle, FsCmd cmd)
        {
            base.LogicUpdate(battle, cmd);
            if (IsTotalDead()) return;
            //复活登场保护窗：逻辑帧驱动计时，到点清除标志并放行 Base 层 Idle 动画
            if (WaitingForReliveBirth)
            {
                ReliveBirthHoldTimer -= battle.GetFrameDeltaTime(cmd);
                if (ReliveBirthHoldTimer <= 0f)
                {
                    ReliveBirthHoldTimer = 0f;
                    WaitingForReliveBirth = false;
                }
            }
            //AI SKILL ETC...
            // GameAI?.ProcessUnitAI(battle, this);
            // UnitAI?.OnEntityFrame(battle, this, battle.FrameLength, cmd);
            // MoveService.OnEntityFrame(battle, this, battle.FrameLength, cmd);
            // MoverHandler.OnEntityFrame(battle, this, battle.FrameLength, cmd);
            // NormalAttack?.OnEntityFrame(battle, this, battle.FrameLength, cmd);
            // BuffHandler.OnEntityFrame(battle, this, battle.FrameLength, cmd);
            // SkillHandler.OnEntityFrame(battle, this, battle.FrameLength, cmd);

            var deltaTime = battle.GetFrameDeltaTime(cmd);
            EquipmentSets?.Tick(deltaTime);
            // 首先调用策略类，决定了单位的下一个行为
            strategyAI?.OnEntityFrame(battle, this, deltaTime, cmd);
            // 切换状态，同时会调用Mover 和 Skill 的 OnFocusedEntityFrame
            UnitAI?.OnEntityFrame(battle, this, deltaTime, cmd);
            // 状态Handler MoveService是被动每帧会调用的
            BuffHandler?.OnEntityFrame(battle, this, deltaTime, cmd);
            MoveService?.OnEntityFrame(battle, this, deltaTime, cmd);

            // 这些Handler不处理具体的逻辑，只处理计时器
            MoverHandler?.OnEntityFrame(battle, this, deltaTime, cmd);
            SkillHandler.OnEntityFrame(battle, this, deltaTime, cmd);

        }



        // public FsAutoBattleAI GameAI { get; protected set; }
        public FsUnitStrategyAI strategyAI { get; protected set; }
        public FsUnitAI UnitAI { get; protected set; }
        public SkillHandler SkillHandler { get; protected set; }
        public BuffHandler BuffHandler { get; protected set; }
        // public IAttackHandler NormalAttack{ get; protected set; }
        public IMoveService MoveService { get; protected set; }
        
        public FsMoverHandler MoverHandler { get; protected set; }
        public UnitTargetSelectAI TargetSelectAI { get; protected set; }


        
        #region State 状态检查

        /// <summary>能否移动（不被禁足、不被眩晕）</summary>
        public bool CanMove()
        {
            return !StateFlags.HasAnyState(FsUnitStateFlag.Root | FsUnitStateFlag.Stun);
        }

        /// <summary>能否额外位移（不被禁锢）</summary>
        public bool CanExtraMove()
        {
            return !StateFlags.HasAnyState(FsUnitStateFlag.Immobilize);
        }

        /// <summary>能否攻击（不被缴械、不被眩晕）</summary>
        public bool CanAttack()
        {
            return SkillHandler != null && !StateFlags.HasAnyState(FsUnitStateFlag.Disarm | FsUnitStateFlag.Stun);
        }

        /// <summary>
        /// 能否施放大招（不被沉默、不被眩晕）。
        /// 2026-12-01 控制状态解耦：沉默只禁大招，不再拦普通攻击与被动；
        /// 该方法只在大招调度处使用，语义是"能否施放大招"。
        /// </summary>
        public bool CanCast()
        {
            return SkillHandler != null && !StateFlags.HasAnyState(FsUnitStateFlag.Silence | FsUnitStateFlag.Stun);
        }

        /// <summary>能否触发被动技能（不被破坏）；眩晕、沉默都不影响被动</summary>
        public bool CanPassive()
        {
            return !StateFlags.HasAnyState(FsUnitStateFlag.Break);
        }

        /// <summary>是否处于眩晕（独立状态，不由 Disarm/Root/Silence 组合推断）</summary>
        public bool HasStun()
        {
            return StateFlags.HasAnyState(FsUnitStateFlag.Stun);
        }

        /// <summary>能否被治疗（不被禁疗）</summary>
        public bool CanBeHealed()
        {
            return !StateFlags.HasAnyState(FsUnitStateFlag.HealBlock);
        }

        /// <summary>是否有嘲讽标记</summary>
        public bool HasTaunt()
        {
            return StateFlags.HasAnyState(FsUnitStateFlag.Taunt);
        }

        #endregion

        #region GetSomeThing
        
        public bool HasBuff(FsBattleLogic battle, string buffKey , FsUnitLogic source)
        {
            return BuffHandler.HasBuff(battle, buffKey, source);
        }

        public int GetBuffCount(FsBattleLogic battle, string buffKey , FsUnitLogic source )
        {
            return BuffHandler.GetBuffCount(battle, buffKey, source);
        }

        public int GetBuffCountByUniqueId(string uniqueId)
        {
            return BuffHandler.GetBuffCountByUniqueId(uniqueId);
        }

        public int GetBadEffectCount(FsBattleLogic battle )
        {
            if ( BuffHandler == null)
                return 0;
            var count = 0;
             BuffHandler.ForEachBuff( (buff) =>
            {
                if ( buff.IsBad(battle))
                {
                    count++;
                }
            });
            return count;
        }

        /// <summary>
        /// 目标负面效果【总层数】：遍历 BuffHandler，IsBad 的 Buff 累加 Count（层数）；
        /// 与 GetBadEffectCount（实例数）并存、互不影响。
        /// </summary>
        public int GetBadEffectLayerCount(FsBattleLogic battle)
        {
            if (BuffHandler == null)
                return 0;
            var count = 0;
            BuffHandler.ForEachBuff((buff) =>
            {
                if (buff.IsBad(battle))
                {
                    count += buff.Count;
                }
            });
            return count;
        }

        public int GetGoodEffectCount(FsBattleLogic battle )
        {
            if ( BuffHandler == null)
                return 0;
            var count = 0;
             BuffHandler.ForEachBuff( (buff) =>
            {
                if ( buff.IsGood(battle))
                {
                    count++;
                }
            });
            return count;
        }

        /// <summary>
        /// 目标身上负面效果的【种类数】：按种类去重，**不按实例数、不按层数**。
        /// 同一种负面由不同角色施加、或不同等级/普通·强化变体并存，都只算 1 种；
        /// 增益不计（只看 IsBad）；层数忽略。
        /// 分类由 FsBuffEffectKind 显式登记，未登记的 Key 按完整 Key 自成一种（不漏计、不误合并）。
        /// 与 GetBadEffectCount（实例数）互不影响；供系统参数 X=1019 与主值 105 共用同口径。
        /// </summary>
        public int GetBadEffectKindCount(FsBattleLogic battle)
        {
            if ( BuffHandler == null)
                return 0;

            var kinds = badEffectKindScratch;
            kinds.Clear();
             BuffHandler.ForEachBuff( (buff) =>
            {
                // 配置 Key 为空的实例无法分类：跳过，避免把互不相关的实例合并成同一种
                if ( !buff.IsBad(battle) || string.IsNullOrEmpty(buff.Id) )
                    return;
                kinds.Add(FsBuffEffectKind.GetKind(buff.Id));
            });
            return kinds.Count;
        }
        
        public bool HasDuplicatedSkill( FsBattleLogic battle, SkillSelectionData SSData )
        {
            // 主技能
            if ( SSData.skillData.TemplateType == SkillSelectionTemplate.NewSkill && HasSingleParentSkill(SSData.skillData.skillRef) )
                return true;

            if ( SSData.skillData.TemplateType == SkillSelectionTemplate.NewSkillGroup )
            {
                var resolvedKey = ResolveSkillGroupKey(battle, SSData.skillData.skillRef);
                if ( !string.IsNullOrEmpty(resolvedKey) && HasSingleParentSkill(resolvedKey) )
                    return true;
            }

            // 副技能
            if ( SSData.skillDataSec.TemplateType == SkillSelectionTemplate.NewSkill && HasSingleParentSkill(SSData.skillDataSec.skillRef) )
                return true;

            if ( SSData.skillDataSec.TemplateType == SkillSelectionTemplate.NewSkillGroup )
            {
                var resolvedKey = ResolveSkillGroupKey(battle, SSData.skillDataSec.skillRef);
                if ( !string.IsNullOrEmpty(resolvedKey) && HasSingleParentSkill(resolvedKey) )
                    return true;
            }

            return false;
        }

        public bool HasParentSkill( FsBattleLogic battle, SkillSelectionData SSData )
        {
            var  parentSkillConfig = SSData.parentSkill;
            if ( string.IsNullOrEmpty(parentSkillConfig))
                return false;

            var parSkills = parentSkillConfig.Split('|');
            foreach (var skillKey in parSkills)
            {
                // 第一阶段：直接作为 skillKey 检查
                if ( HasSingleParentSkill(skillKey) )
                    continue;

                // 第二阶段：作为 GroupSkillKey 解析后再检查
                var resolvedKey = ResolveSkillGroupKey(battle, skillKey);
                if ( !string.IsNullOrEmpty(resolvedKey) && HasSingleParentSkill(resolvedKey) )
                    continue;

                return false;
            }
            return true;
        }

        private string ResolveSkillGroupKey(FsBattleLogic battle, string groupKey)
        {
            if (string.IsNullOrEmpty(groupKey))
                return null;


            int heroId = this.HeroId;
            int starLevel = this.Property.Get(FsUnitPropertyType.Star);
            return battle.DataService.ResolveSkillKeyByGroup(groupKey, heroId, starLevel);
        }

        public bool HasSingleParentSkill( string skillKey )
        {
            if ( string.IsNullOrEmpty(skillKey))
                return false;

            // 1) 本单位技能表
            var learnedSkills = SkillHandler?.GetAllSkillIds();
            if ( learnedSkills != null )
            {
                if ( learnedSkills.Contains(skillKey)) return true;
                if ( learnedSkills.Contains( SS_SkillData.ParseToSkillSelectionKey(skillKey)))
                    return true;
            }

            // 2) 队伍虚拟宿主
            // TeamPassive(6)/TeamPassiveSkill(7) 由 SkillHandler.AddSkillByDataInternal 路由挂到
            // battle.GetOrCreateTeamHost(TeamID).SkillHandler（见 SkillHandler.cs），本单位的 SkillList 里永远没有它。
            // 升级卡的 ParentSkill / 重复判定必须以"本队已拥有"为准，否则这类被动的强化卡会被判成
            // 「前置技能未满足」而永久不出池（如 Black 的 SEL4_black_pasv_II_r1/r2a/r2b）。
            return HasTeamSkillOnHost(skillKey);
        }

        /// <summary>
        /// 团队技能（SkillType 6/7）是否已挂在队伍宿主上且归属本英雄。
        /// 归属口径：技能表 HeroId 为空/0 视为通用团队技能；否则必须等于本单位 HeroId，
        /// 避免把队友的团队技能当成本单位的升级前置。
        /// 同 GroupKey 视为已拥有，用于容忍宿主上的版本与当前星级解析结果不一致（星级/卡牌版本漂移）。
        /// </summary>
        private bool HasTeamSkillOnHost(string skillKey)
        {
            var battle = RefBattle;
            var hostHandler = battle?.FindExistingTeamHost(TeamID)?.SkillHandler;
            if (hostHandler == null) return false;

            var paramData = battle.DataService?.GetSkillParameterData(skillKey);
            if (paramData == null || !paramData.IsTeamSkill) return false;
            if (!IsSkillOwnedByThisHero(paramData)) return false;

            if (hostHandler.FindById(skillKey) != null) return true;

            var groupKey = paramData.GroupKey;
            if (string.IsNullOrEmpty(groupKey)) return false;

            var sameGroup = hostHandler.Find(skill => skill != null
                && skill.GroupKey == groupKey
                && IsSkillOwnedByThisHero(skill.SkillParamData));
            return sameGroup != null;
        }

        /// <summary>技能表 HeroId 是否归属本英雄（空 / "0" = 通用技能）。</summary>
        private bool IsSkillOwnedByThisHero(FsBattleSkillParameterData paramData)
        {
            if (paramData == null) return true;
            if (string.IsNullOrEmpty(paramData.HeroId)) return true;
            if (!int.TryParse(paramData.HeroId, out var ownerHeroId)) return true;
            return ownerHeroId == 0 || ownerHeroId == HeroId;
        }


        #endregion


        public void Pause()
        {
            // GameAI.PauseState = true;
            m_IsPause = true;
        }

        public void Unpause()
        {
            // GameAI.PauseState = false;
            m_IsPause = false;
        }


        /// <summary>
        /// 判断Unit是否处于待机状态，在Battle Wave 中，只有所有角色都待机才能推进到下一步
        /// </summary>
        /// <returns></returns>
        public virtual bool IsUnitHold()
        {
            if ( strategyAI != null )
            {
                return strategyAI.IsUnitReadyToEnd();
            }

            return true;
        }

        public int UseHealRes(FsBattleLogic battle, int res)
        {
            var loss = HpMax - HpCurrent;
            if (loss > 0)
            {
                var maxAdd = res;
                if (maxAdd > loss)
                    maxAdd = loss;
                int add = loss;
                if (add > maxAdd)
                    add = maxAdd;
                res -= add;
                this.HpCurrent += add;
            }
            return res;
        }

        public void OnHeal(FsBattleLogic battle, FsDamageInfo info)
        {
            
        }

        
        /// <summary>
        /// 伤害结算后 响应死亡等行为
        /// </summary>
        /// <param name="battle"></param>
        /// <param name="damageInfo"></param>
        public void OnCheckDead(FsBattleLogic battle, FsCmd cmd, FsDamageInfo damageInfo)
        {
            if (IsLogicallyDead)
            {
                
                SetKilled(battle,cmd, damageInfo);
            }
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            EquipmentSets?.Clear();
            // 死亡特效已改为 FsSpinePlayer 死亡演出(死亡动画→死亡材质→alpha淡出),此处不再生成 DeathVFX(2026-09-04)
            // if (!string.IsNullOrEmpty(Data.DeathVFX))
            // {
            //     battle.CreateFxEntity(Data.DeathVFX, 1f, Position, Euler);
            // }

            strategyAI?.OnRemove(battle);
            UnitAI?.OnRemove(battle);
            SkillHandler?.OnRemove(battle);
            BuffHandler?.OnRemove(battle);
            MoveService?.OnRemove(battle);
            MoverHandler?.OnRemove(battle);

            // 遍历所有的trigger dict
            foreach( var dictPair in triggerAsSourceDict )
            {
                foreach( var trigger in dictPair.Value )
                {
                    trigger.OnRemove(battle);
                }
                dictPair.Value.Clear();
            }
            foreach( var dictPair in triggerAsTargetDict )
            {
                foreach( var trigger in dictPair.Value )
                {
                    trigger.OnRemove(battle);
                }
                dictPair.Value.Clear();
            }
            triggerAsSourceDict.Clear();
            triggerAsTargetDict.Clear();
            triggerAsSourceDict = null;
            triggerAsTargetDict = null;
            
            base.OnRemove(battle);
        }

        #region Death Relive

        /// <summary>
        /// 生命值归零并且调用了SetDead() 正在播放死亡动画
        /// </summary>
        /// <returns></returns>
        public bool IsLive()
        {
            return !IsDead;
        }

        /// <summary>
        /// 彻底死亡无法复活了
        /// </summary>
        /// <returns></returns>
        public bool IsTotalDead()
        {
            return IsRemoved;
        }
        
        /// <summary>
        /// 设置复活 如果已经被移除了则无法复活
        /// 只有单位能复活
        /// 波次胜利复活路径（Fight_ReviveEnabled）：重新启用套装（先于血量计算，15% 基数含 MaxHp% 加成）、
        /// 按 Fight_ReviveHpPct 恢复血量、清 PendingRelive/DeadTimer、播 Birth 登场动画并开启保护窗；
        /// 兜底路径（旧调用/表开关关闭）：维持原行为 HpCurrent=1 + Idle。
        /// </summary>
        /// <param name="battleLogic"></param>
        public void SetRelive(FsBattleLogic battleLogic)
        {
            if (IsDead == false || IsTotalDead()) return;

            var setting = battleLogic?.P10DataService?.GetBattleSetting();
            bool waveRevive = PendingRelive && setting != null && setting.Fight_ReviveEnabled;

            if (waveRevive)
            {
                // 套装 Activate 排除死亡目标，恢复期间暂置存活；失败必须回滚，成功前不发布复活事件。
                IsDead = false;
                // D2：先恢复套装加成，再按恢复后的 HpMax 计算 15% 基数
                EquipmentSets?.ReEnable();
                var hpMax = Property.Get(FsUnitPropertyType.HpMax);
                HpCurrent = (int)Math.Ceiling(hpMax * setting.Fight_ReviveHpPct);
                if (HpCurrent <= 0)
                {
                    // 零上限/零恢复量不能成为成功复活。回退套装，保留挂起状态，
                    // 等后续合法属性恢复与战斗胜利；不回加权重、不发送复活事件。
                    IsDead = true;
                    EquipmentSets?.Clear();
                    return;
                }
                IsDead = false;
                PendingRelive = false;
                DeadTimer = 0f;

                // D6=A：登场 Birth 演出 + 保护窗（抑制 Idle 覆盖 Birth）
                ReliveBirthHoldTimer = setting.Fight_ReviveBirthHoldTime;
                WaitingForReliveBirth = true;
                PlayAnimation(AnimationConstant.Birth);

                battleLogic.RefreshAuraMembers();
                // 复活侧补账：SkillSelection 权重池回加（死亡时被 OnUnitDead 移除）；
                // 近战锁定组由波次末 PositionManager.OnWaveEnd 统一归位，无需单独处理
                battleLogic.SkillSelectionService?.OnUnitRevive(this);

                var evt = GameEvent.Create<GE_BattlePhaseUnitRevive>(battleLogic.GetCurrentCmd());
                evt.Unit = this;
                evt.RaiseToBattle(battleLogic);
                evt.Recycle();
            }
            else
            {
                HpCurrent = 1;
                if (HpCurrent <= 0)
                {
                    // 复活开关已关闭时恢复正常死亡移除，避免遗留挂起尸体。
                    PendingRelive = false;
                    return;
                }
                IsDead = false;
                PendingRelive = false;
                DeadTimer = 0f;
                battleLogic.RefreshAuraMembers();
                PlayAnimation(AnimationConstant.Idle);
            }
        }

        public override void SetDead(FsBattleLogic battle, FsCmd cmd)
        {
            if (IsTeamHost || IsDead) return;
            IsDead = true;
            EquipmentSets?.Clear();

            // 波次胜利复活：死亡瞬间评估挂起资格，挂起的尸体不进入 DeadTimer→Remove 流程
            PendingRelive = battle != null && ShouldPendingRelive(battle);

            var evt = GameEvent.Create<GE_BattlePhaseUnitDead>(cmd);
            evt.Unit = this as FsUnitLogic;

            evt.RaiseToBattle(battle);
            evt.Recycle();

            HpCurrent = 0;

            BuffHandler.OnDead(battle);
            ClearArmor();
            battle.RefreshAuraMembers();

            // 这里不播放死亡动画，而由fsm 控制动画的播放
            // PlayAnimation(AnimationConstant.Death);
        }

        /// <summary>
        /// 死亡瞬间评估是否挂起移除以等待波次胜利复活（D4 门禁：开关 + 多波 PvE 玩家方）。
        /// 竞技场/雷达掠夺为单场定胜负，胜利即战斗结束，复活无意义，直接排除。
        /// </summary>
        private bool ShouldPendingRelive(FsBattleLogic battle)
        {
            if (!TeamID.Equals(BattleUnitTeam.Player)) return false;
            var setting = battle.P10DataService?.GetBattleSetting();
            if (setting == null || !setting.Fight_ReviveEnabled) return false;

            var battleType = battle.StartData?.BigMapData?.BattleType ?? MapLevelBattleType.None;
            if (battleType == MapLevelBattleType.ArenaBattle || battleType == MapLevelBattleType.RadarRaidBattle)
                return false;
            // 仅多波 PvE：单波关卡胜负即战斗结束，没有"后续关卡"可续
            return battle.ProcessorHelper != null && battle.ProcessorHelper.TotalWave > 1;
        }
        
        /// <summary>
        /// 设置为被击杀
        /// 只有单位才能被击杀
        /// </summary>
        /// <param name="battle"></param>
        /// <param name="damageInfo"></param>
        public void SetKilled(FsBattleLogic battle,FsCmd cmd, FsDamageInfo damageInfo = null)
        {
            if (!IsDead && damageInfo != null)
                damageInfo.Source?.EquipmentSets?.OnKill(damageInfo);
            //可以记录最后完成击杀的DamageInfo对象
            SetDead(battle,cmd);
        }
        #endregion


        #region Trigger 

        private Dictionary<TriggerEntry,FsLinkedList<Trigger>> triggerAsSourceDict = new Dictionary<TriggerEntry, FsLinkedList<Trigger>>();
        private Dictionary<TriggerEntry,FsLinkedList<Trigger>> triggerAsTargetDict = new Dictionary<TriggerEntry, FsLinkedList<Trigger>>();

        internal void RemoveSkillTriggers(FsBattleLogic battle, SkillBase skill)
        {
            RemoveOwnedTriggers(triggerAsSourceDict, battle, skill);
            RemoveOwnedTriggers(triggerAsTargetDict, battle, skill);
        }

        private static void RemoveOwnedTriggers(Dictionary<TriggerEntry, FsLinkedList<Trigger>> dict, FsBattleLogic battle, SkillBase skill)
        {
            if (dict == null) return;
            foreach (var list in dict.Values)
            {
                var matches = new List<Trigger>();
                foreach (var trigger in list)
                    if (trigger is P10Trigger owned && owned.Skill == skill) matches.Add(trigger);
                foreach (var trigger in matches)
                {
                    list.Remove(trigger);
                    trigger.OnRemove(battle);
                }
            }
        }

        public void AddSkillTrigger( FsBattleLogic battle, SkillBase skill , Trigger trigger  )
        {
            if ( SkillHandler.FindById(skill.Key) == null )
            {
                FsDebug.LogError($"AddSkillTrigger Skill {skill.Key} not found. 挂载了不属于自己skill的trigger");
            }
            var triggerType = trigger.GetTriggerEntry();
            var triggerUnitFilter = trigger.GetUnitFilter();
            
            if ( triggerUnitFilter == TriggerUnitFilter.SelfAsSource )
            {
                if ( !triggerAsSourceDict.ContainsKey(triggerType) )
                {
                    triggerAsSourceDict[triggerType] = new FsLinkedList<Trigger>();
                }
                triggerAsSourceDict[triggerType].Add(trigger);
            }
            else if ( triggerUnitFilter == TriggerUnitFilter.SelfAsTarget )
            {
                if ( !triggerAsTargetDict.ContainsKey(triggerType) )
                {
                    triggerAsTargetDict[triggerType] = new FsLinkedList<Trigger>();
                }
                triggerAsTargetDict[triggerType].Add(trigger);
            }
        }


        public FsLinkedList<Trigger> GetTriggerAsSource(TriggerEntry type)
        {
            if ( triggerAsSourceDict == null ) return null;
            if (triggerAsSourceDict.ContainsKey(type))
            {
                return triggerAsSourceDict[type];
            }
            return null;
        }
        public FsLinkedList<Trigger> GetTriggerAsTarget( TriggerEntry type )
        {
            if ( triggerAsTargetDict == null ) return null;
            if (triggerAsTargetDict.ContainsKey(type))
            {
                return triggerAsTargetDict[type];
            }
            return null;
        }

        #endregion 


        // public override string DebugMsg()
        // {
        //     return $"id:{this.Id},pos:{this.Position},euler:{this.Euler},hp:{this.HpCurrent}";
        // }

        #if UNITY_EDITOR
        public override string DebugGUIMsg(FsBattleLogic battle)
        {
            var msg = $"UnitLogic Model:{this.Data.Model} | Id:{this.Id} | Team:{this.TeamID}";
            
            if ( FsBattleUnity.Instance?.debugLogicUnitProperty ?? false )
            {
            
                msg += $"\n HP: {this.HpCurrent} / HPMax: {this.Property.Get(FsUnitPropertyType.HpMax)} MP: {this.MpCurrent} Armor : { this.ArmorCurrent} \n";
                var priAttr = battle.DataService.GetBattleHeroPropertyFilterData(Data.Id);
                if ( priAttr != null)
                {
                    int count =0;
                    foreach (var item in priAttr.PropertyDict)
                    {
                        msg += $" {item.Key}: {this.Property.Get(item.Key)}";
                        count++;
                        if ( count == 4)
                        {
                            msg += "\n";
                            count = 0;
                        }
                    }
                    msg += $"\n {FsUnitPropertyType.AttackInterval}: {this.Property.Get(FsUnitPropertyType.AttackInterval)}";
                } else {
                    var property = new Dictionary<FsUnitPropertyType, float>(){
                        {FsUnitPropertyType.Attack, this.Property.Get(FsUnitPropertyType.Attack)},
                        {FsUnitPropertyType.Defend, this.Property.Get(FsUnitPropertyType.Defend)},
                        {FsUnitPropertyType.MagicAttack, this.Property.Get(FsUnitPropertyType.MagicAttack)},
                        {FsUnitPropertyType.MagicDefend, this.Property.Get(FsUnitPropertyType.MagicDefend)},
                        {FsUnitPropertyType.AttackSpdPct, this.Property.Get(FsUnitPropertyType.AttackSpdPct)},
                        {FsUnitPropertyType.CriticalPct, this.Property.Get(FsUnitPropertyType.CriticalPct)},
                        {FsUnitPropertyType.CriticalBonusPct, this.Property.Get(FsUnitPropertyType.CriticalBonusPct)},
                    };
                    foreach (var item in property)
                    {
                        msg += $" {item.Key}: {item.Value}";
                    } 
                    msg += $"\n {FsUnitPropertyType.AttackInterval}: {this.Property.Get(FsUnitPropertyType.AttackInterval)}";
                }
            }


            if ( FsBattleUnity.Instance?.debugLogicUnitState ?? false )
            {
                if ( strategyAI != null )
                {
                    msg += $"\n --------------------------- \n StrategyAI: \t{strategyAI.Fsm.CurrentStateName}  ";
                }
                if (UnitAI != null)
                {                
                    msg += $"\n UnitAI: \t Base:{UnitAI.CurrentBaseState} " ;
                    var view = ((FsBattleGame)RefBattle).GetViewByLogic(this);
                    if ( view != null)
                    {
                        msg += $" | Anim: \t{view.GetCurrentAnimation()}";
                    }
                }
                if ( MoverHandler != null )
                {
                    var mover = MoverHandler.GetMover();
                    if ( mover != null)
                    {
                        msg += $"\n Move: \t{mover.ToString()}";
                    }
                    else 
                        msg += $"\n Move: \tNone";
                }
            }
            // if ( NormalAttack != null )
            // {
            //     msg += $"\n Attack:{NormalAttack.GetCurrentState()}";
            // }

            
            if ( FsBattleUnity.Instance?.debugLogicUnitSkill ?? false )
            {
                if ( SkillHandler != null)
                {
                    msg += $"\n ----------------------- \n Base CD: \t {SkillHandler.GetBaseCoolDownTimer().ToString("00.0")} | {SkillHandler.GetBaseCoolDownInterval().ToString("00.0")} | Finish {SkillHandler.IsBaseCDFinished()}";

                    var skills = SkillHandler.GetSkills();
                    foreach (var skill in skills)
                    {
                        msg += $"\n Skill: \t ID({skill.Key}) | {skill.State} | TIMER {skill.StateTimer.ToString("00.0")} | CD {skill.CoolDownTimer.ToString("00.0")}{skill.CheckCoolDown()} | CO {skill.CostMp} | Counter {skill.GetPassiveCounter()}";
                    }
                }
            }

            if ( FsBattleUnity.Instance?.debugLogicUnitBuff ?? false )
            {
                if ( BuffHandler != null )
                {
                    msg += $"\n ----------------------- \n Buff: \t {BuffHandler.GetBuffCount( )}";
                    BuffHandler.ForEachBuff((buff) =>
                    {
                        msg += $"\n Buff: \t {buff.Id} | {buff.GetEffect()} | {buff.RuntimeKey} \n | TIMER {buff.Timer.ToString("00.0")} | Last {buff.LastTime } | Layer {buff.Count} | Max Layer {buff.MaxLayerCount} ";
                    });
                }
            }


            return msg;
        }
        #endif


    }
}

// [BattleLab 测试钩子 —— 实验用，实验后删除]
namespace FrameSyncBattle
{
    /// <summary>
    /// BattleLab 无头跑测用临时调参（默认 0 = 与原生逻辑一致）。环境变量：
    /// P10_TEST_ATK_DELTA_MS / P10_TEST_ULT_CD_DELTA_MS / P10_TEST_ULT_SHOW_DELTA_MS
    /// </summary>
    public static class P10TestTuning
    {
        public static readonly int AttackIntervalDeltaMs = Read("P10_TEST_ATK_DELTA_MS");
        public static readonly int PostFinalBaseCdDeltaMs = Read("P10_TEST_ULT_CD_DELTA_MS");
        public static readonly int FinalShowDeltaMs = Read("P10_TEST_ULT_SHOW_DELTA_MS");

        private static int Read(string name)
        {
            var raw = System.Environment.GetEnvironmentVariable(name);
            return int.TryParse(raw, out var v) ? v : 0;
        }
    }
}
