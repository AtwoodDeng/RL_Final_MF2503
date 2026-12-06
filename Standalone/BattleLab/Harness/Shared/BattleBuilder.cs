using System;
using System.Collections.Generic;
using System.Linq;
using FrameSyncBattle;
using Game.Hotfix;

namespace P10Battle.Harness
{
    /// <summary>把 JSON 配置转换为 FsBattleStartData（manual 手填敌波 / stage 反查关卡表）。</summary>
    public static class BattleBuilder
    {
        public static FsBattleStartData Build(BattleJsonConfig cfg, P10DataService p10DataService)
        {
            ValidateArenaHeroPositions(cfg);
            return cfg.IsStageMode ? BuildStage(cfg, p10DataService) : BuildManual(cfg);
        }

        /// <summary>与 DlgBattlePrepare 一致：竞技场英雄近战 Front、远程 Mid。须在加载表后调用。</summary>
        public static void ValidateArenaHeroPositions(BattleJsonConfig cfg)
        {
            if (cfg.IsStageMode || cfg.ResolvedBattleType != MapLevelBattleType.ArenaBattle) return;
            var rows = StandaloneDataTables.Get<DRP10BattleUnit>();
            void Check(IEnumerable<PlayerUnitConfig> units, BattleUnitTeam team, string label)
            {
                foreach (var unit in units.Where(u => u != null && u.IsEnabled))
                {
                    if (!cfg.TryResolveUnitKind(unit, team, out var kind, out _, out _) || kind != HarnessUnitKind.Hero)
                        continue;
                    var row = rows?.FirstOrDefault(r => r != null && r.Key == unit.UnitId);
                    var chase = row == null ? ChaseType.None : (ChaseType)row.ChaseType;
                    if (chase != ChaseType.Melee && chase != ChaseType.Range)
                        throw new InvalidOperationException($"[CFG-031] {label} unitId={unit.UnitId}: 缺少 P10BattleUnit 或不支持 ChaseType={chase}，无法验证竞技场排位");
                    var expected = chase == ChaseType.Melee ? BattlePositionRow.Front : BattlePositionRow.Mid;
                    BattleJsonConfig.TryParseRow(unit.PosRow, out var actual);
                    if (actual != expected)
                        throw new InvalidOperationException($"[CFG-032] {label} unitId={unit.UnitId} ChaseType={chase}: 必须在 {expected}1-3，实际 {unit.PosRow}{unit.PosIndex}（远程后排对应 Mid，不是 Back）");
                }
            }
            Check(cfg.PlayerUnits, BattleUnitTeam.Player, "playerUnits");
            for (var i = 0; i < cfg.Waves.Count; i++)
                Check(cfg.Waves[i].Units, BattleUnitTeam.Enermy, $"waves[{i}].units");
        }

        private static FsBattleStartData BuildManual(BattleJsonConfig cfg)
        {
            var start = new FsBattleStartData
            {
                SceneName = string.IsNullOrWhiteSpace(cfg.SceneName) ? "BattleJDTestPlayerBattleAI" : cfg.SceneName,
                HealingRes = cfg.HealingRes,
                IsDuelMode = cfg.IsDuelMode,
                CustomSkillSelectionKeys = cfg.CustomSkillSelectionKeys,
                CustomClassSelectionKeys = cfg.CustomClassSelectionKeys,
                InitTeamSkillSelectionKeys = cfg.InitTeamSkillSelectionKeys
            };

            foreach (var unit in cfg.PlayerUnits.Where(u => u != null && u.IsEnabled))
                start.PlayerTeamUnits.Add(ToUnit(unit, cfg, BattleUnitTeam.Player));

            var enemyIndex = 0;
            var battleType = cfg.ResolvedBattleType;
            foreach (var wave in cfg.Waves)
            {
                var units = new List<FsBattleStartUnitData>();
                foreach (var unit in wave.Units.Where(u => u != null && u.IsEnabled))
                    units.Add(ToUnit(unit, cfg, BattleUnitTeam.Enermy));
                start.AddEnemyWave(new MapLevelID(wave.MapId), units, battleType, enemyIndex, enemyIndex);
                enemyIndex++;
            }

            // 无大关卡信息时也要给 BigMapData（InitWaveAndProcessor 会复制它）。
            // BattleType 的优先级：显式 battleType（Arena/Tower/TalentTower） > bigMapId 的表内类型 > Normal。
            // 原因：BigMapLevel 表没有 ArenaBattle 行，Arena 口径只能靠配置项指定；Arena 还会跳过经验/升级波。
            if (battleType != MapLevelBattleType.NormalBattle)
            {
                if (cfg.BigMapId > 0)
                    Console.WriteLine($"[harness][warn] manual 模式已显式指定 battleType={battleType}，忽略 bigMapId={cfg.BigMapId}（BigMapData 用 Stage=0）");
                start.BigMapData = new BigMapData(0, 0, battleType);
            }
            else if (cfg.BigMapId > 0) start.SetupBigMap((int)cfg.BigMapId, (int)cfg.StageId);
            else start.BigMapData = new BigMapData(0, 0, MapLevelBattleType.NormalBattle);

            P10StageWaveBuilder.AssignMonsterWaveIndex(start, false);
            return start;
        }

        /// <summary>
        /// stage 模式：与 Unity「波次来源 = StageId」同一条链路（P10StageWaveBuilder.BuildFromStage），
        /// 会把 Stat/Loot/Adventure/Fight 等全部事件波按 MapLevel 链建出来，再补玩家队伍。
        /// </summary>
        private static FsBattleStartData BuildStage(BattleJsonConfig cfg, P10DataService p10DataService)
        {
            if (p10DataService == null)
                throw new InvalidOperationException("stage 模式需要 P10DataService 已初始化");

            var start = P10StageWaveBuilder.BuildFromStage((int)cfg.StageId, p10DataService);
            if (start == null)
                throw new InvalidOperationException($"Stage={cfg.StageId} 构建波次失败（Stage 不在 BigMapLevel/MapLevel 或有配置错误，见上方日志）");

            // 关卡表已经填了 SceneName/HealingRes/BigMapData；配置只在显式给值时覆盖，保证和 Unity 口径一致。
            if (!string.IsNullOrWhiteSpace(cfg.SceneName)) start.SceneName = cfg.SceneName;
            if (cfg.HealingRes > 0) start.HealingRes = cfg.HealingRes;
            start.IsDuelMode = cfg.IsDuelMode;
            start.CustomSkillSelectionKeys = cfg.CustomSkillSelectionKeys;
            start.CustomClassSelectionKeys = cfg.CustomClassSelectionKeys;
            start.InitTeamSkillSelectionKeys = cfg.InitTeamSkillSelectionKeys;

            if (cfg.ResolvedBattleType != MapLevelBattleType.NormalBattle)
                Console.WriteLine($"[harness][warn] stage 模式 battleType 由关卡表决定，配置 battleType={cfg.BattleType} 已忽略");

            foreach (var unit in cfg.PlayerUnits.Where(u => u != null && u.IsEnabled))
                start.PlayerTeamUnits.Add(ToUnit(unit, cfg, BattleUnitTeam.Player));

            ApplyWaveCoefOverrides(cfg, p10DataService, start);
            return start;
        }

        /// <summary>
        /// 内存里覆盖逐波攻/血系数（不改 xlsx/.bytes）。必须在 BuildFromStage 之后、StartBattle 之前调用：
        /// 战斗波运行期才从 DataService 取 Fight 行，这里改的是同一份缓存对象。
        /// </summary>
        private static void ApplyWaveCoefOverrides(BattleJsonConfig cfg, P10DataService p10DataService, FsBattleStartData start)
        {
            if (cfg.WaveCoefOverrides == null || cfg.WaveCoefOverrides.Count == 0) return;

            var dataService = p10DataService.DataService;
            if (dataService == null) return;

            var applied = new Dictionary<long, WaveCoefOverride>();
            foreach (var o in cfg.WaveCoefOverrides)
            {
                if (o == null || o.EventId <= 0) continue;
                if (applied.ContainsKey(o.EventId))
                    Console.WriteLine($"[harness][coef][warn] eventId={o.EventId} 重复覆盖，后者生效");
                applied[o.EventId] = o;
            }

            // Patch the data-service cache, including events inserted later by Scout.
            // Restricting this to start.WaveDataList silently skipped conditional fights.
            foreach (var entry in applied)
            {
                var eventId = entry.Key;
                var o = entry.Value;
                var fight = dataService.GetBattleEventFightData(new BattleWaveEventID(checked((int)eventId)));
                if (fight == null)
                {
                    Console.WriteLine($"[harness][coef][warn] eventId={eventId} 找不到 Fight 行，覆盖跳过");
                    continue;
                }

                var oldLife = fight.LifeCoef;
                var oldAtk = fight.AttackCoef;
                var oldLv = fight.MonsterLevel;
                if (o.LifeCoef > 0f) fight.LifeCoef = o.LifeCoef;
                if (o.AttackCoef > 0f) fight.AttackCoef = o.AttackCoef;
                if (o.MonsterLevel > 0) fight.MonsterLevel = o.MonsterLevel;
                Console.WriteLine($"[harness][coef] eventId={eventId} LifeCoef {oldLife} -> {fight.LifeCoef}, AttackCoef {oldAtk} -> {fight.AttackCoef}, MonsterLevel {oldLv} -> {fight.MonsterLevel}");
            }

        }

        private static FsBattleStartUnitData ToUnit(PlayerUnitConfig unit, BattleJsonConfig cfg, BattleUnitTeam team)
        {
            BattleJsonConfig.TryParseRow(unit.PosRow, out var row);
            var position = new BattlePositionID(row, unit.PosIndex);
            var hasEquipSpecs = !string.IsNullOrWhiteSpace(unit.EquipSpecs);

            if (!cfg.TryResolveUnitKind(unit, team, out var kind, out var code, out var msg))
                throw new InvalidOperationException($"[{code}] {msg}（配置校验应已拦截，Build 阶段异常）");

            switch (kind)
            {
                case HarnessUnitKind.Hero:
                {
                    var heroId = ParseInt(unit.UnitId, 0);
                    if (heroId <= 0 || !HeroExists(heroId))
                        throw new InvalidOperationException($"[CFG-027] unitId={unit.UnitId} 在 Hero 表不存在（hero 口径，两侧均查表）");
                    var heroUnit = new FsPlayerStartUnitData
                    {
                        TypeId = unit.UnitId,
                        positionID = position,
                        HeroInfo = new HeroInfo
                        {
                            HeroId = heroId,
                            Lv = unit.Level,
                            StarLv = unit.Star
                        },
                        AdditionalSkill = BuildAdditionalSkill(unit, cfg)
                    };
                    ApplyEquipSpecs(heroUnit, unit, heroId, team);
                    return heroUnit;
                }
                case HarnessUnitKind.Monster:
                {
                    if (hasEquipSpecs)
                        throw new InvalidOperationException($"[CFG-026] unitId={unit.UnitId} 为 monster 口径但填了 equipSpecs（改 unitKind/enemyUnitSource=hero）");
                    // 敌人使用表内属性（MonsterId 来自单位 Key，若为非数字则回退默认 1）
                    return new FsMonsterStartUnitData
                    {
                        TypeId = unit.UnitId,
                        positionID = position,
                        MonsterId = ParseInt(unit.UnitId, 1),
                        Level = unit.Level,
                        Star = unit.Star,
                        LifeCoef = unit.LifeCoef > 0f ? unit.LifeCoef : 1f,
                        AttackCoef = unit.AttackCoef > 0f ? unit.AttackCoef : 1f,
                        AdditionalSkill = BuildAdditionalSkill(unit, cfg)
                    };
                }
                default: // Override
                {
                    if (hasEquipSpecs)
                        throw new InvalidOperationException($"[CFG-025] unitId={unit.UnitId} 为 override 口径但填了 equipSpecs（useTableProperty=false 无装备落点）");
                    return new FsOverrideStartUnitData
                    {
                        TypeId = unit.UnitId,
                        positionID = position,
                        InitPropertyData = BuildProperty(unit),
                        AdditionalSkill = BuildAdditionalSkill(unit, cfg)
                    };
                }
            }
        }

        /// <summary>hero 口径查表校验（CFG-027）：Hero 表未加载时放行，交给运行期属性计算报错。</summary>
        private static bool HeroExists(int heroId)
        {
            var rows = StandaloneDataTables.Get<DRHero>();
            if (rows == null || rows.Length == 0) return true;
            for (var i = 0; i < rows.Length; i++)
                if (rows[i].Id == heroId) return true;
            return false;
        }

        /// <summary>
        /// 把 <c>equipSpecs</c> 解析成装备配置Id/强化等级，交给 <see cref="FsPlayerStartUnitData"/> 的编辑器注入字段
        /// （与 EditorJD 同一条数据链路：属性快照 + 套装快照 + 攻击类型快照都在 CaptureEditorEquipmentSnapshot 里生成）。
        /// 同时打印一行局内属性，便于与无装备配置做 A/B 核对。
        /// </summary>
        private static void ApplyEquipSpecs(FsPlayerStartUnitData unit, PlayerUnitConfig unitConfig, int heroId, BattleUnitTeam team)
        {
            var equips = new List<EquipmentInfo>();
            var parsed = HarnessEquipSpec.Parse(unitConfig.EquipSpecs, heroId);
            if (parsed.HasAny)
            {
                unit.EditorEquipmentIds = parsed.EquipmentIds;
                unit.EditorEquipmentLvs = parsed.EnhanceLvs;

                for (var i = 0; i < parsed.EquipmentIds.Count; i++)
                {
                    equips.Add(new EquipmentInfo
                    {
                        EquipEntityId = -(i + 1), // 占位：属性计算只用 EquipmentId/Lv
                        EquipmentId = parsed.EquipmentIds[i],
                        Lv = parsed.EnhanceLvs[i],
                    });
                }
            }

            // 局内属性一览（无装备时是基线，便于 A/B）；与战斗初始化走同一个 ParsePlayerProperty
            var property = P10Ext.ParsePlayerProperty(unit.HeroInfo, equips.Count > 0 ? equips : null);
            Console.WriteLine($"[harness][attr] side={team} HeroID={heroId} 装备件数={equips.Count} " +
                              $"HpMax={property.HpMax} Attack={property.Attack} MagicAttack={property.MagicAttack} " +
                              $"Defend={property.Defend} MagicDefend={property.MagicDefend} " +
                              $"CritPct={property.CriticalPct} CritBonus={property.CriticalBonus} " +
                              $"AttackInterval={property.AttackInterval} AttackSpeed={property.AttackSpeed}");
        }

        private static FsUnitAdditionalSkillData BuildAdditionalSkill(PlayerUnitConfig unit, BattleJsonConfig cfg)
        {
            var extraSkills = unit.ExtraInitSkills ?? cfg.ExtraInitSkills;
            var extraSelections = unit.ExtraInitSkillSelections ?? cfg.ExtraInitSkillSelections;
            if ((extraSkills == null || extraSkills.Length == 0) &&
                (extraSelections == null || extraSelections.Length == 0) &&
                !unit.ReplaceDefaultSkills)
                return null;

            return new FsUnitAdditionalSkillData
            {
                InitSkills = extraSkills,
                InitSkillSelections = extraSelections,
                Mode = (unit.ReplaceDefaultSkills || cfg.ReplaceDefaultSkills)
                    ? AdditionalSkillMode.Replace
                    : AdditionalSkillMode.Append
            };
        }

        public static FsUnitPropertyData BuildProperty(PlayerUnitConfig u)
        {
            return new FsUnitPropertyData
            {
                Level = u.Level,
                Star = u.Star,
                HpMax = u.InitHp,
                MpMax = u.InitMp,
                Attack = u.InitAttack,
                MagicAttack = u.InitMagicAttack,
                AttackInterval = u.InitAttackInterval,
                AttackSpeed = u.InitAttackSpeed,
                MoveSpeed = u.InitMoveSpeed <= 0f ? 1f : u.InitMoveSpeed,
                Defend = u.InitDef,
                MagicDefend = u.InitMagDef,
                PhysicsDmgPct = u.InitPhysicalDmgPct,
                PhysicsDefPct = u.InitPhysicalDefPct,
                MagicDmgPct = u.InitMagicDmgPct,
                MagicDefPct = u.InitMagicDefPct,
                AllDmgPct = u.InitAllDmgPct,
                AllDefPct = u.InitAllDefPct,
                CriticalPct = u.InitCritPct,
                CriticalBonus = u.InitCritBonus,
                CriticalPctDef = u.InitCritPctDef,
                Accurate = u.InitAccurate,
                Dodge = u.InitDodge,
                GetHealPct = u.InitGetHealPct,
                CauseHealPct = u.InitCauseHealPct,
                EffectAccuratePct = u.InitEffectAccuratePct,
                EffectDefPct = u.InitEffectDefPct,
                MpRecoverRate = u.InitMpRecoverRate
            };
        }

        private static int ParseInt(string text, int fallback)
        {
            return int.TryParse(text, out var value) ? value : fallback;
        }
    }
}
