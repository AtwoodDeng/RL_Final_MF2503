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
    public class DRP10BattleTrigger : DataRowBase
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
        public string TriggerKey
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发器条件配置。
        /// </summary>
        public string TriggerConditionConfig
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发器入口。
        /// </summary>
        public int TriggerEntry
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发单位来源选择器。
        /// </summary>
        public int UnitFilter
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能选择器条件。
        /// </summary>
        public int SkillFilter
        {
            get;
            set;
        }

        /// <summary>
        /// 获取角色状态条件器。
        /// </summary>
        public int UnitCondition
        {
            get;
            set;
        }

        /// <summary>
        /// 获取特殊筛选器。
        /// </summary>
        public int TypeSpecialFilter
        {
            get;
            set;
        }

        /// <summary>
        /// 获取条件参数。
        /// </summary>
        public int ConditionInt1
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发器结果模板。
        /// </summary>
        public string ActionTemplate
        {
            get;
            set;
        }

        /// <summary>
        /// 获取注释。
        /// </summary>
        public string ActionComment
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发效果效果配置。
        /// </summary>
        public string ActionEffectConfig
        {
            get;
            set;
        }

        /// <summary>
        /// 获取效果目标选择器。
        /// </summary>
        public string ActionTargetSelector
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
            TriggerKey = columnStrings[index++];
            TriggerConditionConfig = columnStrings[index++];
            TriggerEntry = int.Parse(columnStrings[index++]);
            UnitFilter = int.Parse(columnStrings[index++]);
            SkillFilter = int.Parse(columnStrings[index++]);
            UnitCondition = int.Parse(columnStrings[index++]);
            TypeSpecialFilter = int.Parse(columnStrings[index++]);
            ConditionInt1 = int.Parse(columnStrings[index++]);
            ActionTemplate = columnStrings[index++];
            ActionComment = columnStrings[index++];
            ActionEffectConfig = columnStrings[index++];
            ActionTargetSelector = columnStrings[index++];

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
                    TriggerKey = binaryReader.ReadString();
                    TriggerConditionConfig = binaryReader.ReadString();
                    TriggerEntry = binaryReader.Read7BitEncodedInt32();
                    UnitFilter = binaryReader.Read7BitEncodedInt32();
                    SkillFilter = binaryReader.Read7BitEncodedInt32();
                    UnitCondition = binaryReader.Read7BitEncodedInt32();
                    TypeSpecialFilter = binaryReader.Read7BitEncodedInt32();
                    ConditionInt1 = binaryReader.Read7BitEncodedInt32();
                    ActionTemplate = binaryReader.ReadString();
                    ActionComment = binaryReader.ReadString();
                    ActionEffectConfig = binaryReader.ReadString();
                    ActionTargetSelector = binaryReader.ReadString();
                }
            }

            GeneratePropertyArray();
            return true;
        }

        private KeyValuePair<int, int>[] m_ConditionInt = null;

        public int ConditionIntCount
        {
            get
            {
                return m_ConditionInt.Length;
            }
        }

        public int GetConditionInt(int id)
        {
            foreach (KeyValuePair<int, int> i in m_ConditionInt)
            {
                if (i.Key == id)
                {
                    return i.Value;
                }
            }

            throw new GameFrameworkException(Utility.Text.Format("GetConditionInt with invalid id '{0}'.", id));
        }

        public int GetConditionIntAt(int index)
        {
            if (index < 0 || index >= m_ConditionInt.Length)
            {
                throw new GameFrameworkException(Utility.Text.Format("GetConditionIntAt with invalid index '{0}'.", index));
            }

            return m_ConditionInt[index].Value;
        }

        private void GeneratePropertyArray()
        {
            m_ConditionInt = new KeyValuePair<int, int>[]
            {
                new KeyValuePair<int, int>(1, ConditionInt1),
            };
        }
    }
}
