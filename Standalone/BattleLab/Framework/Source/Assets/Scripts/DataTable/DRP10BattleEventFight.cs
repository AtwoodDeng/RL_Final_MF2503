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
    public class DRP10BattleEventFight : DataRowBase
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
        /// 获取战斗事件类型。
        /// </summary>
        public int EventFightType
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
        /// 获取游戏内遇怪提示。
        /// </summary>
        public long Desc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取结算文本。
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
        /// 获取怪物组 关联LevelMonster主键id。
        /// </summary>
        public int MonsterGroupId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取怪物等级。
        /// </summary>
        public int MonsterLevel
        {
            get;
            set;
        }

        /// <summary>
        /// 获取奖励道具。
        /// </summary>
        public string Rewards
        {
            get;
            set;
        }

        /// <summary>
        /// 获取奖励道具。
        /// </summary>
        public string BossRewards
        {
            get;
            set;
        }

        /// <summary>
        /// 获取狂暴 Buff list。
        /// </summary>
        public string BossMadBuff
        {
            get;
            set;
        }

        /// <summary>
        /// 获取经验奖励。
        /// </summary>
        public int ExpId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取生命系数：怪物最大生命 × 该值（默认1，≤0按1）。
        /// </summary>
        public float LifeCoef
        {
            get;
            set;
        }

        /// <summary>
        /// 获取进攻系数：怪物物理攻击/魔法攻击 × 该值（默认1，≤0按1）。
        /// </summary>
        public float AttackCoef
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
            EventFightType = int.Parse(columnStrings[index++]);
            EventLayerId = int.Parse(columnStrings[index++]);
            EventWeight = int.Parse(columnStrings[index++]);
            Rarity = int.Parse(columnStrings[index++]);
            Desc = long.Parse(columnStrings[index++]);
            ResultDesc = long.Parse(columnStrings[index++]);
            EventTitle = long.Parse(columnStrings[index++]);
            EventIcon = columnStrings[index++];
            EventModel = columnStrings[index++];
            EventButtonDesc = long.Parse(columnStrings[index++]);
            EventButtonRunning = long.Parse(columnStrings[index++]);
            Info = columnStrings[index++];
            MonsterGroupId = int.Parse(columnStrings[index++]);
            MonsterLevel = int.Parse(columnStrings[index++]);
            Rewards = columnStrings[index++];
            BossRewards = columnStrings[index++];
            BossMadBuff = columnStrings[index++];
            ExpId = int.Parse(columnStrings[index++]);
            LifeCoef = float.Parse(columnStrings[index++]);
            AttackCoef = float.Parse(columnStrings[index++]);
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
                    EventFightType = binaryReader.Read7BitEncodedInt32();
                    EventLayerId = binaryReader.Read7BitEncodedInt32();
                    EventWeight = binaryReader.Read7BitEncodedInt32();
                    Rarity = binaryReader.Read7BitEncodedInt32();
                    Desc = binaryReader.Read7BitEncodedInt64();
                    ResultDesc = binaryReader.Read7BitEncodedInt64();
                    EventTitle = binaryReader.Read7BitEncodedInt64();
                    EventIcon = binaryReader.ReadString();
                    EventModel = binaryReader.ReadString();
                    EventButtonDesc = binaryReader.Read7BitEncodedInt64();
                    EventButtonRunning = binaryReader.Read7BitEncodedInt64();
                    Info = binaryReader.ReadString();
                    MonsterGroupId = binaryReader.Read7BitEncodedInt32();
                    MonsterLevel = binaryReader.Read7BitEncodedInt32();
                    Rewards = binaryReader.ReadString();
                    BossRewards = binaryReader.ReadString();
                    BossMadBuff = binaryReader.ReadString();
                    ExpId = binaryReader.Read7BitEncodedInt32();
                    LifeCoef = binaryReader.ReadSingle();
                    AttackCoef = binaryReader.ReadSingle();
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
