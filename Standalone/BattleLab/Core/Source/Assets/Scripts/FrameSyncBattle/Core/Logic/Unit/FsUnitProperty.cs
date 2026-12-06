using System;
using System.Collections.Generic;
using Game.Hotfix;

namespace FrameSyncBattle
{

    public struct FsUnitPropertyModify
    {
        public FsUnitPropertyType Property;
        public NumericOperation OpType;
        public FsPropertyLevel Lv;
        public int Value;

        /// <summary>
        /// 是否团队资源（TeamLucky 77 / TeamExperience 80 / TeamLevel 81 / ExpGainPct 82 / TeamRefreshCount 83 /
        /// LuckyUpOptionCount 84 / LuckyUpMaxLevel 85）。
        /// 统一判定入口：团队资源走 ApplyTeamPropertyModify（GlobalDynamicService），单位属性走单位属性槽。
        /// </summary>
        public bool IsTeamProperty =>
            Property == FsUnitPropertyType.TeamLucky
            || Property == FsUnitPropertyType.TeamExperience
            || Property == FsUnitPropertyType.TeamLevel
            || Property == FsUnitPropertyType.ExpGainPct
            || Property == FsUnitPropertyType.TeamRefreshCount
            || Property == FsUnitPropertyType.LuckyUpOptionCount
            || Property == FsUnitPropertyType.LuckyUpMaxLevel;

        public static FsUnitPropertyModify Parse( string config )
        {
            FsUnitPropertyModify data = new();
            var prr = P10ConfigUtils.Split2ConfigProperty(config);
            {
                data.Property = P10Ext.GetAttrPropertyTypeFromExcelId(int.Parse(prr[0]));
                data.OpType = (NumericOperation) int.Parse(prr[1]);
                data.Value = int.Parse(prr[2]);
                data.Lv = FsPropertyLevel.Lv1;
            }
            return data;
        }

        public override string ToString()
        {
            return $"[{Property}] {OpType} {Value}";
        }
    }

    public struct FsUnitPropertyModifyConfig
    {
        public FsUnitPropertyModify[] modifiers;

        public bool IsNull()
        {
            return modifiers == null || modifiers.Length == 0;
        }

        public static FsUnitPropertyModifyConfig Parse(string config)
        {
            FsUnitPropertyModifyConfig data = new();
            var prr = P10ConfigUtils.P10ParseConfig(config, P10ConfigUtils.P10PropertyModifyConfigTag);
            data.modifiers = new FsUnitPropertyModify[prr.Length];
            for (int i = 0; i < prr.Length; i++)
            {
                data.modifiers[i] = FsUnitPropertyModify.Parse(prr[i]);
            }

            return data;
        }

        /// <summary>
        /// 解析按轮属性修改配置：[PMOR]{属性#类型#值|属性#类型#值|...}
        /// 每段为一个“属性#类型#值”修改，按轮顺序返回（每成功一轮取对应下标的一项，超出取最后一项）。
        /// </summary>
        public static FsUnitPropertyModifyConfig[] ParseRoundConfigs(string config)
        {
            var prr = P10ConfigUtils.P10ParseConfig(config, P10ConfigUtils.P10RoundPropertyModifyConfigTag);
            if (prr == null || prr.Length == 0)
                return new FsUnitPropertyModifyConfig[0];

            var result = new FsUnitPropertyModifyConfig[prr.Length];
            for (int i = 0; i < prr.Length; i++)
            {
                result[i] = new FsUnitPropertyModifyConfig
                {
                    modifiers = new[] { FsUnitPropertyModify.Parse(prr[i]) }
                };
            }
            return result;
        }

        public static FsUnitPropertyModifyConfig Clone(FsUnitPropertyModifyConfig config)
        {
            FsUnitPropertyModifyConfig data = new();
            data.modifiers = new FsUnitPropertyModify[config.modifiers.Length];
            for (int i = 0; i < config.modifiers.Length; i++)
            {
                data.modifiers[i].Property = config.modifiers[i].Property;
                data.modifiers[i].OpType = config.modifiers[i].OpType;
                data.modifiers[i].Value = config.modifiers[i].Value;
                data.modifiers[i].Lv = config.modifiers[i].Lv;
            }
            return data;
        }
        public override string ToString()
        {
            return $"[PMO]{string.Join("|" , modifiers)}";
        }
    }

    public enum FsPropertyLevel
    {
        Lv1 = 1,
        Lv2,
    }

    public delegate void OnPropertyChangeEvent(FsUnitPropertyType propertyType, int last, int value);

    public class FsUnitProperty : INumericPropertiesLimiter
    {
        //NumericProperties 用来处理单纯量级的属性比较合适，比如最大生命值，攻击力等，处理攻击间隔则比较反习惯
        protected NumericProperties Properties { get; private set; }
        protected OnPropertyChangeEvent PropertyChangeCallBack { get; private set; }

        public FsUnitProperty(OnPropertyChangeEvent onPropertyChange)
        {
            Properties = new NumericProperties(3, this, OnPropertyChange);
            PropertyChangeCallBack = onPropertyChange;
        }

        
        private void OnPropertyChange(int numericType, int last, int value)
        {
            //value 没有进行数值限制 是比较危险的原数值 对外来说，要取得经过限制的安全数值才行
            PropertyChangeCallBack?.Invoke((FsUnitPropertyType) numericType, last, value);
        }

        private void Modify(int numericType, NumericOperation op, int level, int changeValue)
        {
            //Properties管理的
            Properties.Modify(numericType, op, level, changeValue);
        }

        public void Modify(FsUnitPropertyType numericType, NumericOperation op, FsPropertyLevel level, int changeValue)
        {
            Modify((int) numericType, op, (int) level, changeValue);
        }

        public int Get(FsUnitPropertyType type)
        {
            return Properties.GetResult((int) type);
        }

        /// <summary>
        /// 获取属性的**基础值**：即 <see cref="SetPropertyBase"/> 写入的 0 级加算值，
        /// 不含任何局内 Buff / 技能 / 环境修正。
        ///
        /// 用途：UI 面板显示「当前值（±变化量）」时，变化量 = <see cref="Get"/> - GetBase。
        /// 注意：未调用过 SetPropertyBase 的属性返回 0。
        /// </summary>
        public int GetBase(FsUnitPropertyType type)
        {
            return Properties.GetBase((int) type);
        }

        public float GetAsFloat(FsUnitPropertyType type, float unit = 1000f)
        {
            return Get(type) / unit;
        }
        
        public int GetRaw(FsUnitPropertyType type)
        {
            return Properties.GetRawValue((int) type);
        }

        public void SetPropertyBase(FsUnitPropertyType type, int value)
        {
            int index = (int) type;
            Properties.SetBase(index, value);
        }

        int INumericPropertiesLimiter.Limit(int numericType, int value)
        {
            FsUnitPropertyType type = (FsUnitPropertyType) numericType;
            //一些数值取值限制
            if (type == FsUnitPropertyType.HpMax || type == FsUnitPropertyType.MpMax)
            {
                value = Math.Max(0, value);
            }

            return value;
        }
    }
}