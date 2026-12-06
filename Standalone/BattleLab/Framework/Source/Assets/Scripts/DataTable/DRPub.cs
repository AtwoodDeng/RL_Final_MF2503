//------------------------------------------------------------
// 此文件由工具自动生成，请勿直接修改。
//------------------------------------------------------------

using GameFramework;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace Game.Hotfix
{
    /// <summary>
    /// 抽卡表。
    /// </summary>
    public class DRPub : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取编号。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取卡池名称。
        /// </summary>
        public string Name
        {
            get;
            set;
        }

        /// <summary>
        /// 获取新手。
        /// </summary>
        public string NewPlayerPool
        {
            get;
            set;
        }

        /// <summary>
        /// 获取新手衍生。
        /// </summary>
        public string NewPlayerExtraPool
        {
            get;
            set;
        }

        /// <summary>
        /// 获取基础。
        /// </summary>
        public string BasePool
        {
            get;
            set;
        }

        /// <summary>
        /// 获取保底。
        /// </summary>
        public string Guarantee
        {
            get;
            set;
        }

        /// <summary>
        /// 获取品质、显示概率、英雄。
        /// </summary>
        public string Show
        {
            get;
            set;
        }

        /// <summary>
        /// 获取单抽消耗道具。
        /// </summary>
        public string Cost
        {
            get;
            set;
        }

        /// <summary>
        /// 获取单抽消耗货币。
        /// </summary>
        public string CostMoney
        {
            get;
            set;
        }

        /// <summary>
        /// 获取额外获得道具。
        /// </summary>
        public string GetItem
        {
            get;
            set;
        }

        /// <summary>
        /// 获取免费时间。
        /// </summary>
        public int FreeTime
        {
            get;
            set;
        }

        /// <summary>
        /// 获取前端显示数量的卡池id。
        /// </summary>
        public int ShowCount
        {
            get;
            set;
        }

        /// <summary>
        /// 获取Language。
        /// </summary>
        public int Desc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取Language。
        /// </summary>
        public int Desc2
        {
            get;
            set;
        }

        public override bool ParseDataRow(string dataRowString, object userData)
        {
            string[] columnStrings = dataRowString.Split(DataTableExtension.DataSplitSeparators);
            for (int i = 0; i < columnStrings.Length; i++)
            {
                columnStrings[i] = columnStrings[i].Trim(DataTableExtension.DataTrimSeparators);
            }

            int index = 0;
            index++;
            m_Id = long.Parse(columnStrings[index++]);
            Name = columnStrings[index++];
            NewPlayerPool = columnStrings[index++];
            NewPlayerExtraPool = columnStrings[index++];
            BasePool = columnStrings[index++];
            Guarantee = columnStrings[index++];
            Show = columnStrings[index++];
            Cost = columnStrings[index++];
            CostMoney = columnStrings[index++];
            GetItem = columnStrings[index++];
            FreeTime = int.Parse(columnStrings[index++]);
            ShowCount = int.Parse(columnStrings[index++]);
            Desc = int.Parse(columnStrings[index++]);
            Desc2 = int.Parse(columnStrings[index++]);

            GeneratePropertyArray();
            return true;
        }

        public override bool ParseDataRow(byte[] dataRowBytes, int startIndex, int length, object userData)
        {
            using (MemoryStream memoryStream = new MemoryStream(dataRowBytes, startIndex, length, false))
            {
                using (BinaryReader binaryReader = new BinaryReader(memoryStream, Encoding.UTF8))
                {
                    m_Id = binaryReader.Read7BitEncodedInt64();
                    Name = binaryReader.ReadString();
                    NewPlayerPool = binaryReader.ReadString();
                    NewPlayerExtraPool = binaryReader.ReadString();
                    BasePool = binaryReader.ReadString();
                    Guarantee = binaryReader.ReadString();
                    Show = binaryReader.ReadString();
                    Cost = binaryReader.ReadString();
                    CostMoney = binaryReader.ReadString();
                    GetItem = binaryReader.ReadString();
                    FreeTime = binaryReader.Read7BitEncodedInt32();
                    ShowCount = binaryReader.Read7BitEncodedInt32();
                    Desc = binaryReader.Read7BitEncodedInt32();
                    Desc2 = binaryReader.Read7BitEncodedInt32();
                }
            }

            GeneratePropertyArray();
            return true;
        }

        private KeyValuePair<int, int>[] m_Desc = null;

        public int DescCount
        {
            get
            {
                return m_Desc.Length;
            }
        }

        public int GetDesc(int id)
        {
            foreach (KeyValuePair<int, int> i in m_Desc)
            {
                if (i.Key == id)
                {
                    return i.Value;
                }
            }

            throw new GameFrameworkException(Utility.Text.Format("GetDesc with invalid id '{0}'.", id));
        }

        public int GetDescAt(int index)
        {
            if (index < 0 || index >= m_Desc.Length)
            {
                throw new GameFrameworkException(Utility.Text.Format("GetDescAt with invalid index '{0}'.", index));
            }

            return m_Desc[index].Value;
        }

        private void GeneratePropertyArray()
        {
            m_Desc = new KeyValuePair<int, int>[]
            {
                new KeyValuePair<int, int>(2, Desc2),
            };
        }
    }
}
