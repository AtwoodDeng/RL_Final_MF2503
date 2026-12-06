using Game.Hotfix;
using System;

namespace FrameSyncBattle
{
    /// <summary>
    /// DisplayCutService —— 大招展示「固定暂停窗」（唯一实例、唯一计时点）。
    ///
    /// 2026-12-05 收敛（见 Docs/specs/2026-12-05_大招队列与大招展示暂停_Plan.md）：
    ///  - 只服务大招（Final）：普通攻击不再开窗、不再暂停任何单位；
    ///  - 不再排队：大招待播顺序只由 FsBattleLogic.finalListRequestList 决定，本服务只持有「当前窗口」；
    ///  - 固定时长 UnitDisplayCutDurationFinal（逻辑时长），按逻辑帧计满，不读任何表现参数；
    ///  - 窗口内一律不处理插入内容：不叠加、不延长、不缩短、不做冲突恢复。
    ///    窗口期间又收到其他单位的 Final 施放，只报警（[DisplayCutConflict]），不改写窗口。
    ///
    /// 分层：本服务属于逻辑层。表现层可订阅 GE_BattlePhase_DisplayCutStart / DisplayCutEnd 做镜头，
    /// 但不得回写本服务状态；逻辑层自己不再订阅这两个事件，判据一律走 IsPausingOthers() 真值查询。
    /// </summary>
    public class DisplayCutService
    {
        private FsBattleLogic battle;
        private FsUnitLogic currentUnit;
        private float currentTimer;

        /// <summary>窗口是否存在（不区分持有者）</summary>
        public bool IsActive => currentUnit != null;
        public float CurrentTimer => currentTimer;
        public FsUnitLogic CurrentUnit => currentUnit;

        public DisplayCutService(FsBattleLogic battle)
        {
            this.battle = battle;
        }

        /// <summary>
        /// 该单位此刻是否应被本窗口暂停。窗口持有者自己不受影响。
        /// 逻辑层唯一判据，由状态机每帧查询，不依赖事件。
        /// </summary>
        public bool IsPausingOthers(FsUnitLogic unit) => currentUnit != null && currentUnit != unit;

        /// <summary>
        /// 施法事件入口（GE_AnyUnit_PreCastSkill）。只有「支持大招展示」的 Final 才开窗；
        /// 普攻与无展示单位的 Final 一律忽略。
        /// </summary>
        public void OnUnitCastSkill(FsUnitLogic source, SkillBase skill)
        {
            if ( source == null || skill == null ) return;
            if ( !skill.IsFinalSkill ) return;          // 普攻不暂停
            if ( !source.DisplayFinalSkill ) return;    // 无展示的单位不开窗

            BeginShow(source, skill);
        }

        /// <summary>开启固定窗口。只在当前无窗口时生效。</summary>
        private void BeginShow(FsUnitLogic unit, SkillBase skill)
        {
            if ( currentUnit != null )
            {
                // 单一窗口：不叠加、不延长。正常路径下大招队列保证不会走到这里。
                if ( currentUnit != unit )
                {
                    FsDebug.LogError("[DisplayCutConflict] 窗口已被 " + currentUnit.DisplayName +
                                     " 占用，" + unit.DisplayName + " 又发起 Final 施放 —— 大招队列可能已被破坏");
                }
                return;
            }

            currentUnit = unit;
            currentTimer = battle.P10DataService.GetBattleSetting().UnitDisplayCutDurationFinal;

            var evt = GameEvent.Create<GE_BattlePhase_DisplayCutStart>(battle.GetCurrentCmd());
            evt.Unit = unit;
            evt.Duration = currentTimer;
            evt.Skill = skill;
            evt.Battle = battle;

            evt.RaiseToBattle(battle);
            evt.Recycle();

#if UNITY_EDITOR
            // 诊断：窗口只应由 Final 开启，长度应为 UnitDisplayCutDurationFinal
            FsBattleLogUnity.Log(battle, $"[DisplayCutBegin] unit={unit.DisplayName} skill={skill.Key} duration={currentTimer:0.000}s frame={battle.FrameIndex}", BattleLogType.BattlePhase);
#endif
        }

        /// <summary>逻辑帧推进：按固定时长计满即收窗。</summary>
        public void Update(FsCmd cmd)
        {
            if ( currentUnit == null ) return;

            currentTimer -= battle.GetFrameDeltaTime(cmd);
            if ( currentTimer > 0f ) return;

            EndWindow(cmd);
        }

        /// <summary>强制收窗（幂等）。用于非战斗相位与软结束，避免窗口跨相位残留。</summary>
        public void ForceEnd(FsCmd cmd)
        {
            if ( currentUnit == null ) return;
            EndWindow(cmd);
        }

        private void EndWindow(FsCmd cmd)
        {
            var evt = GameEvent.Create<GE_BattlePhase_DisplayCutEnd>(cmd);
            evt.Unit = currentUnit;
            evt.Battle = battle;
            evt.RaiseToBattle(battle);
            evt.Recycle();

#if UNITY_EDITOR
            FsBattleLogUnity.Log(battle, $"[DisplayCutEnd] unit={currentUnit?.DisplayName} remaining={currentTimer:0.000}s frame={battle.FrameIndex}", BattleLogType.BattlePhase);
#endif

            currentUnit = null;
            currentTimer = 0f;
        }

        public void OnFightSoftEnd( FsBattleWave_Team team , FsCmd cmd )
        {
            ForceEnd(cmd);
        }
    }
}
