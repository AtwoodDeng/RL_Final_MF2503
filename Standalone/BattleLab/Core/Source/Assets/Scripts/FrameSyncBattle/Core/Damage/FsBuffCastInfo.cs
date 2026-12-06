using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// Buff结算标签
    /// </summary>
    [Flags]
    public enum FsBuffInfoProcessTag
    {
        None =  0, // 初始化标签
        IsCastBuff = 1<<0,//是否挂上buff
    }

    
    public class FsBuffCastInfo : FsLinkableInfo
    {

        public override LinkableInfoType GetInfoType()
        {
            return LinkableInfoType.Buff;
        }

        public override FsUnitLogic GetTarget()
        {
            return Target;
        }

        override public FsUnitLogic GetSource()
        {
            return Source;
        }

        public override string GetSourceSkillId()
        {
            // Buff 可能由「没有技能来源」的伤害/效果触发（如 DOT、事件伤害、场景效果）施放，
            // 此时 SourceSkill 为 null；父链检查必须容忍，否则 DoParentLinkCheck 会抛 NRE
            // 并中断整条触发链（历史问题：闪电标记父链里有 null 技能 Buff 时必现）。
            return SourceSkill != null ? SourceSkill.Key : null;
        }

        public FsUnitLogic Source;
        public SkillBase SourceSkill;
        public FsUnitLogic Target;
        public FsBuffCasterConfig BuffCasterConfig;

        public int BuffCnt;

        // Result 

        public int ExtraLayerIncreaseOverall;
        // public int[] ExtraLayerIncrease;
        public int ExtraLastTime;
        public int ExtraTriggerCount;
        public int ExtraMaxLayerCount;
        public string ExtraBuffKey = "";
        public int ExtraCastPct;
        public int ExtraEffectAccurate;
        public int ExtraEffectDefPct;

        #region  Layer Related 
        public FsBuffInfoProcessTag[] castBuffResult;
        public List<Dictionary<string,int>> successCastBuffData;
        // public int[] castBuffIncrease;
        
        public bool GetIsCast( int index )
        {
            if ( castBuffResult == null || index < 0 || index >= castBuffResult.Length )
            {
                return false;
            }
            return (castBuffResult[index] & FsBuffInfoProcessTag.IsCastBuff) != 0;
        }

        public void RecordCast( int index )
        {
            if ( index < 0 || index >= castBuffResult.Length )
            {
                return;
            }

            castBuffResult[index] |= FsBuffInfoProcessTag.IsCastBuff;

        }

        public void RecordCastCount( int index , string buffKey , int addLayerCount )
        {
            RecordCast(index);

            if ( successCastBuffData == null )
            {
                FsDebug.LogWarning("FsBuffCastInfo.RecordCastCount successCastBuffData is null");
                return;
            }

            if ( index < 0 || index >= successCastBuffData.Count )
            {
                return;
            }

            if ( successCastBuffData[index] == null )
            {
                successCastBuffData[index] = new Dictionary<string,int>();
            }

            if ( successCastBuffData[index].TryGetValue(buffKey,out int layer))
            {
                successCastBuffData[index][buffKey] = addLayerCount;
            }
            else
            {
                successCastBuffData[index].Add(buffKey,addLayerCount);
            }
        }

        public int GetCastCount()
        {
            int count = 0;
            for (int i = 0; i < castBuffResult.Length; i++)
            {
                if (GetIsCast(i))
                {
                    count++;
                }
            }
            return count;
        }

        public int CalcluateBuffCnt( FsDamageInfo dmgInfo )
        {
            if ( dmgInfo == null )
                BuffCnt = 1;
            else
                BuffCnt = dmgInfo.DmgCnt;
            return BuffCnt;
        }



        public int ExtraBuffCnt;

        #endregion

        #region  Copy

        
        public FsBuffCastInfo GetCopy()
        {
            FsBuffCastInfo info = Create();
            info.CopyFrom(this);

            return info;
        }

        public void CopyFrom(FsBuffCastInfo target)
        {
            this.Source = target.Source;
            this.ReportOwner = target.ReportOwner;
            this.Target = target.Target;
            this.castBuffResult = target.castBuffResult;
            this.BuffCnt = target.BuffCnt;
            // this.castBuffIncrease = target.castBuffIncrease;
            this.ExtraLayerIncreaseOverall = target.ExtraLayerIncreaseOverall;
            // this.ExtraLayerIncrease = target.ExtraLayerIncrease;
            this.ExtraLastTime = target.ExtraLastTime;
            this.ExtraTriggerCount = target.ExtraTriggerCount;
            this.ExtraBuffKey = target.ExtraBuffKey;
            this.ExtraCastPct = target.ExtraCastPct;
            this.ExtraEffectAccurate = target.ExtraEffectAccurate;
            this.ExtraEffectDefPct = target.ExtraEffectDefPct;
            this.ExtraMaxLayerCount = target.ExtraMaxLayerCount;

            if ( target.castBuffResult != null )
            {
                this.castBuffResult = new FsBuffInfoProcessTag[target.castBuffResult.Length];
                Array.Copy(target.castBuffResult, this.castBuffResult, target.castBuffResult.Length);
            }
            // if ( target.castBuffIncrease != null )
            // {
            //     this.castBuffIncrease = new int[target.castBuffIncrease.Length];
            //     Array.Copy(target.castBuffIncrease, this.castBuffIncrease, target.castBuffIncrease.Length);
            // }
            // if ( target.ExtraLayerIncrease != null )
            // {
            //     this.ExtraLayerIncrease = new int[target.ExtraLayerIncrease.Length];
            //     Array.Copy(target.ExtraLayerIncrease, this.ExtraLayerIncrease, target.ExtraLayerIncrease.Length);
            // }
            if ( target.successCastBuffData != null )
            {
                this.successCastBuffData = new List<Dictionary<string,int>>(target.successCastBuffData);
            }
            else
            {
                this.successCastBuffData = null;
            }
        }

        #endregion

        
        public string FinalBuffKey{
            get {
                return GetFirstBuffKey();
            }
        }

        public bool HasBuff( string buffKey )
        {
            return successCastBuffData != null && successCastBuffData.Count > 0 && successCastBuffData.Any(x => x.ContainsKey(buffKey));
        }

        /// <summary>
        /// 检查本次施放是否成功施加了与 baseBuffKey 同族（UniqueId 或 GroupId 相同）的 Buff。
        /// 用于 [TRI] 特殊条件 10010 等按“流血族”判定的场景：baseBuffKey 只是基础级 Key，
        /// 实际施加的是 BUF_black_bleeding_lv2/3... 时，旧 HasBuff(baseKey) 会误判为未命中。
        /// </summary>
        public bool HasBuffFamily(FsBattleLogic battle, string baseBuffKey)
        {
            if (string.IsNullOrEmpty(baseBuffKey) || successCastBuffData == null || successCastBuffData.Count == 0)
                return false;

            var baseData = battle?.DataService?.GetBuffData(baseBuffKey);
            if (baseData == null)
                return HasBuff(baseBuffKey);

            for (int i = 0; i < successCastBuffData.Count; i++)
            {
                var dict = successCastBuffData[i];
                if (dict == null) continue;
                foreach (var key in dict.Keys)
                {
                    if (key == baseBuffKey) return true;
                    var data = battle.DataService.GetBuffData(key);
                    if (data == null) continue;
                    if (!string.IsNullOrEmpty(baseData.UniqueId) && data.UniqueId == baseData.UniqueId) return true;
                    if (!string.IsNullOrEmpty(baseData.GroupId) && data.GroupId == baseData.GroupId) return true;
                }
            }
            return false;
        }

        public static FsBuffCastInfo CreateBuffCastInfo ( FsBattleLogic battle, FsUnitLogic source, FsUnitLogic target, FsBuffCasterConfig buffCaster , FsLinkableInfo parentInfo, SkillBase sourceSkill)
        {
            var info = Create();
            info.Source = source;
            info.SourceSkill = sourceSkill;
            info.Target = target;
            info.BuffCasterConfig = buffCaster;
            info.BuffCnt = 1;
            info.SetParentInfo(parentInfo);

            return info;
        }

        
        public static FsBuffCastInfo CreateBuffCastInfo( FsBattleLogic battle, FsUnitLogic source, FsUnitLogic target, string config , FsLinkableInfo parentInfo, SkillBase affectSkill )
        {
            var buffCaster = FsBuffCasterConfig.Parse(config);

            return CreateBuffCastInfo(battle, source, target, buffCaster , parentInfo, affectSkill);
        }


        public void Reset()
        {
            ResetLink();
            BuffCasterConfig.Reset();
            Source = null;
            SourceSkill = null;
            Target = null;
            successCastBuffData = null;
        }

        #region Getter 

        public bool IsGoodBuff( FsBattleLogic battle )
        {
            var firstBuff = GetFirstBuffKey();
            if ( firstBuff == "" )
            {
                return false;
            }
            var buffData = battle.DataService.GetBuffData(firstBuff);
            if ( buffData == null )
            {
                return false;
            }
            return buffData.HasFlagTag(BuffFlagTags.IsGood);
        }

        
        public bool IsBadBuff( FsBattleLogic battle )
        {
            var firstBuff = GetFirstBuffKey();
            if ( firstBuff == "" )
            {
                return false;
            }
            var buffData = battle.DataService.GetBuffData(firstBuff);
            if ( buffData == null )
            {
                return false;
            }
            return buffData.HasFlagTag(BuffFlagTags.IsBad);
        }

        public string GetFirstBuffKey()
        {
            if ( successCastBuffData == null || successCastBuffData.Count == 0 )
            {
                return "";
            }
            for (int i = 0; i < successCastBuffData.Count; i++)
            {
                if ( successCastBuffData[i].Count > 0 )
                {
                    return successCastBuffData[i].Keys.First().ToString();
                }
            }
            return "";
        }

        #endregion
        

        #region Pool
        
        private static readonly Pool<FsBuffCastInfo> Pool = new SimplePool<FsBuffCastInfo>(FactoryMethod, ResetMethod);
        private static void ResetMethod(FsBuffCastInfo obj)
        {
            obj.Reset();
        }
        private static FsBuffCastInfo FactoryMethod()
        {
            return new();
        }


        public static FsBuffCastInfo Create()
        {
            return Pool.Allocate();
        }

        public static void Remove(FsBuffCastInfo info)
        {
            Pool.Recycle(info);
        }
        private static readonly FsBuffCastInfo Default = new FsBuffCastInfo();

        #endregion

    
    }

    public partial class FsBattleLogic
    {

        public void ProcessAddBuffSingle( FsBuffCastInfo parentInfo , FsBuffSingleCasterInfo sBuffInfo , FsCmd cmd  )
        {
            if ( sBuffInfo == null || sBuffInfo.Target == null || sBuffInfo.Target.BuffHandler == null  )
            {
                return;
            }

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $">>>>>>>>>>>>>>>>>>>>>>>>【添加Buff到UnitLogic】 添加Buff {sBuffInfo.FinalBuffKey} 到目标 {sBuffInfo.Target?.DisplayName ?? ""} ");
#endif

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"<----------------------------【Buff Single 添加 前 ASB 1 】---------------------------->");
#endif
            {
                var evt = GameEvent.Create<GE_AnyUnitCastSingleBuffBeforeAdd>(cmd);
                evt.SingleBuffInfo = sBuffInfo;
                evt.RaiseToBattle(this);
                evt.Recycle();
            }

            sBuffInfo.Target.AddBuff(this, cmd, parentInfo, sBuffInfo);

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"<----------------------------【Buff Single 添加 后 ASB 2 】---------------------------->");
#endif
            {
                var evt = GameEvent.Create<GE_AnyUnitCastSingleBuffAfterAdd>(cmd);
                evt.SingleBuffInfo = sBuffInfo;
                evt.RaiseToBattle(this);
                evt.Recycle();
            }

        }

        public void ProcessCheckBuffSingle( FsBuffCastInfo parentInfo , FsBuffSingleCasterInfo singleBuffInfo , FsCmd cmd , int index )
        {
            if ( parentInfo == null || singleBuffInfo == null || singleBuffInfo.Target == null )
            {
                singleBuffInfo.CanCast = false;
                return;
            }
            
#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $">>>>>>>>>>>>>>>>>>>>>>>>【检查Buff】检查Buff {singleBuffInfo.FinalBuffKey} 到目标 {singleBuffInfo.Target?.DisplayName ?? ""} 是否成功 ");
#endif
#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"<----------------------------【Buff Single 检查施放 前 CSB 1 】---------------------------->");
#endif
            {
                var evt = GameEvent.Create<GE_AnyUnitCastSingleBuffBeforeCheck>(cmd);
                evt.SingleBuffInfo = singleBuffInfo;
                evt.RaiseToBattle(this);
                evt.Recycle();
            }

            FsBuffSingleCasterInfo.SetupBuffCasterInfo(this, singleBuffInfo, singleBuffInfo.BuffCaster);

            // -1 = 不参与 SBM 唯一性判定：这是 buff 自带的 [BUF] 内联修改器，
            //      由本次施放自己携带，每次施放天然只应用一次（不受"多单位持有同一张卡"影响）。
            P10Ext.ApplySingleBuffModifier(this, parentInfo, singleBuffInfo, singleBuffInfo.BuffCaster.Modifier, singleBuffInfo.SourceSkill, -1);

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"<----------------------------【Buff Single 检查施放 后 CSB 2 】---------------------------->");
#endif
            {
                var evt = GameEvent.Create<GE_AnyUnitCastSingleAfterCheck>(cmd);
                evt.SingleBuffInfo = singleBuffInfo;
                evt.RaiseToBattle(this);
                evt.Recycle();
            }

            var castPct = singleBuffInfo.CastPct + singleBuffInfo.ExtraCastPct + parentInfo.ExtraCastPct ;

            var EffectAccurate = parentInfo.ExtraEffectAccurate + singleBuffInfo.ExtraEffectAccurate;

            if ( singleBuffInfo.Source != null )
            {
                EffectAccurate += singleBuffInfo.Source.Property.Get(FsUnitPropertyType.EffectAccuratePct) ;
            }
            var EffectDefPct = parentInfo.ExtraEffectDefPct + singleBuffInfo.ExtraEffectDefPct;
            if ( singleBuffInfo.Target != null )
            {
                EffectDefPct += singleBuffInfo.Target.Property.Get(FsUnitPropertyType.EffectDefPct);
            }
            bool IsGood = singleBuffInfo.GetIsGoodBuff(this);

            int finalPct = Mathf.FloorToInt( castPct 
                * Mathf.Max( 0.01f, 1.0f + EffectAccurate * 0.001f ) 
                * (IsGood ? 1f : Mathf.Max( 0.01f, 1.0f - EffectDefPct * 0.001f ))
            );

            // show the effect accurate and def 
 
#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"【Buff施放】 最终概率{finalPct} 效果准确率{EffectAccurate} 效果防御率{EffectDefPct} 基础概率{ singleBuffInfo.CastPct } 额外概率{ parentInfo.ExtraCastPct }");
#endif

        
            if ( finalPct >= 0 )
            {
                var rand = RandomGen.Next(0, 1000);
                
                if ( rand < finalPct )
                {
                    singleBuffInfo.CanCast = true;
                    parentInfo.RecordCastCount(index,singleBuffInfo.FinalBuffKey,1);
                    
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(this,$"第{index}层Buff 随机数{rand} 成功概率{finalPct} , 成功！ Buff {singleBuffInfo.FinalBuffKey} ");
#endif
                }
                else
                {
                    singleBuffInfo.CanCast = false;
                    
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(this,$"第{index}层Buff 随机数{rand} 成功概率{finalPct} , 失败.");
#endif
                }
            }

        }

        public void ProcessBuff(  FsBuffCastInfo buffInfo , FsCmd cmd , bool IsDamageBuff = false , bool IsRemove = true)
        {
            
#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"$>>>>>>>>>>>>>>>>>>>>>>>>【施加Buff结算】 Buff 目标 {buffInfo.Target?.DisplayName ?? ""} <<<<<<<<<<<<<<<<<<<$");
#endif
            // 队伍虚拟宿主不持有 buff（没有 BuffHandler）。全队发放的技能会给宿主也挂一份
            // （见 P10Ext.ApplySkillSelection 的 R3），其中 [TAR] Self(4) 类 buff 会把宿主当目标，
            // 因此在唯一入口处兜住：避免 NRE，同时保持"宿主无 buff"的设计。
            if ( buffInfo.Target == null || buffInfo.Target.IsDead || buffInfo.Target.IsRemoved || buffInfo.Target.IsTeamHost ) return;

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"$>>>>>>>>>>>>>>>>>>>>>>>>【施加Buff结算】 Buff Caster {buffInfo.BuffCasterConfig.casterType} |{buffInfo.BuffCasterConfig.buffCasters}<<<<<<<<<<<<<<<<<<<$");
#endif

            if ( buffInfo.BuffCasterConfig.casterType == FsBuffCasterType.None || buffInfo.BuffCasterConfig.buffCasters == null || buffInfo.BuffCasterConfig.buffCasters.Length == 0 )
            {
                return;
            }

        
#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"$>>>>>>>>>>>>>>>>>>>>>>>>【施加Buff结算】 技能{buffInfo.SourceSkill?.Key} 技能来源{buffInfo.Source?.DisplayName ?? ""} 伤害目标{buffInfo.Target?.DisplayName}<<<<<<<<<<<<<<<<<<<$");
#endif
#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"<----------------------------【Buff施放结算 阶段B1】---------------------------->");
#endif
            {
                var evt = GameEvent.Create<GE_AnyUnitCastBuffBeforeStepB1>(cmd);
                evt.BuffInfo = buffInfo;
                evt.DamageInfo = null;
                evt.RaiseToBattle(this);
                evt.Recycle();
            }

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"$>>>>>>>>>>>>>>>>>>>>>>>>【施加Buff结算】 施放次数 {buffInfo.BuffCnt} <<<<<<<<<<<<<<<<<<<$");
#endif

            var buffCnt = buffInfo.BuffCnt + buffInfo.ExtraBuffCnt;

            if ( IsDamageBuff && buffInfo.GetParentDamageInfo() != null )
            {
                buffCnt = buffInfo.GetParentDamageInfo().DmgCnt;
            }
            // Set up Basic Information for buff 
            buffInfo.castBuffResult = new FsBuffInfoProcessTag[buffCnt];
            buffInfo.successCastBuffData = new List<Dictionary<string,int>>();

            // buffInfo.castBuffIncrease = new int[buffCnt];
            // buffInfo.ExtraLayerIncrease = new int[buffCnt];
            for ( int i = 0; i < buffCnt;  ++ i )
            {
                buffInfo.castBuffResult[i] = FsBuffInfoProcessTag.None;
                buffInfo.successCastBuffData.Add(new Dictionary<string,int>());
                // buffInfo.ExtraLayerIncrease[i] = 0;
            }

            // Modify by self modifier 
            // FsBuffCastInfo.CalculateBuffModifier(this, buffInfo.parentInfo , buffInfo, buffInfo.Modifier , buffInfo.SourceSkill);
#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"<----------------------------【Buff施放结算 阶段B1】---------------------------->");
#endif
            {
                var evt = GameEvent.Create<GE_AnyUnitCastBuffBeforeB2>(cmd);
                evt.BuffInfo = buffInfo;
                evt.DamageInfo = null;
                evt.RaiseToBattle(this);
                evt.Recycle();
            }

            
#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"<----------------------------【Buff结算】---------------------------->");
#endif    
#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"结算次数 {buffCnt} , 结算类型 {buffInfo.BuffCasterConfig.casterType}");
#endif
            var buffSingleList = new List<FsBuffSingleCasterInfo>();
            // Calculate Buffer Info 
            for ( int i = 0; i < buffCnt;  ++ i )
            {
                if ( IsDamageBuff )
                {
                    var dmgInfo = buffInfo.GetParentDamageInfo();
                    if ( dmgInfo == null ) continue;
                    if ( dmgInfo.HasProcessTags(i, FsDamageInfoProcessTag.IsMiss) )
                    {
                        // do not cast buff 
                        buffInfo.castBuffResult[i] = FsBuffInfoProcessTag.None;
                        // buffInfo.castBuffIncrease[i] = 0;
                        continue;
                    }
                }
                if ( buffInfo.BuffCasterConfig.casterType == FsBuffCasterType.All )
                {
                    foreach ( var caster in buffInfo.BuffCasterConfig.buffCasters )
                    {
                        var buffSingle = FsBuffSingleCasterInfo.Create(this, buffInfo.Source, buffInfo.Target, caster, i, buffInfo, buffInfo.SourceSkill);
                        
                        ProcessCheckBuffSingle(buffInfo,buffSingle,cmd,i);
                        
                        if ( buffSingle.CanCast )
                            buffSingleList.Add(buffSingle);

                    }
                } else if ( buffInfo.BuffCasterConfig.casterType == FsBuffCasterType.RandomOne )
                {
                    var rand = RandomGen.Next(0, buffInfo.BuffCasterConfig.buffCasters.Length);
                    
                    var buffSingle = FsBuffSingleCasterInfo.Create(this, buffInfo.Source, buffInfo.Target, buffInfo.BuffCasterConfig.buffCasters[rand], i , buffInfo, buffInfo.SourceSkill);
                    
                    ProcessCheckBuffSingle(buffInfo,buffSingle,cmd,i);
                    
                    if ( buffSingle.CanCast )
                        buffSingleList.Add(buffSingle);
                }
            }

            foreach ( var buffSingle in buffSingleList )
            {
                // buffSingle.Target?.AddBuff(this,cmd,buffSingle);
                if ( buffSingle.CanCast )
                    ProcessAddBuffSingle( buffInfo, buffSingle, cmd );
            }

#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"<----------------------------【Buff施放后结算】---------------------------->");
#endif

            {
                var evt = GameEvent.Create<GE_AnyUnitCastBuffAfterB3>(cmd);
                evt.BuffInfo = buffInfo;
                evt.DamageInfo = null;
                evt.RaiseToBattle(this);
                evt.Recycle();
            }

            // 如果有dmg Info , 则 buff 的信息托管在dmgInfo上
            if ( IsDamageBuff )
            {
                var dmgInfo = buffInfo.GetParentDamageInfo();
                if ( dmgInfo != null )
                {
                    dmgInfo.AddBuff(buffInfo);
                } else {
                    if ( IsRemove )
                        FsBuffCastInfo.Remove(buffInfo);
                }
            } else {
                if ( IsRemove )
                    FsBuffCastInfo.Remove(buffInfo);
            }

            // 处理buffSingleList
            for ( int i = 0; i < buffSingleList.Count;  ++ i )
            {
                var buffSingle = buffSingleList[i];
                FsBuffSingleCasterInfo.Remove(buffSingle);
            }
            
#if UNITY_EDITOR
            FsBattleLogUnity.Log(this, $"$>>>>>>>>>>>>>>>>>>>>>>>>【施加Buff结算】 完成！ 技能{buffInfo.SourceSkill?.Key} 技能来源{buffInfo.Source?.DisplayName ?? ""} 目标{buffInfo.Target?.DisplayName}<<<<<<<<<<<<<<<<<<<$");
#endif
        }
    }

//         public void ProcessBuffByDmg(  FsBuffCastInfo buffInfo , FsCmd cmd )
//         {
//             if ( buffInfo.Target == null || buffInfo.Target.IsDead || buffInfo.Target.IsRemoved ) return;

//             var buffData = DataService.GetBuffData(buffInfo.Modifier.buffKey);

//             if ( buffData == null ) return;
//             if ( buffInfo.parentInfo == null || buffInfo.parentInfo.GetInfoType() != LinkableInfoType.Damage )
//                 return;

//             FsDamageInfo dmgInfo = buffInfo.GetParentDamageInfo();

//             if ( dmgInfo == null )
//             {
//                 ProcessBuff(  buffInfo , cmd );
//                 return;
//             }
            

//             var buffCnt = buffInfo.BuffCnt + buffInfo.ExtraBuffCnt;
// #if UNITY_EDITOR
//             FsBattleLogUnity.Log(this, $"$>>>>>>>>>>>>>>>>>>>>>>>>【施加Buff结算】 技能{buffInfo.SourceSkill?.Id} 技能来源{buffInfo.Source?.DisplayName ?? ""} 伤害目标{buffInfo.Target?.DisplayName}<<<<<<<<<<<<<<<<<<<$");
// #endif
//             // Set up Basic Information for buff 
//             buffInfo.BuffCnt = buffInfo.CalcluateBuffCnt(dmgInfo);
//             buffInfo.castBuffResult = new FsBuffInfoProcessTag[buffInfo.BuffCnt];
//             buffInfo.castBuffIncrease = new int[buffInfo.BuffCnt];
//             buffInfo.ExtraLayerIncrease = new int[buffInfo.BuffCnt];
//             for ( int i = 0; i < buffInfo.BuffCnt;  ++ i )
//             {
//                 buffInfo.castBuffResult[i] = FsBuffInfoProcessTag.None;
//                 buffInfo.ExtraLayerIncrease[i] = 0;
//             }

// #if UNITY_EDITOR
//             FsBattleLogUnity.Log(this, $"$>>>>>>>>>>>>>>>>>>>>>>>>【施加Buff结算】 施放次数 {buffInfo.BuffCnt} <<<<<<<<<<<<<<<<<<<$");
// #endif


//             // Modify by self modifier 
//             FsBuffCastInfo.CalculateBuffModifier(this, dmgInfo, buffInfo, buffInfo.Modifier , buffInfo.SourceSkill);

// #if UNITY_EDITOR
//             FsBattleLogUnity.Log(this, $"<----------------------------【Buff施放结算 阶段B1】---------------------------->");
// #endif
//             {
//                 var evt = GameEvent.Create<GE_AnyUnitCastBuffBefore>(cmd);
//                 evt.BuffInfo = buffInfo;
//                 evt.DamageInfo = dmgInfo;
//                 evt.RaiseToBattle(this);
//                 evt.Recycle();
//             }

//             var castPct = buffInfo.CastPct + buffInfo.ExtraCastPct;

//             var EffectAccurate = buffInfo.ExtraEffectAccurate;

//             if ( buffInfo.Source != null )
//             {
//                 EffectAccurate += buffInfo.Source.Property.Get(FsUnitPropertyType.EffectAccuratePct);
//             }
//             var EffectDefPct = buffInfo.ExtraEffectDefPct;
//             if ( buffInfo.Target != null )
//             {
//                 EffectDefPct += buffInfo.Target.Property.Get(FsUnitPropertyType.EffectDefPct);
//             }

//             int finalPct = Mathf.FloorToInt( castPct * 
//             Mathf.Max( 0.0f, 1.0f + EffectAccurate * 0.001f ) * 
//             Mathf.Max( 0.0f, 1.0f - EffectDefPct * 0.001f ));

//             // show the effect accurate and def 
//             // UnityEngine.Debug.Log($"Buff ID {buffInfo.FinalBuffKey} Base Pct {buffInfo.CastPct} Extra Pct {buffInfo.ExtraCastPct} Final Pct {finalPct} Effect Accurate {EffectAccurate} Effect Def Pct {EffectDefPct}");

//             // Calculate Buffer Info 
//             for ( int i = 0; i < buffInfo.BuffCnt;  ++ i )
//             {
//                 if ( dmgInfo.HasProcessTags(i, FsDamageInfoProcessTag.IsMiss) )
//                 {
//                     // do not cast buff 
//                     buffInfo.castBuffResult[i] = FsBuffInfoProcessTag.None;
//                     buffInfo.castBuffIncrease[i] = 0;
//                 }else if ( finalPct >= 0 )
//                 {
//                     var rand = RandomGen.Next(0, 1000);
//                     // UnityEngine.Debug.Log($"Buff ID {buffInfo.FinalBuffKey} Random {rand} Pct {finalPct}");

//                     if ( rand < finalPct )
//                     {
//                         buffInfo.castBuffResult[i] |= FsBuffInfoProcessTag.IsCastBuff;
//                         buffInfo.castBuffIncrease[i] = buffInfo.BuffLayerIncrease + buffInfo.ExtraLayerIncreaseOverall + buffInfo.ExtraLayerIncrease[i];
                        
// #if UNITY_EDITOR
//                         FsBattleLogUnity.Log(this,$"第{i}层Buff 随机数{rand} 成功概率{finalPct} , 成功！ Buff {buffInfo.FinalBuffKey} 叠加层数{buffInfo.castBuffIncrease[i]}");
// #endif
//                     }
//                     else
//                     {
//                         buffInfo.castBuffResult[i] = FsBuffInfoProcessTag.None;
//                         buffInfo.castBuffIncrease[i] = 0;
                        
// #if UNITY_EDITOR
//                         FsBattleLogUnity.Log(this,$"第{i}层Buff 随机数{rand} 成功概率{finalPct} , 失败.");
// #endif
//                     }
//                 }

//             }


//             buffInfo.Target.AddBuff(this,buffInfo);

//             {
//                 var evt = GameEvent.Create<GE_AnyUnitCastBuffAfter>(cmd);
//                 evt.BuffInfo = buffInfo;
//                 evt.DamageInfo = dmgInfo;
//                 evt.RaiseToBattle(this);
//                 evt.Recycle();
//             }


//             // 如果有dmg Info , 则 buff 的信息托管在dmgInfo 上
//             if ( dmgInfo != null )
//             {
//                 dmgInfo.AddBuff(buffInfo);
//             }else {
//                 // 否则，自己执行销毁处理
//                 FsBuffCastInfo.Remove(buffInfo);
//             }

//         }
//     }

}
