// ============================================================================
// Game.Hotfix 门面垫片（编译进 P10Battle.Core.dll —— 依赖 Core 类型）
// 对应方案文档 §3 #4（Cfg.Ins）与 #5（DataUtility）的独立包落点。
// 真实数据接入走 Core 已有的 IP10DataCfgProvide，不走本门面；
// 本门面只保证"调用存在、返回类型正确"，验证器可在构造后替换实例。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using FrameSyncBattle;

namespace Game.Hotfix
{
    // ------------------------------------------------- 全局配置门面（§3 #4）
    // Battle / HeroPropertyData 直接复用链接进来的真实 DataCfg* 类。
    public class Cfg
    {
        public static Cfg Ins { get; } = new Cfg();

        public DataCfgBattle Battle { get; } = new DataCfgBattle();
        public DataCfgHeroProperty HeroPropertyData { get; } = new DataCfgHeroProperty();
        public CfgHeroDataFacade HeroData { get; } = new CfgHeroDataFacade();
        public CfgEquipmentFacade Equipment { get; } = new CfgEquipmentFacade();
        public CfgConstantsFacade Constants { get; } = new CfgConstantsFacade();
        public DataCfgP10BattleSkillParameter P10BattleSkillParameterData { get; } = new DataCfgP10BattleSkillParameter();
    }

    public class CfgConstantsFacade
    {
        public string GetValue(string key)
        {
            foreach (var row in StandaloneDataTables.Get<DRConstants>())
            {
                if (string.Equals(row.KeyName, key, StringComparison.Ordinal))
                    return row.KeyValue;
            }
            return string.Empty;
        }
    }

    public class CfgHeroDataFacade
    {
        private DRHero[] _rows;
        private Dictionary<long, DRHero> _byId;

        public DRHero GetRow(int id)
        {
            var rows = StandaloneDataTables.Get<DRHero>();
            if (!ReferenceEquals(rows, _rows))
            {
                _rows = rows;
                _byId = new Dictionary<long, DRHero>(rows.Length);
                foreach (var row in rows)
                    _byId.Add(row.Id, row);
            }
            return _byId.TryGetValue(id, out var hero) ? hero : null;
        }

        public virtual int GetBaseStarLv(int id) => GetRow(id)?.BaseStar ?? 1;
        public virtual string GetThemeColorMain(int id) => string.Empty;
        public virtual string GetThemeColorSub(int id) => string.Empty;
        public virtual int GetBattleCareerId(int id) => GetRow(id)?.BattleCareerId ?? 0;
        public virtual int GetCamp(int id) => GetRow(id)?.Camp ?? 0;
        public virtual string GetHeroBattleFinalSkillSound(int id) => string.Empty;
    }

    /// <summary>
    /// 装备门面：BattleLab 下接真实数据表（DREquipment / DREquipmentSet / DREquipmentSetEffect），
    /// 与 Unity 侧 DataCfgEquipment 的 Get / GetActiveSetEffects 保持同一口径
    /// （同 EquipType 只计 1 件、SetID 为空不参与、未知装备Id 抛错、节点校验用真实 ValidateAll）。
    /// </summary>
    public class CfgEquipmentFacade
    {
        private static DREquipment[] s_equipmentRows;
        private static Dictionary<long, DREquipment> s_equipmentById;
        private static EquipmentSetEffectDefinition[] s_setEffects;

        public virtual DREquipment Get(long id)
        {
            EnsureEquipmentIndex();
            return s_equipmentById != null && s_equipmentById.TryGetValue(id, out var row) ? row : null;
        }

        public virtual EquipmentSetEffectDefinition[] GetActiveSetEffects(IEnumerable<int> equipmentIds, int heroId = 0)
        {
            if (equipmentIds == null) return Array.Empty<EquipmentSetEffectDefinition>();

            EnsureEquipmentIndex();
            if (s_equipmentById == null || s_equipmentById.Count == 0)
                return Array.Empty<EquipmentSetEffectDefinition>();

            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            var slots = new HashSet<int>();
            foreach (var id in equipmentIds)
            {
                if (id <= 0) continue;
                if (!s_equipmentById.TryGetValue(id, out var equipment))
                    throw new Exception($"[EQSET][ERROR] Table=Equipment Id={id} HeroID={heroId} Field=Id Missing");
                if (!slots.Add(equipment.EquipType))
                {
                    Console.WriteLine($"[EQSET][SKIP] HeroID={heroId} EquipmentID={id} Reason=DuplicateEquipType EquipType={equipment.EquipType}");
                    continue;
                }
                if (string.IsNullOrEmpty(equipment.SetID)) continue;
                counts.TryGetValue(equipment.SetID, out var count);
                counts[equipment.SetID] = count + 1;
            }

            var setEffects = EnsureSetEffects();
            var active = new List<EquipmentSetEffectDefinition>();
            foreach (var node in setEffects)
            {
                if (counts.TryGetValue(node.SetID, out var count) && count >= node.PieceCount)
                    active.Add(node);
            }

            foreach (var pair in counts)
            {
                var twoPiece = 0;
                var fourPiece = 0;
                foreach (var node in active)
                {
                    if (!string.Equals(node.SetID, pair.Key, StringComparison.Ordinal)) continue;
                    if (node.PieceCount == 2) twoPiece++;
                    else if (node.PieceCount == 4) fourPiece++;
                }
                Console.WriteLine($"[EQSET][ACTIVATE] HeroID={heroId} SetID={pair.Key} SetName={GetSetName(pair.Key)} EquipCount={pair.Value} TwoPieceNodeCount={twoPiece} FourPieceNodeCount={fourPiece}");
            }

            return active.ToArray();
        }

        /// <summary>装备表按行数组引用缓存（表重载后自动重建）。</summary>
        private static void EnsureEquipmentIndex()
        {
            var rows = StandaloneDataTables.Get<DREquipment>();
            if (ReferenceEquals(rows, s_equipmentRows)) return;

            s_equipmentRows = rows;
            s_equipmentById = new Dictionary<long, DREquipment>(rows.Length);
            foreach (var row in rows) s_equipmentById[row.Id] = row;
            s_setEffects = null;
        }

        private static EquipmentSetEffectDefinition[] EnsureSetEffects()
        {
            if (s_setEffects != null) return s_setEffects;

            var setIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in StandaloneDataTables.Get<DREquipmentSet>())
                if (!string.IsNullOrEmpty(row.SetID)) setIds.Add(row.SetID);

            s_setEffects = EquipmentSetEffectDefinition.ValidateAll(
                StandaloneDataTables.Get<DREquipmentSetEffect>(), setIds);
            Console.WriteLine($"[EQSET][LOAD] Table=EquipmentSetEffect Rows={s_setEffects.Length} ValidNodes={s_setEffects.Length} Errors=0");
            return s_setEffects;
        }

        private static string GetSetName(string setId)
        {
            foreach (var row in StandaloneDataTables.Get<DREquipmentSet>())
                if (string.Equals(row.SetID, setId, StringComparison.Ordinal)) return row.Name;
            return string.Empty;
        }
    }

    // ------------------------------------------------- 数据访问门面（§3 #5）
    public static class DataUtility
    {
        public static DataCfgFacade GetCfg { get; } = new DataCfgFacade();
        public static DataInfoFacade GetInfo { get; } = new DataInfoFacade();
    }

    public class DataCfgFacade
    {
        public LanguageFacade LanguageData { get; } = new LanguageFacade();
        public ItemsFacade ItemsData { get; } = new ItemsFacade();
        public HeroStarSkillFacade HeroStarSkillData { get; } = new HeroStarSkillFacade();
        public CfgHeroDataFacade HeroData { get; } = new CfgHeroDataFacade();
        public DataCfgHeroProperty HeroPropertyData { get; } = new DataCfgHeroProperty();
        // InitCfg 初始化的是 Cfg.Ins；必须共享实例，否则此入口永远查不到技能类型/GroupKey。
        public DataCfgP10BattleSkillParameter P10BattleSkillParameterData => Cfg.Ins.P10BattleSkillParameterData;
        public DataCfgP10BattleBuff P10BattleBuffData { get; } = new DataCfgP10BattleBuff();
    }

    public class LanguageFacade
    {
        public virtual string GetStr(long id) => string.Empty;
        public virtual bool TryGetStr(long id, out string value)
        {
            value = string.Empty;
            return false;
        }
    }

    public class ItemsFacade
    {
        public virtual string GetName(int id) => string.Empty;
        public virtual string GetImgName(int id) => string.Empty;
        public virtual string GetHiddenImg(int itemId) => string.Empty;
    }

    public class HeroStarSkillFacade
    {
        public virtual List<HeroStarSkillView> GetSkillView(int heroId, int starLv)
        {
            // 对齐 Unity DataCfgHeroStarSkill：同英雄同星级取第一行；当前行优先，
            // 空槽只向更高星级查找，且标记为尚未解锁。不能返回空桩，否则所有基础解锁卡都会被剔除。
            var rows = StandaloneDataTables.Get<DRHeroStarSkill>()
                .Where(row => row.HeroID == heroId)
                .GroupBy(row => row.StarLv).Select(group => group.First())
                .OrderBy(row => row.StarLv).ToList();
            var current = rows.FirstOrDefault(row => row.StarLv == starLv);
            var result = new List<HeroStarSkillView>();
            for (int slot = 0; slot < 10; slot++)
            {
                string key = current?.GetSkillAt(slot);
                bool unlocked = !string.IsNullOrEmpty(key);
                var source = current;
                if (!unlocked)
                {
                    source = rows.FirstOrDefault(row => row.StarLv > starLv
                        && !string.IsNullOrEmpty(row.GetSkillAt(slot)));
                    key = source?.GetSkillAt(slot);
                }
                if (string.IsNullOrEmpty(key)) continue;
                result.Add(new HeroStarSkillView
                {
                    Index = slot + 1, SkillKey = key, IsUnlocked = unlocked,
                    UnlockStarLv = source.StarLv
                });
            }
            return result;
        }
    }

    public class DataInfoFacade
    {
        public EquipInfoFacade Equip { get; } = new EquipInfoFacade();
        public HeroInfoFacade Hero { get; } = new HeroInfoFacade();
    }

    public class EquipInfoFacade
    {
        public virtual EquipmentInfo GetEquipmentInfo(long entityId) => null;
    }

    public class HeroInfoFacade
    {
        public virtual bool IsPhysicalAttackHero(HeroInfo hero) => true;

        /// <summary>
        /// 装备注入重载（对齐 Unity 侧 HeroInfos.IsPhysicalAttackHero 的 equipmentOverride 参数）：
        /// 用 HarnessHeroAttr（Uinfo.Ins.Hero）算物攻/法攻后比较，决定自适应套装效果走物理还是法术。
        /// </summary>
        public virtual bool IsPhysicalAttackHero(HeroInfo hero, bool includeResearch, IReadOnlyList<EquipmentInfo> equipmentOverride)
        {
            var physical = Uinfo.Ins.Hero.CalculateTotalAttr(hero, DataCfgHeroProperty.Atk, includeResearch, false, equipmentOverride);
            var magic = Uinfo.Ins.Hero.CalculateTotalAttr(hero, DataCfgHeroProperty.MoFaAtk, includeResearch, false, equipmentOverride);
            return physical >= magic;
        }

        /// <summary>
        /// 科研快照重载（对齐 Unity 侧 <c>IsPhysicalAttackHero(..., researchOverride)</c>）：
        /// BattleLab 无科研，等价于 3 参重载。
        /// </summary>
        public virtual bool IsPhysicalAttackHero(HeroInfo hero, bool includeResearch,
            IReadOnlyList<EquipmentInfo> equipmentOverride, ResearchGrowthSnapshot researchOverride)
            => IsPhysicalAttackHero(hero, includeResearch, equipmentOverride);
    }
}

namespace Game.Hotfix
{
    // ------------------------------------------------- 字符串参数解析扩展（对齐 UnityExtension.cs:204）
    // 真实实现按分隔符切分 "id,count" 串；headless 探针返回空列表，
    // 正式独立包应链接真实实现或把该方法下沉到纯函数库。
    public static class ParamsStringExtensions
    {
        public static System.Collections.Generic.List<Params> GetParamsList(this string str)
        {
            // 与 Assets/Scripts/Utility/UnityExtension.cs 的真实实现一致：
            // "1104001#4|1104002#5" 按 '|' 分条、每条按 '#' 分 Param1/Param2。
            // 旧 shim 按 '|' ';' '#' 全拆再按 ',' 拆，会把 LevelMonster.Monster 解析成 0 条
            // → 关卡怪物组永远为空，stage 模式实际不会出怪（战斗被"空波"直接判胜）。
            var list = new System.Collections.Generic.List<Params>();
            if (string.IsNullOrEmpty(str)) return list;
            if (int.TryParse(str, out var whole) && whole == 0) return list;

            foreach (var seg in str.Split('|'))
            {
                if (string.IsNullOrEmpty(seg)) continue;
                var parts = seg.Split('#');
                if (parts.Length < 2) continue;
                if (!int.TryParse(parts[0], out int p1)) continue;
                if (!int.TryParse(parts[1], out int p2)) continue;
                list.Add(new Params { Param1 = p1, Param2 = p2 });
            }
            return list;
        }
    }
}

namespace FrameSyncBattle
{
    /// <summary>审计变体专用：模拟 Unity 层 P10TestBattleUtils.CreateDataTable&lt;T&gt;()（读取 Harness 已注册的表）。</summary>
    public static class P10TestBattleUtils
    {
        public static Game.Hotfix.DataTableStub<T> CreateDataTable<T>() where T : UnityGameFramework.Runtime.DataRowBase
        {
            return new Game.Hotfix.DataTableStub<T>(Game.Hotfix.StandaloneDataTables.Get<T>());
        }
    }
}
