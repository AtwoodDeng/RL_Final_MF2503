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
    /// 任务日 周 奖励表。
    /// </summary>
    public class DRTaskRewards : DataRowBase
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
        /// 获取任务类型 1 日任务 2 周任务。
        /// </summary>
        public int Type
        {
            get;
            set;
        }

        /// <summary>
        /// 获取奖励 奖励id#数量|奖励id#数量。
        /// </summary>
        public string Rewards
        {
            get;
            set;
        }

        /// <summary>
        /// 获取领奖需要达到的值。
        /// </summary>
        public int ProgressValue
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
            Type = int.Parse(columnStrings[index++]);
            Rewards = columnStrings[index++];
            ProgressValue = int.Parse(columnStrings[index++]);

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
                    Type = binaryReader.Read7BitEncodedInt32();
                    Rewards = binaryReader.ReadString();
                    ProgressValue = binaryReader.Read7BitEncodedInt32();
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
