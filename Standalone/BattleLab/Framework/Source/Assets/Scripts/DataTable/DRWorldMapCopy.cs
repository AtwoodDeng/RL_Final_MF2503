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
    /// WorldMapCopy。
    /// </summary>
    public class DRWorldMapCopy : DataRowBase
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
        /// 获取CopyId。
        /// </summary>
        public int CopyId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取Difficulty。
        /// </summary>
        public int Difficulty
        {
            get;
            set;
        }

        /// <summary>
        /// 获取RegionId。
        /// </summary>
        public int RegionId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取ExploreUnitId。
        /// </summary>
        public int ExploreUnitId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取DisplayNo。
        /// </summary>
        public string DisplayNo
        {
            get;
            set;
        }

        /// <summary>
        /// 获取CopyDisplayType。
        /// </summary>
        public int CopyDisplayType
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
        /// 获取Type。
        /// </summary>
        public int Type
        {
            get;
            set;
        }

        /// <summary>
        /// 获取Position。
        /// </summary>
        public string Position
        {
            get;
            set;
        }

        /// <summary>
        /// 获取IconAssetId。
        /// </summary>
        public int IconAssetId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取RequiredBroadcastLevel。
        /// </summary>
        public int RequiredBroadcastLevel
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
        /// 获取EnemyPreview。
        /// </summary>
        public string EnemyPreview
        {
            get;
            set;
        }

        /// <summary>
        /// 获取CombatPower。
        /// </summary>
        public int CombatPower
        {
            get;
            set;
        }

        /// <summary>
        /// 获取PrerequisiteCopies。
        /// </summary>
        public string PrerequisiteCopies
        {
            get;
            set;
        }

        /// <summary>
        /// 获取BaseRewards。
        /// </summary>
        public string BaseRewards
        {
            get;
            set;
        }

        /// <summary>
        /// 获取FirstClearRewards。
        /// </summary>
        public string FirstClearRewards
        {
            get;
            set;
        }

        /// <summary>
        /// 获取CountsForChest。
        /// </summary>
        public int CountsForChest
        {
            get;
            set;
        }

        /// <summary>
        /// 获取CountsForExplore。
        /// </summary>
        public int CountsForExplore
        {
            get;
            set;
        }

        /// <summary>
        /// 获取RobotEnabled。
        /// </summary>
        public int RobotEnabled
        {
            get;
            set;
        }

        /// <summary>
        /// 获取RobotCycleSeconds。
        /// </summary>
        public int RobotCycleSeconds
        {
            get;
            set;
        }

        /// <summary>
        /// 获取RobotDurations。
        /// </summary>
        public string RobotDurations
        {
            get;
            set;
        }

        /// <summary>
        /// 获取RobotExtraCondition。
        /// </summary>
        public string RobotExtraCondition
        {
            get;
            set;
        }

        /// <summary>
        /// 获取RobotLockedDisplay。
        /// </summary>
        public int RobotLockedDisplay
        {
            get;
            set;
        }

        /// <summary>
        /// 获取Sort。
        /// </summary>
        public int Sort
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
        /// 获取SweepCost。
        /// </summary>
        public string SweepCost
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
            CopyId = int.Parse(columnStrings[index++]);
            Difficulty = int.Parse(columnStrings[index++]);
            RegionId = int.Parse(columnStrings[index++]);
            ExploreUnitId = int.Parse(columnStrings[index++]);
            DisplayNo = columnStrings[index++];
            CopyDisplayType = int.Parse(columnStrings[index++]);
            Name = columnStrings[index++];
            Type = int.Parse(columnStrings[index++]);
            Position = columnStrings[index++];
            IconAssetId = int.Parse(columnStrings[index++]);
            RequiredBroadcastLevel = int.Parse(columnStrings[index++]);
            Stage = int.Parse(columnStrings[index++]);
            EnemyPreview = columnStrings[index++];
            CombatPower = int.Parse(columnStrings[index++]);
            PrerequisiteCopies = columnStrings[index++];
            BaseRewards = columnStrings[index++];
            FirstClearRewards = columnStrings[index++];
            CountsForChest = int.Parse(columnStrings[index++]);
            CountsForExplore = int.Parse(columnStrings[index++]);
            RobotEnabled = int.Parse(columnStrings[index++]);
            RobotCycleSeconds = int.Parse(columnStrings[index++]);
            RobotDurations = columnStrings[index++];
            RobotExtraCondition = columnStrings[index++];
            RobotLockedDisplay = int.Parse(columnStrings[index++]);
            Sort = int.Parse(columnStrings[index++]);
            Enabled = int.Parse(columnStrings[index++]);
            SweepCost = columnStrings[index++];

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
                    CopyId = binaryReader.Read7BitEncodedInt32();
                    Difficulty = binaryReader.Read7BitEncodedInt32();
                    RegionId = binaryReader.Read7BitEncodedInt32();
                    ExploreUnitId = binaryReader.Read7BitEncodedInt32();
                    DisplayNo = binaryReader.ReadString();
                    CopyDisplayType = binaryReader.Read7BitEncodedInt32();
                    Name = binaryReader.ReadString();
                    Type = binaryReader.Read7BitEncodedInt32();
                    Position = binaryReader.ReadString();
                    IconAssetId = binaryReader.Read7BitEncodedInt32();
                    RequiredBroadcastLevel = binaryReader.Read7BitEncodedInt32();
                    Stage = binaryReader.Read7BitEncodedInt32();
                    EnemyPreview = binaryReader.ReadString();
                    CombatPower = binaryReader.Read7BitEncodedInt32();
                    PrerequisiteCopies = binaryReader.ReadString();
                    BaseRewards = binaryReader.ReadString();
                    FirstClearRewards = binaryReader.ReadString();
                    CountsForChest = binaryReader.Read7BitEncodedInt32();
                    CountsForExplore = binaryReader.Read7BitEncodedInt32();
                    RobotEnabled = binaryReader.Read7BitEncodedInt32();
                    RobotCycleSeconds = binaryReader.Read7BitEncodedInt32();
                    RobotDurations = binaryReader.ReadString();
                    RobotExtraCondition = binaryReader.ReadString();
                    RobotLockedDisplay = binaryReader.Read7BitEncodedInt32();
                    Sort = binaryReader.Read7BitEncodedInt32();
                    Enabled = binaryReader.Read7BitEncodedInt32();
                    SweepCost = binaryReader.ReadString();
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
