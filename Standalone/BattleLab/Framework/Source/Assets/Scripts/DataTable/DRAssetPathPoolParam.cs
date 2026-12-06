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
    /// 资源配置表。
    /// </summary>
    public class DRAssetPathPoolParam : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取配置编号。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取资源名称路径。
        /// </summary>
        public string AssetPath
        {
            get;
            set;
        }

        /// <summary>
        /// 获取所属组名字。
        /// </summary>
        public string GroupName
        {
            get;
            set;
        }

        /// <summary>
        /// 获取自动释放可释放对象的间隔秒数。
        /// </summary>
        public float InstanceAutoReleaseInterval
        {
            get;
            set;
        }

        /// <summary>
        /// 获取实例对象池的容量。
        /// </summary>
        public int InstanceCapacity
        {
            get;
            set;
        }

        /// <summary>
        /// 获取对象池对象过期秒数。
        /// </summary>
        public float InstanceExpireTime
        {
            get;
            set;
        }

        /// <summary>
        /// 获取实体组实例对象池的优先级。
        /// </summary>
        public int InstancePriority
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
            index++;
            AssetPath = columnStrings[index++];
            GroupName = columnStrings[index++];
            InstanceAutoReleaseInterval = float.Parse(columnStrings[index++]);
            InstanceCapacity = int.Parse(columnStrings[index++]);
            InstanceExpireTime = float.Parse(columnStrings[index++]);
            InstancePriority = int.Parse(columnStrings[index++]);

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
                    AssetPath = binaryReader.ReadString();
                    GroupName = binaryReader.ReadString();
                    InstanceAutoReleaseInterval = binaryReader.ReadSingle();
                    InstanceCapacity = binaryReader.Read7BitEncodedInt32();
                    InstanceExpireTime = binaryReader.ReadSingle();
                    InstancePriority = binaryReader.Read7BitEncodedInt32();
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
