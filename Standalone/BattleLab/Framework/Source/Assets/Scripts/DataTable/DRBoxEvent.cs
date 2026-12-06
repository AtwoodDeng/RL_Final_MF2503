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
    /// 战斗事件宝箱详情表。
    /// </summary>
    public class DRBoxEvent : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取宝箱id。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取宝箱类型 1道具 2武器 3角色（怪物）。
        /// </summary>
        public int BoxType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取宝箱等级 1绿色 2蓝色 3紫色。
        /// </summary>
        public int BoxLevel
        {
            get;
            set;
        }

        /// <summary>
        /// 获取对应类型的  id#物品数量。
        /// </summary>
        public string BoxRewards
        {
            get;
            set;
        }

        /// <summary>
        /// 获取对应的LevelMonster表中的Id。
        /// </summary>
        public string MonsterGroupId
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
            BoxType = int.Parse(columnStrings[index++]);
            BoxLevel = int.Parse(columnStrings[index++]);
            BoxRewards = columnStrings[index++];
            MonsterGroupId = columnStrings[index++];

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
                    BoxType = binaryReader.Read7BitEncodedInt32();
                    BoxLevel = binaryReader.Read7BitEncodedInt32();
                    BoxRewards = binaryReader.ReadString();
                    MonsterGroupId = binaryReader.ReadString();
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
