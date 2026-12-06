using System.Diagnostics;

namespace FrameSyncBattle
{
    /// <summary>
    /// 日志落盘/转发接口。实现方负责：类型过滤、时间戳、目录/文件、flush 策略。
    /// Core 只依赖本接口，不依赖任何 Unity 层的日志组件。
    /// </summary>
    public interface ILogSink
    {
        /// <summary>写入一行。line 已包含 "(逻辑帧) " 前缀（若有）。</summary>
        void Write(BattleLogType type, string line);

        /// <summary>刷盘（若无缓冲可为空实现）。</summary>
        void Flush();
    }

    /// <summary>
    /// 逻辑层日志门面。调用点只依赖本类；具体输出由注入的 Sink 决定。
    /// [Conditional]：未定义 UNITY_EDITOR 且未定义 P10_BATTLE_LOG 时，调用点整体被裁掉。
    /// </summary>
    public static class FsBattleLog
    {
        /// <summary>当前注入的 Sink（Unity = FsBattleLogUnity；独立包 = FsBattleLogFileSink）。</summary>
        public static ILogSink Sink { get; set; }

        public static bool HasSink => Sink != null;

        [Conditional("UNITY_EDITOR"), Conditional("P10_BATTLE_LOG")]
        public static void Log(FsBattleLogic battle, string content, BattleLogType type = BattleLogType.Skill)
        {
            var sink = Sink;
            if (sink == null)
                return;

            var cmd = battle?.GetCurrentCmd();
            sink.Write(type, cmd == null ? content : $"({cmd.LogicFrameIndex}) {content}");
        }

        [Conditional("UNITY_EDITOR"), Conditional("P10_BATTLE_LOG")]
        public static void Flush()
        {
            Sink?.Flush();
        }
    }
}