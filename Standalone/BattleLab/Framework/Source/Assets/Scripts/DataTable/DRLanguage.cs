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
    /// 语言表。
    /// </summary>
    public class DRLanguage : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取编号。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取类型0:text类型1:png。
        /// </summary>
        public int Type
        {
            get;
            set;
        }

        /// <summary>
        /// 获取简体中文。
        /// </summary>
        public string Zh_CN
        {
            get;
            set;
        }

        /// <summary>
        /// 获取英语。
        /// </summary>
        public string EN
        {
            get;
            set;
        }

        /// <summary>
        /// 获取繁体中文。
        /// </summary>
        public string TC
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
            Type = int.Parse(columnStrings[index++]);
            Zh_CN = columnStrings[index++];
            EN = columnStrings[index++];
            TC = columnStrings[index++];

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
                    Type = binaryReader.Read7BitEncodedInt32();
                    Zh_CN = binaryReader.ReadString();
                    EN = binaryReader.ReadString();
                    TC = binaryReader.ReadString();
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
