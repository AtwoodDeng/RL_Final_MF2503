using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Hotfix
{
    public class DataCfgDrop
    {
        private Dictionary<long, DRDrop> _datas = new Dictionary<long, DRDrop>();
        private DicCache<List<DropRuleItem>> _cacheDropList = new DicCache<List<DropRuleItem>>();
        public void Init()
        {
            _datas.Clear();
            var dataTable = GameEntry.DataTable.GetDataTable<DRDrop>();
            var rows = dataTable.GetAllDataRows();
            foreach (var row in rows)
            {
                _datas.Add(row.Id, row);
            }
        }
        public DRDrop Get(long id)
        {
            if (_datas.TryGetValue(id, out var data))
                return data;
            throw new Exception($"find not id:{id}");
        }
        //获取对应池子的掉落规则
        public int GetDropRule(int id,int dropPool)
        {
            var data = Get(id);
            if (dropPool == 1)
                return data.DropRule1;
            else if (dropPool == 2)
                return data.DropRule2;
            else if (dropPool == 3)
                return data.DropRule3;
            Debug.LogError($"随机池子选择不正确：{dropPool}");
            return data.DropRule1; //默认返回池子1的规则
        }
        //获取对应池子的掉落数量
        public int GetDropCount(int id, int dropPool)
        {
            var data = Get(id);
            if (dropPool == 1)
                return data.DropCount1;
            else if (dropPool == 2)
                return data.DropCount2;
            else if (dropPool == 3)
                return data.DropCount3;
            Debug.LogError($"随机池子选择不正确：{dropPool}");
            return data.DropCount1; //默认返回池子1的规则
        }
        //获取所有池子的数据列表
        public void GetAllDropList(int id, List<DropRuleItem> dataList)
        {
           for (int i = 1; i <= 3; i++)
           {
               var list = GetDropList(id, i);
               dataList.AddRange(list);
           }
        }
        //获取对应的数据列表
        public List<DropRuleItem> GetDropList(int id, int dropPool)
        {
            if (_cacheDropList.TryGetValue(id, dropPool, out var list))
                return list;
            switch (dropPool)
            {
                case 1:
                    list = GetDropList1(id);
                    break;
                case 2:
                    list = GetDropList2(id);
                    break;
                case 3:
                    list = GetDropList3(id);
                    break;
                default:
                    throw new Exception($"GetDropList not support dropPool:{dropPool}");
            }
            _cacheDropList.Add(id,dropPool, list);
            return list;
        }
        private List<DropRuleItem> GetDropList1(int id)
        {
            var data = Get(id);
            var drop1 = data.DropList1;
            var tmp = new List<DropRuleItem>();
            if (string.IsNullOrEmpty(drop1))
                return tmp;
          
            var strArray1 = drop1.Split('|');
            foreach (var str1 in strArray1)
            {
                var strArray2 = str1.Split('#');
                var data1 = new DropRuleItem();
                data1.Type = int.Parse(strArray2[0]);
                data1.Id = int.Parse(strArray2[1]);
                data1.Count = int.Parse(strArray2[2]);
                data1.Weight = int.Parse(strArray2[3]);
                tmp.Add(data1);
            }
            return tmp;
        }
        private List<DropRuleItem> GetDropList2(int id)
        {
            var data = Get(id);
            var drop1 = data.DropList2;
            var tmp = new List<DropRuleItem>();
            if (string.IsNullOrEmpty(drop1))
                return tmp;
           
            var strArray1 = drop1.Split('|');
            foreach (var str1 in strArray1)
            {
                var strArray2 = str1.Split('#');
                var data1 = new DropRuleItem();
                data1.Type = int.Parse(strArray2[0]);
                data1.Id = int.Parse(strArray2[1]);
                data1.Count = int.Parse(strArray2[2]);
                data1.Weight = int.Parse(strArray2[3]);
                tmp.Add(data1);
            }
            return tmp;
        }
        private List<DropRuleItem> GetDropList3(int id)
        {
            var data = Get(id);
            var drop1 = data.DropList3;
            var tmp = new List<DropRuleItem>();
            if (string.IsNullOrEmpty(drop1))
                return tmp;
            var strArray1 = drop1.Split('|');
            foreach (var str1 in strArray1)
            {
                var strArray2 = str1.Split('#');
                var data1 = new DropRuleItem();
                data1.Type = int.Parse(strArray2[0]);
                data1.Id = int.Parse(strArray2[1]);
                data1.Count = int.Parse(strArray2[2]);
                data1.Weight = int.Parse(strArray2[3]);
                tmp.Add(data1);
            }
            return tmp;
        }
    }
    public class DropRuleItem:IWeightIdItem
    {
        public int Type { get; set; }
        public int Id { get; set; }
        public int Count { get; set; }
        public int Weight { get; set; }
    }
}