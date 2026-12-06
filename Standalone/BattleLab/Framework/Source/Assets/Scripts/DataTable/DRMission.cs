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
    /// 任务引导表。
    /// </summary>
    public class DRMission : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取id 主键id。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取任务名称。
        /// </summary>
        public string Name
        {
            get;
            set;
        }

        /// <summary>
        /// 获取任务描述。
        /// </summary>
        public string Desc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取点击前往的功能。
        /// </summary>
        public string Click
        {
            get;
            set;
        }

        /// <summary>
        /// 获取前置任务。
        /// </summary>
        public string PreMission
        {
            get;
            set;
        }

        /// <summary>
        /// 获取任务显示排序。
        /// </summary>
        public int ShowOrder
        {
            get;
            set;
        }

        /// <summary>
        /// 获取任务完成时执行。
        /// </summary>
        public string MissionFinshed
        {
            get;
            set;
        }

        /// <summary>
        /// 获取任务所属章节。
        /// </summary>
        public int Chapter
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
            Name = columnStrings[index++];
            Desc = columnStrings[index++];
            Click = columnStrings[index++];
            PreMission = columnStrings[index++];
            ShowOrder = int.Parse(columnStrings[index++]);
            MissionFinshed = columnStrings[index++];
            Chapter = int.Parse(columnStrings[index++]);
            index++;
            index++;
            index++;
            index++;
            index++;
            index++;
            index++;
            index++;
            index++;
            index++;
            index++;
            index++;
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
                    Name = binaryReader.ReadString();
                    Desc = binaryReader.ReadString();
                    Click = binaryReader.ReadString();
                    PreMission = binaryReader.ReadString();
                    ShowOrder = binaryReader.Read7BitEncodedInt32();
                    MissionFinshed = binaryReader.ReadString();
                    Chapter = binaryReader.Read7BitEncodedInt32();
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
