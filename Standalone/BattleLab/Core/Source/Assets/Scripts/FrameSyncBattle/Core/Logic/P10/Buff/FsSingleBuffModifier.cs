using System;
using System.Linq;
using UnityEngine;

namespace FrameSyncBattle
{

    public enum FsSingleBuffModifierType
    {
        None = 0,

        // For Inner Modifier
        DirectModifyCastPct = 1,
        DirectModifyLayerIncrease = 3,
        DirectModifyLastTime = 5,
        DirectModifyTriggerCount =7,

        DirectChangeBuffKey = 8,

        // For Outer Modifier
        AddEffectAccurate = 11,
        AddEffectDefPct = 12,
        AddCastPct = 22,
        AddLayerIncrease = 24,
        AddLastTime = 26,
        AddTriggerCount = 28,
        AddMaxLayerCount = 30,
        AddLayerDecrease = 32,
        AddTriggerInterval = 34,
        AddValuePct = 41,



    }

    /// <summary>
    /// BuffCasterModifier  对 Buff 施放的修改器
    /// buffKey 引用的buff
    /// ModifierType 修改的类型
    /// CalculateType 计算类型 1 ：直接用A  2:X * A + B   3 : x^A + B
    /// ParamType  计算公式中的X使用的是哪个场景参数
    /// </summary>
    public struct FsSingleBuffModifier
    {
        public static string ALL = "ALL";
        public string buffKey;
        public string ExtraBuffKey;
        public FsSingleBuffModifierType ModifierType;
        public ParameterCalculationType CalculateType;

        public FsBattleUnityParamType ParamType;

        public int ValueA;

        public int ValueB;

        public bool IsNull()
        {
            return string.IsNullOrEmpty(buffKey) || ModifierType == FsSingleBuffModifierType.None;
        }

        public bool IsMatchKey( string buffKey )
        {
            return buffKey == this.buffKey || this.buffKey == FsBuffModifier.ALL;
        }

        public static FsSingleBuffModifier Default = new FsSingleBuffModifier(){
            buffKey = "",
            ExtraBuffKey = "",
            ModifierType = FsSingleBuffModifierType.None,
            CalculateType = ParameterCalculationType.None,
            ParamType = FsBattleUnityParamType.Zero,
        };

        public void Reset()
        {
            buffKey = "";
            ModifierType = FsSingleBuffModifierType.None;
            CalculateType = ParameterCalculationType.UseA;
            ParamType = FsBattleUnityParamType.Zero;
            ValueA = 0;
            ValueB = 0;
        }

        public static FsSingleBuffModifier Parse(string config)
        {
            var data = new FsSingleBuffModifier();
            data.Reset();
            if ( !string.IsNullOrEmpty(config) )
            {
                // var parts = config.Split('#');
                var parts = P10ConfigUtils.Split2ConfigProperty(config);

                if ( parts.Length == 2 )
                {
                    data.buffKey = parts[0];
                    data.ModifierType = FsSingleBuffModifierType.DirectModifyCastPct;
                    data.CalculateType = ParameterCalculationType.UseA;
                    data.ParamType = FsBattleUnityParamType.Zero;
                    data.ValueA = int.Parse(parts[1]);
                    data.ValueB = 0;
                }else if ( parts.Length == 3 )
                {
                    data.buffKey = parts[0];
                    data.ModifierType = (FsSingleBuffModifierType)int.Parse(parts[1]);
                    if ( data.ModifierType == FsSingleBuffModifierType.DirectChangeBuffKey )
                    {
                        data.ExtraBuffKey = parts[2];
                    }else {
                        data.ModifierType = FsSingleBuffModifierType.None;
                    }
                    
                    data.ParamType = FsBattleUnityParamType.Zero;
                    data.ValueA = 0;
                    data.ValueB = 0;
                }
                else
                if ( parts.Length == 4 )
                {
                    data.buffKey = parts[0];
                    data.ModifierType = (FsSingleBuffModifierType)int.Parse(parts[1]);
                    data.CalculateType = ParameterCalculationType.UseA;
                    data.ValueA = int.Parse(parts[3]);
                }
                else
                if ( parts.Length == 6 )
                {
                    data.buffKey = parts[0];
                    data.ModifierType = (FsSingleBuffModifierType)int.Parse(parts[1]);
                    data.CalculateType = (ParameterCalculationType)int.Parse(parts[2]);
                    data.ParamType = (FsBattleUnityParamType)int.Parse(parts[3]);
                    data.ValueA = int.Parse(parts[4]);
                    data.ValueB = int.Parse(parts[5]);
                } else {
                    FsDebug.LogError($"BuffCaster Config Error : {config} , Length must be 2 or 6");
                }
            }
            return data;
        }

        public override string ToString()
        {
            return $"[BMO]{buffKey}#{(int)ModifierType}#{(int)CalculateType}#{(int)ParamType}#{ValueA}#{ValueB}";
        }
    }
    

}