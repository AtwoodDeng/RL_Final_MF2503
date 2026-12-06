using System;

namespace FrameSyncBattle
{
    /// <summary>
    /// FsBuffCastInfo (Buff层级) 可修改的字段枚举
    /// </summary>
    public enum FsBuffModifierType
    {
        None = 0,
        AddCastPct = 22,
        AddLayerIncreaseOverall = 23,
        AddLastTime = 26,
        AddTriggerCount = 28,
        AddEffectAccurate = 11,
        AddEffectDefPct = 12,
        AddMaxLayerCount = 30,
        AddBuffCnt = 37,
    }

    /// <summary>
    /// Buff层级修改器 — 作用于 FsBuffCastInfo 的 Extra* 字段
    /// </summary>
    public struct FsBuffModifier
    {
        public static string ALL = "ALL";
        public string buffKey;
        public FsBuffModifierType modifierType;
        public ParameterCalculationType calculateType;
        public FsBattleUnityParamType paramType;
        public int valueA;
        public int valueB;

         public bool IsNull()
        {
            return string.IsNullOrEmpty(buffKey) || modifierType == FsBuffModifierType.None;
        }

        public bool IsMatchKey(string key)
        {
            return buffKey == key || FsBuffModifier.ALL.Equals(buffKey);
        }


        public void Reset()
        {
            buffKey = "";
            modifierType = FsBuffModifierType.None;
            calculateType = ParameterCalculationType.UseA;
            paramType = FsBattleUnityParamType.Zero;
            valueA = 0;
            valueB = 0;
        }

        public static FsBuffModifier Parse(string config)
        {
            var data = new FsBuffModifier();
            data.Reset();
            if (!string.IsNullOrEmpty(config))
            {
                var parts = P10ConfigUtils.Split2ConfigProperty(config);
                if (parts.Length == 2)
                {
                    data.buffKey = parts[0];
                    data.modifierType = (FsBuffModifierType)int.Parse(parts[1]);
                    data.calculateType = ParameterCalculationType.UseA;
                    data.paramType = FsBattleUnityParamType.Zero;
                    data.valueA = int.Parse(parts[2]);
                    data.valueB = 0;
                }
                else if (parts.Length == 6)
                {
                    data.buffKey = parts[0];
                    data.modifierType = (FsBuffModifierType)int.Parse(parts[1]);
                    data.calculateType = (ParameterCalculationType)int.Parse(parts[2]);
                    data.paramType = (FsBattleUnityParamType)int.Parse(parts[3]);
                    data.valueA = int.Parse(parts[4]);
                    data.valueB = int.Parse(parts[5]);
                }
                else
                {
                    FsDebug.LogError($"FsBuffModifier Config Error: {config}, Length must be 2 or 6");
                }
            }
            return data;
        }

        public override string ToString()
        {
            return $"[BMO]{buffKey}#{(int)modifierType}#{(int)calculateType}#{(int)paramType}#{valueA}#{valueB}";
        }
    }

    /// <summary>
    /// Buff层级修改器配置 — 包含 FsBuffModifier 数组
    /// </summary>
    public struct FsBuffModifierConfig
    {
        public FsBuffModifier[] buffModifiers;

        public bool IsNull()
        {
            return buffModifiers == null || buffModifiers.Length == 0;
        }

        static public FsBuffModifierConfig ParseToBuffModifierConfig(string config)
        {
            FsBuffModifierConfig data = new();
            {
                var configData = P10ConfigUtils.P10ParseConfig(config, P10ConfigUtils.P10BuffModifyConfigTag);
                if (configData == null || configData.Length == 0)
                {
                    FsDebug.LogError($"FsBuffModifierConfig Parse Error: {config}");
                    return data;
                }

                data.buffModifiers = new FsBuffModifier[configData.Length];
                for (int i = 0; i < configData.Length; i++)
                {
                    data.buffModifiers[i] = FsBuffModifier.Parse(configData[i]);
                }
            }
            return data;
        }

        public override string ToString()
        {
            return string.Join("|", buffModifiers);
        }
    }

    /// <summary>
    /// FsBuffSingleCasterInfo (SingleBuff层级) 修改器配置 — 包含 FsSingleBuffModifier 数组
    /// 使用 [SBM] 标签
    /// </summary>
    public struct FsSingleBuffModifierConfig
    {
        public FsSingleBuffModifier[] singleBuffModifiers;

        public bool IsNull()
        {
            return singleBuffModifiers == null || singleBuffModifiers.Length == 0;
        }

        static public FsSingleBuffModifierConfig Parse(string config)
        {
            FsSingleBuffModifierConfig data = new();
            {
                var configData = P10ConfigUtils.P10ParseConfig(config, P10ConfigUtils.P10SingleBuffModifyConfigTag);
                if (configData == null || configData.Length == 0)
                {
                    FsDebug.LogError($"FsSingleBuffModifierConfig Parse Error: {config}");
                    return data;
                }

                data.singleBuffModifiers = new FsSingleBuffModifier[configData.Length];
                for (int i = 0; i < configData.Length; i++)
                {
                    data.singleBuffModifiers[i] = FsSingleBuffModifier.Parse(configData[i]);
                }
            }
            return data;
        }

        public override string ToString()
        {
            return string.Join("|", singleBuffModifiers);
        }
    }
}
