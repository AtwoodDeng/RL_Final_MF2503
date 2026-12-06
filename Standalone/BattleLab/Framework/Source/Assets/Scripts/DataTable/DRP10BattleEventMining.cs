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
    public class DRP10BattleEventMining : DataRowBase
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
        /// 获取唯一引用符号。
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
        public long Desc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取事件获得内容结算描述。
        /// </summary>
        public long ResultDesc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取事件未获得内容结算描述。
        /// </summary>
        public long ResultDesc1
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
        /// 获取提示。
        /// </summary>
        public long Tips
        {
            get;
            set;
        }

        /// <summary>
        /// 获取挖掘道具奖励。
        /// </summary>
        public int MiningReward
        {
            get;
            set;
        }

        /// <summary>
        /// 获取挖掘暴击道具奖励。
        /// </summary>
        public int MiningCritReward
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
            Desc = long.Parse(columnStrings[index++]);
            ResultDesc = long.Parse(columnStrings[index++]);
            ResultDesc1 = long.Parse(columnStrings[index++]);
            EventTitle = long.Parse(columnStrings[index++]);
            EventIcon = columnStrings[index++];
            EventModel = columnStrings[index++];
            EventButtonDesc = long.Parse(columnStrings[index++]);
            EventButtonRunning = long.Parse(columnStrings[index++]);
            Info = columnStrings[index++];
            Icon = columnStrings[index++];
            Tips = long.Parse(columnStrings[index++]);
            MiningReward = int.Parse(columnStrings[index++]);
            MiningCritReward = int.Parse(columnStrings[index++]);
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
                    Desc = binaryReader.Read7BitEncodedInt64();
                    ResultDesc = binaryReader.Read7BitEncodedInt64();
                    ResultDesc1 = binaryReader.Read7BitEncodedInt64();
                    EventTitle = binaryReader.Read7BitEncodedInt64();
                    EventIcon = binaryReader.ReadString();
                    EventModel = binaryReader.ReadString();
                    EventButtonDesc = binaryReader.Read7BitEncodedInt64();
                    EventButtonRunning = binaryReader.Read7BitEncodedInt64();
                    Info = binaryReader.ReadString();
                    Icon = binaryReader.ReadString();
                    Tips = binaryReader.Read7BitEncodedInt64();
                    MiningReward = binaryReader.Read7BitEncodedInt32();
                    MiningCritReward = binaryReader.Read7BitEncodedInt32();
                    EventScope = binaryReader.Read7BitEncodedInt32();
                }
            }

            GeneratePropertyArray();
            return true;
        }

        private KeyValuePair<int, long>[] m_ResultDesc = null;

        public int ResultDescCount
        {
            get
            {
                return m_ResultDesc.Length;
            }
        }

        public long GetResultDesc(int id)
        {
            foreach (KeyValuePair<int, long> i in m_ResultDesc)
            {
                if (i.Key == id)
                {
                    return i.Value;
                }
            }

            throw new GameFrameworkException(Utility.Text.Format("GetResultDesc with invalid id '{0}'.", id));
        }

        public long GetResultDescAt(int index)
        {
            if (index < 0 || index >= m_ResultDesc.Length)
            {
                throw new GameFrameworkException(Utility.Text.Format("GetResultDescAt with invalid index '{0}'.", index));
            }

            return m_ResultDesc[index].Value;
        }

        private void GeneratePropertyArray()
        {
            m_ResultDesc = new KeyValuePair<int, long>[]
            {
                new KeyValuePair<int, long>(1, ResultDesc1),
            };
        }
    }
}
