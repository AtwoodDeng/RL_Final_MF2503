using Game.Hotfix;
using System;
using System.Collections.Generic;

namespace FrameSyncBattle
{
    /// <summary>
    /// 帧同步战斗逻辑层事件基类，继承自 GameEvent
    /// 在 FsBattleLogic 层广播，由 FsBattleGame 的 InitEvents() 中的 Evt* 方法转发到渲染层
    /// </summary>
    public class FsBattleEvent : GameEvent
    {
        /// <summary>所属的 FsBattleLogic 实例引用</summary>
        public FsBattleLogic Battle { get; set; }
        public override void Reset()
        {
            Battle = null;
        }
    }

    ////////////////////////////////////////////////////////////////
    ////// 战斗流程相关事件 //////////////////////////
    ///////////////////////////////////////////////

    /// <summary>
    /// 所有单位行动开始的信号事件
    /// 【触发时机】FsBattleWave_StartWave 的 OnEnter 时广播
    /// 【转发】FsBattleGame.EvtAllBegin() → GEV_BattlePhase_AllBegin + GEV_BattleThaeterStart
    /// </summary>
    public class GE_BattlePhase_AllBegin : FsBattleEvent
    {

        public override void Reset()
        {
            base.Reset();
        }
    }

    /// <summary>
    /// 战斗开始展示事件
    /// 【触发时机】AllBegin状态完成后广播，用于显示战斗开始UI（DlgBattleStart）
    /// 【转发】FsBattleGame.EvtBattleStart() → GEV_BattlePhase_BattleStart
    /// </summary>
    public class GE_BattlePhase_BattleStart : FsBattleEvent
    {

        public override void Reset()
        {
            base.Reset();
        }
    }

    /// <summary>AR State 入场时触发一次，由表现层播放 AR 出现音效。</summary>
    public class GE_BattlePhase_ARStart : FsBattleEvent
    {
    }

    /// <summary>
    /// 每波战斗开始横幅事件
    /// 【触发时机】Fight 处理器 MoveTransition 之前（FsBattleWave_BattleStartUIShow_State.OnEnter）
    /// 【转发】FsBattleGame.EvtFightBattleStartUIShow() → GEV_BattlePhase_FightBattleStartUIShow
    /// 【接收者】FsBattleUIUnity.OnFightBattleStartUIShow 按 FightType 打开 DlgBattleStart_Attack/Elite/Boss
    /// </summary>
    public class GE_BattlePhase_FightBattleStartUIShow : FsBattleEvent
    {
        /// <summary>战斗类型：Normal(1)/Elite(2)/Boss(3)</summary>
        public P10BattleEventFightType FightType;

        public override void Reset()
        {
            base.Reset();
            FightType = P10BattleEventFightType.Normal;
        }
    }

    /// <summary>
    /// 战场移动过渡事件
    /// 【触发时机】单位在战场间移动时广播（phase 决定具体阶段）
    /// 【转发】FsBattleGame.EvtMoveTransit() → GEV_BattlePhase_MoveTransit；当 phase==TransitionEnterStart 时额外创建 GEV_BattleThaeterRunningChat
    /// </summary>
    public class GE_BattlePhase_MoveTransit : FsBattleEvent
    {
        /// <summary>过渡阶段类型</summary>
        public FsBattleTransitionPhase phase;
        /// <summary>过渡持续时间（秒）</summary>
        public float duration;
        /// <summary>过渡移动速度</summary>
        public float transitSpeed;
        public override void Reset()
        {
            base.Reset();
            phase = FsBattleTransitionPhase.None;
            duration = 0;
            transitSpeed = 0;
        }
    }

    /// <summary>
    /// 一个波次开始的事件，在FsBattleWave_StartWave OnEnter的时候发出
    /// </summary>
    public class GE_BattlePhase_WaveFunctionalStart : FsBattleEvent
    {
        public FsWavePhase phase;
        public override void Reset()
        {
            base.Reset();
            phase = FsWavePhase.None;
        }
    }

    
    /// <summary>
    /// 波次开始前喊话/对阵事件
    /// 【触发时机】FsBattleWave_FightCall 的 OnEnter 时广播
    /// 【转发】FsBattleGame.EvtFightCall() → GEV_BattlePhase_FightCall + GEV_BattleThaeterMeetEnemy
    /// </summary>
    public class GE_BattlePhase_FightCall : FsBattleEvent
    {

        public override void Reset()
        {
            base.Reset();
        }
    }


    /// <summary>
    /// 一个波次结束的事件，在FsBattleWave_FinishWave OnEnter的时候发出
    /// </summary>

    public class GE_BattlePhase_FinishWave : FsBattleEvent
    {
        public FsBattleWave_Team winTeam;
        public override void Reset()
        {
            winTeam = FsBattleWave_Team.None;
        }
    }

    
    /// <summary>
    /// 软性的战斗结束，表示玩家或者敌人有一队全灭，把战斗中一些卡壳的机制解开，开始等待所有Unit完成动作
    /// </summary>
    public class GE_BattlePhase_SoftFinishFight : FsBattleEvent
    {
        public FsBattleWave_Team winTeam;
        public override void Reset()
        {
            base.Reset();
        }
    }


    /// <summary>
    /// 狂暴战意条：进入新一段（含首次）/ 一段走满进入下一段
    /// 【触发时机】FsBossMadService.StartWave（首次）与 Tick（每段走满后）
    /// 【转发】FsBattleGame.EvtBossMadPhaseStart() → GEV_BattlePhase_BossMadPhaseStart
    /// </summary>
    public class GE_BattlePhase_BossMadPhaseStart : FsBattleEvent
    {
        public bool IsBoss;
        public int PhaseIndex;
        public float Duration;
        public override void Reset()
        {
            base.Reset();
            IsBoss = false;
            PhaseIndex = 0;
            Duration = 0;
        }
    }

    /// <summary>
    /// 狂暴战意条：本波结束（隐藏）
    /// 【触发时机】FsBossMadService.Stop()
    /// 【转发】FsBattleGame.EvtBossMadEnd() → GEV_BattlePhase_BossMadEnd
    /// </summary>
    public class GE_BattlePhase_BossMadEnd : FsBattleEvent
    {
        public override void Reset()
        {
            base.Reset();
        }
    }



    /// <summary>
    /// 战斗结束的事件，processor 此时会进入等待，等待所有其他内容（比如播放大招动画，人物技能动画，死亡动画等）结算完毕
    /// </summary>
    public class GE_BattlePhase_FinishFight : FsBattleEvent
    {
        public FsBattleWave_Team winTeam;
        public override void Reset()
        {
            base.Reset();
        }
    }

    public class GE_BattlePhase_FinalBattle : FsBattleEvent
    {
        public FsBattleWave_Team winTeam;
        public override void Reset()
        {
            base.Reset();
            winTeam = FsBattleWave_Team.None;
        }
    }

    /// <summary>
    /// 玩家胜利/失败的结束battle逻辑
    /// </summary>
    public class GE_BattlePhase_BattleEndInGame : FsBattleEvent
    {
        public bool Abandoned { get; set; }

        public override void Reset()
        {
            base.Reset();
            Abandoned = false;
        }
    }

    /// <summary>
    /// 经验升级事件
    /// 【触发时机】FsBattleLogic.GainExp 触发升级时广播
    /// 【转发】FsBattleGame.EvtExpLevelUp() → GEV_ExpLevelUpArgs
    /// </summary>
    public class GE_BattlePhase_ExpLevelUp : FsBattleEvent
    {
        public int FromLevel;
        public int ToLevel;
        public int FromExp;
        public int ToExp;
        public override void Reset()
        {
            base.Reset();
            FromLevel = 0;
            ToLevel = 0;
            FromExp = 0;
            ToExp = 0;
        }
    }

    /// <summary>
    /// 事件解决，UI返回后发送的事件,通常在Resolve State 发送
    /// </summary>
    public class GE_BattlePhase_EventResolve : FsBattleEvent
    {

        public override void Reset()
        {
            base.Reset();
        }
    }




    /// <summary>
    /// 掉落物品收集阶段事件
    /// 【触发时机】波次结束进入掉落物品收集阶段时广播
    /// 【转发】FsBattleGame.EvtBattleDropItemCollect() → GEV_BattleEventCollectDropItem + GEV_BattleThaeterObtainItem
    /// </summary>
    public class GE_BattlePhase_DropItemCollect : FsBattleEvent
    {
        /// <summary>收集动画持续时间（秒）</summary>
        public float Duration;
        /// <summary>掉落规则列表</summary>
        public List<DropRuleItem> DropItems = new List<DropRuleItem>();
        /// <summary>生成的物品逻辑对象列表</summary>
        public List<FsBattleItemLogic> DropItemLogics = new List<FsBattleItemLogic>();

        public override void Reset()
        {
            base.Reset();
            DropItems = null;
            DropItemLogics = null;
            Duration = 0;
        }
    }


    /// <summary>
    /// 技能选择事件（逻辑层发起）
    /// 【触发时机】战斗流程进入技能选择交互阶段时广播
    /// 【转发】FsBattleGame.EvtSkill() → GEV_SkillEventArgs
    /// </summary>
    public class GE_BattlePhase_SkillEvent : FsBattleEvent
    {
        /// <summary>可选择的技能列表</summary>
        public BattleSkillSelectionItem[] skillSelectionItems;
        public int[] luckUpgrade;
        public int[] tickets;
        public BattleRarity rarity;
        
        /// <summary>事件 ID</summary>
        public int eventId;
        /// <summary>地图关卡 ID</summary>
        public long mapId;

        /// <summary>本页是否支持「刷新重抽」（对应 State.SupportsRefresh）。</summary>
        public bool refreshSupported;
        /// <summary>本轮重抽前该页的剩余刷新次数（UI 徽章初值；消耗后由下一轮 GE 覆盖）。</summary>
        public int refreshRemainCount;
        /// <summary>刷新次数为 0 时按钮是否仍然显示（置灰）——P10BattleSetting.RefreshButtonShowWhenEmpty。</summary>
        public bool refreshShowWhenEmpty;

        /// <summary>
        /// 把一场战斗当前真实的刷新池状态写进事件（各 State 弹窗前统一调用）。
        /// 逻辑层的全局共享池是唯一数据源：UI 只做展示，不自行增减。
        /// </summary>
        public void FillRefreshInfo(FsBattleLogic battle, bool supported)
        {
            var setting = battle != null && battle.P10DataService != null
                ? battle.P10DataService.GetBattleSetting()
                : null;

            // 总开关：P10BattleSetting.EnableRefresh=0 时整场不暴露刷新入口。
            // 即使本 State 覆盖了 SupportsRefresh=true，也要被总开关压掉，
            // 否则「关掉玩法」和「本页不支持」会给出不同的 UI（前者应完全消失）。
            bool globallyEnabled = setting == null || setting.EnableRefresh == 1;

            refreshSupported = supported && globallyEnabled;
            refreshRemainCount = battle != null && battle.GlobalDynamicService != null
                ? battle.GlobalDynamicService.GetRefreshCount()
                : 0;
            refreshShowWhenEmpty = setting != null && setting.RefreshButtonShowWhenEmpty == 1;
        }

        public override void Reset()
        {
            base.Reset();
            skillSelectionItems = null;
            luckUpgrade = null;
            tickets = null;
            eventId = 0;
            mapId = 0;
            rarity = BattleRarity.Common;
            refreshSupported = false;
            refreshRemainCount = 0;
            refreshShowWhenEmpty = false;
        }
    }



    /// <summary>
    /// 获得skill selection buff
    /// </summary>
    public class GE_BattlePhase_SkillEventResolve : FsBattleEvent
    {
        public int eventId;
        public long mapId;
        public List<FsUnitLogic> units { get; set; }
        public string skillSelectionKey { get; set; }
        public string characterId {get; set; }
        public string ResultDesc { get; set; }

        public override void Reset()
        {
            base.Reset();
            eventId = 0;
            mapId = 0;
            units = null;
            skillSelectionKey = null;
            ResultDesc = null;
        }
    }

    public class GE_BattlePhase_ChestEvent : FsBattleEvent
    {
        public BattleChestItem chestItem;
        public ChestReward rewards;
        public ChestEnermy enermies;

        public int chestType;
        public int eventId;
        public long mapId;
        public override void Reset()
        {
            base.Reset();
            chestItem = null;
            rewards.Reset();
            rewards = null;
            enermies.Reset();
            enermies = null;
            eventId = 0;
            mapId = 0;
            chestType = 0;
        }
    }

    public class GE_BattlePhase_BuffEvent : FsBattleEvent
    {
        public BattleSkillSelectionItem[] skillSelectionItems;
        public int[] luckUpgrade;
        public int[] tickets;
        public BattleRarity rarity;

        public int eventId;
        public long mapId;

        /// <summary>本页是否支持「刷新重抽」（对应 State.SupportsRefresh）。</summary>
        public bool refreshSupported;
        /// <summary>本轮重抽前该页的剩余刷新次数（UI 徽章初值；消耗后由下一轮 GE 覆盖）。</summary>
        public int refreshRemainCount;
        /// <summary>刷新次数为 0 时按钮是否仍然显示（置灰）——P10BattleSetting.RefreshButtonShowWhenEmpty。</summary>
        public bool refreshShowWhenEmpty;

        /// <summary>把一场战斗当前真实的刷新池状态写进事件（与 GE_BattlePhase_SkillEvent 同源）。</summary>
        public void FillRefreshInfo(FsBattleLogic battle, bool supported)
        {
            var setting = battle != null && battle.P10DataService != null
                ? battle.P10DataService.GetBattleSetting()
                : null;

            // 总开关：P10BattleSetting.EnableRefresh=0 时整场不暴露刷新入口。
            // 即使本 State 覆盖了 SupportsRefresh=true，也要被总开关压掉，
            // 否则「关掉玩法」和「本页不支持」会给出不同的 UI（前者应完全消失）。
            bool globallyEnabled = setting == null || setting.EnableRefresh == 1;

            refreshSupported = supported && globallyEnabled;
            refreshRemainCount = battle != null && battle.GlobalDynamicService != null
                ? battle.GlobalDynamicService.GetRefreshCount()
                : 0;
            refreshShowWhenEmpty = setting != null && setting.RefreshButtonShowWhenEmpty == 1;
        }

        public override void Reset()
        {
            base.Reset();
            skillSelectionItems = null;
            luckUpgrade = null;
            tickets = null;
            eventId = 0;
            mapId = 0;
            rarity = BattleRarity.Common;
            refreshSupported = false;
            refreshRemainCount = 0;
            refreshShowWhenEmpty = false;
        }
    }

    /// <summary>
    /// 职业升级事件（逻辑层 → 表现层）
    /// 【触发时机】FsBattleWave_ClassUpgrade_State.BeforePopGameBlock 选中 3 个职业后
    /// 【接收者】FsBattleGame.EvtClassUpgrade → GEV_ClassUpgradeEventArgs → FsBattleUIUnity 打开 DlgSkillEventUI
    /// </summary>
    public class GE_BattlePhase_ClassUpgradeEvent : FsBattleEvent
    {
        public BattleSkillSelectionItem[] skillSelectionItems;
        public int[] luckUpgrade;
        public int[] tickets;
        public BattleRarity rarity;
        public int eventId;
        public long mapId;

        /// <summary>本页是否支持「刷新重抽」（对应 State.SupportsRefresh）。</summary>
        public bool refreshSupported;
        /// <summary>本轮重抽前该页的剩余刷新次数（UI 徽章初值；消耗后由下一轮 GE 覆盖）。</summary>
        public int refreshRemainCount;
        /// <summary>刷新次数为 0 时按钮是否仍然显示（置灰）——P10BattleSetting.RefreshButtonShowWhenEmpty。</summary>
        public bool refreshShowWhenEmpty;

        /// <summary>把一场战斗当前真实的刷新池状态写进事件（与 GE_BattlePhase_SkillEvent 同源）。</summary>
        public void FillRefreshInfo(FsBattleLogic battle, bool supported)
        {
            var setting = battle != null && battle.P10DataService != null
                ? battle.P10DataService.GetBattleSetting()
                : null;

            // 总开关：P10BattleSetting.EnableRefresh=0 时整场不暴露刷新入口。
            // 即使本 State 覆盖了 SupportsRefresh=true，也要被总开关压掉，
            // 否则「关掉玩法」和「本页不支持」会给出不同的 UI（前者应完全消失）。
            bool globallyEnabled = setting == null || setting.EnableRefresh == 1;

            refreshSupported = supported && globallyEnabled;
            refreshRemainCount = battle != null && battle.GlobalDynamicService != null
                ? battle.GlobalDynamicService.GetRefreshCount()
                : 0;
            refreshShowWhenEmpty = setting != null && setting.RefreshButtonShowWhenEmpty == 1;
        }

        public override void Reset()
        {
            base.Reset();
            skillSelectionItems = null;
            luckUpgrade = null;
            tickets = null;
            eventId = 0;
            mapId = 0;
            rarity = BattleRarity.Common;
            refreshSupported = false;
            refreshRemainCount = 0;
            refreshShowWhenEmpty = false;
        }
    }

    /// <summary>
    /// 职业升级结算事件（逻辑层 → 表现层）
    /// </summary>
    public class GE_BattlePhase_ClassUpgradeResolve : FsBattleEvent
    {
        public int eventId;
        public long mapId;
        public string skillSelectionKey { get; set; }
        public override void Reset()
        {
            base.Reset();
            eventId = 0;
            mapId = 0;
            skillSelectionKey = null;
        }
    }

    /// <summary>
    /// 职业技能升级事件（逻辑层 → 表现层）
    /// 【触发时机】FsBattleWave_JobUpgrade_State.BeforePopGameBlock 选中 3 个职业卡后
    /// 【接收者】FsBattleGame.EvtJobUpgrade → GEV_JobUpgradeEventArgs → FsBattleUIUnity 打开 DlgSkillEventUI
    /// </summary>
    public class GE_BattlePhase_JobUpgradeEvent : FsBattleEvent
    {
        public BattleSkillSelectionItem[] skillSelectionItems;
        public int[] luckUpgrade;
        public int[] tickets;
        public BattleRarity rarity;
        public int eventId;
        public long mapId;

        /// <summary>本页是否支持「刷新重抽」（对应 State.SupportsRefresh）。</summary>
        public bool refreshSupported;
        /// <summary>本轮重抽前该页的剩余刷新次数（UI 徽章初值；消耗后由下一轮 GE 覆盖）。</summary>
        public int refreshRemainCount;
        /// <summary>刷新次数为 0 时按钮是否仍然显示（置灰）——P10BattleSetting.RefreshButtonShowWhenEmpty。</summary>
        public bool refreshShowWhenEmpty;

        /// <summary>把一场战斗当前真实的刷新池状态写进事件（与 GE_BattlePhase_SkillEvent 同源）。</summary>
        public void FillRefreshInfo(FsBattleLogic battle, bool supported)
        {
            var setting = battle != null && battle.P10DataService != null
                ? battle.P10DataService.GetBattleSetting()
                : null;

            // 总开关：P10BattleSetting.EnableRefresh=0 时整场不暴露刷新入口。
            // 即使本 State 覆盖了 SupportsRefresh=true，也要被总开关压掉，
            // 否则「关掉玩法」和「本页不支持」会给出不同的 UI（前者应完全消失）。
            bool globallyEnabled = setting == null || setting.EnableRefresh == 1;

            refreshSupported = supported && globallyEnabled;
            refreshRemainCount = battle != null && battle.GlobalDynamicService != null
                ? battle.GlobalDynamicService.GetRefreshCount()
                : 0;
            refreshShowWhenEmpty = setting != null && setting.RefreshButtonShowWhenEmpty == 1;
        }

        public override void Reset()
        {
            base.Reset();
            skillSelectionItems = null;
            luckUpgrade = null;
            tickets = null;
            eventId = 0;
            mapId = 0;
            rarity = BattleRarity.Common;
            refreshSupported = false;
            refreshRemainCount = 0;
            refreshShowWhenEmpty = false;
        }
    }

    /// <summary>
    /// 职业技能升级结算事件（逻辑层 → 表现层）
    /// </summary>
    public class GE_BattlePhase_JobUpgradeResolve : FsBattleEvent
    {
        public int eventId;
        public long mapId;
        public string skillSelectionKey { get; set; }
        public override void Reset()
        {
            base.Reset();
            eventId = 0;
            mapId = 0;
            skillSelectionKey = null;
        }
    }

    /// <summary>
    /// 点击升级确认稀有度事件
    /// </summary>
    public class GE_BattlePhase_ClickUpgrade : FsBattleEvent
    {
        public BattleRarity BaseRarity { get; set; }
        public BattleRarity TargetRarity { get; set; }
        public override void Reset()
        {
            base.Reset();
            BaseRarity = BattleRarity.Common;
            TargetRarity = BattleRarity.Common;
        }
    }

    /// <summary>
    /// 战前赌博点击确认稀有度事件（逻辑层）
    /// </summary>
    public class GE_BattlePhase_ClickGambleBeforeBattle : FsBattleEvent
    {
        /// <summary>初始稀有度</summary>
        public BattleRarity BaseRarity { get; set; }
        /// <summary>每级继续成功的概率数组（索引0→Rare, 1→Epic, 2→Legendary, 3→Mythic）</summary>
        public float[] SuccessProbabilities { get; set; }
        /// <summary>每级增强率数组（索引0→Rare, 1→Epic, 2→Legendary, 3→Mythic）</summary>
        public float[] EnhancementRate { get; set; }
        /// <summary>最高稀有度</summary>
        public BattleRarity MaxRarity { get; set; }
        /// <summary>幸运升级概率</summary>
        public float LuckyUpgradeRate { get; set; }
        public override void Reset()
        {
            base.Reset();
            BaseRarity = BattleRarity.Common;
            SuccessProbabilities = null;
            EnhancementRate = null;
            MaxRarity = BattleRarity.Common;
            LuckyUpgradeRate = 0;
        }
    }

    /// <summary>
    /// P10Event Default机制事件（逻辑层）
    /// 【触发时机】FsBattleWave_DefaultEvent_Processor的BeforePopGameBlock时广播
    /// 【转发】FsBattleGame.EvtDefaultEvent() → GEV_BattlePhase_DefaultEvent
    /// 【数据】仅携带MapId和EventId
    /// </summary>
    public class GE_BattlePhase_DefaultEvent : FsBattleEvent
    {
        public MapLevelID MapId { get; set; }
        public BattleWaveEventID EventId { get; set; }
        public override void Reset()
        {
            base.Reset();
            MapId = new MapLevelID(0);
            EventId = new BattleWaveEventID(0);
        }
    }

    /// <summary>
    /// RollNextEvent 事件（逻辑层）
    /// 【触发时机】FsBattleWave_RollNextEvent_State 的 BeforePopGameBlock 时广播
    /// 【转发】FsBattleGame.EvtRollNextEvent() → GEV_BattlePhase_RollNextEvent
    /// 【数据】携带MapId、EventIcon（最终定格图标）
    /// </summary>
    public class GE_BattlePhase_RollNextEvent : FsBattleEvent
    {
        public MapLevelID MapId { get; set; }
        public string EventIcon { get; set; }

        public override void Reset()
        {
            base.Reset();
            MapId = new MapLevelID(0);
            EventIcon = null;
        }
    }

    /// <summary>
    /// WaitNext 事件（逻辑层）
    /// 【触发时机】FsBattleWave_P10Battle_WaitNext_State 的 BeforePopGameBlock 时广播
    /// 【转发】FsBattleGame.EvtWaitNext() → GEV_BattlePhase_WaitNext
    /// 【数据】携带MapId、P10EventData（完整的 P10 事件波次数据）
    /// </summary>
    public class GE_BattlePhase_WaitNext : FsBattleEvent
    {
        public MapLevelID MapId { get; set; }
        /// <summary>完整的 P10 事件波次数据，传递给 UI 层使用</summary>
        public WaveData_P10BattleEvent P10EventData { get; set; }

        public override void Reset()
        {
            base.Reset();
            MapId = new MapLevelID(0);
            P10EventData = null;
        }
    }

    /// <summary>
    /// 选择升级类型事件
    /// </summary>
    public class GE_BattlePhase_SelectUpgradeType : FsBattleEvent
    {
        public BattleRarity Rarity { get; set; }
        /// <summary>
        /// 左边选项的升级类型
        /// </summary>
        public BattleUpgradeType LeftUpgradeType { get; set; }
        /// <summary>
        /// 右边选项的升级类型
        /// </summary>
        public BattleUpgradeType RightUpgradeType { get; set; }
        public override void Reset()
        {
            base.Reset();
            Rarity = BattleRarity.Common;
            LeftUpgradeType = BattleUpgradeType.None;
            RightUpgradeType = BattleUpgradeType.None;
        }
    }

    /// <summary>
    /// TicketBox 抽奖事件
    /// </summary>
    public class GE_BattlePhase_TicketBoxEvent : FsBattleEvent
    {
        /// <summary>抽中的稀有度</summary>
        public BattleRarity Rarity { get; set; }
        /// <summary>抽中的事件类型 (SkillSelection/StatusUpgrade/Mining/Adventure)</summary>
        public BattleUpgradeType TicketBoxType { get; set; }
        /// <summary>事件ID</summary>
        public int eventId { get; set; }
        /// <summary>地图ID</summary>
        public long mapId { get; set; }
        public override void Reset()
        {
            base.Reset();
            Rarity = BattleRarity.Common;
            TicketBoxType = BattleUpgradeType.None;
            eventId = 0;
            mapId = 0;
        }
    }


    /// <summary>
    /// 冒险事件
    /// </summary>
    public class GE_BattlePhase_AdventureEvent : FsBattleEvent
    {
        /// <summary>冒险数据</summary>
        public P10PropertyAdventureData adventureData;
        /// <summary>右侧选项是否为正面效果</summary>
        public bool isRightPositive;
        public override void Reset()
        {
            base.Reset();
            adventureData = null;
            isRightPositive = false;
        }
    }

    /// <summary>
    /// 冒险结算事件
    /// </summary>
    public class GE_BattlePhase_AdventureResolve : FsBattleEvent
    {
        public P10PropertyAdventureData adventureData;
        public bool isLeftSelected;
        public bool isPositive;

        public override void Reset()
        {
            base.Reset();
            adventureData = null;
            isLeftSelected = false;
            isPositive = false;
        }
    }

    /// <summary>
    /// 战利品事件（Loot UI）—— 携带 FsP10BattleEventLootData 传递给 UI
    /// </summary>
    public class GE_BattlePhase_LootEvent : FsBattleEvent
    {
        public FsP10BattleEventLootData LootData;

        public override void Reset()
        {
            base.Reset();
            LootData = null;
        }
    }

    /// <summary>
    /// Loot 体验阶段 —— 在 Loot_Experience_State 进入时发出
    /// 由 FsBattleGame 转发为 GEV_SystemMessage（Title = EventTitle, Desc = LootData.Desc）
    /// 用于在 UI 上展示「体验中…」的描述，期间玩家观察场景中的 Loot Model
    /// </summary>
    public class GE_BattlePhase_LootExperience : FsBattleEvent
    {
        public FsP10BattleEventLootData LootData;

        public override void Reset()
        {
            base.Reset();
            LootData = null;
        }
    }

    /// <summary>
    /// Loot 结果阶段 —— 在 Loot_Result_State 进入时发出
    /// 由 FsBattleGame 转发为 GEV_SystemMessage（Title = EventTitle, Desc = EffectDesc, Rewards = 派生的奖励列表）
    /// 用于在 UI 上展示「获得了…」的结果（应用属性/物品后），持续 Loot_ResultDuration 秒
    ///
    /// RandSeed 来自当前 Wave（Owner.Processor.GetWaveRandomSeed()），用于 ItemDrop 类型时
    /// 调用 P10Ext.ParseRewardToBattleItemConfig(DropId, RandSeed) 算出实际获得的 ItemList
    /// </summary>
    public class GE_BattlePhase_LootResult : FsBattleEvent
    {
        public FsP10BattleEventLootData LootData;
        public int RandSeed;

        public override void Reset()
        {
            base.Reset();
            LootData = null;
            RandSeed = 0;
        }
    }

    /// <summary>
    /// 统一掉落应用事件 —— 由 P10Ext.ApplyDropItem 发送
    /// 【触发时机】P10Ext.ApplyDropItem 解析并应用物品掉落完成后广播
    /// 【转发】FsBattleGame.EvtApplyDropItem() → GEV_BattlePhase_ApplyDropItem
    /// 【数据】携带标题、描述、已解析的物品列表（UI 直接使用，不再重复解析）
    /// </summary>
    public class GE_BattlePhase_ApplyDropItem : FsBattleEvent
    {
        public string Title;
        public string Desc;
        public List<ItemInfo> Items;
        public List<ObtainItemDisplayData> DisplayData;

        /// <summary>
        /// 是否显示飞入物体动画
        /// true  → OnApplyDropItem 直接用 DisplayData 播放飞入（Loot/Scout/Mining 直接飞）
        /// false → 不播飞入，由后续事件（如 AfterBattleDrop 的 DropItemCollect）驱动
        /// </summary>
        public bool ShowFly;

        public override void Reset()
        {
            base.Reset();
            Title = null;
            Desc = null;
            Items = null;
            DisplayData = null;
            ShowFly = false;
        }
    }

    /// <summary>
    /// 进入 P10Event 内部（逻辑层）
    /// 【触发时机】P10Event 各子 Processor（Loot / Adventure / Scout / Pact / Stat ...）开始时，
    ///             通过公用 State FsBattleWave_P10EventEnter_State 广播
    /// 【转发】FsBattleGame.EvtP10EventEnter() → GEV_BattlePhase_P10EventEnter
    /// 【接收者】BattleCommonUI.OnP10EventEnter —— 按 P10EventData.MechanismType 分发：
    ///            · Loot        → 走 DataService 拿 LootData.ButtonDesc
    ///            · 其他机制     → 走 DataService.GetP10BattleEventData 拿 EventTitle
    ///           再把 NextWaveButton 切到 Inactive + 播放 ... 四帧动画
    /// 【数据】只携带 P10EventData（完整的 P10 事件波次数据），具体业务数据由 UI 按 MechanismType 自行解析
    /// </summary>
    public class GE_BattlePhase_P10EventEnter : FsBattleEvent
    {
        public WaveData_P10BattleEvent P10EventData;

        public override void Reset()
        {
            base.Reset();
            P10EventData = null;
        }
    }

    /// <summary>
    /// NextWaveButton 状态控制（逻辑层）
    /// 【触发时机】FsBattleWave_NextWaveButtonState_State.OnEnter 时广播
    /// 【转发】FsBattleGame.EvtNextWaveButtonState() → GEV_BattlePhase_NextWaveButtonState
    /// 【接收者】BattleCommonUI.OnNextWaveButtonState —— 按 IsActive 决定：
    ///            · Active   → StopDotsAnimation + 可交互，文字用 Text
    ///            · Inactive → PlayDotsAnimation + 不可交互，文字用 Text
    /// 【数据】IsActive + Text（Active 时取自 Data.ButtonDesc，Inactive 时取自 Data.ButtonRunning）
    /// </summary>
    public class GE_BattlePhase_SetNextWaveButton : FsBattleEvent
    {
        public bool IsActive;
        public string Text;

        public override void Reset()
        {
            base.Reset();
            IsActive = false;
            Text = null;
        }
    }

    /// <summary>
    /// 获得团队 buff
    /// </summary>
    public class GE_BattlePhase_BuffEventResolve : FsBattleEvent
    {
        public int eventId;
        public long mapId;
        public FsUnitLogic unit { get; set; }
        public string skillSelectionKey { get; set; }
        public override void Reset()
        {
            base.Reset();
            eventId = 0;
            mapId = 0;
            unit = null;
            skillSelectionKey = null;
        }
    }

    

    /// <summary>
    /// 挖掘事件 - 发送给 UI
    /// </summary>
    public class GE_BattlePhase_MiningEvent : FsBattleEvent
    {
        /// <summary>16 个格子是否成功</summary>
        public List<bool> successList;
        /// <summary>16 个格子是否暴击</summary>
        public List<bool> critList;
        /// <summary>稀有度</summary>
        public int rarity;
        /// <summary>物品ID列表（与successList对应位置匹配）</summary>
        public List<int> itemIdList;
        /// <summary>物品数量列表（与successList对应位置匹配）</summary>
        public List<int> itemCountList;

        public float miningRate;
        public float miningLuckyBouncs;
        public float miningCritRate;
        public float mingingCritLuckyBouncs;
        public int miningMinCount;

        public override void Reset()
        {
            base.Reset();
            successList = null;
            critList = null;
            rarity = 0;
            itemIdList = null;
            itemCountList = null;
            miningRate = 0;
            miningLuckyBouncs = 0;
            miningCritRate = 0;
            mingingCritLuckyBouncs = 0;
            miningMinCount = 0;
        }
    }

    /// <summary>
    /// 挖掘结算完成
    /// </summary>
    public class GE_BattlePhase_MiningResolve : FsBattleEvent
    {
        public override void Reset()
        {
            base.Reset();
        }
    }


    /// <summary>
    /// 任意单位开始施法，此时会打断别的单位的施法流程
    /// </summary>
    public class GE_AnyUnit_PreCastSkill : FsBattleEvent
    {
        public FsUnitLogic Source { get; set; }
        public SkillBase Skill { get; set; }
        public override void Reset()
        {
            base.Reset();
            Source = null;
            Skill = null;
        }
    }

    /// <summary>
    /// DisplayCut开始事件 - 当第一个Unit发起CastSkill时，DisplayCutService广播给所有Unit
    /// 所有收到此事件的Unit（除发起者外）都会中断当前策略，进入UnitDisplayCut状态
    /// </summary>
    public class GE_BattlePhase_DisplayCutStart : FsBattleEvent
    {
        public FsUnitLogic Unit { get; set; }
        public float Duration { get; set; }
        public SkillBase Skill { get; set; }
        public override void Reset()
        {
            base.Reset();
            Unit = null;
            Duration = 0;
            Skill = null;
        }
    }

    /// <summary>
    /// DisplayCut结束事件 - 当DisplayCutService计时器到期时，广播给所有Unit
    /// 所有收到此事件的Unit都会从UnitDisplayCut状态返回Fallback状态
    /// </summary>
    public class GE_BattlePhase_DisplayCutEnd : FsBattleEvent
    {
        public FsUnitLogic Unit { get; set; }
        public override void Reset()
        {
            base.Reset();
            Unit = null;
        }
    }

    

    ///////////////////////////////////////////////////////////////////////////////////////////
    ////// 以下是战斗相关 /////////////////////////////////////////////////////////////////////////
    ////// ////////////////////////////////////////////////////////////

    /// <summary>
    /// 任意单位准备发起攻击
    /// </summary>
    [Obsolete("Use GE_AnyUnitStartSkill instead")]
    public class GE_AnyUnitPrepareAttack : FsBattleEvent
    {
        public FsUnitLogic Source { get; set; }
        public FsUnitLogic Target { get; set; }
        public AttackData OriginAttack { get; set; }
        public override void Reset()
        {
            base.Reset();
            Source = null;
            Target = null;
            OriginAttack = null;
        }
    }


    /// <summary>
    /// 任意单位开始施法，开始施法后单位会先移动到施法目标范围内
    /// </summary>
    public class GE_AnyUnitStartSkill : FsBattleEvent
    {
        public FsUnitLogic Source { get; set; }
        public SkillCastOrder Order { get; set; }
        public override void Reset()
        {
            base.Reset();
            Source = null;
            Order = null;
        }
    }


    /// <summary>
    /// 任意单位开始施法，此时单位已经在攻击范围内了，可以直接进行施法
    /// </summary>
    public class GE_AnyUnitCastSkill : FsBattleEvent
    {
        public FsUnitLogic Source { get; set; }
        public SkillBase Skill { get; set; }
        public SkillCastOrder Order { get; set; }
        public override void Reset()
        {
            base.Reset();
            Source = null;
            Skill = null;
            Order = null;
        }
    }

    /// <summary>
    /// 当任意单位完成技能，这里的Skill指所有的P10Skill，包括主动和被动，在Finish阶段都会调用
    /// </summary>
    public class GE_AnyUnitFinishSkill : FsBattleEvent
    {
        public FsUnitLogic Source { get; set; }
        public SkillBase Skill { get; set; }
        public SkillCastOrder Order { get; set; }
        public override void Reset()
        {
            base.Reset();
            Source = null;
            Skill = null;
            Order = null;
        }

    }


    /// <summary>
    /// 任意单位施法完成(这里的Skill 只包括在Strtategy StateMachine里循环的skill，包括 normal 和 final ，不包括passive
    /// )
    /// </summary>
    public class GE_AnyUnitEndCastSkill : FsBattleEvent
    {
        public FsUnitLogic Source { get; set; }
        public SkillBase Skill { get; set; }
        public SkillCastOrder Order { get; set; }
        public override void Reset()
        {
            base.Reset();
            Source = null;
            Skill = null;
            Order = null;
        }
    }

    /// <summary>
    /// 任意单位开始发动攻击效果(前摇结束发出实体攻击前)
    /// </summary>
    public class GE_AnyUnitStartAttackAffect : FsBattleEvent
    {
        public FsUnitLogic Source { get; set; }
        public FsUnitLogic Target { get; set; }
        public AttackData OriginAttack { get; set; }
        public override void Reset()
        {
            base.Reset();
            Source = null;
            Target = null;
            OriginAttack = null;
        }
    }

    #region 可注册战斗事件
    /// <summary>
    /// 技能事件类型的基类
    /// </summary>
    public class GE_AnyUnitSkillEvent : FsBattleEvent
    {
        public FsSkillUseInfo SkillUseInfo { get; set; }
        public override void Reset()
        {
            base.Reset();
            SkillUseInfo = null;
        }
    }


    /// <summary>
    /// 伤害事件类型的基类
    /// </summary>
    public class GE_AnyUnitDamageEvent : FsBattleEvent
    {
        public FsDamageInfo DamageInfo { get; set; }
        public override void Reset()
        {
            base.Reset();
            DamageInfo = null;
        }
    }



    /// <summary>
    /// 治疗事件类型的基类
    /// </summary>
    public class GE_AnyUnitHealEvent : FsBattleEvent
    {
        public FsDamageInfo DamageInfo { get; set; }
        public override void Reset()
        {
            base.Reset();
            DamageInfo = null;
        }
    }


    /// <summary>
    /// 怒气使用/恢复事件类型基类
    /// </summary>
    public class GE_AnyUnitUseMpEvent : FsBattleEvent
    {
        public FsMpUseInfo MpUseInfo { get; set; }
        public override void Reset()
        {
            base.Reset();
            MpUseInfo = null;
        }
    }

    
    /// <summary>
    /// 获得护甲事件类型基类
    /// </summary>
    public class GE_AnyUnitArmorEvent : FsBattleEvent
    {

        public FsArmorInfo ArmorInfo { get; set; }
        public override void Reset()
        {
            base.Reset();
            ArmorInfo = null;
        }
    }

    /// <summary>
    /// 单段伤害事件类型基类
    /// </summary>
    public class GE_AnyUnitSingleDamageEvent : GE_AnyUnitDamageEvent
    {
        public FsDamageSingleInfo SingleDamageInfo { get; set; }
        public override void Reset()
        {
            base.Reset();
            SingleDamageInfo = null;
        }
    }

    /// <summary>
    /// 任意单位单段伤害结算之前
    /// </summary>
    public class GE_AnyUnitDealSingelDamageBefore : GE_AnyUnitSingleDamageEvent { }

    /// <summary>
    /// 任意单位单段伤害结算完成
    /// </summary>
    public class GE_AnyUnitCauseSingleDamageFinish : GE_AnyUnitSingleDamageEvent { }

    /// <summary>
    /// 任意单位施放技能之后
    /// </summary>
    public class GE_AnyUnitCastSkillAfter : GE_AnyUnitSkillEvent {}
    /// <summary>
    /// 任意单位施放技能之后
    /// </summary>
    public class GE_AnyUnitCastSkillBefore : GE_AnyUnitSkillEvent {}


    /// <summary>
    /// 添加BUFF事件类型基类
    /// </summary>
    public class GE_AnyUnitCastBuffEvent : FsBattleEvent
    {
        public FsBuffCastInfo BuffInfo { get; set; }
        public FsDamageInfo DamageInfo { get; set; }
        public override void Reset()
        {
            base.Reset();
            BuffInfo = null;
            DamageInfo = null;
        }
    }

    /// <summary>
    /// 添加单个BUFF事件类型基类
    /// </summary>
    public class GE_AnyUnitCastSingleBuffEvent : FsBattleEvent
    {
        public FsBuffSingleCasterInfo SingleBuffInfo { get; set; }
        public override void Reset()
        {
            base.Reset();
            SingleBuffInfo = null;
        }
    }


    /// <summary>
    /// 任意单位伤害结算之前，阶段I
    /// 注意伤害来源不一定存在/有效的单位
    /// 这时候进行此次伤害的暴击率修改等都是有效的
    /// </summary>
    public class GE_AnyUnitCauseDamageBeforeStepI : GE_AnyUnitDamageEvent { }


    /// <summary>
    /// 任意单位伤害结算之前，阶段II
    /// 注意伤害来源不一定存在/有效的单位
    /// 这时候进行此次伤害的暴击率修改等都是有效的
    /// </summary>
    public class GE_AnyUnitCauseDamageBeforeStepII : GE_AnyUnitDamageEvent { }

    
    /// <summary>
    /// 任意单位伤害结算之前
    /// 注意伤害来源不一定存在/有效的单位
    /// 这时候进行此次伤害的暴击率修改等都是有效的
    /// </summary>
    public class GE_AnyUnitDealDamageBefore : GE_AnyUnitDamageEvent { }

    /// <summary>
    /// 任意单位伤害结算之后
    /// 注意伤害来源不一定存在/有效的单位
    /// 被闪避也是会触发的
    /// 一般用作结算buff效果，这个事件不会触发显示
    /// </summary>
    public class GE_AnyUnitCauseDamageAfter : GE_AnyUnitDamageEvent { }

    /// <summary>
    /// 任意单位被杀死
    /// </summary>
    public class GE_AnyUnitBeKilled : GE_AnyUnitDamageEvent { }

    /// <summary>
    /// 任意单位护甲被击破（某次伤害把目标护甲从 &gt; 0 打到 &lt;= 0）
    /// 【触发时机】ProcessDamage 内 ReceiveDamage 之后、D4 伤害后结算与死亡结算之前
    /// 【语义】Source = 击破者（本次伤害来源），Target = 被破甲单位
    /// </summary>
    public class GE_AnyUnitArmorBroken : GE_AnyUnitDamageEvent { }

    /// <summary>
    /// 任意单位伤害结算之后
    /// 所有的buff都一并结算完毕
    /// 用于显示
    /// </summary>
    public class GE_AnyUnitCauseDamageFinsh :  GE_AnyUnitDamageEvent { }

    /// <summary>
    /// 任意单位治疗结算之前
    /// 注意治疗来源不一定存在/有效的单位
    /// 这时候进行此次治疗的暴击率修改等都是有效的
    /// </summary>
    public class GE_AnyUnitHealBefore : GE_AnyUnitHealEvent { }

    
    /// <summary>
    /// 任意单位治疗结算之前
    /// 注意治疗来源不一定存在/有效的单位
    /// 这时候进行此次治疗的暴击率修改等都是有效的
    /// </summary>
    public class GE_AnyUnitReceiveHealBefore : GE_AnyUnitHealEvent { }

    /// <summary>
    /// 任意单位治疗结算之后
    /// 注意治疗结算不触发死亡判定
    /// </summary>
    public class GE_AnyUnitHealAfter : GE_AnyUnitHealEvent { }


    /// <summary>
    /// 任意单位MP消耗结算之前
    /// </summary>
    public class GE_AnyUnitMpUseBefore : GE_AnyUnitUseMpEvent { }

    /// <summary>
    /// 任意单位MP消耗结算之后
    /// </summary>
    public class GE_AnyUnitMpUseAfter : GE_AnyUnitUseMpEvent { }


    /// <summary>
    /// 任意单位护甲消耗结算之前
    /// </summary>
    public class GE_AnyUnitArmorBefore : GE_AnyUnitArmorEvent { }

    /// <summary>
    /// 任意单位护甲消耗结算之后
    /// </summary>
    public class GE_AnyUnitArmorAfter : GE_AnyUnitArmorEvent { }

    public class GE_AnyUnitArmorFinish : GE_AnyUnitArmorEvent { }



    /// <summary>
    /// 任意单位施放 单个buff 检查成功前
    /// </summary>
    public class GE_AnyUnitCastSingleBuffBeforeCheck : GE_AnyUnitCastSingleBuffEvent { }
    /// <summary>
    /// 任意单位施放 单个buff 检查成功后
    /// </summary>
    public class GE_AnyUnitCastSingleAfterCheck : GE_AnyUnitCastSingleBuffEvent { }
    /// <summary>
    /// 任意单位施 单个buff 添加到UnitLogic 前
    /// </summary>
    public class GE_AnyUnitCastSingleBuffBeforeAdd : GE_AnyUnitCastSingleBuffEvent { }
    /// <summary>
    /// 任意单位施 单个buff 添加到UnitLogic 后
    /// </summary>
    public class GE_AnyUnitCastSingleBuffAfterAdd : GE_AnyUnitCastSingleBuffEvent { }

    /// <summary>
    /// 任意单位施放buff 阶段B1
    /// </summary>
    public class GE_AnyUnitCastBuffBeforeStepB1 : GE_AnyUnitCastBuffEvent { }


    /// <summary>
    /// 任意单位buff结算之前
    /// </summary>
    public class GE_AnyUnitCastBuffBeforeB2 : GE_AnyUnitCastBuffEvent { }

  
    /// <summary>
    /// 任意单位buff结算之后
    /// </summary>
    public class GE_AnyUnitCastBuffAfterB3 : GE_AnyUnitCastBuffEvent { }


    public class GE_BattlePhaseUnitDead : FsBattleEvent
    {
        public FsUnitLogic Unit { get; set; }
        public override void Reset()
        {
            base.Reset();
            Unit = null;
        }
    }

    /// <summary>
    /// 友方单位复活事件
    /// 【触发时机】友方单位复活时广播，用于更新友方属性权重池
    /// </summary>
    public class GE_BattlePhaseUnitRevive : FsBattleEvent
    {
        public FsUnitLogic Unit { get; set; }
        public override void Reset()
        {
            base.Reset();
            Unit = null;
        }
    }

    public class GE_BattlePhaseUnitRequestFinalSkill : FsBattleEvent
    {
        public FsUnitLogic Unit { get; set; }
        public SkillCastOrder Order { get; set; }
        public SkillBase Skill { get; set; }
        public override void Reset()
        {
            base.Reset();
            Unit = null;
            Skill = null;
            Order = null;
        }
    }

    /// <summary>
    /// 任意单位最终技能开始展示的事件
    /// 【触发时机】DealFinalSkillCast 确定开始施放时广播
    /// 【转发】FsBattleGame.EvtAnyUnitDisplayFinalSkill() → GEV_AnyUnitDisplayFinalSkill
    /// </summary>
    public class GE_AnyUnitDisplayFinalSkill : FsBattleEvent
    {
        /// <summary>施放最终技能的单位</summary>
        public FsUnitLogic Unit { get; set; }
        /// <summary>技能实例</summary>
        public SkillBase Skill { get; set; }
        /// <summary>技能命中目标快照（施放时从 order.CastTargets 拷贝，FsUnitLogic 非池化引用，安全）</summary>
        public List<FsUnitLogic> Targets { get; set; }
        public override void Reset()
        {
            base.Reset();
            Unit = null;
            Skill = null;
            Targets = null;
        }
    }

    #endregion

    #region 

    public class GE_BattlePhase_GainLucky : FsBattleEvent
    {
        public int LuckyAdd { get; set; }
        public int Lucky { get; set; }
        public override void Reset()
        {
            base.Reset();
            Lucky = 0;  
            LuckyAdd = 0;
        }
    }

    public class GE_BattlePhase_GainExp : FsBattleEvent
    {
        public int ExpAdd { get; set; }
        public int Exp { get; set; }
        public int AddLevel { get; set; }
        public int Level { get; set; }
        public int ExpToNextLevel { get; set; }
        public float LevelDuration { get; set; }
        public override void Reset()
        {
            base.Reset();
            Exp = 0;
            ExpAdd = 0;
            AddLevel = 0;
            Level = 0;
            ExpToNextLevel = 0;
            LevelDuration = 0f;
        }
    }

    public class GE_BattlePhase_GainLevel : FsBattleEvent
    {
        public int LevelAdd { get; set; }
        public int Level { get; set; }
        public override void Reset()
        {
            base.Reset();
            Level = 0;
            LevelAdd = 0;
        }
    }

    /// <summary>
    /// 团队属性「破解效率 / 经验获取效率」(ExpGainPct=82) 变化事件。
    /// 【触发时机】GlobalDynamicService.AddExpGainPct（PMO / 技能 / 团队属性卡入账）。
    /// 【转发】FsBattleGame.EvtExpGainPctChanged() → GEV_BattlePhase_ExpGainPctChanged
    /// 【用途】战斗 HUD 常驻显示「破解效率 +20%」，以及等级信息面板实时读数。
    /// </summary>
    public class GE_BattlePhase_ExpGainPctChanged : FsBattleEvent
    {
        /// <summary>本次增量（千分制，带符号）。</summary>
        public int Change { get; set; }

        /// <summary>变化后的总值（千分制：200 = +20%）。</summary>
        public int ExpGainPct { get; set; }

        public override void Reset()
        {
            base.Reset();
            Change = 0;
            ExpGainPct = 0;
        }
    }

    /// <summary>
    /// 三选一刷新次数变化事件。
    /// 【触发时机】GlobalDynamicService.AddRefreshCount（刷新次数卡入账）/
    /// TryConsumeRefreshCount（玩家点击刷新按钮，扣减成功）。
    /// 【用途】UI 层可订阅以实时更新刷新按钮角标（当前直接读 GlobalDynamicService.GetRefreshCount 即可，
    /// 该事件预留给 HUD 常驻显示等场景）。
    /// </summary>
    public class GE_BattlePhase_RefreshCountChanged : FsBattleEvent
    {
        public int Change { get; set; }
        public int RefreshCount { get; set; }
        public int TotalRefreshConsumed { get; set; }
        public override void Reset()
        {
            base.Reset();
            Change = 0;
            RefreshCount = 0;
            TotalRefreshConsumed = 0;
        }
    }

    /// <summary>
    /// Property Modifier 应用后触发，用于显示属性提升特效 (PropertyBuffFx)
    /// 【触发时机】P10Ext.ApplyPropertyModifierConfig 应用属性修改后广播
    /// 【转发】FsBattleGame.EvtPropertyBuffFx() → GEV_BattlePhase_PropertyBuffFx
    /// 【数据】携带受影响的单位ID列表、修改器配置、来源元数据
    /// </summary>
    public class GE_BattlePhase_ApplyPMO : FsBattleEvent
    {
        public FsUnitPropertyModifyConfig Config;
        public List<int> ModifiedUnitIds;
        public string Key;
        public string Name;
        public string Desc;

        public override void Reset()
        {
            base.Reset();
            Config = default;
            ModifiedUnitIds = null;
            Key = null;
            Name = null;
            Desc = null;
        }
    }

    /// <summary>
    /// 任意单位获得/叠层/削减「属性类 Buff」后（tmpl_buff_property），或技能属性施加/重施/移除后
    /// 【触发时机】P10Buff_Property.OnAttach/OnRefresh/OnDeAttach 与技能属性链路（P10Ext 成对入口）真正改写属性之后
    /// 【转发】FsBattleGame.EvtAnyUnitGainPropertyBuff() → GEV_AnyUnitGainPropertyBuff
    /// 【数据】Modifiers[i].Value 是本次实际生效增量（带符号）：(Value + ExtraValuePct) * 层数变化，或计数器净值
    /// 【IsRemoval】true = 移除/到期导致的属性回归；表现层默认不显示（m_FlyPropertyBuffOnRemoval）
    /// </summary>
    public class GE_AnyUnitGainPropertyBuff : FsBattleEvent
    {
        public FsUnitLogic Owner { get; set; }
        public string BuffKey { get; set; }
        public string BuffUniqueId { get; set; }
        public FsUnitPropertyModify[] Modifiers { get; set; }
        public int Layer { get; set; }        // 变化后的层数 / 计数器值
        public bool IsRefresh { get; set; }   // false=首次获得/重施, true=叠层刷新
        public bool IsRemoval { get; set; }   // true=移除导致的属性回归（默认不飘）

        public override void Reset()
        {
            base.Reset();
            Owner = null;
            BuffKey = null;
            BuffUniqueId = null;
            Modifiers = null;
            Layer = 0;
            IsRefresh = false;
            IsRemoval = false;
        }
    }

    /// <summary>
    /// Loot [DMG] 应用后触发，用于显示全队伤/疗特效
    /// 【触发时机】P10Ext.ApplyP10BattleDMG 对友方全队应用 [DMG] 后广播
    /// 【转发】FsBattleGame.EvtLootDMG() → GEV_BattlePhase_LootDMG
    /// 【数据】携带受影响的友方单位 ID 列表 + 伤/疗标记（IsHeal=true 为回血）
    /// </summary>
    public class GE_BattlePhase_LootDMG : FsBattleEvent
    {
        public List<int> AffectedUnitIds;
        public bool IsHeal;

        // Adventure 使用 [DMG] 时可复用该事件输出结算条。
        // Loot 原调用不传 showResult，因此默认不会额外生成 ChatView 结果。
        public bool ShowResult;
        public int VarPct;
        public P10PropType PropType;
        public string ResultDesc;

        public override void Reset()
        {
            base.Reset();
            AffectedUnitIds = null;
            IsHeal = false;
            ShowResult = false;
            VarPct = 0;
            PropType = P10PropType.None;
            ResultDesc = null;
        }
    }

    /// <summary>
    /// P10Event 事件信息展示（逻辑层）
    /// 【触发时机】FsBattleWave_P10BattleEvent_BCUShowInfo_State.OnEnter 时广播
    /// 【转发】FsBattleGame.EvtP10EventShowInfo() → GEV_BattlePhase_P10EventShowInfo
    /// 【接收者】BattleCommonUI.OnP10EventShowInfo —— 按 Rarity / MechanismType 分派展示样式
    /// </summary>
    public class GE_BattlePhase_P10EventShowInfo : FsBattleEvent
    {
        public string EventTitle;
        public string EventDesc;
        public string EventIcon;
        public int Rarity;
        public P10BattleEventMechanismType MechanismType;

        public override void Reset()
        {
            base.Reset();
            EventTitle = null;
            EventDesc = null;
            EventIcon = null;
            Rarity = 0;
            MechanismType = default;
        }
    }

    /// <summary>
    /// TitleDisplay 标题展示事件（逻辑层）
    /// 【触发时机】FsBattleWave_TitleDisplay_State 的 BeforePopGameBlock 时广播
    /// 【转发】FsBattleGame.EvtTitleDisplay() → GEV_BattlePhase_TitleDisplay
    /// 【数据】携带 MapId、EventId、Rarity（稀有度）、EventTitle（事件标题）、EventIcon（事件图标）
    /// </summary>
    public class GE_BattlePhase_TitleDisplay : FsBattleEvent
    {
        public MapLevelID MapId { get; set; }
        public BattleWaveEventID EventId { get; set; }
        public BattleRarity Rarity { get; set; }
        public string EventTitle { get; set; }
        public string EventIcon { get; set; }
        public override void Reset()
        {
            base.Reset();
            MapId = new MapLevelID(0);
            EventId = new BattleWaveEventID(0);
            Rarity = BattleRarity.Common;
            EventTitle = null;
            EventIcon = null;
        }
    }

    /// <summary>
    /// TitleDisplay 关闭信号（逻辑层）
    /// 【触发时机】FsBattleWave_TitleDisplayClose_State 的 OnEnter 时广播
    /// 【转发】FsBattleGame.EvtTitleDisplayClose() → GEV_BattlePhase_TitleDisplayClose
    /// 【作用】通知 DlgTitleDisplayUI 播放关闭动画
    /// </summary>
    public class GE_BattlePhase_TitleDisplayClose : FsBattleEvent
    {
        public override void Reset()
        {
            base.Reset();
        }
    }

    #endregion


    ////////////////////////////////////////////////////////////////
    ////// 战斗网络相关事件 //////////////////////////
    ///////////////////////////////////////////////

    public class GEN_BattleNetEvent : FsBattleEvent
    {
        public override void Reset()
        {
            base.Reset();
        }
    }

    public class GEN_BattleNetEvent_ObtainItem : GEN_BattleNetEvent
    {
        public int battleType;
        // public List<int> levelIds;
        public List<(int itemId ,int itemCount )> items;
        public int bigMapId;
        // 战斗胜利界面必须等服务端确认结算成功后才能返回主城，
        // 否则任务完成 Push 和关卡记录可能落后于场景切换。
        public Action<bool> completion;
        public int selectedBossItemId;

        public override void Reset()
        {
            items?.Clear();
            items = null;
            completion = null;
            selectedBossItemId = 0;

            base.Reset();
        }
    }


    public class GEN_BattleNetEvent_RequestReward : GEN_BattleNetEvent
    {
        public int bigMapId;

        public override void Reset()
        {
            bigMapId = 0;
            base.Reset();
        }
    }

    public class GEN_BattleNetEvent_ChangeCopyLevel : GEN_BattleNetEvent
    {
        public int CopyId;
        public int BigLevelId;
        public int BigMapId;

        public override void Reset()
        {
            CopyId = 0;
            BigLevelId = 0;
            BigMapId = 0;
            base.Reset();
        }
    }
    
    public class GameEventSet
    {
        // 记录所有 Game Event的list
        public static List<Type> AnyUnitGameEventList = new List<Type>(){
            typeof(GE_AnyUnitFinishSkill),
            typeof(GE_AnyUnitEndCastSkill),
            typeof(GE_AnyUnitStartAttackAffect),
            typeof(GE_AnyUnitCauseDamageBeforeStepI),
            typeof(GE_AnyUnitHealBefore),
            typeof(GE_AnyUnitCauseDamageAfter),
            typeof(GE_AnyUnitHealAfter),
            typeof(GE_AnyUnitBeKilled),
            typeof(GE_BattlePhaseUnitDead),
            typeof(GE_BattlePhaseUnitRequestFinalSkill),
            typeof(GE_AnyUnitDealSingelDamageBefore),
            typeof(GE_AnyUnitCauseSingleDamageFinish),
         };

        // 记录所有 BattlePhase Game Event 的list
        public static List<Type> BattlePhaseGameEventList = new List<Type>(){
            typeof(GE_BattlePhase_FinishWave),
            typeof(GE_BattlePhase_WaveFunctionalStart),
            typeof(GE_BattlePhase_MoveTransit),
            typeof(GE_BattlePhase_FinishFight),
            typeof(GE_BattlePhase_FinalBattle),
            typeof(GE_BattlePhase_BattleEndInGame),
            typeof(GE_AnyUnitDisplayFinalSkill),
            typeof(GE_BattlePhase_EventResolve),
            typeof(GE_BattlePhase_DropItemCollect),
            typeof(GE_BattlePhase_BuffEvent),
            typeof(GE_BattlePhase_ClassUpgradeEvent),
            typeof(GE_BattlePhase_SkillEvent),
            typeof(GE_BattlePhase_ClassUpgradeResolve),
            typeof(GE_BattlePhase_JobUpgradeEvent),
            typeof(GE_BattlePhase_JobUpgradeResolve),
        };
    }


    /// <summary>
    /// BattleEventUIStatPage 逻辑事件 —— 在 Stat State 之前展示 UI 统计页面
    /// 【触发时机】FsBattleWave_BattleEventUIStatPage_State 的 BeforePopGameBlock 时广播
    /// 【转发】FsBattleGame.EvtBattleEventUIStatPage() → GEV_BattlePhase_BattleEventUIStatPage
    /// 【数据】携带 MapId、EventId、候选（skills/luck/tickets）以及本波多次三选一的轮次信息
    /// </summary>
    public class GE_BattlePhase_BattleEventUIStatPage : FsBattleEvent
    {
        public MapLevelID MapId { get; set; }
        public BattleWaveEventID EventId { get; set; }
        public FsP10BattleEventStatData StatData;
        /// <summary>本轮候选实际使用的品质；上锁事件中等于提前抽出的锁定品质。</summary>
        public BattleRarity UsedRarity;
        public BattleSkillSelectionItem[] skillSelectionItems;
        public int[] luckUpgrade;
        public int[] tickets;

        /// <summary>本波多次三选一的当前轮次（0 起；单次抉择恒为 0）</summary>
        public int RoundIndex;

        /// <summary>本波三选一总次数（= DRP10BattleEventStat.Count；&lt;= 1 表示没有多次抉择，UI 隐藏剩余次数）</summary>
        public int TotalCount = 1;

        /// <summary>本页是否支持「刷新重抽」（Stat 状态恒为 true）。</summary>
        public bool refreshSupported;
        /// <summary>本轮重抽前该页的剩余刷新次数（UI 徽章初值）；消耗后由下一轮 GE 覆盖。</summary>
        public int refreshRemainCount;
        /// <summary>刷新次数为 0 时按钮是否仍然显示（置灰）——P10BattleSetting.RefreshButtonShowWhenEmpty。</summary>
        public bool refreshShowWhenEmpty;

        /// <summary>把一场战斗当前真实的刷新池状态写进事件（各 State 弹窗前统一调用）。</summary>
        public void FillRefreshInfo(FsBattleLogic battle, bool supported)
        {
            var setting = battle != null && battle.P10DataService != null
                ? battle.P10DataService.GetBattleSetting()
                : null;

            // 总开关：P10BattleSetting.EnableRefresh=0 时整场不暴露刷新入口。
            // 即使本 State 覆盖了 SupportsRefresh=true，也要被总开关压掉，
            // 否则「关掉玩法」和「本页不支持」会给出不同的 UI（前者应完全消失）。
            bool globallyEnabled = setting == null || setting.EnableRefresh == 1;

            refreshSupported = supported && globallyEnabled;
            refreshRemainCount = battle != null && battle.GlobalDynamicService != null
                ? battle.GlobalDynamicService.GetRefreshCount()
                : 0;
            refreshShowWhenEmpty = setting != null && setting.RefreshButtonShowWhenEmpty == 1;
        }

        public override void Reset()
        {
            base.Reset();
            MapId = new MapLevelID(0);
            EventId = new BattleWaveEventID(0);
            StatData = null;
            UsedRarity = BattleRarity.Common;
            skillSelectionItems = null;
            luckUpgrade = null;
            tickets = null;
            RoundIndex = 0;
            TotalCount = 1;
            refreshSupported = false;
            refreshRemainCount = 0;
            refreshShowWhenEmpty = false;
        }
    }

    /// <summary>
    /// BattleEventUIComboPage 逻辑事件 —— P10BattleEvent_Combo 的两阶段页面
    /// 【触发时机】Combo_State（阶段 1）/ ComboProperty_State（阶段 2）的 BeforePopGameBlock 时广播
    /// 【转发】FsBattleGame.EvtBattleEventUIComboPage() → GEV_BattlePhase_BattleEventUIComboPage
    /// 【数据】
    ///   Phase = 1：Left / Right 两选项（类型 + 目标）、各自最终品质；
    ///   Phase = 2：SubOptions 三张具体卡 + 幸运档位（无奖券）。
    /// </summary>
    public class GE_BattlePhase_BattleEventUIComboPage : FsBattleEvent
    {
        public MapLevelID MapId { get; set; }
        public BattleWaveEventID EventId { get; set; }
        public FsP10BattleEventComboData ComboData;

        /// <summary>1 = 二选一（类型+目标）  2 = 三选一（具体卡）</summary>
        public int Phase;

        /// <summary>权重 roll 出的基础品质（整事件一次）</summary>
        public BattleRarity BaseRarity;

        // ---- Phase = 1 ----
        public FsComboPoolEntry Left;
        public FsComboPoolEntry Right;
        /// <summary>左侧最终品质 = max(BaseRarity, 左侧人数下限)</summary>
        public BattleRarity LeftRarity;
        /// <summary>右侧最终品质 = max(BaseRarity, 右侧人数下限)</summary>
        public BattleRarity RightRarity;

        // ---- Phase = 2 ----
        public BattleSkillSelectionItem[] SubOptions;
        public int[] LuckUpgradeLevels;
        /// <summary>
        /// 阶段 1 选中条目的 Type（11/12/21/22/31/32）。
        /// 阶段 2 页面据此选择对应的 DlgSkillBtn 变体（同 StatPage 的 SetSkillSlotVariantActive）。
        /// </summary>
        public int ComboType;
        /// <summary>阶段 1 选中侧的最终品质（阶段 2 的 3 张卡按此品质生成）</summary>
        public BattleRarity UsedRarity;

        /// <summary>本波重复轮次（Count &gt; 1 时 UI 显示剩余次数；否则隐藏）</summary>
        public int RoundIndex;
        public int TotalCount = 1;

        // ---- 阶段 2 三选一刷新（整场共享刷新次数池） ----
        public bool refreshSupported;
        public int refreshRemainCount;
        public bool refreshShowWhenEmpty;

        public override void Reset()
        {
            base.Reset();
            MapId = new MapLevelID(0);
            EventId = new BattleWaveEventID(0);
            ComboData = null;
            Phase = 0;
            BaseRarity = BattleRarity.Common;
            Left = null;
            Right = null;
            LeftRarity = BattleRarity.Common;
            RightRarity = BattleRarity.Common;
            SubOptions = null;
            LuckUpgradeLevels = null;
            ComboType = 0;
            UsedRarity = BattleRarity.Common;
            RoundIndex = 0;
            TotalCount = 1;
            refreshSupported = false;
            refreshRemainCount = 0;
            refreshShowWhenEmpty = false;
        }
    }

    /// <summary>
    /// BattleEventUIMiningPage 逻辑事件 —— 在 Mining State 弹出 DlgBattleEventUIMiningPage
    /// 【触发时机】FsBattleWave_P10BattleEvent_Mining_State 的 BeforePopGameBlock 时广播
    /// 【转发】FsBattleGame.EvtBattleEventUIMiningPage() → GEV_BattlePhase_BattleEventUIMiningPage
    /// 【数据】携带 MapId、EventId 和 FsP10BattleEventMiningData
    /// </summary>
    public class GE_BattlePhase_BattleEventUIMiningPage : FsBattleEvent
    {
        public MapLevelID MapId { get; set; }
        public BattleWaveEventID EventId { get; set; }
        public FsP10BattleEventMiningData MiningData;
        public List<bool> successList;
        public List<bool> critList;
        public int rarity;
        public List<int> itemIdList;
        public List<int> itemCountList;
        public float miningRate;
        public float miningLuckyBouncs;
        public float miningCritRate;
        public float mingingCritLuckyBouncs;
        public int miningMinCount;
        public override void Reset()
        {
            base.Reset();
            MapId = new MapLevelID(0);
            EventId = new BattleWaveEventID(0);
            MiningData = null;
            successList = null;
            critList = null;
            rarity = 0;
            itemIdList = null;
            itemCountList = null;
            miningRate = 0;
            miningLuckyBouncs = 0;
            miningCritRate = 0;
            mingingCritLuckyBouncs = 0;
            miningMinCount = 0;
        }
    }

    /// <summary>
    /// BattleEventUIScoutPage 逻辑事件 —— 携带 Scout 数据从 State 传递到 View
    /// 【触发时机】FsBattleWave_BattleEventUIScoutPage_State 的 BeforePopGameBlock 时广播
    /// 【转发】FsBattleGame.EvtBattleEventUIScoutPage() → GEV_BattlePhase_BattleEventUIScoutPage
    /// 【数据】携带 MapId、EventId 和 FsP10BattleEventScoutData
    /// </summary>
    public class GE_BattlePhase_BattleEventUIScoutPage : FsBattleEvent
    {
        public MapLevelID MapId { get; set; }
        public int EventId;
        public FsP10BattleEventScoutData ScoutData;
        public BattleSkillSelectionItem SkillReward;
        public int RandSeed;
        public int RoundIndex;
        public override void Reset()
        {
            base.Reset();
            MapId = new MapLevelID(0);
            EventId = 0;
            ScoutData = null;
            SkillReward = null;
            RandSeed = 0;
            RoundIndex = 0;
        }
    }

    /// <summary>
    /// BattleEventUIPactPage 逻辑事件 —— 携带 Pact 数据从 State 传递到 View
    /// 【触发时机】FsBattleWave_BattleEventUIPactPage_State 的 BeforePopGameBlock 时广播
    /// 【转发】FsBattleGame.EvtBattleEventUIPactPage() → GEV_BattlePhase_BattleEventUIPactPage
    /// 【数据】携带 MapId、EventId 和 FsP10BattleEventPactData
    /// </summary>
    public class GE_BattlePhase_BattleEventUIPactPage : FsBattleEvent
    {
        public MapLevelID MapId { get; set; }
        public int EventId;
        public FsP10BattleEventPactData PactData;
        public override void Reset()
        {
            base.Reset();
            MapId = new MapLevelID(0);
            EventId = 0;
            PactData = null;
        }
    }

    /// <summary>
    /// DisplayRarity ShowKey event (logic layer)
    /// </summary>
    public class GE_BattlePhase_DisplayRarity_ShowKey : FsBattleEvent
    {
        public P10BattleEventMechanismType MechanismType { get; set; }
        public BattleRarity Rarity { get; set; }
        public BattleWaveEventID EventIndex { get; set; }

        public override void Reset()
        {
            base.Reset();
            MechanismType = P10BattleEventMechanismType.None;
            Rarity = BattleRarity.Common;
            EventIndex = new BattleWaveEventID(0);
        }
    }

    /// <summary>
    /// DisplayRarity RarityDisplay event (logic layer)
    /// </summary>
    public class GE_BattlePhase_DisplayRarity_RarityDisplay : FsBattleEvent
    {
        public BattleRarity Rarity { get; set; }

        public override void Reset()
        {
            base.Reset();
            Rarity = BattleRarity.Common;
        }
    }

    /// <summary>
    /// DisplayRarity Turntable event (logic layer)
    /// </summary>
    public class GE_BattlePhase_DisplayRarity_Turntable : FsBattleEvent
    {
        public P10BattleEventMechanismType MechanismType { get; set; }
        public BattleRarity Rarity { get; set; }
        public BattleWaveEventID EventIndex { get; set; }
        /// <summary>事件组 Id（P10BattleEvent.Id），转盘据此查同稀有度事件名。</summary>
        public int EventGroupId { get; set; }
        /// <summary>本次抽取的作用域（0=不控制 1=主线 2=大世界地图）。</summary>
        public P10EventScope EventScope { get; set; }

        public override void Reset()
        {
            base.Reset();
            MechanismType = P10BattleEventMechanismType.None;
            Rarity = BattleRarity.Common;
            EventIndex = new BattleWaveEventID(0);
            EventGroupId = 0;
            EventScope = P10EventScope.Any;
        }
    }

    /// <summary>
    /// DisplayRarity Confirm event (logic layer)
    /// </summary>
    public class GE_BattlePhase_DisplayRarity_Confirm : FsBattleEvent
    {
        public P10BattleEventMechanismType MechanismType { get; set; }
        public BattleRarity Rarity { get; set; }

        public override void Reset()
        {
            base.Reset();
            MechanismType = P10BattleEventMechanismType.None;
            Rarity = BattleRarity.Common;
        }
    }
}
