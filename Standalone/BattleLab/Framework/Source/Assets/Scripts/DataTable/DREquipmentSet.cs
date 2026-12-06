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
    /// 装备套装表（套装效果引用P10BattleSkillParameter）。
    /// </summary>
    public class DREquipmentSet : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取套装主键。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取套装唯一ID。
        /// </summary>
        public string SetID
        {
            get;
            set;
        }

        /// <summary>
        /// 获取套装名称。
        /// </summary>
        public string Name
        {
            get;
            set;
        }

        /// <summary>
        /// 获取机制TAG。
        /// </summary>
        public string Tag
        {
            get;
            set;
        }

        /// <summary>
        /// 获取二件套技能Key，引用P10BattleSkillParameter.Key。
        /// </summary>
        public string TwoPieceSkillKey
        {
            get;
            set;
        }

        /// <summary>
        /// 获取四件套技能Key，引用P10BattleSkillParameter.Key。
        /// </summary>
        public string FourPieceSkillKey
        {
            get;
            set;
        }

        /// <summary>
        /// 获取2件套说明。
        /// </summary>
        public string TwoPieceDesc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取4件套说明。
        /// </summary>
        public string FourPieceDesc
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
            SetID = columnStrings[index++];
            Name = columnStrings[index++];
            Tag = columnStrings[index++];
            TwoPieceSkillKey = columnStrings[index++];
            FourPieceSkillKey = columnStrings[index++];
            TwoPieceDesc = columnStrings[index++];
            FourPieceDesc = columnStrings[index++];
            index++;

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
                    SetID = binaryReader.ReadString();
                    Name = binaryReader.ReadString();
                    Tag = binaryReader.ReadString();
                    TwoPieceSkillKey = binaryReader.ReadString();
                    FourPieceSkillKey = binaryReader.ReadString();
                    TwoPieceDesc = binaryReader.ReadString();
                    FourPieceDesc = binaryReader.ReadString();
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
