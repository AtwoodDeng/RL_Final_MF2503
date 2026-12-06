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
    /// 英雄升级表。
    /// </summary>
    public class DRHeroLvUp : DataRowBase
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
        /// 获取等级。
        /// </summary>
        public int Lv
        {
            get;
            set;
        }

        /// <summary>
        /// 获取品质[1 2 3]。
        /// </summary>
        public int Qua
        {
            get;
            set;
        }

        /// <summary>
        /// 获取升级消耗的资源  消耗的资源Id#消耗的数量。
        /// </summary>
        public string CostRes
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
        /// 获取是否使用特殊材料(1是使用)。
        /// </summary>
        public int IsAdvance
        {
            get;
            set;
        }

        /// <summary>
        /// 获取还原等级时返还道具。
        /// </summary>
        public string Recycle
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
            Lv = int.Parse(columnStrings[index++]);
            Qua = int.Parse(columnStrings[index++]);
            CostRes = columnStrings[index++];
            ExtraProperty = columnStrings[index++];
            IsAdvance = int.Parse(columnStrings[index++]);
            Recycle = columnStrings[index++];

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
                    Lv = binaryReader.Read7BitEncodedInt32();
                    Qua = binaryReader.Read7BitEncodedInt32();
                    CostRes = binaryReader.ReadString();
                    ExtraProperty = binaryReader.ReadString();
                    IsAdvance = binaryReader.Read7BitEncodedInt32();
                    Recycle = binaryReader.ReadString();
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
