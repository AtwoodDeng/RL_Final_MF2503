// ============================================================================
// FrameSyncBattle 表现层最小垫片（Probe v1）
// 用途：替代 Core 反向引用的 Unity 层类型（视图单例、驱动器、事件基类、
//       EditorJD 测试数据、UI 层掉落展示结构）。
// 这些引用在正式拆分时应当"下移/接口化"（见验证报告 §发现），
// 探针阶段用空实现证明"逻辑层可独立闭合"。
// ============================================================================

using System.Collections.Generic;
using Game.Hotfix;
using UnityEngine;

namespace FrameSyncBattle
{
    // ------------------------------------------------- 视图单例（Core 仅 DebugGUI 路径使用）
    public class FsBattleUnity
    {
        public static FsBattleUnity Instance { get; set; }

        public bool debugLogicUnit;
        public bool debugLogicUnitSkill;
        public bool debugLogicUnitBuff;
        public bool debugLogicUnitState;
        public bool debugLogicUnitProperty;
        public bool debugMissile;
        public bool debugFx;
        public int debugGUIFontSize = 14;
        public Camera GameCamera => null;
    }

    // ------------------------------------------------- 战斗驱动器（Unity 层 FsBattleGame 的空壳）
    public class FsBattleGame : FsBattleLogic
    {
        public virtual FsEntityViewStub GetViewByLogic(FsEntityLogic logic) => null;
    }

    // 实体视图空壳（仅 DebugGUI 读取当前动画名）
    public class FsEntityViewStub
    {
        public virtual string GetCurrentAnimation() => string.Empty;
    }

    // ------------------------------------------------- 结构化战斗日志（真实实现落 Unity 层 UI 面板；headless 落到 FsDebug/Console）
    public static class FsBattleLogUnity
    {
        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("P10_BATTLE_LOG")]
        public static void Log(FsBattleLogic battle, string content, BattleLogType type = BattleLogType.Skill)
        {
            FsBattleLog.Log(battle, content, type);
        }
    }

    // ------------------------------------------------- 表现层事件基类
    public class FsBattleGameEvent
    {
        public FsBattleGame Battle { get; set; }
        public virtual void Fire() { }
    }

    // ------------------------------------------------- 掉落展示（源自 Unity/BattleUI/BattleCommonUI.cs:3260）
}

