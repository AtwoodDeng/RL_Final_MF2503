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
    public class DRP10BattleMover : DataRowBase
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
        /// 获取优先级。
        /// </summary>
        public int Priority
        {
            get;
            set;
        }

        /// <summary>
        /// 获取进入时动画。
        /// </summary>
        public string EnterAnim
        {
            get;
            set;
        }

        /// <summary>
        /// 获取进入动画是否循环。
        /// </summary>
        public bool EnterLoop
        {
            get;
            set;
        }

        /// <summary>
        /// 获取退出时动画。
        /// </summary>
        public string ExitAnim
        {
            get;
            set;
        }

        /// <summary>
        /// 获取退出动画是否循环。
        /// </summary>
        public bool ExitLoop
        {
            get;
            set;
        }

        /// <summary>
        /// 获取延迟时间s。
        /// </summary>
        public float Delay
        {
            get;
            set;
        }

        /// <summary>
        /// 获取速度。
        /// </summary>
        public float Speed
        {
            get;
            set;
        }

        /// <summary>
        /// 获取最小速度。
        /// </summary>
        public float MinSpeed
        {
            get;
            set;
        }

        /// <summary>
        /// 获取最小时间。
        /// </summary>
        public float MinTime
        {
            get;
            set;
        }

        /// <summary>
        /// 获取最大时间。
        /// </summary>
        public float MaxTime
        {
            get;
            set;
        }

        /// <summary>
        /// 获取范围。
        /// </summary>
        public float Reach
        {
            get;
            set;
        }

        /// <summary>
        /// 获取是否返回。
        /// </summary>
        public bool IsBack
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
            Priority = int.Parse(columnStrings[index++]);
            EnterAnim = columnStrings[index++];
            EnterLoop = bool.Parse(columnStrings[index++]);
            ExitAnim = columnStrings[index++];
            ExitLoop = bool.Parse(columnStrings[index++]);
            Delay = float.Parse(columnStrings[index++]);
            Speed = float.Parse(columnStrings[index++]);
            MinSpeed = float.Parse(columnStrings[index++]);
            MinTime = float.Parse(columnStrings[index++]);
            MaxTime = float.Parse(columnStrings[index++]);
            Reach = float.Parse(columnStrings[index++]);
            IsBack = bool.Parse(columnStrings[index++]);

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
                    Priority = binaryReader.Read7BitEncodedInt32();
                    EnterAnim = binaryReader.ReadString();
                    EnterLoop = binaryReader.ReadBoolean();
                    ExitAnim = binaryReader.ReadString();
                    ExitLoop = binaryReader.ReadBoolean();
                    Delay = binaryReader.ReadSingle();
                    Speed = binaryReader.ReadSingle();
                    MinSpeed = binaryReader.ReadSingle();
                    MinTime = binaryReader.ReadSingle();
                    MaxTime = binaryReader.ReadSingle();
                    Reach = binaryReader.ReadSingle();
                    IsBack = binaryReader.ReadBoolean();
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
