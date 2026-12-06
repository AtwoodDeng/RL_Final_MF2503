using Game.Hotfix;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// 战斗全局动态参数服务。
    ///
    /// 定位：统一承载「一场战斗生命周期内会变化的全局参数」，与单位自身属性（<see cref="FsUnitLogic.Property"/>）区分开。
    /// 由 <see cref="FsBattleLogic.GlobalDynamicService"/> 持有，生命周期跟随 FsBattleLogic。
    ///
    /// 当前包含的参数段：
    /// - Lucky   ：团队幸运值，影响三选一/挖矿等概率（源 TeamLucky=77）
    /// - LuckyUp ：幸运升级上限加成——可作用选项数(84) / 单位最大升等级(85)，2026-11-25 新增
    /// - Exp     ：团队经验 / 等级 / 经验获取效率（源 TeamExperience=80 / TeamLevel=81 / ExpGainPct=82）
    /// - Refresh ：三选一刷新次数池（源 TeamRefreshCount=83；Stat/升级链共享，逐次扣减）
    /// - Armor   ：护甲衰减系数 / 最大护甲阈值（战斗全局，暂不开放技能动态修改）
    ///
    /// 新增参数时按段追加：静态默认值放 P10BattleSetting，运行期值放本类，
    /// 并在 <see cref="InitFromSetting"/> 中从 BattleSetting 播种。
    ///
    /// 【本类由 FsLuckyAndExpService 合并而来】
    /// 原 FsLuckyAndExpService 的对外方法签名完全保留，调用方仅需把属性名
    /// LuckyAndExpService 换成 GlobalDynamicService。
    /// </summary>
    public class FsBattleGlobalDynamicService
    {
        public FsBattleGlobalDynamicService(FsBattleLogic battle)
        {
            this.RefBattle = battle;
        }

        public FsBattleLogic RefBattle { get; private set; }

        //////////////////////////////////////////////////////////////////////////
        ////// Lucky /////////////////////////////////////////////////////////////
        //////////////////////////////////////////////////////////////////////////

        private int Lucky;

        public int GetLucky()
        {
            return Lucky;
        }

        public void AddLucky( int lucky )
        {

            Lucky += lucky;
            var evt = GameEvent.Create<GE_BattlePhase_GainLucky>(RefBattle.GetCurrentCmd());
            evt.LuckyAdd = lucky;
            evt.Lucky = Lucky;
            evt.RaiseToBattle(RefBattle);
            evt.Recycle();
        }

        //////////////////////////////////////////////////////////////////////////
        ////// Lucky Upgrade（幸运升级上限加成，2026-11-25 新增）///////////////
        //////////////////////////////////////////////////////////////////////////

        /// <summary>
        /// 「幸运升级可作用的选项位数」运行时加成（源 PMO id 84，LuckyUpOptionCount）。
        /// 消费点：P10Ext.GetUpgradeOption —— maxOptionCount = LuckyUpgradeMaxOptionCount + 本值（夹取）。
        /// 静态基值在 P10BattleSetting.LuckyUpgradeMaxOptionCount（默认 1）。
        /// </summary>
        private int LuckyUpOptionCountBonus;

        /// <summary>
        /// 「幸运升级单选项位最大升等级数」运行时加成（源 PMO id 85，LuckyUpMaxLevel）。
        /// 消费点：P10Ext.GetUpgradeOption —— maxLevel = LuckyUpgradeMaxLevel + 本值（夹取）。
        /// 静态基值在 P10BattleSetting.LuckyUpgradeMaxLevel（默认 1）。
        /// </summary>
        private int LuckyUpMaxLevelBonus;

        public int GetLuckyUpOptionCount()
        {
            return LuckyUpOptionCountBonus;
        }

        public int GetLuckyUpMaxLevel()
        {
            return LuckyUpMaxLevelBonus;
        }

        /// <summary>
        /// 增加幸运升选项数加成（负值允许：用于技能移除回退；结果夹 ≥0，对齐 AddRefreshCount）。
        /// 不发 GE 事件：84/85 没有 HUD 常驻显示需求（82 破解效率需要，已单独发事件）。
        /// </summary>
        public void AddLuckyUpOptionCount(int count)
        {
            LuckyUpOptionCountBonus += count;
            if (LuckyUpOptionCountBonus < 0) LuckyUpOptionCountBonus = 0;
        }

        /// <summary>
        /// 增加幸运升等级上限加成（负值允许：用于技能移除回退；结果夹 ≥0，对齐 AddRefreshCount）。
        /// 不发 GE 事件：84/85 没有 HUD 常驻显示需求（82 破解效率需要，已单独发事件）。
        /// </summary>
        public void AddLuckyUpMaxLevel(int count)
        {
            LuckyUpMaxLevelBonus += count;
            if (LuckyUpMaxLevelBonus < 0) LuckyUpMaxLevelBonus = 0;
        }

        //////////////////////////////////////////////////////////////////////////
        ////// Exp ///////////////////////////////////////////////////////////////
        //////////////////////////////////////////////////////////////////////////

        private int Exp;

        private int Level;

        private int ExpGainPct;   // 经验获取效率（千分制：200=+20%，加算）

        public void AddLevel( int level )
        {
            Level += level;

            var evt = GameEvent.Create<GE_BattlePhase_GainLevel>(RefBattle.GetCurrentCmd());
            evt.LevelAdd = level;
            evt.Level = Level;
            evt.RaiseToBattle(RefBattle);
            evt.Recycle();
        }

        public int GetExp()
        {
            return Exp;
        }

        public int GetLevel()
        {
            return Level;
        }

        public int GetExpGainPct()
        {
            return ExpGainPct;
        }

        public void AddExpGainPct(int pct)
        {
            ExpGainPct += pct;

            // 破解效率会常驻显示在战斗 HUD（经验条旁）以及等级信息面板里，必须实时通知表现层。
            var evt = GameEvent.Create<GE_BattlePhase_ExpGainPctChanged>(RefBattle.GetCurrentCmd());
            evt.Change = pct;
            evt.ExpGainPct = ExpGainPct;
            evt.RaiseToBattle(RefBattle);
            evt.Recycle();
        }

        public int GainExp( int exp , bool checkLevelUp = true )
        {
            // 所有经验来源统一按「经验获取效率」放大（千分制，纯函数保留小数精度四舍五入）
            int effectiveExp = P10Ext.ComputeExpGain(exp, ExpGainPct);
            Exp += effectiveExp;
            int levelUpExp = (int)GetExpByLevel(Level );

            int levelUpCount = 0;
            // 重复检查（checkLevelUp=false 时只入账不升级：数据采集/团队经验固定值等非战斗经验来源不触发升级）
            if (checkLevelUp)
            {
                // levelUpExp<=0 的兜底：经验表超出配置范围（如 Level > Value30 且没有 ValueExtra）时
                // GetExpByWaveIndex 会返回 0，此时 `Exp >= 0` 恒真会**死循环卡死战斗**，因此显式拦截。
                while (levelUpExp > 0 && Exp >= levelUpExp)
                {
                    Exp -= levelUpExp;
                    AddLevel(1);
                    levelUpCount++;
                    levelUpExp = (int)GetExpByLevel(Level );
                }

                if (levelUpExp <= 0)
                {
                    UnityEngine.Debug.LogWarning($"[FsBattleGlobalDynamicService] 下一级经验阈值=0（Level={Level} 超出 P10BattleExp[{RefBattle.P10DataService.GetBattleSetting().BaseExp}] 的配置范围）→ 停止升级检查，避免死循环。请补 ValueExtra");
                }

                // 未升级时把"差多少"打出来：战后升级链的第一道门禁就是这里返回 0，
                // 上层 AfterFightService 会因此不插 ExpUpgrade 波、升级 UI 不会弹。
                if (levelUpCount == 0)
                {
                }
            }

            var evt = GameEvent.Create<GE_BattlePhase_GainExp>(RefBattle.GetCurrentCmd());
            evt.ExpAdd = effectiveExp;
            evt.Exp = Exp;
            evt.AddLevel = levelUpCount;
            evt.Level = Level;
            evt.ExpToNextLevel = (int)GetExpByLevel(Level );
            evt.LevelDuration = RefBattle.P10DataService.GetBattleSetting().ExpLevelUpAnimationDuration;
            
            evt.RaiseToBattle(RefBattle);
            evt.Recycle();

            return levelUpCount;
        }

        public float GetExpByLevel( int level )
        {
            var battleSettings = RefBattle.P10DataService.GetBattleSetting();
            int expDataId = battleSettings.BaseExp;

            var expData = RefBattle.DataService.GetBattleExpData(expDataId);
            if (expData != null)
            {
                return expData.GetExpByWaveIndex(level);
            }

            return 3000f;
        }

        //////////////////////////////////////////////////////////////////////////
        ////// Refresh（三选一刷新次数池）///////////////////////////////////////
        //////////////////////////////////////////////////////////////////////////

        /// <summary>
        /// 剩余刷新次数（全局共享池：Stat 事件链 + Exp 升级链所有三选一共用）。
        /// 初始值由 P10BattleSetting.InitialRefreshCount 播种，刷新次数卡（PMO id 83）可加。
        /// </summary>
        private int RefreshCount;

        /// <summary>
        /// 本场累计已消耗的刷新次数（只增不减）。
        /// 用途：刷新重随种子偏移（refreshUsed × RefreshRandSeedOffset）——
        /// 回放模式下由同一 BlockReturn 序列（666 + 最终选择）重演得出，保证实时/回放种子一致。
        /// </summary>
        private int TotalRefreshConsumed;

        public int GetRefreshCount()
        {
            return RefreshCount;
        }

        public int GetTotalRefreshConsumed()
        {
            return TotalRefreshConsumed;
        }

        /// <summary>
        /// 增加刷新次数（刷新次数卡 PMO id 83 入账；负值允许，用于临时扣减类卡，但扣不到负）。
        /// </summary>
        public void AddRefreshCount(int count)
        {
            RefreshCount += count;
            if (RefreshCount < 0) RefreshCount = 0;

            RaiseRefreshCountChanged(count);
        }

        /// <summary>
        /// 消耗 1 点刷新次数（玩家点击刷新按钮）。
        /// 不足时返回 false（调用方应保持阻塞、不重随）。
        /// 消耗成功时 TotalRefreshConsumed 同步 +1，用于下一轮 BeforePopGameBlock 的种子偏移。
        /// </summary>
        public bool TryConsumeRefreshCount()
        {
            if (RefreshCount <= 0)
            {
                return false;
            }

            RefreshCount--;
            TotalRefreshConsumed++;
            RaiseRefreshCountChanged(-1);
            return true;
        }

        private void RaiseRefreshCountChanged(int change)
        {
            var evt = GameEvent.Create<GE_BattlePhase_RefreshCountChanged>(RefBattle.GetCurrentCmd());
            evt.Change = change;
            evt.RefreshCount = RefreshCount;
            evt.TotalRefreshConsumed = TotalRefreshConsumed;
            evt.RaiseToBattle(RefBattle);
            evt.Recycle();
        }

        //////////////////////////////////////////////////////////////////////////
        ////// Armor /////////////////////////////////////////////////////////////
        //////////////////////////////////////////////////////////////////////////

        /// <summary>
        /// 护甲衰减系数的代码兜底值（千分制：500 = 0.5）。
        /// 仅在 P10DataService 未就位（裸战斗/单测）时使用。
        /// </summary>
        public const int DefaultArmorDecayPct = 500;

        /// <summary>
        /// 最大护甲阈值的代码兜底值（千分制：1000 = 1.0 × HpMax）。
        /// 仅在 P10DataService 未就位（裸战斗/单测）时使用。
        /// </summary>
        public const int DefaultArmorMaxPct = 1000;

        /// <summary>护甲衰减系数（千分制：500 = 每个回合开始时护甲 ×0.5）</summary>
        private int ArmorDecayPct = DefaultArmorDecayPct;

        /// <summary>最大护甲阈值（千分制：1000 = 护甲 ≤ HpMax ×1.0）</summary>
        private int ArmorMaxPct = DefaultArmorMaxPct;

        public int GetArmorDecayPct()
        {
            return ArmorDecayPct;
        }

        public int GetArmorMaxPct()
        {
            return ArmorMaxPct;
        }

        /// <summary>
        /// 护甲上限夹紧：armor = min(armor, HpMax × ArmorMaxPct / 1000)
        ///
        /// 【调用时机】
        /// - FsUnitStatus.ReceiveArmor：加甲后立即夹，保证护甲实时不超上限、护甲条 UI 一致
        /// - 回合开始（<see cref="ApplyTurnStartDecay"/> 内）：兼顾 HpMax 在本回合内发生变化的情况
        ///
        /// 【不负责】战斗结束阶段（非 Fight）不调用；是否调用由调用方按战场阶段判断。
        /// 【不写日志】受击/加甲频繁调用，日志由 ApplyTurnStartDecay 统一输出。
        /// </summary>
        public void ApplyArmorCap(FsUnitLogic unit)
        {
            if (unit == null) return;

            // 英雄对决模式：单位生命上限已 × DuelHpScale，护甲上限（HpMax × ArmorMaxPct）同比 ÷ 系数，
            // 使「护甲上限 = 生命上限的百分比」在原模式下的绝对强度不变（见 P10BattleSetting.DuelModeHpScale）。
            float duelScale = RefBattle != null ? RefBattle.DuelHpScale : 1f;
            if (duelScale <= 0f) duelScale = 1f;
            long hpRef = (long)(unit.HpMax / duelScale);

            int maxArmor = (int)(hpRef * ArmorMaxPct / 1000L);
            if (maxArmor < 0) maxArmor = 0;

            if (unit.ArmorCurrent > maxArmor)
            {
                unit.ArmorCurrent = maxArmor;
            }
        }

        /// <summary>
        /// 回合开始的护甲刷新：夹上限 → 乘衰减系数 → 再夹上限。
        ///
        /// 【幂等前提】由调用方（SState_TryCastSkill.Enter）用
        /// SkillHandler.IsBaseCDFinished() 保证「一个行动回合只执行一次」——
        /// TryCastSkill 是兜底状态，追击失败/被沉默/被禁足/展示恢复等路径会重复进入。
        ///
        /// 【公式】
        ///   armor = min(armor, HpMax × ArmorMaxPct / 1000)
        ///   decayed = FloorToInt(armor × ArmorDecayPct / 1000)
        ///   armor = (decayed &lt;= 0) ? 0 : decayed     // 最小保留 1：避免护甲被衰减成 0
        ///   armor = min(armor, HpMax × ArmorMaxPct / 1000)
        ///
        /// 例（ArmorDecayPct=500）：570 → 285 → 142 → 71 → 35 → 17 → 8 → 4 → 2 → 1 → 1 → 1
        /// 保留 1 的副作用：护甲会在 1 点处停住不再继续衰减（设计已确认）。
        /// </summary>
        public void ApplyTurnStartDecay(FsUnitLogic unit)
        {
            if (unit == null) return;

            ApplyArmorCap(unit);

            int before = unit.ArmorCurrent;
            if (before <= 0) return;        // 无护甲：不做衰减（避免无意义日志、避免把 0 变 1）

            // 用 long 做中间量，避免 int × int 溢出（ArmorCurrent 上限 int.MaxValue）
            int decayed = (int)Mathf.FloorToInt((float)((long)before * ArmorDecayPct / 1000f));
            int after = decayed <= 0 ? 0 : decayed;

            unit.ArmorCurrent = after;
            ApplyArmorCap(unit);

#if UNITY_EDITOR
            FsBattleLogUnity.Log(RefBattle,
                $"[护甲衰减] 回合开始 单位 {unit.DisplayName}({unit.Data?.Id}) 护甲 {before} → {unit.ArmorCurrent}  衰减系数={ArmorDecayPct}‰",
                BattleLogType.Skill);
#endif
        }

        //////////////////////////////////////////////////////////////////////////
        ////// 初始化 ////////////////////////////////////////////////////////////
        //////////////////////////////////////////////////////////////////////////

        /// <summary>
        /// 从 BattleSetting 播种所有全局动态参数的初始值。
        ///
        /// 【调用时机】FsBattleLogic.InitService —— 必须在 P10DataService 就位之后、
        /// InitStartData 之前调用（与 FsTicketService.InitFromSetting 同址）。
        /// 注意：不可放进 CommonInit，那时 P10DataService 仍为 null。
        /// </summary>
        public void InitFromSetting()
        {
            var setting = RefBattle.P10DataService?.GetBattleSetting();

            // Lucky
            Lucky = setting != null ? setting.InitialLucky : 0;

            // Lucky Upgrade 上限加成（84/85）：无表配初始值，恒从 0 起步（卡入账走 Add 接口）
            LuckyUpOptionCountBonus = 0;
            LuckyUpMaxLevelBonus = 0;

            // Exp
            Exp = 0;
            Level = 0;
            ExpGainPct = 0;

            // Refresh：初始刷新次数（0 = 本场默认无刷新）
            RefreshCount = setting != null ? setting.InitialRefreshCount : 0;
            TotalRefreshConsumed = 0;

            // Armor：配置缺失时退回代码兜底值
            ArmorDecayPct = setting != null ? setting.ArmorDecayPct : DefaultArmorDecayPct;
            ArmorMaxPct   = setting != null ? setting.ArmorMaxPct   : DefaultArmorMaxPct;

        }
    }
}
