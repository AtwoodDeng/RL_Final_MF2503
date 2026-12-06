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
    /// 挑战副本之间的解锁关卡。
    /// </summary>
    public class DRMapCopySmallLevel : DataRowBase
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
        /// 获取对应的挑战副本关卡Id（MapCopyBigLevel）。
        /// </summary>
        public int LevelId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取是否影响线路解锁。
        /// </summary>
        public int Lock
        {
            get;
            set;
        }

        /// <summary>
        /// 获取 奖励内容(ItemId#数量)。
        /// </summary>
        public string Reward
        {
            get;
            set;
        }

        /// <summary>
        /// 获取非战斗副本的领取条件，(Type=1代表主线副本（1#1#1即通关主线1-1，1#gridId#GridId，对应MainScene表），Type=2代表挑战副本（2#1#1即通关挑战副本1的普通难度），Type=3代表区块（3#1#1即通关区块1-1）)。
        /// </summary>
        public string ClaimCondition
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
            LevelId = int.Parse(columnStrings[index++]);
            Lock = int.Parse(columnStrings[index++]);
            Reward = columnStrings[index++];
            ClaimCondition = columnStrings[index++];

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
                    LevelId = binaryReader.Read7BitEncodedInt32();
                    Lock = binaryReader.Read7BitEncodedInt32();
                    Reward = binaryReader.ReadString();
                    ClaimCondition = binaryReader.ReadString();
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
