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
    /// 活动总表。
    /// </summary>
    public class DRActivity : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取编号[主键Id]对应活动Id。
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
        public string Title
        {
            get;
            set;
        }

        /// <summary>
        /// 获取活动类型（暂未使用）。
        /// </summary>
        public int ActType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取活动开启类型。
        /// </summary>
        public int OpenType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取开启的时间戳。
        /// </summary>
        public string OpenTs
        {
            get;
            set;
        }

        /// <summary>
        /// 获取持续时间（小时） >0有效 0一直持续。
        /// </summary>
        public int RunningTime
        {
            get;
            set;
        }

        /// <summary>
        /// 获取>0表示从上次结束，到下次开启所需的小时数，从结束的时间点算起。
        /// </summary>
        public int ResetTime
        {
            get;
            set;
        }

        /// <summary>
        /// 获取活动入口Icon。
        /// </summary>
        public string Icon
        {
            get;
            set;
        }

        /// <summary>
        /// 获取活动海报。
        /// </summary>
        public string Poster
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
            Title = columnStrings[index++];
            ActType = int.Parse(columnStrings[index++]);
            OpenType = int.Parse(columnStrings[index++]);
            OpenTs = columnStrings[index++];
            RunningTime = int.Parse(columnStrings[index++]);
            ResetTime = int.Parse(columnStrings[index++]);
            Icon = columnStrings[index++];
            Poster = columnStrings[index++];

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
                    Title = binaryReader.ReadString();
                    ActType = binaryReader.Read7BitEncodedInt32();
                    OpenType = binaryReader.Read7BitEncodedInt32();
                    OpenTs = binaryReader.ReadString();
                    RunningTime = binaryReader.Read7BitEncodedInt32();
                    ResetTime = binaryReader.Read7BitEncodedInt32();
                    Icon = binaryReader.ReadString();
                    Poster = binaryReader.ReadString();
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
