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
    /// Buff表。
    /// </summary>
    public class DRP10BattleEventAdventure : DataRowBase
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
        /// 获取类型层级符。
        /// </summary>
        public int EventLayerId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取。
        /// </summary>
        public int EventWeight
        {
            get;
            set;
        }

        /// <summary>
        /// 获取稀有度。
        /// </summary>
        public int Rarity
        {
            get;
            set;
        }

        /// <summary>
        /// 获取遇到事件文本。
        /// </summary>
        public long EncounterDesc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取事件结算描述。
        /// </summary>
        public long ResultDesc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取事件标题。
        /// </summary>
        public long EventTitle
        {
            get;
            set;
        }

        /// <summary>
        /// 获取事件Icon。
        /// </summary>
        public string EventIcon
        {
            get;
            set;
        }

        /// <summary>
        /// 获取出现的模型。
        /// </summary>
        public string EventModel
        {
            get;
            set;
        }

        /// <summary>
        /// 获取按钮描述。
        /// </summary>
        public long EventButtonDesc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取在进行交互中，按钮显示文字。
        /// </summary>
        public long EventButtonRunning
        {
            get;
            set;
        }

        /// <summary>
        /// 获取注释用，在游戏内无实际作用。
        /// </summary>
        public string Info
        {
            get;
            set;
        }

        /// <summary>
        /// 获取图标。
        /// </summary>
        public string Icon
        {
            get;
            set;
        }

        /// <summary>
        /// 获取描述。
        /// </summary>
        public long Desc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取左侧选项文字描述。
        /// </summary>
        public long LeftTitle
        {
            get;
            set;
        }

        /// <summary>
        /// 获取右侧选项文字描述。
        /// </summary>
        public long RightTitle
        {
            get;
            set;
        }

        /// <summary>
        /// 获取左侧效果描述。
        /// </summary>
        public long LeftDesc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取左侧效果。
        /// </summary>
        public string LeftConfig
        {
            get;
            set;
        }

        /// <summary>
        /// 获取左侧负面效果描述是否显示。
        /// </summary>
        public int LeftSH
        {
            get;
            set;
        }

        /// <summary>
        /// 获取左侧负面效果描述。
        /// </summary>
        public long LeftNegDesc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取左侧负面效果。
        /// </summary>
        public string LeftNegConfig
        {
            get;
            set;
        }

        /// <summary>
        /// 获取右侧正面效果描述。
        /// </summary>
        public long RightPosDesc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取右侧正面效果。
        /// </summary>
        public string RightPosConfig
        {
            get;
            set;
        }

        /// <summary>
        /// 获取右侧负面效果描述是否显示。
        /// </summary>
        public int RightSH
        {
            get;
            set;
        }

        /// <summary>
        /// 获取右侧负面效果描述。
        /// </summary>
        public long RightNegDesc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取右侧负面效果。
        /// </summary>
        public string RightNegConfig
        {
            get;
            set;
        }

        /// <summary>
        /// 获取事件作用域：0=不控制 1=主线 2=大世界地图。
        /// </summary>
        public int EventScope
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
            EventLayerId = int.Parse(columnStrings[index++]);
            EventWeight = int.Parse(columnStrings[index++]);
            Rarity = int.Parse(columnStrings[index++]);
            EncounterDesc = long.Parse(columnStrings[index++]);
            ResultDesc = long.Parse(columnStrings[index++]);
            EventTitle = long.Parse(columnStrings[index++]);
            EventIcon = columnStrings[index++];
            EventModel = columnStrings[index++];
            EventButtonDesc = long.Parse(columnStrings[index++]);
            EventButtonRunning = long.Parse(columnStrings[index++]);
            Info = columnStrings[index++];
            Icon = columnStrings[index++];
            Desc = long.Parse(columnStrings[index++]);
            LeftTitle = long.Parse(columnStrings[index++]);
            RightTitle = long.Parse(columnStrings[index++]);
            LeftDesc = long.Parse(columnStrings[index++]);
            LeftConfig = columnStrings[index++];
            LeftSH = int.Parse(columnStrings[index++]);
            LeftNegDesc = long.Parse(columnStrings[index++]);
            LeftNegConfig = columnStrings[index++];
            RightPosDesc = long.Parse(columnStrings[index++]);
            RightPosConfig = columnStrings[index++];
            RightSH = int.Parse(columnStrings[index++]);
            RightNegDesc = long.Parse(columnStrings[index++]);
            RightNegConfig = columnStrings[index++];
            EventScope = int.Parse(columnStrings[index++]);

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
                    EventLayerId = binaryReader.Read7BitEncodedInt32();
                    EventWeight = binaryReader.Read7BitEncodedInt32();
                    Rarity = binaryReader.Read7BitEncodedInt32();
                    EncounterDesc = binaryReader.Read7BitEncodedInt64();
                    ResultDesc = binaryReader.Read7BitEncodedInt64();
                    EventTitle = binaryReader.Read7BitEncodedInt64();
                    EventIcon = binaryReader.ReadString();
                    EventModel = binaryReader.ReadString();
                    EventButtonDesc = binaryReader.Read7BitEncodedInt64();
                    EventButtonRunning = binaryReader.Read7BitEncodedInt64();
                    Info = binaryReader.ReadString();
                    Icon = binaryReader.ReadString();
                    Desc = binaryReader.Read7BitEncodedInt64();
                    LeftTitle = binaryReader.Read7BitEncodedInt64();
                    RightTitle = binaryReader.Read7BitEncodedInt64();
                    LeftDesc = binaryReader.Read7BitEncodedInt64();
                    LeftConfig = binaryReader.ReadString();
                    LeftSH = binaryReader.Read7BitEncodedInt32();
                    LeftNegDesc = binaryReader.Read7BitEncodedInt64();
                    LeftNegConfig = binaryReader.ReadString();
                    RightPosDesc = binaryReader.Read7BitEncodedInt64();
                    RightPosConfig = binaryReader.ReadString();
                    RightSH = binaryReader.Read7BitEncodedInt32();
                    RightNegDesc = binaryReader.Read7BitEncodedInt64();
                    RightNegConfig = binaryReader.ReadString();
                    EventScope = binaryReader.Read7BitEncodedInt32();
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
