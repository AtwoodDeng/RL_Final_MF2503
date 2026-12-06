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
    /// 挑战副本。
    /// </summary>
    public class DRMapCopyBigLevel : DataRowBase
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
        /// 获取副本名称。
        /// </summary>
        public string CopyName
        {
            get;
            set;
        }

        /// <summary>
        /// 获取关卡编号。
        /// </summary>
        public string CopyLevel
        {
            get;
            set;
        }

        /// <summary>
        /// 获取副本描述，文本id(Language表Id)。
        /// </summary>
        public int CopyDescription
        {
            get;
            set;
        }

        /// <summary>
        /// 获取对应MapLevel关卡Stage。
        /// </summary>
        public string Stage
        {
            get;
            set;
        }

        /// <summary>
        /// 获取副本难度有几种填几 。
        /// </summary>
        public int DifficultyLevel
        {
            get;
            set;
        }

        /// <summary>
        /// 获取推荐战力，根据难度用#分割。
        /// </summary>
        public string CombatPower
        {
            get;
            set;
        }

        /// <summary>
        /// 获取副本对应的图片名称。
        /// </summary>
        public string CopyImge
        {
            get;
            set;
        }

        /// <summary>
        /// 获取快捷栏对应的副本图片名称。
        /// </summary>
        public string QuickImge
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
            CopyName = columnStrings[index++];
            CopyLevel = columnStrings[index++];
            CopyDescription = int.Parse(columnStrings[index++]);
            Stage = columnStrings[index++];
            DifficultyLevel = int.Parse(columnStrings[index++]);
            CombatPower = columnStrings[index++];
            CopyImge = columnStrings[index++];
            QuickImge = columnStrings[index++];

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
                    CopyName = binaryReader.ReadString();
                    CopyLevel = binaryReader.ReadString();
                    CopyDescription = binaryReader.Read7BitEncodedInt32();
                    Stage = binaryReader.ReadString();
                    DifficultyLevel = binaryReader.Read7BitEncodedInt32();
                    CombatPower = binaryReader.ReadString();
                    CopyImge = binaryReader.ReadString();
                    QuickImge = binaryReader.ReadString();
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
