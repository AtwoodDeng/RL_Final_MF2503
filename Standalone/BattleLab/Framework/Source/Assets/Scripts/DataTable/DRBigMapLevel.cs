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
    /// 关卡表。
    /// </summary>
    public class DRBigMapLevel : DataRowBase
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
        /// 获取关卡ID。
        /// </summary>
        public int Stage
        {
            get;
            set;
        }

        /// <summary>
        /// 获取战斗类型。
        /// </summary>
        public int BattleType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取首关ID。
        /// </summary>
        public int HeadLevel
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
        /// 获取局内地图说明文字，Language表ID，0表示不显示。
        /// </summary>
        public long BattleDesc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取1-一次性,2-每天,3-每周。
        /// </summary>
        public int RewardObtainType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取一次性-总共可以挑战次数,每天-每天可以挑战次数,每周-每周可以挑战次数。
        /// </summary>
        public int RewardTime
        {
            get;
            set;
        }

        /// <summary>
        /// 获取英雄数量限制。
        /// </summary>
        public int HeroLimit
        {
            get;
            set;
        }

        /// <summary>
        /// 获取推荐战力；0=不显示推荐战力。
        /// </summary>
        public int CombatPower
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
            Stage = int.Parse(columnStrings[index++]);
            BattleType = int.Parse(columnStrings[index++]);
            HeadLevel = int.Parse(columnStrings[index++]);
            Name = columnStrings[index++];
            BattleDesc = long.Parse(columnStrings[index++]);
            RewardObtainType = int.Parse(columnStrings[index++]);
            RewardTime = int.Parse(columnStrings[index++]);
            HeroLimit = int.Parse(columnStrings[index++]);
            CombatPower = int.Parse(columnStrings[index++]);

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
                    Stage = binaryReader.Read7BitEncodedInt32();
                    BattleType = binaryReader.Read7BitEncodedInt32();
                    HeadLevel = binaryReader.Read7BitEncodedInt32();
                    Name = binaryReader.ReadString();
                    BattleDesc = binaryReader.Read7BitEncodedInt64();
                    RewardObtainType = binaryReader.Read7BitEncodedInt32();
                    RewardTime = binaryReader.Read7BitEncodedInt32();
                    HeroLimit = binaryReader.Read7BitEncodedInt32();
                    CombatPower = binaryReader.Read7BitEncodedInt32();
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
