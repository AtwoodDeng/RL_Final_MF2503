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
    /// 商店表。
    /// </summary>
    public class DRShop : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取id。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取页面。
        /// </summary>
        public int Page
        {
            get;
            set;
        }

        /// <summary>
        /// 获取购买消耗道具。
        /// </summary>
        public int Cost
        {
            get;
            set;
        }

        /// <summary>
        /// 获取消耗数量。
        /// </summary>
        public int CostCount
        {
            get;
            set;
        }

        /// <summary>
        /// 获取奖励类型。
        /// </summary>
        public int RewardType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取掉落Id。
        /// </summary>
        public int Drop
        {
            get;
            set;
        }

        /// <summary>
        /// 获取固定奖励。
        /// </summary>
        public string RewardItem
        {
            get;
            set;
        }

        /// <summary>
        /// 获取额外奖励。
        /// </summary>
        public string ExReward
        {
            get;
            set;
        }

        /// <summary>
        /// 获取首次购买奖励。
        /// </summary>
        public string FirstReward
        {
            get;
            set;
        }

        /// <summary>
        /// 获取折扣。
        /// </summary>
        public int Discount
        {
            get;
            set;
        }

        /// <summary>
        /// 获取显示文字。
        /// </summary>
        public int Desc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取限购数量。
        /// </summary>
        public int LimitCount
        {
            get;
            set;
        }

        /// <summary>
        /// 获取限购周期。
        /// </summary>
        public int LimitCycle
        {
            get;
            set;
        }

        /// <summary>
        /// 获取商品所属混池。
        /// </summary>
        public int PoolType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取商品出现随机权重。
        /// </summary>
        public int RandomWeight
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
            Page = int.Parse(columnStrings[index++]);
            Cost = int.Parse(columnStrings[index++]);
            CostCount = int.Parse(columnStrings[index++]);
            RewardType = int.Parse(columnStrings[index++]);
            Drop = int.Parse(columnStrings[index++]);
            RewardItem = columnStrings[index++];
            ExReward = columnStrings[index++];
            FirstReward = columnStrings[index++];
            Discount = int.Parse(columnStrings[index++]);
            Desc = int.Parse(columnStrings[index++]);
            LimitCount = int.Parse(columnStrings[index++]);
            LimitCycle = int.Parse(columnStrings[index++]);
            PoolType = int.Parse(columnStrings[index++]);
            RandomWeight = int.Parse(columnStrings[index++]);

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
                    Page = binaryReader.Read7BitEncodedInt32();
                    Cost = binaryReader.Read7BitEncodedInt32();
                    CostCount = binaryReader.Read7BitEncodedInt32();
                    RewardType = binaryReader.Read7BitEncodedInt32();
                    Drop = binaryReader.Read7BitEncodedInt32();
                    RewardItem = binaryReader.ReadString();
                    ExReward = binaryReader.ReadString();
                    FirstReward = binaryReader.ReadString();
                    Discount = binaryReader.Read7BitEncodedInt32();
                    Desc = binaryReader.Read7BitEncodedInt32();
                    LimitCount = binaryReader.Read7BitEncodedInt32();
                    LimitCycle = binaryReader.Read7BitEncodedInt32();
                    PoolType = binaryReader.Read7BitEncodedInt32();
                    RandomWeight = binaryReader.Read7BitEncodedInt32();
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
