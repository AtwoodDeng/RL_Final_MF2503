// ============================================================================
// Game.Hotfix 纯数据类型垫片（编译进 P10Framework.dll，无 Core 依赖）
// 签名与真实实现逐一对齐；运行期语义为"空/默认值"。
// ============================================================================

using System;
using System.Collections.Generic;

namespace Game.Hotfix
{
    // ------------------------------------------------- 参数类（源自 UnityExtension.cs，纯数据）
    public class Params
    {
        public int Param1 { get; set; }
        public int Param2 { get; set; }
    }
    public class Params3
    {
        public float Param1 { get; set; }
        public float Param2 { get; set; }
        public float Param3 { get; set; }
    }
    public class Params<T>
    {
        public T Param1 { get; set; }
        public T Param2 { get; set; }
        public T Param3 { get; set; }
        public T Param4 { get; set; }
        public T Param5 { get; set; }
    }

    // ------------------------------------------------- 实例化接口（源自 SceneUI/Guider.cs）
    public interface IParamInitByStringReflect { }
    public interface IParamInitByString
    {
        void ParamInitByString(string param);
    }

    // ------------------------------------------------- 英雄/物品/装备信息（Core 只用以下成员）
    public class HeroInfo
    {
        public int HeroId;
        public int Lv;
        public int StarLv;
        public List<long> EquipEntityId = new List<long>();
    }

    public class ItemInfo
    {
        public int ItemId;
        public int Count;
    }

    public class EquipmentInfo
    {
        // 对应 Unity protobuf 的装备实例 Id；BattleLab 按装备配置Id 配装时用负数占位，不参与属性计算
        public int EquipEntityId;
        public int EquipmentId;
        public int Lv;
    }

    // 星升技能视图（对齐 DataCfgHeroStarSkill.HeroStarSkillView 的使用面）
    public class HeroStarSkillView
    {
        public int Index;
        public int UnlockStarLv;
        public bool IsUnlocked;
        public string SkillKey;
        public int SkillId;
    }

    // ------------------------------------------------- 掉落结算存证（对齐 PBEconomy.RewardEvidence 使用面）
    public class RewardEvidence
    {
        public int MapLevelId;
        public int EventId;
        public int Kind;
        public int Rounds;
        public int CriticalRounds;
        public RewardEvidence Clone() => (RewardEvidence)MemberwiseClone();
    }

    // ------------------------------------------------- 科研加成（真实实现依赖 Uinfo，headless 下返回空）
    public static class HeroResearchEffects
    {
        public static float AttributeRate(HeroInfo hero, int attr) => 0f;
        public static float EquipmentRate(HeroInfo hero, int equipmentType, bool enhance) => 0f;
        public static int[] CaptureEvents(HeroInfo hero) => new int[13];
    }

    // ------------------------------------------------- 防守方成长快照（对齐 Unity protobuf / Info 类型）
    // 竞技场/雷达掠夺的防守阵容成长（装备+科研）由服务端下发；BattleLab headless 不做服务端成长，
    // 这里只提供 Core 编译所需的类型与空集合/空快照。真正的科研计算在 Unity 的 HeroInfos 里，
    // 独立包只把快照原样透传（HarnessHeroAttr 忽略 researchOverride）。
    /// <summary>科研节点视图（Unity protobuf ResearchNodeView 的垫片）。</summary>
    public sealed class ResearchNodeView
    {
        public int Id;
        public int Level;
        public int MaxLevel;
        public int EffectType;
        public int ScopeType;
        public string ScopeParam = string.Empty;
        public string PropertyIds = string.Empty;
        public List<int> EffectValues = new List<int>();

        public ResearchNodeView Clone()
        {
            var clone = (ResearchNodeView)MemberwiseClone();
            clone.EffectValues = new List<int>(EffectValues ?? new List<int>());
            return clone;
        }
    }

    /// <summary>防守方成长（Unity protobuf DefenseHeroGrowth 的垫片；headless 下为空集合）。</summary>
    public sealed class DefenseHeroGrowth
    {
        public List<EquipmentInfo> Equipment { get; } = new List<EquipmentInfo>();
        public List<ResearchNodeView> Research { get; } = new List<ResearchNodeView>();
    }

    /// <summary>
    /// 科研成长快照（Unity Info/ResearchGrowthSnapshot 的垫片，headless 恒为空）。
    /// 只实现 Core 使用面：<c>Empty</c> / <c>FromDefense</c> / <c>CaptureEffects</c>。
    /// </summary>
    public sealed class ResearchGrowthSnapshot
    {
        public static readonly ResearchGrowthSnapshot Empty = new ResearchGrowthSnapshot();
        public int Owner { get; }
        public long Revision { get; }
        public string Version { get; } = string.Empty;

        private ResearchGrowthSnapshot() { }

        public static ResearchGrowthSnapshot FromDefense(DefenseHeroGrowth source) => Empty;

        public int[] CaptureEffects(int career) => new int[13];
    }

    // ------------------------------------------------- 贴图工具（headless 下无图集，返回 null）
    public static class SpriteUtility
    {
        public static UnityEngine.Sprite GetSprite(string name) => null;
    }

    // ------------------------------------------------- 数据表分隔符（对齐 DataTableExtension.cs:18-19）
    // 真实文件的 LoadDataTable/Parse* 重载依赖 DataTableComponent，独立包不链接；
    // DR*.cs 的二进制/文本解析只用到这两个分隔符常量。
    public static class DataTableExtension
    {
        internal static readonly char[] DataSplitSeparators = new char[] { '\t' };
        internal static readonly char[] DataTrimSeparators = new char[] { '\"' };
    }

    // ------------------------------------------------- 竞技场/雷达敌方英雄视图
    // 真实类型是 protobuf 生成代码（PBArena.cs/PBRadar.cs），独立包不链接 proto 运行库；
    // 这里对齐 Core 实际读取的字段面（SlotId/BaseHeroId/Level/StarLevel）。
    public class ArenaHeroView
    {
        public int BaseHeroId { get; set; }
        public int Level { get; set; }
        public int StarLevel { get; set; }
        public int SlotId { get; set; }
        // 对齐 Unity protobuf：防守方成长快照（装备实例 + 科研）；未下发时为 null（回落 Hero 表）。
        public DefenseHeroGrowth Growth { get; set; }
    }

    public class RadarHeroView
    {
        public int BaseHeroId { get; set; }
        public int Level { get; set; }
        public int StarLevel { get; set; }
        public int SlotId { get; set; }
        // 对齐 Unity protobuf：防守方成长快照（装备实例 + 科研）；未下发时为 null（回落 Hero 表）。
        public DefenseHeroGrowth Growth { get; set; }
    }

    // ------------------------------------------------- 玩家信息门面（真实实现依赖服务器数据，headless 返回空）
    public static class Uinfo
    {
        public static UinfoFacade Ins { get; set; } = new UinfoFacade();
    }

    public class UinfoFacade
    {
        public UinfoHeroFacade Hero { get; set; } = new UinfoHeroFacade();
        public UinfoDropFacade Drop { get; } = new UinfoDropFacade();
    }

    public class UinfoHeroFacade
    {
        public virtual float CalculateTotalAttr(HeroInfo hero, int attr) => 0f;
        // Explicit monster/hero formula switch; HarnessHeroAttr overrides this entry point.
        public virtual float CalculateTotalAttr(HeroInfo hero, int attr, bool useHeroGrowthFormula)
            => CalculateTotalAttr(hero, attr);
        public virtual float CalculateTotalAttr(HeroInfo hero, int attr, bool withEquipment, bool auditEquipment) => 0f;

        /// <summary>
        /// 装备注入重载（对齐 Unity 侧 HeroInfos.CalculateTotalAttr 的 equipmentOverride 参数）：
        /// equipmentOverride != null 时忽略 hero.EquipEntityId、直接按传入实例算装备加成。
        /// BattleLab 的 HarnessHeroAttr 覆写此方法接入真实装备属性。
        /// </summary>
        public virtual float CalculateTotalAttr(HeroInfo hero, int attr, bool withEquipment, bool auditEquipment,
            IReadOnlyList<EquipmentInfo> equipmentOverride)
            => CalculateTotalAttr(hero, attr, withEquipment, auditEquipment);

        /// <summary>
        /// 科研快照重载（对齐 Unity 侧 <c>CalculateTotalAttr(..., researchOverride)</c>）：
        /// BattleLab 无科研，等价于 5 参重载。
        /// </summary>
        public virtual float CalculateTotalAttr(HeroInfo hero, int attr, bool withEquipment, bool auditEquipment,
            IReadOnlyList<EquipmentInfo> equipmentOverride, ResearchGrowthSnapshot researchOverride)
            => CalculateTotalAttr(hero, attr, withEquipment, auditEquipment, equipmentOverride);
    }

    public class UinfoDropFacade
    {
        public virtual List<DropResultItem> GetDropResult(int dropId, int poolId, int segmentSeed)
            => new List<DropResultItem>();
    }

    public class DropResultItem
    {
        public int Id { get; set; }
        public int Count { get; set; }
    }

    // ------------------------------------------------- 自动战斗计数（真实类含完整自动决策逻辑，独立包只暴露计数）
    public static class BattleAutoPlay
    {
        public static int AutoActionCount { get; set; }
    }

    // ------------------------------------------------- GameEntry 数据表入口（§3 #4 的框架侧落点）
    // 对齐真实 GameEntry.DataTable.GetDataTable<T>() 的调用形态。
    // headless 默认返回空表；验证器装载 .bytes 后可替换实现。
    public static class GameEntry
    {
        public static DataTableStub DataTable { get; set; } = new DataTableStub();
        public static EventStub Event { get; set; } = new EventStub();
        public static FsmStub Fsm { get; set; } = new FsmStub();
        public static SoundStub Sound { get; set; } = new SoundStub();
    }

    // 事件总线空实现（§3 #3 的独立包落点；headless 下事件无人订阅）
    public class EventStub
    {
        public virtual void Fire(object sender, GameFramework.Event.GameEventArgs e) { }
        public virtual void Fire(int eventId, GameFramework.Event.GameEventArgs e) { }
        public virtual void Subscribe(int id, System.EventHandler<GameFramework.Event.GameEventArgs> handler) { }
        public virtual void Unsubscribe(int id, System.EventHandler<GameFramework.Event.GameEventArgs> handler) { }
    }

    // FSM 入口：直接包装链接进来的真实 FsmManager（纯逻辑，无 Unity 依赖）
    public class FsmStub
    {
        private readonly GameFramework.Fsm.FsmManager _manager = new GameFramework.Fsm.FsmManager();

        public virtual GameFramework.Fsm.IFsm<T> CreateFsm<T>(string name, T owner, params GameFramework.Fsm.FsmState<T>[] states) where T : class
            => _manager.CreateFsm(name, owner, states);
        public virtual GameFramework.Fsm.IFsm<T> CreateFsm<T>(string name, T owner, System.Collections.Generic.List<GameFramework.Fsm.FsmState<T>> states) where T : class
            => _manager.CreateFsm(name, owner, states);
        public virtual bool DestroyFsm<T>(GameFramework.Fsm.IFsm<T> fsm) where T : class
            => _manager.DestroyFsm(fsm);
    }

    // 声音入口空实现（headless 无声道）
    public class SoundStub
    {
        public virtual void PlayUISound(string soundId) { }
        public virtual void PlayUISound(int soundId) { }
    }

    /// <summary>独立包数据表注册表：Harness 把 *.bytes 解析后的行注册进来，供 GameEntry.DataTable 桩读取。</summary>
    public static class StandaloneDataTables
    {
        private static readonly System.Collections.Generic.Dictionary<System.Type, System.Array> s_Tables =
            new System.Collections.Generic.Dictionary<System.Type, System.Array>();

        public static void Register(System.Type rowType, System.Array rows) { s_Tables[rowType] = rows; }

        public static T[] Get<T>() where T : UnityGameFramework.Runtime.DataRowBase
        {
            return s_Tables.TryGetValue(typeof(T), out var rows) ? (T[])rows : System.Array.Empty<T>();
        }

        public static void Clear() { s_Tables.Clear(); }
    }

    public class DataTableStub
    {
        public virtual DataTableStub<T> GetDataTable<T>() where T : UnityGameFramework.Runtime.DataRowBase
            => new DataTableStub<T>(StandaloneDataTables.Get<T>());
    }

    public class DataTableStub<T> where T : UnityGameFramework.Runtime.DataRowBase
    {
        private readonly T[] m_Rows;

        public DataTableStub(T[] rows = null) { m_Rows = rows ?? System.Array.Empty<T>(); }

        public virtual T[] GetAllDataRows() { return m_Rows; }

        public virtual T GetDataRow(long id)
        {
            foreach (var row in m_Rows)
                if (row.Id == id) return row;
            return null;
        }

        public virtual T GetDataRow(int id) { return GetDataRow((long)id); }
        public virtual bool HasDataRow(long id) { return GetDataRow(id) != null; }
        public virtual int Count { get { return m_Rows.Length; } }
    }
}
