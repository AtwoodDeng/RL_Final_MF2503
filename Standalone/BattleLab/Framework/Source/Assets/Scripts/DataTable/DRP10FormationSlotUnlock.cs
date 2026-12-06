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
    /// 上阵槽位解锁。
    /// </summary>
    public class DRP10FormationSlotUnlock : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取槽位 ID。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取0 初始开放　1 已通关　2 可进入。
        /// </summary>
        public int UnlockType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取主线地块 ID（初始填 0）。
        /// </summary>
        public int MainSceneId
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
            UnlockType = int.Parse(columnStrings[index++]);
            MainSceneId = int.Parse(columnStrings[index++]);
            index++;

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
                    UnlockType = binaryReader.Read7BitEncodedInt32();
                    MainSceneId = binaryReader.Read7BitEncodedInt32();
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
