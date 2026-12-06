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
    public class DRSkill : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取技能id。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取技能名。
        /// </summary>
        public int Name
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能类型，1战斗2经营。
        /// </summary>
        public int Type
        {
            get;
            set;
        }

        /// <summary>
        /// 获取攻击范围。
        /// </summary>
        public int AttackRange
        {
            get;
            set;
        }

        /// <summary>
        /// 获取攻击目标 1:敌方 2:自己 3:友方  。
        /// </summary>
        public int AttackTarget
        {
            get;
            set;
        }

        /// <summary>
        /// 获取目标类型。
        /// </summary>
        public int TargetType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取目标数量。
        /// </summary>
        public int TargetNum
        {
            get;
            set;
        }

        /// <summary>
        /// 获取攻击段数。
        /// </summary>
        public int AttackSegment
        {
            get;
            set;
        }

        /// <summary>
        /// 获取攻击类型0物理，1魔法，2神圣，3其他。
        /// </summary>
        public int AttackType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取取值类型：1自身攻击，2自身血量上限，3目标当前血量，4目标血量上限，5自身防御。
        /// </summary>
        public int DamageProp
        {
            get;
            set;
        }

        /// <summary>
        /// 获取伤害系数，负数表示加血。
        /// </summary>
        public int DamageRatio
        {
            get;
            set;
        }

        /// <summary>
        /// 获取CD，秒数。
        /// </summary>
        public int CD
        {
            get;
            set;
        }

        /// <summary>
        /// 获取描述。
        /// </summary>
        public int Description
        {
            get;
            set;
        }

        /// <summary>
        /// 获取对话内容，概率#id。
        /// </summary>
        public string ChatDes
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发%。
        /// </summary>
        public int Trigger
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发器。
        /// </summary>
        public int TriggerId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取怒气增减。
        /// </summary>
        public int Anger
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
        /// 获取在事件中的背景png。
        /// </summary>
        public string RogueBg
        {
            get;
            set;
        }

        /// <summary>
        /// 获取在事件中的最大获取数量。
        /// </summary>
        public int MaxCount
        {
            get;
            set;
        }

        /// <summary>
        /// 获取生效的角色，-1表示所有。
        /// </summary>
        public string TargetHero
        {
            get;
            set;
        }

        /// <summary>
        /// 获取事件需要的前置技能id。
        /// </summary>
        public string PreSkill
        {
            get;
            set;
        }

        /// <summary>
        /// 获取经营技能，建筑类型#值（百分比）。
        /// </summary>
        public string BuildingAdd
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
            Name = int.Parse(columnStrings[index++]);
            Type = int.Parse(columnStrings[index++]);
            AttackRange = int.Parse(columnStrings[index++]);
            AttackTarget = int.Parse(columnStrings[index++]);
            TargetType = int.Parse(columnStrings[index++]);
            TargetNum = int.Parse(columnStrings[index++]);
            AttackSegment = int.Parse(columnStrings[index++]);
            AttackType = int.Parse(columnStrings[index++]);
            DamageProp = int.Parse(columnStrings[index++]);
            DamageRatio = int.Parse(columnStrings[index++]);
            CD = int.Parse(columnStrings[index++]);
            Description = int.Parse(columnStrings[index++]);
            ChatDes = columnStrings[index++];
            Trigger = int.Parse(columnStrings[index++]);
            TriggerId = int.Parse(columnStrings[index++]);
            Anger = int.Parse(columnStrings[index++]);
            Icon = columnStrings[index++];
            RogueBg = columnStrings[index++];
            MaxCount = int.Parse(columnStrings[index++]);
            TargetHero = columnStrings[index++];
            PreSkill = columnStrings[index++];
            BuildingAdd = columnStrings[index++];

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
                    Name = binaryReader.Read7BitEncodedInt32();
                    Type = binaryReader.Read7BitEncodedInt32();
                    AttackRange = binaryReader.Read7BitEncodedInt32();
                    AttackTarget = binaryReader.Read7BitEncodedInt32();
                    TargetType = binaryReader.Read7BitEncodedInt32();
                    TargetNum = binaryReader.Read7BitEncodedInt32();
                    AttackSegment = binaryReader.Read7BitEncodedInt32();
                    AttackType = binaryReader.Read7BitEncodedInt32();
                    DamageProp = binaryReader.Read7BitEncodedInt32();
                    DamageRatio = binaryReader.Read7BitEncodedInt32();
                    CD = binaryReader.Read7BitEncodedInt32();
                    Description = binaryReader.Read7BitEncodedInt32();
                    ChatDes = binaryReader.ReadString();
                    Trigger = binaryReader.Read7BitEncodedInt32();
                    TriggerId = binaryReader.Read7BitEncodedInt32();
                    Anger = binaryReader.Read7BitEncodedInt32();
                    Icon = binaryReader.ReadString();
                    RogueBg = binaryReader.ReadString();
                    MaxCount = binaryReader.Read7BitEncodedInt32();
                    TargetHero = binaryReader.ReadString();
                    PreSkill = binaryReader.ReadString();
                    BuildingAdd = binaryReader.ReadString();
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
