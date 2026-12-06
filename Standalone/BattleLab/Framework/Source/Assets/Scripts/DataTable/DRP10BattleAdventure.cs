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
    /// Buff表。
    /// </summary>
    public class DRP10BattleAdventure : DataRowBase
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
        /// 获取引用Key。
        /// </summary>
        public string Key
        {
            get;
            set;
        }

        /// <summary>
        /// 获取类型层级符。
        /// </summary>
        public int EventLayerId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取。
        /// </summary>
        public int EventWeight
        {
            get;
            set;
        }

        /// <summary>
        /// 获取图标。
        /// </summary>
        public string Icon
        {
            get;
            set;
        }

        /// <summary>
        /// 获取稀有度。
        /// </summary>
        public int Rarity
        {
            get;
            set;
        }

        /// <summary>
        /// 获取描述。
        /// </summary>
        public int Title
        {
            get;
            set;
        }

        /// <summary>
        /// 获取左侧选项文字描述。
        /// </summary>
        public int LeftTitle
        {
            get;
            set;
        }

        /// <summary>
        /// 获取右侧选项文字描述。
        /// </summary>
        public int RightTitle
        {
            get;
            set;
        }

        /// <summary>
        /// 获取左侧效果描述。
        /// </summary>
        public int LeftDesc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取左侧效果。
        /// </summary>
        public string LeftConfig
        {
            get;
            set;
        }

        /// <summary>
        /// 获取右侧正面效果描述。
        /// </summary>
        public int RightPosDesc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取右侧正面效果。
        /// </summary>
        public string RightPosConfig
        {
            get;
            set;
        }

        /// <summary>
        /// 获取右侧负面效果描述。
        /// </summary>
        public int RightNegDesc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取右侧负面效果。
        /// </summary>
        public string RightNegConfig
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
            Key = columnStrings[index++];
            EventLayerId = int.Parse(columnStrings[index++]);
            EventWeight = int.Parse(columnStrings[index++]);
            Icon = columnStrings[index++];
            Rarity = int.Parse(columnStrings[index++]);
            Title = int.Parse(columnStrings[index++]);
            LeftTitle = int.Parse(columnStrings[index++]);
            RightTitle = int.Parse(columnStrings[index++]);
            LeftDesc = int.Parse(columnStrings[index++]);
            LeftConfig = columnStrings[index++];
            RightPosDesc = int.Parse(columnStrings[index++]);
            RightPosConfig = columnStrings[index++];
            RightNegDesc = int.Parse(columnStrings[index++]);
            RightNegConfig = columnStrings[index++];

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
                    Key = binaryReader.ReadString();
                    EventLayerId = binaryReader.Read7BitEncodedInt32();
                    EventWeight = binaryReader.Read7BitEncodedInt32();
                    Icon = binaryReader.ReadString();
                    Rarity = binaryReader.Read7BitEncodedInt32();
                    Title = binaryReader.Read7BitEncodedInt32();
                    LeftTitle = binaryReader.Read7BitEncodedInt32();
                    RightTitle = binaryReader.Read7BitEncodedInt32();
                    LeftDesc = binaryReader.Read7BitEncodedInt32();
                    LeftConfig = binaryReader.ReadString();
                    RightPosDesc = binaryReader.Read7BitEncodedInt32();
                    RightPosConfig = binaryReader.ReadString();
                    RightNegDesc = binaryReader.Read7BitEncodedInt32();
                    RightNegConfig = binaryReader.ReadString();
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
