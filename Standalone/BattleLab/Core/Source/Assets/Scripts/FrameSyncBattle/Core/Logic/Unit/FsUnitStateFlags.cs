using System;
using System.Collections.Generic;

namespace FrameSyncBattle
{

    /// <summary>
    /// 单位负面状态标记（默认全部不存在，挂载时标记为激活）
    /// </summary>
    [Flags]
    public enum FsUnitStateFlag : long
    {
        Root      = 1 << 0, // 禁足（禁止移动）
        Immobilize = 1 << 1, // 禁锢（禁止额外位移）
        Disarm    = 1 << 2, // 缴械（禁止攻击）
        /// <summary>沉默：只禁大招，不再禁普通攻击与被动（2026-12-01 控制状态解耦）</summary>
        Silence   = 1 << 3,
        Break     = 1 << 4, // 破坏（禁止被动技能触发）
        HealBlock = 1 << 5, // 禁疗（禁止被治疗）
        ArmorBlock = 1 << 6, // 禁甲（禁止获得护甲）
        Taunt     = 1 << 7, // 嘲讽（目标选择优先级标记）
        /// <summary>
        /// 眩晕：独立状态身份。只表达"被眩晕"本身，不再借用 Disarm/Root/Silence 组合表示。
        /// 眩晕的行动限制由 CanAttack/CanMove/技能就绪门读取本状态，与沉默、禁被动互不影响。
        /// </summary>
        Stun      = 1 << 8,
    }

    public class FsUnitStateFlags
    {
        protected static List<FsUnitStateFlag> StateEnumCacheList;
        public FsUnitStateFlags()
        {
            StateCountMap = new Dictionary<FsUnitStateFlag, int>();
            if (StateEnumCacheList == null)
            {
                StateEnumCacheList = new List<FsUnitStateFlag>();
                foreach (FsUnitStateFlag sft in Enum.GetValues(typeof(FsUnitStateFlag)))
                {
                    StateEnumCacheList.Add(sft);
                }
            }
            // 所有标记初始 counter = -1，StatesCache 中不存在（默认无 debuff）
            foreach (var sft in StateEnumCacheList)
            {
                SetCounter(sft, -1);
            }
            StatesCache = 0;
        }

        protected FsUnitStateFlag StatesCache = 0;

        /// <summary>
        /// 挂载状态（counter += 1，到达 0 时激活）
        /// </summary>
        public void Attach(FsUnitStateFlag states)
        {
            int index = 0;
            long it = (long) states;
            while (it > 0)
            {
                if ((it & 1) == 1)
                {
                    long sub = 1 << index;
                    ChangeCounter((FsUnitStateFlag)sub, +1);
                }
                it >>= 1;
                index++;
            }
        }

        /// <summary>
        /// 解除状态（counter -= 1，低于 0 时取消激活）
        /// </summary>
        public void Detach(FsUnitStateFlag states)
        {
            int index = 0;
            long it = (long) states;
            while (it > 0)
            {
                if ((it & 1) == 1)
                {
                    long sub = 1 << index;
                    ChangeCounter((FsUnitStateFlag)sub, -1);
                }
                it >>= 1;
                index++;
            }
        }

        public bool HasAnyState(FsUnitStateFlag states)
        {
            if ((StatesCache & states) > 0) return true;
            return false;
        }
        public bool HasAllState(FsUnitStateFlag states)
        {
            if ((StatesCache & states) == states) return true;
            return false;
        }

        private Dictionary<FsUnitStateFlag, int> StateCountMap { get; set; }

        /// <summary>
        /// 修改计数器。counter >= 0 → 激活状态（写入 StatesCache），counter < 0 → 取消激活
        /// </summary>
        private void ChangeCounter(FsUnitStateFlag state, int delta)
        {
            var oldCount = GetCounter(state);
            var newCount = oldCount + delta;
            SetCounter(state, newCount);
            if (newCount >= 0)
            {
                StatesCache |= state;   // 激活
            }
            else
            {
                StatesCache &= ~state;  // 取消激活
            }
        }

        private void SetCounter(FsUnitStateFlag state, int count)
        {
            if (!StateCountMap.ContainsKey(state))
            {
                StateCountMap.Add(state, count);
            }
            StateCountMap[state] = count;
        }
        private int GetCounter(FsUnitStateFlag state)
        {
            return StateCountMap[state];
        }
    }
}