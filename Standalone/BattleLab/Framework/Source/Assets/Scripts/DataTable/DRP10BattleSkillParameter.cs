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
    /// 玩家角色技能。
    /// </summary>
    public class DRP10BattleSkillParameter : DataRowBase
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
        /// 获取技能组key，每个攻击/大招/被动共用一个技能。
        /// </summary>
        public string GroupKey
        {
            get;
            set;
        }

        /// <summary>
        /// 获取附加到技能Key，表示Key所指向技能被添加时，该技能也应该连带被添加。
        /// </summary>
        public string AttachToKey
        {
            get;
            set;
        }

        /// <summary>
        /// 获取英雄Id。
        /// </summary>
        public string HeroId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能名字。
        /// </summary>
        public string Name
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能描述。
        /// </summary>
        public string Desc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能描述。
        /// </summary>
        public string BriefDesc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取图标引用。
        /// </summary>
        public string Icon
        {
            get;
            set;
        }

        /// <summary>
        /// 获取冷却时间。
        /// </summary>
        public float CoolDown
        {
            get;
            set;
        }

        /// <summary>
        /// 获取回蓝。
        /// </summary>
        public int AddMp
        {
            get;
            set;
        }

        /// <summary>
        /// 获取耗蓝。
        /// </summary>
        public int CostMp
        {
            get;
            set;
        }

        /// <summary>
        /// 获取技能类型。
        /// </summary>
        public int SkillType
        {
            get;
            set;
        }

        /// <summary>
        /// 获取有关技能的特殊标记。
        /// </summary>
        public string SkillSubKey
        {
            get;
            set;
        }

        /// <summary>
        /// 获取关联的子弹Id。
        /// </summary>
        public string MissileKey
        {
            get;
            set;
        }

        /// <summary>
        /// 获取伤害配置(DMG)。
        /// </summary>
        public string DamageCfg
        {
            get;
            set;
        }

        /// <summary>
        /// 获取伤害修改器(DMO)。
        /// </summary>
        public string DamageModifierCfg
        {
            get;
            set;
        }

        /// <summary>
        /// 获取附加buff(BUF)。
        /// </summary>
        public string BuffCfg
        {
            get;
            set;
        }

        /// <summary>
        /// 获取目标选择器(TAR)。
        /// </summary>
        public string TargetSelectorCfg
        {
            get;
            set;
        }

        /// <summary>
        /// 获取关联的子弹Id。
        /// </summary>
        public string MissileKeySec
        {
            get;
            set;
        }

        /// <summary>
        /// 获取伤害配置(DMG)。
        /// </summary>
        public string DamageCfgSec
        {
            get;
            set;
        }

        /// <summary>
        /// 获取伤害修改器(DMO)。
        /// </summary>
        public string DamageModifierCfgSec
        {
            get;
            set;
        }

        /// <summary>
        /// 获取附加buff(BUF)。
        /// </summary>
        public string BuffCfgSec
        {
            get;
            set;
        }

        /// <summary>
        /// 获取目标选择器(TAR)。
        /// </summary>
        public string TargetSelectorCfgSec
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发器条件配置。
        /// </summary>
        public string TriggerConditionConfig
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发计数器配置。
        /// </summary>
        public string TriggerRule
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发器结果模板。
        /// </summary>
        public string ActionTemplate
        {
            get;
            set;
        }

        /// <summary>
        /// 获取触发效果效果配置。
        /// </summary>
        public string ActionEffectConfig
        {
            get;
            set;
        }

        /// <summary>
        /// 获取效果目标选择器。
        /// </summary>
        public string ActionTargetSelector
        {
            get;
            set;
        }

        /// <summary>
        /// 获取被动技能计数器增加策略。
        /// </summary>
        public string PassiveskillCounterAdd
        {
            get;
            set;
        }

        /// <summary>
        /// 获取被动技能计数器减少策略。
        /// </summary>
        public string PassiveskillCounterSubstract
        {
            get;
            set;
        }

        /// <summary>
        /// 获取被动技能计数器消费策略。
        /// </summary>
        public string PassiveskillCounterConsume
        {
            get;
            set;
        }

        /// <summary>
        /// 获取每个目标发射的子弹数量(空/0=1,上限20,主/次弹共用)。
        /// </summary>
        public string MissileCount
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
            GroupKey = columnStrings[index++];
            AttachToKey = columnStrings[index++];
            HeroId = columnStrings[index++];
            Name = columnStrings[index++];
            Desc = columnStrings[index++];
            BriefDesc = columnStrings[index++];
            Icon = columnStrings[index++];
            CoolDown = float.Parse(columnStrings[index++]);
            AddMp = int.Parse(columnStrings[index++]);
            CostMp = int.Parse(columnStrings[index++]);
            SkillType = int.Parse(columnStrings[index++]);
            SkillSubKey = columnStrings[index++];
            MissileKey = columnStrings[index++];
            DamageCfg = columnStrings[index++];
            DamageModifierCfg = columnStrings[index++];
            BuffCfg = columnStrings[index++];
            TargetSelectorCfg = columnStrings[index++];
            MissileKeySec = columnStrings[index++];
            DamageCfgSec = columnStrings[index++];
            DamageModifierCfgSec = columnStrings[index++];
            BuffCfgSec = columnStrings[index++];
            TargetSelectorCfgSec = columnStrings[index++];
            TriggerConditionConfig = columnStrings[index++];
            TriggerRule = columnStrings[index++];
            ActionTemplate = columnStrings[index++];
            ActionEffectConfig = columnStrings[index++];
            ActionTargetSelector = columnStrings[index++];
            PassiveskillCounterAdd = columnStrings[index++];
            PassiveskillCounterSubstract = columnStrings[index++];
            PassiveskillCounterConsume = columnStrings[index++];
            MissileCount = columnStrings[index++];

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
                    GroupKey = binaryReader.ReadString();
                    AttachToKey = binaryReader.ReadString();
                    HeroId = binaryReader.ReadString();
                    Name = binaryReader.ReadString();
                    Desc = binaryReader.ReadString();
                    BriefDesc = binaryReader.ReadString();
                    Icon = binaryReader.ReadString();
                    CoolDown = binaryReader.ReadSingle();
                    AddMp = binaryReader.Read7BitEncodedInt32();
                    CostMp = binaryReader.Read7BitEncodedInt32();
                    SkillType = binaryReader.Read7BitEncodedInt32();
                    SkillSubKey = binaryReader.ReadString();
                    MissileKey = binaryReader.ReadString();
                    DamageCfg = binaryReader.ReadString();
                    DamageModifierCfg = binaryReader.ReadString();
                    BuffCfg = binaryReader.ReadString();
                    TargetSelectorCfg = binaryReader.ReadString();
                    MissileKeySec = binaryReader.ReadString();
                    DamageCfgSec = binaryReader.ReadString();
                    DamageModifierCfgSec = binaryReader.ReadString();
                    BuffCfgSec = binaryReader.ReadString();
                    TargetSelectorCfgSec = binaryReader.ReadString();
                    TriggerConditionConfig = binaryReader.ReadString();
                    TriggerRule = binaryReader.ReadString();
                    ActionTemplate = binaryReader.ReadString();
                    ActionEffectConfig = binaryReader.ReadString();
                    ActionTargetSelector = binaryReader.ReadString();
                    PassiveskillCounterAdd = binaryReader.ReadString();
                    PassiveskillCounterSubstract = binaryReader.ReadString();
                    PassiveskillCounterConsume = binaryReader.ReadString();
                    MissileCount = binaryReader.ReadString();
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
