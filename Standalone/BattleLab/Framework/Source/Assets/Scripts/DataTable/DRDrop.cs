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
    /// drop表。
    /// </summary>
    public class DRDrop : DataRowBase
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
        /// 获取掉落数量1。
        /// </summary>
        public int DropCount1
        {
            get;
            set;
        }

        /// <summary>
        /// 获取掉落规则1。
        /// </summary>
        public int DropRule1
        {
            get;
            set;
        }

        /// <summary>
        /// 获取列表1 类型#id#数量#权重。
        /// </summary>
        public string DropList1
        {
            get;
            set;
        }

        /// <summary>
        /// 获取掉落数量2。
        /// </summary>
        public int DropCount2
        {
            get;
            set;
        }

        /// <summary>
        /// 获取掉落规则2。
        /// </summary>
        public int DropRule2
        {
            get;
            set;
        }

        /// <summary>
        /// 获取列表2。
        /// </summary>
        public string DropList2
        {
            get;
            set;
        }

        /// <summary>
        /// 获取掉落数量3。
        /// </summary>
        public int DropCount3
        {
            get;
            set;
        }

        /// <summary>
        /// 获取掉落规则3。
        /// </summary>
        public int DropRule3
        {
            get;
            set;
        }

        /// <summary>
        /// 获取列表3。
        /// </summary>
        public string DropList3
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
            DropCount1 = int.Parse(columnStrings[index++]);
            DropRule1 = int.Parse(columnStrings[index++]);
            DropList1 = columnStrings[index++];
            DropCount2 = int.Parse(columnStrings[index++]);
            DropRule2 = int.Parse(columnStrings[index++]);
            DropList2 = columnStrings[index++];
            DropCount3 = int.Parse(columnStrings[index++]);
            DropRule3 = int.Parse(columnStrings[index++]);
            DropList3 = columnStrings[index++];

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
                    DropCount1 = binaryReader.Read7BitEncodedInt32();
                    DropRule1 = binaryReader.Read7BitEncodedInt32();
                    DropList1 = binaryReader.ReadString();
                    DropCount2 = binaryReader.Read7BitEncodedInt32();
                    DropRule2 = binaryReader.Read7BitEncodedInt32();
                    DropList2 = binaryReader.ReadString();
                    DropCount3 = binaryReader.Read7BitEncodedInt32();
                    DropRule3 = binaryReader.Read7BitEncodedInt32();
                    DropList3 = binaryReader.ReadString();
                }
            }

            GeneratePropertyArray();
            return true;
        }

        private KeyValuePair<int, int>[] m_DropCount = null;

        public int DropCountCount
        {
            get
            {
                return m_DropCount.Length;
            }
        }

        public int GetDropCount(int id)
        {
            foreach (KeyValuePair<int, int> i in m_DropCount)
            {
                if (i.Key == id)
                {
                    return i.Value;
                }
            }

            throw new GameFrameworkException(Utility.Text.Format("GetDropCount with invalid id '{0}'.", id));
        }

        public int GetDropCountAt(int index)
        {
            if (index < 0 || index >= m_DropCount.Length)
            {
                throw new GameFrameworkException(Utility.Text.Format("GetDropCountAt with invalid index '{0}'.", index));
            }

            return m_DropCount[index].Value;
        }

        private KeyValuePair<int, int>[] m_DropRule = null;

        public int DropRuleCount
        {
            get
            {
                return m_DropRule.Length;
            }
        }

        public int GetDropRule(int id)
        {
            foreach (KeyValuePair<int, int> i in m_DropRule)
            {
                if (i.Key == id)
                {
                    return i.Value;
                }
            }

            throw new GameFrameworkException(Utility.Text.Format("GetDropRule with invalid id '{0}'.", id));
        }

        public int GetDropRuleAt(int index)
        {
            if (index < 0 || index >= m_DropRule.Length)
            {
                throw new GameFrameworkException(Utility.Text.Format("GetDropRuleAt with invalid index '{0}'.", index));
            }

            return m_DropRule[index].Value;
        }

        private KeyValuePair<int, string>[] m_DropList = null;

        public int DropListCount
        {
            get
            {
                return m_DropList.Length;
            }
        }

        public string GetDropList(int id)
        {
            foreach (KeyValuePair<int, string> i in m_DropList)
            {
                if (i.Key == id)
                {
                    return i.Value;
                }
            }

            throw new GameFrameworkException(Utility.Text.Format("GetDropList with invalid id '{0}'.", id));
        }

        public string GetDropListAt(int index)
        {
            if (index < 0 || index >= m_DropList.Length)
            {
                throw new GameFrameworkException(Utility.Text.Format("GetDropListAt with invalid index '{0}'.", index));
            }

            return m_DropList[index].Value;
        }

        private void GeneratePropertyArray()
        {
            m_DropCount = new KeyValuePair<int, int>[]
            {
                new KeyValuePair<int, int>(1, DropCount1),
                new KeyValuePair<int, int>(2, DropCount2),
                new KeyValuePair<int, int>(3, DropCount3),
            };

            m_DropRule = new KeyValuePair<int, int>[]
            {
                new KeyValuePair<int, int>(1, DropRule1),
                new KeyValuePair<int, int>(2, DropRule2),
                new KeyValuePair<int, int>(3, DropRule3),
            };

            m_DropList = new KeyValuePair<int, string>[]
            {
                new KeyValuePair<int, string>(1, DropList1),
                new KeyValuePair<int, string>(2, DropList2),
                new KeyValuePair<int, string>(3, DropList3),
            };
        }
    }
}
