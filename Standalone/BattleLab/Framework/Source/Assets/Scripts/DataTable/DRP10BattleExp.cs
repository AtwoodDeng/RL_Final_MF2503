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
    /// Buff表。
    /// </summary>
    public class DRP10BattleExp : DataRowBase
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
        /// 获取引用Key。
        /// </summary>
        public string Key
        {
            get;
            set;
        }

        /// <summary>
        /// 获取描述解释。
        /// </summary>
        public string Desc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第1波。
        /// </summary>
        public string Value0
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第2波。
        /// </summary>
        public string Value1
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第3波。
        /// </summary>
        public string Value2
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第4波。
        /// </summary>
        public string Value3
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第5波。
        /// </summary>
        public string Value4
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第6波。
        /// </summary>
        public string Value5
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第7波。
        /// </summary>
        public string Value6
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第8波。
        /// </summary>
        public string Value7
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第9波。
        /// </summary>
        public string Value8
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第10波。
        /// </summary>
        public string Value9
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第11波。
        /// </summary>
        public string Value10
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第12波。
        /// </summary>
        public string Value11
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第13波。
        /// </summary>
        public string Value12
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第14波。
        /// </summary>
        public string Value13
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第15波。
        /// </summary>
        public string Value14
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第16波。
        /// </summary>
        public string Value15
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第17波。
        /// </summary>
        public string Value16
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第18波。
        /// </summary>
        public string Value17
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第19波。
        /// </summary>
        public string Value18
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第20波。
        /// </summary>
        public string Value19
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第21波。
        /// </summary>
        public string Value20
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第22波。
        /// </summary>
        public string Value21
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第23波。
        /// </summary>
        public string Value22
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第24波。
        /// </summary>
        public string Value23
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第25波。
        /// </summary>
        public string Value24
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第26波。
        /// </summary>
        public string Value25
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第27波。
        /// </summary>
        public string Value26
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第28波。
        /// </summary>
        public string Value27
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第29波。
        /// </summary>
        public string Value28
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第30波。
        /// </summary>
        public string Value29
        {
            get;
            set;
        }

        /// <summary>
        /// 获取第31波。
        /// </summary>
        public string Value30
        {
            get;
            set;
        }

        /// <summary>
        /// 获取剩余波数。
        /// </summary>
        public string ValueExtra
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
            Key = columnStrings[index++];
            Desc = columnStrings[index++];
            Value0 = columnStrings[index++];
            Value1 = columnStrings[index++];
            Value2 = columnStrings[index++];
            Value3 = columnStrings[index++];
            Value4 = columnStrings[index++];
            Value5 = columnStrings[index++];
            Value6 = columnStrings[index++];
            Value7 = columnStrings[index++];
            Value8 = columnStrings[index++];
            Value9 = columnStrings[index++];
            Value10 = columnStrings[index++];
            Value11 = columnStrings[index++];
            Value12 = columnStrings[index++];
            Value13 = columnStrings[index++];
            Value14 = columnStrings[index++];
            Value15 = columnStrings[index++];
            Value16 = columnStrings[index++];
            Value17 = columnStrings[index++];
            Value18 = columnStrings[index++];
            Value19 = columnStrings[index++];
            Value20 = columnStrings[index++];
            Value21 = columnStrings[index++];
            Value22 = columnStrings[index++];
            Value23 = columnStrings[index++];
            Value24 = columnStrings[index++];
            Value25 = columnStrings[index++];
            Value26 = columnStrings[index++];
            Value27 = columnStrings[index++];
            Value28 = columnStrings[index++];
            Value29 = columnStrings[index++];
            Value30 = columnStrings[index++];
            ValueExtra = columnStrings[index++];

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
                    Key = binaryReader.ReadString();
                    Desc = binaryReader.ReadString();
                    Value0 = binaryReader.ReadString();
                    Value1 = binaryReader.ReadString();
                    Value2 = binaryReader.ReadString();
                    Value3 = binaryReader.ReadString();
                    Value4 = binaryReader.ReadString();
                    Value5 = binaryReader.ReadString();
                    Value6 = binaryReader.ReadString();
                    Value7 = binaryReader.ReadString();
                    Value8 = binaryReader.ReadString();
                    Value9 = binaryReader.ReadString();
                    Value10 = binaryReader.ReadString();
                    Value11 = binaryReader.ReadString();
                    Value12 = binaryReader.ReadString();
                    Value13 = binaryReader.ReadString();
                    Value14 = binaryReader.ReadString();
                    Value15 = binaryReader.ReadString();
                    Value16 = binaryReader.ReadString();
                    Value17 = binaryReader.ReadString();
                    Value18 = binaryReader.ReadString();
                    Value19 = binaryReader.ReadString();
                    Value20 = binaryReader.ReadString();
                    Value21 = binaryReader.ReadString();
                    Value22 = binaryReader.ReadString();
                    Value23 = binaryReader.ReadString();
                    Value24 = binaryReader.ReadString();
                    Value25 = binaryReader.ReadString();
                    Value26 = binaryReader.ReadString();
                    Value27 = binaryReader.ReadString();
                    Value28 = binaryReader.ReadString();
                    Value29 = binaryReader.ReadString();
                    Value30 = binaryReader.ReadString();
                    ValueExtra = binaryReader.ReadString();
                }
            }

            GeneratePropertyArray();
            return true;
        }

        private KeyValuePair<int, string>[] m_Value = null;

        public int ValueCount
        {
            get
            {
                return m_Value.Length;
            }
        }

        public string GetValue(int id)
        {
            foreach (KeyValuePair<int, string> i in m_Value)
            {
                if (i.Key == id)
                {
                    return i.Value;
                }
            }

            throw new GameFrameworkException(Utility.Text.Format("GetValue with invalid id '{0}'.", id));
        }

        public string GetValueAt(int index)
        {
            if (index < 0 || index >= m_Value.Length)
            {
                throw new GameFrameworkException(Utility.Text.Format("GetValueAt with invalid index '{0}'.", index));
            }

            return m_Value[index].Value;
        }

        private void GeneratePropertyArray()
        {
            m_Value = new KeyValuePair<int, string>[]
            {
                new KeyValuePair<int, string>(0, Value0),
                new KeyValuePair<int, string>(1, Value1),
                new KeyValuePair<int, string>(2, Value2),
                new KeyValuePair<int, string>(3, Value3),
                new KeyValuePair<int, string>(4, Value4),
                new KeyValuePair<int, string>(5, Value5),
                new KeyValuePair<int, string>(6, Value6),
                new KeyValuePair<int, string>(7, Value7),
                new KeyValuePair<int, string>(8, Value8),
                new KeyValuePair<int, string>(9, Value9),
                new KeyValuePair<int, string>(10, Value10),
                new KeyValuePair<int, string>(11, Value11),
                new KeyValuePair<int, string>(12, Value12),
                new KeyValuePair<int, string>(13, Value13),
                new KeyValuePair<int, string>(14, Value14),
                new KeyValuePair<int, string>(15, Value15),
                new KeyValuePair<int, string>(16, Value16),
                new KeyValuePair<int, string>(17, Value17),
                new KeyValuePair<int, string>(18, Value18),
                new KeyValuePair<int, string>(19, Value19),
                new KeyValuePair<int, string>(20, Value20),
                new KeyValuePair<int, string>(21, Value21),
                new KeyValuePair<int, string>(22, Value22),
                new KeyValuePair<int, string>(23, Value23),
                new KeyValuePair<int, string>(24, Value24),
                new KeyValuePair<int, string>(25, Value25),
                new KeyValuePair<int, string>(26, Value26),
                new KeyValuePair<int, string>(27, Value27),
                new KeyValuePair<int, string>(28, Value28),
                new KeyValuePair<int, string>(29, Value29),
                new KeyValuePair<int, string>(30, Value30),
            };
        }
    }
}
