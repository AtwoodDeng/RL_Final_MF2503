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
    public class DRP10BattleBuff : DataRowBase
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
        /// 获取buff 的Group。
        /// </summary>
        public string GroupId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取独立组。
        /// </summary>
        public string UniqueId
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
        /// 获取当buff挂载到角色身上时，显示的动画。
        /// </summary>
        public string ShowUpEffect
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
        /// 获取注释。
        /// </summary>
        public string Tips
        {
            get;
            set;
        }

        /// <summary>
        /// 获取最大层数。
        /// </summary>
        public int MaxLayer
        {
            get;
            set;
        }

        /// <summary>
        /// 获取层数叠加。
        /// </summary>
        public int LayerIncrease
        {
            get;
            set;
        }

        /// <summary>
        /// 获取层数衰减。
        /// </summary>
        public int LayerDecrease
        {
            get;
            set;
        }

        /// <summary>
        /// 获取是否有益。
        /// </summary>
        public int FlagTags
        {
            get;
            set;
        }

        /// <summary>
        /// 获取是否可清除。
        /// </summary>
        public int ClearTag
        {
            get;
            set;
        }

        /// <summary>
        /// 获取检测重复方法。
        /// </summary>
        public int CoverCheckType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取同Key冲突时主体处理。
        /// </summary>
        public int CoverType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取同Key冲突时层数处理。
        /// </summary>
        public int CountCoverType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取同Key冲突时时间处理。
        /// </summary>
        public int TimeCoverType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取释放概率。
        /// </summary>
        public int CastPct
        {
            get;
            set;
        }

        /// <summary>
        /// 获取持续类型。
        /// </summary>
        public int DurationType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取持续时间(千分之一秒)。
        /// </summary>
        public int Duration
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发类型。
        /// </summary>
        public int TriggerType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发间隔（千分之一秒)。
        /// </summary>
        public int TriggerInterval
        {
            get;
            set;
        }

        /// <summary>
        /// 获取最大触发次数。
        /// </summary>
        public int TriggerMaxCount
        {
            get;
            set;
        }

        /// <summary>
        /// 获取效果类型。
        /// </summary>
        public string EffectType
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
        /// 获取目标选择器。
        /// </summary>
        public string TargetSelector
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
            GroupId = columnStrings[index++];
            UniqueId = columnStrings[index++];
            Model = columnStrings[index++];
            ShowUpEffect = columnStrings[index++];
            Icon = columnStrings[index++];
            Name = columnStrings[index++];
            Desc = columnStrings[index++];
            Tips = columnStrings[index++];
            MaxLayer = int.Parse(columnStrings[index++]);
            LayerIncrease = int.Parse(columnStrings[index++]);
            LayerDecrease = int.Parse(columnStrings[index++]);
            FlagTags = int.Parse(columnStrings[index++]);
            ClearTag = int.Parse(columnStrings[index++]);
            CoverCheckType = int.Parse(columnStrings[index++]);
            CoverType = int.Parse(columnStrings[index++]);
            CountCoverType = int.Parse(columnStrings[index++]);
            TimeCoverType = int.Parse(columnStrings[index++]);
            CastPct = int.Parse(columnStrings[index++]);
            DurationType = int.Parse(columnStrings[index++]);
            Duration = int.Parse(columnStrings[index++]);
            TriggerType = int.Parse(columnStrings[index++]);
            TriggerInterval = int.Parse(columnStrings[index++]);
            TriggerMaxCount = int.Parse(columnStrings[index++]);
            EffectType = columnStrings[index++];
            EffectConfig = columnStrings[index++];
            TargetSelector = columnStrings[index++];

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
                    GroupId = binaryReader.ReadString();
                    UniqueId = binaryReader.ReadString();
                    Model = binaryReader.ReadString();
                    ShowUpEffect = binaryReader.ReadString();
                    Icon = binaryReader.ReadString();
                    Name = binaryReader.ReadString();
                    Desc = binaryReader.ReadString();
                    Tips = binaryReader.ReadString();
                    MaxLayer = binaryReader.Read7BitEncodedInt32();
                    LayerIncrease = binaryReader.Read7BitEncodedInt32();
                    LayerDecrease = binaryReader.Read7BitEncodedInt32();
                    FlagTags = binaryReader.Read7BitEncodedInt32();
                    ClearTag = binaryReader.Read7BitEncodedInt32();
                    CoverCheckType = binaryReader.Read7BitEncodedInt32();
                    CoverType = binaryReader.Read7BitEncodedInt32();
                    CountCoverType = binaryReader.Read7BitEncodedInt32();
                    TimeCoverType = binaryReader.Read7BitEncodedInt32();
                    CastPct = binaryReader.Read7BitEncodedInt32();
                    DurationType = binaryReader.Read7BitEncodedInt32();
                    Duration = binaryReader.Read7BitEncodedInt32();
                    TriggerType = binaryReader.Read7BitEncodedInt32();
                    TriggerInterval = binaryReader.Read7BitEncodedInt32();
                    TriggerMaxCount = binaryReader.Read7BitEncodedInt32();
                    EffectType = binaryReader.ReadString();
                    EffectConfig = binaryReader.ReadString();
                    TargetSelector = binaryReader.ReadString();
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
