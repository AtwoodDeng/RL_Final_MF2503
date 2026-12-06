using System;
using System.Collections.Generic;

namespace FrameSyncBattle
{
    /// <summary>
    /// 一个Buff有多个标签状态
    /// 像一些Buff也允许又属于有益有属于有害 但是通常设计上应该避免
    /// </summary>
    [Flags]
    public enum BuffFlagTags : ulong
    {
        None = 0,
        /**有益的*/
        IsGood = 1<<1,
        /**有害的*/
        IsBad =1<<2,
    }

    public enum BuffCleanableTag : int
    {
        None = 0,
        /**不可被其他效果清除*/
        UnCleanable = 1<<0,

    }

    public enum BuffDurationType : int 
    {
        None = 0,
        ByTime = 1 ,
        ByTurn = 2 ,
    }

    public enum BuffTriggerType : int
    {
        None = 0,
        Always = 1,
        ByInterval = 2,
        OnTurnBegin = 3,
        OnTurnEnd = 4,
        ByReceiveDamage = 5,
    }
    
    /// <summary>
    /// Buff静态配置
    /// </summary>
    public class BuffData
    {
        /**Buff实例类型Key 一个代码模板可以有多个变体类型实例*/
        public string Id = null;
        public string UniqueId;//添加时会移除其他已经存在的具有相同UniqueId的Buff
        public string GroupId;//GroupKey（BUFG_*）；SBM 组匹配用，为空时回退按 Key 匹配
        
        /**对象处理*/
        public BuffCoverType BuffCoverType;

        /**层数处理*/
        public BuffCountCoverType CountCoverType;

        /**剩余时间处理*/
        public BuffTimeCoverType RemainTimeCoverType;

        // 信息数据
        public string BuffIcon;
        public string Desc;
        public string Name;


        /**代码模板Key*/
        public string TemplateKey = null;
        public BuffCoverCheckType CoverCheckType = BuffCoverCheckType.Key;
        public int MaxLayerCount = 1;
        public int LayerIncrease = 1;
        public int LayerDecrease = 1;
        public int CastPct = 0;

        // 持续
        public BuffDurationType durationType;
        // 持续时间(ms)
        public int LastTime = 0;

        // 触发 
        public BuffTriggerType triggerType;
        // 触发间隔(ms)
        public int TriggerInterval = 0;
        // 触发次数 
        public int TriggerMaxCount = 0;

        public BuffFlagTags FlagTags = BuffFlagTags.None;
        public BuffCleanableTag CleanableTag = BuffCleanableTag.None;
        public FsTargetSelector TargetSelector;
        /**TODO 持有者身上特效*/
        public string BodyFx;
        // 持有者获得buff 时的特效
        public string ShowUpFx;
        
        public T As<T>() where T : BuffData
        {
            return this as T;
        }

        public bool HasFlagTag( BuffFlagTags tag )
        {
            return (FlagTags & tag) != 0;
        }


        virtual public void CopyFrom( BuffData other )
        {
            this.Id = other.Id;
            this.UniqueId = other.UniqueId;
            this.GroupId = other.GroupId;
            this.MaxLayerCount = other.MaxLayerCount;
            this.LayerIncrease = other.LayerIncrease;
            this.LayerDecrease = other.LayerDecrease;
            this.CastPct = other.CastPct;
            this.durationType = other.durationType;
            this.LastTime = other.LastTime;
            this.triggerType = other.triggerType;
            this.TriggerInterval = other.TriggerInterval;
            this.TriggerMaxCount = other.TriggerMaxCount;

            this.TemplateKey = other.TemplateKey;
            this.BuffIcon = other.BuffIcon;
            this.FlagTags = other.FlagTags;
            this.CleanableTag = other.CleanableTag;
            this.TargetSelector = other.TargetSelector;
            this.CoverCheckType = other.CoverCheckType;
            this.BodyFx = other.BodyFx;
            this.Desc = other.Desc;
            this.Name = other.Name;
        }
        /*
        protected Dictionary<string,string> CustomParamMap = new();//额外数据
        
        
        public BuffData SetValue(string k, int v)
        {
            CustomParamMap.Add(k,""+v);
            return this;
        }
        public BuffData SetValue(string k, float v){
            CustomParamMap.Add(k,""+v);
            return this;
        }
        public BuffData SetValue(string k, bool v){
            CustomParamMap.Add(k,""+v);
            return this;
        }
        public BuffData SetValue(string k, string v){
            CustomParamMap.Add(k,v);
            return this;
        }
        public int GetInt(string k){
            if(!CustomParamMap.ContainsKey(k))return 0;
            string v = CustomParamMap[k];
            return int.Parse(v);
        }
        public float GetFloat(string k){
            if(!CustomParamMap.ContainsKey(k))return 0;
            string v = CustomParamMap[k];
            return float.Parse(v);
        }
        public bool GetBoolean(string k){
            if(!CustomParamMap.ContainsKey(k))return false;
            string v = CustomParamMap[k];
            return bool.Parse(v);
        }
        public string GetString(string k){
            if(!CustomParamMap.ContainsKey(k))return null;
            string v = CustomParamMap[k];
            return v;
        }
        */
    }
}