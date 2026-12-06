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
    /// 订单等级表。
    /// </summary>
    public class DROrderLevel : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取等级。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取坑位数。
        /// </summary>
        public int SlotNum
        {
            get;
            set;
        }

        /// <summary>
        /// 获取订单最大数量上线。
        /// </summary>
        public int OrderMaxNum
        {
            get;
            set;
        }

        /// <summary>
        /// 获取升级消耗 id#数量|id#数量。
        /// </summary>
        public string CostRes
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
            SlotNum = int.Parse(columnStrings[index++]);
            OrderMaxNum = int.Parse(columnStrings[index++]);
            CostRes = columnStrings[index++];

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
                    SlotNum = binaryReader.Read7BitEncodedInt32();
                    OrderMaxNum = binaryReader.Read7BitEncodedInt32();
                    CostRes = binaryReader.ReadString();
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
