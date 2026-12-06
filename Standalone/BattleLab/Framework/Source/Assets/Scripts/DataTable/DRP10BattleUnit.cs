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
    /// 单位表。
    /// </summary>
    public class DRP10BattleUnit : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取。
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
        /// 获取展示名称。
        /// </summary>
        public string Name
        {
            get;
            set;
        }

        /// <summary>
        /// 获取图标。
        /// </summary>
        public string Icon
        {
            get;
            set;
        }

        /// <summary>
        /// 获取模型。
        /// </summary>
        public string Model
        {
            get;
            set;
        }

        /// <summary>
        /// 获取命中信息。
        /// </summary>
        public string TargetInfo
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能1|技能2|技能..。
        /// </summary>
        public string Skills
        {
            get;
            set;
        }

        /// <summary>
        /// 获取。
        /// </summary>
        public string SkillGroups
        {
            get;
            set;
        }

        /// <summary>
        /// 获取Melee=1 近战 / Range=2 远程。
        /// </summary>
        public int ChaseType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取死亡时播放特效。
        /// </summary>
        public string DeathVFX
        {
            get;
            set;
        }

        /// <summary>
        /// 获取。
        /// </summary>
        public string Nickname
        {
            get;
            set;
        }

        /// <summary>
        /// 获取玩家 1~99（1 英雄 / 2 小黄人）；怪物 101+（101 普通 / 102 精英 / 103 BOSS；精英后续补）。
        /// </summary>
        public int Tag
        {
            get;
            set;
        }

        /// <summary>
        /// 获取头顶血条配置模式。
        /// </summary>
        public int StatusBarMode
        {
            get;
            set;
        }

        /// <summary>
        /// 获取挂点横向位置。
        /// </summary>
        public float StatusBarX
        {
            get;
            set;
        }

        /// <summary>
        /// 获取挂点高度。
        /// </summary>
        public float StatusBarY
        {
            get;
            set;
        }

        /// <summary>
        /// 获取条底与挂点间距。
        /// </summary>
        public float StatusBarGap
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
            Name = columnStrings[index++];
            Icon = columnStrings[index++];
            Model = columnStrings[index++];
            TargetInfo = columnStrings[index++];
            Skills = columnStrings[index++];
            SkillGroups = columnStrings[index++];
            ChaseType = int.Parse(columnStrings[index++]);
            DeathVFX = columnStrings[index++];
            Nickname = columnStrings[index++];
            Tag = int.Parse(columnStrings[index++]);
            if (index == columnStrings.Length)
            {
                StatusBarMode = 0;
                StatusBarX = StatusBarY = StatusBarGap = 0f;
                GeneratePropertyArray();
                return true;
            }
            StatusBarMode = int.Parse(columnStrings[index++]);
            StatusBarX = float.Parse(columnStrings[index++]);
            StatusBarY = float.Parse(columnStrings[index++]);
            StatusBarGap = float.Parse(columnStrings[index++]);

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
                    Name = binaryReader.ReadString();
                    Icon = binaryReader.ReadString();
                    Model = binaryReader.ReadString();
                    TargetInfo = binaryReader.ReadString();
                    Skills = binaryReader.ReadString();
                    SkillGroups = binaryReader.ReadString();
                    ChaseType = binaryReader.Read7BitEncodedInt32();
                    DeathVFX = binaryReader.ReadString();
                    Nickname = binaryReader.ReadString();
                    Tag = binaryReader.Read7BitEncodedInt32();
                    if (memoryStream.Position == memoryStream.Length)
                    {
                        StatusBarMode = 0;
                        StatusBarX = StatusBarY = StatusBarGap = 0f;
                        GeneratePropertyArray();
                        return true;
                    }
                    StatusBarMode = binaryReader.Read7BitEncodedInt32();
                    StatusBarX = binaryReader.ReadSingle();
                    StatusBarY = binaryReader.ReadSingle();
                    StatusBarGap = binaryReader.ReadSingle();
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
