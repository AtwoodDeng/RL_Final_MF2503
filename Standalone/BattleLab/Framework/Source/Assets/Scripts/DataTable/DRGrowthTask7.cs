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
    /// 七日成长任务表。
    /// </summary>
    public class DRGrowthTask7 : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取表Id。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取第几天。
        /// </summary>
        public int Day
        {
            get;
            set;
        }

        /// <summary>
        /// 获取任务ID。
        /// </summary>
        public int TaskId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取任务奖励掉落ID。
        /// </summary>
        public string RewardDropId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取分数。
        /// </summary>
        public int Point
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
            Day = int.Parse(columnStrings[index++]);
            TaskId = int.Parse(columnStrings[index++]);
            RewardDropId = columnStrings[index++];
            Point = int.Parse(columnStrings[index++]);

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
                    Day = binaryReader.Read7BitEncodedInt32();
                    TaskId = binaryReader.Read7BitEncodedInt32();
                    RewardDropId = binaryReader.ReadString();
                    Point = binaryReader.Read7BitEncodedInt32();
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
