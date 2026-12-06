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
    /// 主场景表。
    /// </summary>
    public class DRMainScene : DataRowBase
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
        /// 获取章节编号。
        /// </summary>
        public string Chapter
        {
            get;
            set;
        }

        /// <summary>
        /// 获取章节ID。
        /// </summary>
        public int ChapterID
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
        /// 获取层数。
        /// </summary>
        public int Floor
        {
            get;
            set;
        }

        /// <summary>
        /// 获取组。
        /// </summary>
        public int Group
        {
            get;
            set;
        }

        /// <summary>
        /// 获取初始化时的建筑id。
        /// </summary>
        public int InitBuilding
        {
            get;
            set;
        }

        /// <summary>
        /// 获取初始化解锁状态。
        /// </summary>
        public int Unlock
        {
            get;
            set;
        }

        /// <summary>
        /// 获取层解锁状态。
        /// </summary>
        public int FloorUnlock
        {
            get;
            set;
        }

        /// <summary>
        /// 获取坐标 x，y。
        /// </summary>
        public string Position
        {
            get;
            set;
        }

        /// <summary>
        /// 获取上级地块Id。
        /// </summary>
        public int ParentId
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
        /// 获取关卡等级。
        /// </summary>
        public int UnLockPreviewItemIndex
        {
            get;
            set;
        }

        /// <summary>
        /// 获取关卡奖励。
        /// </summary>
        public string Reward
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
        /// 获取战斗场景。
        /// </summary>
        public int BattleSceneId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取奖励领取。
        /// </summary>
        public int YNreward
        {
            get;
            set;
        }

        /// <summary>
        /// 获取阶段奖励。
        /// </summary>
        public string StageReward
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
            Chapter = columnStrings[index++];
            ChapterID = int.Parse(columnStrings[index++]);
            Name = columnStrings[index++];
            Floor = int.Parse(columnStrings[index++]);
            Group = int.Parse(columnStrings[index++]);
            InitBuilding = int.Parse(columnStrings[index++]);
            Unlock = int.Parse(columnStrings[index++]);
            FloorUnlock = int.Parse(columnStrings[index++]);
            Position = columnStrings[index++];
            ParentId = int.Parse(columnStrings[index++]);
            Stage = int.Parse(columnStrings[index++]);
            UnLockPreviewItemIndex = int.Parse(columnStrings[index++]);
            Reward = columnStrings[index++];
            CombatPower = int.Parse(columnStrings[index++]);
            BattleSceneId = int.Parse(columnStrings[index++]);
            YNreward = int.Parse(columnStrings[index++]);
            StageReward = columnStrings[index++];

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
                    Chapter = binaryReader.ReadString();
                    ChapterID = binaryReader.Read7BitEncodedInt32();
                    Name = binaryReader.ReadString();
                    Floor = binaryReader.Read7BitEncodedInt32();
                    Group = binaryReader.Read7BitEncodedInt32();
                    InitBuilding = binaryReader.Read7BitEncodedInt32();
                    Unlock = binaryReader.Read7BitEncodedInt32();
                    FloorUnlock = binaryReader.Read7BitEncodedInt32();
                    Position = binaryReader.ReadString();
                    ParentId = binaryReader.Read7BitEncodedInt32();
                    Stage = binaryReader.Read7BitEncodedInt32();
                    UnLockPreviewItemIndex = binaryReader.Read7BitEncodedInt32();
                    Reward = binaryReader.ReadString();
                    CombatPower = binaryReader.Read7BitEncodedInt32();
                    BattleSceneId = binaryReader.Read7BitEncodedInt32();
                    YNreward = binaryReader.Read7BitEncodedInt32();
                    StageReward = binaryReader.ReadString();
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
