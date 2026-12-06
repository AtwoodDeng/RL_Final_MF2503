using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FrameSyncBattle
{
    public class FsBuffSingleCasterInfo : FsLinkableInfo
    {

        public static string LightingBuffKey = "BUF_yellow_lighting";
        public static string BleedingBuffKey = "BUF_black_bleeding";
        public static string SpeedDownBuffKey = "BUF_cat_atk_spd";
        // 【木马】（绿恢复流派「恶意代码」Debuff）：系统参数 X=1009 按其层数取值
        public static string TrojanBuffKey = "BUF_CSL_Heal_MaliciousCode";

        // 【机甲化】（红暴击·钢铁之幸 Buff）：TRI 单位状态筛选器 7 用它判定「伤害来源是否持有」
        // （2026-11-04 新增；改名/改 Key 时同步 TriggerData.SourceHoldsMechaBuff 的说明与本常量）
        public static string CritMechaBuffKey = "BUF_CSL_Crit_Bless";

        // 【野性记忆】（红暴击·野性记忆 Buff）：TRI Buff 类特殊条件 20009 用它判定「本次施加的单个 Buff 是否是它」
        // （2026-11-04 新增；改名/改 Key 时同步 TriggerData.Buff_IsCritMark 的说明与本常量）
        public static string CritMarkBuffKey = "BUF_CSL_Crit_Claw_Phys";

        // 【蠕虫病毒】（8 系教皇副本的 DoT Debuff）：TRI Buff 类特殊条件 20010 用它判定
        // 「本次施加的是否为蠕虫病毒且目标已满层」；改名/改 Key 时同步 TriggerData.Buff_IsWormVirusAtMaxLayer。
        public static string WormVirusBuffKey = "BUF_worm_virus";

        // blue（黑客）的【缺陷】：断流 / 脆解 / 降噪 / 减防（含「缺陷植入+·加深」重定向后的强化版）。
        // Key 定义见 P10BattleBuff/Player.tsv，前六者共享 UniqueId = BUF_blue_defect（FlagTags=4 减益）。
        public static readonly string[] BlueDefectBuffKeys = new string[]
        {
            "BUF_blue_A",       // 断流：充能效率降低
            "BUF_blue_B",       // 脆解：受到伤害提高
            "BUF_blue_C",       // 降噪：造成伤害降低
            "BUF_blue_D",       // 减防：法术防御降低（每层 -10%，最多 5 层）
            "BUF_blue_A_pow",   // 断流·强化（由 SKI_blue_pasv_I_pow 的 [SBM] 修改类型 8 重定向）
            "BUF_blue_B_pow",   // 脆解·强化
            "BUF_blue_C_pow",   // 降噪·强化
            "BUF_blue_D_pow",   // 减防·强化（每层 -15%，最多 5 层）
        };

        /// <summary>
        /// 本次施加的 buffKey 是否为 blue（黑客）的【缺陷】之一（含强化版）。
        /// 供 TRI 特殊条件 20005（Buff_IsBlueDefect）判定；新增/重命名缺陷 buff 时须同步上表。
        /// </summary>
        public static bool IsBlueDefect( string buffKey )
        {
            if ( string.IsNullOrEmpty( buffKey ) )
                return false;

            for ( int i = 0; i < BlueDefectBuffKeys.Length; i++ )
            {
                if ( BlueDefectBuffKeys[i] == buffKey )
                    return true;
            }
            return false;
        }

        public static string[] ClickGambleBuffKeys = new string[]
{
            "BUF_ClickGamble_lv1",
            "BUF_ClickGamble_lv2",
            "BUF_ClickGamble_lv3",
            "BUF_ClickGamble_lv4",
            "BUF_ClickGamble_lv5",
            "BUF_ClickGamble_lv6",
        };

        public override LinkableInfoType GetInfoType()
        {
            return LinkableInfoType.BuffSingleCaster;
        }

        override public FsUnitLogic GetTarget()
        {
            return Target;
        }

        override public FsUnitLogic GetSource()
        {
            return Source;
        }

        public FsUnitLogic Source;
        public SkillBase SourceSkill;
        public FsUnitLogic Target;
        
        public FsBuffCaster BuffCaster;

        // Basic 
        public int Index ;
        public int CastPct;
        public int LayerIncrease;
        public int LastTime;
        public int TriggerCount;
        public int MaxLayerCount;

        public int ExtraEffectAccurate;
        public int ExtraEffectDefPct;
        public int ExtraCastPct;
        public int ExtraLayerIncrease;
        public int ExtraLastTime;
        public int ExtraTriggerCount;
        public int ExtraMaxLayerCount;
        public int ExtraLayerDecrease;
        public int ExtraTriggerInterval;
        public int ExtraValuePct;

        public bool CanCast = false;

        public string ExtraBuffKey = "";

        // ────── SBM 唯一性（unique）──────
        /// <summary>
        /// 本次单 Buff 已被哪些 SBM 修改源改过（`技能Key + 词条序号` 的稳定 hash）。
        /// SBM 只允许 unique 修改：同一个修改源对同一个单 Buff 实例最多生效一次；
        /// 重复命中说明存在「多单位持有同一张 SBM 卡」（= 全局/跨单位修改需求），引擎忽略本次并报错。
        /// 规则文档：DataTranslator《单个buff修改配置》「唯一性规则」。
        /// 注意：不参与 CopyFrom —— 拷贝是另一个实例，重新走一次修改是允许的。
        /// </summary>
        private List<int> m_AppliedSingleBuffModifiers = null;

        /// <summary>
        /// 登记一次 SBM 修改源的施放（唯一性判定）。
        /// 返回 false 表示该修改源已经修改过本次单 Buff，调用方应跳过本次修改。
        /// </summary>
        public bool TryRegistSingleBuffModifier( int modifierIdentity )
        {
            if ( m_AppliedSingleBuffModifiers == null )
                m_AppliedSingleBuffModifiers = new List<int>(2);

            if ( m_AppliedSingleBuffModifiers.Contains(modifierIdentity) )
                return false;

            m_AppliedSingleBuffModifiers.Add(modifierIdentity);
            return true;
        }

        // Final Result 
        public string FinalBuffKey{
            get {
                if ( string.IsNullOrEmpty(ExtraBuffKey) )
                {
                    return BuffCaster.buffKey ?? "";
                }
                return ExtraBuffKey;
            }
        }
        // public float FinalLastTime => BuffLastTime < 0 ? -1f : Mathf.Max(0.001f,(ExtraLastTime + BuffLastTime) * 0.01f);


        public bool GetIsGoodBuff( FsBattleLogic battle )
        {
            var buffData = battle.DataService.GetBuffData(FinalBuffKey);
            if ( buffData == null )
            {
                return false;
            }
            return buffData.HasFlagTag(BuffFlagTags.IsGood);
        }

        public bool GetIsBadBuff( FsBattleLogic battle )
        {
            var buffData = battle.DataService.GetBuffData(FinalBuffKey);
            if ( buffData == null )
            {
                return false;
            }
            return buffData.HasFlagTag(BuffFlagTags.IsBad);
        }

        /// <summary>
        /// 本次施放的单个 Buff 是否属于"重复施加"：其【独立组 UniqueId】在本次施加**前**
        /// 已存在于目标身上（首次施加 → false）。
        /// 口径：Buff 每次被添加时都会移除目标身上同独立组 Id 的 Buff，故按独立组判定
        /// 与既有覆盖/叠层语义一致，且可一次覆盖同类 Buff 的全部等级 Key。
        /// 判定时机：入口 35（BeforeSingleBuffAdd，成功判定后、新 Buff 入账前）；
        /// 入口 36 时新 Buff 已入账，会恒为 true。
        /// </summary>
        public bool IsReapplySameUniqueId( FsBattleLogic battle )
        {
            if ( battle == null || Target == null || Target.BuffHandler == null )
            {
                return false;
            }
            var buffKey = FinalBuffKey;
            if ( string.IsNullOrEmpty(buffKey) )
            {
                return false;
            }
            var buffData = battle.DataService.GetBuffData(buffKey);
            if ( buffData == null )
            {
                return false;
            }
            return Target.BuffHandler.HasBuffUniqueId(buffData.UniqueId);
        }
        public void Reset()
        {
            ResetLink();
            Source = null;
            Target = null;
            BuffCaster.Reset();
            CastPct = 0;
            Index = 0;
            LayerIncrease = 0;
            LastTime = 0;
            TriggerCount = 0;
            MaxLayerCount = 999;
            ExtraEffectAccurate = 0;
            ExtraEffectDefPct = 0;
            ExtraCastPct = 0;
            ExtraLayerIncrease = 0;
            ExtraLastTime = 0;
            ExtraTriggerCount = 0;
            ExtraMaxLayerCount = 0;
            ExtraLayerDecrease = 0;
            ExtraTriggerInterval = 0;
            ExtraValuePct = 0;
            ExtraBuffKey = "";
            CanCast = false;
            // 唯一性标记随实例回收清空（对象池复用，不清会跨施放串味）
            m_AppliedSingleBuffModifiers?.Clear();
        }

        public FsBuffSingleCasterInfo GetCopy()
        {
            FsBuffSingleCasterInfo info = Create();
            info.CopyFrom(this);

            return info;
        }

        public void CopyFrom(FsBuffSingleCasterInfo target)
        {
            this.Source = target.Source;
            this.ReportOwner = target.ReportOwner;
            this.Target = target.Target;
            this.BuffCaster = target.BuffCaster;
            this.Index = target.Index;
            this.CastPct = target.CastPct;
            this.LayerIncrease = target.LayerIncrease;
            this.LastTime = target.LastTime;
            this.TriggerCount = target.TriggerCount;
            this.MaxLayerCount = target.MaxLayerCount;
            this.ExtraEffectAccurate = target.ExtraEffectAccurate;
            this.ExtraEffectDefPct = target.ExtraEffectDefPct;
            this.ExtraCastPct = target.ExtraCastPct;
            this.ExtraLayerIncrease = target.ExtraLayerIncrease;
            this.ExtraLastTime = target.ExtraLastTime;
            this.ExtraTriggerCount = target.ExtraTriggerCount;
            this.ExtraMaxLayerCount = target.ExtraMaxLayerCount;
            this.ExtraLayerDecrease = target.ExtraLayerDecrease;
            this.ExtraTriggerInterval = target.ExtraTriggerInterval;
            this.ExtraValuePct = target.ExtraValuePct;
            this.ExtraBuffKey = target.ExtraBuffKey;
            this.CanCast = target.CanCast;
        }


        #region Pool
        
        private static readonly Pool<FsBuffSingleCasterInfo> Pool = new SimplePool<FsBuffSingleCasterInfo>(FactoryMethod, ResetMethod);
        private static void ResetMethod(FsBuffSingleCasterInfo obj)
        {
            obj.Reset();
        }
        private static FsBuffSingleCasterInfo FactoryMethod()
        {
            return new();
        }


        public static FsBuffSingleCasterInfo Create()
        {
            return Pool.Allocate();
        }

        public static void Remove(FsBuffSingleCasterInfo info)
        {
            Pool.Recycle(info);
        }
        private static readonly FsBuffSingleCasterInfo Default = new FsBuffSingleCasterInfo();

        #endregion
        
        public static FsBuffSingleCasterInfo Create ( FsBattleLogic battle, FsUnitLogic source, FsUnitLogic target, FsBuffCaster buffCaster , int index , FsLinkableInfo parentInfo = null, SkillBase sourceSkill = null )
        {
            var info = Create();
            info.Index = index;
            info.Source = source;
            info.SourceSkill = sourceSkill;
            info.Target = target;
            info.BuffCaster = buffCaster;
            info.CanCast = false;
            info.SetParentInfo(parentInfo);

            return info;

        }


        static public void SetupBuffCasterInfo( FsBattleLogic battle , FsBuffSingleCasterInfo buffInfo , FsBuffCaster buffCaster )
        {
            var buffData = battle.DataService.GetBuffData(buffCaster.buffKey);
            if ( buffData == null )
            {
                return;
            }
            buffInfo.BuffCaster = buffCaster;
            buffInfo.CastPct = buffData.CastPct;
            buffInfo.LayerIncrease = buffData.LayerIncrease;
            buffInfo.LastTime = buffData.LastTime;
            buffInfo.TriggerCount = buffData.TriggerMaxCount;
            buffInfo.MaxLayerCount = buffData.MaxLayerCount;
        }

    }

}
