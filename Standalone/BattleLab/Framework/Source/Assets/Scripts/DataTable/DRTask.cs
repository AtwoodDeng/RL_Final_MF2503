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
    /// 任务表。
    /// </summary>
    public class DRTask : DataRowBase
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
        /// 获取页签类型 0 日常任务/周任务 1 未定义 2未定义 。
        /// </summary>
        public int TaskTab
        {
            get;
            set;
        }

        /// <summary>
        /// 获取任务类型 1 建筑建造 2 建筑升级 3 资源收集。
        /// </summary>
        public int TaskType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取名称。
        /// </summary>
        public string TaskName
        {
            get;
            set;
        }

        /// <summary>
        /// 获取名称参数 任务名称中的参数。
        /// </summary>
        public string TaskParam
        {
            get;
            set;
        }

        /// <summary>
        /// 获取权重 数值越大，入口优先显示。
        /// </summary>
        public int Weight
        {
            get;
            set;
        }

        /// <summary>
        /// 获取章节ID。
        /// </summary>
        public int ParentTaskId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取完成条件。
        /// </summary>
        public string TaskCondition
        {
            get;
            set;
        }

        /// <summary>
        /// 获取任务配置 服务端用。
        /// </summary>
        public string TaskParamEnd
        {
            get;
            set;
        }

        /// <summary>
        /// 获取任务目标值 （不同任务类型代表不同数值含义）。
        /// </summary>
        public int Target
        {
            get;
            set;
        }

        /// <summary>
        /// 获取完成任务获得的奖励 普通奖励（不包括活跃值）id#数量。
        /// </summary>
        public string Rewards
        {
            get;
            set;
        }

        /// <summary>
        /// 获取任务图标。
        /// </summary>
        public string Img
        {
            get;
            set;
        }

        /// <summary>
        /// 获取活跃值。
        /// </summary>
        public int HuoYueValue
        {
            get;
            set;
        }

        /// <summary>
        /// 获取0非日常和周任务 1日任务 2周任务。
        /// </summary>
        public int SubType
        {
            get;
            set;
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
        /// 获取章节小图（任务界面）。
        /// </summary>
        public string ChapterIconSmall
        {
            get;
            set;
        }

        /// <summary>
        /// 获取章节大图。
        /// </summary>
        public string ChapterIconMax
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
            TaskTab = int.Parse(columnStrings[index++]);
            TaskType = int.Parse(columnStrings[index++]);
            TaskName = columnStrings[index++];
            TaskParam = columnStrings[index++];
            Weight = int.Parse(columnStrings[index++]);
            ParentTaskId = int.Parse(columnStrings[index++]);
            TaskCondition = columnStrings[index++];
            TaskParamEnd = columnStrings[index++];
            Target = int.Parse(columnStrings[index++]);
            Rewards = columnStrings[index++];
            Img = columnStrings[index++];
            HuoYueValue = int.Parse(columnStrings[index++]);
            SubType = int.Parse(columnStrings[index++]);
            ChapterName = columnStrings[index++];
            ChapterIconSmall = columnStrings[index++];
            ChapterIconMax = columnStrings[index++];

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
                    TaskTab = binaryReader.Read7BitEncodedInt32();
                    TaskType = binaryReader.Read7BitEncodedInt32();
                    TaskName = binaryReader.ReadString();
                    TaskParam = binaryReader.ReadString();
                    Weight = binaryReader.Read7BitEncodedInt32();
                    ParentTaskId = binaryReader.Read7BitEncodedInt32();
                    TaskCondition = binaryReader.ReadString();
                    TaskParamEnd = binaryReader.ReadString();
                    Target = binaryReader.Read7BitEncodedInt32();
                    Rewards = binaryReader.ReadString();
                    Img = binaryReader.ReadString();
                    HuoYueValue = binaryReader.Read7BitEncodedInt32();
                    SubType = binaryReader.Read7BitEncodedInt32();
                    ChapterName = binaryReader.ReadString();
                    ChapterIconSmall = binaryReader.ReadString();
                    ChapterIconMax = binaryReader.ReadString();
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
