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
    /// 关卡表。
    /// </summary>
    public class DRMapLevel : DataRowBase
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
        /// 获取关卡。
        /// </summary>
        public int Stage
        {
            get;
            set;
        }

        /// <summary>
        /// 获取战斗类型。
        /// </summary>
        public int BattleType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取关联下一关卡ID。
        /// </summary>
        public int NextId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取关卡名称。
        /// </summary>
        public string Name
        {
            get;
            set;
        }

        /// <summary>
        /// 获取关卡场景PrefabID(每个Stage只读第一个Level的ID）。
        /// </summary>
        public string SceneName
        {
            get;
            set;
        }

        /// <summary>
        /// 获取波次。
        /// </summary>
        public int Wellen
        {
            get;
            set;
        }

        /// <summary>
        /// 获取是否是末尾波次。
        /// </summary>
        public int IsEnd
        {
            get;
            set;
        }

        /// <summary>
        /// 获取P10BattleEvent表Id。
        /// </summary>
        public string EventGroupId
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
            Stage = int.Parse(columnStrings[index++]);
            BattleType = int.Parse(columnStrings[index++]);
            NextId = int.Parse(columnStrings[index++]);
            Name = columnStrings[index++];
            SceneName = columnStrings[index++];
            index++;
            Wellen = int.Parse(columnStrings[index++]);
            IsEnd = int.Parse(columnStrings[index++]);
            EventGroupId = columnStrings[index++];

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
                    Stage = binaryReader.Read7BitEncodedInt32();
                    BattleType = binaryReader.Read7BitEncodedInt32();
                    NextId = binaryReader.Read7BitEncodedInt32();
                    Name = binaryReader.ReadString();
                    SceneName = binaryReader.ReadString();
                    Wellen = binaryReader.Read7BitEncodedInt32();
                    IsEnd = binaryReader.Read7BitEncodedInt32();
                    EventGroupId = binaryReader.ReadString();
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
