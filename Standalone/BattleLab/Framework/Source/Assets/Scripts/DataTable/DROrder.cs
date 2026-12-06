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
    /// 订单表。
    /// </summary>
    public class DROrder : DataRowBase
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
        /// 获取交易员名称。
        /// </summary>
        public string TraderName
        {
            get;
            set;
        }

        /// <summary>
        /// 获取权重。
        /// </summary>
        public int Weight
        {
            get;
            set;
        }

        /// <summary>
        /// 获取交易资源 资源类型#数量|奖励id#数量。
        /// </summary>
        public string CostRes
        {
            get;
            set;
        }

        /// <summary>
        /// 获取交易奖励 奖励id#数量|奖励id#数量。
        /// </summary>
        public string Rewards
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
            TraderName = columnStrings[index++];
            Weight = int.Parse(columnStrings[index++]);
            CostRes = columnStrings[index++];
            Rewards = columnStrings[index++];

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
                    TraderName = binaryReader.ReadString();
                    Weight = binaryReader.Read7BitEncodedInt32();
                    CostRes = binaryReader.ReadString();
                    Rewards = binaryReader.ReadString();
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
