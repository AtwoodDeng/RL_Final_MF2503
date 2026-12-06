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
    /// 超值礼包表。
    /// </summary>
    public class DRAct1001 : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取编号[主键Id]。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取礼包类型 1=日礼包 2=周礼包 3=月礼包。
        /// </summary>
        public int GiftType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取标题。
        /// </summary>
        public string Title
        {
            get;
            set;
        }

        /// <summary>
        /// 获取奖励 类型#道具id#数量 类型1 道具 2 装备。
        /// </summary>
        public string Rewards
        {
            get;
            set;
        }

        /// <summary>
        /// 获取限购次数。
        /// </summary>
        public int BuyLimit
        {
            get;
            set;
        }

        /// <summary>
        /// 获取消耗 类型#道具id#数量 类型1 道具 2 装备。
        /// </summary>
        public string Cost
        {
            get;
            set;
        }

        /// <summary>
        /// 获取显示的折扣。
        /// </summary>
        public string CutPrice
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
            GiftType = int.Parse(columnStrings[index++]);
            Title = columnStrings[index++];
            Rewards = columnStrings[index++];
            BuyLimit = int.Parse(columnStrings[index++]);
            Cost = columnStrings[index++];
            CutPrice = columnStrings[index++];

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
                    GiftType = binaryReader.Read7BitEncodedInt32();
                    Title = binaryReader.ReadString();
                    Rewards = binaryReader.ReadString();
                    BuyLimit = binaryReader.Read7BitEncodedInt32();
                    Cost = binaryReader.ReadString();
                    CutPrice = binaryReader.ReadString();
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
