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
    /// 技能触发表。
    /// </summary>
    public class DRBattleTrigger : DataRowBase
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
        /// 获取触发器key。
        /// </summary>
        public string TriggerId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发器入口。
        /// </summary>
        public int TriggerType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发器目标选择器。
        /// </summary>
        public int TriggerTarget
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发器条件。
        /// </summary>
        public int TriggerCondition
        {
            get;
            set;
        }

        /// <summary>
        /// 获取参数1。
        /// </summary>
        public int TriggerParam1
        {
            get;
            set;
        }

        /// <summary>
        /// 获取参数2。
        /// </summary>
        public int TriggerParam2
        {
            get;
            set;
        }

        /// <summary>
        /// 获取buffID。
        /// </summary>
        public int TriggerBuffId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发结果类型。
        /// </summary>
        public int TargetType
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
            m_Id = int.Parse(columnStrings[index++]);
            TriggerId = columnStrings[index++];
            TriggerType = int.Parse(columnStrings[index++]);
            TriggerTarget = int.Parse(columnStrings[index++]);
            TriggerCondition = int.Parse(columnStrings[index++]);
            TriggerParam1 = int.Parse(columnStrings[index++]);
            TriggerParam2 = int.Parse(columnStrings[index++]);
            TriggerBuffId = int.Parse(columnStrings[index++]);
            TargetType = int.Parse(columnStrings[index++]);

            GeneratePropertyArray();
            return true;
        }

        public override bool ParseDataRow(byte[] dataRowBytes, int startIndex, int length, object userData)
        {
            using (MemoryStream memoryStream = new MemoryStream(dataRowBytes, startIndex, length, false))
            {
                using (BinaryReader binaryReader = new BinaryReader(memoryStream, Encoding.UTF8))
                {
                    m_Id = binaryReader.Read7BitEncodedInt32();
                    TriggerId = binaryReader.ReadString();
                    TriggerType = binaryReader.Read7BitEncodedInt32();
                    TriggerTarget = binaryReader.Read7BitEncodedInt32();
                    TriggerCondition = binaryReader.Read7BitEncodedInt32();
                    TriggerParam1 = binaryReader.Read7BitEncodedInt32();
                    TriggerParam2 = binaryReader.Read7BitEncodedInt32();
                    TriggerBuffId = binaryReader.Read7BitEncodedInt32();
                    TargetType = binaryReader.Read7BitEncodedInt32();
                }
            }

            GeneratePropertyArray();
            return true;
        }

        private KeyValuePair<int, int>[] m_TriggerParam = null;

        public int TriggerParamCount
        {
            get
            {
                return m_TriggerParam.Length;
            }
        }

        public int GetTriggerParam(int id)
        {
            foreach (KeyValuePair<int, int> i in m_TriggerParam)
            {
                if (i.Key == id)
                {
                    return i.Value;
                }
            }

            throw new GameFrameworkException(Utility.Text.Format("GetTriggerParam with invalid id '{0}'.", id));
        }

        public int GetTriggerParamAt(int index)
        {
            if (index < 0 || index >= m_TriggerParam.Length)
            {
                throw new GameFrameworkException(Utility.Text.Format("GetTriggerParamAt with invalid index '{0}'.", index));
            }

            return m_TriggerParam[index].Value;
        }

        private void GeneratePropertyArray()
        {
            m_TriggerParam = new KeyValuePair<int, int>[]
            {
                new KeyValuePair<int, int>(1, TriggerParam1),
                new KeyValuePair<int, int>(2, TriggerParam2),
            };
        }
    }
}
