using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Hotfix
{

    

    public enum FsUnitPropertyType
    {
        None = 0,
        HpMax = 1,
        MpMax,
        Attack,
        Defend,
        MagicAttack,
        MagicDefend,
        PhysicsDmgPct,
        PhysicsDefPct,
        MagicDmgPct,
        MagicDefPct,
        AllDmgPct,  
        AllDefPct,

        /**cm/s*/
        MoveSpeed,
        /**攻速加成 100%=1000*/
        AttackSpdPct,
        // 攻击间隔
        AttackInterval,
        // 攻击距离（暂时移除）
        AttackRange,
        /**暴击率 100%=1000*/
        CriticalPct,
        /**爆伤 100%=1000*/
        CriticalBonusPct,
        /**暴击抵抗 100%=1000*/
        CriticalPctDef,
        /**命中率 100%=1000*/
        AccuratePct,
        /**闪避率 100%=1000*/
        DodgePct,
        /**治疗加成 100%=1000*/
        CauseHealPct,
        /**受到治疗加成 100%=1000*/
        GetHealPct,
        // 效果命中 100%=1000
        EffectAccuratePct,
        // 效果抵抗 100%=1000
        EffectDefPct,
        // 充能效率
        MpRecoverRate,
        Level,

        Star,

        TeamLucky = 77,
        TeamExperience = 80,
        TeamLevel = 81,

        ExpGainPct = 82,     // 团队经验获取效率（千分制：200=+20%，加算）

        TeamRefreshCount = 83,     // 三选一刷新次数（全局池，Stat/升级链共享，逐次扣减）

        // ---- 幸运升级上限加成（2026-11-25 新增，TeamLuckyUp*；规划见 Docs/specs/2026-11-25_幸运升级团队属性_两项与两级_Plan.md）----
        // 84：幸运升级可作用的选项位数加成（LuckyUpgradeMaxOptionCount 的运行时加成）
        LuckyUpOptionCount = 84,
        // 85：幸运升级单选项位最大升等级数加成（LuckyUpgradeMaxLevel 的运行时加成）
        LuckyUpMaxLevel = 85,
    }

    public class DataCfgHeroProperty
    {
        public const int Atk=1; //物理攻击
        public const int Def=2;//物理防御
        public const int MoFaDef=3;//魔法防御
        public const int Hp=4;//生命
        public const int Produce=5;//生产
        public const int AtkSpeed=6;//攻击速度
        public const int AtkAddHurt=7;//物理增伤
        public const int AtkMinusHurt = 8;//物理减伤
        public const int MoFaAddHurt=9;//魔法增伤
        public const int MoFaMinusHurt = 10;//魔法减伤
        public const int AllAddHurt=11;//全系增伤
        public const int AllMinusHurt = 12;//全系减伤
        public const int Crit=13;//暴击
        public const int DefCrit = 14;//抗暴
        public const int CritHurt= 15;//暴击伤害
        public const int Hit=16;//命中
        public const int Dodge=17;//闪避
        public const int ASpeed=18;//攻速
        public const int Anger = 19;//怒气
        public const int MoFaAtk = 20;// 魔法攻击
        public const int AttackInterval = 21; // 攻击间隔
        public const int CauseHealPct = 22;//治疗加成
        public const int GetHealPct = 23;//收到治疗加成

        public const int EffectAccuratePct = 24;
        public const int EffectDefPct = 25;
        public const int Level = 26;//等级
        public const int MpRecoverRate = 27;
        public const int Star = 28;//星级
        public const int Strength = 29;//经营体力上限，不参与战斗属性

        /// <summary>
        /// 百分比类属性 id 集合。
        ///
        /// 这些属性在 Hero.xlsx 的 BaseProperty / ExtraProperty 里以「类型=1」配置，且值为 **小数比例**（0.05 = 5%、0.5 = 50%、1.0 = 100%）；
        /// 战斗端读取后统一 ×1000 转成千分制（见 P10Ext.ParsePlayerProperty 的 ToP1000Int 调用），
        /// UI 面板则 ×100 显示为百分数（见 HeroPropertyText.Format）。
        ///
        /// 注意：生产(5) 同样是「类型=1」，但表里写的是百分数（36 = 36%），由 DataCfgHeroProperty 之外的
        /// GetHeroProduceValue 专用分支处理，不放在这里，避免两套语义混用。
        /// </summary>
        private static readonly HashSet<long> _percentAttrs = new HashSet<long>
        {
            AtkAddHurt, AtkMinusHurt, MoFaAddHurt, MoFaMinusHurt, AllAddHurt, AllMinusHurt,
            Crit, DefCrit, CritHurt, Hit, Dodge, AtkSpeed,
            CauseHealPct, GetHealPct, EffectAccuratePct, EffectDefPct,
        };

        /// <summary>
        /// 是否为「表内存小数比例」的百分比类属性。
        /// 战斗端 → ×1000（千分制）；UI 面板 → ×100（百分数）。
        /// </summary>
        public static bool IsPercentProperty(long id)
        {
            return _percentAttrs.Contains(id);
        }

        /// <summary>暴伤面板显示基线（百分数单位）：150% = 战斗端 `Damage_BasicCriticalBonus` 的 1500 千分制。</summary>
        public const int CritHurtDisplayBaselinePct = 150;

        /// <summary>战斗常量表里暴伤基线的 Key（P10BattleSetting.xlsx）。</summary>
        private const string BasicCriticalBonusKey = "Damage_BasicCriticalBonus";

        /// <summary>
        /// **局外显示基线**（百分数单位），只影响面板显示，不影响传入战斗的数值。
        ///
        /// 规则（2026/9/11 决策）：
        ///  - 暴击伤害(15)：面板按「150% 基线 + 配置值」显示（配置 0.5 → 面板 200%）；
        ///    传入战斗的仍是**从 0 起算的配置值**（引擎自己会加 `FsBattleLogic.BasicCriticalBonus = 1500`）。
        ///  - 其余属性：基线为 0，面板与战斗都从 0 起算。
        /// </summary>
        public static float GetDisplayBaselinePercent(long id)
        {
            if (id != CritHurt) return 0f;

            var battleCfg = Cfg.Ins != null ? Cfg.Ins.Battle : null;
            var thousand = battleCfg != null
                ? battleCfg.GetBattleSettingInt(BasicCriticalBonusKey, CritHurtDisplayBaselinePct * 10)
                : CritHurtDisplayBaselinePct * 10;
            return thousand * 0.1f;   // 千分制 → 百分数
        }




        private Dictionary<long, DRHeroProperty> _datas = new Dictionary<long, DRHeroProperty>();
        //private List<int>_heroAttr=new List<int>(){ Atk, Def, MoFaDef, Hp, Produce };//角色的属性值
        // 英雄战力计算所使用的战斗属性。
        // 与 GetHeroAttrs() 分离，避免影响等级提升等 UI 的五维展示。
        private readonly List<long> _heroAttr = new List<long>()
        {
            Atk,
            MoFaAtk,
            Def,
            MoFaDef,
            Hp
        };
        private readonly List<long> _combatPowerAttrs = new List<long>()
        {
            Atk,
            MoFaAtk,
            Def,
            MoFaDef,
            Hp,

            AtkAddHurt,
            AtkMinusHurt,
            MoFaAddHurt,
            MoFaMinusHurt,
            AllAddHurt,
            AllMinusHurt,

            Crit,
            DefCrit,
            CritHurt,
            Hit,
            Dodge,

            CauseHealPct,
            GetHealPct,
            EffectAccuratePct,
            EffectDefPct
        };

        public List<long> GetCombatPowerAttrs()
        {
            return _combatPowerAttrs;
        }
        public void Init()
        {
            _datas.Clear();
            var dataTable = GameEntry.DataTable.GetDataTable<DRHeroProperty>();
            var rows= dataTable.GetAllDataRows();
            foreach (var row in rows)
            {
                _datas.Add(row.Id,row);
            }
        }
        public bool TryGet(long id, out DRHeroProperty data)
        {
            return _datas.TryGetValue(id, out data);
        }

        public DRHeroProperty Get(long id)
        {
            if (_datas.TryGetValue(id, out var data))
                return data;
            throw new Exception($"find not id:{id}");
        }
        public string GetName(long id)
        {
            var nameId = Get(id).Name;
            return DataUtility.GetCfg.LanguageData.GetStr((long)nameId);
        }

        /// <summary>
        /// 获取属性简写名称。
        /// HeroProperty.ShortName 配置 LanguageId；
        /// ShortName 未配置或本地化为空时，自动回退完整 Name。
        /// </summary>
        public string GetShortName(long id)
        {
            var data = Get(id);

            if (data.ShortName > 0)
            {
                string shortName = DataUtility.GetCfg.LanguageData.GetStr(data.ShortName);
                if (!string.IsNullOrEmpty(shortName))
                {
                    return shortName;
                }
            }

            return GetName(id);
        }

        public int GetDesc(long id)
        {
            return Get(id).Desc;
        }
        public string GetPic(long id)
        {
            return Get(id).Pic;
        }
        //战斗力系数
        public float GetFaightPoint(long id)
        {
            return Get(id).FightPoint;
        }
        //百分比战斗力
        public float GetPercFaightPoint(long id)
        {
            return Get(id).PercFightPoint;
        }
        public void GetAllFaightPoints(List<float> faightPoints)
        {
           for(int i=0;i<_datas.Count;i++)
               faightPoints.Add(GetFaightPoint(i));
        }
        
        public void GetAllPropertyId(List<long> propertyIdList)
        {
            propertyIdList.AddRange(_datas.Keys);
        }

        public List<long> GetHeroAttrs() => _heroAttr;
    }
}
