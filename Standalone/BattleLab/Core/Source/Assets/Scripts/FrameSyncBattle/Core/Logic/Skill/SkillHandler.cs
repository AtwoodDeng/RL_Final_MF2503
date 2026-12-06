using Game.Hotfix;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FrameSyncBattle
{
     public partial class SkillHandler : IFsUnitLogicHandler
    {
        protected FsLinkedList<SkillBase> SkillList = new();
        public FsLinkedList<string> SkillSelectionKeys = new();
        public HashSet<string> ConsumedSkillGroups = new();
        protected SkillBase castSkill;
        public SkillBase CastingSkill => castSkill;
        public SkillCastOrder SkillOrder => castSkill?.currentCastOrder;

        public SkillHandler(FsUnitLogic owner)
        {
            this.Owner = owner;

        }

        public FsUnitLogic Owner { get; private set; }


        #region  Focus Skill
        /// <summary>
        /// 
        /// </summary>
        /// <param name="order"></param>
        /// <returns> true if success, false if fail </returns>
        public bool StartCast(SkillCastOrder order)
        {
            var skill = FindById(order.SkillId);
            if ( skill != null )
            {
                SetCastingSkill(skill);
                skill.currentCastOrder = order;
                return true;
            }
            return false;
        }

        // TODO : 实现这个接口，当由连招的时候结束当前的skill 并且接上下一个skill 
        public void CleanAndCastNextSkill(FsBattleLogic battle)
        {
            // 目前只是结束
            CleanCastingSkill(battle);

        }

        public void CleanCastingSkill(FsBattleLogic battle)
        {
            if ( castSkill != null )
            {
                castSkill.Stop(battle);
            }
            castSkill = null;
        }

        /// <summary>
        /// 打断所有正在施放的技能（用于死亡等情况）
        /// </summary>
        public void InterruptAllCastingSkills(FsBattleLogic battle, FsCmd cmd)
        {
            // 打断当前正在施放的技能
            if (castSkill != null)
            {
                castSkill.InterruptCast(battle, cmd);
                castSkill = null;
            }

            // 遍历所有技能列表，打断任何正在施放的技能
            SkillList.ForEach((skill) =>
            {
                if (skill.IsCasting())
                {
                    skill.InterruptCast(battle, cmd);
                }
            });
        }
        public void SetCastingSkill(SkillBase skill)
        {
            castSkill = skill;
        }
        
        public SkillBase GetCastingSkill()
        {
            return castSkill;
        }

        #endregion

        #region  Skill API 

        public bool HasSkillSelection(string key)
        {
            return SkillSelectionKeys.Contains(key);
        }
        public FsLinkedList<string> GetAllSkillSelectionId()
        {
            return SkillSelectionKeys;
        }
        public FsLinkedList<SkillBase> GetSkills()
        {
            return SkillList;
        }

        public SkillBase GetAttack()
        {
            return GetSkill(P10BattleSkillType.Attack);
        }

        public SkillBase GetFinalSkill()
        {
            return GetSkill(P10BattleSkillType.Final);
        }

        public SkillBase GetSkill(P10BattleSkillType type)
        {
            return Find(( skill => skill.SkillType == type ));
        }


        /// <summary>
        /// 添加初始化的skill, 用skill key 添加
        /// </summary>
        /// <param name="battle"></param>
        /// <param name="key"></param>
        // public void AddInitSkill(FsBattleLogic battle, FsBattleSkillParameterData data)
        // {
        //     if ( data == null ) return;
            
        //     var settings = battle.P10DataService.GetBattleSetting();

        //     // if ( battle.EntityService.IsEnermy(Owner.TeamID, BattleUnitTeam.Player) )
        //     // {
        //     //     AddSkillByData(battle, data);
        //     // } else 
        //     // {
        //     //     if ( settings.IsLearnFinalBySkillSelection && data.IsFinalSkill ) return;
        //     //     if ( settings.IsLearnPasvBySkillSelection && data.IsPassive ) return;
        //     //     AddSkillByData(battle, data);
        //     // }
        // }

        public void AddSkillByData(FsBattleLogic battle, FsBattleSkillParameterData data)
        {
            AddSkillByDataInternal(battle, data, new HashSet<string>());
        }

        /// <summary>
        /// R2：把"目标技能是团队技能"的修正型技能一并升格为团队被动。
        ///
        /// 4 个技能选择模板（tmpl_mod_dmg / tmpl_cast_buff / tmpl_mod_buff / tmpl_mod_single_buff）
        /// 生成的技能都继承 <see cref="FsSkillParameterData_SingleUnit"/>，共同作用域是
        /// 「**持有者本人**发出的行为」——见 SkillDamageInfoModifier / SkillBuffCaster /
        /// SkillBuffModifier / SkillSingleBuffModifier 里统一的 `Source == this.Owner` 校验。
        ///
        /// 一旦目标技能挂到了队伍虚拟宿主（SkillType 6/7），该技能的伤害/行为的 Source 就是宿主，
        /// 而修正卡仍留在各单位身上 ⇒ `Source == Owner` 恒不成立，**静默失效**（不报错、不生效）。
        /// 因此这里把修正卡自身也改判为团队技能，交给既有 SkillType 路由挂到宿主。
        ///
        /// 只改运行期的技能参数对象（按 Key 缓存、幂等），不影响配表，也不影响已登记的技能工厂类型
        /// （工厂类型在数据加载期按 SkillType 记录，此处发生在挂载期）。
        /// targetSkill == ALL 时归属不明确（对所有技能生效），保持原归属不动。
        /// </summary>
        private static void PromoteToTeamIfTargetsTeamSkill(FsBattleLogic battle, FsBattleSkillParameterData data)
        {
            if (data.IsTeamSkill) return;
            if (!(data is FsSkillParameterData_SingleUnit singleUnit)) return;
            if (singleUnit.targetSkill == FsBattleSkillParameterData.ALL_SKILL_TARGET) return;
            if (singleUnit.targetSkillList == null) return;

            for (int i = 0; i < singleUnit.targetSkillList.Length; i++)
            {
                var key = singleUnit.targetSkillList[i];
                if (string.IsNullOrEmpty(key)) continue;

                var target = battle.DataService.GetSkillParameterData(key);
                if (target != null && target.IsTeamSkill)
                {
                    data.SkillType = P10BattleSkillType.TeamPassive;
                    return;
                }
            }
        }

        private void AddSkillByDataInternal(FsBattleLogic battle, FsBattleSkillParameterData data, HashSet<string> visited)
        {
            if (data == null) return;

            // Migrated equipment rows remain in the legacy table for compatibility only.
            if (data.Key != null && data.Key.StartsWith("SKI_EQ_", StringComparison.Ordinal))
            {
                FsDebug.LogWarning($"[EQSET][REMOVE] SkillKey={data.Key} Reason=LegacyEquipmentSkillDisabledUseEquipmentSetEffect");
                return;
            }

            // R2：修正型技能的目标技能若是团队技能，则本技能也归属团队 → 下面按 SkillType 路由到宿主
            PromoteToTeamIfTargetsTeamSkill(battle, data);

            if (data.IsTeamSkill && !Owner.IsTeamHost)
            {
                battle.GetOrCreateTeamHost(Owner.TeamID).SkillHandler.AddSkillByDataInternal(battle, data, visited);
                return;
            }
            // R3：全队发放的技能会额外给队伍虚拟宿主挂一份（见 P10Ext.ApplySkillSelection），
            // 所以宿主除团队技能外还会持有普通被动技能；宿主无能量，只额外要求 CostMp = 0。
            if (Owner.IsTeamHost && data.CostMp != 0)
            {
                FsDebug.LogError($"[TeamHost] Invalid skill {data.Key}: requires CostMp=0 on team host");
                return;
            }
#if UNITY_EDITOR
            // 诊断：把"全队发放时额外挂到宿主"的个人技能打进战斗日志，便于跑测审计宿主实际挂了什么
            if (Owner.IsTeamHost && !data.IsTeamSkill)
                FsBattleLogUnity.Log(battle, $"【TeamHost】全队技能副本挂载到队伍宿主：{data.Key}（SkillType={(int)data.SkillType}）");
#endif
            if (data is FsBattleSkillParameterData_DefaultSkill auraData && data.SkillType == P10BattleSkillType.TeamPassive
                && auraData.PassiveData?.ActionTemplate == "act_property")
            {
                foreach (var modifier in auraData.PassiveData.PropertyModifyConfig.modifiers ?? Array.Empty<FsUnitPropertyModify>())
                {
                    if (modifier.IsTeamProperty || modifier.OpType == NumericOperation.Cover || modifier.OpType == NumericOperation.LevelScale)
                    {
                        FsDebug.LogError($"[TeamHost] Unsupported aura modifier on {data.Key}: {modifier}");
                        return;
                    }
                }
            }
            // 防止循环引用
            if (!visited.Add(data.Key)) return;

            // 技能已存在则跳过
            if (FindById(data.Key) != null) return;

            var skill = battle.DataService.CreateSkill(data);
            SkillList.Add(skill);
            skill.OnInit(battle, this, data);
            skill.OnAdd(battle);
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(data.Key) && data.Key.StartsWith("SKI_EQ_", StringComparison.Ordinal))
                Debug.Log($"[EQSET][SKILL_ADD] HeroID={Owner.HeroId} Unit={Owner.DisplayName} SkillKey={data.Key} SkillType={(int)data.SkillType} RuntimeSkill={skill.GetType().Name} Status=ON_ADD_COMPLETED");
#endif

            // 触发 AttachToKey 附着技能
            var attachedKeys = battle.DataService.GetAttachedSkillKeys(data.Key);
            if (attachedKeys != null)
            {
                foreach (var attachedKey in attachedKeys)
                {
                    var attachedData = battle.DataService.GetSkillParameterData(attachedKey);
                    if (attachedData != null)
                    {
                        AddSkillByDataInternal(battle, attachedData, visited);
                    }
                }
            }
        }

        public void AddSkillSelection(FsBattleLogic battle, string key)
        {
            var data = battle.DataService.GetSkillSelectionData(key);
            if ( data == null ) return;
            SkillSelectionKeys.Add(key);
            AddSkillSelection(battle, data.skillData);
            AddSkillSelection(battle, data.skillDataSec);
        }


        /// <summary>
        /// 根据 groupKey + HeroId + Star 解析并添加初始化组技能
        /// 同时记录 groupKey 到 ConsumedSkillGroups（确保同一 group 不会在 SkillSelection 中重复出现）
        /// </summary>
        public void AddInitSkillGroup(FsBattleLogic battle, string groupKey, int heroId, int star)
        {

            var skillId = battle.DataService.ResolveSkillKeyByGroup(groupKey, heroId, star);


            if (string.IsNullOrEmpty(skillId)) return;

            var data = battle.DataService.GetSkillParameterData(skillId);


            if (data == null) return;

            var settings = battle.P10DataService.GetBattleSetting();


            // 爬塔不依赖局内三选一解锁：直接启用当前英雄配置存在的大招与被动技能组。
            // 星级/技能等级仍沿用英雄真实数据和 HeroStarSkill 映射，不临时拔高属性或星级。
            bool isTowerBattle = battle.StartData?.BigMapData?.BattleType == MapLevelBattleType.TowerBattle
                || battle.StartData?.BigMapData?.BattleType == MapLevelBattleType.TalentTowerBattle || battle.StartData?.BigMapData?.BattleType == MapLevelBattleType.ArenaBattle;
            if (!isTowerBattle && settings.IsLearnFinalBySkillSelection && data.IsFinalSkill) return;
            if (!isTowerBattle && settings.IsLearnPasvBySkillSelection && data.IsPassive) return;
            AddSkillByData(battle, data);


            // 标记 groupKey 已消费
            ConsumedSkillGroups.Add(groupKey);
        }


        public void AddSkillGroup(FsBattleLogic battle, string groupKey, int heroId, int star)
        {
            var skillId = battle.DataService.ResolveSkillKeyByGroup(groupKey, heroId, star);

            if (string.IsNullOrEmpty(skillId)) return;

            var data = battle.DataService.GetSkillParameterData(skillId);
            if (data == null) return;

            AddSkillByData(battle, data);
            
            // 标记 groupKey 已消费
            ConsumedSkillGroups.Add(groupKey);
        }
        
        public void AddTeamPropertySkill( FsBattleLogic battle , string key, FsUnitPropertyModifyConfig config, string name = "", string desc = "" , string icon = "" )
        {
            bool teamOnly = config.modifiers != null && config.modifiers.Length > 0;
            if (config.modifiers != null)
                foreach (var modifier in config.modifiers) teamOnly &= modifier.IsTeamProperty;
            if (teamOnly && !Owner.IsTeamHost)
            {
                battle.GetOrCreateTeamHost(Owner.TeamID).SkillHandler.AddTeamPropertySkill(battle, key, config, name, desc, icon);
                return;
            }
            var skill = battle.DataService.CreateSkill<SkillTeamProperty>();
            SkillList.Add(skill);
            var skillData = P10Ext.Parse2SkillParameterData_TeamProperty(key, config, name, desc, icon);
            skill.OnInit(battle, this, skillData);
            skill.OnAdd(battle);
        }

        public void AddSkillSelection(FsBattleLogic battle, SS_SkillData data)
        {
            switch( data.TemplateType )
            {
                case SkillSelectionTemplate.ModifyDmgSkill:
                case SkillSelectionTemplate.ModifyBuffSkill:
                case SkillSelectionTemplate.ModifySingleBuffSkill:
                case SkillSelectionTemplate.CastBuffSkill:
                case SkillSelectionTemplate.TeamPropertySkill:
                case SkillSelectionTemplate.PropertySkill:
                    {
                        var skillData = battle.DataService.GetSkillParameterData(data.SkillKey);
                        if ( skillData == null ) return;
                        AddSkillByData(battle, skillData);
                    }
                    break;
                case SkillSelectionTemplate.NewSkill:
                    var addskills = data.skillRef.Split("|");
                    foreach ( var skillRef in addskills )
                    {
                        var skillData = battle.DataService.GetSkillParameterData(skillRef); // 注意这里是用的skill Ref
                        if ( skillData == null ) return;
                        AddSkillByData(battle, skillData);
                    }
                    break;
                case SkillSelectionTemplate.NewSkillGroup:
                    {
                        var groupKey = data.skillRef;
                        if (string.IsNullOrEmpty(groupKey)) return;

                        var heroId = Owner.HeroId;
                        var star = Owner.Property.Get(FsUnitPropertyType.Star);

                        AddSkillGroup(battle, groupKey, heroId, star);
                    }
                    break;
                case SkillSelectionTemplate.ReplaceSkill:
                    {
                        // 约定 SkillRef = 旧技能Key|新技能Key（无 '|' 时只做移除）。
                        // 语义：用新技能替换前置技能，而不是"新增一份"（升级档专用）。
                        var parts = data.skillRef.Split('|');
                        if (parts.Length > 0 && !string.IsNullOrEmpty(parts[0]))
                        {
                            var oldSkill = FindById(parts[0]);
                            if (oldSkill != null) RemoveSkill(battle, oldSkill);
                        }
                        if (parts.Length > 1 && !string.IsNullOrEmpty(parts[1]))
                        {
                            var newData = battle.DataService.GetSkillParameterData(parts[1]);
                            if (newData != null) AddSkillByData(battle, newData);
                            FsBattleLogUnity.Log(battle, $"[ReplaceSkill] {parts[0]} -> {parts[1]} owner={Owner.Id} isHost={Owner.IsTeamHost} newSkill={(newData == null ? "NULL" : newData.Key)}");
                        }
                    }
                    break;
                default:
                    break;
            }
        }

        public void RemoveSkill(FsBattleLogic battleLogic, SkillBase skill)
        {
            bool rt = SkillList.Remove(skill);
            if ( rt )
                skill.OnRemove(battleLogic);
        }

        public SkillBase Find(Func<SkillBase, bool> condition)
        {
            if ( SkillList == null ) return null;
            return SkillList.Find(condition);
        }
        public SkillBase FindById(string id)
        {
            if ( SkillList == null ) return null;
            return SkillList.Find(( skill => skill.Key == id ));
        }

        public List<string> GetAllSkillIds()
        {
            if ( SkillList == null ) return null;
            var ids = new List<string>();
            SkillList.ForEach(( skill => ids.Add(skill.Key) ));
            return ids;
        }

        #endregion


        #region  Skill Runtime 
        protected void ProcessSkills(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
            var p = (battle, cmd);
            SkillList.RefForEach(ref p, (skill, param) =>
            {
                var (fsBattleLogic, fsCmd) = param;
                skill.LogicFrame(fsBattleLogic, fsCmd);
            });
        }

        

        protected void ProcessPassiveSkill(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
            var p = (battle, cmd);
            SkillList.RefForEach(ref p, (skill, param) =>
            {
                if ( skill.IsPassive == false ) return;
                var (fsBattleLogic, fsCmd) = param;
                skill.LogicFrame(fsBattleLogic, fsCmd);
            });
        }

        protected void ProcessSkillsCoolDown(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
            var p = (battle, cmd);
            SkillList.RefForEach(ref p, (skill, param) =>
            {
                var (fsBattleLogic, fsCmd) = param;
                skill.UpdateCoolDownTimer(fsBattleLogic, fsCmd);
            });
        }


        public virtual void OnEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
            ProcessSkillsCoolDown(battle, entity, deltaTime, cmd);
            ProcessSkills(battle, entity, deltaTime, cmd);
        }

        public virtual void OnFocusedEntityFrame(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
            // NOTHING
        }

        /// <summary>
        /// 尝试释放技能，
        /// 如果以下情况会返回null:
        /// 1. 找不到技能(技能list里面找不到SkillSubType的技能)
        /// 2. 技能没准备好（CD 技能冷却没到 or COST Mp不够）
        /// 3. 在场景里根据技能的数据类型，找不到施放目标
        /// </summary>
        /// <param name="battleLogic"></param>
        /// <param name="source"></param>
        /// <param name="type"></param>
        /// <returns></returns>
        public static SkillCastOrder TryAICastSkill(FsBattleLogic battleLogic, FsUnitLogic source, P10BattleSkillType type)
        {
            if ( source.SkillHandler == null ) return null;
            if ( source.TargetSelectAI == null ) return null;


            var skill = source.SkillHandler.GetSkill(type);
            if ( skill == null ) return null;

            var order = source.TargetSelectAI.TryCastSkill(battleLogic, source, skill , null );
#if UNITY_EDITOR
            if (type == P10BattleSkillType.Final && battleLogic.FrameIndex % 150 == 0)
                FsBattleLogUnity.Log(battleLogic, $"[FinalCheck] unit={source.DisplayName} skill={skill.Key} order={(order != null)} baseCD={source.SkillHandler.GetBaseCoolDownTimer()} casting={source.SkillHandler.CastingSkill?.Key} queued={battleLogic.IsUnitInFinalSkillWaittingList(source)}", BattleLogType.BattlePhase);
#endif
            if ( order != null )
            {
                return order;
            }

            return null;
        }

        #endregion

        #region Life Cycle

        public void CleanOnWaveEnd( FsBattleLogic battle , FsCmd cmd )
        {
            // clean base cool down 
            CleanBaseCD(battle, cmd);

            // remove focuse
            CleanCastingSkill(battle);

            // 展示暂停的 fallback 状态也要清，避免跨波次残留把下一波开局吃掉
            Owner?.strategyAI?.ClearDisplayHoldFallback();

            var p = (battle, cmd);
            SkillList.RefForEach(ref p, (skill, param) =>
            {
                var (fsBattleLogic, fsCmd) = param;
                skill.CleanOnWaveEnd(fsBattleLogic, fsCmd);
            });
        }

        public void OnRemove(FsBattleLogic battle)
        {
            foreach(var skill in SkillList)
            {
                skill.OnRemove(battle);
            }
            SkillList.Clear();
            SkillList = null;
            SkillSelectionKeys.Clear();
            SkillSelectionKeys = null;
            ConsumedSkillGroups.Clear();
            ConsumedSkillGroups = null;
        }

        #endregion

    }

    partial class SkillHandler
    {
        #region  Base Cool Down
        // 根据2025.12.1 的技能版本：
        // 每个人物有一个基础的技能CD，在放完上一个连招后（普攻或者大招），进入这个基础技能CD，在CD之后才能够进入下一次攻击
        protected float baseCDTimer = -1;


        public float GetBaseCoolDownTimer()
        {
            return baseCDTimer;
        }

        public float GetBaseCoolDownInterval()
        {
            // TODO : 目前暂无任务CD数据，把基础攻击CD作为默认值
            // var baseAttack = GetSkill(SkillSubType.HeroAttackSkill);
            // return baseAttack.CoolDown;

            return Owner.GetFinalAttackInterval();
        }

        public void CleanBaseCD(FsBattleLogic battle , FsCmd cmd )
        {
            baseCDTimer = -1;
        }


        public void ResetBaseCD(FsBattleLogic battle , FsCmd cmd )
        {
            baseCDTimer = GetBaseCoolDownInterval();

            // [BattleLab 测试钩子] 大招施放后额外扣减基础 CD（默认 0 = 不生效）
            if (P10TestTuning.PostFinalBaseCdDeltaMs > 0 && CastingSkill != null && CastingSkill.IsFinalSkill)
            {
                baseCDTimer = UnityEngine.Mathf.Max(0f,
                    baseCDTimer - P10TestTuning.PostFinalBaseCdDeltaMs * 0.001f);
            }

        #if UNITY_EDITOR
            if (EquipmentSetRuntime.TraceEnabled && Owner != null && Owner.HeroId == 1012003 && CastingSkill != null && CastingSkill.IsAttackSkill)
            {
                int baseIntervalMs = Owner.Property.Get(FsUnitPropertyType.AttackInterval);
                int attackSpeedRaw = Owner.Property.Get(FsUnitPropertyType.AttackSpdPct);
                float speedFactor = UnityEngine.Mathf.Clamp(1f + attackSpeedRaw * 0.001f, 0.2f, 5f);
                float expectedCD = baseIntervalMs * 0.001f / speedFactor;
                bool passed = UnityEngine.Mathf.Abs(baseCDTimer - expectedCD) <= 0.0001f;

                UnityEngine.Debug.Log($"[EQSET][ATTACK_INTERVAL_AUDIT] HeroID={Owner.HeroId} UnitID={Owner.Id} BattleFrame={battle.FrameIndex} SkillKey={CastingSkill.Key} BaseIntervalMs={baseIntervalMs} AttackSpeedRaw={attackSpeedRaw} AttackSpeedPct={attackSpeedRaw * 0.1f} SpeedFactor={speedFactor} ExpectedCDSeconds={expectedCD} ScheduledCDSeconds={baseCDTimer} Result={(passed ? "PASS" : "FAIL")}");
            }
        #endif
        }

        public float ProcessBaseCD(FsBattleLogic battle, FsUnitLogic entity, float deltaTime, FsCmd cmd)
        {
            baseCDTimer -= deltaTime;
            baseCDTimer = UnityEngine.Mathf.Max(baseCDTimer, 0);
            return baseCDTimer;
        }

        public bool IsBaseCDFinished()
        {
            return baseCDTimer <= 0;
        }

        #endregion

    }

    public enum FinalSkillCastState
    {
        None = 0,
        RequestToCast = 1,
        // 2 removed (was WaitForCastResponse, never used)
        CastingAndShowing = 3,   // casting skill and showing UI
        CastDoneAndShowing = 4, // finish skill casting but still showing
        CastingAndShowingDone = 5, // finish UI showing but still casting
        // 6 removed (was DeadWhenShowing, merged into Finish)
        Finish = 99,

    }

    /// <summary>
    /// 技能施放阶段
    /// </summary>
    public enum CastPhase
    {
        /// <summary>等待开始施放</summary>
        Pending = 0,
        /// <summary>正在施放技能</summary>
        Casting = 1,
        /// <summary>施放完成</summary>
        Done = 2,
    }

    /// <summary>
    /// UI显示阶段
    /// </summary>
    public enum ShowPhase
    {
        /// <summary>等待开始显示</summary>
        Pending = 0,
        /// <summary>正在显示UI</summary>
        Showing = 1,
        /// <summary>显示完成</summary>
        Done = 2,
    }

    /// <summary>
    /// 大招处理辅助标志
    /// </summary>
    [Flags]
    public enum FinalSkillFlags
    {
        /// <summary>无标志</summary>
        None = 0,
        /// <summary>施放期间死亡</summary>
        DeadDuringCast = 1 << 0,
        /// <summary>显示期间死亡</summary>
        DeadDuringShow = 1 << 1,
    }

    /// <summary>
    /// 大招控制部分
    /// </summary>
    public partial class FsBattleLogic
    {

        public class FinalSkillRequest
        {
            // ========== 数据字段 ==========
            public FsUnitLogic unit;
            public SkillCastOrder order;
            public SkillBase skill;
            public CastPhase castPhase = CastPhase.Pending;
            public ShowPhase showPhase = ShowPhase.Pending;
            public FinalSkillFlags flags = FinalSkillFlags.None;

            // 保留旧字段用于兼容（后续可移除）
            public FinalSkillCastState state = FinalSkillCastState.None;

            // ========== 便捷属性 ==========
            public bool IsEmpty() => unit == null && order == null && skill == null;
            public bool IsInProgress => castPhase != CastPhase.Done || showPhase != ShowPhase.Done;
            public bool IsFinished => castPhase == CastPhase.Done && showPhase == ShowPhase.Done;

            // ========== 构造函数 ==========
            public FinalSkillRequest()
            {
                Reset();
            }

            public FinalSkillRequest(FsUnitLogic unit, SkillCastOrder order, SkillBase skill)
            {
                this.unit = unit;
                this.order = order;
                this.skill = skill;
                this.castPhase = CastPhase.Pending;
                this.showPhase = ShowPhase.Pending;
                this.flags = FinalSkillFlags.None;
                this.state = FinalSkillCastState.None;
            }

            // ========== 状态修改函数 ==========

            /// 重置所有状态
            public void Reset()
            {
                unit = null;
                order = null;
                skill = null;
                castPhase = CastPhase.Pending;
                showPhase = ShowPhase.Pending;
                flags = FinalSkillFlags.None;
                state = FinalSkillCastState.None;
            }

            /// 复制另一个请求的数据
            public void CopyFrom(FinalSkillRequest other)
            {
                unit = other.unit;
                order = other.order;
                skill = other.skill;
                castPhase = other.castPhase;
                showPhase = other.showPhase;
                flags = other.flags;
                state = other.state;
            }

            /// 启动施放和显示（OnCastSkill 时调用）
            public void StartCastingAndShowing()
            {
                castPhase = CastPhase.Casting;
                showPhase = ShowPhase.Showing;
                flags &= ~FinalSkillFlags.DeadDuringCast;
                flags &= ~FinalSkillFlags.DeadDuringShow;
                state = FinalSkillCastState.CastingAndShowing;
            }

            /// 标记施放完成（OnEndCastSkill 时调用）
            public void FinishCasting()
            {
                if (castPhase != CastPhase.Casting) return;
                castPhase = CastPhase.Done;
                UpdateLegacyState();
            }

            /// 标记显示完成（timer 结束时调用）
            public void FinishShowing()
            {
                if (showPhase != ShowPhase.Showing) return;
                showPhase = ShowPhase.Done;
                UpdateLegacyState();
            }

            /// 检查并标记死亡状态（根据当前阶段）
            public void CheckAndMarkDeath(bool isUnitDead)
            {
                if (!isUnitDead) return;

                // 记录死亡时所在的阶段
                if (castPhase == CastPhase.Casting)
                    flags |= FinalSkillFlags.DeadDuringCast;
                if (showPhase == ShowPhase.Showing)
                    flags |= FinalSkillFlags.DeadDuringShow;

                // 死掉的单位既不能施放也不能展示，无条件推进到 Done
                castPhase = CastPhase.Done;
                showPhase = ShowPhase.Done;
                UpdateLegacyState();
            }

            // ========== 辅助函数 ==========

            /// 判断是否匹配指定单位和技能
            public bool IsEqualTo(FsUnitLogic targetUnit, SkillBase targetSkill)
            {
                return unit != null && skill != null
                    && unit.Id == targetUnit.Id
                    && skill.Key == targetSkill.Key;
            }

            /// 判断是否匹配指定请求（兼容旧接口）
            public bool IsEqualTo(FinalSkillRequest other)
            {
                return unit != null && other.unit != null
                    && unit.Id == other.unit.Id
                    && skill.Key == other.skill.Key;
            }

            /// 判断当前状态是否可以开始施放
            public bool CanStartCasting()
            {
                return castPhase == CastPhase.Pending && showPhase == ShowPhase.Pending;
            }

            /// 判断是否可以标记施放完成
            public bool CanFinishCasting()
            {
                return castPhase == CastPhase.Casting;
            }

            /// 根据 CastPhase 和 ShowPhase 更新旧的状态字段
            private void UpdateLegacyState()
            {
                if (castPhase == CastPhase.Done && showPhase == ShowPhase.Done)
                {
                    state = FinalSkillCastState.Finish;
                }
                else if (castPhase == CastPhase.Casting && showPhase == ShowPhase.Done)
                {
                    state = FinalSkillCastState.CastingAndShowingDone;
                }
                else if (castPhase == CastPhase.Done && showPhase == ShowPhase.Showing)
                {
                    state = FinalSkillCastState.CastDoneAndShowing;
                }
            }

            /// 获取调试用字符串
            public override string ToString()
            {
                if (IsEmpty()) return "Null";
                return string.Format("Unit:{0} Skill:{1} Cast:{2} Show:{3} Flags:{4} State:{5}",
                    unit?.ViewModel ?? "None", skill?.Key ?? "None", castPhase, showPhase, flags, state);
            }
        }

        private FinalSkillRequest currentFinalSkill = new FinalSkillRequest();
        private List<FinalSkillRequest> finalListRequestList = new List<FinalSkillRequest>();

        /// <summary>
        /// Pending 队首已累计等待的秒数（看门狗）。
        /// 只作回归报警：超阈值走既有 RemoveFinalSkillRequest 正常出队并计数，不掩盖上游问题。
        /// </summary>
        private float finalPendingSeconds = 0f;

        /// <summary>队首 Pending 超时阈值：固定窗口时长的 2 倍。</summary>
        private float FinalStallThreshold =>
            P10DataService.GetBattleSetting().UnitDisplayCutDurationFinal * 2f;

        public bool IsUnitCastCurrentFinalSkill(FsUnitLogic unit)
        {
            if ( currentFinalSkill.IsEmpty() || currentFinalSkill.unit == null ||  unit == null )
                return false;

            return currentFinalSkill.unit.Id == unit.Id;
        }

        /// <summary>单位是否正处于最终技能展示阶段（showPhase=Showing，即大招特写/慢动作播放窗口）</summary>
        public bool IsUnitShowingFinalSkill(FsUnitLogic unit)
        {
            if ( currentFinalSkill.IsEmpty() || currentFinalSkill.unit == null ||  unit == null )
                return false;

            if ( currentFinalSkill.unit.Id != unit.Id ) return false;

            return currentFinalSkill.showPhase == ShowPhase.Showing;
        }

        public void RemoveFinalSkillRequest(FsUnitLogic unit)
        {
            if ( !(finalListRequestList == null || finalListRequestList.Count == 0) )
            {
                finalListRequestList.RemoveAll(x => x.unit.Id == unit.Id);
            }

            // 如果是正在施放的单位，先取消当前施放的技能，再移除队列中的请求
            if ( currentFinalSkill.unit == unit )
            {
                currentFinalSkill.Reset();
                SetNextFinal();
            }
        }

        public bool IsUnitInFinalSkillWaittingList( FsUnitLogic unit )
        {
            if ( currentFinalSkill.unit == unit ) return true;

            if ( finalListRequestList == null || finalListRequestList.Count == 0 )
                return false;

            return finalListRequestList.Exists(x => x.unit.Id == unit.Id);
        }

        private void SetCurrentFinalSkill(FsUnitLogic unit, SkillCastOrder order, SkillBase skill)
        {
            currentFinalSkill.unit = unit;
            currentFinalSkill.order = order;
            currentFinalSkill.skill = skill;
        }

        public void DealFinalSkillCast( FsUnitLogic unit, SkillBase skill )
        {
#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"[FinalCast] unit={unit.DisplayName} skill={skill.Key} current={currentFinalSkill} display={unit.DisplayFinalSkill}", BattleLogType.BattlePhase);
#endif
            if (!currentFinalSkill.IsEmpty() && currentFinalSkill.IsEqualTo(unit, skill))
            {
                if (!currentFinalSkill.CanStartCasting())
                {
                    FsDebug.LogError("Cast Final skill at wrong state: " + currentFinalSkill);
                }

                if ( unit.DisplayFinalSkill ) // 如果单位支持最终技能展示
                {
                    currentFinalSkill.StartCastingAndShowing();
                    // 展示窗的计时与时长完全由 DisplayCutService 独占（固定时长 UnitDisplayCutDurationFinal），
                    // 逻辑层不再读 Fight_FinalSkillShowDuration —— 那是表现层动画自己的时长。

                    // 发送最终技能展示事件通知表现层（快照技能命中目标，表现层用于大招动画期间一起置顶）
                    var castTargets = currentFinalSkill.order?.CastTargets;
                    var evt = GameEvent.Create<GE_AnyUnitDisplayFinalSkill>(GetCurrentCmd());
                    evt.Unit = unit;
                    evt.Skill = skill;
                    evt.Targets = (castTargets != null && castTargets.Count > 0) ? new List<FsUnitLogic>(castTargets) : null;
                    evt.RaiseToBattle(this);
                    evt.Recycle();
                } else {
                    SetNextFinal();
                }
            }

        }



        private void OnRequestFinalSkill(GE_BattlePhaseUnitRequestFinalSkill evt)
        {
            if ( !IsInFightAndNoWinner ) return;

            // 如果已经在排队，则不再重复排队
            if ( IsUnitInFinalSkillWaittingList(evt.Unit) ) return;
            if ( evt.Unit == null ) return;
            var skill = evt.Skill;
            if ( skill == null ) return;

            finalListRequestList.Add(new FinalSkillRequest()
            {
                unit = evt.Unit,
                order = evt.Order,
                skill = skill,
                showPhase = ShowPhase.Pending,
                castPhase = CastPhase.Pending,
                flags = FinalSkillFlags.None,
                state = FinalSkillCastState.RequestToCast,
            });
#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"[FinalRequest] unit={evt.Unit.DisplayName} skill={skill.Key} waiting={finalListRequestList.Count} current={currentFinalSkill}", BattleLogType.BattlePhase);
#endif

        }

    
        private void OnCastSkill(GE_AnyUnitCastSkill evt)
        {
            if (evt.Source == null || evt.Skill == null) return;

            var skillUseInfo = FsSkillUseInfo.Create(SkillUseType.BeforeCast, evt.Skill, evt.Order);
            ProcessBattleSkillUseInfo(skillUseInfo, evt.Cmd);

            if (evt.Skill.SkillType == P10BattleSkillType.Final)
            {
                DealFinalSkillCast(evt.Source, evt.Skill);

            }
        }

        private void OnEndCastSkill(GE_AnyUnitEndCastSkill evt)
        {
            if ( evt.Source == null || evt.Skill == null) return;

            var skillUseInfo = FsSkillUseInfo.Create(SkillUseType.AfterCast, evt.Skill, evt.Order);
            ProcessBattleSkillUseInfo(skillUseInfo, evt.Cmd);

            if (evt.Skill.SkillType == P10BattleSkillType.Final)
            {
 #if UNITY_EDITOR
                FsBattleLogUnity.Log(this, $"[FinalEnd] unit={evt.Source.DisplayName} skill={evt.Skill.Key} current={currentFinalSkill}", BattleLogType.BattlePhase);
 #endif
                if (!currentFinalSkill.IsEmpty() && currentFinalSkill.IsEqualTo(evt.Source, evt.Skill))
                {
                    if (currentFinalSkill.CanFinishCasting())
                    {
                        currentFinalSkill.FinishCasting();
                    }
                }
            }
        }

        protected void SetNextFinal()
        {
            if ( !IsInFightAndNoWinner ) return;

            finalPendingSeconds = 0f;
            currentFinalSkill.Reset();

            while (finalListRequestList.Count > 0)
            {
                currentFinalSkill.CopyFrom(finalListRequestList[0]);
                finalListRequestList.RemoveAt(0);

                for ( int i = finalListRequestList.Count - 1; i >= 0; i-- )
                {
                    if ( finalListRequestList[i].unit == currentFinalSkill.unit )
                    {
                        finalListRequestList.RemoveAt(i);
                    }
                }


                bool IsDead = currentFinalSkill.unit.IsDead || currentFinalSkill.unit.IsRemoved;
                if ( IsDead )
                {
                    currentFinalSkill.Reset();
                } else {
                    break;
                }
            }

            
        }

        protected void StopAndCleanFinalSkill()
        {
            if ( ! currentFinalSkill.IsEmpty() ) // 处理 正在施放的大招 
            {
                // TODO : 目前的做法是不阻塞
            }

            if ( finalListRequestList.Count > 0 ) // 处理在队列中的大招请求
            {
                // TODO : 目前不用通知每个Unit, 只要把list清除即可
            }


            finalListRequestList.Clear();

            // TODO : 看看是否需要角色也重置
            currentFinalSkill.Reset();
            finalPendingSeconds = 0f;
        }

        private void ProcessFinalSkill(FsCmd cmd)
        {
#if UNITY_EDITOR
            if (FrameIndex % 150 == 0 && !currentFinalSkill.IsEmpty())
                FsBattleLogUnity.Log(this, $"[FinalState] ai={currentFinalSkill.unit?.strategyAI?.Fsm.CurrentStateName} canCast={currentFinalSkill.unit?.CanCast()}", BattleLogType.BattlePhase);
            if (FrameIndex % 150 == 0 && !currentFinalSkill.IsEmpty())
                FsBattleLogUnity.Log(this, $"[FinalQueue] unit={currentFinalSkill.unit?.DisplayName} skill={currentFinalSkill.skill?.Key} cast={currentFinalSkill.castPhase} show={currentFinalSkill.showPhase} window={DisplayCutService?.IsActive} windowUnit={DisplayCutService?.CurrentUnit?.DisplayName} waiting={finalListRequestList.Count} activeSkill={currentFinalSkill.unit?.SkillHandler?.CastingSkill?.Key} activeCasting={currentFinalSkill.unit?.SkillHandler?.CastingSkill?.IsCasting()}", BattleLogType.BattlePhase);
#endif
            if ( IsInFight ) // 若还在战斗中
            {
                if (!currentFinalSkill.IsEmpty())
                {
                    // 1. 检查并标记死亡
                    bool isDead = currentFinalSkill.unit.IsLogicallyDead || currentFinalSkill.unit.IsDead || currentFinalSkill.unit.IsRemoved;
                    currentFinalSkill.CheckAndMarkDeath(isDead);

                    // 2. Pending 队首看门狗：只报警 + 正常出队，不用调阈值掩盖上游问题
                    if (currentFinalSkill.castPhase == CastPhase.Pending)
                    {
                        finalPendingSeconds += GetFrameDeltaTime(cmd);
                        if ( finalPendingSeconds >= FinalStallThreshold )
                        {
                            var stalledUnit = currentFinalSkill.unit;
                            FsDebug.LogError($"[FinalStall] 队首 {stalledUnit?.DisplayName} 在 Pending 停留 {finalPendingSeconds:0.00}s（阈值 {FinalStallThreshold:0.00}s），按正常路径出队；若出现说明施法循环仍被阻塞");
                            finalPendingSeconds = 0f;
                            RemoveFinalSkillRequest(stalledUnit);
                            return;
                        }
                    }
                    else
                    {
                        finalPendingSeconds = 0f;
                    }

                    // 3. 展示窗由 DisplayCutService 独占计时（固定时长 UnitDisplayCutDurationFinal）。
                    //    窗口结束即视为展示阶段完成；本判定与表现层动画时长无关。
                    if (currentFinalSkill.showPhase == ShowPhase.Showing && !DisplayCutService.IsActive)
                    {
                        currentFinalSkill.FinishShowing();
                    }

                    // 4. 检查是否完成：施法完成 + 展示窗结束
                    if (currentFinalSkill.IsFinished)
                    {
                        finalPendingSeconds = 0f;
                        currentFinalSkill.Reset();
                    }
                }
                else
                {
                    // 5. 从队列取出下一个
                    SetNextFinal();
                }
            } else { // 若已经脱战
                // TODO : 理论上已经处理完所有大招请求,  这里不做处理

                if ( finalListRequestList.Count > 0 )
                {
                    FsDebug.LogWarning("FinalSkill: 脱战时, 有大招请求在队列中");
                    StopAndCleanFinalSkill();
                }
                
            }
        }

        #if UNITY_EDITOR
        public void DebugFinalSkillGUI()
        {
            var style = new GUIStyle();
            style.alignment = TextAnchor.UpperCenter;
            style.fontSize = FsBattleUnity.Instance.debugGUIFontSize;
            style.fontStyle = FontStyle.Bold;
            style.normal.textColor = Color.white; // 设置文字颜色为白色
            var screenPos = new Vector3(Screen.width / 2, 250f, 0.5f);

            var msg = $"FinalSkill {currentFinalSkill?.ToString()} \n | pending={finalPendingSeconds:0.00} | Count : {finalListRequestList.Count} ";
            msg += $"\n | DisplayCut: {DisplayCutService.IsActive} Timer: {DisplayCutService.CurrentTimer.ToString("0.00")} | UnitId: {DisplayCutService.CurrentUnit?.Id }";
            
            // 计算文本宽度，使Rect以screenPos.x为中心
            var textContent = new GUIContent(msg);
            var textSize = style.CalcSize(textContent);
            var rectWidth = Mathf.Max(300, textSize.x + 20); // 最小宽度200，加上一些边距
            var rectHeight = textSize.y + 10; // 文本高度加上一些边距
            var rectX = screenPos.x - rectWidth / 2; // 使矩形中心对齐到screenPos.x
            var rectY = screenPos.y;

            // 绘制黑色背景
            GUI.color = Color.Lerp(Color.green, Color.black, 0.7f);
            GUI.DrawTexture(new Rect(rectX, rectY, rectWidth, rectHeight), Texture2D.whiteTexture);

            // 绘制白色文字
            GUI.color = Color.white;
            GUI.Label(new Rect(rectX, rectY, rectWidth, rectHeight), msg, style);
        }
        #endif
    }
}
