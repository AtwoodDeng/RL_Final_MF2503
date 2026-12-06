using Game.Hotfix;

namespace FrameSyncBattle
{
    public interface IP10DataCfgProvide
    {
        public DRP10BattleUnit[] GetUnits();
        public DRP10BattleSkill[] GetSkills();
        public DRP10BattleBuff[] GetBuffs();
        public DRP10BattleMissile[] GetMissiles();
        public DRP10BattleMover[] GetMovers();
        public DRP10BattleSkillSelection[] GetSkillSelections();
        public DRP10BattleSetting[] GetBattleSettings();
        public DRP10BattleText[] GetBattleText();

        public DRP10BattleTrigger[] GetTriggers();
        public DRP10BattleAdventure[] GetAdventures();
        public DRP10BattleExp[] GetBattleExps();
        public DRP10BattleHeroPropertyFilter[] GetHeroPropertyFilters();
        public DRP10BattlePropertySelection[] GetPropertySelections();
        public DRP10BattleClassSelection[] GetClassSelections();
        public DRP10BattleJobSelection[] GetJobSelections();
        public DRP10BattleMiningReward[] GetMiningRewards();
        public DRP10BattleSkillParameter[] GetSkillParameters();
        public DRHeroStarSkill[] GetHeroStarSkills();

        public DRP10BattleEventFight[] GetBattleEventFights();
        public DRP10BattleEventLoot[] GetBattleEventLoots();
        public DRP10BattleEventPact[] GetBattleEventPacts();
        public DRP10BattleEventScout[] GetBattleEventScouts();
        public DRP10BattleEventStat[] GetBattleEventStats();
        public DRP10BattleEventAdventure[] GetBattleEventAdventures();
        public DRP10BattleEventMining[] GetBattleEventMinings();
        public DRP10BattleEventCombo[] GetBattleEventCombos();

    }
    
    public class P10DataCfgProvide : IP10DataCfgProvide
    {
        public DRP10BattleUnit[] Units;
        public DRP10BattleSkill[] Skillss;
        public DRP10BattleBuff[] Buffs;
        public DRP10BattleMissile[] Missiless;
        public DRP10BattleMover[] Movers;
        public DRP10BattleSkillSelection[] skillSelections;
        public DRP10BattleSetting[] battleSettings;
        // 触发器
        public DRP10BattleTrigger[] triggers;
        public DRP10BattleText[] battleText;
        public DRP10BattleAdventure[] adventures;
        public DRP10BattleExp[] battleExps;
        public DRP10BattleHeroPropertyFilter[] heroPropertyFilters;
        public DRP10BattlePropertySelection[] propertySelections;
        public DRP10BattleClassSelection[] classSelections;
        public DRP10BattleJobSelection[] jobSelections;
        public DRP10BattleMiningReward[] miningRewards;
        public DRP10BattleSkillParameter[] skillParameters;
        public DRHeroStarSkill[] heroStarSkills;

        public DRP10BattleEventFight[] battleEventFights;
        public DRP10BattleEventLoot[] battleEventLoots;
        public DRP10BattleEventPact[] battleEventPacts;
        public DRP10BattleEventScout[] battleEventScouts;
        public DRP10BattleEventStat[] battleEventStats;
        public DRP10BattleEventAdventure[] battleEventAdventures;
        public DRP10BattleEventMining[] battleEventMinings;
        public DRP10BattleEventCombo[] battleEventCombos;

        public DRP10BattleUnit[] GetUnits()
        {
            return Units;
        }
        public DRP10BattleSkill[] GetSkills()
        {
            return Skillss;
        }
        public DRP10BattleBuff[] GetBuffs()
        {
            return Buffs;
        }
        public DRP10BattleMissile[] GetMissiles()
        {
            return Missiless;
        }

        public DRP10BattleMover[] GetMovers()
        {
            return Movers;
        }
        public DRP10BattleSkillSelection[] GetSkillSelections()
        {
            return skillSelections;
        }
        public DRP10BattleSetting[] GetBattleSettings()
        {
            return battleSettings;
        }
        // 触发器
        public DRP10BattleTrigger[] GetTriggers()
        {
            return triggers;
        }
        public DRP10BattleText[] GetBattleText()
        {
            return battleText;
        }
        public DRP10BattleAdventure[] GetAdventures()
        {
            return adventures;
        }
        public DRP10BattleExp[] GetBattleExps()
        {
            return battleExps;
        }
        public DRP10BattleHeroPropertyFilter[] GetHeroPropertyFilters()
        {
            return heroPropertyFilters;
        }
        public DRP10BattlePropertySelection[] GetPropertySelections()
        {
            return propertySelections;
        }
        public DRP10BattleClassSelection[] GetClassSelections()
        {
            return classSelections;
        }
        public DRP10BattleJobSelection[] GetJobSelections()
        {
            return jobSelections;
        }
        public DRP10BattleMiningReward[] GetMiningRewards()
        {
            return miningRewards;
        }
        public DRP10BattleSkillParameter[] GetSkillParameters()
        {
            return skillParameters;
        }
        public DRHeroStarSkill[] GetHeroStarSkills()
        {
            return heroStarSkills;
        }

        public DRP10BattleEventFight[] GetBattleEventFights()
        {
            return battleEventFights;
        }
        public DRP10BattleEventLoot[] GetBattleEventLoots()
        {
            return battleEventLoots;
        }
        public DRP10BattleEventPact[] GetBattleEventPacts()
        {
            return battleEventPacts;
        }
        public DRP10BattleEventScout[] GetBattleEventScouts()
        {
            return battleEventScouts;
        }
        public DRP10BattleEventStat[] GetBattleEventStats()
        {
            return battleEventStats;
        }
        public DRP10BattleEventAdventure[] GetBattleEventAdventures()
        {
            return battleEventAdventures;
        }
        public DRP10BattleEventMining[] GetBattleEventMinings()
        {
            return battleEventMinings;
        }
        public DRP10BattleEventCombo[] GetBattleEventCombos()
        {
            return battleEventCombos;
        }
    }

    public class P10DataCfgProvideEditor : IP10DataCfgProvide
    {
        private DRP10BattleUnit[] Units;
        private DRP10BattleSkill[] Skillss;
        private DRP10BattleBuff[] Buffs;
        private DRP10BattleMissile[] Missiless;
        public DRP10BattleMover[] Movers;
        public DRP10BattleSkillSelection[] skillSelections;
        public DRP10BattleSetting[] battleSettings;
        public DRP10BattleText[] battleText;
        // 触发器
        public DRP10BattleTrigger[] triggers;
        public DRP10BattleAdventure[] adventures;
        public DRP10BattleExp[] battleExps;
        public DRP10BattleHeroPropertyFilter[] heroPropertyFilters;
        public DRP10BattlePropertySelection[] propertySelections;
        public DRP10BattleClassSelection[] classSelections;
        public DRP10BattleJobSelection[] jobSelections;
        public DRP10BattleMiningReward[] miningRewards;
        public DRP10BattleSkillParameter[] skillParameters;
        public DRHeroStarSkill[] heroStarSkills;

        public DRP10BattleEventFight[] battleEventFights;
        public DRP10BattleEventLoot[] battleEventLoots;
        public DRP10BattleEventPact[] battleEventPacts;
        public DRP10BattleEventScout[] battleEventScouts;
        public DRP10BattleEventStat[] battleEventStats;
        public DRP10BattleEventAdventure[] battleEventAdventures;
        public DRP10BattleEventMining[] battleEventMinings;
        public DRP10BattleEventCombo[] battleEventCombos;

        public P10DataCfgProvideEditor()
        {
#if UNITY_EDITOR
            Units = P10TestBattleUtils.CreateDataTable<DRP10BattleUnit>().GetAllDataRows();
            Skillss = P10TestBattleUtils.CreateDataTable<DRP10BattleSkill>().GetAllDataRows();
            Buffs = P10TestBattleUtils.CreateDataTable<DRP10BattleBuff>().GetAllDataRows();
            Missiless = P10TestBattleUtils.CreateDataTable<DRP10BattleMissile>().GetAllDataRows();
            Movers = P10TestBattleUtils.CreateDataTable<DRP10BattleMover>().GetAllDataRows();
            skillSelections = P10TestBattleUtils.CreateDataTable<DRP10BattleSkillSelection>().GetAllDataRows();
            battleText = P10TestBattleUtils.CreateDataTable<DRP10BattleText>().GetAllDataRows();
            battleSettings = P10TestBattleUtils.CreateDataTable<DRP10BattleSetting>().GetAllDataRows();
            triggers = P10TestBattleUtils.CreateDataTable<DRP10BattleTrigger>().GetAllDataRows();
            adventures = P10TestBattleUtils.CreateDataTable<DRP10BattleAdventure>().GetAllDataRows();
            battleExps = P10TestBattleUtils.CreateDataTable<DRP10BattleExp>().GetAllDataRows();
            heroPropertyFilters = P10TestBattleUtils.CreateDataTable<DRP10BattleHeroPropertyFilter>().GetAllDataRows();
            propertySelections = P10TestBattleUtils.CreateDataTable<DRP10BattlePropertySelection>().GetAllDataRows();
            classSelections = P10TestBattleUtils.CreateDataTable<DRP10BattleClassSelection>().GetAllDataRows();
            jobSelections = P10TestBattleUtils.CreateDataTable<DRP10BattleJobSelection>().GetAllDataRows();
            miningRewards = P10TestBattleUtils.CreateDataTable<DRP10BattleMiningReward>().GetAllDataRows();
            skillParameters = P10TestBattleUtils.CreateDataTable<DRP10BattleSkillParameter>().GetAllDataRows();
            heroStarSkills = P10TestBattleUtils.CreateDataTable<DRHeroStarSkill>().GetAllDataRows();
            battleEventFights = P10TestBattleUtils.CreateDataTable<DRP10BattleEventFight>().GetAllDataRows();
            battleEventLoots = P10TestBattleUtils.CreateDataTable<DRP10BattleEventLoot>().GetAllDataRows();
            battleEventPacts = P10TestBattleUtils.CreateDataTable<DRP10BattleEventPact>().GetAllDataRows();
            battleEventScouts = P10TestBattleUtils.CreateDataTable<DRP10BattleEventScout>().GetAllDataRows();
            battleEventStats = P10TestBattleUtils.CreateDataTable<DRP10BattleEventStat>().GetAllDataRows();
            battleEventAdventures = P10TestBattleUtils.CreateDataTable<DRP10BattleEventAdventure>().GetAllDataRows();
            battleEventMinings = P10TestBattleUtils.CreateDataTable<DRP10BattleEventMining>().GetAllDataRows();
            battleEventCombos = P10TestBattleUtils.CreateDataTable<DRP10BattleEventCombo>().GetAllDataRows();
#endif
        }

        public DRP10BattleUnit[] GetUnits()
        {
            return Units;
        }
        public DRP10BattleSkill[] GetSkills()
        {
            return Skillss;
        }
        public DRP10BattleBuff[] GetBuffs()
        {
            return Buffs;
        }
        public DRP10BattleMissile[] GetMissiles()
        {
            return Missiless;
        }

        public DRP10BattleMover[] GetMovers()
        {
            return Movers;
        }
        public DRP10BattleSkillSelection[] GetSkillSelections()
        {
            return skillSelections;
        }
        public DRP10BattleText[] GetBattleText()
        {
            return battleText;
        }
        public DRP10BattleSetting[] GetBattleSettings()
        {
            return battleSettings;
        }
        // 触发器
        public DRP10BattleTrigger[] GetTriggers()
        {
            return triggers;
        }
        public DRP10BattleAdventure[] GetAdventures()
        {
            return adventures;
        }
        public DRP10BattleExp[] GetBattleExps()
        {
            return battleExps;
        }
        public DRP10BattleHeroPropertyFilter[] GetHeroPropertyFilters()
        {
            return heroPropertyFilters;
        }
        public DRP10BattlePropertySelection[] GetPropertySelections()
        {
            return propertySelections;
        }
        public DRP10BattleClassSelection[] GetClassSelections()
        {
            return classSelections;
        }
        public DRP10BattleJobSelection[] GetJobSelections()
        {
            return jobSelections;
        }
        public DRP10BattleMiningReward[] GetMiningRewards()
        {
            return miningRewards;
        }
        public DRP10BattleSkillParameter[] GetSkillParameters()
        {
            return skillParameters;
        }
        public DRHeroStarSkill[] GetHeroStarSkills()
        {
            return heroStarSkills;
        }

        public DRP10BattleEventFight[] GetBattleEventFights()
        {
            return battleEventFights;
        }
        public DRP10BattleEventLoot[] GetBattleEventLoots()
        {
            return battleEventLoots;
        }
        public DRP10BattleEventPact[] GetBattleEventPacts()
        {
            return battleEventPacts;
        }
        public DRP10BattleEventScout[] GetBattleEventScouts()
        {
            return battleEventScouts;
        }
        public DRP10BattleEventStat[] GetBattleEventStats()
        {
            return battleEventStats;
        }
        public DRP10BattleEventAdventure[] GetBattleEventAdventures()
        {
            return battleEventAdventures;
        }
        public DRP10BattleEventMining[] GetBattleEventMinings()
        {
            return battleEventMinings;
        }
        public DRP10BattleEventCombo[] GetBattleEventCombos()
        {
            return battleEventCombos;
        }
    }
}