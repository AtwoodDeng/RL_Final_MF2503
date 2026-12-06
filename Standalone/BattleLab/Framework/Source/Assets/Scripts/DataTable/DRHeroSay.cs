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
    /// 角色Say表。
    /// </summary>
    public class DRHeroSay : DataRowBase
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
        /// 获取建筑内漫游文本（站立） 类型（1文本 2图片）#文本id(Language表)[随机获取一条]。
        /// </summary>
        public string Say0
        {
            get;
            set;
        }

        /// <summary>
        /// 获取建筑内漫游文本（工作） 类型（1文本 2图片）#文本id(Language表)[随机获取一条]。
        /// </summary>
        public string Say1
        {
            get;
            set;
        }

        /// <summary>
        /// 获取建筑内漫游文本（坐） 类型（1文本 2图片）#文本id(Language表)[随机获取一条]。
        /// </summary>
        public string Say2
        {
            get;
            set;
        }

        /// <summary>
        /// 获取角色入场文本 类型（1文本 2图片）#文本id(Language表) [随机获取一条]。
        /// </summary>
        public string Say3
        {
            get;
            set;
        }

        /// <summary>
        /// 获取遇到小怪 类型（1文本 2图片）#文本id(Language表) [随机获取一条]。
        /// </summary>
        public string Say4
        {
            get;
            set;
        }

        /// <summary>
        /// 获取遇到Bosss 类型（1文本 2图片）#文本id(Language表) [随机获取一条]。
        /// </summary>
        public string Say5
        {
            get;
            set;
        }

        /// <summary>
        /// 获取战斗攻击 类型（1文本 2图片）#文本id(Language表) [随机获取一条]。
        /// </summary>
        public string Say6
        {
            get;
            set;
        }

        /// <summary>
        /// 获取战斗休闲 类型（1文本 2图片）#文本id(Language表) [随机获取一条]。
        /// </summary>
        public string Say7
        {
            get;
            set;
        }

        /// <summary>
        /// 获取结算文本 类型（1文本 2图片）#文本id(Language表) 胜利|失败。
        /// </summary>
        public string Say8
        {
            get;
            set;
        }

        /// <summary>
        /// 获取闲聊文本 类型（1文本 2图片）#文本id(Language表) [随机获取一条]。
        /// </summary>
        public string Say9
        {
            get;
            set;
        }

        /// <summary>
        /// 获取小玩法事件 类型（1文本 2图片）#文本id(Language表) [随机获取一条]。
        /// </summary>
        public string Say10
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
            index++;
            Say0 = columnStrings[index++];
            Say1 = columnStrings[index++];
            Say2 = columnStrings[index++];
            Say3 = columnStrings[index++];
            Say4 = columnStrings[index++];
            Say5 = columnStrings[index++];
            Say6 = columnStrings[index++];
            Say7 = columnStrings[index++];
            Say8 = columnStrings[index++];
            Say9 = columnStrings[index++];
            Say10 = columnStrings[index++];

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
                    Say0 = binaryReader.ReadString();
                    Say1 = binaryReader.ReadString();
                    Say2 = binaryReader.ReadString();
                    Say3 = binaryReader.ReadString();
                    Say4 = binaryReader.ReadString();
                    Say5 = binaryReader.ReadString();
                    Say6 = binaryReader.ReadString();
                    Say7 = binaryReader.ReadString();
                    Say8 = binaryReader.ReadString();
                    Say9 = binaryReader.ReadString();
                    Say10 = binaryReader.ReadString();
                }
            }

            GeneratePropertyArray();
            return true;
        }

        private KeyValuePair<int, string>[] m_Say = null;

        public int SayCount
        {
            get
            {
                return m_Say.Length;
            }
        }

        public string GetSay(int id)
        {
            foreach (KeyValuePair<int, string> i in m_Say)
            {
                if (i.Key == id)
                {
                    return i.Value;
                }
            }

            throw new GameFrameworkException(Utility.Text.Format("GetSay with invalid id '{0}'.", id));
        }

        public string GetSayAt(int index)
        {
            if (index < 0 || index >= m_Say.Length)
            {
                throw new GameFrameworkException(Utility.Text.Format("GetSayAt with invalid index '{0}'.", index));
            }

            return m_Say[index].Value;
        }

        private void GeneratePropertyArray()
        {
            m_Say = new KeyValuePair<int, string>[]
            {
                new KeyValuePair<int, string>(0, Say0),
                new KeyValuePair<int, string>(1, Say1),
                new KeyValuePair<int, string>(2, Say2),
                new KeyValuePair<int, string>(3, Say3),
                new KeyValuePair<int, string>(4, Say4),
                new KeyValuePair<int, string>(5, Say5),
                new KeyValuePair<int, string>(6, Say6),
                new KeyValuePair<int, string>(7, Say7),
                new KeyValuePair<int, string>(8, Say8),
                new KeyValuePair<int, string>(9, Say9),
                new KeyValuePair<int, string>(10, Say10),
            };
        }
    }
}
