using Game.Hotfix;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FrameSyncBattle
{
    public class FsAnglePoint
    {
        public Vector3 Position;
        public Vector3 Euler;

        public FsAnglePoint(Vector3 position, Vector3 euler)
        {
            this.Position = position;
            this.Euler = euler;
        }
    }

    public enum AdditionalSkillMode
    {
        Append,
        Replace
    }

    public class FsUnitAdditionalSkillData
    {
        public string[] InitSkills;
        public string[] InitSkillGroups;

        /// <summary>
        /// 预置 SS（SkillSelection / ClassSelection 表 Key，'|' 分隔后传入）。
        /// 由 EditorJD 单位面板填写，**施加范围 = 传单元素 units 列表**（只对该单位生效，见规划 §4.7 / §12）。
        /// 团队资源卡（77/80/81/82）不支持此路径 —— 已在 EditorController 侧校验剔除。
        /// </summary>
        public string[] InitSkillSelections;

        public AdditionalSkillMode Mode = AdditionalSkillMode.Append;
    }

    /// <summary>
    /// 战斗单位初始化数据的抽象基类。
    /// 子类各自持有属性来源（Player HeroInfo / Monster 查表参数 / 手动覆盖值），
    /// 在 GetInitData() 被调用时延迟计算 FsUnitPropertyData。
    /// </summary>
    public abstract class FsBattleStartUnitData
    {
        /**TypeId指向一个单位的默认配置 如美术方面*/
        public string TypeId;
        public bool ResearchBoss;
        public BattlePositionID positionID;
        /**额外初始技能数据 独立于属性初始化*/
        public FsUnitAdditionalSkillData AdditionalSkill;

        /// <summary>
        /// 生命系数：怪物最大生命 × 该值。
        /// 来源：P10BattleEventFight.LifeCoef；EditorJD 手填敌波也可设置。
        /// 默认 1；≤0 按 1 处理（兼容旧回放/漏填）。
        /// </summary>
        public float LifeCoef = 1f;

        /// <summary>
        /// 进攻系数：怪物物理攻击 / 魔法攻击 × 该值。
        /// 来源：P10BattleEventFight.AttackCoef；EditorJD 手填敌波也可设置。
        /// 默认 1；≤0 按 1 处理（兼容旧回放/漏填）。
        /// </summary>
        public float AttackCoef = 1f;

        /// <summary>
        /// 获取单位初始化数据。子类覆写此方法决定属性来源。
        /// </summary>
        /// <param name="hpScale">
        /// 生命上限倍率（英雄对决模式 = P10BattleSetting.DuelModeHpScale；普通战斗传 1 或省略）。
        /// 仅在原始 PropertyData 上乘一次并复制，不会污染调用方共享的数据。
        /// </param>
        public abstract FsUnitInitData GetInitData(FsBattleDataService dataService, float hpScale = 1f);

        /// <summary>
        /// 查询 TypeId 对应的 FsUnitTypeData，缺失时兜底 "Default"。
        /// </summary>
        public FsUnitTypeData GetUnitTypeData(FsBattleDataService dataService)
        {
            var typeData = dataService.GeUnitTypeData(TypeId);
            if (typeData == null)
                typeData = dataService.GeUnitTypeData("Default");
            return typeData;
        }

        /// <summary>
        /// 子类共用：根据已确定的 FsUnitPropertyData 构造 FsUnitInitData。
        /// 1) 先乘本单位的 LifeCoef / AttackCoef（Fight 行配置或 EditorJD 手填敌波）；
        /// 2) 再乘 hpScale（英雄对决模式）。
        /// 任一系数 != 1 时先复制 PropertyData，避免污染 FsOverrideStartUnitData 可能共享的属性对象。
        /// </summary>
        protected FsUnitInitData BuildInitData(FsBattleDataService dataService, FsUnitPropertyData property, float hpScale = 1f)
        {
            bool hasLifeCoef = property != null && LifeCoef > 0f && !Mathf.Approximately(LifeCoef, 1f);
            bool hasAttackCoef = property != null && AttackCoef > 0f && !Mathf.Approximately(AttackCoef, 1f);
            bool hasHpScale = property != null && hpScale > 0f && !Mathf.Approximately(hpScale, 1f);

            if (hasLifeCoef || hasAttackCoef || hasHpScale)
            {
                property = property.GetCopy();

                if (hasLifeCoef)
                    property.HpMax = DataCfgBattle.ScaleFightLife(property.HpMax, LifeCoef);

                if (hasAttackCoef)
                {
                    property.Attack = DataCfgBattle.ScaleFightAttack(property.Attack, AttackCoef);
                    property.MagicAttack = DataCfgBattle.ScaleFightAttack(property.MagicAttack, AttackCoef);
                }

                if (hasHpScale)
                    property.HpMax = Mathf.Max(1, Mathf.RoundToInt(property.HpMax * hpScale));
            }

            var unitTypeData = GetUnitTypeData(dataService);
            var result = new FsUnitInitData();
            result.SetUnitType(unitTypeData).SetPropertyData(property).SetPositionID(positionID);
            result.ResearchBoss = ResearchBoss;

            if (AdditionalSkill != null)
            {
                // InitSkills
                if (AdditionalSkill.InitSkills != null && AdditionalSkill.InitSkills.Length > 0)
                {
                    if (AdditionalSkill.Mode == AdditionalSkillMode.Replace)
                        result.InitSkills = AdditionalSkill.InitSkills;
                    else
                        result.MergeExtraSkills(AdditionalSkill.InitSkills);
                }
                else if (AdditionalSkill.Mode == AdditionalSkillMode.Replace)
                {
                    result.InitSkills = new string[0];
                }

                // InitSkillGroups
                if (AdditionalSkill.InitSkillGroups != null && AdditionalSkill.InitSkillGroups.Length > 0)
                {
                    if (AdditionalSkill.Mode == AdditionalSkillMode.Replace)
                        result.InitSkillGroups = AdditionalSkill.InitSkillGroups;
                    else
                        result.MergeExtraSkillGroups(AdditionalSkill.InitSkillGroups);
                }
                else if (AdditionalSkill.Mode == AdditionalSkillMode.Replace)
                {
                    result.InitSkillGroups = new string[0];
                }

                // InitSkillSelections（预置 SS）：独立于 InitSkills / InitSkillGroups，
                // **不受 Replace 模式影响**（Replace 语义只针对"配置表默认技能"），避免两套语义耦合。
                if (AdditionalSkill.InitSkillSelections != null && AdditionalSkill.InitSkillSelections.Length > 0)
                {
                    result.InitSkillSelections = AdditionalSkill.InitSkillSelections;
                }
            }

            return result;
        }
    }

    /// <summary>
    /// [Player] 属性来源：真实 HeroInfo，GetInitData 时通过 CalculateTotalAttr 查表计算（含装备）。
    /// </summary>
    public class FsPlayerStartUnitData : FsBattleStartUnitData
    {
        public HeroInfo HeroInfo;
        // Serialized with StartData, so replay never resolves equipment from current inventory.
        public FsUnitPropertyData PropertySnapshot;
        public EquipmentSetEffectDefinition[] EquipmentEffectsSnapshot;
        public bool EquipmentPhysicalAttackSnapshot;

        /// <summary>
        /// 【仅编辑器跑测注入】按"装备配置Id"直接配装，不依赖玩家库存实例（EditorJD 面板 EquipSpecs）。
        /// 由 <see cref="P10BattleUnitTestDataExt"/> 写入解析结果；正常战斗/怪物路径恒为 null。
        /// 与 <see cref="HeroInfo"/>.EquipEntityId 互斥：填了就只按这里的 Id 列表算属性与套装。
        /// </summary>
        public List<int> EditorEquipmentIds;

        /// <summary>与 <see cref="EditorEquipmentIds"/> 一一对应（0..MaxLevel）。</summary>
        public List<int> EditorEquipmentLvs;

        public override FsUnitInitData GetInitData(FsBattleDataService dataService, float hpScale = 1f)
        {
            if (PropertySnapshot == null || EquipmentEffectsSnapshot == null)
                CapturePlayerSnapshot();
            var result = BuildInitData(dataService, PropertySnapshot.GetCopy(), hpScale);
            result.ResearchPlayerOwned = true;
            result.EquipmentSetEffects = EquipmentEffectsSnapshot;
            result.EquipmentIsPhysicalAttack = EquipmentPhysicalAttackSnapshot;
            result.EquipmentAttackTypeCaptured = true;
            return result;
        }

        private void CapturePlayerSnapshot()
        {
            // 编辑器注入优先：不查玩家库存（避免"账号没这件装备就测不了"），其余公式与生产完全同源。
            if (EditorEquipmentIds != null && EditorEquipmentIds.Count > 0)
            {
                CaptureEditorEquipmentSnapshot();
                return;
            }

            PropertySnapshot = P10Ext.ParsePlayerProperty(HeroInfo);
            PropertySnapshot.ResearchEffects = HeroResearchEffects.CaptureEvents(HeroInfo);
            var equippedIds = new List<int>();
            foreach (var entityId in HeroInfo.EquipEntityId)
            {
                if (entityId <= 0) continue;
                var equipment = DataUtility.GetInfo.Equip.GetEquipmentInfo(entityId);
                if (equipment == null)
                {
                    Debug.LogError($"[EQSET][ERROR] HeroID={HeroInfo.HeroId} EquipmentEntityID={entityId} Reason=MissingEquippedInstance");
                    continue;
                }
                equippedIds.Add(equipment.EquipmentId);
                #if UNITY_EDITOR
                var equipCfg = Cfg.Ins.Equipment.Get(equipment.EquipmentId);
                Debug.Log($"[EQUIP][ITEM] HeroID={HeroInfo.HeroId} EquipEntityID={entityId} EquipmentID={equipment.EquipmentId} EquipType={equipCfg.EquipType} SetID={equipCfg.SetID} EnhanceType={equipCfg.EnhanceType} Lv={equipment.Lv} MaxLevel={equipCfg.MaxLevel}");
                #endif
            }
            EquipmentEffectsSnapshot = Cfg.Ins.Equipment.GetActiveSetEffects(equippedIds, HeroInfo.HeroId);
            EquipmentPhysicalAttackSnapshot = DataUtility.GetInfo.Hero.IsPhysicalAttackHero(HeroInfo);
        }

        /// <summary>
        /// 编辑器装备注入路径：用合成 <see cref="EquipmentInfo"/>（EquipEntityId 仅占位，不参与计算）走与生产完全相同的
        /// <see cref="P10Ext.ParsePlayerProperty"/> 公式，并按装备配置Id 取套装节点快照。
        /// 不写玩家库存（不调用 <c>Uinfo.Ins.Equip.AddEquips</c>），避免污染背包/新物品红点。
        /// </summary>
        private void CaptureEditorEquipmentSnapshot()
        {
            var equips = new List<EquipmentInfo>(EditorEquipmentIds.Count);
            for (int i = 0; i < EditorEquipmentIds.Count; i++)
            {
                int lv = EditorEquipmentLvs != null && i < EditorEquipmentLvs.Count ? EditorEquipmentLvs[i] : 0;
                equips.Add(new EquipmentInfo
                {
                    EquipEntityId = -(i + 1), // 占位：属性计算只用 EquipmentId/Lv
                    EquipmentId = EditorEquipmentIds[i],
                    Lv = lv,
                });
                #if UNITY_EDITOR
                var equipCfg = Cfg.Ins.Equipment.Get(EditorEquipmentIds[i]);
                Debug.Log($"[EQUIP][TEST] HeroID={HeroInfo.HeroId} EquipmentID={EditorEquipmentIds[i]} EquipType={equipCfg.EquipType} SetID={equipCfg.SetID} Lv={lv} MaxLevel={equipCfg.MaxLevel}（EditorJD EquipSpecs 注入，非库存实例）");
                #endif
            }

            PropertySnapshot = P10Ext.ParsePlayerProperty(HeroInfo, equips);
            PropertySnapshot.ResearchEffects = HeroResearchEffects.CaptureEvents(HeroInfo);
            EquipmentEffectsSnapshot = Cfg.Ins.Equipment.GetActiveSetEffects(EditorEquipmentIds, HeroInfo.HeroId);
            EquipmentPhysicalAttackSnapshot = DataUtility.GetInfo.Hero.IsPhysicalAttackHero(HeroInfo, true, equips);
        }
    }

    /// <summary>
    /// 敌方单位。真人防守方使用开战数据中的属性和装备套装快照。
    /// </summary>
    public class FsMonsterStartUnitData : FsBattleStartUnitData
    {
        public int MonsterId;
        public int Level;
        public int Star;
        public FsUnitPropertyData DefensePropertySnapshot;
        public EquipmentSetEffectDefinition[] DefenseEquipmentEffects;
        public bool DefenseEquipmentIsPhysicalAttack;

        public static FsMonsterStartUnitData FromDefense(int slotId, int heroId, int level, int star, DefenseHeroGrowth growth)
        {
            var start = new FsMonsterStartUnitData
            {
                TypeId = heroId.ToString(),
                positionID = BattlePositionID.FromSlotID(slotId),
                MonsterId = heroId,
                Level = level,
                Star = star,
            };
            if (growth == null) return start;

            var hero = new HeroInfo { HeroId = heroId, Lv = level, StarLv = star };
            var equipment = growth.Equipment.ToArray();
            var research = ResearchGrowthSnapshot.FromDefense(growth);
            var heroData = DataUtility.GetInfo.Hero;
            start.DefensePropertySnapshot = P10Ext.ParsePlayerProperty(hero, equipment, research);
            start.DefensePropertySnapshot.ResearchEffects = research.CaptureEffects(Cfg.Ins.HeroData.GetBattleCareerId(heroId));
            start.DefenseEquipmentEffects = Cfg.Ins.Equipment.GetActiveSetEffects(equipment.Select(item => item.EquipmentId), heroId);
            start.DefenseEquipmentIsPhysicalAttack = heroData.IsPhysicalAttackHero(hero, true, equipment, research);
            return start;
        }

        public override FsUnitInitData GetInitData(FsBattleDataService dataService, float hpScale = 1f)
        {
            if (DefensePropertySnapshot == null)
                return BuildInitData(dataService, P10Ext.ParseMonsterProperty(MonsterId, Level, Star), hpScale);

            var result = BuildInitData(dataService, DefensePropertySnapshot.GetCopy(), hpScale);
            result.ResearchDefenseSnapshot = true;
            result.EquipmentSetEffects = DefenseEquipmentEffects;
            result.EquipmentIsPhysicalAttack = DefenseEquipmentIsPhysicalAttack;
            result.EquipmentAttackTypeCaptured = true;
            return result;
        }
    }

    /// <summary>
    /// [Editor/Override] 属性来源：预先构造好的 FsUnitPropertyData，GetInitData 时直接使用。
    /// </summary>
    public class FsOverrideStartUnitData : FsBattleStartUnitData
    {
        public FsUnitPropertyData InitPropertyData;

        public override FsUnitInitData GetInitData(FsBattleDataService dataService, float hpScale = 1f)
        {
            return BuildInitData(dataService, InitPropertyData, hpScale);
        }
    }

    public class BigMapData
    {
        public int BigMapId;
        public int Stage;
        
        public MapLevelBattleType BattleType;

        public BigMapData(int bigMapId, int stage, MapLevelBattleType battleType)
        { BigMapId = bigMapId; Stage = stage; BattleType = battleType; }

        public BigMapData(int bigMapId)
        {
            BigMapId = bigMapId;
            var bigMapData = Cfg.Ins.Battle.GetBigMapLevel(bigMapId);
            Stage = bigMapData.Stage;
            BattleType = (MapLevelBattleType)bigMapData.BattleType;
        }

        public BigMapData(BigMapData other )
        {
            BigMapId = other.BigMapId;
            Stage = other.Stage;
            BattleType = other.BattleType;
        }
    }

    public class FsBattleStartData
    {
        /**场景模型*/
        public string SceneName;
        /**补给量 波次回血*/
        public int HealingRes;
        /**玩家阵容 左边队伍*/
        public List<FsBattleStartUnitData> PlayerTeamUnits = new();
        //敌方阵容 多波 右边队伍
        //public List<List<FsBattleStartUnitData>> WaveEnemyTeamUnits = new();

        // 大关卡 信息
        public BigMapData BigMapData;

        /// <summary>
        /// 是否英雄对决模式（由 P10BattleController / EditorJD 的开关写入）。
        /// 开启后：双方单位生命上限 × P10BattleSetting.DuelModeHpScale，
        /// 且以生命为主值的伤害/治疗、生命派生的护甲数值/护甲上限 ÷ 该系数。
        /// 写入后进入 Replay 快照（<see cref="FsBattleReplay.StartData"/>），回放/校验同口径。
        /// </summary>
        public bool IsDuelMode;

        /**每一波的抽象对象 可能是怪物 可能是随机事件*/
        public List<IWaveData> WaveDataList = new();

        /** EditorJD 自定义技能选择 SSKey（'|' 拆分后传入；null = 不启用 custom 优先） */
        public string[] CustomSkillSelectionKeys;
        /** EditorJD 自定义职业选择 SSKey（同上） */
        public string[] CustomClassSelectionKeys;

        /**
         * EditorJD 开局预置「团队 SS」（体系卡 / 全员卡 / 团队属性卡，'|' 拆分后传入；null = 不预置）。
         * 落地语义 = **生产语义**：体系卡/全员卡作用于全体存活玩家单位；团队属性技能整队只加一次。按数组顺序依次生效（决定前置链解锁顺序）。
         * 单位级隔离预置见 <see cref="FsUnitAdditionalSkillData.InitSkillSelections"/>。
         */
        public string[] InitTeamSkillSelectionKeys;

        //初始化操作
        public void Init()
        {
            BattleEventUtility.OnWaveClear();
        }

        public FsBattleStartData SetupBigMap(int bigMapId , int stageId )
        {
            BigMapData = new BigMapData(bigMapId);
            return this;
        }
        public FsBattleStartData AddWave(IWaveData waveData)
        {
            WaveDataList.Add(waveData);
            return this;
        }
        
        public FsBattleStartData AddEnemyWave(MapLevelID mapLevelId,List<FsBattleStartUnitData> wave , MapLevelBattleType battleType , int enermyIndex, int waveIndex )
        {
            // 先插入 GambleWave，再插入 EnemiesWave
            // AddWave(WaveData_ClickGambleBeforeBattle.Create(mapLevelId, enermyIndex, waveIndex ));
            AddWave( WaveData_Enemies.Create(
                mapLevelId,
                wave,
                battleType,
                enermyIndex,
                waveIndex
            ));
            return this;
        }
    }
}
