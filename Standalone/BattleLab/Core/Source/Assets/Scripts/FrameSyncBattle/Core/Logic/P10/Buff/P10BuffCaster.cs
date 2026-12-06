using System;
using System.Linq;
using UnityEngine;

namespace FrameSyncBattle
{

    public struct FsBuffCaster
    {
        public string buffKey;

        public FsSingleBuffModifier Modifier;

        public override string ToString()
        {
            return $"[BUF]{buffKey}:{Modifier}";
        }
        public void Reset()
        {
            buffKey = "";
            Modifier.buffKey="";
            Modifier.CalculateType=ParameterCalculationType.None;
            Modifier.ValueA = 0;
            Modifier.ValueB = 0;
        }
    }


    public enum FsBuffCasterType
    {
        None,
        RandomOne,
        All,
    }
    public struct FsBuffCasterConfig
    {
        public FsBuffCaster[] buffCasters;

        public FsBuffCasterType casterType;

        public bool IsNull()
        {
            return buffCasters == null || buffCasters.Length == 0;
        }
        
        static public FsBuffCasterConfig Parse( string config )
        {
            FsBuffCasterConfig data = new();
            if ( string.IsNullOrEmpty(config))
                return data;

            {
                string[] configData;
                
                if (P10ConfigUtils.IsConfigMatch(config,P10ConfigUtils.P10BuffCastConfigTag) )
                {
                    configData = P10ConfigUtils.P10ParseConfig(config,P10ConfigUtils.P10BuffCastConfigTag);
                    data.casterType = FsBuffCasterType.All;
                }
                else if (P10ConfigUtils.IsConfigMatch(config,P10ConfigUtils.P10BuffRandomCastConfigTag) )
                {
                    configData = P10ConfigUtils.P10ParseConfig(config,P10ConfigUtils.P10BuffRandomCastConfigTag);
                    data.casterType = FsBuffCasterType.RandomOne;
                }else {
                    FsDebug.LogError($"FsBuffCasterModifierConfig Parse Error: {config}");
                    return data;
                }

                data.buffCasters = new FsBuffCaster[configData.Length];
                for (int i = 0; i < configData.Length; i++)
                {
                    var buffCfg = configData[i];
                    var parts = P10ConfigUtils.Split2ConfigProperty(buffCfg);
                    if ( parts.Length == 1 )
                    {
                        data.buffCasters[i].buffKey = parts[0];
                        data.buffCasters[i].Modifier = FsSingleBuffModifier.Default;
                    } else {
                        data.buffCasters[i].buffKey = parts[0];
                        data.buffCasters[i].Modifier = FsSingleBuffModifier.Parse(buffCfg);
                    }
                }
            }
            return data;
        }

        public override string ToString()
        {
            return string.Join("|",buffCasters);
        }

        public void Reset()
        {
            casterType = FsBuffCasterType.None;
            buffCasters = null;
        }

    }

}