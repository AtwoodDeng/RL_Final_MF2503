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
    /// 道具表。
    /// </summary>
    public class DRItem : DataRowBase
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
        /// 获取名称。
        /// </summary>
        public string Name
        {
            get;
            set;
        }

        /// <summary>
        /// 获取描述。
        /// </summary>
        public string Desc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取类型;1为角色,2为装备,7为随机英雄碎片,8为指定英雄碎片。
        /// </summary>
        public int Type
        {
            get;
            set;
        }

        /// <summary>
        /// 获取碎片id;对应装备与角色id;Type=7随机英雄碎片=PubPool池id;Type=8不使用。
        /// </summary>
        public int PieceId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取图片img。
        /// </summary>
        public string PicDesc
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

        /// <summary>
        /// 获取背包中是否显示，0不显示。
        /// </summary>
        public int IsVisable
        {
            get;
            set;
        }

        /// <summary>
        /// 获取掉落id。
        /// </summary>
        public int DropId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取自选道具内容。
        /// </summary>
        public string ChooseItem
        {
            get;
            set;
        }

        /// <summary>
        /// 获取挂机奖励道具。
        /// </summary>
        public string GuajiItem
        {
            get;
            set;
        }

        /// <summary>
        /// 获取品质。
        /// </summary>
        public int Quality
        {
            get;
            set;
        }

        /// <summary>
        /// 获取最大堆叠数量。
        /// </summary>
        public int MaxCount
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
            Name = columnStrings[index++];
            Desc = columnStrings[index++];
            Type = int.Parse(columnStrings[index++]);
            PieceId = int.Parse(columnStrings[index++]);
            PicDesc = columnStrings[index++];
            TabType = int.Parse(columnStrings[index++]);
            IsVisable = int.Parse(columnStrings[index++]);
            DropId = int.Parse(columnStrings[index++]);
            ChooseItem = columnStrings[index++];
            GuajiItem = columnStrings[index++];
            Quality = int.Parse(columnStrings[index++]);
            MaxCount = int.Parse(columnStrings[index++]);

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
                    Name = binaryReader.ReadString();
                    Desc = binaryReader.ReadString();
                    Type = binaryReader.Read7BitEncodedInt32();
                    PieceId = binaryReader.Read7BitEncodedInt32();
                    PicDesc = binaryReader.ReadString();
                    TabType = binaryReader.Read7BitEncodedInt32();
                    IsVisable = binaryReader.Read7BitEncodedInt32();
                    DropId = binaryReader.Read7BitEncodedInt32();
                    ChooseItem = binaryReader.ReadString();
                    GuajiItem = binaryReader.ReadString();
                    Quality = binaryReader.Read7BitEncodedInt32();
                    MaxCount = binaryReader.Read7BitEncodedInt32();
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
