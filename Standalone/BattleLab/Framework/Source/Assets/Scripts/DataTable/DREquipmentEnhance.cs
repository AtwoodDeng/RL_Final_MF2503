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
    /// 装备强化表。
    /// </summary>
    public class DREquipmentEnhance : DataRowBase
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
        /// 获取等级。
        /// </summary>
        public int Level
        {
            get;
            set;
        }

        /// <summary>
        /// 获取类型。
        /// </summary>
        public int Type
        {
            get;
            set;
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
        /// 获取消耗。
        /// </summary>
        public string Cost
        {
            get;
            set;
        }

        /// <summary>
        /// 获取增加的回收值。
        /// </summary>
        public int RecycleValue
        {
            get;
            set;
        }

        /// <summary>
        /// 获取该等级回收时的返还道具。
        /// </summary>
        public string RecycleReward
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
            Level = int.Parse(columnStrings[index++]);
            Type = int.Parse(columnStrings[index++]);
            Property = columnStrings[index++];
            Cost = columnStrings[index++];
            RecycleValue = int.Parse(columnStrings[index++]);
            RecycleReward = columnStrings[index++];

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
                    Level = binaryReader.Read7BitEncodedInt32();
                    Type = binaryReader.Read7BitEncodedInt32();
                    Property = binaryReader.ReadString();
                    Cost = binaryReader.ReadString();
                    RecycleValue = binaryReader.Read7BitEncodedInt32();
                    RecycleReward = binaryReader.ReadString();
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
