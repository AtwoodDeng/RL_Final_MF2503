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
    /// 单位表。
    /// </summary>
    public class DRP10BattleHeroPropertyFilter : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取UnitId。
        /// </summary>
        public string Key
        {
            get;
            set;
        }

        /// <summary>
        /// 获取展示名称。
        /// </summary>
        public string Name
        {
            get;
            set;
        }

        /// <summary>
        /// 获取注释。
        /// </summary>
        public string Description
        {
            get;
            set;
        }

        /// <summary>
        /// 获取最大生命值。
        /// </summary>
        public int MaxHp
        {
            get;
            set;
        }

        /// <summary>
        /// 获取攻击力。
        /// </summary>
        public int Attack
        {
            get;
            set;
        }

        /// <summary>
        /// 获取魔法攻击力。
        /// </summary>
        public int MagicAttack
        {
            get;
            set;
        }

        /// <summary>
        /// 获取防御。
        /// </summary>
        public int Defend
        {
            get;
            set;
        }

        /// <summary>
        /// 获取魔法防御。
        /// </summary>
        public int MagicDefend
        {
            get;
            set;
        }

        /// <summary>
        /// 获取物理增伤。
        /// </summary>
        public int PhysicsDmgPct
        {
            get;
            set;
        }

        /// <summary>
        /// 获取物理抵抗。
        /// </summary>
        public int PhysicsDefPct
        {
            get;
            set;
        }

        /// <summary>
        /// 获取魔法增伤。
        /// </summary>
        public int MagicDmgPct
        {
            get;
            set;
        }

        /// <summary>
        /// 获取魔法抵抗。
        /// </summary>
        public int MagicDefPct
        {
            get;
            set;
        }

        /// <summary>
        /// 获取全系增伤。
        /// </summary>
        public int AllDmgPct
        {
            get;
            set;
        }

        /// <summary>
        /// 获取全系抵抗。
        /// </summary>
        public int AllDefPct
        {
            get;
            set;
        }

        /// <summary>
        /// 获取攻击速度。
        /// </summary>
        public int AttackSpdPct
        {
            get;
            set;
        }

        /// <summary>
        /// 获取暴击。
        /// </summary>
        public int CriticalPct
        {
            get;
            set;
        }

        /// <summary>
        /// 获取暴击抵抗。
        /// </summary>
        public int CriticalPctDef
        {
            get;
            set;
        }

        /// <summary>
        /// 获取暴击伤害。
        /// </summary>
        public int CriticalBonusPct
        {
            get;
            set;
        }

        /// <summary>
        /// 获取命中。
        /// </summary>
        public int AccuratePct
        {
            get;
            set;
        }

        /// <summary>
        /// 获取闪避。
        /// </summary>
        public int DodgePct
        {
            get;
            set;
        }

        /// <summary>
        /// 获取治疗加成。
        /// </summary>
        public int CauseHealPct
        {
            get;
            set;
        }

        /// <summary>
        /// 获取受疗加成。
        /// </summary>
        public int GetHealPct
        {
            get;
            set;
        }

        /// <summary>
        /// 获取效果命中。
        /// </summary>
        public int EffectAccuratePct
        {
            get;
            set;
        }

        /// <summary>
        /// 获取效果抵抗。
        /// </summary>
        public int EffectDefPct
        {
            get;
            set;
        }

        /// <summary>
        /// 获取充能效率。
        /// </summary>
        public int MpRecoverRate
        {
            get;
            set;
        }

        /// <summary>
        /// 获取幸运。
        /// </summary>
        public int Lucky
        {
            get;
            set;
        }

        /// <summary>
        /// 获取经验。
        /// </summary>
        public int Experience
        {
            get;
            set;
        }

        /// <summary>
        /// 获取等级。
        /// </summary>
        public int Level
        {
            get;
            set;
        }

        /// <summary>
        /// 获取暴击流派。
        /// </summary>
        public int Crit
        {
            get;
            set;
        }

        /// <summary>
        /// 获取大招流派。
        /// </summary>
        public int Ulta
        {
            get;
            set;
        }

        /// <summary>
        /// 获取治疗辅助流派。
        /// </summary>
        public int Heal
        {
            get;
            set;
        }

        /// <summary>
        /// 获取被动流派。
        /// </summary>
        public int Pasv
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
            Name = columnStrings[index++];
            Description = columnStrings[index++];
            MaxHp = int.Parse(columnStrings[index++]);
            Attack = int.Parse(columnStrings[index++]);
            MagicAttack = int.Parse(columnStrings[index++]);
            Defend = int.Parse(columnStrings[index++]);
            MagicDefend = int.Parse(columnStrings[index++]);
            PhysicsDmgPct = int.Parse(columnStrings[index++]);
            PhysicsDefPct = int.Parse(columnStrings[index++]);
            MagicDmgPct = int.Parse(columnStrings[index++]);
            MagicDefPct = int.Parse(columnStrings[index++]);
            AllDmgPct = int.Parse(columnStrings[index++]);
            AllDefPct = int.Parse(columnStrings[index++]);
            AttackSpdPct = int.Parse(columnStrings[index++]);
            CriticalPct = int.Parse(columnStrings[index++]);
            CriticalPctDef = int.Parse(columnStrings[index++]);
            CriticalBonusPct = int.Parse(columnStrings[index++]);
            AccuratePct = int.Parse(columnStrings[index++]);
            DodgePct = int.Parse(columnStrings[index++]);
            CauseHealPct = int.Parse(columnStrings[index++]);
            GetHealPct = int.Parse(columnStrings[index++]);
            EffectAccuratePct = int.Parse(columnStrings[index++]);
            EffectDefPct = int.Parse(columnStrings[index++]);
            MpRecoverRate = int.Parse(columnStrings[index++]);
            Lucky = int.Parse(columnStrings[index++]);
            Experience = int.Parse(columnStrings[index++]);
            Level = int.Parse(columnStrings[index++]);
            Crit = int.Parse(columnStrings[index++]);
            Ulta = int.Parse(columnStrings[index++]);
            Heal = int.Parse(columnStrings[index++]);
            Pasv = int.Parse(columnStrings[index++]);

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
                    Name = binaryReader.ReadString();
                    Description = binaryReader.ReadString();
                    MaxHp = binaryReader.Read7BitEncodedInt32();
                    Attack = binaryReader.Read7BitEncodedInt32();
                    MagicAttack = binaryReader.Read7BitEncodedInt32();
                    Defend = binaryReader.Read7BitEncodedInt32();
                    MagicDefend = binaryReader.Read7BitEncodedInt32();
                    PhysicsDmgPct = binaryReader.Read7BitEncodedInt32();
                    PhysicsDefPct = binaryReader.Read7BitEncodedInt32();
                    MagicDmgPct = binaryReader.Read7BitEncodedInt32();
                    MagicDefPct = binaryReader.Read7BitEncodedInt32();
                    AllDmgPct = binaryReader.Read7BitEncodedInt32();
                    AllDefPct = binaryReader.Read7BitEncodedInt32();
                    AttackSpdPct = binaryReader.Read7BitEncodedInt32();
                    CriticalPct = binaryReader.Read7BitEncodedInt32();
                    CriticalPctDef = binaryReader.Read7BitEncodedInt32();
                    CriticalBonusPct = binaryReader.Read7BitEncodedInt32();
                    AccuratePct = binaryReader.Read7BitEncodedInt32();
                    DodgePct = binaryReader.Read7BitEncodedInt32();
                    CauseHealPct = binaryReader.Read7BitEncodedInt32();
                    GetHealPct = binaryReader.Read7BitEncodedInt32();
                    EffectAccuratePct = binaryReader.Read7BitEncodedInt32();
                    EffectDefPct = binaryReader.Read7BitEncodedInt32();
                    MpRecoverRate = binaryReader.Read7BitEncodedInt32();
                    Lucky = binaryReader.Read7BitEncodedInt32();
                    Experience = binaryReader.Read7BitEncodedInt32();
                    Level = binaryReader.Read7BitEncodedInt32();
                    Crit = binaryReader.Read7BitEncodedInt32();
                    Ulta = binaryReader.Read7BitEncodedInt32();
                    Heal = binaryReader.Read7BitEncodedInt32();
                    Pasv = binaryReader.Read7BitEncodedInt32();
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
