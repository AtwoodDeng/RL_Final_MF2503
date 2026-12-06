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
    /// 任务与新手引导共用章节表。
    /// </summary>
    public class DRTaskGuideChapter : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取章节ID，主键。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取章节名称。
        /// </summary>
        public string ChapterName
        {
            get;
            set;
        }

        /// <summary>
        /// 获取对应Task.xlsx的SubType。
        /// </summary>
        public int TaskSubType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取本章首个GuideKey；内容未配置时留空。
        /// </summary>
        public string FirstGuideKey
        {
            get;
            set;
        }

        /// <summary>
        /// 获取下一章节ID；0表示没有下一章。
        /// </summary>
        public int NextChapterId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取章节奖励，格式ItemId#数量|ItemId#数量。
        /// </summary>
        public string ChapterRewards
        {
            get;
            set;
        }

        /// <summary>
        /// 获取开启条件逻辑值。
        /// </summary>
        public string OpenCondition
        {
            get;
            set;
        }

        /// <summary>
        /// 获取关闭条件逻辑值。
        /// </summary>
        public string FinishCondition
        {
            get;
            set;
        }

        /// <summary>
        /// 获取1=最终章，0=非最终章。
        /// </summary>
        public int IsFinalChapter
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
            ChapterName = columnStrings[index++];
            TaskSubType = int.Parse(columnStrings[index++]);
            FirstGuideKey = columnStrings[index++];
            NextChapterId = int.Parse(columnStrings[index++]);
            ChapterRewards = columnStrings[index++];
            OpenCondition = columnStrings[index++];
            FinishCondition = columnStrings[index++];
            IsFinalChapter = int.Parse(columnStrings[index++]);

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
                    ChapterName = binaryReader.ReadString();
                    TaskSubType = binaryReader.Read7BitEncodedInt32();
                    FirstGuideKey = binaryReader.ReadString();
                    NextChapterId = binaryReader.Read7BitEncodedInt32();
                    ChapterRewards = binaryReader.ReadString();
                    OpenCondition = binaryReader.ReadString();
                    FinishCondition = binaryReader.ReadString();
                    IsFinalChapter = binaryReader.Read7BitEncodedInt32();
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
