using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FrameSyncBattle
{
    public interface IAutoAttackTargetAI
    {
        public FsUnitLogic TryAttack(FsBattleLogic battleLogic, FsUnitLogic source);
    }
    
    public interface IAutoCasterAI
    {
        public SkillCastOrder TryCastSkill(FsBattleLogic battleLogic, FsUnitLogic caster, SkillBase skill , FsLinkableInfo parentInfo);
    }
    
    /// <summary>
    /// 追击信息：包含追击目标、预计算的攻击站位、是否需要移动、移动速度。
    /// 在 AI 决策层（TryCastSkill）填充完整数据，FSM 层（ChaseObject）直接消费。
    /// SelectChaseTargetForMelee 始终返回非空 ChaseInfo，调用方按 Result 分发。
    /// </summary>
    public class ChaseInfo
    {
        public enum ChaseResult
        {
            Pass,     // 跳过追击，直接 SelectTarget
            Success,  // 找到有效追击目标
            Block,    // 所有敌人均在满员对抗组中，阻塞等待
            NoChase,  // 远程单位：无需移动
        }

        public ChaseResult Result;
        public FsUnitLogic Target;        // 追击目标（用于对抗组 + 攻击站位计算）
        public Vector3 AttackPosition;    // 预计算的攻击站位
        public bool NeedsChase;           // 是否需要移动（距离 >= 0.1f）
        public float MoveSpeed;           // 移动速度

        public bool HasTarget => Target != null && !Target.IsDead && !Target.IsRemoved;

        public static ChaseInfo Pass_ => new() { Result = ChaseResult.Pass };

        public static ChaseInfo Block_ => new() { Result = ChaseResult.Block };

        public static ChaseInfo Success_(FsUnitLogic target)
            => new() { Target = target, Result = ChaseResult.Success, NeedsChase = false, MoveSpeed = 5f };

        /// <summary>远程单位：无需移动</summary>
        public static ChaseInfo NoChase(FsUnitLogic target)
            => new() { Target = target, Result = ChaseResult.Success, NeedsChase = false, MoveSpeed = 0f };
    }

    public class SkillCastOrder
    {
        public string SkillId;
        public SkillBase Skill;
        public FsUnitLogic unit;
        public string Id => SkillId;
        //public SkillTargetType Type;
        // public Vector3 CastPoint;
        public List<FsUnitLogic> CastTargets;
        /// <summary>次级子弹（MissileKeySec）独立索敌的预选目标（随 order 池化回收；仅在技能实际发射次弹且配了次弹 TAR 时填充）</summary>
        public List<FsUnitLogic> SecCastTargets;
        // public SkillTargetType Type;
        public FsTargetSelector selector;
        public ChaseInfo ChaseTarget;

        /// <summary>
        /// 施放来源链快照（非池化，随施放存活）：act_skill 触发施放时由动作器构建，
        /// 施放技能的子弹伤害在导弹回调创建时可上溯识别触发技能（同技能不触发）。
        /// </summary>
        public FsLinkableInfo parentSnapshot;
        public EquipmentSetActionContext EquipmentAction;

        public int TargetCount => CastTargets?.Count ?? 0;

        #region  Pool 
        private static readonly Pool<SkillCastOrder> Pool = new SimplePool<SkillCastOrder>(FactoryMethod, ResetMethod);
        private static void ResetMethod(SkillCastOrder obj)
        {
            obj.Reset();
        }
        private static SkillCastOrder FactoryMethod()
        {
            return new();
        }

        public static SkillCastOrder Create()
        {
            return Pool.Allocate();
        }
        public static SkillCastOrder Create(FsUnitLogic unit, SkillBase skill  )
        {
            var order = SkillCastOrder.Create();

            order.unit = unit;
            order.SkillId = skill.Key;
            order.Skill = skill;
            order.CastTargets = new List<FsUnitLogic>();
            order.selector = skill.GetTargetSelector();
            
            return order;
        }

        public static void Remove(SkillCastOrder order)
        {
            Pool.Recycle(order);
        }

        #endregion

        public void SelectTarget( FsBattleLogic battle , FsLinkableInfo parentInfo )
        {
            // 保存施放来源链快照（非池化，异步伤害回调仍需上溯识别触发技能）
            this.parentSnapshot = parentInfo;
            // UnityEngine.Debug.Log($"[SkillCastOrder.SelectTarget] skill={SkillId} caster={unit?.DisplayName} mainType = {selector.mainType} selector: targetType={selector.targetType} filterType={selector.filterType} sortType={selector.sortType} selectCount={selector.SelectCount}");
            this.CastTargets = P10Ext.SelectTarget(battle, this.selector, this.unit, this.Skill, parentInfo );
            // UnityEngine.Debug.Log($"[SkillCastOrder.SelectTarget] result: {CastTargets?.Count ?? 0} targets → [{string.Join(",", CastTargets?.Select(x => x.DisplayName) ?? System.Array.Empty<string>())}]");
            SelectSecTargets(battle, parentInfo);
        }

        /// <summary>
        /// 次级子弹（本行 MissileKeySec）独立索敌：仅当技能 AEC 实际发射次弹节点、且行内配了次弹 [TAR] 时，
        /// 在施放瞬间按 BulletDataSec.TargetSelectorCfg 预选一批目标缓存到 SecCastTargets。
        /// 主子弹 CastTargets / 追击(Chase) / 站位等逻辑不受影响；次弹节点开火时消费该列表。
        /// </summary>
        private void SelectSecTargets( FsBattleLogic battle , FsLinkableInfo parentInfo )
        {
            SecCastTargets = null;
            if (!(this.Skill is P10Skill p10) || !p10.HasSecBulletNode) return;
            if (!(p10.SkillParamData is FsBattleSkillParameterData_DefaultSkill def)) return;
            var sec = def.BulletDataSec;
            if (sec == null || !sec.HasTargetSelector) return;
            SecCastTargets = P10Ext.SelectTarget(battle, sec.TargetSelectorCfg, this.unit, this.Skill, parentInfo );
        }

        public SkillCastOrder()
        {
            this.unit = null;
            this.SkillId = "";
            this.CastTargets = new List<FsUnitLogic>();
            this.selector.Reset();
        }

        public override string ToString()
        {
            return $"SkillCastOrder {SkillId} {unit?.Id} {TargetCount}";
        }

        public void Reset()
        {
            this.unit = null;
            this.SkillId = null;
            this.CastTargets?.Clear();
            this.CastTargets = null;
            this.SecCastTargets?.Clear();
            this.SecCastTargets = null;
            this.ChaseTarget = null;
            this.parentSnapshot = null;
            this.EquipmentAction = null;
            this.selector.Reset();
            // this.CastPoint = Vector3.zero;
        }
    }

    /// <summary>
    /// 选择目标的简单AI
    /// </summary>
    public class UnitTargetSelectAI : IAutoCasterAI,IAutoAttackTargetAI
    {
        /// <summary>
        /// 尝试释放技能，
        /// 如果一下情况会返回null：
        /// 1. 技能没准备好（CD or COST）
        /// 2. 在场景里根据技能的数据类型，找不到施放目标
        /// </summary>
        /// <param name="battleLogic"></param>
        /// <param name="caster"></param>
        /// <param name="skill"></param>
        /// <param name="ignorePassive">是否忽略被动技能</param>
        /// <returns></returns>
        /// <exception cref="ArgumentOutOfRangeException"></exception>
        public virtual SkillCastOrder TryCastSkill(FsBattleLogic battleLogic, FsUnitLogic caster, SkillBase skill , FsLinkableInfo parentInfo )
        {
            // COST 检查未通过返回NULL
            if (skill.IsReadyToStartCastSkill() == false) return null;

            var order = SkillCastOrder.Create(caster, skill );

            order.SelectTarget(battleLogic , parentInfo );

            if ( order.TargetCount <= 0 ) // 找不到目标也返回null
                return null;

            return order;
        }

        public SelectTargetRx AttackRx { get; set; }
        public SelectTargetSort AttackSort { get; set; }

        public UnitTargetSelectAI(SelectTargetRx attackRx, SelectTargetSort attackSort)
        {
            this.AttackRx = attackRx;
            this.AttackSort = attackSort;
        }
        
        public FsUnitLogic TryAttack(FsBattleLogic battleLogic, FsUnitLogic source)
        {
            return FsUnitSelectUtils.AiSelectTarget(battleLogic, source, AttackRx, AttackSort);
        }
    }

    /// <summary>
    /// 带追击目标选择的 AI，继承 UnitTargetSelectAI。
    /// 主动技能（Attack/Final）优先用 ChaseTarget 逻辑，
    /// 其他情况回退到基类的 SelectTarget。
    /// </summary>
    public class MeleeChaseTargetSelectAI : UnitTargetSelectAI
    {
        public MeleeChaseTargetSelectAI(SelectTargetRx attackRx, SelectTargetSort attackSort)
            : base(attackRx, attackSort) { }

        public override SkillCastOrder TryCastSkill(FsBattleLogic battleLogic, FsUnitLogic caster, SkillBase skill, FsLinkableInfo parentInfo)
        {
            if (skill.IsReadyToStartCastSkill() == false) return null;

            // 主动技能 → 尝试 ChaseTarget
            if (skill.IsAttackSkill || skill.IsFinalSkill)
            {
                var posMgr = battleLogic.PositionManager;
                var chaseInfo = P10Ext.SelectChaseTargetForMelee(battleLogic, skill.GetTargetSelector(), caster);
                // chaseInfo 始终非空，按 Result 分发

                switch (chaseInfo.Result)
                {
                    case ChaseInfo.ChaseResult.Block:
                        return null;

                    case ChaseInfo.ChaseResult.Pass:
                    {
                        var order = SkillCastOrder.Create(caster, skill);
                        order.ChaseTarget = chaseInfo;
                        order.SelectTarget(battleLogic, parentInfo);
                        if (order.TargetCount <= 0) { SkillCastOrder.Remove(order); return null; }
                        return order;
                    }

                    case ChaseInfo.ChaseResult.Success:
                    {
                        // ① 计算攻击站位
                        if (posMgr != null && posMgr.IsEnabled && posMgr.IsMelee(caster))
                        {
                            var setting = battleLogic.P10DataService.GetBattleSetting();
                            chaseInfo.AttackPosition = posMgr.GetAttackPosition(caster, chaseInfo.Target);
                            float dist = Vector3.Distance(caster.Position, chaseInfo.AttackPosition);
                            chaseInfo.NeedsChase = dist >= 0.2f;
                            chaseInfo.MoveSpeed = Mathf.Max(0.2f, setting.PositionManager_MeleeApproachSpeed);
                        }

                        // ② 创建 Order
                        var order = SkillCastOrder.Create(caster, skill);
                        order.ChaseTarget = chaseInfo;
                        order.SelectTarget(battleLogic, parentInfo);
                        if (order.TargetCount <= 0) { SkillCastOrder.Remove(order); return null; }
                        return order;
                    }
                }
            }

            // 回退到基类逻辑
            return base.TryCastSkill(battleLogic, caster, skill, parentInfo);
        }
    }

    /// <summary>
    /// 远程单位专用的追击目标选择 AI。
    /// 与 ChaseTargetSelectAI 区别：
    /// 1. ChaseInfo 始终用 NoChase（远程原地攻击，不移动）
    /// 2. 不会主动建立对抗组
    /// 3. 主动技能（Attack/Final）走 Range 流程，其他回退基类 SelectTarget
    /// </summary>
    public class RangeChaseTargetSelectAI : UnitTargetSelectAI
    {
        public RangeChaseTargetSelectAI(SelectTargetRx attackRx, SelectTargetSort attackSort)
            : base(attackRx, attackSort) { }

        public override SkillCastOrder TryCastSkill(FsBattleLogic battleLogic, FsUnitLogic caster, SkillBase skill, FsLinkableInfo parentInfo)
        {
            if (skill.IsReadyToStartCastSkill() == false) return null;

            // 主动技能 → 远程单位无需移动，ChaseInfo 始终用 NoChase
            if (skill.IsAttackSkill || skill.IsFinalSkill)
            {
                var order = SkillCastOrder.Create(caster, skill);
                order.ChaseTarget = ChaseInfo.NoChase(null);
                order.SelectTarget(battleLogic, parentInfo);
                if (order.TargetCount <= 0)
                {
                    SkillCastOrder.Remove(order);
                    return null;
                }
                return order;
            }

            // 回退到基类逻辑
            return base.TryCastSkill(battleLogic, caster, skill, parentInfo);
        }
    }
}