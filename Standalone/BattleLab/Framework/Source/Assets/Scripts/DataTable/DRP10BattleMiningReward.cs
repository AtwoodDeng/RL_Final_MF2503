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
    /// 挖掘掉落表。
    /// </summary>
    public class DRP10BattleMiningReward : DataRowBase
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
        /// 获取注释。
        /// </summary>
        public string Desc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取稀有度1的物品奖励列表。
        /// </summary>
        public string RewardLv1
        {
            get;
            set;
        }

        /// <summary>
        /// 获取稀有度2的物品奖励列表。
        /// </summary>
        public string RewardLv2
        {
            get;
            set;
        }

        /// <summary>
        /// 获取稀有度3的物品奖励列表。
        /// </summary>
        public string RewardLv3
        {
            get;
            set;
        }

        /// <summary>
        /// 获取稀有度4的物品奖励列表。
        /// </summary>
        public string RewardLv4
        {
            get;
            set;
        }

        /// <summary>
        /// 获取稀有度5的物品奖励列表。
        /// </summary>
        public string RewardLv5
        {
            get;
            set;
        }

        /// <summary>
        /// 获取稀有度6的物品奖励列表。
        /// </summary>
        public string RewardLv6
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
            Desc = columnStrings[index++];
            RewardLv1 = columnStrings[index++];
            RewardLv2 = columnStrings[index++];
            RewardLv3 = columnStrings[index++];
            RewardLv4 = columnStrings[index++];
            RewardLv5 = columnStrings[index++];
            RewardLv6 = columnStrings[index++];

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
                    Desc = binaryReader.ReadString();
                    RewardLv1 = binaryReader.ReadString();
                    RewardLv2 = binaryReader.ReadString();
                    RewardLv3 = binaryReader.ReadString();
                    RewardLv4 = binaryReader.ReadString();
                    RewardLv5 = binaryReader.ReadString();
                    RewardLv6 = binaryReader.ReadString();
                }
            }

            GeneratePropertyArray();
            return true;
        }

        private KeyValuePair<int, string>[] m_RewardLv = null;

        public int RewardLvCount
        {
            get
            {
                return m_RewardLv.Length;
            }
        }

        public string GetRewardLv(int id)
        {
            foreach (KeyValuePair<int, string> i in m_RewardLv)
            {
                if (i.Key == id)
                {
                    return i.Value;
                }
            }

            throw new GameFrameworkException(Utility.Text.Format("GetRewardLv with invalid id '{0}'.", id));
        }

        public string GetRewardLvAt(int index)
        {
            if (index < 0 || index >= m_RewardLv.Length)
            {
                throw new GameFrameworkException(Utility.Text.Format("GetRewardLvAt with invalid index '{0}'.", index));
            }

            return m_RewardLv[index].Value;
        }

        private void GeneratePropertyArray()
        {
            m_RewardLv = new KeyValuePair<int, string>[]
            {
                new KeyValuePair<int, string>(1, RewardLv1),
                new KeyValuePair<int, string>(2, RewardLv2),
                new KeyValuePair<int, string>(3, RewardLv3),
                new KeyValuePair<int, string>(4, RewardLv4),
                new KeyValuePair<int, string>(5, RewardLv5),
                new KeyValuePair<int, string>(6, RewardLv6),
            };
        }
    }
}
