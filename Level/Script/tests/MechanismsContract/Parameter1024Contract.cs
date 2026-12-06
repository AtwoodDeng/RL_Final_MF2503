using System;
using System.Linq;
using FrameSyncBattle;
using P10Battle.Harness.Mechanisms;

static partial class Program
{
    // Arrange synthetic state; the assertions call the real compiled Core readers.
    // This does not validate Buff application, damage settlement, or a real episode.
    sealed class ParameterUnit : FsUnitLogic
    {
        public ParameterBuffs FixtureBuffs { get; }
        public ParameterUnit() { FixtureBuffs = new ParameterBuffs(this); BuffHandler = FixtureBuffs; }
    }
    sealed class ParameterBuffs : BuffHandler
    {
        public ParameterBuffs(FsUnitLogic owner) : base(owner) { }
        public void Append(string key, int layers) => BuffList.Add(new BuffBase { Id = key, Count = layers });
    }

    static void RunParameter1024Contract()
    {
        var parameter = FsBattleUnityParamType.TargetBadEffectKindCountGE2;
        Check((int)parameter == 1024, "Current Core parameter id is 1024");
        var graph = new MechanismGraphBuilder();
        new MechanismConfigReader(graph).Parse("[DMO]{3#360|3#1#1024#240#0}", "blueFixture");
        var node = graph.Graph.Nodes.Single(n => n.Kind == "ParameterRef");
        Check(node.Categories["parameterRead"] == "TargetBadEffectKindCountGE2" &&
              node.Categories["parameterOutputUnit"] == "boolean" &&
              node.Values["parameter.threshold.count"] == 2 && node.Values["zeroOutsideDamage"] == 0,
              "1024 converts to a contextual boolean kind-count threshold of two");
        Check(graph.Issues.Count == 0, "Current blue DMO converts without a parameter diagnostic");

        var service = new FsBattleDataService();
        var battle = new FsBattleLogic();
        typeof(FsBattleLogic).GetProperty("DataService").SetValue(battle, service);
        var target = new ParameterUnit();
        void Verify(FsUnitLogic unit, int expected, string caseName)
        {
            Check(P10Ext.GetUnitParamDefault(parameter, battle, null, unit, null, null) == expected,
                  "1024 default reader: " + caseName);
            Check(P10Ext.GetUnitParamDmg(parameter, battle, null, unit, null, null) == expected,
                  "1024 damage reader: " + caseName);
        }
        void Add(string key, BuffFlagTags tags, int layers)
        {
            service.RecordBuffData(new BuffData { Id = key, FlagTags = tags });
            target.FixtureBuffs.Append(key, layers);
        }
        Verify(null, 0, "null target");
        Verify(target, 0, "zero kinds");
        Add("BUF_blue_A", BuffFlagTags.IsBad, 20);
        Verify(target, 0, "twenty layers still one kind");
        Add("BUF_blue_A_pow", BuffFlagTags.IsBad, 3);
        Verify(target, 0, "normal and enhanced share one kind");
        Add("test_good", BuffFlagTags.IsGood, 1);
        Verify(target, 0, "positive effect excluded");
        Add("BUF_nurse_wither", BuffFlagTags.IsBad, 1);
        Verify(target, 1, "second distinct negative kind reaches threshold");
        Check(target.GetBadEffectKindCount(battle) == 2 && target.FixtureBuffs.GetBuffCount() == 4,
              "Reading parameter does not remove or merge arranged buff instances");
    }
}
