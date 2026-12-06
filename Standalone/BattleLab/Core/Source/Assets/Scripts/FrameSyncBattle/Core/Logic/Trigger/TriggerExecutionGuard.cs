using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace FrameSyncBattle
{
    /// <summary>
    /// 每场战斗独立的同步触发护栏。退出即解除实例重入限制，不替代跨帧来源链检查。
    /// </summary>
    public sealed class TriggerExecutionGuard
    {
        private readonly List<P10Trigger> active = new List<P10Trigger>(64);
        // 弱引用告警记录，不延长已注销触发器的生命周期。
        private ConditionalWeakTable<P10Trigger, WarningState> reentryWarnings =
            new ConditionalWeakTable<P10Trigger, WarningState>();
        private sealed class WarningState { }


        /// <summary>
        /// 触发器嵌套深度上限：触发 → 伤害/加 buff → 再触发 的链式深度上限，超过即阻断。
        /// 真实战斗的触发链深度通常 &lt; 10，64 与 <see cref="FsChainSnapshot"/> 的链深上限保持一致。
        /// </summary>
        public const int MaxTriggerDealDepth = 64;

        /// <summary>
        /// 单帧触发器处理次数上限（全局预算）：防止「不增加嵌套深度、但同帧反复触发」的死循环。
        /// 预算统计进入检查的次数，包括条件失败；4096 为现有兜底上限。
        /// </summary>
        public const int MaxTriggerDealPerFrame = 4096;

        /// <summary>当前触发器嵌套深度（由 P10Trigger.DealTrigger 维护）。</summary>
        public int TriggerDealDepth => active.Count;

        /// <summary>本逻辑帧已处理的触发器次数（每帧开始时重置）。</summary>
        public int TriggerDealCountInFrame { get; private set; }

        private int triggerDepthWarnedFrame = -1;
        private int triggerBudgetWarnedFrame = -1;

        /// <summary>
        /// 同一触发器允许的嵌套层数上限（去重保护）。
        /// 设计中的「触发 → 派生效果 → 再次触发同一触发器」通常只有 1~2 层；
        /// 保留少量余量（4 层）避免误伤正常连招，超过则按自递归处理阻断。
        /// </summary>
        public const int MaxSameTriggerNestedDeal = 4;

        /// <summary>
        /// 进入一次触发器处理：递归深度 / 单帧预算超限时返回 false，由 P10Trigger 直接放弃本次触发。
        /// 调用方必须成对调用 <see cref="ExitTriggerDeal"/>（P10Trigger 用 try/finally 保证）。
        /// </summary>
        public bool TryEnterTriggerDeal(FsBattleLogic battle, P10Trigger trigger)
        {
            int sameTriggerDepth = 0;
            for (int i = 0; i < active.Count; i++)
            {
                if (ReferenceEquals(active[i], trigger)) sameTriggerDepth++;
            }
            if (sameTriggerDepth >= MaxSameTriggerNestedDeal)
            {
                if (!reentryWarnings.TryGetValue(trigger, out _))
                {
                    reentryWarnings.Add(trigger, new WarningState());
                    string triggerId = !string.IsNullOrEmpty(trigger.Id) ? trigger.Id : (trigger.Skill?.Key ?? "?");
                    string message = $"[TriggerGuard] 触发器嵌套层数超限（去重保护）：trigger={triggerId} skill={trigger.Skill?.Key} nested={sameTriggerDepth} frame={battle.FrameIndex}";
                    FsDebug.LogWarning(message);
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle, message);
#endif
                }
                return false;
            }

            if (TriggerDealDepth >= MaxTriggerDealDepth)
            {
                if (triggerDepthWarnedFrame != battle.FrameIndex)
                {
                    triggerDepthWarnedFrame = battle.FrameIndex;
                    FsDebug.LogError($"[TriggerGuard] 触发器递归深度超过上限 {MaxTriggerDealDepth}，已阻断。frame={battle.FrameIndex} depth={TriggerDealDepth} trigger={trigger?.Id} skill={trigger?.Skill?.Key}");
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle, $"[TriggerGuard] 递归深度超限 {TriggerDealDepth}/{MaxTriggerDealDepth}，已阻断 trigger={trigger?.Id}");
#endif
                }
                return false;
            }

            if (TriggerDealCountInFrame >= MaxTriggerDealPerFrame)
            {
                if (triggerBudgetWarnedFrame != battle.FrameIndex)
                {
                    triggerBudgetWarnedFrame = battle.FrameIndex;
                    FsDebug.LogError($"[TriggerGuard] 单帧触发次数超过预算 {MaxTriggerDealPerFrame}，本帧剩余触发器全部阻断。frame={battle.FrameIndex} trigger={trigger?.Id}");
#if UNITY_EDITOR
                    FsBattleLogUnity.Log(battle, $"[TriggerGuard] 单帧触发预算超限 {TriggerDealCountInFrame}/{MaxTriggerDealPerFrame}，本帧剩余触发器已阻断");
#endif
                }
                return false;
            }

            active.Add(trigger);
            TriggerDealCountInFrame++;
            return true;
        }

        public void ExitTriggerDeal()
        {
            if (active.Count > 0) active.RemoveAt(active.Count - 1);
        }

        /// <summary>每个逻辑帧开始时重置帧级计数（在 GameLogicFrame 入口调用）。</summary>
        public void ResetTriggerFrameGuards()
        {
            TriggerDealCountInFrame = 0;
            // 正常情况 finally 已归零；这里兜底，避免异常路径残留导致后续帧全部被误拦。
            active.Clear();
        }

        /// <summary>整场战斗/重开时重置护栏状态。</summary>
        public void ResetTriggerGuards()
        {
            active.Clear();
            reentryWarnings = new ConditionalWeakTable<P10Trigger, WarningState>();
            TriggerDealCountInFrame = 0;
            triggerDepthWarnedFrame = -1;
            triggerBudgetWarnedFrame = -1;
        }


    }
}
