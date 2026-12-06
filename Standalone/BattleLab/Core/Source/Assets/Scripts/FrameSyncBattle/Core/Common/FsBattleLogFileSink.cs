using System;
using System.IO;
using System.Text;

namespace FrameSyncBattle
{
    /// <summary>日志文件 Sink 的配置（由宿主填充：Unity = Inspector 字段；独立包 = battlelog.json/代码）。</summary>
    public sealed class FsBattleLogFileSinkSettings
    {
        public bool Enabled = false;
        public bool EnableSkillLog = true;
        public bool EnableBattlePhaseLog = true;
        public bool EnableTargetSelectLog = true;
        public bool EnableTimingLog = true;
        /// <summary>事件结算日志（P10EventSettleLog，行前缀 ★★★【事件结算】）。</summary>
        public bool EnableEventSettleLog = true;

        /// <summary>日志目录；空 = 当前工作目录。</summary>
        public string OutputDir;
        public string FilePrefix = "battle_log";
        public string FileTimeFormat = "yyyyMMdd_HHmmss";
        public bool FlushEachLine = true;
    }

    /// <summary>
    /// "打 log 的内容"的共享实现（纯 .NET，无 Unity 依赖）：
    /// 文件创建/头尾、[时间戳] 前缀、类型过滤、写盘/Flush/关闭。
    /// Unity 与独立包各 new 一个实例，只是 OutputDir 不同 → 输出格式与落在文件里的内容完全一致。
    /// </summary>
    public sealed class FsBattleLogFileSink : ILogSink, IDisposable
    {
        public FsBattleLogFileSinkSettings Settings { get; private set; }
        public string FilePath { get; private set; }

        private StreamWriter m_Writer;

        public FsBattleLogFileSink(FsBattleLogFileSinkSettings settings)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            Settings = settings;
            Open();
        }

        private void Open()
        {
            string dir = Settings.OutputDir;
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            string timestamp = DateTime.Now.ToString(Settings.FileTimeFormat);
            string fileName = $"{Settings.FilePrefix}_{timestamp}.txt";
            string path = string.IsNullOrEmpty(dir) ? fileName : Path.Combine(dir, fileName);

            var encoding = new UTF8Encoding(false);
            m_Writer = new StreamWriter(path, false, encoding) { NewLine = "\r\n" };
            FilePath = path;

            WriteRaw("=== Battle Log Started ===");
            WriteRaw($"Timestamp: {DateTime.Now.ToString()}");
            WriteRaw($"Log File: {FilePath}");
            WriteRaw("==========================");
        }

        public bool IsTypeEnabled(BattleLogType type)
        {
            switch (type)
            {
                case BattleLogType.Skill:        return Settings.EnableSkillLog;
                case BattleLogType.BattlePhase:  return Settings.EnableBattlePhaseLog;
                case BattleLogType.TargetSelect: return Settings.EnableTargetSelectLog;
                case BattleLogType.Timing:       return Settings.EnableTimingLog;
                case BattleLogType.EventSettle:  return Settings.EnableEventSettleLog;
                default:                         return false;
            }
        }

        public void Write(BattleLogType type, string line)
        {
            if (m_Writer == null || !Settings.Enabled)
                return;

            if (!IsTypeEnabled(type))
                return;

            WriteRaw($"[{DateTime.Now:HH:mm:ss.fff}] {line}");

            if (Settings.FlushEachLine)
                m_Writer.Flush();
        }

        public void Flush()
        {
            m_Writer?.Flush();
        }

        public void Close()
        {
            var writer = m_Writer;
            if (writer == null)
                return;

            try
            {
                WriteRaw("=== Battle Log Ended ===");
                WriteRaw($"Timestamp: {DateTime.Now.ToString()}");
                writer.Flush();
            }
            finally
            {
                m_Writer = null;
                writer.Dispose();
            }
        }

        public void Dispose()
        {
            Close();
        }

        private void WriteRaw(string message)
        {
            m_Writer?.WriteLine(message);
        }
    }
}