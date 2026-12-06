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
    /// 建筑表。
    /// </summary>
    public class DRBuilding : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取建筑编号[主键Id]。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取建筑名称。
        /// </summary>
        public string Name
        {
            get;
            set;
        }

        /// <summary>
        /// 获取建筑类型。
        /// </summary>
        public int Type
        {
            get;
            set;
        }

        /// <summary>
        /// 获取等级。
        /// </summary>
        public int Lv
        {
            get;
            set;
        }

        /// <summary>
        /// 获取下一等级建筑Id。
        /// </summary>
        public int NextBuildingId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取升至下级消耗。
        /// </summary>
        public string LvUpCost
        {
            get;
            set;
        }

        /// <summary>
        /// 获取生产资源。
        /// </summary>
        public string Produce
        {
            get;
            set;
        }

        /// <summary>
        /// 获取生产消耗。
        /// </summary>
        public string RunningCost
        {
            get;
            set;
        }

        /// <summary>
        /// 获取升级界面文本。
        /// </summary>
        public string UpLvDesc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取可放置家具数(0.2再开发)，预留字段先。
        /// </summary>
        public int PlaceBuild
        {
            get;
            set;
        }

        /// <summary>
        /// 获取建造消耗可配钻石消耗，预留付费[道具id,数量]。
        /// </summary>
        public string BuildCost
        {
            get;
            set;
        }

        /// <summary>
        /// 获取建造时间（s）。
        /// </summary>
        public int BuildTime
        {
            get;
            set;
        }

        /// <summary>
        /// 获取 建造奖励 科技点*num 暂未定义格式。
        /// </summary>
        public string BuildReward
        {
            get;
            set;
        }

        /// <summary>
        /// 获取建筑描述。
        /// </summary>
        public string Desc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取建筑弹窗图片。
        /// </summary>
        public string BuildImg
        {
            get;
            set;
        }

        /// <summary>
        /// 获取建筑热量。
        /// </summary>
        public int BuildHeat
        {
            get;
            set;
        }

        /// <summary>
        /// 获取建筑尺寸宽高。
        /// </summary>
        public string Size
        {
            get;
            set;
        }

        /// <summary>
        /// 获取建筑详情镜头配置OrthoSize#CameraZ#OffsetX。
        /// </summary>
        public string CameraView
        {
            get;
            set;
        }

        /// <summary>
        /// 获取建筑中心在屏幕纵向的位置范围 0~1，填 0 使用旧规则默认值1.0屏幕最上方0.75比较靠上0.50屏幕正中央0.25比较靠下0.0屏幕最下方。
        /// </summary>
        public float CameraViewportY
        {
            get;
            set;
        }

        /// <summary>
        /// 获取对象所在路径 AssetPathPoolParam表Id。
        /// </summary>
        public int AssetNamePathId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取模型尺寸对应的锚点组件 AssetPathPoolParam表Id。
        /// </summary>
        public int AnchorId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取角色派遣位置。
        /// </summary>
        public string RoleAssignmentLocation
        {
            get;
            set;
        }

        /// <summary>
        /// 获取升下级需求。
        /// </summary>
        public string LvUpDemand
        {
            get;
            set;
        }

        /// <summary>
        /// 获取建筑设施id（UI）。
        /// </summary>
        public string Facilities
        {
            get;
            set;
        }

        /// <summary>
        /// 获取熔炼上限值。
        /// </summary>
        public int SmeltValue
        {
            get;
            set;
        }

        /// <summary>
        /// 获取熔炼减少值。
        /// </summary>
        public int SmeltDecrease
        {
            get;
            set;
        }

        /// <summary>
        /// 获取热力值每分钟减少值。
        /// </summary>
        public int HeatDecrease
        {
            get;
            set;
        }

        /// <summary>
        /// 获取恢复体力。
        /// </summary>
        public int Restore
        {
            get;
            set;
        }

        /// <summary>
        /// 获取寝室床位。
        /// </summary>
        public int Bed
        {
            get;
            set;
        }

        /// <summary>
        /// 获取热量上限。
        /// </summary>
        public int MaxHeat
        {
            get;
            set;
        }

        /// <summary>
        /// 获取英雄派遣插槽数。
        /// </summary>
        public int HeroSlot
        {
            get;
            set;
        }

        /// <summary>
        /// 获取仓库控制的资源上限。
        /// </summary>
        public string WareHouseResMax
        {
            get;
            set;
        }

        /// <summary>
        /// 获取水箱容量。
        /// </summary>
        public int WaterResMax
        {
            get;
            set;
        }

        /// <summary>
        /// 获取减少的热量值。
        /// </summary>
        public int HeatDec
        {
            get;
            set;
        }

        /// <summary>
        /// 获取资源消耗。
        /// </summary>
        public string ResCost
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
            Name = columnStrings[index++];
            Type = int.Parse(columnStrings[index++]);
            Lv = int.Parse(columnStrings[index++]);
            NextBuildingId = int.Parse(columnStrings[index++]);
            LvUpCost = columnStrings[index++];
            Produce = columnStrings[index++];
            RunningCost = columnStrings[index++];
            UpLvDesc = columnStrings[index++];
            PlaceBuild = int.Parse(columnStrings[index++]);
            BuildCost = columnStrings[index++];
            BuildTime = int.Parse(columnStrings[index++]);
            BuildReward = columnStrings[index++];
            Desc = columnStrings[index++];
            BuildImg = columnStrings[index++];
            BuildHeat = int.Parse(columnStrings[index++]);
            Size = columnStrings[index++];
            CameraView = columnStrings[index++];
            CameraViewportY = float.Parse(columnStrings[index++]);
            AssetNamePathId = int.Parse(columnStrings[index++]);
            AnchorId = int.Parse(columnStrings[index++]);
            RoleAssignmentLocation = columnStrings[index++];
            LvUpDemand = columnStrings[index++];
            Facilities = columnStrings[index++];
            SmeltValue = int.Parse(columnStrings[index++]);
            SmeltDecrease = int.Parse(columnStrings[index++]);
            HeatDecrease = int.Parse(columnStrings[index++]);
            Restore = int.Parse(columnStrings[index++]);
            Bed = int.Parse(columnStrings[index++]);
            MaxHeat = int.Parse(columnStrings[index++]);
            HeroSlot = int.Parse(columnStrings[index++]);
            WareHouseResMax = columnStrings[index++];
            WaterResMax = int.Parse(columnStrings[index++]);
            HeatDec = int.Parse(columnStrings[index++]);
            ResCost = columnStrings[index++];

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
                    Name = binaryReader.ReadString();
                    Type = binaryReader.Read7BitEncodedInt32();
                    Lv = binaryReader.Read7BitEncodedInt32();
                    NextBuildingId = binaryReader.Read7BitEncodedInt32();
                    LvUpCost = binaryReader.ReadString();
                    Produce = binaryReader.ReadString();
                    RunningCost = binaryReader.ReadString();
                    UpLvDesc = binaryReader.ReadString();
                    PlaceBuild = binaryReader.Read7BitEncodedInt32();
                    BuildCost = binaryReader.ReadString();
                    BuildTime = binaryReader.Read7BitEncodedInt32();
                    BuildReward = binaryReader.ReadString();
                    Desc = binaryReader.ReadString();
                    BuildImg = binaryReader.ReadString();
                    BuildHeat = binaryReader.Read7BitEncodedInt32();
                    Size = binaryReader.ReadString();
                    CameraView = binaryReader.ReadString();
                    CameraViewportY = binaryReader.ReadSingle();
                    AssetNamePathId = binaryReader.Read7BitEncodedInt32();
                    AnchorId = binaryReader.Read7BitEncodedInt32();
                    RoleAssignmentLocation = binaryReader.ReadString();
                    LvUpDemand = binaryReader.ReadString();
                    Facilities = binaryReader.ReadString();
                    SmeltValue = binaryReader.Read7BitEncodedInt32();
                    SmeltDecrease = binaryReader.Read7BitEncodedInt32();
                    HeatDecrease = binaryReader.Read7BitEncodedInt32();
                    Restore = binaryReader.Read7BitEncodedInt32();
                    Bed = binaryReader.Read7BitEncodedInt32();
                    MaxHeat = binaryReader.Read7BitEncodedInt32();
                    HeroSlot = binaryReader.Read7BitEncodedInt32();
                    WareHouseResMax = binaryReader.ReadString();
                    WaterResMax = binaryReader.Read7BitEncodedInt32();
                    HeatDec = binaryReader.Read7BitEncodedInt32();
                    ResCost = binaryReader.ReadString();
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
