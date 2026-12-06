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
    /// 技能表。
    /// </summary>
    public class DRP10BattleSkill : DataRowBase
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
        /// 获取Skill Key。
        /// </summary>
        public string Key
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能的GroupKey。
        /// </summary>
        public string GroupKey
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能名字。
        /// </summary>
        public string Name
        {
            get;
            set;
        }

        /// <summary>
        /// 获取发动效果时创建特效在施法者本体位置。
        /// </summary>
        public string CastSourceFxAtEffect
        {
            get;
            set;
        }

        /// <summary>
        /// 获取特效挂载的骨骼名。
        /// </summary>
        public string CastSourceFxBoneRef
        {
            get;
            set;
        }

        /// <summary>
        /// 获取初始效果偏移X。
        /// </summary>
        public float CastSourceOffsetX
        {
            get;
            set;
        }

        /// <summary>
        /// 获取初始效果偏移Y。
        /// </summary>
        public float CastSourceOffsetY
        {
            get;
            set;
        }

        /// <summary>
        /// 获取是否指向目标。
        /// </summary>
        public int CastType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取发动效果时创建特效在世界位置。
        /// </summary>
        public string CastFxAtWorld
        {
            get;
            set;
        }

        /// <summary>
        /// 获取世界坐标特效初始偏移X（按我方视角填写：+X=朝敌方方向；敌方施法时引擎自动镜像X）。
        /// </summary>
        public float CastWorldOffsetX
        {
            get;
            set;
        }

        /// <summary>
        /// 获取世界坐标特效初始偏移Y（不随阵营镜像）。
        /// </summary>
        public float CastWorldOffsetY
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能释放动画。
        /// </summary>
        public string StartAnimation
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能效果延迟。
        /// </summary>
        public float EffectDelayTime
        {
            get;
            set;
        }

        /// <summary>
        /// 获取效果开始状态节点。
        /// </summary>
        public string StartEffectNodes
        {
            get;
            set;
        }

        /// <summary>
        /// 获取效果释放状态节点。
        /// </summary>
        public string AffectingNodes
        {
            get;
            set;
        }

        /// <summary>
        /// 获取效果结束状态节点。
        /// </summary>
        public string EndEffectNodes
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
            GroupKey = columnStrings[index++];
            Name = columnStrings[index++];
            CastSourceFxAtEffect = columnStrings[index++];
            CastSourceFxBoneRef = columnStrings[index++];
            CastSourceOffsetX = float.Parse(columnStrings[index++]);
            CastSourceOffsetY = float.Parse(columnStrings[index++]);
            CastType = int.Parse(columnStrings[index++]);
            CastFxAtWorld = columnStrings[index++];
            CastWorldOffsetX = float.Parse(columnStrings[index++]);
            CastWorldOffsetY = float.Parse(columnStrings[index++]);
            StartAnimation = columnStrings[index++];
            EffectDelayTime = float.Parse(columnStrings[index++]);
            StartEffectNodes = columnStrings[index++];
            AffectingNodes = columnStrings[index++];
            EndEffectNodes = columnStrings[index++];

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
                    GroupKey = binaryReader.ReadString();
                    Name = binaryReader.ReadString();
                    CastSourceFxAtEffect = binaryReader.ReadString();
                    CastSourceFxBoneRef = binaryReader.ReadString();
                    CastSourceOffsetX = binaryReader.ReadSingle();
                    CastSourceOffsetY = binaryReader.ReadSingle();
                    CastType = binaryReader.Read7BitEncodedInt32();
                    CastFxAtWorld = binaryReader.ReadString();
                    CastWorldOffsetX = binaryReader.ReadSingle();
                    CastWorldOffsetY = binaryReader.ReadSingle();
                    StartAnimation = binaryReader.ReadString();
                    EffectDelayTime = binaryReader.ReadSingle();
                    StartEffectNodes = binaryReader.ReadString();
                    AffectingNodes = binaryReader.ReadString();
                    EndEffectNodes = binaryReader.ReadString();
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
