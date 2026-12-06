using System;
using System.Diagnostics;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10 战斗流程计时器（纯旁路：不参与任何战斗计算，不改变任何战斗结果，只读战场数据）。
    ///
    /// 记录三类"流程时间"，统一以 [FlowTime] 前缀写入 BattleLog（BattleLogType.Timing）：
    /// 1) 一场战斗的总时长       —— FsBattleLogic.StartBattle → 战斗结束
    /// 2) 每个 Wave 的总时长     —— FsBattleWaveProcessorHelper.OnWaveDataChange / OnFinalWave
    /// 3) 每次"等待玩家交互"用时 —— FsBattleWave_Processor_Base.StartGameBlock / FinishGameBlock
    ///    （Stat 三选一、Buff 选择、升级选择、挖矿、契约、侦查、奇遇、掉落、NextWave 按钮、开场 UI 等
    ///      所有 FsBattleWave_WaitUIReply_State 子类都走这两个方法，因此一次埋点全覆盖）
    ///
    /// 【为什么必须用墙钟】
    /// UI 阻塞期间逻辑帧不推进：FsBattleGame.GameEngineUpdate 在 GameBlock != null 时只做表现渲染后直接 return，
    /// 直到 cmd.BlockReturn 才解阻。所以帧差恒为 0，LogicTime 也不增长，只有墙钟能测出等待时间。
    /// 逻辑帧号仍会一起打印，用于交叉验证"阻塞期间帧推进=0"。
    ///
    /// 【口径】
    /// - 总时长 / Wave 时长 / 交互用时：墙钟秒（Stopwatch）
    /// - 逻辑时长 / 逻辑帧：仅作参考（受 battlePlaySpeed 倍速影响，不含 UI 等待）
    /// - 日志不再区分"自动/手动"交互（模式字段固定输出 "-"，保留字段以兼容分析脚本）
    /// </summary>
    public static class FsBattleFlowTimer
    {
        /// <summary>日志行前缀：便于 grep，也便于编辑器工具确定性归类到「流程耗时」</summary>
        public const string LogTag = "[FlowTime]";

        private static readonly double s_TickToSecond = 1.0 / Stopwatch.Frequency;

        // ---------- 战斗级 ----------
        private static FsBattleLogic s_Battle;
        private static bool s_Active;
        private static long s_BattleStartTs;
        private static int s_BattleStartFrame;
        private static int s_WaveCount;
        private static int s_BlockCount;
        private static double s_BlockTotalSecond;

        // ---------- 波次级 ----------
        private static IWaveData s_Wave;
        /// <summary>0 = 尚未起算（第一波在 StartBattle 之前就被创建）</summary>
        private static long s_WaveStartTs;
        private static int s_WaveStartFrame;
        private static double s_WaveBlockSecond;

        // ---------- 交互级 ----------
        private static bool s_InBlock;
        private static long s_BlockStartTs;
        private static int s_BlockStartFrame;
        private static string s_BlockKey = string.Empty;
        private static string s_BlockState = string.Empty;
        #region 对外埋点接口

        /// <summary>战斗开始（FsBattleLogic.StartBattle）</summary>
        public static void OnBattleStart(FsBattleLogic battle)
        {
            if (battle == null || battle.IsReplayMode) return;

            if (!ReferenceEquals(s_Battle, battle))
                Reset(battle);

            s_Active = true;
            s_BattleStartTs = Stopwatch.GetTimestamp();
            s_BattleStartFrame = battle.FrameIndex;

            Emit(battle, $"战斗开始 | 波次数={battle.ProcessorHelper?.TotalWave ?? 0} 类型={DescribeBattleType(battle)} Fps={battle.Fps} 帧={battle.FrameIndex}");

            // 第一波（AllBegin 系统波）在 InitStartData → InitWaveAndProcessor 时就已经创建，比 StartBattle 更早，
            // 因此它的开始时刻从这里起算，保证"每波时长"覆盖到开局阶段。
            if (s_Wave != null && s_WaveStartTs == 0)
            {
                s_WaveStartTs = s_BattleStartTs;
                s_WaveStartFrame = battle.FrameIndex;
                Emit(battle, $"Wave 开始 | {DescribeWave(battle, s_Wave)} 帧={battle.FrameIndex}");
            }
        }

        /// <summary>
        /// 波次切换（FsBattleWaveProcessorHelper.OnWaveDataChange / OnFinalWave）。
        /// oldWave 为 null 表示这是第一波；newWave 为 null 表示波次链结束（最终波收尾）。
        /// </summary>
        public static void OnWaveChange(FsBattleLogic battle, IWaveData oldWave, IWaveData newWave)
        {
            if (battle == null || battle.IsReplayMode) return;

            // 战斗对象还没建立计时上下文（第一波创建时机早于 StartBattle）→ 只挂上引用，不起算
            if (!ReferenceEquals(s_Battle, battle))
            {
                Reset(battle);
                s_Active = false;
            }

            CloseWave(battle);

            s_Wave = newWave;
            s_WaveBlockSecond = 0d;

            if (newWave == null)
            {
                s_WaveStartTs = 0;
                return;
            }

            s_WaveCount++;
            s_WaveStartFrame = battle.FrameIndex;

            if (s_Active)
            {
                s_WaveStartTs = Stopwatch.GetTimestamp();
                Emit(battle, $"Wave 开始 | {DescribeWave(battle, newWave)} 帧={battle.FrameIndex}");
            }
            else
            {
                // 战斗尚未开始（InitStartData 阶段）→ 不输出，等 OnBattleStart 起算并补输出
                s_WaveStartTs = 0;
            }
        }

        /// <summary>
        /// 开始等待玩家交互（FsBattleWave_Processor_Base.StartGameBlock）。
        /// 覆盖所有弹 UI 并阻塞游戏逻辑的状态。
        /// </summary>
        public static void OnBlockStart(FsBattleLogic battle, string blockKey, string stateName)
        {
            if (battle == null || battle.IsReplayMode || !s_Active) return;
            if (s_InBlock)
            {
                // 上一次交互没有正常收尾（异常/嵌套）→ 先强制收尾，避免计时错位
                Emit(battle, $"交互等待 异常覆盖 | 上一次未收尾 key={s_BlockKey} 状态={s_BlockState} 已丢弃");
                s_InBlock = false;
            }

            s_InBlock = true;
            s_BlockStartTs = Stopwatch.GetTimestamp();
            s_BlockStartFrame = battle.FrameIndex;
            s_BlockKey = blockKey ?? string.Empty;
            s_BlockState = stateName ?? string.Empty;

            Emit(battle, $"交互等待 开始 | {DescribeWave(battle, s_Wave)} 状态={s_BlockState} key={s_BlockKey} 帧={battle.FrameIndex}");
        }

        /// <summary>
        /// 玩家响应完成 / UI 阻塞解除（FsBattleWave_Processor_Base.FinishGameBlock）。
        /// </summary>
        public static void OnBlockEnd(FsBattleLogic battle, string blockKey, int returnCode)
        {
            if (battle == null || battle.IsReplayMode) return;
            if (!s_InBlock)
            {
                if (!s_Active) return;
                Emit(battle, $"交互等待 结束(无配对开始) | key={blockKey}");
                return;
            }

            double second = Elapsed(s_BlockStartTs);
            int frameAdvanced = battle.FrameIndex - s_BlockStartFrame;

            s_InBlock = false;
            s_BlockCount++;
            s_BlockTotalSecond += second;
            s_WaveBlockSecond += second;

            Emit(battle, $"交互等待 结束 | {DescribeWave(battle, s_Wave)} 状态={s_BlockState} key={s_BlockKey} 用时={second:0.00}s 模式=- 返回码={returnCode} 帧={s_BlockStartFrame}→{battle.FrameIndex} 帧推进={frameAdvanced}");
        }

        /// <summary>
        /// 战斗结束。force=true 表示强制/中断结束（EndBattleForce），false 表示正常结算（FinalBattleEndInGame）。
        /// 两条路径都会调用，内部用 s_Active 保证只收尾一次。
        /// </summary>
        public static void OnBattleEnd(FsBattleLogic battle, int winTeam, bool force)
        {
            if (battle == null || battle.IsReplayMode) return;
            if (!s_Active) return;

            if (s_InBlock)
            {
                Emit(battle, $"交互等待 强制收尾 | {DescribeWave(battle, s_Wave)} 状态={s_BlockState} key={s_BlockKey} 用时={Elapsed(s_BlockStartTs):0.00}s（战斗在等待期间结束）");
                s_InBlock = false;
            }

            CloseWave(battle);

            double total = Elapsed(s_BattleStartTs);
            Emit(battle, $"战斗结束 | 结果={DescribeWinTeam(winTeam)} 方式={(force ? "强制/中断" : "正常")} 波次数={s_WaveCount} 交互次数={s_BlockCount} " +
                         $"总时长={total:0.00}s 逻辑时长={battle.LogicTime:0.00}s 逻辑帧={battle.FrameIndex} " +
                         $"交互等待合计={s_BlockTotalSecond:0.00}s");

            s_Active = false;
            s_Battle = null;
        }

        /// <summary>清空全部计时状态（换场/二次开战时由 OnBattleStart / OnWaveChange 自动调用）</summary>
        public static void Reset(FsBattleLogic battle)
        {
            s_Battle = battle;
            s_Active = false;
            s_BattleStartTs = 0;
            s_BattleStartFrame = 0;
            s_WaveCount = 0;
            s_BlockCount = 0;
            s_BlockTotalSecond = 0d;

            s_Wave = null;
            s_WaveStartTs = 0;
            s_WaveStartFrame = 0;
            s_WaveBlockSecond = 0d;

            s_InBlock = false;
            s_BlockStartTs = 0;
            s_BlockStartFrame = 0;
            s_BlockKey = string.Empty;
            s_BlockState = string.Empty;

        }

        #endregion

        #region 内部实现

        private static void CloseWave(FsBattleLogic battle)
        {
            if (s_Wave == null || s_WaveStartTs == 0)
            {
                s_Wave = null;
                return;
            }

            double second = Elapsed(s_WaveStartTs);
            Emit(battle, $"Wave 结束 | {DescribeWave(battle, s_Wave)} 用时={second:0.00}s 其中交互等待={s_WaveBlockSecond:0.00}s 帧={s_WaveStartFrame}→{battle.FrameIndex} 逻辑时长={battle.LogicTime:0.00}s");
            s_Wave = null;
        }

        private static void Emit(FsBattleLogic battle, string content)
        {
            FsBattleLogUnity.Log(battle, $"{LogTag} {content}", BattleLogType.Timing);
        }

        private static double Elapsed(long startTs)
        {
            return (Stopwatch.GetTimestamp() - startTs) * s_TickToSecond;
        }

        private static string DescribeWave(FsBattleLogic battle, IWaveData wave)
        {
            if (wave == null) return "无波次";

            int display = FsBattleWaveProcessorHelper.GetDisplayWaveIndex(wave);
            int total = battle?.ProcessorHelper?.TotalWave ?? 0;
            string mechanism = string.Empty;
            var p10Wave = wave as WaveData_P10BattleEvent;
            if (p10Wave != null)
                mechanism = $" 机制={p10Wave.MechanismType}";

            return $"波次={(display > 0 ? display.ToString() : "-")}/{total} 类型={wave.WaveType}{mechanism} 索引={wave.WaveIndex}";
        }

        private static string DescribeBattleType(FsBattleLogic battle)
        {
            var bigMap = battle?.StartData?.BigMapData;
            return bigMap != null ? bigMap.BattleType.ToString() : "?";
        }

        private static string DescribeWinTeam(int winTeam)
        {
            if (winTeam == FsBattleLogic.PlayerTeam) return $"玩家胜({winTeam})";
            if (winTeam == FsBattleLogic.EnemyTeam) return $"敌人胜({winTeam})";
            return $"未知/未决({winTeam})";
        }


        #endregion
    }
}
