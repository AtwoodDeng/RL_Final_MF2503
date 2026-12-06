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
    /// 英雄表。
    /// </summary>
    public class DRHero : DataRowBase
    {
        private long m_Id = 0;

        /// <summary>
        /// 获取id。
        /// </summary>
        public override long Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取名称。
        /// </summary>
        public string Name
        {
            get;
            set;
        }

        /// <summary>
        /// 获取品质[R SR SSR]。
        /// </summary>
        public int Qua
        {
            get;
            set;
        }

        /// <summary>
        /// 获取关联"战斗职业"id字段 战斗职业id。
        /// </summary>
        public int BattleCareerId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取阵营。
        /// </summary>
        public int Camp
        {
            get;
            set;
        }

        /// <summary>
        /// 获取普攻。
        /// </summary>
        public string Skill1
        {
            get;
            set;
        }

        /// <summary>
        /// 获取怒气。
        /// </summary>
        public string Skill2
        {
            get;
            set;
        }

        /// <summary>
        /// 获取被动。
        /// </summary>
        public string Skill3
        {
            get;
            set;
        }

        /// <summary>
        /// 获取经营。
        /// </summary>
        public string Skill4
        {
            get;
            set;
        }

        /// <summary>
        /// 获取初始星级。
        /// </summary>
        public int BaseStar
        {
            get;
            set;
        }

        /// <summary>
        /// 获取最高星级。
        /// </summary>
        public int MaxStar
        {
            get;
            set;
        }

        /// <summary>
        /// 获取人物介绍。
        /// </summary>
        public int Desc
        {
            get;
            set;
        }

        /// <summary>
        /// 获取头像。
        /// </summary>
        public string Icon_Head
        {
            get;
            set;
        }

        /// <summary>
        /// 获取立绘img。
        /// </summary>
        public string VerticalPainting
        {
            get;
            set;
        }

        /// <summary>
        /// 获取派遣界面Img。
        /// </summary>
        public string Icon_Dispatch
        {
            get;
            set;
        }

        /// <summary>
        /// 获取英雄界面列表图片Img。
        /// </summary>
        public string Icon_Horizontal
        {
            get;
            set;
        }

        /// <summary>
        /// 获取英雄界面列表长图片。
        /// </summary>
        public string Icon_Horizontal_Head
        {
            get;
            set;
        }

        /// <summary>
        /// 获取BattleLoading头像。
        /// </summary>
        public string BattleLoadingHead
        {
            get;
            set;
        }

        /// <summary>
        /// 获取局内左上角头像。
        /// </summary>
        public string Icon_BattleHead
        {
            get;
            set;
        }

        /// <summary>
        /// 获取局内技能选择头像。
        /// </summary>
        public string Icon_SkillHead
        {
            get;
            set;
        }

        /// <summary>
        /// 获取Combo事件选择UI。
        /// </summary>
        public string Icon_BattleComboSel
        {
            get;
            set;
        }

        /// <summary>
        /// 获取大招特效上img。
        /// </summary>
        public string Icon_BattleBanner_Top
        {
            get;
            set;
        }

        /// <summary>
        /// 获取大招特效底img。
        /// </summary>
        public string Icon_BattleBanner_Bottom
        {
            get;
            set;
        }

        /// <summary>
        /// 获取主题色。
        /// </summary>
        public string ThemeColorMain
        {
            get;
            set;
        }

        /// <summary>
        /// 获取副主题色。
        /// </summary>
        public string ThemeColorSub
        {
            get;
            set;
        }

        /// <summary>
        /// 获取英雄声音。
        /// </summary>
        public string HeroSound
        {
            get;
            set;
        }

        /// <summary>
        /// 获取英雄派遣声音。
        /// </summary>
        public string HeroClickBuildingSound
        {
            get;
            set;
        }

        /// <summary>
        /// 获取英雄上阵声音。
        /// </summary>
        public string HeroBattlePrepareSound
        {
            get;
            set;
        }

        /// <summary>
        /// 获取英雄放大招的声音。
        /// </summary>
        public string HeroBattleFinalSkillSound
        {
            get;
            set;
        }

        /// <summary>
        /// 获取对应AssetPathPoolParam id UI上显示。
        /// </summary>
        public int AssetUIId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取对应AssetPathPoolParam id。
        /// </summary>
        public int AssetId
        {
            get;
            set;
        }

        /// <summary>
        /// 获取基础属性。
        /// </summary>
        public string BaseProperty
        {
            get;
            set;
        }

        /// <summary>
        /// 获取成长属性。
        /// </summary>
        public string ExtraProperty
        {
            get;
            set;
        }

        /// <summary>
        /// 获取空=未评估，不虚构战力权重。
        /// </summary>
        public string ResearchPowerProfile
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
            Name = columnStrings[index++];
            Qua = int.Parse(columnStrings[index++]);
            BattleCareerId = int.Parse(columnStrings[index++]);
            Camp = int.Parse(columnStrings[index++]);
            Skill1 = columnStrings[index++];
            Skill2 = columnStrings[index++];
            Skill3 = columnStrings[index++];
            Skill4 = columnStrings[index++];
            BaseStar = int.Parse(columnStrings[index++]);
            MaxStar = int.Parse(columnStrings[index++]);
            Desc = int.Parse(columnStrings[index++]);
            Icon_Head = columnStrings[index++];
            VerticalPainting = columnStrings[index++];
            Icon_Dispatch = columnStrings[index++];
            Icon_Horizontal = columnStrings[index++];
            Icon_Horizontal_Head = columnStrings[index++];
            BattleLoadingHead = columnStrings[index++];
            Icon_BattleHead = columnStrings[index++];
            Icon_SkillHead = columnStrings[index++];
            Icon_BattleComboSel = columnStrings[index++];
            Icon_BattleBanner_Top = columnStrings[index++];
            Icon_BattleBanner_Bottom = columnStrings[index++];
            ThemeColorMain = columnStrings[index++];
            ThemeColorSub = columnStrings[index++];
            HeroSound = columnStrings[index++];
            HeroClickBuildingSound = columnStrings[index++];
            HeroBattlePrepareSound = columnStrings[index++];
            HeroBattleFinalSkillSound = columnStrings[index++];
            AssetUIId = int.Parse(columnStrings[index++]);
            AssetId = int.Parse(columnStrings[index++]);
            BaseProperty = columnStrings[index++];
            ExtraProperty = columnStrings[index++];
            ResearchPowerProfile = columnStrings[index++];
            index++;
            index++;
            index++;
            index++;
            index++;
            index++;
            index++;
            index++;
            index++;
            index++;
            index++;
            index++;
            index++;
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
                    Name = binaryReader.ReadString();
                    Qua = binaryReader.Read7BitEncodedInt32();
                    BattleCareerId = binaryReader.Read7BitEncodedInt32();
                    Camp = binaryReader.Read7BitEncodedInt32();
                    Skill1 = binaryReader.ReadString();
                    Skill2 = binaryReader.ReadString();
                    Skill3 = binaryReader.ReadString();
                    Skill4 = binaryReader.ReadString();
                    BaseStar = binaryReader.Read7BitEncodedInt32();
                    MaxStar = binaryReader.Read7BitEncodedInt32();
                    Desc = binaryReader.Read7BitEncodedInt32();
                    Icon_Head = binaryReader.ReadString();
                    VerticalPainting = binaryReader.ReadString();
                    Icon_Dispatch = binaryReader.ReadString();
                    Icon_Horizontal = binaryReader.ReadString();
                    Icon_Horizontal_Head = binaryReader.ReadString();
                    BattleLoadingHead = binaryReader.ReadString();
                    Icon_BattleHead = binaryReader.ReadString();
                    Icon_SkillHead = binaryReader.ReadString();
                    Icon_BattleComboSel = binaryReader.ReadString();
                    Icon_BattleBanner_Top = binaryReader.ReadString();
                    Icon_BattleBanner_Bottom = binaryReader.ReadString();
                    ThemeColorMain = binaryReader.ReadString();
                    ThemeColorSub = binaryReader.ReadString();
                    HeroSound = binaryReader.ReadString();
                    HeroClickBuildingSound = binaryReader.ReadString();
                    HeroBattlePrepareSound = binaryReader.ReadString();
                    HeroBattleFinalSkillSound = binaryReader.ReadString();
                    AssetUIId = binaryReader.Read7BitEncodedInt32();
                    AssetId = binaryReader.Read7BitEncodedInt32();
                    BaseProperty = binaryReader.ReadString();
                    ExtraProperty = binaryReader.ReadString();
                    ResearchPowerProfile = binaryReader.ReadString();
                }
            }

            GeneratePropertyArray();
            return true;
        }

        private KeyValuePair<int, string>[] m_Skill = null;

        public int SkillCount
        {
            get
            {
                return m_Skill.Length;
            }
        }

        public string GetSkill(int id)
        {
            foreach (KeyValuePair<int, string> i in m_Skill)
            {
                if (i.Key == id)
                {
                    return i.Value;
                }
            }

            throw new GameFrameworkException(Utility.Text.Format("GetSkill with invalid id '{0}'.", id));
        }

        public string GetSkillAt(int index)
        {
            if (index < 0 || index >= m_Skill.Length)
            {
                throw new GameFrameworkException(Utility.Text.Format("GetSkillAt with invalid index '{0}'.", index));
            }

            return m_Skill[index].Value;
        }

        private void GeneratePropertyArray()
        {
            m_Skill = new KeyValuePair<int, string>[]
            {
                new KeyValuePair<int, string>(1, Skill1),
                new KeyValuePair<int, string>(2, Skill2),
                new KeyValuePair<int, string>(3, Skill3),
                new KeyValuePair<int, string>(4, Skill4),
            };
        }
    }
}
