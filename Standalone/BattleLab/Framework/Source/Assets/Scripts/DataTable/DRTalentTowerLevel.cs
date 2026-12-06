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
    /// 天赋塔关卡表。
    /// </summary>
    public class DRTalentTowerLevel : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取关卡唯一ID。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取所属区域ID。
        /// </summary>
        public int CategoryId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取关卡名称。
        /// </summary>
        public string Name
        {
            get;
            set;
        }

        /// <summary>
        /// 获取前置关卡ID。
        /// </summary>
        public int PrerequisiteLevelId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取推荐战力。
        /// </summary>
        public int RecommendPower
        {
            get;
            set;
        }

        /// <summary>
        /// 获取开场显示文本，Language表ID，0表示不显示。
        /// </summary>
        public long StartText
        {
            get;
            set;
        }

        /// <summary>
        /// 获取结束显示文本，Language表ID，0表示不显示。
        /// </summary>
        public long EndText
        {
            get;
            set;
        }

        /// <summary>
        /// 获取战斗时长。
        /// </summary>
        public int BattleTime
        {
            get;
            set;
        }

        /// <summary>
        /// 获取关卡。
        /// </summary>
        public int Stage
        {
            get;
            set;
        }

        /// <summary>
        /// 获取Drop表奖励ID。
        /// </summary>
        public int RewardsID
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
            PrerequisiteLevelId = int.Parse(columnStrings[index++]);
            RecommendPower = int.Parse(columnStrings[index++]);
            StartText = long.Parse(columnStrings[index++]);
            EndText = long.Parse(columnStrings[index++]);
            BattleTime = int.Parse(columnStrings[index++]);
            Stage = int.Parse(columnStrings[index++]);
            RewardsID = int.Parse(columnStrings[index++]);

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
                    PrerequisiteLevelId = binaryReader.Read7BitEncodedInt32();
                    RecommendPower = binaryReader.Read7BitEncodedInt32();
                    StartText = binaryReader.Read7BitEncodedInt64();
                    EndText = binaryReader.Read7BitEncodedInt64();
                    BattleTime = binaryReader.Read7BitEncodedInt32();
                    Stage = binaryReader.Read7BitEncodedInt32();
                    RewardsID = binaryReader.Read7BitEncodedInt32();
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
