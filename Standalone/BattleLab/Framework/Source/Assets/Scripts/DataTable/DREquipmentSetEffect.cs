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
    /// 装备套装效果明细表。
    /// </summary>
    public class DREquipmentSetEffect : DataRowBase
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
        /// 获取效果节点唯一Key。
        /// </summary>
        public string EffectKey
        {
            get;
            set;
        }

        /// <summary>
        /// 获取关联EquipmentSet.SetID。
        /// </summary>
        public string SetID
        {
            get;
            set;
        }

        /// <summary>
        /// 获取激活所需穿戴件数：2或4。
        /// </summary>
        public int PieceCount
        {
            get;
            set;
        }

        /// <summary>
        /// 获取同SetID、同PieceCount内节点序号。
        /// </summary>
        public int NodeIndex
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发事件类型代码。
        /// </summary>
        public string TriggerType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发条件类型代码。
        /// </summary>
        public string ConditionType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取效果作用目标代码。
        /// </summary>
        public string TargetType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取效果类型代码。
        /// </summary>
        public string EffectType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取属性ID。
        /// </summary>
        public int PropertyID
        {
            get;
            set;
        }

        /// <summary>
        /// 获取效果数值。
        /// </summary>
        public float Value
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第二效果参数。
        /// </summary>
        public float Value2
        {
            get;
            set;
        }

        /// <summary>
        /// 获取条件阈值。
        /// </summary>
        public float ConditionValue
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第二条件阈值。
        /// </summary>
        public float ConditionValue2
        {
            get;
            set;
        }

        /// <summary>
        /// 获取条件数量阈值。
        /// </summary>
        public int ConditionCount
        {
            get;
            set;
        }

        /// <summary>
        /// 获取持续时间，单位秒。
        /// </summary>
        public float Duration
        {
            get;
            set;
        }

        /// <summary>
        /// 获取最大层数。
        /// </summary>
        public int MaxStack
        {
            get;
            set;
        }

        /// <summary>
        /// 获取内置冷却，单位秒。
        /// </summary>
        public float Cooldown
        {
            get;
            set;
        }

        /// <summary>
        /// 获取持续时间/层数刷新规则代码。
        /// </summary>
        public string RefreshRule
        {
            get;
            set;
        }

        /// <summary>
        /// 获取状态消耗规则代码。
        /// </summary>
        public string ConsumeRule
        {
            get;
            set;
        }

        /// <summary>
        /// 获取来源限制代码。
        /// </summary>
        public string SourceFilter
        {
            get;
            set;
        }

        /// <summary>
        /// 获取状态归属范围代码。
        /// </summary>
        public string StateScope
        {
            get;
            set;
        }

        /// <summary>
        /// 获取关联Buff Key。
        /// </summary>
        public string StatusKey
        {
            get;
            set;
        }

        /// <summary>
        /// 获取节点效果说明。
        /// </summary>
        public string EffectDesc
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
            EffectKey = columnStrings[index++];
            SetID = columnStrings[index++];
            PieceCount = int.Parse(columnStrings[index++]);
            NodeIndex = int.Parse(columnStrings[index++]);
            TriggerType = columnStrings[index++];
            ConditionType = columnStrings[index++];
            TargetType = columnStrings[index++];
            EffectType = columnStrings[index++];
            PropertyID = int.Parse(columnStrings[index++]);
            Value = float.Parse(columnStrings[index++]);
            Value2 = float.Parse(columnStrings[index++]);
            ConditionValue = float.Parse(columnStrings[index++]);
            ConditionValue2 = float.Parse(columnStrings[index++]);
            ConditionCount = int.Parse(columnStrings[index++]);
            Duration = float.Parse(columnStrings[index++]);
            MaxStack = int.Parse(columnStrings[index++]);
            Cooldown = float.Parse(columnStrings[index++]);
            RefreshRule = columnStrings[index++];
            ConsumeRule = columnStrings[index++];
            SourceFilter = columnStrings[index++];
            StateScope = columnStrings[index++];
            StatusKey = columnStrings[index++];
            EffectDesc = columnStrings[index++];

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
                    EffectKey = binaryReader.ReadString();
                    SetID = binaryReader.ReadString();
                    PieceCount = binaryReader.Read7BitEncodedInt32();
                    NodeIndex = binaryReader.Read7BitEncodedInt32();
                    TriggerType = binaryReader.ReadString();
                    ConditionType = binaryReader.ReadString();
                    TargetType = binaryReader.ReadString();
                    EffectType = binaryReader.ReadString();
                    PropertyID = binaryReader.Read7BitEncodedInt32();
                    Value = binaryReader.ReadSingle();
                    Value2 = binaryReader.ReadSingle();
                    ConditionValue = binaryReader.ReadSingle();
                    ConditionValue2 = binaryReader.ReadSingle();
                    ConditionCount = binaryReader.Read7BitEncodedInt32();
                    Duration = binaryReader.ReadSingle();
                    MaxStack = binaryReader.Read7BitEncodedInt32();
                    Cooldown = binaryReader.ReadSingle();
                    RefreshRule = binaryReader.ReadString();
                    ConsumeRule = binaryReader.ReadString();
                    SourceFilter = binaryReader.ReadString();
                    StateScope = binaryReader.ReadString();
                    StatusKey = binaryReader.ReadString();
                    EffectDesc = binaryReader.ReadString();
                }
            }

            GeneratePropertyArray();
            return true;
        }

        private KeyValuePair<int, float>[] m_Value = null;

        public int ValueCount
        {
            get
            {
                return m_Value.Length;
            }
        }

        public float GetValue(int id)
        {
            foreach (KeyValuePair<int, float> i in m_Value)
            {
                if (i.Key == id)
                {
                    return i.Value;
                }
            }

            throw new GameFrameworkException(Utility.Text.Format("GetValue with invalid id '{0}'.", id));
        }

        public float GetValueAt(int index)
        {
            if (index < 0 || index >= m_Value.Length)
            {
                throw new GameFrameworkException(Utility.Text.Format("GetValueAt with invalid index '{0}'.", index));
            }

            return m_Value[index].Value;
        }

        private KeyValuePair<int, float>[] m_ConditionValue = null;

        public int ConditionValueCount
        {
            get
            {
                return m_ConditionValue.Length;
            }
        }

        public float GetConditionValue(int id)
        {
            foreach (KeyValuePair<int, float> i in m_ConditionValue)
            {
                if (i.Key == id)
                {
                    return i.Value;
                }
            }

            throw new GameFrameworkException(Utility.Text.Format("GetConditionValue with invalid id '{0}'.", id));
        }

        public float GetConditionValueAt(int index)
        {
            if (index < 0 || index >= m_ConditionValue.Length)
            {
                throw new GameFrameworkException(Utility.Text.Format("GetConditionValueAt with invalid index '{0}'.", index));
            }

            return m_ConditionValue[index].Value;
        }

        private void GeneratePropertyArray()
        {
            m_Value = new KeyValuePair<int, float>[]
            {
                new KeyValuePair<int, float>(2, Value2),
            };

            m_ConditionValue = new KeyValuePair<int, float>[]
            {
                new KeyValuePair<int, float>(2, ConditionValue2),
            };
        }
    }
}
