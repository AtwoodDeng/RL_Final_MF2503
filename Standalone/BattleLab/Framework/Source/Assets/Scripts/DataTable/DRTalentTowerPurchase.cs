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
    /// 天赋塔次数购买。
    /// </summary>
    public class DRTalentTowerPurchase : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取配置ID。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取所属区域ID。
        /// </summary>
        public int CategoryId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取单周期第几次购买。
        /// </summary>
        public int PurchaseIndex
        {
            get;
            set;
        }

        /// <summary>
        /// 获取消耗道具ID。
        /// </summary>
        public int CurrencyId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取购买消耗数量。
        /// </summary>
        public int Cost
        {
            get;
            set;
        }

        /// <summary>
        /// 获取购买增加次数。
        /// </summary>
        public int AddCount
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
            CategoryId = int.Parse(columnStrings[index++]);
            PurchaseIndex = int.Parse(columnStrings[index++]);
            CurrencyId = int.Parse(columnStrings[index++]);
            Cost = int.Parse(columnStrings[index++]);
            AddCount = int.Parse(columnStrings[index++]);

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
                    CategoryId = binaryReader.Read7BitEncodedInt32();
                    PurchaseIndex = binaryReader.Read7BitEncodedInt32();
                    CurrencyId = binaryReader.Read7BitEncodedInt32();
                    Cost = binaryReader.Read7BitEncodedInt32();
                    AddCount = binaryReader.Read7BitEncodedInt32();
                }
            }

            GeneratePropertyArray();
            return true;
        }

        private void GeneratePropertyArray()
        {

        }
    }
}
