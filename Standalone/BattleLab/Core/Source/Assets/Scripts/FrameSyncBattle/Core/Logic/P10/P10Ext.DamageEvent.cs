using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using System.Text.RegularExpressions;
using System;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10Ext 分块（partial）：DMG 事件应用、被动技能特效播放与触发器特效目标解析。
    /// 由 P10Ext.cs 按功能区拆分而来（原行 1523 - 1645），代码内容未做改动。
    /// </summary>
    public static partial class P10Ext
    {
        /// <summary>
        /// 应用 [DMG] 配置到友方全队 —— 每个存活友方单位各受一次伤害/回血（Source=null）。
        /// 伤/疗由 VarPct 正负决定（VarPct<0 为回血），并在结果事件中标记 IsHeal 供表现层播不同特效。
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="dmgProp">[DMG] 伤害/回血配置（[DMG]{PropType#VarPct#DmgCnt#DamageType#Tags}）</param>
        public static void ApplyP10BattleDMG(FsBattleLogic battle,P10DamageProp dmgProp,P10EventInfo resultInfo = null,bool showResult = false)
        {
            if (dmgProp == null) return;

            var targets = new List<FsUnitLogic>();
            battle.EntityService.CollectAlivePlayerUnits(targets);

            foreach (var target in targets)
            {
                if (target == null || target.IsDead || target.IsRemoved) continue;
                var info = FsDamageInfo.CreateP10Damage(null, null, target, dmgProp);
                battle.ProcessDamage(info, battle.GetCurrentCmd(), null, null);
            }

            // 通知表现层：
            // 1. FsBattleUIUnity 继续根据 IsHeal 播全队伤/疗特效；
            // 2. Adventure 传 showResult=true 时，BattleCommonUI 额外按与 PMO 一致的
            //    “图标 + 简称：数值”样式生成 ChatView 结算条。
            var ids = new List<int>(targets.Count);
            foreach (var u in targets)
            {
                if (u != null && !u.IsRemoved)
                    ids.Add(u.Id);
            }

            var evt = GameEvent.Create<GE_BattlePhase_LootDMG>(battle.GetCurrentCmd());
            evt.AffectedUnitIds = ids;
            evt.IsHeal = dmgProp.VarPct < 0;
            evt.ShowResult = showResult;
            evt.VarPct = dmgProp.VarPct;
            evt.PropType = dmgProp.PropType;
            evt.ResultDesc = resultInfo?.Desc ?? string.Empty;
            evt.RaiseToBattle(battle);
            evt.Recycle();
        }

        #region 技能世界坐标特效（阵营镜像）

        /// <summary>
        /// 解析技能「世界坐标特效」的落点（<c>CastFxAtWorld</c> / <c>sn_effect_world</c>）。
        ///
        /// 配置约定：<c>CastWorldOffsetX/Y</c> 与 <c>sn_effect_world#fx&amp;x&amp;y</c> 的 X/Y 一律按「我方视角」书写
        /// （+X = 朝敌方方向，-X = 朝我方后排），镜像轴 = 世界 x=0。
        /// 敌方（<see cref="BattleUnitTeam.Enermy"/>）施法时把 X 取反，使同一份技能配置在双方都落到对方半场：
        /// 例如 blue 大招配置 x=+5，我方放落在世界 x=+5，敌方（英雄对决/测试场景的敌方英雄）放落在世界 x=-5。
        ///
        /// Y 不镜像：敌方单位 Euler=(0,180,0) 是绕 Y 的旋转，Y 方向不变。
        /// 注意：骨骼挂载 / <c>CastSourceFxAtEffect</c> 降级 / 导弹起点等走
        /// <see cref="FsUnitLogic.GetLocalPosition2World"/> 或骨骼旋转，本身已按朝向镜像，不要走本方法，避免二次翻转。
        /// </summary>
        public static Vector3 ResolveSkillWorldFxPosition(BattleUnitTeam team, float offsetX, float offsetY)
        {
            float mirrorX = team == BattleUnitTeam.Enermy ? -1f : 1f;
            return new Vector3(offsetX * mirrorX, offsetY, 0f);
        }

        /// <summary>同上，按施法者阵营取值；caster 为空时按我方处理（不镜像）。</summary>
        public static Vector3 ResolveSkillWorldFxPosition(FsUnitLogic caster, float offsetX, float offsetY)
        {
            return ResolveSkillWorldFxPosition(caster != null ? caster.TeamID : BattleUnitTeam.None, offsetX, offsetY);
        }

        /// <summary>
        /// 统一创建技能「世界坐标特效」：位置按施法者阵营镜像 X，朝向沿用施法者 Euler
        /// （敌方 Euler=(0,180,0)，特效模型本身已随朝向翻转，这里不再二次处理旋转）。
        /// </summary>
        public static FsFxEntityLogic CreateSkillWorldFx(
            FsBattleLogic battle,
            FsUnitLogic caster,
            string fx,
            float offsetX,
            float offsetY,
            float scale = 1f,
            float autoRemoveTime = -1f)
        {
            if (battle == null || string.IsNullOrEmpty(fx)) return null;

            var worldPos = ResolveSkillWorldFxPosition(caster, offsetX, offsetY);
            var euler = caster != null ? caster.Euler : Vector3.zero;
#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle,
                $"[WorldFx] caster={caster?.DisplayName ?? "null"} cfg=({offsetX},{offsetY}) -> world=({worldPos.x:0.###},{worldPos.y:0.###})");
#endif
            return battle.CreateFxEntity(fx, scale, worldPos, euler, true, autoRemoveTime);
        }

        #endregion

        /// <summary>
        /// 被动技能 FX：按 skillKey 查 P10SkillAnimatonData，Key 查不到时回退按 groupKey 查（与 P10Skill.OnInit 一致）。
        /// 逻辑层直接调 battle.CreateFxEntity；source 必须有，target 可空（TowardTarget 时退化为 source.Euler）。
        /// </summary>
        public static void PlayPassiveSkillFx(FsBattleLogic battle, FsUnitLogic source, FsUnitLogic target, string skillKey, string groupKey)
        {
            if (source != null && source.IsTeamHost) source = target;
            if (source == null || string.IsNullOrEmpty(skillKey)) return;

            var skillData = battle.DataService.GetSkillData(skillKey, true) as P10SkillAnimatonData;
            if (skillData == null && !string.IsNullOrEmpty(groupKey))
            {
                skillData = battle.DataService.GetSkillDataByGroup(groupKey, true) as P10SkillAnimatonData;
            }
            if (skillData == null || string.IsNullOrEmpty(skillData.CastSourceFxAtEffect)) return;

            var fxAutoRemoveDuration = battle.P10DataService.GetBattleSetting().DefaultFxAutoRemoveDuration;

            if (!string.IsNullOrEmpty(skillData.CastSourceFxBoneRef))
            {
                battle.CreateFxEntity(
                    attachUnit: source,
                    fxBoneRef: skillData.CastSourceFxBoneRef,
                    offsetX: skillData.CastSourceOffsetX,
                    offsetY: skillData.CastSourceOffsetY,
                    fx: skillData.CastSourceFxAtEffect,
                    scale: 1f,
                    autoPlay: true,
                    castType: skillData.CastType,
                    targetUnit: target,
                    AutoRemoveTime: fxAutoRemoveDuration
                );
            }
            else
            {
                var fxLocalPos = new Vector3(skillData.CastSourceOffsetX, skillData.CastSourceOffsetY, 0);
                var fxWorldPos = source.GetLocalPosition2World(fxLocalPos);
                var fxAngleEulerWorld = source.Euler;

                if (skillData.CastType == P10SkillEffectCastType.TowardTarget && target != null)
                {
                    var from = fxWorldPos;
                    var end = target.GetBeHitPosition();
                    from.z = end.z;
                    var toward = end - from;
                    fxAngleEulerWorld = new Vector3(0, 0, Mathf.Atan2(toward.y, toward.x) * Mathf.Rad2Deg);
                }

                battle.CreateFxEntity(skillData.CastSourceFxAtEffect, 1f, fxWorldPos, fxAngleEulerWorld, true, fxAutoRemoveDuration);
            }

            if (!string.IsNullOrEmpty(skillData.CastFxAtWorld))
            {
                // 世界坐标特效：配置按「我方视角」书写，敌方施法者由 CreateSkillWorldFx 统一镜像 X
                CreateSkillWorldFx(battle, source, skillData.CastFxAtWorld,
                    skillData.CastWorldOffsetX, skillData.CastWorldOffsetY, 1f, fxAutoRemoveDuration);
            }
        }

        /// <summary>从触发上下文（parentInfo）解析目标单位（FsUnitLogic），TowardTarget 特效朝向用；无目标返回 null。</summary>
        public static FsUnitLogic ResolveTriggerFxTarget(FsLinkableInfo info)
        {
            if (info == null) return null;
            switch (info.GetInfoType())
            {
                case LinkableInfoType.Damage:           return (info as FsDamageInfo)?.Target;
                case LinkableInfoType.MpUse:            return (info as FsMpUseInfo)?.Target;
                case LinkableInfoType.Armor:            return (info as FsArmorInfo)?.Target;
                case LinkableInfoType.Buff:             return (info as FsBuffCastInfo)?.Target;
                case LinkableInfoType.BuffSingleCaster: return (info as FsBuffSingleCasterInfo)?.Target;
                case LinkableInfoType.DamageSingle:     return (info as FsDamageSingleInfo)?.Target;
                default:                                return null;
            }
        }

        /// <summary>
        /// 为指定单位列表添加技能选择中的技能，并发送通知事件
        /// 通用的添加技能接口：调用 SkillHandler.AddSkillSelection + 发送 info 事件
        /// 参考 ApplyP10BattlePMO 的模式（apply + send info）
        /// </summary>
        /// <param name="battle">战斗逻辑实例</param>
        /// <param name="units">目标单位列表</param>
        /// <param name="skillSelectionKey">技能选择 Key</param>
    }
}
