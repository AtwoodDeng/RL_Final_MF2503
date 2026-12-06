using System;
using System.Linq;
using System.Text.Json;
using FrameSyncBattle;
using P10Battle.Harness.Mechanisms;
using UnityEngine;

static class ExecutionContract
{
    public static int Run()
    {
        int checks = 0;
        void Check(bool ok, string name) { if (!ok) throw new Exception(name); checks++; }
        string Wire(object data) => JsonSerializer.Serialize(data, new JsonSerializerOptions { IncludeFields = true });
        var service = new FsBattleDataService();
        service.RecordSkillData(new P10SkillAnimatonData { Key = "active", StartTime = .15f,
            AffectNodeConfigs = "sn_delay#0.25|sn_missile#main_asset|sn_missile_eject#secondary_asset|sn_missile_fx#main_asset|sn_anim#attack#true#9" });
        var skill = new FsBattleSkillParameterData_DefaultSkill { Key = "active", MissileKey = "main_asset", MissileKeySec = "secondary_asset",
            BulletData = new FsBattleSkillParameterData_DefaultSkill.BulletInfo { Count = 3 },
            BulletDataSec = new FsBattleSkillParameterData_DefaultSkill.BulletInfo { Count = 5 } };
        var graph = new MechanismGraphBuilder(); int main = graph.Node("FixtureEffect", "main"), sec = graph.Node("FixtureEffect", "sec");
        var missile = new P10MissileData { AttackFlySpeed = 10, AttackFlyArc = .2f, AttackOffsetX = 2, AttackModel = "visual_asset" };
        var execution = new MechanismExecutionBuilder(graph, service, _ => missile, null);
        int root = execution.Build(skill, main, sec, "execution");
        var steps = graph.Graph.Nodes.Select((n, i) => (n, i)).Where(x => x.n.Kind == "ExecutionStep").ToArray();
        Check(graph.Issues.Count == 0 && steps.Length == 5, "All five execution steps preserved");
        Check(steps[0].n.Values["delaySeconds"] == .25 && steps[0].n.Values["attackSpeedScaled"] == 1, "Delay unit and time scale");
        Check(steps[1].n.Values["shotsPerTarget"] == 3 && steps[1].n.Values["waitForImpact"] == 0, "Parallel fire count");
        Check(steps[2].n.Values["shotsPerTarget"] == 1 && steps[2].n.Values["waitForImpact"] == 1, "Eject ignores configured count and waits");
        Check(graph.Graph.Edges.Any(e => e.Source == steps[2].i && e.Target == sec && e.Kind == "impactEffect"), "Secondary effect binding");
        Check(!graph.Graph.Edges.Any(e => e.Source == steps[3].i && e.Kind == "impactEffect"), "Visual missile never settles");
        Check(steps[4].n.Values["delaySeconds"] == 0, "Outer Core parser ignores sn_anim suffix");
        var coreAnim = new P10SENode_PlayAnim(); coreAnim.InitP10NodeConfig(null, "sn_anim", "attack");
        Check(coreAnim.DelayTime == steps[4].n.Values["delaySeconds"], "Direct Core animation parse comparison");
        var coreDelay = new P10SENode_Delay(); coreDelay.InitP10NodeConfig(null, "sn_delay", "0.25");
        Check(coreDelay.DelayTime == steps[0].n.Values["delaySeconds"], "Direct Core delay parse comparison");
        var flight = new FsMissileLogic(); flight.SetBase(10, .2f, 0).AimTarget(Vector3.zero, new Vector3(3, 0, 4));
        Check(Math.Abs(flight.ReachTime - .5) < .000001, "Independent 3-4-5 distance/speed flight oracle");
        flight.SetBase(0, 0, 0).AimTarget(Vector3.zero, new Vector3(3, 0, 4));
        Check(flight.ReachTime == 0 && steps[1].n.Values["instantWhenSpeedNonpositive"] == 1, "Instant flight boundary");
        Check(graph.Graph.Edges.Count(e => e.Kind == "nextExecution") == 4, "Ordered sequence edges");
        Check(!Wire(graph.Graph.Nodes).Contains("asset") && !Wire(graph.Graph.Nodes).Contains("active"), "No art or skill identity features");

        var refs = new MechanismGraphBuilder(); var builder = new MechanismDefinitionBuilder(refs, service);
        var low = new FsSkillParameterData_Property { Key = "low", propertyModifyConfig = FsUnitPropertyModifyConfig.Parse("[PMO]{1#1#100}") };
        var high = new FsSkillParameterData_Property { Key = "high", propertyModifyConfig = FsUnitPropertyModifyConfig.Parse("[PMO]{1#1#300}") };
        service.AddSkillParameterData(low); service.AddSkillParameterData(high);
        service.RecordGroupKeyFirstSkill("group", "low"); service.RecordHeroStarGroupSkill("group", 1011001, 2, "high");
        int lowRoot = builder.ForOwner(1011001, 0).Resolve("skillGroup", "group", "lowOwner");
        int highRoot = builder.ForOwner(1011001, 2).Resolve("skillGroup", "group", "highOwner");
        Check(lowRoot != highRoot && refs.Issues.Count == 0, "Owner group contexts isolated and bound");
        Check(refs.Graph.Edges.Count(e => e.Kind == "resolvedGroupSkill") == 2 && !refs.Graph.Edges.Any(e => e.Kind == "groupVariant"), "Bound groups contain only selected variant");
        Check(refs.Graph.Nodes.Any(n => n.Values.TryGetValue("operandPerMille", out var v) && v == 300), "Star variant changes actual mechanics");

        service.RecordBuffData(new P10BuffData { Id = "stun", TemplateKey = P10Buff_Stun.TemplateId,
            BuffCoverType = BuffCoverType.UseOld, CountCoverType = BuffCountCoverType.UseOld, RemainTimeCoverType = BuffTimeCoverType.UseRemain });
        int stun = builder.Resolve("buff", "stun", "stun");
        Check(refs.Graph.Nodes[stun].Values["disable.Stun"] == 1 && refs.Issues.Count == 0, "Stun is independent state flag");
        service.RecordBuffData(new P10BuffDataLighting { Id = "lighting", TemplateKey = P10Buff_Lighting.TemplateId,
            BuffCoverType = BuffCoverType.UseOld, CountCoverType = BuffCountCoverType.UseOld, RemainTimeCoverType = BuffTimeCoverType.UseRemain });
        int marker = builder.Resolve("buff", "lighting", "marker");
        Check(refs.Graph.Nodes[marker].Categories["buffHandler"] == "Marker", "Lighting marker not fake damage");
        var trigger = new TriggerConditionData { TriggerSkillFilter = TriggerSkillFilter.IsGhostAttack };
        int condition = builder.Config.Condition(trigger, "ghost predicate");
        int label = builder.Resolve("skillLabel", "ghost_atk", "label");
        Check(refs.Graph.Edges.Any(e => e.Source == condition && e.Target == label && e.Kind == "skillPredicateRef"), "Identity predicate resolves shared label relation");
        Check(!Wire(refs.Graph.Nodes).Contains("ghost_atk"), "Label spelling is audit-only");
        trigger.TriggerTypeSpecialCondition = TriggerTypeSpecialCondition.Damage_FromNurseInfection;
        int infection = builder.Config.Condition(trigger, "infection");
        Check(refs.Graph.Nodes[infection].Categories["triggerSpecial"] == "DamageSourceTagEquals", "Source tag predicate is generic");

        var formulas = new MechanismGraphBuilder(); var reader = new MechanismConfigReader(formulas);
        var cases = new[] {
            (ParameterCalculationType.UseA, -3, 7, 2, 3, 7),
            (ParameterCalculationType.Multiply, -3, 7, 2, 3, -19),
            (ParameterCalculationType.Exp, 2, 1500, 2, 3, 4500),
            (ParameterCalculationType.MultiplyOT, -3, 500, 2, 3, 0),
            (ParameterCalculationType.MultiplyAC, -3, 7, 2, 3, 21),
            (ParameterCalculationType.MultiplyCounter, -3, 7, 2, 3, -57) };
        foreach (var c in cases)
        {
            int node = reader.Formula(c.Item1, FsBattleUnityParamType.Zero, c.Item3, c.Item4, "formula");
            Check(P10Ext.GetParamCalculation(c.Item1, c.Item2, c.Item3, c.Item4, c.Item5) == c.Item6 &&
                formulas.Graph.Nodes[node].Values["coefficientA"] == c.Item3, "Core formula oracle " + c.Item1);
        }
        Check(P10Ext.GetParamCalculation(ParameterCalculationType.MultiplyAC, 8, 7, 2) == 0, "Absent counter defaults zero");
        int hp = MechanismParameterBuilder.Build(formulas, FsBattleUnityParamType.TargetHealthPercent, null, "HP");
        Check(formulas.Graph.Nodes[hp].Categories["parameterOutputUnit"] == "HP", "Misnamed HealthPercent is absolute HP");
        int enemy = MechanismParameterBuilder.Build(formulas, FsBattleUnityParamType.IsEnemy01, null, "enemy");
        Check(formulas.Graph.Nodes[enemy].Values["parameter.valueWhenEnemy.boolean"] == 0, "Preserve Core inverted enemy branch");
        int atk = MechanismParameterBuilder.Build(formulas, FsBattleUnityParamType.SourceAttackSpeed, null, "atk");
        Check(formulas.Graph.Nodes[atk].Values["zeroOutsideDamage"] == 1 &&
            P10Ext.GetUnitParamDefault(FsBattleUnityParamType.SourceAttackSpeed, null, null, null, null, null) == 0, "Context-dependent zero fallback");
        int th = MechanismParameterBuilder.Build(formulas, FsBattleUnityParamType.SourceMagicIncPctGreaterThan40, null, "threshold");
        Check(formulas.Graph.Nodes[th].Values["parameter.threshold.per_mille"] == 400 && formulas.Graph.Nodes[th].Values["parameter.includeDamageExtras.boolean"] == 1, "Magic threshold includes damage extras");
        var registry = JsonSerializer.SerializeToElement(formulas.Registry.Export());
        Check(!registry.GetProperty("numericFields").GetProperty("parameter.threshold.per_mille").GetProperty("required").GetBoolean(), "Variant numeric fields remain optional");
        return checks;
    }
}
