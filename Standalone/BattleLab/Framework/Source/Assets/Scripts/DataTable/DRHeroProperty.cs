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
    /// 属性对应Id表。
    /// </summary>
    public class DRHeroProperty : DataRowBase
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
        /// 获取名称。
        /// </summary>
        public int Name
        {
            get;
            set;
        }

        /// <summary>
        /// 获取属性简写名称。
        /// </summary>
        public long ShortName
        {
            get;
            set;
        }

        /// <summary>
        /// 获取描述。
        /// </summary>
        public int Desc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取图片img。
        /// </summary>
        public string Pic
        {
            get;
            set;
        }

        /// <summary>
        /// 获取战力系数。
        /// </summary>
        public float FightPoint
        {
            get;
            set;
        }

        /// <summary>
        /// 获取配置百分比时的战力系数。
        /// </summary>
        public float PercFightPoint
        {
            get;
            set;
        }

        /// <summary>
        /// 获取备注。
        /// </summary>
        public string Beizhu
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
            Name = int.Parse(columnStrings[index++]);
            ShortName = long.Parse(columnStrings[index++]);
            Desc = int.Parse(columnStrings[index++]);
            Pic = columnStrings[index++];
            FightPoint = float.Parse(columnStrings[index++]);
            PercFightPoint = float.Parse(columnStrings[index++]);
            Beizhu = columnStrings[index++];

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
                    Name = binaryReader.Read7BitEncodedInt32();
                    ShortName = binaryReader.Read7BitEncodedInt64();
                    Desc = binaryReader.Read7BitEncodedInt32();
                    Pic = binaryReader.ReadString();
                    FightPoint = binaryReader.ReadSingle();
                    PercFightPoint = binaryReader.ReadSingle();
                    Beizhu = binaryReader.ReadString();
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
