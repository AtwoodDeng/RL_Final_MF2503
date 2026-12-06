using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10 战斗事件的统一展示信息中间类。
    /// 作为 ApplyP10BattlePMO / ApplyP10BattleITM 等接口的显示参数，
    /// 避免调用方反复从 FsP10BattleEventData 子类中拆取 title/desc/icon。
    /// </summary>
    public class P10EventInfo
    {
        /// <summary>事件唯一标识（用于日志、技能 Key 等）</summary>
        public string Key;

        /// <summary>标题（对应 PMO 的 name / ITM 的 title）</summary>
        public string Title;

        /// <summary>描述</summary>
        public string Desc;

        /// <summary>图标路径（优先使用 EventIcon，否则回退到 Icon）</summary>
        public string Icon;

        /// <summary>事件专用图标</summary>
        public string EventIcon;

        /// <summary>场景模型</summary>
        public string Model;

        /// <summary>下一波按钮文本</summary>
        public string ButtonDesc;

        /// <summary>进行中按钮文本</summary>
        public string ButtonRunning;

        /// <summary>稀有度</summary>
        public BattleRarity Rarity;
    }
}
