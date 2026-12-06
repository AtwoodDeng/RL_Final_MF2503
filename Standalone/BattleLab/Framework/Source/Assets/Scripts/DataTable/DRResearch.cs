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
    /// Research。
    /// </summary>
    public class DRResearch : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取Id。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取CategoryId。
        /// </summary>
        public int CategoryId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取Name。
        /// </summary>
        public string Name
        {
            get;
            set;
        }

        /// <summary>
        /// 获取Description。
        /// </summary>
        public string Description
        {
            get;
            set;
        }

        /// <summary>
        /// 获取Icon。
        /// </summary>
        public string Icon
        {
            get;
            set;
        }

        /// <summary>
        /// 获取BranchId。
        /// </summary>
        public int BranchId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取Stage。
        /// </summary>
        public int Stage
        {
            get;
            set;
        }

        /// <summary>
        /// 获取MaxLevel。
        /// </summary>
        public int MaxLevel
        {
            get;
            set;
        }

        /// <summary>
        /// 获取Prerequisites。
        /// </summary>
        public string Prerequisites
        {
            get;
            set;
        }

        /// <summary>
        /// 获取Row。
        /// </summary>
        public int Row
        {
            get;
            set;
        }

        /// <summary>
        /// 获取Column。
        /// </summary>
        public int Column
        {
            get;
            set;
        }

        /// <summary>
        /// 获取EffectKey。
        /// </summary>
        public string EffectKey
        {
            get;
            set;
        }

        /// <summary>
        /// 获取EffectType。
        /// </summary>
        public int EffectType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取ScopeType。
        /// </summary>
        public int ScopeType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取ScopeParam。
        /// </summary>
        public string ScopeParam
        {
            get;
            set;
        }

        /// <summary>
        /// 获取PropertyIds。
        /// </summary>
        public string PropertyIds
        {
            get;
            set;
        }

        /// <summary>
        /// 获取ValueMode。
        /// </summary>
        public int ValueMode
        {
            get;
            set;
        }

        /// <summary>
        /// 获取LevelCosts。
        /// </summary>
        public string LevelCosts
        {
            get;
            set;
        }

        /// <summary>
        /// 获取EffectValues。
        /// </summary>
        public string EffectValues
        {
            get;
            set;
        }

        /// <summary>
        /// 获取Enabled。
        /// </summary>
        public int Enabled
        {
            get;
            set;
        }

        /// <summary>
        /// 获取ConfigVersion。
        /// </summary>
        public string ConfigVersion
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
            CategoryId = int.Parse(columnStrings[index++]);
            Name = columnStrings[index++];
            Description = columnStrings[index++];
            Icon = columnStrings[index++];
            BranchId = int.Parse(columnStrings[index++]);
            Stage = int.Parse(columnStrings[index++]);
            MaxLevel = int.Parse(columnStrings[index++]);
            Prerequisites = columnStrings[index++];
            Row = int.Parse(columnStrings[index++]);
            Column = int.Parse(columnStrings[index++]);
            EffectKey = columnStrings[index++];
            EffectType = int.Parse(columnStrings[index++]);
            ScopeType = int.Parse(columnStrings[index++]);
            ScopeParam = columnStrings[index++];
            PropertyIds = columnStrings[index++];
            ValueMode = int.Parse(columnStrings[index++]);
            LevelCosts = columnStrings[index++];
            EffectValues = columnStrings[index++];
            Enabled = int.Parse(columnStrings[index++]);
            ConfigVersion = columnStrings[index++];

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
                    CategoryId = binaryReader.Read7BitEncodedInt32();
                    Name = binaryReader.ReadString();
                    Description = binaryReader.ReadString();
                    Icon = binaryReader.ReadString();
                    BranchId = binaryReader.Read7BitEncodedInt32();
                    Stage = binaryReader.Read7BitEncodedInt32();
                    MaxLevel = binaryReader.Read7BitEncodedInt32();
                    Prerequisites = binaryReader.ReadString();
                    Row = binaryReader.Read7BitEncodedInt32();
                    Column = binaryReader.Read7BitEncodedInt32();
                    EffectKey = binaryReader.ReadString();
                    EffectType = binaryReader.Read7BitEncodedInt32();
                    ScopeType = binaryReader.Read7BitEncodedInt32();
                    ScopeParam = binaryReader.ReadString();
                    PropertyIds = binaryReader.ReadString();
                    ValueMode = binaryReader.Read7BitEncodedInt32();
                    LevelCosts = binaryReader.ReadString();
                    EffectValues = binaryReader.ReadString();
                    Enabled = binaryReader.Read7BitEncodedInt32();
                    ConfigVersion = binaryReader.ReadString();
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
