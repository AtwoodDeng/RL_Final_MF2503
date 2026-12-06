using System;
using System.Collections.Generic;
using System.Globalization;
using FrameSyncBattle;

namespace P10Battle.Harness.Mechanisms
{
    // Static execution plan only: never instantiate effect nodes or fire missiles.
    public sealed class MechanismExecutionBuilder
    {
        private readonly MechanismGraphBuilder b;
        private readonly FsBattleDataService data;
        private readonly Func<string, P10MissileData> missile;
        private readonly Func<string, P10MoverData> mover;
        public MechanismExecutionBuilder(MechanismGraphBuilder builder, FsBattleDataService service,
            Func<string, P10MissileData> missileLookup, Func<string, P10MoverData> moverLookup)
        { b = builder; data = service; missile = missileLookup; mover = moverLookup; }

        public int Build(FsBattleSkillParameterData_DefaultSkill skill, int? main, int? secondary, string path)
        {
            var animation = data.GetSkillData(skill.Key, true);
            if (animation == null && !string.IsNullOrEmpty(skill.GroupKey))
                animation = data.GetSkillDataByGroup(skill.GroupKey, true) ?? data.GetSkillData(skill.GroupKey, true);
            if (!(animation is P10SkillAnimatonData plan))
                throw new MechanismException("MissingExecutionPlan", path, "P10Skill animation lookup did not resolve");
            int root = b.Node("SkillExecution", path);
            b.Number(root, "startSeconds", plan.StartTime, "P10Skill.OnFlowStateFrame/SkillData.StartTime", "seconds");
            b.EnumValue(root, "castType", plan.CastType, "P10SkillAnimatonData.CastType");
            b.Number(root, "maxNodesPerFrame", 1, "P10Skill.ProcessNodes", "count", "identity");
            b.Number(root, "skipEndWhenPositionedMelee", 1, "P10Skill.GetStateNodes", "boolean", "identity");
            Phase(plan.StartEffectNodeConfigs, "startSequence");
            Phase(plan.AffectNodeConfigs, "affectSequence");
            Phase(plan.EndEffectNodeConfigs, "endSequence");
            return root;

            void Phase(string config, string relation)
            {
                int previous = -1, ordinal = 0;
                foreach (string row in P10ConfigUtils.Split2ConfigArray(config))
                {
                    int order = ordinal++;
                    b.Try(path + "." + relation + "[" + order + "]", () => {
                        // Core passes pair[1] to Init, not the rest of the row.
                        // Preserve that behavior even for legacy surplus fields.
                        var fields = P10ConfigUtils.Split2ConfigProperty(row);
                        if (fields.Length < 2 || fields[0].Length == 0)
                            throw new MechanismException("MalformedConfig", path, "Effect node requires kind#config");
                        int node = Node(fields[0], fields[1], skill, main, secondary, path + "." + relation + "[" + order + "]");
                        b.Edge(root, node, relation, order);
                        if (previous >= 0) b.Edge(previous, node, "nextExecution");
                        previous = node;
                    });
                }
            }
        }
        private int Node(string kind, string config, FsBattleSkillParameterData_DefaultSkill skill, int? main, int? secondary, string path)
        {
            int n = b.Node("ExecutionStep", path);
            b.Category(n, "executionKind", kind, new[] { "sn_delay", "sn_anim", "sn_move", "sn_missile", "sn_missile_eject", "sn_missile_fx", "sn_effect_skeleton", "sn_effect_world" }, "P10Skill effect node dispatch");
            if (kind == "sn_delay" || kind == "sn_anim")
            {
                // In the current outer parser sn_anim receives only the animation
                // name: Loop/Delay suffixes are discarded by P10Skill.OnInit.
                b.Number(n, "delaySeconds", kind == "sn_delay" ? Float(config, path) : 0, "P10SENode_Delay/P10SENode_PlayAnim.Frame", "seconds");
                b.Number(n, "attackSpeedScaled", 1, "P10SENode_Delay/P10SENode_PlayAnim.Frame", "boolean", "identity");
                return n;
            }
            if (kind == "sn_effect_skeleton" || kind == "sn_effect_world") return n;
            if (kind == "sn_move")
            {
                var cfg = Lookup(mover, config, path);
                b.Number(n, "movePriority", cfg.Priority, "P10MoverData.Priority", "priority");
                b.Number(n, "delaySeconds", cfg.Delay, "P10MoverData.Delay", "seconds");
                b.Number(n, "moveSpeed", cfg.Speed, "P10MoverData.Speed", "world_units_per_second");
                b.Number(n, "moveMinSpeed", cfg.MinSpeed, "P10MoverData.MinSpeed", "world_units_per_second");
                b.Number(n, "moveMinSeconds", cfg.MinTime, "P10MoverData.MinTime", "seconds");
                b.Number(n, "moveMaxSeconds", cfg.MaxTime, "P10MoverData.MaxTime", "seconds");
                b.Number(n, "moveReach", cfg.Reach, "P10MoverData.Reach", "world_units");
                b.Number(n, "moveBack", cfg.IsBackMover ? 1 : 0, "P10MoverData.IsBackMover", "boolean", "identity");
                b.Number(n, "moveCollider", cfg.IsCollider ? 1 : 0, "P10MoverData.IsCollider", "boolean", "identity");
                b.Number(n, "skipForwardWhenPositionedMelee", cfg.IsBackMover ? 0 : 1, "P10SENode_Move.Frame", "boolean", "identity");
                // Full mover collision/priority behavior is not yet an audited contract.
                b.Issue("MoverExecutionPending", path, "Movement fields exported; collision/priority execution still needs verification");
                return n;
            }
            bool visual = kind == "sn_missile_fx", eject = kind == "sn_missile_eject";
            bool sec = skill.BulletDataSec != null && config == skill.MissileKeySec;
            var bullet = sec ? skill.BulletDataSec : skill.BulletData;
            var effect = sec ? secondary : main;
            bool noDamage = bullet?.EffectType == BulletEffectType.DMG && bullet.DamageCfg?.PropType == P10PropType.None;
            b.Number(n, "settlesEffect", visual || noDamage ? 0 : 1, "P10SENode_FireMissileFx.Frame/ProcessDamage None early return", "boolean", "identity");
            b.Number(n, "waitForImpact", eject ? 1 : 0, "P10SENode_FireMissileEject.Frame", "boolean", "identity");
            b.Number(n, "shotsPerTarget", eject ? 1 : bullet?.Count ?? 1, "P10SENode_FireMissile.Frame/P10SENode_FireMissileEject.Frame", "count");
            b.Number(n, "secondaryTargetAtCast", sec && bullet.HasTargetSelector ? 1 : 0, "P10MissileNodeUtil.ResolveBulletInfo", "boolean", "identity");
            b.Number(n, "originPreviousTarget", eject ? 1 : 0, "P10SENode_FireMissileEject.Frame", "boolean", "identity");
            if (!visual && effect.HasValue) b.Edge(n, effect.Value, "impactEffect");
            if (!visual && !effect.HasValue) b.Issue("MissingExecutionEffect", path, "No matching main/secondary BulletInfo");
            if (visual) return n; // Visual flight has no damage/MP/armor callback.
            var flight = Lookup(missile, config, path);
            b.Number(n, "flightSpeed", flight.AttackFlySpeed, "FsMissileLogic.Speed", "world_units_per_second");
            b.Number(n, "flightArc", flight.AttackFlyArc, "FsMissileLogic.Arc", "ratio");
            b.Number(n, "flightSideSpin", flight.AttackFlySideSpin, "FsMissileLogic.SideSpin", "degrees");
            b.Number(n, "originOffsetX", flight.AttackOffsetX, "P10SENode_FireMissile.Frame", "world_units");
            b.Number(n, "originOffsetY", flight.AttackOffsetY, "P10SENode_FireMissile.Frame", "world_units");
            b.Number(n, "originOffsetZ", flight.AttackOffsetZ, "P10SENode_FireMissile.Frame", "world_units");
            b.Number(n, "instantWhenSpeedNonpositive", 1, "FsMissileLogic.CalReachTime", "boolean", "identity");
            b.Number(n, "lockTarget", 1, "P10SENode_FireMissile.Frame/AimTarget", "boolean", "identity");
            b.Number(n, "requiresOwnerNotRemoved", 1, "P10SENode_FireMissile.MissileCallback", "boolean", "identity");
            b.Number(n, "requiresTargetNotDead", 1, "P10SENode_FireMissile.MissileCallback", "boolean", "identity");
            return n;
        }
        private static T Lookup<T>(Func<string, T> getter, string key, string path) where T : class
        {
            if (getter == null) throw new MechanismException("MissingExecutionSource", path, "No static lookup supplied");
            try { return getter(key) ?? throw new MechanismException("DanglingReference", path, "Execution config " + key); }
            catch (KeyNotFoundException) { throw new MechanismException("DanglingReference", path, "Execution config " + key); }
        }
        private static float Float(string value, string path)
        {
            if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) || float.IsNaN(n) || float.IsInfinity(n))
                throw new MechanismException("MalformedConfig", path, "Nonfinite execution delay");
            return n;
        }
    }
}
