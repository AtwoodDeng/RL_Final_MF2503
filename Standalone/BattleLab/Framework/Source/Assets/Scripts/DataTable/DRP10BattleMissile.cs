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
    /// 投射物表。
    /// </summary>
    public class DRP10BattleMissile : DataRowBase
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
        /// 获取模型。
        /// </summary>
        public string AttackModel
        {
            get;
            set;
        }

        /// <summary>
        /// 获取模型缩放。
        /// </summary>
        public float AttackModelScale
        {
            get;
            set;
        }

        /// <summary>
        /// 获取飞行速度(0=立刻)。
        /// </summary>
        public float AttackFlySpeed
        {
            get;
            set;
        }

        /// <summary>
        /// 获取飞行曲率(0=直线)。
        /// </summary>
        public float AttackFlyArc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取侧旋角度。
        /// </summary>
        public float AttackFlySideSpin
        {
            get;
            set;
        }

        /// <summary>
        /// 获取发射偏移X。
        /// </summary>
        public float AttackOffsetX
        {
            get;
            set;
        }

        /// <summary>
        /// 获取发射偏移Y。
        /// </summary>
        public float AttackOffsetY
        {
            get;
            set;
        }

        /// <summary>
        /// 获取发射偏移Z。
        /// </summary>
        public float AttackOffsetZ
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
            AttackModel = columnStrings[index++];
            AttackModelScale = float.Parse(columnStrings[index++]);
            AttackFlySpeed = float.Parse(columnStrings[index++]);
            AttackFlyArc = float.Parse(columnStrings[index++]);
            AttackFlySideSpin = float.Parse(columnStrings[index++]);
            AttackOffsetX = float.Parse(columnStrings[index++]);
            AttackOffsetY = float.Parse(columnStrings[index++]);
            AttackOffsetZ = float.Parse(columnStrings[index++]);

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
                    AttackModel = binaryReader.ReadString();
                    AttackModelScale = binaryReader.ReadSingle();
                    AttackFlySpeed = binaryReader.ReadSingle();
                    AttackFlyArc = binaryReader.ReadSingle();
                    AttackFlySideSpin = binaryReader.ReadSingle();
                    AttackOffsetX = binaryReader.ReadSingle();
                    AttackOffsetY = binaryReader.ReadSingle();
                    AttackOffsetZ = binaryReader.ReadSingle();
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
