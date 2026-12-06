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
    /// 英雄升星表。
    /// </summary>
    public class DRHeroStarUp : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取编号[主键Id] 无意义。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取当前星级。
        /// </summary>
        public int StarLv
        {
            get;
            set;
        }

        /// <summary>
        /// 获取品质。
        /// </summary>
        public int Qua
        {
            get;
            set;
        }

        /// <summary>
        /// 获取升级消耗的资源  类型#数量#星级。
        /// </summary>
        public string CostRes
        {
            get;
            set;
        }

        /// <summary>
        /// 获取阵营ID#徽记ID#数量；按英雄阵营匹配，多个阵营用|分隔。
        /// </summary>
        public string CampCost
        {
            get;
            set;
        }

        /// <summary>
        /// 获取额外属性。
        /// </summary>
        public string ExtraProperty
        {
            get;
            set;
        }

        /// <summary>
        /// 获取重生时返还道具。
        /// </summary>
        public string Recycle
        {
            get;
            set;
        }

        /// <summary>
        /// 获取等级上限。
        /// </summary>
        public int MaxLevel
        {
            get;
            set;
        }

        /// <summary>
        /// 获取星级图片。
        /// </summary>
        public string Pic
        {
            get;
            set;
        }

        /// <summary>
        /// 获取星级图片背景。
        /// </summary>
        public string PicBg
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
            StarLv = int.Parse(columnStrings[index++]);
            Qua = int.Parse(columnStrings[index++]);
            CostRes = columnStrings[index++];
            CampCost = columnStrings[index++];
            ExtraProperty = columnStrings[index++];
            Recycle = columnStrings[index++];
            MaxLevel = int.Parse(columnStrings[index++]);
            Pic = columnStrings[index++];
            PicBg = columnStrings[index++];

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
                    StarLv = binaryReader.Read7BitEncodedInt32();
                    Qua = binaryReader.Read7BitEncodedInt32();
                    CostRes = binaryReader.ReadString();
                    CampCost = binaryReader.ReadString();
                    ExtraProperty = binaryReader.ReadString();
                    Recycle = binaryReader.ReadString();
                    MaxLevel = binaryReader.Read7BitEncodedInt32();
                    Pic = binaryReader.ReadString();
                    PicBg = binaryReader.ReadString();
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
