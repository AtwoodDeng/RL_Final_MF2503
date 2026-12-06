using System;
using System.Linq;
using Game.Hotfix;
using UnityEngine;

namespace FrameSyncBattle
{
    public enum SkillCastRule
    {
        /// <summary>
        /// 无
        /// </summary>
        None = 0,
        Always = 1,
        /// <summary>
        /// 概率
        /// </summary>
        Poperbility = 2,
        /// <summary>
        /// 计数器
        /// </summary>
        Counter = 3,
        /// <summary>
        /// 条件-
        /// </summary>
        Condition = 4,
    }

    public enum SkillCastCondition
    {
        None = 0,
        Always = 1,
        HasDebuff = 11,
        HasGoodBuff = 12,
    }

    public struct SkillCastTriggerResult
    {
        public bool[] result;

        static public SkillCastTriggerResult GetAllPass( int count )
        {
            SkillCastTriggerResult result = new SkillCastTriggerResult{result = new bool[count]};
            for (int i = 0; i < count; i++)
            {
                result.result[i] = true;
            }
            return result;
        }

        static public SkillCastTriggerResult GetAllFail( int count )
        {
            SkillCastTriggerResult result = new SkillCastTriggerResult{result = new bool[count]};
            for (int i = 0; i < count; i++)
            {
                result.result[i] = false;
            }
            return result;
        }

        override public string ToString()
        {
            return $"SkillCastTriggerResult [{string.Join(",", result)}]";
        }
    }


    public struct FsSkillCastInfo
    {
        public string SkillId;
        // public SkillCastRule CastRule;
        // public int RuleInt1;

        public void Reset() 
        {
            SkillId = "";
            // CastRule = SkillCastRule.None;
            // RuleInt1 = 0;
        }

        public static FsSkillCastInfo Parse(string config )
        {
            FsSkillCastInfo info = new FsSkillCastInfo();

            var parts = P10ConfigUtils.Split2ConfigProperty(config);
            if ( parts.Length == 1 )
            {
                info.SkillId = parts[0];
            }

            return info;

        }
        override public string ToString()
        {
            return $"[SKI][{SkillId}]";
        }

    }

    public struct FsSkillCastInfoConfig
    {
        public FsSkillCastInfo[] skillCastInfo;

        public bool IsNull()
        {
            return skillCastInfo == null || skillCastInfo.Length == 0;
        }

        public static FsSkillCastInfoConfig Parse(string config )
        {
            FsSkillCastInfoConfig info = new FsSkillCastInfoConfig();

            var parCfg = P10ConfigUtils.P10ParseConfig(config,P10ConfigUtils.P10SkillCastConfigTag);

            if ( parCfg == null || parCfg.Length != 1 )
            {
                FsDebug.LogError($"FsSkillCastInfo Parse Error: {config}");
                return info;
            }

            info.skillCastInfo = new FsSkillCastInfo[parCfg.Length];
            for (int i = 0; i < parCfg.Length; i++)
            {
                info.skillCastInfo[i] = FsSkillCastInfo.Parse(parCfg[i]);
            }


            return info;
        }

        override public string ToString()
        {
            return $"[SkillCastInfoConfig] [{string.Join(",", skillCastInfo)}]";
        }

    }

    public class SkillCaster
    {
        public FsSkillCastInfo info;
        public int skillCasterCounter;

        /// <summary>[SKI] 引用未解析到技能的一次性告警标记（避免按触发次数刷屏）</summary>
        private bool m_MissingSkillLogged;
        /// <summary>[SKI] 解析到非被动技能的一次性告警标记</summary>
        private bool m_NonPassiveSkillLogged;

        static public SkillCaster CreateSkillCaster( FsBattleLogic battle, FsSkillCastInfo info ) 
        {
            return new SkillCaster{info = info, skillCasterCounter = 0 };
        }

        public bool CheckBasicResult(FsBattleLogic battle , FsDamageInfo dmgInfo , int index )
        {
            return true;
            // switch (info.CastRule)
            // {
            //     case SkillCastRule.Always:
            //         return true;
            //     case SkillCastRule.Poperbility:
            //         var rand = battle.RandomGen.Next(0,1000);
            //         return rand <= info.RuleInt1;
            //     case SkillCastRule.Counter:
            //         skillCasterCounter = ( skillCasterCounter + 1 ) % info.RuleInt1;
            //         return skillCasterCounter == 0;
            //     case SkillCastRule.Condition:
            //          var condition = (SkillCastCondition)info.RuleInt1;
            //          switch (condition)
            //          {
            //             case SkillCastCondition.Always:
            //                 return true;
            //             case SkillCastCondition.HasDebuff:
            //                 return dmgInfo.CastBadBuff(battle, index);
            //             case SkillCastCondition.HasGoodBuff:
            //                 return dmgInfo.CastGoodBuff(battle, index);
            //             default:
            //                 return false;
            //          }
            //     default:
            //         return false;
            // }
            
        }

        
        public SkillCastTriggerResult CheckDamage(FsBattleLogic battle, FsDamageInfo dmgInfo )
        {
            var dmgCount = dmgInfo.GetHitDamageCount();
            SkillCastTriggerResult result = new SkillCastTriggerResult{result = new bool[dmgCount]};

            for (int i = 0; i < dmgCount; i++)
            {
                result.result[i] = CheckBasicResult(battle , dmgInfo , i );
            }
            return result;

        }

        /// <summary>
        /// 解析 [SKI] 引用的技能 Key：
        ///   1) 施放者已持有的具体技能 Key → 原值直取（存量配置零回归的快路径）；
        ///   2) 未命中 → 按技能组 Key（SKIG_*）用施放者 HeroId + 当前星级解析为具体技能 Key
        ///      （沿用 HeroStarGroupSkillMap → GroupKeyToFirstSkillMap 回退，与 AddInitSkillGroup 同一套解析）。
        /// 解析失败返回原值（调用方 FindById 自然失败，行为与改动前一致）。
        /// </summary>
        public static string ResolveCastSkillId(FsBattleLogic battle, FsUnitLogic unit, string skillRef)
        {
            if (string.IsNullOrEmpty(skillRef) || battle == null || unit == null || unit.SkillHandler == null)
                return skillRef;

            // 1) 具体技能 Key 直取（既有路径，逐条行为不变）
            if (unit.SkillHandler.FindById(skillRef) != null)
                return skillRef;

            // 2) 作为技能组 Key 解析（解析不到则回退原值）
            var resolved = battle.DataService.ResolveSkillKeyByGroup(
                skillRef, unit.HeroId, unit.Property.Get(FsUnitPropertyType.Star));

            return string.IsNullOrEmpty(resolved) ? skillRef : resolved;
        }

        public bool CastPasvSkill(FsBattleLogic battle, FsCmd cmd, FsUnitLogic unit , FsLinkableInfo parentInfo )
        {
            if (string.IsNullOrEmpty(info.SkillId) || unit == null || unit.SkillHandler == null )
            {
                return false;
            }

            // Break（禁止被动触发）兜底：部分特殊触发链（TriggerYellow / SingleBuff 等）
            // 不经过 TriggerBase 的单位检查，直接调用此入口；统一在这里按施放者拦截，
            // 避免目标身上有“眩目”类 [DIS]{4} 时仍能放出被动。
            if (!unit.CanPassive())
            {
                return false;
            }

            // [SKI] 引用解析：具体技能 Key 直取，未命中再按技能组 Key(SKIG_*) 解析
            var skillId = ResolveCastSkillId(battle, unit, info.SkillId);
            var skill = unit.SkillHandler.FindById(skillId);

            if (skill == null)
            {
                // 一次性告警：历史上这里完全静默，配表填了组 Key / 错 Key 都无从排查
                if (!m_MissingSkillLogged)
                {
                    m_MissingSkillLogged = true;
                    FsDebug.LogWarning($"[SKI] 未找到技能：{info.SkillId}（解析后 {skillId}，单位 {unit.ViewModel}），本次施放跳过。" +
                                       $"act_skill 只能施放施放者【已持有】的技能；填技能组 Key 时请确认该英雄的 HeroId/星级映射存在。");
                }
                return true;
            }

            if (!skill.IsPassive) // only deal  passive skill
            {
                if (!m_NonPassiveSkillLogged)
                {
                    m_NonPassiveSkillLogged = true;
                    FsDebug.LogWarning($"[SKI] 目标不是被动技能：{info.SkillId}（解析后 {skill.Key}，type={skill.SkillType}），" +
                                       $"act_skill 只施放被动(type 3) / 触发型被动(type 4)，本次施放跳过。");
                }
                return true;
            }

            var order = unit.TargetSelectAI.TryCastSkill(battle, unit, skill , parentInfo );

            if ( order != null )
            {
                skill.TryCast(battle, order );
            }
            return true;
        }

        public void CastPasvSkillByDamage( FsBattleLogic battle , FsCmd cmd, FsUnitLogic unit , FsDamageInfo damageInfo, FsLinkableInfo chain = null )
        {
            var triggerResult = CheckDamage(battle, damageInfo);

            for (int i = 0; i < triggerResult.result.Length; i++)
            {
                if (triggerResult.result[i])
                {
                    // chain 为触发动作器构建的非池化链快照（damageInfo 是池化对象，异步施放需经快照上溯）
                    CastPasvSkill(battle, cmd, unit , chain ?? damageInfo);
                }
            }
        }
    }

}