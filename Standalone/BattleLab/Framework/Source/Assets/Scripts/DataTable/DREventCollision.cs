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
    /// 事件表。
    /// </summary>
    public class DREventCollision : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取编号[主键Id]由EventGroup表关联。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取机制类型  1:掉落（Drop） 2:选项（技能库） 3:宝箱(宝箱库) 4:属性强化(角色属性) 5:属性变化（怪物）7:新的战斗(NewBattleGroup) 7:老虎机(TigerResGroup)8:伤害(DamageGroup)。
        /// </summary>
        public int MechanismType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取事件含义。
        /// </summary>
        public string Beizhu
        {
            get;
            set;
        }

        /// <summary>
        /// 获取碰撞盒模型。
        /// </summary>
        public string CollisionPrefab
        {
            get;
            set;
        }

        /// <summary>
        /// 获取碰撞盒坐标。
        /// </summary>
        public string Position
        {
            get;
            set;
        }

        /// <summary>
        /// 获取碰撞盒大小。
        /// </summary>
        public int Scale
        {
            get;
            set;
        }

        /// <summary>
        /// 获取对话框文本，id#时机。
        /// </summary>
        public string Text
        {
            get;
            set;
        }

        /// <summary>
        /// 获取选项1#成功率#成功结果#失败结果|选项2#成功率#成功结果#失败结果。
        /// </summary>
        public string Option
        {
            get;
            set;
        }

        /// <summary>
        /// 获取新的战斗库id 对应NewBattleGroup。
        /// </summary>
        public string NewBattleGroup
        {
            get;
            set;
        }

        /// <summary>
        /// 获取伤害库id 对应DamageGroup。
        /// </summary>
        public string DamageGroup
        {
            get;
            set;
        }

        /// <summary>
        /// 获取老虎机库id 对应TigerResGroup。
        /// </summary>
        public string TigerResGroup
        {
            get;
            set;
        }

        /// <summary>
        /// 获取属性库id 对应MonsterAttrGroup。
        /// </summary>
        public string MonsterAttrGroup
        {
            get;
            set;
        }

        /// <summary>
        /// 获取属性库id 对应AttrGroup。
        /// </summary>
        public string AttrGroup
        {
            get;
            set;
        }

        /// <summary>
        /// 获取宝箱库id 对应BoxlGroup。
        /// </summary>
        public string BoxGroup
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能库id 对应SkillGroup。
        /// </summary>
        public string SkillGroup
        {
            get;
            set;
        }

        /// <summary>
        /// 获取奖励 随机池子#id  随机池子为0 则将会把所有的池子随机后结果合并。
        /// </summary>
        public string Drop
        {
            get;
            set;
        }

        /// <summary>
        /// 获取结束文本id。
        /// </summary>
        public string EndText
        {
            get;
            set;
        }

        /// <summary>
        /// 获取开始延迟。
        /// </summary>
        public int Delay
        {
            get;
            set;
        }

        /// <summary>
        /// 获取角色播放的动画。
        /// </summary>
        public int SkelAnimation
        {
            get;
            set;
        }

        /// <summary>
        /// 获取重复次数。
        /// </summary>
        public int Repeat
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
            MechanismType = int.Parse(columnStrings[index++]);
            Beizhu = columnStrings[index++];
            CollisionPrefab = columnStrings[index++];
            Position = columnStrings[index++];
            Scale = int.Parse(columnStrings[index++]);
            Text = columnStrings[index++];
            Option = columnStrings[index++];
            NewBattleGroup = columnStrings[index++];
            DamageGroup = columnStrings[index++];
            TigerResGroup = columnStrings[index++];
            MonsterAttrGroup = columnStrings[index++];
            AttrGroup = columnStrings[index++];
            BoxGroup = columnStrings[index++];
            SkillGroup = columnStrings[index++];
            Drop = columnStrings[index++];
            EndText = columnStrings[index++];
            Delay = int.Parse(columnStrings[index++]);
            SkelAnimation = int.Parse(columnStrings[index++]);
            Repeat = int.Parse(columnStrings[index++]);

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
                    MechanismType = binaryReader.Read7BitEncodedInt32();
                    Beizhu = binaryReader.ReadString();
                    CollisionPrefab = binaryReader.ReadString();
                    Position = binaryReader.ReadString();
                    Scale = binaryReader.Read7BitEncodedInt32();
                    Text = binaryReader.ReadString();
                    Option = binaryReader.ReadString();
                    NewBattleGroup = binaryReader.ReadString();
                    DamageGroup = binaryReader.ReadString();
                    TigerResGroup = binaryReader.ReadString();
                    MonsterAttrGroup = binaryReader.ReadString();
                    AttrGroup = binaryReader.ReadString();
                    BoxGroup = binaryReader.ReadString();
                    SkillGroup = binaryReader.ReadString();
                    Drop = binaryReader.ReadString();
                    EndText = binaryReader.ReadString();
                    Delay = binaryReader.Read7BitEncodedInt32();
                    SkelAnimation = binaryReader.Read7BitEncodedInt32();
                    Repeat = binaryReader.Read7BitEncodedInt32();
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
