using System.Collections.Generic;

namespace FrameSyncBattle
{
    /// <summary>
    /// 非池化链快照：把触发时的链身份复制为普通对象，随异步施放存活（不引用池化 Info）。
    ///
    /// 背景：type-4 被动（SkillType==4，会触发技能的被动）通过 act_skill 施放技能时，
    /// 触发事件 info（如 FsDamageInfo）是池化对象，在触发那次 ProcessDamage 返回时即被回收；
    /// 而施放技能的子弹伤害在导弹命中回调（N 帧之后）才创建 —— 直接引用池化 info 会悬空（池别名污染）。
    /// 本快照在触发动作器内同步构建，头部复制原链的 source/target（SelectTarget 的 ParentInfo* 依赖），
    /// 链尾追加触发技能标记，供 DoParentLinkCheck 上溯识别「同一技能」从而强制不触发。
    /// </summary>
    public class FsChainSnapshot : FsLinkableInfo
    {
        public string SkillKey;        // 缓存的技能 Key（不可变字符串）
        public FsUnitLogic Source;     // 缓存来源单位（战斗实体，存活于整场战斗）
        public FsUnitLogic Target;     // 缓存目标单位

        public override string GetSourceSkillId()
        {
            return SkillKey;
        }

        public override FsUnitLogic GetSource()
        {
            return Source;
        }

        public override FsUnitLogic GetTarget()
        {
            return Target;
        }
        // GetInfoType() 保持基类 None —— CalculateBaseValue 的 ParentDamgeCount 分支要求
        // GetInfoType()==Damage 且强转 FsDamageInfo，快照返回 None 使其安全返回 0（与当前 null 父一致，无回归）。

        public static FsChainSnapshot Create(string skillKey, FsUnitLogic source, FsUnitLogic target)
        {
            return new FsChainSnapshot { SkillKey = skillKey, Source = source, Target = target };
        }

        /// <summary>
        /// 构建快照链：复制 parentInfo 全祖先链（头部保留 source/target 供 SelectTarget 使用），
        /// 并在链尾追加触发技能标记（同技能不触发的核心）。
        /// </summary>
        /// <param name="parentInfo">触发事件 info（池化引用，仅在此同步读取，不保存）</param>
        /// <param name="triggerSkill">触发技能 P（act_skill 动作器持有）</param>
        /// <param name="triggerOwner">P 的持有者（动作器的 m_Unit）</param>
        public static FsLinkableInfo Build(FsLinkableInfo parentInfo, SkillBase triggerSkill, FsUnitLogic triggerOwner)
        {
            return Build(parentInfo, triggerSkill, triggerOwner, parentInfo?.ReportOwner);
        }

        public static FsLinkableInfo Build(FsLinkableInfo parentInfo, SkillBase triggerSkill,
            FsUnitLogic triggerOwner, FsUnitLogic reportOwner)
        {
            var nodes = new List<FsChainSnapshot>();
            // 链深上限：若 parentInfo 链因池化对象残留 parentInfo 而成环，无限上溯会耗尽内存（OutOfMemoryException）。
            // 真实触发链深度远小于该值，超限即截断，防止成环导致死循环/内存溢出。
            const int MaxChainDepth = 64;
            for (var node = parentInfo; node != null && nodes.Count < MaxChainDepth; node = node.parentInfo)
            {
                nodes.Add(Create(node.GetSourceSkillId(), node.GetSource(), node.GetTarget()));
            }
            if (triggerSkill != null && triggerOwner != null)
            {
                nodes.Add(Create(triggerSkill.Key, triggerOwner, null));
            }

            for (int i = nodes.Count - 1; i >= 0; i--)
            {
                nodes[i].SetParentInfo(i + 1 < nodes.Count ? nodes[i + 1] : null);
            }
            if (nodes.Count == 0) return null;
            nodes[0].ReportOwner = reportOwner;
            return nodes[0];
        }
    }
}
