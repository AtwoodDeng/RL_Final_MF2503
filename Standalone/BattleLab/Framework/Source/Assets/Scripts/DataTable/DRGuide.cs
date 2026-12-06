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
    /// 。
    /// </summary>
    public class DRGuide : DataRowBase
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
        /// 获取稳定节点Key。
        /// </summary>
        public string GuideKey
        {
            get;
            set;
        }

        /// <summary>
        /// 获取外部触发类型，链式节点留空。
        /// </summary>
        public string TriggerType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取外部业务参数；。
        /// </summary>
        public string TriggerParam
        {
            get;
            set;
        }

        /// <summary>
        /// 获取外部触发成立后延迟多少秒进入。
        /// </summary>
        public float TriggerDelay
        {
            get;
            set;
        }

        /// <summary>
        /// 获取本节点进入时解锁GuideUI.Id。
        /// </summary>
        public string UnlockUI
        {
            get;
            set;
        }

        /// <summary>
        /// 获取进入节点后先播放的StageId；0=不播放。
        /// </summary>
        public int StageId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取剧情后执行的动作。例：无/指向点击/自由操作。
        /// </summary>
        public string ActionType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取动作目标。
        /// </summary>
        public string ActionTarget
        {
            get;
            set;
        }

        /// <summary>
        /// 获取动作参数。
        /// </summary>
        public string ActionParam
        {
            get;
            set;
        }

        /// <summary>
        /// 获取仅在动作完成后还需要继续等待时填写。
        /// </summary>
        public string CompleteType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取CompleteType对应参数。
        /// </summary>
        public string CompleteParam
        {
            get;
            set;
        }

        /// <summary>
        /// 获取本节点完成后进入的下一GuideKey。
        /// </summary>
        public string NextGuideKey
        {
            get;
            set;
        }

        /// <summary>
        /// 获取存在此语义标记时不再进入本节点。
        /// </summary>
        public string ConditionFlag
        {
            get;
            set;
        }

        /// <summary>
        /// 获取本节点完成时写入此语义标记。
        /// </summary>
        public string FinishFlag
        {
            get;
            set;
        }

        /// <summary>
        /// 获取0=不保存检查点；1=本节点完成后以NextGuideKey作为恢复点；NextGuideKey为空则清除检查点。
        /// </summary>
        public int IsCheckPoint
        {
            get;
            set;
        }

        /// <summary>
        /// 获取所属任务/引导章节ID；0=跨章节或旧兼容节点。
        /// </summary>
        public int ChapterId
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
            GuideKey = columnStrings[index++];
            index++;
            TriggerType = columnStrings[index++];
            TriggerParam = columnStrings[index++];
            TriggerDelay = float.Parse(columnStrings[index++]);
            UnlockUI = columnStrings[index++];
            StageId = int.Parse(columnStrings[index++]);
            ActionType = columnStrings[index++];
            ActionTarget = columnStrings[index++];
            ActionParam = columnStrings[index++];
            CompleteType = columnStrings[index++];
            CompleteParam = columnStrings[index++];
            NextGuideKey = columnStrings[index++];
            ConditionFlag = columnStrings[index++];
            FinishFlag = columnStrings[index++];
            IsCheckPoint = int.Parse(columnStrings[index++]);
            ChapterId = int.Parse(columnStrings[index++]);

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
                    GuideKey = binaryReader.ReadString();
                    TriggerType = binaryReader.ReadString();
                    TriggerParam = binaryReader.ReadString();
                    TriggerDelay = binaryReader.ReadSingle();
                    UnlockUI = binaryReader.ReadString();
                    StageId = binaryReader.Read7BitEncodedInt32();
                    ActionType = binaryReader.ReadString();
                    ActionTarget = binaryReader.ReadString();
                    ActionParam = binaryReader.ReadString();
                    CompleteType = binaryReader.ReadString();
                    CompleteParam = binaryReader.ReadString();
                    NextGuideKey = binaryReader.ReadString();
                    ConditionFlag = binaryReader.ReadString();
                    FinishFlag = binaryReader.ReadString();
                    IsCheckPoint = binaryReader.Read7BitEncodedInt32();
                    ChapterId = binaryReader.Read7BitEncodedInt32();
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
