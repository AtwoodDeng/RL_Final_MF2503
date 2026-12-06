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
    /// 道具品质表。
    /// </summary>
    public class DRItemQuality : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取qualityId。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取背景图。
        /// </summary>
        public string Bg
        {
            get;
            set;
        }

        /// <summary>
        /// 获取前景图。
        /// </summary>
        public string Frame
        {
            get;
            set;
        }

        /// <summary>
        /// 获取隐藏物品图。
        /// </summary>
        public string HiddenItem
        {
            get;
            set;
        }

        /// <summary>
        /// 获取获得物品品质底图。
        /// </summary>
        public string Reward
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
            Bg = columnStrings[index++];
            Frame = columnStrings[index++];
            HiddenItem = columnStrings[index++];
            Reward = columnStrings[index++];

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
                    Bg = binaryReader.ReadString();
                    Frame = binaryReader.ReadString();
                    HiddenItem = binaryReader.ReadString();
                    Reward = binaryReader.ReadString();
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
