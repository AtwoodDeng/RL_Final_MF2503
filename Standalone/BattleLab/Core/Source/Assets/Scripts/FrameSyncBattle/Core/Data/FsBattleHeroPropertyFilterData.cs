using Game.Hotfix;
using System.Collections.Generic;

namespace FrameSyncBattle
{
    public class FsBattleHeroPropertyFilterData
    {
        /// <summary>
        /// 默认（基础）行 Key：所有英雄共享的基础权重。
        /// **禁止各处硬编码 "0"**，统一走 `FsBattleDataService.GetDefaultBattleHeroPropertyFilterData()`
        /// / `TryBuildEffectiveHeroPropertyWeights()`。
        /// </summary>
        public const string DefaultId = "0";

        public string Id;
        public string Name;
        public string Description;
        public Dictionary<FsUnitPropertyType, int> PropertyDict = new();

        // 2026-11-09：ClassWeightDict（Party Crit/Ulta/Heal/Pasv 派系权重）已废弃；
        // 体系卡改为按 RequireClassCount 档位权重抽取，不再依赖本表四列。

        /// <summary>
        /// 全列权重（**包含 0**），仅 PMO 自动生成技能使用：
        /// 权重 &gt; 0 = 正向属性池；权重 &lt;= 0 = 负向属性池（再叠加排除列表 + 数值反查命中过滤）。
        /// PropertyDict 保持「仅非 0」的既有语义，避免影响权重池 / 调试面板。
        /// </summary>
        public Dictionary<FsUnitPropertyType, int> AllWeights = new();
    }
}
