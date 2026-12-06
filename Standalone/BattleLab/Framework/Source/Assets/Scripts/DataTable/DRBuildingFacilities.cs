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
    /// 设施表。
    /// </summary>
    public class DRBuildingFacilities : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取id[主键Id]。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取设施编号。
        /// </summary>
        public int FacilitiesType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取图标。
        /// </summary>
        public string Pic
        {
            get;
            set;
        }

        /// <summary>
        /// 获取显示等级。
        /// </summary>
        public int Level
        {
            get;
            set;
        }

        /// <summary>
        /// 获取升级所需消耗。
        /// </summary>
        public string Cost
        {
            get;
            set;
        }

        /// <summary>
        /// 获取提高产出。
        /// </summary>
        public string Produce
        {
            get;
            set;
        }

        /// <summary>
        /// 获取设施名称。
        /// </summary>
        public string FacilitiesName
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
            FacilitiesType = int.Parse(columnStrings[index++]);
            Pic = columnStrings[index++];
            Level = int.Parse(columnStrings[index++]);
            Cost = columnStrings[index++];
            Produce = columnStrings[index++];
            FacilitiesName = columnStrings[index++];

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
                    FacilitiesType = binaryReader.Read7BitEncodedInt32();
                    Pic = binaryReader.ReadString();
                    Level = binaryReader.Read7BitEncodedInt32();
                    Cost = binaryReader.ReadString();
                    Produce = binaryReader.ReadString();
                    FacilitiesName = binaryReader.ReadString();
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
