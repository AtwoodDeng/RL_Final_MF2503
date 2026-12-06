using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Game.Hotfix;

namespace FrameSyncBattle
{
    public enum P10SENodeStatus
    {
        Running,
        Stop,
        Finish,
    }

    
    public interface IP10SkillEffectNode
    {
        /**节点配置初始化*/
        void InitP10NodeConfig(FsBattleLogic battle,string key,string config);
        /**节点执行重置*/
        void Reset(FsBattleLogic battle,P10Skill skill);
        /**节点打断停止*/
        void Stop(FsBattleLogic battle,P10Skill skill);
        /**节点每帧*/
        P10SENodeStatus Frame(FsBattleLogic battle, P10Skill skill,FsCmd cmd);
    }

    public class P10SENode_Error : IP10SkillEffectNode
    {
        public string Key;
        public string Config;
        public void InitP10NodeConfig(FsBattleLogic battle,string key, string config)
        {
            this.Key = key;
            this.Config = config;
        }

        public void Reset(FsBattleLogic battle, P10Skill skill)
        {
            
        }

        public void Stop(FsBattleLogic battle, P10Skill skill)
        {
            
        }

        public P10SENodeStatus Frame(FsBattleLogic battle, P10Skill skill, FsCmd cmd)
        {
            FsDebug.LogError($"类型未匹配的技能节点 {Key},{Config}");
            return P10SENodeStatus.Finish;
        }
    }
    
    /// <summary>
    /// 技能运动节点实现
    /// 运动器节点不支持选择器扩散
    /// </summary>
    [P10TypeKey("sn_move")]
    public class P10SENode_Move : IP10SkillEffectNode
    {
        public FsUnitMover2D Mover;
        public P10MoverData Data;
        public void InitP10NodeConfig(FsBattleLogic battle, string key, string config)
        {
            string missileDataKey = config;
            Data = battle.P10DataService.GetMoverCfg(missileDataKey);
        }

        public void Reset(FsBattleLogic battle, P10Skill skill)
        {
            Mover = null;
        }

        public void Stop(FsBattleLogic battle, P10Skill skill)
        {
            if (Mover != null)
            {
                var owner = skill.Owner;
                owner.MoverHandler.RemoveMover(battle, owner, Mover);
                Mover = null;
            }
        }

        public P10SENodeStatus Frame(FsBattleLogic battle, P10Skill skill, FsCmd cmd)
        {
            var owner = skill.Owner;

            // PositionManager 门控: 开关开启 + 近战单位 + 非回退移动
            // → 不创建 Mover，不播放 EnterAnim，只播放 ExitAnim
            bool skipMove = battle.P10DataService.GetBattleSetting().IsPositionManagerEnabled
                         && skill.Owner.IsMelee
                         && !Data.IsBackMover;

            if (Mover == null)
            {
                if (skipMove)
                {
                    // 门控: 跳过位移（不创建 Mover，不播 EnterAnim），直接播 ExitAnim 收尾
                    if (!string.IsNullOrEmpty(Data.ExitAnim))
                        owner.PlayAnimation(Data.ExitAnim);
                    return P10SENodeStatus.Finish;
                }

                //init mover
                Mover = new FsUnitMover2D();
                if (Data.IsBackMover)
                {
                    Mover.SetTarget(skill.CasterOriginPoint, Data.Reach , Data.IsCollider);
                }
                else
                {
                    if ( skill.CastTarget != null )
                    {
                        Mover.SetTarget(skill.CastTarget, Data.Reach , Data.IsCollider);
                    }else
                    {
                        Mover.SetTarget(skill.CasterTargetPoint, Data.Reach , Data.IsCollider);
                    }
                }

                Mover.SetBase(Data.Priority, Data.Delay);
                Mover.SetAnim(Data.EnterAnim, Data.IsEnterAnimLoop, Data.ExitAnim, Data.IsExitAnimLoop ).SetAnimOverride(true);
                Mover.SetBySpeed(Data.Speed);
                Mover.SetByTime(Data.MinTime, Data.MaxTime, Data.MinSpeed);

                bool success = owner.MoverHandler.AddMover(battle, owner, Mover);
                if (success == false)
                    return P10SENodeStatus.Stop;
            }

            //移动结束就结束
            if (Mover.CheckStatus(battle, owner) == FsUnitMoverStatus.End)
            {
                return P10SENodeStatus.Finish;
            }
            return P10SENodeStatus.Running;
        }
    }

    [P10TypeKey("sn_anim")]
    public class P10SENode_PlayAnim :IP10SkillEffectNode
    {
        public string Anim;
        public bool Loop;
        public float DelayTime;

        public float Timer { get; private set; }
        public void InitP10NodeConfig(FsBattleLogic battle,string key,string config)
        {
            var arr = P10ConfigUtils.Split2ConfigProperty(config);
            // arr[0] = Anim (required)
            // arr[1] = Loop (optional, default false)
            // arr[2] = DelayTime (optional, default 0)
            Anim = arr[0];
            if (arr.Length >= 2)
            {
                Loop = bool.Parse(arr[1]);
            }
            if (arr.Length >= 3)
            {
                DelayTime = float.Parse(arr[2]);
            }
        }
        public void Reset(FsBattleLogic battle, P10Skill skill)
        {
            Timer = 0;
        }

        public void Stop(FsBattleLogic battle, P10Skill skill)
        {

        }

        public P10SENodeStatus Frame(FsBattleLogic battle, P10Skill skill, FsCmd cmd)
        {
            if (Timer == 0)
            {
                if ( !skill.IsPassive )
                {
                    skill.Owner.PlayAnimation(Anim, loop: Loop);
                }
            }
            Timer += battle.GetFrameDeltaTime(cmd) * skill.AttackSpeedFactor;
            if (Timer >= DelayTime)
                return P10SENodeStatus.Finish;
            return P10SENodeStatus.Running;
        }
    }
    [P10TypeKey("sn_delay")]
    public class P10SENode_Delay :IP10SkillEffectNode
    {
        public float Timer { get; private set; }
        public float DelayTime;
        public void InitP10NodeConfig(FsBattleLogic battle,string key,string config)
        {
            DelayTime = float.Parse(config);
        }
        public void Reset(FsBattleLogic battle, P10Skill skill)
        {
            Timer = 0;
        }

        public void Stop(FsBattleLogic battle, P10Skill skill)
        {

        }

        public P10SENodeStatus Frame(FsBattleLogic battle, P10Skill skill, FsCmd cmd)
        {
            Timer += battle.GetFrameDeltaTime(cmd) * skill.AttackSpeedFactor;
            if (Timer >= DelayTime)
                return P10SENodeStatus.Finish;
            return P10SENodeStatus.Running;
        }
    }
    /// <summary>
    /// 导弹节点公共解析：按“节点实际发射的 missile key”匹配技能行的 主/次 子弹配置。
    /// - key == 本行 MissileKeySec 且行内声明了次弹(BulletDataSec) → 本节点是“次级子弹”：
    ///   命中结算用自己的 BulletDataSec（DamageCfgSec/DMO/BUF），目标若配了 [TAR] 则走独立索敌（施放瞬间预选缓存）；
    /// - 否则 → 主弹 BulletData + 施放层 CastTargets（历史行为，含未匹配到的旧 key 节点）。
    /// </summary>
    internal static class P10MissileNodeUtil
    {
        public static FsBattleSkillParameterData_DefaultSkill.BulletInfo ResolveBulletInfo(P10Skill skill, string nodeMissileKey, out bool independentSecTarget)
        {
            independentSecTarget = false;
            if (skill == null || string.IsNullOrEmpty(nodeMissileKey)) return null;

            var paramData = skill.SkillParamData as FsBattleSkillParameterData_DefaultSkill;
            if (paramData?.BulletDataSec != null && paramData.MissileKeySec == nodeMissileKey)
            {
                // 次弹且配置了自己的 [TAR] → 独立索敌（目标 = SecEffectTargets，施放时已预选）
                independentSecTarget = paramData.BulletDataSec.HasTargetSelector;
                return paramData.BulletDataSec;
            }
            return paramData?.BulletData;
        }
    }

    [P10TypeKey("sn_missile")]
    public class P10SENode_FireMissile : IP10SkillEffectNode
    {
        public P10MissileData MissileData { get; private set; }
        /// <summary>本节点发射的导弹 key（= AEC 中 sn_missile#xxx 的 xxx）</summary>
        public string NodeMissileKey { get; private set; }
        private FsBattleSkillParameterData_DefaultSkill.BulletInfo _bulletInfo;
        /// <summary>次级子弹且配置了自己的 [TAR]：发射时用施放瞬间预选的 SecEffectTargets（独立索敌，空=该波不打）</summary>
        private bool _independentSecTarget;
        public void InitP10NodeConfig(FsBattleLogic battle,string key,string config)
        {
            string missileDataKey = config;
            NodeMissileKey = config;
            MissileData = battle.P10DataService.GetMissileCfg(missileDataKey);
            // BulletInfo 将在 Reset 中从 skill 自身数据获取，确保使用正确等级的配置
        }

        public void Reset(FsBattleLogic battle, P10Skill skill)
        {
            // 从技能自身参数数据获取 BulletInfo，确保使用正确等级的配置（而非 MissileBulletInfoMap 中的覆盖值）
            // 并按本节点发射的 missile key 匹配主/次子弹：次级子弹命中结算用自己的 DamageCfgSec/DMO/BUF
            _bulletInfo = P10MissileNodeUtil.ResolveBulletInfo(skill, NodeMissileKey, out bool independent);
            _independentSecTarget = independent;
        }

        public void Stop(FsBattleLogic battle, P10Skill skill)
        {

        }

        public P10SENodeStatus Frame(FsBattleLogic battle, P10Skill skill, FsCmd cmd)
        {
            // 施放来源链快照：命中回调创建伤害时上溯识别触发技能（同技能不触发）
            var chain = skill.currentCastOrder?.parentSnapshot;
            // 本波子弹目标：次级子弹独立索敌（预选结果，空=不打）；其余沿用 CastTargets（主弹，施放层行为不变）
            var fireTargets = _independentSecTarget ? skill.SecEffectTargets : skill.EffectTargets;
            //TODO 技能强化模块 比如肉鸽等会让技能子弹效果修改，比如子弹命中附加Buff 让子弹特效变化等等 技能要提供一个子弹节点修改器 修改器有过滤条件 抓取所有子弹节点或者指定节点
            foreach (var target in fireTargets)
            {
                // 每个目标发射 N 发（表列 MissileCount，主/次弹共用，空/0=1，BulletInfo 解析时已限幅 1~20）
                int bulletCount = _bulletInfo != null ? _bulletInfo.Count : 1;
                for (int i = 0; i < bulletCount; i++)
                {
                    var euler = skill.Owner.Euler;
                    // var start = skill.Owner.Position + P10Ext.GetUnitLocalOffset2World(new Vector3(MissileData.AttackOffsetX,MissileData.AttackOffsetY,MissileData.AttackOffsetZ));
                    var start = skill.Owner.GetLocalPosition2World(new Vector3(MissileData.AttackOffsetX,MissileData.AttackOffsetY,MissileData.AttackOffsetZ));
                    var lockMissile = battle.AddEntity<FsMissileLogic>(skill.Owner.TeamID,FsEntityType.Missile,start,euler,new FsEntityInitData());
                    lockMissile.SetModel(MissileData.AttackModel, MissileData.AttackModelScale);
                    lockMissile.SetBase(MissileData.AttackFlySpeed, MissileData.AttackFlyArc, MissileData.AttackFlySideSpin)
                    .AimTarget(start,target,true)
                    .Fire(skill.Owner,skill, MissileCallback);
                    lockMissile.parentSnapshot = chain;
                }
            }
            return P10SENodeStatus.Finish;
        }

        private void MissileCallback(FsBattleLogic battle, FsMissileLogic missile, bool valid)
        {
            P10Skill skill = (P10Skill) missile.BindData;

            // 检查子弹原主人是否已移除（死亡仍可结算，仅 remove 后不结算）
            if ( skill == null || skill.Owner == null || skill.Owner.IsRemoved ) return;
            // 检查子弹目标是否存活
            if ( missile.Target == null || missile.Target.IsDead ) return;
            // 检查子弹效果类型是否有效
            if ( _bulletInfo == null || _bulletInfo.EffectType == BulletEffectType.None ) return;

            switch (_bulletInfo.EffectType)
            {
                case BulletEffectType.DMG:
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    Debug.Log($"[P10SkillNode_FireMissile] skill={skill.Key} caster={skill.Owner.DisplayName} target={missile.Target.DisplayName} damageCfg={_bulletInfo.DamageCfg}");
#endif
                    FsDamageInfo damageInfo = FsDamageInfo.CreateP10Damage(missile.Source, skill, missile.Target, _bulletInfo.DamageCfg, missile.parentSnapshot);
                    damageInfo.EquipmentAction = missile.EquipmentAction;
                    battle.ProcessDamage(damageInfo, battle.GetCurrentCmd(), _bulletInfo.DamageModifierCfg, _bulletInfo.BuffCfg);
                    FsDamageInfo.Remove(damageInfo);
                    break;
                }
                case BulletEffectType.MPU:
                {
                    var mpUseInfo = FsMpUseInfo.CreateSkillMPUse(skill, missile.Source, missile.Target, _bulletInfo.MPUseCfg, missile.parentSnapshot);
                    if (mpUseInfo != null)
                    {
                        mpUseInfo.BindSkill(skill);
                        battle.ProcessMpUse(mpUseInfo, battle.GetCurrentCmd(), _bulletInfo.BuffCfg);
                    }
                    break;
                }
                case BulletEffectType.ARM:
                {
                    var armorInfo = FsArmorInfo.CreateP10Armor(missile.Source, missile.Target, _bulletInfo.ArmorCfg, missile.parentSnapshot);
                    if (armorInfo != null)
                    {
                        armorInfo.BindSkill(skill);
                        battle.ProcessArmor(armorInfo, battle.GetCurrentCmd(), buffCfg: _bulletInfo.BuffCfg);
                    }
                    break;
                }
            }
        }
    }

    /// <summary>
    /// 纯视觉导弹节点 - 发射子弹但不结算任何伤害/效果，仅展示飞行视觉
    /// 配置格式: sn_missile_fx#<missileKey>（与 sn_missile 相同，MissileKey 来自导弹配置表）
    /// 与 sn_missile 的差异：
    ///   1. 不读取 SkillParameter 的 BulletData —— 无 BulletInfo 路径，结构性免疫伤害
    ///   2. MissileCallback 为空实现 —— 落地不做任何结算
    /// 用途：技能动画延迟 / 视觉铺陈。飞行+落地视觉与现有 missile 完全一致（复用 SetModel/Fire 链路）
    /// </summary>
    [P10TypeKey("sn_missile_fx")]
    public class P10SENode_FireMissileFx : IP10SkillEffectNode
    {
        public P10MissileData MissileData { get; private set; }
        /// <summary>本节点发射的导弹 key（= AEC 中 sn_missile_fx#xxx 的 xxx）</summary>
        public string NodeMissileKey { get; private set; }
        /// <summary>节点匹配到的子弹配置（主/次）：仅取 Count 控制视觉弹数，不做任何结算</summary>
        private FsBattleSkillParameterData_DefaultSkill.BulletInfo _bulletInfo;
        /// <summary>次级子弹且配置了自己的 [TAR]：飞行目标跟随独立索敌预选结果（纯视觉，不参与结算）</summary>
        private bool _independentSecTarget;

        public void InitP10NodeConfig(FsBattleLogic battle, string key, string config)
        {
            string missileDataKey = config;
            NodeMissileKey = config;
            MissileData = battle.P10DataService.GetMissileCfg(missileDataKey);
        }

        public void Reset(FsBattleLogic battle, P10Skill skill)
        {
            // 纯视觉节点：不读取 BulletInfo 结算；仅按节点 key 判定是否次级子弹（跟随其独立索敌目标）
            // 视觉弹数跟随结算弹数（表列 MissileCount），保证表现与伤害一致
            _bulletInfo = P10MissileNodeUtil.ResolveBulletInfo(skill, NodeMissileKey, out bool independent);
            _independentSecTarget = _bulletInfo != null && independent;
        }

        public void Stop(FsBattleLogic battle, P10Skill skill)
        {
        }

        public P10SENodeStatus Frame(FsBattleLogic battle, P10Skill skill, FsCmd cmd)
        {
            // 次级子弹视觉弹跟随独立索敌目标；其余沿用 CastTargets
            var fireTargets = _independentSecTarget ? skill.SecEffectTargets : skill.EffectTargets;
            foreach (var target in fireTargets)
            {
                // 每个目标发射 N 发（与 sn_missile 同源的表列 MissileCount，主/次弹共用，空/0=1）
                int bulletCount = _bulletInfo != null ? _bulletInfo.Count : 1;
                for (int i = 0; i < bulletCount; i++)
                {
                    var euler = skill.Owner.Euler;
                    var start = skill.Owner.GetLocalPosition2World(new Vector3(MissileData.AttackOffsetX, MissileData.AttackOffsetY, MissileData.AttackOffsetZ));
                    var fxMissile = battle.AddEntity<FsMissileLogic>(skill.Owner.TeamID, FsEntityType.Missile, start, euler, new FsEntityInitData());
                    fxMissile.SetModel(MissileData.AttackModel, MissileData.AttackModelScale);
                    fxMissile.SetBase(MissileData.AttackFlySpeed, MissileData.AttackFlyArc, MissileData.AttackFlySideSpin)
                        .AimTarget(start, target, true)
                        .Fire(skill.Owner, skill, MissileCallback);
                }
            }
            return P10SENodeStatus.Finish;
        }

        /// <summary>纯视觉回调：不结算任何伤害/效果（与 sn_missile 的差异点）</summary>
        private void MissileCallback(FsBattleLogic battle, FsMissileLogic missile, bool valid)
        {
            // 无 BulletInfo：无 ProcessDamage / ProcessMpUse / ProcessArmor
        }
    }

    [P10TypeKey("sn_missile_eject")]
    public class P10SENode_FireMissileEject : IP10SkillEffectNode
    {
        public P10MissileData MissileData { get; private set; }
        /// <summary>本节点发射的导弹 key（= AEC 中 sn_missile_eject#xxx 的 xxx）</summary>
        public string NodeMissileKey { get; private set; }
        private FsBattleSkillParameterData_DefaultSkill.BulletInfo _bulletInfo;
        /// <summary>次级子弹且配置了自己的 [TAR]：目标走施放瞬间预选的 SecEffectTargets（独立索敌，空=该波不打）</summary>
        private bool _independentSecTarget;
        /// <summary>本波弹射链消费的目标列表（首次 Frame 时按独立索敌开关快照，命中推进下标）</summary>
        private List<FsUnitLogic> _fireTargets;

        private int _currentTargetIndex;
        private bool _missileFired;
        private bool _completed;

        public void InitP10NodeConfig(FsBattleLogic battle, string key, string config)
        {
            string missileDataKey = config;
            NodeMissileKey = config;
            MissileData = battle.P10DataService.GetMissileCfg(missileDataKey);
            // BulletInfo 将在 Reset 中从 skill 自身数据获取，确保使用正确等级的配置
        }

        public void Reset(FsBattleLogic battle, P10Skill skill)
        {
            // 从技能自身参数数据获取 BulletInfo，确保使用正确等级的配置（而非 MissileBulletInfoMap 中的覆盖值）
            // 并按本节点发射的 missile key 匹配主/次子弹：次级子弹命中结算用自己的 DamageCfgSec/DMO/BUF
            _bulletInfo = P10MissileNodeUtil.ResolveBulletInfo(skill, NodeMissileKey, out bool independent);
            _independentSecTarget = independent;
            _fireTargets = null;
            _currentTargetIndex = 0;
            _missileFired = false;
            _completed = false;
        }

        public void Stop(FsBattleLogic battle, P10Skill skill)
        {
            _completed = true;
        }

        public P10SENodeStatus Frame(FsBattleLogic battle, P10Skill skill, FsCmd cmd)
        {
            if (_completed)
                return P10SENodeStatus.Finish;

            // 首次运行快照本波目标：次级子弹走独立索敌预选结果；其余沿用 CastTargets（主弹，施放层行为不变）
            if (_fireTargets == null)
                _fireTargets = _independentSecTarget ? skill.SecEffectTargets : skill.EffectTargets;

            if (_fireTargets.Count <= 0)
                return P10SENodeStatus.Finish;

            // 施放来源链快照：命中回调创建伤害时上溯识别触发技能（同技能不触发）
            var chain = skill.currentCastOrder?.parentSnapshot;

            if (!_missileFired && _currentTargetIndex < _fireTargets.Count)
            {
                // 按照顺序逐个发射子弹攻击目标列表中的单位
                var target = _fireTargets[_currentTargetIndex];
                var euler = skill.Owner.Euler;

                var startUnit = _currentTargetIndex > 0 ? _fireTargets[_currentTargetIndex - 1] : skill.Owner;

                var start = _currentTargetIndex > 0 ? startUnit.GetBeHitPosition() : startUnit.GetLocalPosition2World(
                    new Vector3(MissileData.AttackOffsetX, MissileData.AttackOffsetY, MissileData.AttackOffsetZ)
                );
                var lockMissile = battle.AddEntity<FsMissileLogic>(
                    skill.Owner.TeamID, FsEntityType.Missile, start, euler, new FsEntityInitData());
                lockMissile.SetModel(MissileData.AttackModel, MissileData.AttackModelScale);
                lockMissile.SetBase(MissileData.AttackFlySpeed, MissileData.AttackFlyArc, MissileData.AttackFlySideSpin)
                    .AimTarget(start, target, true)
                    .Fire(skill.Owner, skill, MissileCallback);
                lockMissile.parentSnapshot = chain;
                _missileFired = true;
            }

            return P10SENodeStatus.Running;
        }

        public void DealDamage( FsBattleLogic battle, FsMissileLogic missile, bool valid )
        {
            P10Skill skill = (P10Skill)missile.BindData;

            // 检查子弹原主人是否已移除（死亡仍可结算，仅 remove 后不结算）
            if ( skill == null || skill.Owner == null || skill.Owner.IsRemoved ) return;
            // 检查子弹目标是否存活
            if ( missile.Target == null || missile.Target.IsDead ) return;
            // 检查子弹效果类型是否有效
            if ( _bulletInfo == null || _bulletInfo.EffectType == BulletEffectType.None ) return;

            switch (_bulletInfo.EffectType)
            {
                case BulletEffectType.DMG:
                {
                    FsDamageInfo damageInfo = FsDamageInfo.CreateP10Damage(missile.Source, skill , missile.Target, _bulletInfo.DamageCfg, missile.parentSnapshot);
                    damageInfo.EquipmentAction = missile.EquipmentAction;
                    battle.ProcessDamage(damageInfo, battle.GetCurrentCmd(), _bulletInfo.DamageModifierCfg, _bulletInfo.BuffCfg);
                    break;
                }
                case BulletEffectType.MPU:
                {
                    var mpUseInfo = FsMpUseInfo.CreateSkillMPUse(skill, missile.Source, missile.Target, _bulletInfo.MPUseCfg, missile.parentSnapshot);
                    if (mpUseInfo != null)
                    {
                        mpUseInfo.BindSkill(skill);
                        battle.ProcessMpUse(mpUseInfo, battle.GetCurrentCmd(), _bulletInfo.BuffCfg);
                    }
                    break;
                }
                case BulletEffectType.ARM:
                {
                    var armorInfo = FsArmorInfo.CreateP10Armor(missile.Source, missile.Target, _bulletInfo.ArmorCfg, missile.parentSnapshot);
                    if (armorInfo != null)
                    {
                        armorInfo.BindSkill(skill);
                        battle.ProcessArmor(armorInfo, battle.GetCurrentCmd(), buffCfg: _bulletInfo.BuffCfg);
                    }
                    break;
                }
            }
        }

        private void MissileCallback(FsBattleLogic battle, FsMissileLogic missile, bool valid)
        {
            P10Skill skill = (P10Skill)missile.BindData;

            DealDamage(battle, missile, valid);
            // 命中后切换到下一个目标
            _currentTargetIndex++;
            _missileFired = false;
            

            if ( skill == null )
            {
                _completed = true;
                _missileFired = true;
                return;
            }

            if (_fireTargets == null || _currentTargetIndex >= _fireTargets.Count)
            {
                _completed = true;
            }
        }
    }

    /// <summary>
    /// 骨骼特效节点 - 在指定骨骼位置创建特效
    /// 输入格式: sn_effect_skeleton#[effect]#[关联骨骼名]#[XOffset]#[YOffset]
    /// </summary>
    [P10TypeKey("sn_effect_skeleton")]
    public class P10SENode_SkeletonEffect : IP10SkillEffectNode
    {
        public string EffectKey;
        public string BoneName;
        public float OffsetX;
        public float OffsetY;

        public void InitP10NodeConfig(FsBattleLogic battle, string key, string config)
        {
            var arr = config.Split('&');
            EffectKey = arr[0];
            BoneName = arr[1];
            OffsetX = float.Parse(arr[2]);
            OffsetY = float.Parse(arr[3]);
        }

        public void Reset(FsBattleLogic battle, P10Skill skill)
        {
        }

        public void Stop(FsBattleLogic battle, P10Skill skill)
        {
        }

        public P10SENodeStatus Frame(FsBattleLogic battle, P10Skill skill, FsCmd cmd)
        {
            var autoRemoveTime = battle.P10DataService.GetBattleSetting().DefaultFxAutoRemoveDuration;
            battle.CreateFxEntity(
                attachUnit: skill.Owner,
                fxBoneRef: BoneName,
                offsetX: OffsetX,
                offsetY: OffsetY,
                fx: EffectKey,
                scale: 1f,
                autoPlay: true,
                castType: P10SkillEffectCastType.BoneAtStart,
                targetUnit: skill.CastTarget,
                AutoRemoveTime: autoRemoveTime
            );
            return P10SENodeStatus.Finish;
        }
    }

    /// <summary>
    /// 世界坐标特效节点 - 在世界坐标位置创建特效。
    /// 输入格式: sn_effect_world#[effect]&amp;[XOffset]&amp;[YOffset]（例：sn_effect_world#fx_blue_Boom2&amp;5.0&amp;0.0）
    /// 配置按「我方视角」书写（+X = 朝敌方方向），敌方施法者由 P10Ext.CreateSkillWorldFx 统一镜像 X。
    /// </summary>
    [P10TypeKey("sn_effect_world")]
    public class P10SENode_WorldEffect : IP10SkillEffectNode
    {
        public string EffectKey;
        public float OffsetX;
        public float OffsetY;

        public void InitP10NodeConfig(FsBattleLogic battle, string key, string config)
        {
            var arr = config.Split('&');
            EffectKey = arr[0];

            OffsetX = float.Parse(arr[1]);
            OffsetY = float.Parse(arr[2]);
        }

        public void Reset(FsBattleLogic battle, P10Skill skill)
        {
        }

        public void Stop(FsBattleLogic battle, P10Skill skill)
        {
        }

        public P10SENodeStatus Frame(FsBattleLogic battle, P10Skill skill, FsCmd cmd)
        {
            var autoRemoveTime = battle.P10DataService.GetBattleSetting().DefaultFxAutoRemoveDuration;
            P10Ext.CreateSkillWorldFx(battle, skill.Owner, EffectKey, OffsetX, OffsetY, 1f, autoRemoveTime);
            return P10SENodeStatus.Finish;
        }
    }

    public enum P10SkillEffectCastType
    {
        // 默认位置
        None = 0,
        // 朝向目标
        TowardTarget = 1,
        // 在开始的时候根据关联骨骼定位
        BoneAtStart = 2,
        // 持续的根据关联骨骼定位
        BoneUpdate = 3,
        // 世界坐标
        World = 4,
        // 持续跟随关联单位的“画面渲染锚点”（View 插值后的位置，而非逻辑 Position）。
        // 用于属性光环等需要贴住单位表现的特效：逻辑/渲染天然差一拍（见 FsEntityView.ViewInterpolation），
        // 若采样逻辑 Position 打一次性世界坐标点，单位位移/换位时特效会与画面错位。
        UnitAnchorUpdate = 5,
    }

    public class P10SkillAnimatonData : SkillAnimationData
    {
        /**效果发生时间/前摇时间*/
        public float StartTime;
        /**开始施法时动画*/
        public string StartAnimation;
        /**作用目标范围模板类型*/
        // public string EffectRangeType;
        /**作用目标范围配置*/
        // public string EffectRangeConfig;
        /**效果节点配置 格式key#config|key2#config2|...*/
        public string StartEffectNodeConfigs;
        /**效果节点配置 格式key#config|key2#config2|...*/
        public string AffectNodeConfigs;
        /**效果节点配置 格式key#config|key2#config2|...*/
        public string EndEffectNodeConfigs;
        /**开始施法时创建特效在施法者本体位置*/
        public string CastSourceFxAtStart;
        /**发动效果时创建特效在施法者本体位置*/
        public string CastSourceFxAtEffect;
        public string CastSourceFxBoneRef;
        public float CastSourceOffsetX;
        public float CastSourceOffsetY;
        public P10SkillEffectCastType CastType;
        /**发动效果时创建特效在世界位置（fx Key）*/
        public string CastFxAtWorld;
        /**世界坐标特效 X：按「我方视角」书写（+X = 朝敌方方向），敌方施法时引擎镜像 X*/
        public float CastWorldOffsetX;
        /**世界坐标特效 Y：不随阵营镜像*/
        public float CastWorldOffsetY;
        // /**发动效果时创建特效在施法目标位置*/
        // public string CastTargetFxAtEffect;
    }

    public class P10PassiveSkill : SkillBase
    {
        public override void OnInit(FsBattleLogic battle, SkillHandler handler, FsBattleSkillParameterData skillData)
        {
            base.OnInit(battle, handler, skillData);
            var SkillParamData = (FsBattleSkillParameterData_DefaultSkill)skillData;

            if (SkillParamData?.PassiveData != null)
            {
                battle.AddSkillTrigger(SkillParamData.PassiveData, this, Owner);

            }

        }

    }

    /// <summary>
    /// act_property 被动技能（SkillProperty 模式）— 属性修改随被动计数器增减而刷新：
    /// OnAdd 施加 / OnRemove 回退；Add/Sub/ConsumePassiveCounter 覆写为「回退旧值 → 计数器增减 → 按新值重施」，
    /// 使属性严格跟随计数器（PCA +1 属性上调，PCS -1 属性下调），与触发顺序无关。
    /// 目标固定为自己（Owner），不使用 FsTargetSelector；无显式目标时默认对自身施加。
    /// 主 Action（act_property 触发器）触发时由 TriggerActionor_Property 调 ApplyToTargets 刷新。
    /// </summary>
    public class P10PassiveSkill_Property : SkillBase
    {
        protected FsUnitPropertyModifyConfig m_Config;
        protected FsBattleLogic RefBattle;
        protected int m_AppliedCounter = 0;           // 上次施加时使用的计数器值（回退缓存）
        protected bool m_Applied;                     // 是否已施加（防止未配对的 OnRemove 误回退/误飘）
        protected List<FsUnitLogic> m_AppliedTargets; // 上次施加的目标列表（计数器变化时重刷用）

#if UNITY_EDITOR
        private string BuildEquipmentSetPropertySnapshot()
        {
            if (Owner?.Property == null || m_Config.modifiers == null || m_Config.modifiers.Length == 0)
                return "<empty>";

            var values = new List<string>();
            foreach (var modifier in m_Config.modifiers)
            {
                if (modifier.IsTeamProperty || modifier.Property == FsUnitPropertyType.None)
                    continue;
                values.Add($"{modifier.Property}={Owner.Property.Get(modifier.Property)}");
            }
            return string.Join(",", values);
        }
#endif

        public override void OnInit(FsBattleLogic battle, SkillHandler handler, FsBattleSkillParameterData skillData)
        {

            base.OnInit(battle, handler, skillData);
            RefBattle = battle;
            var SkillParamData = (FsBattleSkillParameterData_DefaultSkill)skillData;
            if (SkillParamData?.PassiveData != null)
            {
                m_Config = SkillParamData.PassiveData.PropertyModifyConfig;
                battle.AddSkillTrigger(SkillParamData.PassiveData, this, Owner);
            }
        }

        public override void OnAdd(FsBattleLogic battle)
        {
            base.OnAdd(battle);
            // 默认目标：自己（属性修改被动只作用于自身，不依赖 FsTargetSelector）
            if (m_AppliedTargets == null || m_AppliedTargets.Count == 0)
            {
                if (Owner == null) return;
                m_AppliedTargets = new List<FsUnitLogic> { Owner };
            }
            m_AppliedCounter = GetPassiveCounter();
            m_Applied = true;
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(Key) && Key.StartsWith("SKI_EQ_", StringComparison.Ordinal))
                Debug.Log($"[EQSET][PROPERTY_APPLY_BEGIN] HeroID={Owner.HeroId} Unit={Owner.DisplayName} SkillKey={Key} Counter={m_AppliedCounter} Config={m_Config} Before=[{BuildEquipmentSetPropertySnapshot()}]");
#endif
            P10Ext.ApplyPropertySkillToTargets(battle, m_Config, null, m_AppliedTargets, 0, m_AppliedCounter, Key);
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(Key) && Key.StartsWith("SKI_EQ_", StringComparison.Ordinal))
                Debug.Log($"[EQSET][PROPERTY_APPLY_DONE] HeroID={Owner.HeroId} Unit={Owner.DisplayName} SkillKey={Key} TargetCount={m_AppliedTargets.Count} After=[{BuildEquipmentSetPropertySnapshot()}] Status=APPLIED");
#endif
        }

        public override void OnRemove(FsBattleLogic battle)
        {
            base.OnRemove(battle);
            if (!m_Applied) return;
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(Key) && Key.StartsWith("SKI_EQ_", StringComparison.Ordinal))
                Debug.Log($"[EQSET][PROPERTY_REMOVE_BEGIN] HeroID={Owner.HeroId} Unit={Owner.DisplayName} SkillKey={Key} Counter={m_AppliedCounter} Before=[{BuildEquipmentSetPropertySnapshot()}]");
#endif
            if (m_AppliedTargets != null)
            {
                for (int i = 0; i < m_AppliedTargets.Count; i++)
                {
                    var target = m_AppliedTargets[i];
                    if (target == null) continue;
                    P10Ext.RevertPropertySkillFinal(RefBattle, target, m_Config, m_AppliedCounter, Key);
                }
            }
            m_Applied = false;
            m_AppliedCounter = 0;
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(Key) && Key.StartsWith("SKI_EQ_", StringComparison.Ordinal))
                Debug.Log($"[EQSET][PROPERTY_REMOVE_DONE] HeroID={Owner.HeroId} Unit={Owner.DisplayName} SkillKey={Key} After=[{BuildEquipmentSetPropertySnapshot()}] Status=REVERTED");
#endif
        }

        /// <summary>属性技能：属性随计数器增减而刷新，特效只在计数器触发器（PCA/PCS 的 PassiveCounter 动作）成功时播；主触发器（act_property 空转 no-op）不播。</summary>
        public override bool ShouldPlayTriggerFx(P10TriggerData data)
        {
            return data?.actionData?.GetActionType() == ActionType.PassiveCounter;
        }

        public override void AddPassiveCounter(int amount)
        {
            // base 真正增减（含封顶封底）→ 按新值重施并只汇报净值
            base.AddPassiveCounter(amount);
            RefreshByCounter();
        }

        public override void SubPassiveCounter(int amount)
        {
            base.SubPassiveCounter(amount);
            RefreshByCounter();
        }

        public override int ConsumePassiveCounter(int amount)
        {
            int consumed = base.ConsumePassiveCounter(amount);
            RefreshByCounter();
            return consumed;
        }

        /// <summary>触发时刷新：以当前计数器对指定目标回退旧值并重施（同时缓存目标列表供计数器变化时重刷）</summary>
        public virtual void ApplyToTargets(FsBattleLogic battle, List<FsUnitLogic> targets)
        {
            if (m_Config.modifiers == null || m_Config.modifiers.Length == 0) return;
            if (targets == null || targets.Count == 0) return;

            int prevCounter = m_AppliedCounter;
            int newCounter = GetPassiveCounter();
            // 旧目标回退 + 新目标施加 + 按净值逐目标汇报一次；换目标时被丢弃的目标飘负向
            P10Ext.ApplyPropertySkillToTargets(battle, m_Config,
                m_Applied ? m_AppliedTargets : null, targets, prevCounter, newCounter, Key);

            m_AppliedTargets = targets;
            m_AppliedCounter = newCounter;
            m_Applied = true;
        }

        /// <summary>计数器变化后重施，飘字只汇报净值（可正可负）；净增量为 0 时不重施、不飘字。</summary>
        protected virtual void RefreshByCounter()
        {
            if (!m_Applied) return;
            int prevCounter = m_AppliedCounter;
            int newCounter = GetPassiveCounter();
            if (prevCounter == newCounter) return;

            m_AppliedCounter = newCounter;
            P10Ext.ApplyPropertySkillToTargets(RefBattle, m_Config, m_AppliedTargets, m_AppliedTargets,
                prevCounter, newCounter, Key);
        }
    }

    public class P10PassiveDamageCastSkill : P10Skill
    {
        public override void OnInit(FsBattleLogic battle, SkillHandler handler, FsBattleSkillParameterData skillData)
        {
            base.OnInit(battle, handler, skillData);
            
            var SkillParamData = (FsBattleSkillParameterData_DefaultSkill)skillData;

            if (SkillParamData?.PassiveData != null)
            {
                battle.AddSkillTrigger(SkillParamData.PassiveData, this, Owner);
            }
        }
    }
    
    
    public class P10Skill : SkillBase
    {
        public EquipmentSetActionContext EquipmentAction { get; private set; }

        private EquipmentSetActionContext CreateEquipmentAction(FsBattleLogic battle)
        {
            bool group = false;
            bool defense = false;
            InspectEquipmentActionNodes(StartEffectNodes, ref group, ref defense);
            InspectEquipmentActionNodes(AffectingNodes, ref group, ref defense);
            InspectEquipmentActionNodes(EndEffectNodes, ref group, ref defense);
            return new EquipmentSetActionContext(battle.NextEquipmentSetActionId(), Owner,
                IsAttackSkill, IsFinalSkill,
                EquipmentSetActionContext.IsCounterCast(SkillParamData, currentCastOrder?.parentSnapshot),
                group, defense);
        }

        private void InspectEquipmentActionNodes(IP10SkillEffectNode[] nodes, ref bool group, ref bool defense)
        {
            if (nodes == null) return;
            foreach (var node in nodes)
            {
                string key = node is P10SENode_FireMissile m ? m.NodeMissileKey
                    : node is P10SENode_FireMissileEject e ? e.NodeMissileKey : null;
                if (key == null) continue; // visual-only nodes do not deal damage
                var bullet = P10MissileNodeUtil.ResolveBulletInfo(this, key, out bool independent);
                if (bullet?.EffectType != BulletEffectType.DMG || bullet.DamageCfg == null
                    || bullet.DamageCfg.VarPct <= 0
                    || (bullet.DamageCfg.Tags & FsDamageInfoTag.IsDotDamage) != 0) continue;
                group |= EquipmentSetActionContext.IsGroupSelector(independent ? bullet.TargetSelectorCfg : GetTargetSelector());
                defense |= bullet.DamageCfg.PropType == P10PropType.SelfDef
                    || bullet.DamageCfg.PropType == P10PropType.SelfMagicDef;
            }
        }

        public IP10TargetSelect EffectRangeSelector { get; private set; }
        
        public IP10SkillEffectNode[] StartEffectNodes;
        public IP10SkillEffectNode[] AffectingNodes;
        public IP10SkillEffectNode[] EndEffectNodes;
        public List<FsUnitLogic> EffectTargets { get; private set; }= new();
        /// <summary>次级子弹（MissileKeySec）独立索敌的预选目标：施放瞬间由 SkillCastOrder 按次弹 [TAR] 选好并缓存。</summary>
        public List<FsUnitLogic> SecEffectTargets { get; private set; } = new();
        /// <summary>本技能的 AEC 是否真的发射了次级子弹节点（节点 key 与本行 MissileKeySec 一致）。</summary>
        public bool HasSecBulletNode { get; private set; }
        public P10SkillAnimatonData SkillData { get; private set; }

        public override void OnInit(FsBattleLogic battle, SkillHandler handler, FsBattleSkillParameterData data)
        {
            base.OnInit(battle, handler, data);

            // 1. 先尝试通过 SkillId 读取
            var skillData = battle.DataService.GetSkillData(data.Key , true );

            // 2. 读取失败，尝试通过 GroupKey 读取
            if (skillData == null && !string.IsNullOrEmpty(data.GroupKey))
            {
                skillData = battle.DataService.GetSkillDataByGroup(data.GroupKey, true)
                    ?? battle.DataService.GetSkillData(data.GroupKey, true);
            }

            if ( skillData == null ) 
            {
                FsDebug.LogError($"NotFind SkillData {data.Key} {data.GroupKey}");
            }

            SkillData = (P10SkillAnimatonData)skillData;

            //效果目标选择器
            // EffectRangeSelector =
            //     battle.P10DataService.CreateP10Selector(battle, Data.EffectRangeType, Data.EffectRangeConfig);

            {
                // 添加trigger - 优先使用 FsBattleSkillParameterData_DefaultSkill.PassiveInfo
                // else if (!string.IsNullOrEmpty(Data.TriggerCfg))
                // {
                //     // 兼容旧路径：使用 Data.TriggerCfg 索引 DRP10BattleTrigger
                //     var triggers = P10ConfigUtils.Split2ConfigArray(Data.TriggerCfg);
                //     foreach (var trigger in triggers)
                //     {
                //         battle.AddSkillTrigger(trigger, this, Owner);
                //     }
                // }
            }

            {
                //实例化效果节点
                int index = 0;

                var arr = P10ConfigUtils.Split2ConfigArray(SkillData.StartEffectNodeConfigs);
                StartEffectNodes = new IP10SkillEffectNode[arr.Length];
                index = 0;
                foreach ( var pairString in arr )
                {
                    var pair = P10ConfigUtils.Split2ConfigProperty(pairString);
                    var key = pair[0];
                    var cfg = pair[1];
                    var node = battle.P10DataService.CreateP10SENode(battle, key, cfg);
                    node.InitP10NodeConfig(battle, key, cfg);
                    StartEffectNodes[index++] = node;
                }

                var brr = P10ConfigUtils.Split2ConfigArray(SkillData.AffectNodeConfigs);
                AffectingNodes = new IP10SkillEffectNode[brr.Length];
                index = 0;
                foreach ( var pairString in brr )
                {
                    var pair = P10ConfigUtils.Split2ConfigProperty(pairString);
                    var key = pair[0];
                    var cfg = pair[1];
                    var node = battle.P10DataService.CreateP10SENode(battle, key, cfg);
                    node.InitP10NodeConfig(battle, key, cfg);
                    AffectingNodes[index++] = node;
                }

                var crr = P10ConfigUtils.Split2ConfigArray(SkillData.EndEffectNodeConfigs);
                EndEffectNodes = new IP10SkillEffectNode[crr.Length];
                index = 0;
                foreach ( var pairString in crr )
                {
                    var pair = P10ConfigUtils.Split2ConfigProperty(pairString);
                    var key = pair[0];
                    var cfg = pair[1];
                    var node = battle.P10DataService.CreateP10SENode(battle, key, cfg);
                    node.InitP10NodeConfig(battle, key, cfg);
                    EndEffectNodes[index++] = node;
                }

                // AEC 是否实际发射了本行声明的次级子弹（MissileKeySec）
                HasSecBulletNode = CalcHasSecBulletNode();
            }
        }

        /// <summary>是否有导弹节点实际发射本行声明的次级子弹（MissileKeySec）。</summary>
        private bool CalcHasSecBulletNode()
        {
            if (!(SkillParamData is FsBattleSkillParameterData_DefaultSkill def) || string.IsNullOrEmpty(def.MissileKeySec))
                return false;
            return HasNodeFiresMissile(StartEffectNodes, def.MissileKeySec)
                || HasNodeFiresMissile(AffectingNodes, def.MissileKeySec)
                || HasNodeFiresMissile(EndEffectNodes, def.MissileKeySec);
        }

        private static bool HasNodeFiresMissile(IP10SkillEffectNode[] nodes, string missileKey)
        {
            if (nodes == null || string.IsNullOrEmpty(missileKey)) return false;
            foreach (var node in nodes)
            {
                if (node is P10SENode_FireMissile m1 && m1.NodeMissileKey == missileKey) return true;
                if (node is P10SENode_FireMissileFx m2 && m2.NodeMissileKey == missileKey) return true;
                if (node is P10SENode_FireMissileEject m3 && m3.NodeMissileKey == missileKey) return true;
            }
            return false;
        }

        public int NodeIndex { get; private set; }
        /**运行中的节点 主要记录用来打断时停止节点*/
        public IP10SkillEffectNode RunningNode { get; private set; }
        public Vector3 CasterTargetPoint {
            get {
                if ( currentCastOrder != null && currentCastOrder.TargetCount > 0 )
                {
                    // Get average position of targert 
                    var pos = Vector3.zero;
                    foreach (var target in currentCastOrder.CastTargets)
                    {
                        pos += target.Position;
                    }
                    pos /= currentCastOrder.TargetCount;

                    return pos;
                }else {
                    return CasterOriginPoint;
                }
            }
        }
        public Vector3 CasterOriginPoint { get; set; }

        public FsUnitLogic CastTarget {
            get {
                if ( currentCastOrder != null && currentCastOrder.TargetCount > 0 )
                {
                    return currentCastOrder.CastTargets[0];
                }
                return null;
            }
        }

        private void CreatreFX( FsBattleLogic battle )
        {
            var fxAutoRemoveDuration = battle.P10DataService.GetBattleSetting().DefaultFxAutoRemoveDuration;
            
            if ( !string.IsNullOrEmpty(SkillData.CastSourceFxAtEffect) )
            {
                // 优先使用骨骼挂载
                if (!string.IsNullOrEmpty(SkillData.CastSourceFxBoneRef))
                {
                    battle.CreateFxEntity(
                        attachUnit: Owner,
                        fxBoneRef: SkillData.CastSourceFxBoneRef,
                        offsetX: SkillData.CastSourceOffsetX,
                        offsetY: SkillData.CastSourceOffsetY,
                        fx: SkillData.CastSourceFxAtEffect,
                        scale: 1f,
                        autoPlay: true,
                        castType: SkillData.CastType,
                        targetUnit: CastTarget,
                        AutoRemoveTime: fxAutoRemoveDuration
                    );
                }
                else
                {
                    // 降级到世界坐标方式
                    var fxLocalPos = new Vector3(SkillData.CastSourceOffsetX, SkillData.CastSourceOffsetY, 0);
                    var fxWorldPos = Owner.GetLocalPosition2World(fxLocalPos);
                    var fxAngleEulerWorld = Owner.Euler;

                        if (SkillData.CastType == P10SkillEffectCastType.TowardTarget)
                        {
                            // 向目标旋转
                            var from = fxWorldPos;
                            var end = CastTarget.GetBeHitPosition();
                            from.z = end.z;
                            var toward = end - from;

                            fxAngleEulerWorld = new Vector3(0, 0, Mathf.Atan2(toward.y, toward.x) * Mathf.Rad2Deg);
                        }

                            battle.CreateFxEntity(SkillData.CastSourceFxAtEffect, 1f, fxWorldPos, fxAngleEulerWorld, true, fxAutoRemoveDuration);
                }
            }
            if ( !string.IsNullOrEmpty(SkillData.CastFxAtWorld) )
            {
                // 世界坐标特效：配置按「我方视角」书写，敌方施法者由 CreateSkillWorldFx 统一镜像 X
                P10Ext.CreateSkillWorldFx(battle, Owner, SkillData.CastFxAtWorld,
                    SkillData.CastWorldOffsetX, SkillData.CastWorldOffsetY, 1f, fxAutoRemoveDuration);
            }

        }
        
        protected override void OnEnterFlowState(FsBattleLogic battle, SkillFlow preState)
        {
            base.OnEnterFlowState(battle, preState);
            switch (State)
            {
                case SkillFlow.None:
                    break;
                case SkillFlow.StartCast:
                    // 只有主动技能（Attack / Final）才加速，被动技能保持原速
                    AttackSpeedFactor = IsAttackSkill ? Owner.GetAttackSpeedFactor() : 1.0f;

                    #if UNITY_EDITOR
                    if (EquipmentSetRuntime.TraceEnabled && Owner != null && Owner.HeroId == 1012003 && IsAttackSkill)
                    {
                        int attackSpeedRaw = Owner.Property.Get(FsUnitPropertyType.AttackSpdPct);
                        UnityEngine.Debug.Log($"[EQSET][ATTACK_INTERVAL_AUDIT] Phase=SkillStart HeroID={Owner.HeroId} UnitID={Owner.Id} BattleFrame={battle.FrameIndex} SkillKey={Key} AttackSpeedRaw={attackSpeedRaw} SpeedFactor={AttackSpeedFactor} ExpectedFactor={Owner.GetAttackSpeedFactor()} Result={(UnityEngine.Mathf.Abs(AttackSpeedFactor - Owner.GetAttackSpeedFactor()) <= 0.0001f ? "PASS" : "FAIL")}");
                    }
                    #endif

                    //重置技能状态缓存
                    EffectTargets.Clear();
                    SecEffectTargets.Clear();
                    foreach (var node in StartEffectNodes)
                    {
                        node.Reset(battle,this);
                    }
                    foreach (var node in AffectingNodes)
                    {
                        node.Reset(battle,this);
                    }
                    foreach (var node in EndEffectNodes)
                    {
                        node.Reset(battle,this);
                    }
                    // 如果是堆叠技能，从缓存池中，获取技能释放目标
                    if (IsStackSkill) 
                    {
                        // 从缓存池中，获取技能释放目标
                        if ( CastOrders.Count > 0 )
                        {
                            currentCastOrder = CastOrders[0];
                            CastOrders.RemoveAt(0);
                        }else{
                            currentCastOrder = null;
                            ChangeFlowState(battle,SkillFlow.None);
                            return;
                        }
                    }

                    if ( currentCastOrder == null )
                    {
                        ChangeFlowState(battle,SkillFlow.None);
                        return;
                    }
                    EquipmentAction = CreateEquipmentAction(battle);
                    currentCastOrder.EquipmentAction = EquipmentAction;
                    Owner.EquipmentSets?.BeginAction(EquipmentAction);
                    

                    break;
                case SkillFlow.StartEffect:
                    CasterOriginPoint = Owner.Position;
                    NodeIndex = 0;
                    //这个阶段中 EffectTargets只包含目标
                    EffectTargets.Clear();
                    // if(CastTarget!=null)
                    //     EffectTargets.Add(CastTarget);
                    EffectTargets.AddRange(currentCastOrder.CastTargets);
                    // 次级子弹独立索敌目标（施放瞬间已预选到 order.SecCastTargets）
                    SecEffectTargets.Clear();
                    if (currentCastOrder.SecCastTargets != null)
                        SecEffectTargets.AddRange(currentCastOrder.SecCastTargets);
                    ResetCastCoolDown();
                    // Owner.ReceiveMp( Data.AddMp - Data.CostMp);

#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle, $"┌────────────────────────【技能效果开始】 Skill:{SkillParamData.Key} Source:{Owner.DisplayName} Targets:{string.Join(",", EffectTargets.Select(t => t.DisplayName))} ────────────────────────┐");
#endif

                    var mpUseInfo = FsMpUseInfo.Create(MpUseType.UseForSkillCost, this , CostMp , Owner, Owner) ;
                    // info 生命周期由 ProcessMpUse 统一管理（内部已回收），调用方不再 Remove，避免池内重复引用
                    battle.ProcessMpUse(mpUseInfo, currentCmd);

                    if ( !IsPassive )
                    {
                        // 主动技能会主动播放动画
                        Owner.PlayAnimation(SkillData.StartAnimation);
                    }
                    
                    // if (!string.IsNullOrEmpty(Data.CastTargetFxAtEffect))
                    // {
                    //     battle.CreateFxEntity(Data.CastTargetFxAtEffect,1f,CastTargetPosition,Owner.Euler).Kill();
                    // }
                    break;
                case SkillFlow.Affecting:
                    //这个阶段中 EffectTargets 选择器生效
                    CreatreFX(battle);
                    NodeIndex = 0;
                    EffectTargets.Clear();
                    EffectTargets.AddRange(currentCastOrder.CastTargets);
                    // 次级子弹独立索敌目标（施放瞬间已预选到 order.SecCastTargets）
                    SecEffectTargets.Clear();
                    if (currentCastOrder.SecCastTargets != null)
                        SecEffectTargets.AddRange(currentCastOrder.SecCastTargets);
                    //TODO 技能强化模块 比如肉鸽等会让技能目标数不断提高 这里等于就要实现一个Selector的修改器  原生+修改器共同作用返回实际结果
                    // EffectRangeSelector.Select(battle, Owner, CastTargetPosition, EffectTargets);
                    break;
                case SkillFlow.EndEffect:
                    //这个阶段中 EffectTargets 选择器单位保留
                    NodeIndex = 0;
                    break;
                case SkillFlow.EndCast:
                    mpUseInfo = FsMpUseInfo.Create(MpUseType.RecoverFromSkillResume, this , AddMp , Owner, Owner) ;
                    // info 生命周期由 ProcessMpUse 统一管理（内部已回收），调用方不再 Remove
                    battle.ProcessMpUse(mpUseInfo, currentCmd);
                    break;
                case SkillFlow.Finish:
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle, $"└────────────────────────【技能效果结束】 Skill:{SkillParamData.Key} Source:{Owner.DisplayName} ────────────────────────┘");
#endif
                    var evt = GameEvent.Create<GE_AnyUnitFinishSkill>(currentCmd);
                    evt.Source = Owner;
                    evt.Skill = this;
                    evt.Order = currentCastOrder;
                    evt.RaiseToBattle(battle);
                    evt.Recycle();

                    var completedAction = EquipmentAction;
                    EquipmentAction = null;
                    if (completedAction != null) Owner.EquipmentSets?.EndAction(completedAction);
                    SkillCastOrder.Remove(currentCastOrder);

                    if ( IsStackSkill && CastOrders.Count > 0 )
                    {
                        ChangeFlowState(battle,SkillFlow.StartCast);
                    }
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        protected void ProcessNodes(FsBattleLogic battle, FsCmd cmd, IP10SkillEffectNode[] nodes,SkillFlow next)
        {
            if (NodeIndex >= nodes.Length)
            {
                RunningNode = null;
                ChangeFlowState(battle, next);
            }
            else
            {
                var currentNode = nodes[NodeIndex];
                var rt = currentNode.Frame(battle, this, cmd);
                if (rt == P10SENodeStatus.Finish)
                {
                    RunningNode = null;
                    NodeIndex++;
                    if (NodeIndex >= nodes.Length)
                        ChangeFlowState(battle, next);
                }
                else if (rt == P10SENodeStatus.Stop)
                {
                    RunningNode = null;
                    ChangeFlowState(battle, SkillFlow.EndCast);
                }
                else if (rt == P10SENodeStatus.Running)
                {
                    RunningNode = currentNode;
                }
            }
        }

        protected IP10SkillEffectNode[] GetStateNodes()
        {
            switch (State)
            {
                case SkillFlow.StartEffect:
                    return StartEffectNodes;
                case SkillFlow.Affecting:
                    return AffectingNodes;
                case SkillFlow.EndEffect:
                    // PositionManager 开启 + 近战 → 忽略 EndEffectNodes (回退移动由 PositionManager 控制)
                    if (Owner.RefBattle.P10DataService.GetBattleSetting().IsPositionManagerEnabled
                        && Owner.IsMelee)
                        return System.Array.Empty<IP10SkillEffectNode>();
                    return EndEffectNodes;
            }
            return null;
        }
        
        protected override SkillFlow OnFlowStateFrame(FsBattleLogic battle, FsCmd cmd)
        {
            switch (State)
            {
                case SkillFlow.None:
                    break;
                case SkillFlow.StartCast:
                    if (StateTimer >= SkillData.StartTime)
                        ChangeFlowState(battle, SkillFlow.StartEffect);
                    break;
                case SkillFlow.StartEffect:
                    ProcessNodes(battle,cmd,GetStateNodes(),SkillFlow.Affecting);
                    break;
                case SkillFlow.Affecting:
                    ProcessNodes(battle,cmd,GetStateNodes(),SkillFlow.EndEffect);
                    break;
                case SkillFlow.EndEffect:
                    ProcessNodes(battle,cmd,GetStateNodes(),SkillFlow.EndCast);
                    break;
                case SkillFlow.EndCast:
                    ChangeFlowState(battle, SkillFlow.Finish);
                    break;
                case SkillFlow.Finish:
                    ChangeFlowState(battle, SkillFlow.None);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }

            return State;
        }

        protected override void StopLastEffect(FsBattleLogic battle, SkillFlow preState)
        {
            base.StopLastEffect(battle, preState);
            RunningNode?.Stop(battle,this);
        }

        public override void CleanOnWaveEnd(FsBattleLogic battle, FsCmd cmd)
        {
            base.CleanOnWaveEnd(battle, cmd);

            NodeIndex = 0;
            EffectTargets.Clear();
            SecEffectTargets.Clear();
            foreach (var node in StartEffectNodes)
            {
                node.Reset(battle,this);
            }
            foreach (var node in AffectingNodes)
            {
                node.Reset(battle,this);
            }
            foreach (var node in EndEffectNodes)
            {
                node.Reset(battle,this);
            }
        }
    }
}
