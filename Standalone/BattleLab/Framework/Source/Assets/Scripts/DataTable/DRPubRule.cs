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
    /// 抽卡表。
    /// </summary>
    public class DRPubRule : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取编号。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取保底组ID。
        /// </summary>
        public int PityGroup
        {
            get;
            set;
        }

        /// <summary>
        /// 获取规则版本。
        /// </summary>
        public int RuleVersion
        {
            get;
            set;
        }

        /// <summary>
        /// 获取高档概率曲线。
        /// </summary>
        public string HighCurve
        {
            get;
            set;
        }

        /// <summary>
        /// 获取中档概率曲线。
        /// </summary>
        public string MidCurve
        {
            get;
            set;
        }

        /// <summary>
        /// 获取高档奖励池。
        /// </summary>
        public int HighPool
        {
            get;
            set;
        }

        /// <summary>
        /// 获取中档奖励池。
        /// </summary>
        public int MidPool
        {
            get;
            set;
        }

        /// <summary>
        /// 获取低档奖励池。
        /// </summary>
        public int LowPool
        {
            get;
            set;
        }

        /// <summary>
        /// 获取高档UP池。
        /// </summary>
        public int HighUpPool
        {
            get;
            set;
        }

        /// <summary>
        /// 获取中档UP池。
        /// </summary>
        public int MidUpPool
        {
            get;
            set;
        }

        /// <summary>
        /// 获取高档直接UP万分率。
        /// </summary>
        public int HighUpRate
        {
            get;
            set;
        }

        /// <summary>
        /// 获取中档直接UP万分率。
        /// </summary>
        public int MidUpRate
        {
            get;
            set;
        }

        /// <summary>
        /// 获取新手抽数上限。
        /// </summary>
        public int DrawLimit
        {
            get;
            set;
        }

        /// <summary>
        /// 获取十连张数。
        /// </summary>
        public int TenTicketCount
        {
            get;
            set;
        }

        /// <summary>
        /// 获取累计自选门槛。
        /// </summary>
        public int SelectAt
        {
            get;
            set;
        }

        /// <summary>
        /// 获取累计自选池。
        /// </summary>
        public int SelectPool
        {
            get;
            set;
        }

        /// <summary>
        /// 获取高档可选候选池。
        /// </summary>
        public int ChoicePool
        {
            get;
            set;
        }

        /// <summary>
        /// 获取自选候选人数。
        /// </summary>
        public int ChoiceCount
        {
            get;
            set;
        }

        /// <summary>
        /// 获取开启UTC时间。
        /// </summary>
        public long OpensAt
        {
            get;
            set;
        }

        /// <summary>
        /// 获取结束UTC时间。
        /// </summary>
        public long ClosesAt
        {
            get;
            set;
        }

        public string RareCurve { get; set; }
        public int RarePool { get; set; }
        public int TenMinHeroCount { get; set; }
        public int TenMaxHeroCount { get; set; }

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
            PityGroup = int.Parse(columnStrings[index++]);
            RuleVersion = int.Parse(columnStrings[index++]);
            HighCurve = columnStrings[index++];
            MidCurve = columnStrings[index++];
            HighPool = int.Parse(columnStrings[index++]);
            MidPool = int.Parse(columnStrings[index++]);
            LowPool = int.Parse(columnStrings[index++]);
            HighUpPool = int.Parse(columnStrings[index++]);
            MidUpPool = int.Parse(columnStrings[index++]);
            HighUpRate = int.Parse(columnStrings[index++]);
            MidUpRate = int.Parse(columnStrings[index++]);
            DrawLimit = int.Parse(columnStrings[index++]);
            TenTicketCount = int.Parse(columnStrings[index++]);
            SelectAt = int.Parse(columnStrings[index++]);
            SelectPool = int.Parse(columnStrings[index++]);
            ChoicePool = int.Parse(columnStrings[index++]);
            ChoiceCount = int.Parse(columnStrings[index++]);
            OpensAt = long.Parse(columnStrings[index++]);
            ClosesAt = long.Parse(columnStrings[index++]);
            RareCurve = columnStrings[index++];
            RarePool = int.Parse(columnStrings[index++]);
            TenMinHeroCount = int.Parse(columnStrings[index++]);
            TenMaxHeroCount = int.Parse(columnStrings[index++]);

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
                    PityGroup = binaryReader.Read7BitEncodedInt32();
                    RuleVersion = binaryReader.Read7BitEncodedInt32();
                    HighCurve = binaryReader.ReadString();
                    MidCurve = binaryReader.ReadString();
                    HighPool = binaryReader.Read7BitEncodedInt32();
                    MidPool = binaryReader.Read7BitEncodedInt32();
                    LowPool = binaryReader.Read7BitEncodedInt32();
                    HighUpPool = binaryReader.Read7BitEncodedInt32();
                    MidUpPool = binaryReader.Read7BitEncodedInt32();
                    HighUpRate = binaryReader.Read7BitEncodedInt32();
                    MidUpRate = binaryReader.Read7BitEncodedInt32();
                    DrawLimit = binaryReader.Read7BitEncodedInt32();
                    TenTicketCount = binaryReader.Read7BitEncodedInt32();
                    SelectAt = binaryReader.Read7BitEncodedInt32();
                    SelectPool = binaryReader.Read7BitEncodedInt32();
                    ChoicePool = binaryReader.Read7BitEncodedInt32();
                    ChoiceCount = binaryReader.Read7BitEncodedInt32();
                    OpensAt = binaryReader.Read7BitEncodedInt64();
                    ClosesAt = binaryReader.Read7BitEncodedInt64();
                    RareCurve = binaryReader.ReadString();
                    RarePool = binaryReader.Read7BitEncodedInt32();
                    TenMinHeroCount = binaryReader.Read7BitEncodedInt32();
                    TenMaxHeroCount = binaryReader.Read7BitEncodedInt32();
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
