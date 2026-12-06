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
    public class DRP10BattleClassSelection : DataRowBase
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
        /// 获取模型(未用到)。
        /// </summary>
        public string Model
        {
            get;
            set;
        }

        /// <summary>
        /// 获取图标(未用到)。
        /// </summary>
        public string Icon
        {
            get;
            set;
        }

        /// <summary>
        /// 获取名称。
        /// </summary>
        public string Name
        {
            get;
            set;
        }

        /// <summary>
        /// 获取Buff描述。
        /// </summary>
        public string Desc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取简短描述。
        /// </summary>
        public string BriefDesc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取是否核心用于显示。
        /// </summary>
        public int IsCore
        {
            get;
            set;
        }

        /// <summary>
        /// 获取是否启用。
        /// </summary>
        public int Enable
        {
            get;
            set;
        }

        /// <summary>
        /// 获取稀有度。
        /// </summary>
        public int Level
        {
            get;
            set;
        }

        /// <summary>
        /// 获取。
        /// </summary>
        public int AffectType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取流派。
        /// </summary>
        public int ClassType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取需要的英雄个数。
        /// </summary>
        public int RequireClassCount
        {
            get;
            set;
        }

        /// <summary>
        /// 获取挑选池里的权重 。
        /// </summary>
        public int SelectWeight
        {
            get;
            set;
        }

        /// <summary>
        /// 获取。
        /// </summary>
        public int ClassLogicType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取父技能的id。
        /// </summary>
        public string ParentSkill
        {
            get;
            set;
        }

        /// <summary>
        /// 获取用于筛选的层级。
        /// </summary>
        public int Layer
        {
            get;
            set;
        }

        /// <summary>
        /// 获取模板类型。
        /// </summary>
        public string TemplateType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取修改skill的Key。
        /// </summary>
        public string SkillRef
        {
            get;
            set;
        }

        /// <summary>
        /// 获取效果配置。
        /// </summary>
        public string EffectConfig
        {
            get;
            set;
        }

        /// <summary>
        /// 获取模板类型。
        /// </summary>
        public string TemplateTypeSec
        {
            get;
            set;
        }

        /// <summary>
        /// 获取修改skill的Key。
        /// </summary>
        public string SkillRefSec
        {
            get;
            set;
        }

        /// <summary>
        /// 获取效果配置。
        /// </summary>
        public string EffectConfigSec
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
            Model = columnStrings[index++];
            Icon = columnStrings[index++];
            Name = columnStrings[index++];
            Desc = columnStrings[index++];
            BriefDesc = columnStrings[index++];
            IsCore = int.Parse(columnStrings[index++]);
            Enable = int.Parse(columnStrings[index++]);
            Level = int.Parse(columnStrings[index++]);
            AffectType = int.Parse(columnStrings[index++]);
            ClassType = int.Parse(columnStrings[index++]);
            RequireClassCount = int.Parse(columnStrings[index++]);
            SelectWeight = int.Parse(columnStrings[index++]);
            ClassLogicType = int.Parse(columnStrings[index++]);
            ParentSkill = columnStrings[index++];
            Layer = int.Parse(columnStrings[index++]);
            TemplateType = columnStrings[index++];
            SkillRef = columnStrings[index++];
            EffectConfig = columnStrings[index++];
            TemplateTypeSec = columnStrings[index++];
            SkillRefSec = columnStrings[index++];
            EffectConfigSec = columnStrings[index++];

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
                    Model = binaryReader.ReadString();
                    Icon = binaryReader.ReadString();
                    Name = binaryReader.ReadString();
                    Desc = binaryReader.ReadString();
                    BriefDesc = binaryReader.ReadString();
                    IsCore = binaryReader.Read7BitEncodedInt32();
                    Enable = binaryReader.Read7BitEncodedInt32();
                    Level = binaryReader.Read7BitEncodedInt32();
                    AffectType = binaryReader.Read7BitEncodedInt32();
                    ClassType = binaryReader.Read7BitEncodedInt32();
                    RequireClassCount = binaryReader.Read7BitEncodedInt32();
                    SelectWeight = binaryReader.Read7BitEncodedInt32();
                    ClassLogicType = binaryReader.Read7BitEncodedInt32();
                    ParentSkill = binaryReader.ReadString();
                    Layer = binaryReader.Read7BitEncodedInt32();
                    TemplateType = binaryReader.ReadString();
                    SkillRef = binaryReader.ReadString();
                    EffectConfig = binaryReader.ReadString();
                    TemplateTypeSec = binaryReader.ReadString();
                    SkillRefSec = binaryReader.ReadString();
                    EffectConfigSec = binaryReader.ReadString();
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
