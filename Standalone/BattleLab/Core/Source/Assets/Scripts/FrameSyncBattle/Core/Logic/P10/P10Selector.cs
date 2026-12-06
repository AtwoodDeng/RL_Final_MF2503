using System.Collections.Generic;
using UnityEngine;

namespace FrameSyncBattle
{
    public interface IP10TargetSelect
    {
        void InitTargetSelectConfig(FsBattleLogic battle,string key, string config);
        /// <summary>
        /// 技能选择作用目标
        /// </summary>
        /// <param name="battle"></param>
        /// <param name="source">技能施法者</param>
        /// <param name="castPoint">技能释放位置</param>
        /// <param name="results">单位容器</param>
        void Select(FsBattleLogic battle,FsUnitLogic source,Vector3 castPoint,List<FsUnitLogic> results);
    }
    /*
    自己			
    前排顺序（指从1→5）	1友方2敌方		
    后排顺序（指从5→1）	1友方2敌方		
    全体	1友方2敌方		
    敌方目标区域	在技能攻击距离内，选取最近的一个敌人，并以他为圆心选取所有其他角色		
    我方目标区域	在技能攻击距离内，选取最近的一个友方，并以他为圆心选取所有其他角色		
    攻击力	1友方最高，2友方最低，3敌方最高，4敌方最低		
    血量	1友方最高，2友方最低，3敌方最高，4敌方最低		
    我方特定职业	职业id		
    敌方特定职业	职业id		
    */


    public class P10SkillErrorSelector : IP10TargetSelect
    {
        public string Key;
        public string Config;

        public void InitTargetSelectConfig(FsBattleLogic battle, string key, string config)
        {
            this.Key = key;
            this.Config = config;
        }

        public void Select(FsBattleLogic battle, FsUnitLogic source, Vector3 castPoint, List<FsUnitLogic> results)
        {
            FsDebug.LogError($"类型未匹配的技能选择器 {Key},{Config}");
        }
    }

    [P10TypeKey("selector")]
    public class P10SkillEffectSelector : IP10TargetSelect
    {
        public UnitSelectFilter Filters;
        public float Radius;
        public int Count;

        public void InitTargetSelectConfig(FsBattleLogic battle,string key, string config)
        {
            var prr = P10ConfigUtils.Split2ConfigProperty(config);
            Filters = (UnitSelectFilter) prr.ParseULong(0);
            Radius = prr.ParseFloat(1);
            Count = prr.ParseInt(2);
        }

        public void Select(FsBattleLogic battle, FsUnitLogic source,Vector3 castPoint, List<FsUnitLogic> results)
        {
            if (Count <= 0)
            {
                FsUnitSelectUtils.FillTargetsInRange2D(results, battle, source, Filters, castPoint, Radius);
            }
            else
            {
                var list = FsUnitSelectUtils.SelectTargetsInRange2D(battle, source, Filters, castPoint, Radius);
                //不排序了直接加满
                if (Count >= list.Count)
                {
                    results.AddRange(list);
                    return;
                }
                //按距离排序
                FsUnitSelectUtils.SortList(battle,castPoint,list,SelectTargetSort.Near);
                for (int i = 0; i < Count; i++)
                {
                    results.Add(list[i]);
                }
            }
        }
    }
    
    
}