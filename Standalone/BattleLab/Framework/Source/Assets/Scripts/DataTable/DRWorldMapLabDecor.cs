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
    /// 电子世界格子地图·装饰地块表（客户端专属，打包时定稿，不参与服务端导入与热更）。
    /// </summary>
    public class DRWorldMapLabDecor : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取行编号。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取所属区域(0=全图常显)。
        /// </summary>
        public int RegionId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取锚点列(左上)。
        /// </summary>
        public int Col
        {
            get;
            set;
        }

        /// <summary>
        /// 获取锚点行(左上)。
        /// </summary>
        public int Row
        {
            get;
            set;
        }

        /// <summary>
        /// 获取宽(占格数)。
        /// </summary>
        public int Width
        {
            get;
            set;
        }

        /// <summary>
        /// 获取高(占格数)。
        /// </summary>
        public int Height
        {
            get;
            set;
        }

        /// <summary>
        /// 获取颜色hex如1A2E38AA(空=默认深色)。
        /// </summary>
        public string Color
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
            RegionId = int.Parse(columnStrings[index++]);
            Col = int.Parse(columnStrings[index++]);
            Row = int.Parse(columnStrings[index++]);
            Width = int.Parse(columnStrings[index++]);
            Height = int.Parse(columnStrings[index++]);
            Color = columnStrings[index++];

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
                    RegionId = binaryReader.Read7BitEncodedInt32();
                    Col = binaryReader.Read7BitEncodedInt32();
                    Row = binaryReader.Read7BitEncodedInt32();
                    Width = binaryReader.Read7BitEncodedInt32();
                    Height = binaryReader.Read7BitEncodedInt32();
                    Color = binaryReader.ReadString();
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
