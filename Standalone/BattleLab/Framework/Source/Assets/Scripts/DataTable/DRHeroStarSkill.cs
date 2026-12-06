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
    /// 英雄星级技能表。
    /// </summary>
    public class DRHeroStarSkill : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取编号[主键Id] 无意义。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取英雄ID。
        /// </summary>
        public int HeroID
        {
            get;
            set;
        }

        /// <summary>
        /// 获取星级。
        /// </summary>
        public int StarLv
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能列表1。
        /// </summary>
        public string Skill1
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能列表2。
        /// </summary>
        public string Skill2
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能列表3。
        /// </summary>
        public string Skill3
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能列表4。
        /// </summary>
        public string Skill4
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能列表5。
        /// </summary>
        public string Skill5
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能列表6。
        /// </summary>
        public string Skill6
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能列表7。
        /// </summary>
        public string Skill7
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能列表8。
        /// </summary>
        public string Skill8
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能列表9。
        /// </summary>
        public string Skill9
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能列表10。
        /// </summary>
        public string Skill10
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
            HeroID = int.Parse(columnStrings[index++]);
            StarLv = int.Parse(columnStrings[index++]);
            Skill1 = columnStrings[index++];
            Skill2 = columnStrings[index++];
            Skill3 = columnStrings[index++];
            Skill4 = columnStrings[index++];
            Skill5 = columnStrings[index++];
            Skill6 = columnStrings[index++];
            Skill7 = columnStrings[index++];
            Skill8 = columnStrings[index++];
            Skill9 = columnStrings[index++];
            Skill10 = columnStrings[index++];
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
                    HeroID = binaryReader.Read7BitEncodedInt32();
                    StarLv = binaryReader.Read7BitEncodedInt32();
                    Skill1 = binaryReader.ReadString();
                    Skill2 = binaryReader.ReadString();
                    Skill3 = binaryReader.ReadString();
                    Skill4 = binaryReader.ReadString();
                    Skill5 = binaryReader.ReadString();
                    Skill6 = binaryReader.ReadString();
                    Skill7 = binaryReader.ReadString();
                    Skill8 = binaryReader.ReadString();
                    Skill9 = binaryReader.ReadString();
                    Skill10 = binaryReader.ReadString();
                }
            }

            GeneratePropertyArray();
            return true;
        }

        private KeyValuePair<int, string>[] m_Skill = null;

        public int SkillCount
        {
            get
            {
                return m_Skill.Length;
            }
        }

        public string GetSkill(int id)
        {
            foreach (KeyValuePair<int, string> i in m_Skill)
            {
                if (i.Key == id)
                {
                    return i.Value;
                }
            }

            throw new GameFrameworkException(Utility.Text.Format("GetSkill with invalid id '{0}'.", id));
        }

        public string GetSkillAt(int index)
        {
            if (index < 0 || index >= m_Skill.Length)
            {
                throw new GameFrameworkException(Utility.Text.Format("GetSkillAt with invalid index '{0}'.", index));
            }

            return m_Skill[index].Value;
        }

        private void GeneratePropertyArray()
        {
            m_Skill = new KeyValuePair<int, string>[]
            {
                new KeyValuePair<int, string>(1, Skill1),
                new KeyValuePair<int, string>(2, Skill2),
                new KeyValuePair<int, string>(3, Skill3),
                new KeyValuePair<int, string>(4, Skill4),
                new KeyValuePair<int, string>(5, Skill5),
                new KeyValuePair<int, string>(6, Skill6),
                new KeyValuePair<int, string>(7, Skill7),
                new KeyValuePair<int, string>(8, Skill8),
                new KeyValuePair<int, string>(9, Skill9),
                new KeyValuePair<int, string>(10, Skill10),
            };
        }
    }
}
