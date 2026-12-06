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
    /// 。
    /// </summary>
    public class DRGuideUI : DataRowBase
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
        /// 获取0=隐藏节点/1=上锁按钮。
        /// </summary>
        public int ControlType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取新手开始时统一隐藏的UI。
        /// </summary>
        public string HideTargets
        {
            get;
            set;
        }

        /// <summary>
        /// 获取解锁填 lock；隐藏类型留空。
        /// </summary>
        public string LockPath
        {
            get;
            set;
        }

        /// <summary>
        /// 获取0=受限制；1=初始开放。
        /// </summary>
        public int DefaultState
        {
            get;
            set;
        }

        /// <summary>
        /// 获取0=直接解锁；1=先播放解锁表现。
        /// </summary>
        public int ShowUnlockTip
        {
            get;
            set;
        }

        /// <summary>
        /// 获取解锁界面下需要显示/飞行的节点名。
        /// </summary>
        public string UnlockTipNode
        {
            get;
            set;
        }

        /// <summary>
        /// 获取功能解锁界面停留秒数。
        /// </summary>
        public float UnlockTipTime
        {
            get;
            set;
        }

        /// <summary>
        /// 获取图标/按钮飞向MainUI目标的时间。
        /// </summary>
        public float FlyTime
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
            index++;
            ControlType = int.Parse(columnStrings[index++]);
            HideTargets = columnStrings[index++];
            LockPath = columnStrings[index++];
            DefaultState = int.Parse(columnStrings[index++]);
            ShowUnlockTip = int.Parse(columnStrings[index++]);
            UnlockTipNode = columnStrings[index++];
            UnlockTipTime = float.Parse(columnStrings[index++]);
            FlyTime = float.Parse(columnStrings[index++]);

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
                    ControlType = binaryReader.Read7BitEncodedInt32();
                    HideTargets = binaryReader.ReadString();
                    LockPath = binaryReader.ReadString();
                    DefaultState = binaryReader.Read7BitEncodedInt32();
                    ShowUnlockTip = binaryReader.Read7BitEncodedInt32();
                    UnlockTipNode = binaryReader.ReadString();
                    UnlockTipTime = binaryReader.ReadSingle();
                    FlyTime = binaryReader.ReadSingle();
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
