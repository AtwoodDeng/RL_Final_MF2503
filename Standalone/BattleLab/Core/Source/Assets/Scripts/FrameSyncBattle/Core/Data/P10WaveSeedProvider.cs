using System;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>波次随机种子的来源类别。仅在“自定义派生”（Harness/对拍）时用于区分；默认行为与类别无关。</summary>
    public enum P10WaveSeedKind
    {
        Enemies = 0,
        DefaultUpgrade = 1,
        UpgradeExp = 2,
        TicketBoxUpgrade = 3,
        DebugUpgrade = 4,
        AfterBattleDrop = 5,
        ClickGambleBeforeBattle = 6,
        P10Event = 7,
        StageWave = 8,
        EventGroup = 9,
    }

    /// <summary>波次种子派生上下文（仅自定义派生时使用）。</summary>
    public readonly struct P10WaveSeedContext
    {
        public readonly P10WaveSeedKind Kind;
        public readonly long MapLevelValue;
        public readonly int WaveIndex;
        public readonly int Index;
        public readonly int InnerIndex;

        public P10WaveSeedContext(P10WaveSeedKind kind, long mapLevelValue, int waveIndex, int index, int innerIndex = 0)
        {
            Kind = kind;
            MapLevelValue = mapLevelValue;
            WaveIndex = waveIndex;
            Index = index;
            InnerIndex = innerIndex;
        }
    }

    /// <summary>
    /// 波次随机种子来源（可注入）。
    /// - 默认：Custom == null → 各调用点沿用原 DateTime.Now 公式（逐位保持原行为）。
    /// - Harness/对拍：UseDeterministic(battleSeed, waveSeed) → 按 (battleSeed, waveSeed, 波次上下文) 稳定派生。
    /// 优先级：P10StageWaveBuildOptions.RandSeedProvider（显式参数）&gt; 本 Provider.Custom &gt; 默认公式。
    /// </summary>
    public static class P10WaveSeedProvider
    {
        /// <summary>自定义派生函数；null = 默认行为。</summary>
        public static Func<P10WaveSeedContext, int> Custom;

        public static bool HasCustom => Custom != null;

        /// <summary>解析一个波次种子；未注入时执行 defaultSeedFactory（即原 DateTime.Now 公式）。</summary>
        public static int Resolve(P10WaveSeedKind kind, long mapLevelValue, int waveIndex, int index,
                                  Func<int> defaultSeedFactory, int modulo = 0, int innerIndex = 0)
        {
            int seed = Custom != null
                ? Custom(new P10WaveSeedContext(kind, mapLevelValue, waveIndex, index, innerIndex))
                : (defaultSeedFactory != null ? defaultSeedFactory() : 0);
            if (modulo > 0)
                seed %= modulo;
            return seed;
        }

        /// <summary>MapLevelID 重载（Core 侧最常用）。</summary>
        public static int Resolve(P10WaveSeedKind kind, MapLevelID mapLevelId, int waveIndex, int index,
                                  Func<int> defaultSeedFactory, int modulo = 0, int innerIndex = 0)
        {
            return Resolve(kind, mapLevelId.Value, waveIndex, index, defaultSeedFactory, modulo, innerIndex);
        }

        /// <summary>Harness/对拍：开启确定性派生（同一组 seed + 波次上下文 → 同一结果）。</summary>
        public static void UseDeterministic(int battleSeed, int waveSeed = 0)
        {
            Custom = ctx => DeriveSeed(battleSeed, waveSeed, ctx);
        }

        /// <summary>恢复默认（DateTime.Now 原行为）。</summary>
        public static void Reset()
        {
            Custom = null;
        }

        /// <summary>稳定哈希派生（跨运行/跨平台一致；不使用 string.GetHashCode）。</summary>
        public static int DeriveSeed(int battleSeed, int waveSeed, in P10WaveSeedContext ctx)
        {
            unchecked
            {
                uint h = 2166136261u;
                h = Mix(h, (uint)battleSeed);
                h = Mix(h, (uint)waveSeed);
                h = Mix(h, (uint)(int)ctx.Kind);
                h = Mix(h, (uint)ctx.MapLevelValue);
                h = Mix(h, (uint)(ctx.MapLevelValue >> 32));
                h = Mix(h, (uint)ctx.WaveIndex);
                h = Mix(h, (uint)ctx.Index);
                h = Mix(h, (uint)ctx.InnerIndex);
                return (int)(h & 0x7FFFFFFF);
            }
        }

        private static uint Mix(uint h, uint v)
        {
            h ^= v;
            h *= 16777619u;
            h ^= h >> 13;
            return h;
        }
    }
}