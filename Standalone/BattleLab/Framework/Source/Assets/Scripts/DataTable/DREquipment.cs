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
    /// 装备表。
    /// </summary>
    public class DREquipment : DataRowBase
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
        /// 获取属性id#类型#值。
        /// </summary>
        public string Property
        {
            get;
            set;
        }

        /// <summary>
        /// 获取可穿戴职业。
        /// </summary>
        public string Job
        {
            get;
            set;
        }

        /// <summary>
        /// 获取最大强化等级。
        /// </summary>
        public int MaxLevel
        {
            get;
            set;
        }

        /// <summary>
        /// 获取回收掉落。
        /// </summary>
        public int RecycleDrop
        {
            get;
            set;
        }

        /// <summary>
        /// 获取回收值。
        /// </summary>
        public int RecycleValue
        {
            get;
            set;
        }

        /// <summary>
        /// 获取强化类型。
        /// </summary>
        public int EnhanceType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取装备类型。
        /// </summary>
        public int EquipType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取套装归属。
        /// </summary>
        public string SetID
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
            Property = columnStrings[index++];
            Job = columnStrings[index++];
            MaxLevel = int.Parse(columnStrings[index++]);
            RecycleDrop = int.Parse(columnStrings[index++]);
            RecycleValue = int.Parse(columnStrings[index++]);
            EnhanceType = int.Parse(columnStrings[index++]);
            EquipType = int.Parse(columnStrings[index++]);
            SetID = columnStrings[index++];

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
                    Property = binaryReader.ReadString();
                    Job = binaryReader.ReadString();
                    MaxLevel = binaryReader.Read7BitEncodedInt32();
                    RecycleDrop = binaryReader.Read7BitEncodedInt32();
                    RecycleValue = binaryReader.Read7BitEncodedInt32();
                    EnhanceType = binaryReader.Read7BitEncodedInt32();
                    EquipType = binaryReader.Read7BitEncodedInt32();
                    SetID = binaryReader.ReadString();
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
