using GameFramework.Data;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace FrameSyncBattle
{
    public enum BuffType {
        None = 0 ,
        Default = 1,
        Dot = 2,
        Property = 3,
        Trigger = 4,
        DMG = 5,
        Lighting = 100,
    }
    public enum BuffCoverCheckType{
        None = 0,
        Key = 1 ,//Key相同判定为Cover
        Key_Source = 2 ,//Key和Source相同才判定为Cover
        Key_Source_Other = 3 ,//Key,Source,Other都相同时
        UniqueId = 4 , // 检查UniqueId
        Independent = 5,//完全独立 还不支持
    }
    public enum BuffCoverType
    {
        Ignore = 1,
        UseOld,
        UseNew,
    }
    public enum BuffCountCoverType
    {
        UseOld = 1,
        UseNew,
        Combine,
        UseBigger,
        UseSmaller,
    }
    public enum BuffTimeCoverType
    {
        UseRemain = 1,
        UseOld,
        UseNew,
        CombineRemainNew,
        CombineOldNew,
        UseRemainNewBigger,
        UseRemainNewSmaller,
        UseOldNewBigger,
        UseOldNewSmaller,
    }
    
    public struct BuffCoverOperate
    {
        /// <summary>
        /// 啥都不做，保留老的
        /// </summary>
        public static BuffCoverOperate IGNORE = new BuffCoverOperate() {BuffCoverType = BuffCoverType.Ignore};
        /// <summary>
        /// 使用新BUFF，累加层数，时间使用新
        /// </summary>
        public static BuffCoverOperate New_CountC_TimeN = new BuffCoverOperate() {BuffCoverType = BuffCoverType.UseNew,RemainTimeCoverType = BuffTimeCoverType.UseNew,CountCoverType = BuffCountCoverType.Combine};
        /// <summary>
        /// 使用老BUFF，累加层数，累加剩余时间与新时间
        /// </summary>
        public static BuffCoverOperate Old_CountC_TimeCRN = new BuffCoverOperate(){BuffCoverType = BuffCoverType.UseOld,RemainTimeCoverType = BuffTimeCoverType.CombineRemainNew,CountCoverType = BuffCountCoverType.Combine};
        /// <summary>
        /// 使用老BUFF，累加层数，使用大的时间
        /// </summary>
        public static BuffCoverOperate Old_CountC_TimeBigger = new BuffCoverOperate(){BuffCoverType = BuffCoverType.UseOld,RemainTimeCoverType = BuffTimeCoverType.UseRemainNewBigger,CountCoverType = BuffCountCoverType.Combine};

        public BuffCountCoverType CountCoverType;
        public BuffTimeCoverType RemainTimeCoverType;
        public BuffCoverType BuffCoverType;

        #region Cover

        public static BuffCoverOperate GetOpaFromBuffData ( BuffData data )
        {
            var result = new BuffCoverOperate();
            result.CountCoverType = data.CountCoverType;
            result.RemainTimeCoverType = data.RemainTimeCoverType;
            result.BuffCoverType = data.BuffCoverType;
            return result;
        }

        
        public static int GetCountCoverValue(BuffCountCoverType coverType,int old, int v)
        {
            int ret;
            switch (coverType)
            {
                case BuffCountCoverType.UseOld:
                    ret = old;
                    break;
                case BuffCountCoverType.UseNew:
                    ret = v;
                    break;
                case BuffCountCoverType.Combine:
                    ret = old + v;
                    break;
                case BuffCountCoverType.UseBigger:
                    ret = Mathf.Max(old, v);
                    break;
                case BuffCountCoverType.UseSmaller:
                    ret = Mathf.Min(old, v);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
            return ret;
        }

        private static int GetTimeCoverValue(BuffTimeCoverType coverType,int old,int remain, int v)
        {
            int ret;
            switch (coverType)
            {
                case BuffTimeCoverType.UseOld:
                    ret = old;
                    break;
                case BuffTimeCoverType.UseRemain:
                    ret = remain;
                    break;
                case BuffTimeCoverType.UseNew:
                    ret = v;
                    break;
                case BuffTimeCoverType.CombineOldNew:
                    ret = old + v;
                    break;
                case BuffTimeCoverType.CombineRemainNew:
                    ret = remain + v;
                    break;
                case BuffTimeCoverType.UseOldNewBigger:
                    ret = Mathf.Max(old, v);
                    break;
                case BuffTimeCoverType.UseOldNewSmaller:
                    ret = Mathf.Min(old, v);
                    break;
                case BuffTimeCoverType.UseRemainNewBigger:
                    ret = Mathf.Max(remain, v);
                    break;
                case BuffTimeCoverType.UseRemainNewSmaller:
                    ret = Mathf.Min(remain, v);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
            return ret;
        }

        #endregion
        
        public int GetCoverCount(int old, int v)
        {
            return GetCountCoverValue(CountCoverType, old, v);
        }
        public int GetCoverRemainTime(int old, int remain,int v)
        {
            return GetTimeCoverValue(RemainTimeCoverType, old,remain,v );
        }
    }

    /// <summary>
    /// 提供BuffKey
    /// </summary>
    public interface IBuffSource
    {
        string GetPartBuffKey();
    }
    
    public class AddBuffRequest
    {
        public SkillBase skill;
        public FsUnitLogic Source;
        public FsUnitLogic Target;
        public IBuffSource OtherSource;
        public FsBuffSingleCasterInfo buffInfo;
        public FsBuffCastInfo parentInfo;
        public string BuffKey;
        // public int MaxLayerCount;
        // public int AddCount;
        // public int LastTime;
        
        public void Reset()
        {
            Source = null;
            OtherSource = null;
            Target = null;
            BuffKey = null;
            // MaxLayerCount = 0;
            // AddCount = 0;
            // LastTime = 0;
        }

        private static readonly Stack<AddBuffRequest> RequestPool = new Stack<AddBuffRequest>();

        public static AddBuffRequest Allocate(){
            AddBuffRequest request = null;
            if(RequestPool.Count == 0){
                request = new AddBuffRequest();
            }else{
                request = RequestPool.Pop();
            }
            return request;
        }
        public static void Recycle(AddBuffRequest request){
            request.Reset();
            RequestPool.Push(request);
        }
    }

    public class BuffBase
    {
        public const int BuffPropertyLevel = 1;
        
        /**Buff实例类型*/
        public string Id { get; set; }
        /**独立组ID*/
        public string UniqueId { get; set; }
        /**运行时身份Key用来检查冲突*/
        public string RuntimeKey { get; set; }
        public BuffCoverCheckType CoverCheckType { get; set; }
        public int Count { get; set; }
        public int MaxLayerCount { get; set; }

        public BuffDurationType DurationType { get; set; }
        public BuffTriggerType TriggerType { get; set; }
        // float in second （ 计时器，正向计时）
        public float Timer { get; set; }
        public int TimerMSInt => Mathf.RoundToInt( 1000f * Timer);

        // 回合计时器 （ 1000 为一个回合，正向计时）
        public int TurnTimmer { get; set; }
        // int in ms 
        public int LastTime { get; set; }
        public int TriggerInterval { get; set; }
        public int TriggerCounter = 0;
        public int TriggerMaxCount { get; set; }

        // 触发间隔计时器 （ 触发间隔，反向计时）
        public float IntervalTimer { get; set; }
        public int IntervalTimerMSInt => Mathf.RoundToInt( 100f * IntervalTimer);
        public int LayerDecrease { get; set; }
        public string BuffIcon { get; set; }
        public BuffFlagTags FlagTags { get; set; }

        // Buff 的来源
        public FsUnitLogic Source;
        public FsUnitLogic ReportOwner { get; private set; }
        public SkillBase SourceSkill;

        // Buff 挂载的对象
        public FsUnitLogic Ownner;
        public IBuffSource OtherSource;

        public int ExtraValuePct;

        public bool IsInfinite => LastTime <= 0;

        public bool IsNeedToRemove()
        {
            if ( Ownner.IsDead ) return true;
            if ( IsInfinite ) return false;

            switch( DurationType )
            {
                case BuffDurationType.ByTime:
                    // Timer 单位是「秒」（LogicFrame 累加 FrameLength = 1/Fps），LastTime 单位是「毫秒」（配置 6000 = 6 秒），
                    // 必须换算到同一单位再比较；否则时间型 buff 要 6000 秒才到期，实际表现为全场不失效
                    // （例如钢熊 BUF_bear_taunt 的嘲讽标记不脱落，进而永久劫持友方/全体索敌）。
                    return TimerMSInt >= LastTime;
                case BuffDurationType.ByTurn:
                    return TurnTimmer >= LastTime;
                default:
                    break;
            }
            return false;
        }

        virtual public string GetEffect()
        {
            return "[NONE]";
        }

        virtual public BuffType BuffType => BuffType.Default;

        /// <summary>
        /// 软消除，先消除buff 层数，如果buff层数不为0，则返回true，说明不需要硬消除，
        /// 否则返回false，说明软消除失败，需要进行硬消除
        /// </summary>
        /// <returns></returns>
        public bool SoftRemove()
        {
            // 实际扣掉的层数必须夹到 countBefore：LayerDecrease=99 / Count=1 时实际只掉 1 层。
            // 若把 -LayerDecrease 原样传给效果层，会多退 98 层的量（属性被拉成负数）。
            // 注意：LayerDecrease<=0 时 removed=0，Count 不减 → 本方法会一直返回 true
            //（common_stun 即此配置，到期后每帧重复进入，永不硬移除）。
            int removed = Mathf.Clamp(LayerDecrease, 0, Count);
            Count -= removed;
            if ( Count <= 0 )
            {
                Count = 0;
                // 先同步效果再硬移除：子类账本（如 P10Buff_Property.m_appliedLayer）据此扣减，
                // 剩余部分由 OnDeAttach 收尾。
                NotifyLayerChanged(-removed);
                return false;
            }

            LastTime += TriggerInterval;
            // 软消除存活：层数掉了，效果必须同步下降
            NotifyLayerChanged(-removed);
            return true;
        }

        public int GetRemainTime()
        {
            if (IsInfinite) return int.MaxValue;
            switch( DurationType )
            {
                case BuffDurationType.ByTime:
                    return Mathf.Clamp( LastTime - TimerMSInt , 0 , int.MaxValue);
                case BuffDurationType.ByTurn:
                    return LastTime;
                default:
                    throw new ArgumentOutOfRangeException();
            }
            //  return int.MaxValue;
            // var remain =  LastTime - Timer;
            // if (remain < 0) remain = 0;
            // return remain;
        }
        

        private int GetValidCount(int cnt)
        {
            if (cnt > this.MaxLayerCount && MaxLayerCount > 0)
            {
                cnt = MaxLayerCount;
            }
            if (cnt < 1)
            {
                cnt = 1;
            }
            return cnt;
        }

        public bool IsGood( FsBattleLogic battle )
        {
            var data = battle.DataService.GetBuffData(Id);
            return data.HasFlagTag(BuffFlagTags.IsGood);
        }
        
        public bool IsBad ( FsBattleLogic battle )
        {
            var data = battle.DataService.GetBuffData(Id);
            return data.HasFlagTag(BuffFlagTags.IsBad);
        }

        protected virtual void OnInitData(FsBattleLogic battle,BuffData data)
        {
            
        }
        
        protected virtual void OnAttach(FsBattleLogic battle)
        {
            battle.LogicEventHandler.GRegist<GE_AnyUnitCastSkill>(OnAnyUnitCastSkill);
            battle.LogicEventHandler.GRegist<GE_AnyUnitEndCastSkill>(OnAnyUnitEndCastSkill);
        }

        protected virtual void OnRefresh(FsBattleLogic battle,AddBuffRequest data,int changeCnt)
        {
            
        }

        /// <summary>
        /// 层数发生【实际】变化时回调（施放叠层/削减、到期衰减），delta 为本次真实净变化，可为负；delta==0 不会回调。
        ///
        /// 为什么需要它：<see cref="Count"/> 有三个写入点 —— SetAttach(首次附加，走 OnAttach)、
        /// <see cref="Refresh"/>(施放叠层/削减)、<see cref="SoftRemove"/>(到期衰减)。
        /// <see cref="OnRefresh"/> 的签名要求一个 AddBuffRequest（施放上下文），到期时不存在，
        /// 所以"到期掉层"过去没有任何通知子类的通道，按层数缩放的持久效果（如 tmpl_buff_property）
        /// 会在掉层时与属性脱节。本方法是"层数变化"的统一出口。
        ///
        /// 约定：任何按 Count 缩放的持久效果，必须在这里维护自己的账本（实际挂了多少层），
        /// 并在 OnDeAttach 按账本一次性还清 —— 不要直接用 Count 回退，它可能已被框架改写。
        /// </summary>
        protected virtual void OnLayerChanged(FsBattleLogic battle, int delta)
        {
            
        }

        /// <summary>
        /// <see cref="OnLayerChanged"/> 的安全包装：delta 为 0 或无战斗引用时不通知。
        /// </summary>
        private void NotifyLayerChanged(int delta)
        {
            if (delta == 0) return;
            var battle = Ownner?.RefBattle;
            if (battle == null) return;
            OnLayerChanged(battle, delta);
        }

        protected virtual void OnDeAttach(FsBattleLogic battle)
        {
            battle.LogicEventHandler.GUnRegist<GE_AnyUnitCastSkill>(OnAnyUnitCastSkill);
            battle.LogicEventHandler.GUnRegist<GE_AnyUnitEndCastSkill>(OnAnyUnitEndCastSkill);
            
        }

        protected virtual void OnFrame(FsBattleLogic battle, float deltaTime, FsCmd cmd )
        {

        }

        
        private void OnAnyUnitCastSkill(GE_AnyUnitCastSkill evt)
        {
            if ( evt.Source == Ownner )
            {
                OnTurnBegin(evt.Battle,evt.Battle.GetCurrentCmd());
            }
        }

        private void OnAnyUnitEndCastSkill(GE_AnyUnitEndCastSkill evt)
        {
            if ( evt.Source == Ownner )
            {
                OnTurnEnd(evt.Battle,evt.Battle.GetCurrentCmd());
            }
        }


        // public virtual BuffCoverOperate CoverCheck(FsUnitLogic source,FsUnitLogic target,AddBuffRequest request){
        //     //data是要用来创建新buff的data 如果要比较来选择返回结果的话，对data进行比较


        //     return BuffCoverOperate.New_CountC_TimeN;
        // }

        public void LogicFrame(FsBattleLogic battle, FsCmd cmd)
        {
            var deltaTime = battle.GetFrameDeltaTime(cmd);
            OnFrame(battle, deltaTime,cmd);
            Timer += deltaTime;
            IntervalTimer -= deltaTime;
        }

        protected bool IsIntervalTimerPass()
        {
            return IntervalTimer <= 0;
        }

        protected void ResetInternalTimer()
        {
            IntervalTimer = TriggerInterval * 0.001f;
        }

        public int GetTimmer()
        {
            if ( DurationType == BuffDurationType.ByTurn )
            {
                return TurnTimmer;
            }
            return TimerMSInt;
        }

        virtual public void OnTurnBegin(FsBattleLogic battle, FsCmd cmd)
        {

        }


        virtual public void OnTurnEnd(FsBattleLogic battle, FsCmd cmd)
        {

            TurnTimmer += 1000;

            if ( DurationType == BuffDurationType.ByTurn )
            {
                
#if UNITY_EDITOR
           FsBattleLogUnity.Log(battle, $"<--------------【Buff 回合结束】Buff名 : {Id}  持有者 : {Ownner?.DisplayName} 技能来源 :{SourceSkill?.Key} Buff类型 :{BuffType}  持续类型 :{DurationType} 回合 :{TurnTimmer} / {LastTime} ------------------------------>");
#endif
            }
        }

        public void AddTriggerCounter()
        {
            TriggerCounter++;
        }

        public bool IsTriggerCountPass()
        {
            if ( TriggerMaxCount <= 0 ) return true;
            return TriggerCounter < TriggerMaxCount;
        }

        /// <summary>
        /// 初始化应用data相关数据
        /// </summary>
        /// <param name="battle"></param>
        /// <param name="data"></param>
        private void InitData(FsBattleLogic battle,BuffData data)
        {
            this.Id = data.Id;
            this.CoverCheckType = data.CoverCheckType;
            this.BuffIcon = data.BuffIcon;
            this.FlagTags = data.FlagTags;
            this.DurationType = data.durationType;
            this.TriggerType = data.triggerType;

            OnInitData(battle,data);
        }

        /// <summary>
        /// Buff冲突不为忽略切保留旧Buff时 一般关注层数的变化
        /// Buff计时器会重置
        /// </summary>
        /// <param name="battle"></param>
        /// <param name="data"></param>
        /// <param name="changeCount"></param>
        public void Refresh(FsBattleLogic battle, AddBuffRequest data, int changeCount)
        {
            this.Timer = 0;
            this.TurnTimmer = 0;
            this.IntervalTimer = 0;
            int realAddCnt = 0;
            if (changeCount != 0)
            {
                int oriCount = Count;
                Count = GetValidCount(Count + changeCount);
                realAddCnt = Count - oriCount;
            }

            OnRefresh(battle, data, realAddCnt);
            // 层数真实变化（已按 MaxLayerCount 夹过）→ 通知子类同步效果与账本。
            // 与 OnRefresh 并存：OnRefresh 保留"被刷新"语义，OnLayerChanged 是层数变化的唯一出口。
            // 走 NotifyLayerChanged 以遵守"delta==0 不回调"的约定。
            NotifyLayerChanged(realAddCnt);
        }

        /// <summary>
        /// Buff对象被附加时
        /// </summary>
        /// <param name="battle"></param>
        /// <param name="buffKey"></param>
        /// <param name="other"></param>
        /// <param name="source"></param>
        /// <param name="target"></param>
        /// <param name="data"></param>
        /// <param name="count"></param>
        /// <param name="lastTime"></param>
        public void SetAttach(FsBattleLogic battle,string buffKey,IBuffSource other,FsUnitLogic source,FsUnitLogic target,BuffData data,int count,int lastTime , AddBuffRequest request)
        {
            this.RuntimeKey = buffKey;
            InitData(battle,data);
            this.Count = count;
            this.LastTime = lastTime;
            this.Source = source;
            ReportOwner = request.buffInfo.ReportOwner;
            this.SourceSkill = request.buffInfo.SourceSkill;
            this.OtherSource = other;
            this.Ownner = target;
            this.Timer = 0;
            this.TurnTimmer = 0;
            this.TriggerCounter = 0;
            this.MaxLayerCount = data.MaxLayerCount + request.buffInfo.ExtraMaxLayerCount;
            this.TriggerInterval = Mathf.Max( data.TriggerInterval + request.buffInfo.ExtraTriggerInterval , 0);
            this.ExtraValuePct = request.buffInfo.ExtraValuePct;
            this.IntervalTimer = 0;
            this.LayerDecrease = data.LayerDecrease + request.buffInfo.ExtraLayerDecrease;
            this.TriggerMaxCount = data.TriggerMaxCount + request.buffInfo.ExtraTriggerCount;
            OnAttach(battle);
        }
        
        /// <summary>
        /// Buff被去除附加时
        /// </summary>
        public void SetDeAttach(FsBattleLogic battle){
            OnDeAttach(battle);
        }

        #region RuntimeKey

        public static string GetBuffRuntimeKey( BuffData buffData , FsUnitLogic Source , IBuffSource OtherSource){
            // UnityEngine.Debug.Log($"GetBuffRuntimeKey {request.Data.Id} {request.Source?.Id} {request.OtherSource?.GetPartBuffKey()}");

            switch (buffData.CoverCheckType){
                case BuffCoverCheckType.Key:
                    return GetBuffRuntimeKey(buffData.Id,null,null);
                case BuffCoverCheckType.Key_Source:
                    return GetBuffRuntimeKey(buffData.Id, Source, null);
                // case BuffCoverCheckType.Key_Source_Other:
                //     return GetBuffRuntimeKey(request.Data.Id, request.Source, request.OtherSource);
                case BuffCoverCheckType.UniqueId:
                    return GetBuffRuntimeKey(buffData.UniqueId, null, null);
                case BuffCoverCheckType.Independent:
                    return GetIndependentBuffRuntimeKey(buffData.Id, Source, OtherSource);
            }

            // 未支持的 CoverCheckType 不能返回 null：HandleAddRequest / RemoveBuff 会把它当字典键，
            // Dictionary 以 null 为键会抛 ArgumentNullException，直接把整条 AddBuff 链路打断，
            // 而"配表填错"不该升级成战斗崩溃。这里降级为 Key 语义（同 Key 互相覆盖），
            // 只让冲突判定比配置预期更保守，Buff 本身仍正常生效，并留下可定位的报错。
            FsDebug.LogError(
                $"[Buff] 未支持的 CoverCheckType={buffData.CoverCheckType}({(int)buffData.CoverCheckType})，Buff={buffData.Id}。" +
                $"当前仅支持 Key(1)/Key_Source(2)/UniqueId(4)；Key_Source_Other(3) 与 Independent(5) 尚未实现。" +
                $"已降级为 Key 语义（同 Key 互相覆盖），请修正配表。");
            return GetBuffRuntimeKey(buffData.Id, null, null);
        }

        /// <summary>
        /// 该冲突判定策略是否有实现。与 <see cref="GetBuffRuntimeKey"/> 的 switch 保持一致；
        /// 新增 case 时两处必须同步，供配表静态校验在开局前提前发现问题。
        /// </summary>
        public static bool IsSupportedCoverCheckType(BuffCoverCheckType type)
        {
            switch (type)
            {
                case BuffCoverCheckType.Key:
                case BuffCoverCheckType.Key_Source:
                case BuffCoverCheckType.UniqueId:
                case BuffCoverCheckType.Independent:
                    return true;
                default:
                    return false;
            }
        }

        
        // public static string GetBuffRuntimeKey(BuffBase buffBase){
        //     switch (buffBase.CoverCheckType){
        //         case BuffCoverCheckType.Key:
        //             return GetBuffRuntimeKey(buffBase.Id,null,null);
        //         case BuffCoverCheckType.Key_Source:
        //             return GetBuffRuntimeKey(buffBase.Id, buffBase.Source, null);
        //         case BuffCoverCheckType.Key_Source_Other:
        //             return GetBuffRuntimeKey(buffBase.Id, buffBase.Source, buffBase.OtherSource);
        //         case BuffCoverCheckType.Independent:
        //             return GetIndependentBuffRuntimeKey(buffBase.Id, buffBase.Source, buffBase.OtherSource);
                    
        //     }
        //     return null;
        // }

        /// <summary>
        /// 计算出buff的运行时key
        /// key = type-source-other
        /// </summary>
        /// <param name="typeKey"></param>
        /// <param name="source"></param>
        /// <param name="other"></param>
        /// <returns></returns>
        public static string GetBuffRuntimeKey(string typeKey, FsUnitLogic source, IBuffSource other)
        {
            string sourceId = source != null ? source.Id.ToString() : "n";
            string otherKey = other != null ? other.GetPartBuffKey() : "n";
            return BuildRuntimeKey(typeKey, sourceId, otherKey);
        }

        static public int IndependentBuffCounter = 10000; 
        

        /// <summary>
        /// 目前用一个不是很好的方法实现buff id 的独立，之后尝试更改
        /// </summary>
        /// <param name="typeKey"></param>
        /// <param name="source"></param>
        /// <param name="other"></param>
        /// <returns></returns>
        public static string GetIndependentBuffRuntimeKey(string typeKey, FsUnitLogic source, IBuffSource other)
        {

            // string sourceId = source != null ? source.Id.ToString() : "n";
            // string otherKey = other != null ? other.GetPartBuffKey() : "n";
            // string IndependentIndex = ( IndependentBuffCounter++ ).ToString();

            // return BuildRuntimeKey(typeKey + IndependentIndex, sourceId, otherKey);
            return typeKey + "-Ind"+(IndependentBuffCounter++);
        }


        private static string BuildRuntimeKey(string typeKey, string sourceKey, string other){
            StringBuilder sb = new StringBuilder();
            sb.Append(typeKey).Append('-').Append(sourceKey).Append('-').Append(other);
            return sb.ToString();
        }
        #endregion
    }
}
