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
    /// 爬塔表。
    /// </summary>
    public class DRTower : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取配置ID。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取下一层ID。
        /// </summary>
        public int NextFloorId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取楼层显示名。
        /// </summary>
        public string FloorName
        {
            get;
            set;
        }

        /// <summary>
        /// 获取推荐战力。
        /// </summary>
        public int CombatPower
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
        /// 获取通关奖励。
        /// </summary>
        public int ClearRewardDropId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取随机掉落奖励ID。
        /// </summary>
        public int RandomRewardDropId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取怪物掉落奖励ID。
        /// </summary>
        public int RandomRewardDropId1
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
            NextFloorId = int.Parse(columnStrings[index++]);
            FloorName = columnStrings[index++];
            CombatPower = int.Parse(columnStrings[index++]);
            StartText = long.Parse(columnStrings[index++]);
            EndText = long.Parse(columnStrings[index++]);
            BattleTime = int.Parse(columnStrings[index++]);
            Stage = int.Parse(columnStrings[index++]);
            ClearRewardDropId = int.Parse(columnStrings[index++]);
            RandomRewardDropId = int.Parse(columnStrings[index++]);
            RandomRewardDropId1 = int.Parse(columnStrings[index++]);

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
                    NextFloorId = binaryReader.Read7BitEncodedInt32();
                    FloorName = binaryReader.ReadString();
                    CombatPower = binaryReader.Read7BitEncodedInt32();
                    StartText = binaryReader.Read7BitEncodedInt64();
                    EndText = binaryReader.Read7BitEncodedInt64();
                    BattleTime = binaryReader.Read7BitEncodedInt32();
                    Stage = binaryReader.Read7BitEncodedInt32();
                    ClearRewardDropId = binaryReader.Read7BitEncodedInt32();
                    RandomRewardDropId = binaryReader.Read7BitEncodedInt32();
                    RandomRewardDropId1 = binaryReader.Read7BitEncodedInt32();
                }
            }

            GeneratePropertyArray();
            return true;
        }

        private KeyValuePair<int, int>[] m_RandomRewardDropId = null;

        public int RandomRewardDropIdCount
        {
            get
            {
                return m_RandomRewardDropId.Length;
            }
        }

        public int GetRandomRewardDropId(int id)
        {
            foreach (KeyValuePair<int, int> i in m_RandomRewardDropId)
            {
                if (i.Key == id)
                {
                    return i.Value;
                }
            }

            throw new GameFrameworkException(Utility.Text.Format("GetRandomRewardDropId with invalid id '{0}'.", id));
        }

        public int GetRandomRewardDropIdAt(int index)
        {
            if (index < 0 || index >= m_RandomRewardDropId.Length)
            {
                throw new GameFrameworkException(Utility.Text.Format("GetRandomRewardDropIdAt with invalid index '{0}'.", index));
            }

            return m_RandomRewardDropId[index].Value;
        }

        private void GeneratePropertyArray()
        {
            m_RandomRewardDropId = new KeyValuePair<int, int>[]
            {
                new KeyValuePair<int, int>(1, RandomRewardDropId1),
            };
        }
    }
}
