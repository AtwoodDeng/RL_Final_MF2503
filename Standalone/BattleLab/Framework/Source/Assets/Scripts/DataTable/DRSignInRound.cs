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
    /// 14天循环签到。
    /// </summary>
    public class DRSignInRound : DataRowBase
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
        /// 获取所属轮次。
        /// </summary>
        public string Round
        {
            get;
            set;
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
        /// 获取掉落。
        /// </summary>
        public string DropId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取道具类型：1:Item，2:英雄。
        /// </summary>
        public int DropType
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
            Round = columnStrings[index++];
            Day = int.Parse(columnStrings[index++]);
            DropId = columnStrings[index++];
            DropType = int.Parse(columnStrings[index++]);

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
                    Round = binaryReader.ReadString();
                    Day = binaryReader.Read7BitEncodedInt32();
                    DropId = binaryReader.ReadString();
                    DropType = binaryReader.Read7BitEncodedInt32();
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
