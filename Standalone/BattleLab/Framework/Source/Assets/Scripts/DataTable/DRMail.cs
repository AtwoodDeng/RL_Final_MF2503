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
    /// 邮件表。
    /// </summary>
    public class DRMail : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取编号[主键Id]与道具id一致。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取标题。
        /// </summary>
        public int Title
        {
            get;
            set;
        }

        /// <summary>
        /// 获取正文。
        /// </summary>
        public int Word
        {
            get;
            set;
        }

        /// <summary>
        /// 获取寄件人。
        /// </summary>
        public int Writer
        {
            get;
            set;
        }

        /// <summary>
        /// 获取奖励。
        /// </summary>
        public string Reward
        {
            get;
            set;
        }

        /// <summary>
        /// 获取页签编号。
        /// </summary>
        public int TabType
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
            Title = int.Parse(columnStrings[index++]);
            Word = int.Parse(columnStrings[index++]);
            Writer = int.Parse(columnStrings[index++]);
            Reward = columnStrings[index++];
            TabType = int.Parse(columnStrings[index++]);
            index++;
            index++;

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
                    Title = binaryReader.Read7BitEncodedInt32();
                    Word = binaryReader.Read7BitEncodedInt32();
                    Writer = binaryReader.Read7BitEncodedInt32();
                    Reward = binaryReader.ReadString();
                    TabType = binaryReader.Read7BitEncodedInt32();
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
