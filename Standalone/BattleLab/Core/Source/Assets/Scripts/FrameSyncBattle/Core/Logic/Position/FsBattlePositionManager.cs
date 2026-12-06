using System.Collections.Generic;
using System.Linq;
using Game.Hotfix;
using UnityEngine;

namespace FrameSyncBattle
{
    /// <summary>
    /// 对抗组：以位置为锚点的近战对抗区域。
    /// 攻击方（DerivedSide）位于衍生位置，目标方（BaseSide）位于基础位置。
    /// 站位按单位个数选队形（1 个 → 1 个位置的队形，2 个 → 2 个位置的队形，3 个 → 3 个位置的队形）。
    /// 任意一侧全灭则解散。初始化后不再引用锚点单位。
    /// </summary>
    public class ConfrontationGroup
    {
        public override string ToString()
        {
            return $"ConfrontationGroup {Anchor} |BaseSide {BaseSide.Count} : {string.Join(",", BaseSide.Select(x => x.DisplayName))} |DerivedSide {DerivedSide.Count} : {string.Join(",", DerivedSide.Select(x => x.DisplayName))}";
        }

        public UnitLogicPosition Anchor;              // 锚点的逻辑位置
        public Vector3 AnchorBasePos;            // 锚点的基础位置（不变）
        public Vector3 AnchorDerivedPos;         // 锚点的衍生位置

        private List<Vector3[]> _baseSideFormations = new();
        private List<Vector3[]> _derivedSideFormations = new();
        // 旧随机站位 GeneratePositions 的角度步进记忆（已注释保留，供回退随机散开）
        // private float _prevBaseAngle;
        // private float _prevDerivedAngle;

        public List<FsUnitLogic> BaseSide = new();    // 目标阵营 — 基础位置 + Y排列
        public List<FsUnitLogic> DerivedSide = new(); // 攻击阵营 — 衍生位置 + Y排列

        /// <summary>派生侧因组内大影响半径单位而额外外推的水平距离（非负）。</summary>
        public float ExtraDerivedDistance;

        /// <summary>组内所有单位（BaseSide ∪ DerivedSide）的最大影响半径。</summary>
        public float GetMaxInfluenceRadius()
        {
            float max = 0f;
            foreach (var u in BaseSide)    if (u != null && u.Radius > max) max = u.Radius;
            foreach (var u in DerivedSide) if (u != null && u.Radius > max) max = u.Radius;
            return max;
        }

        /// <summary>
        /// 用策划配置的对决组队形填充两侧站位（替代随机 GeneratePositions）。
        /// 配置以 0,0,0 为中心（FsBattleLocationUnity 的 ConfrontationBaseFormations / ConfrontationDerivedFormations），
        /// 每侧 3 个队形：[0]=1 个单位、[1]=2 个、[2]=3 个（共 6 个位置）。
        /// 偏移按队伍朝向镜像（mirrorX：Player=1 / Enemy=-1，仅翻转 X）。
        /// Base/Derived 共享 AnchorBasePos 锚点，组内相对位置 = mirrorX×(D − B)，与 BattleLocation 配置一致。
        /// 侧内单位数变化时，GetBaseSidePosition/GetDerivedSidePosition 按当前 Count 选对应队形。
        /// </summary>
        public void SetPositions(
            IReadOnlyList<IReadOnlyList<Vector3>> baseFormations,
            IReadOnlyList<IReadOnlyList<Vector3>> derivedFormations,
            int mirrorX)
        {
            _baseSideFormations.Clear();
            if (baseFormations != null)
            {
                foreach (var f in baseFormations)
                {
                    if (f == null || f.Count == 0) continue;
                    var arr = new Vector3[f.Count];
                    for (int i = 0; i < f.Count; i++)
                    {
                        var offset = f[i];
                        offset.x *= mirrorX;
                        arr[i] = AnchorBasePos + offset;
                    }
                    _baseSideFormations.Add(arr);
                }
            }

            _derivedSideFormations.Clear();
            if (derivedFormations != null)
            {
                foreach (var f in derivedFormations)
                {
                    if (f == null || f.Count == 0) continue;
                    var arr = new Vector3[f.Count];
                    for (int i = 0; i < f.Count; i++)
                    {
                        var offset = f[i];
                        offset.x *= mirrorX;
                        arr[i] = AnchorBasePos + offset;
                    }
                    _derivedSideFormations.Add(arr);
                }
            }
        }

        /* 旧随机站位方法：已注释保留（如需回退随机散开，取消本段注释，并恢复 _baseSidePositions/_derivedSidePositions 字段及 CreateGroup 中的调用即可）。
        /// <summary>
        /// 预生成每侧的随机站位。使用给定种子确保确定性。
        /// 首个点随机角度 [0, 2π)，之后每个点相对前一个旋转 100°-140°，
        /// 确保位置分散不聚集。距离 [radius*0.5, radius)，XY 平面。
        /// </summary>
        public void GeneratePositions(int maxCount, float radius, int randSeed)
        {
            const float minRotationDeg = 100f;
            const float maxRotationDeg = 140f;
            const float deg2Rad = Mathf.PI / 180f;
            float minRotationRad = minRotationDeg * deg2Rad;
            float maxRotationRad = maxRotationDeg * deg2Rad;

            var rng = new System.Random(randSeed);

            _baseSidePositions = new Vector3[maxCount];
            _derivedSidePositions = new Vector3[maxCount];

            for (int i = 0; i < maxCount; i++)
            {
                // BaseSide
                float angle = i == 0
                    ? (float)(rng.NextDouble() * 2 * Mathf.PI)
                    : _prevBaseAngle + minRotationRad + (float)(rng.NextDouble() * (maxRotationRad - minRotationRad));
                float dist = (float)((rng.NextDouble() * 0.3 + 0.7) * radius);
                _baseSidePositions[i] = AnchorBasePos + new Vector3(
                    Mathf.Cos(angle) * dist * 0.5f,
                    Mathf.Sin(angle) * dist,
                    0);
                _prevBaseAngle = angle;

                // DerivedSide
                angle = i == 0
                    ? (float)(rng.NextDouble() * 2 * Mathf.PI)
                    : _prevDerivedAngle + minRotationRad + (float)(rng.NextDouble() * (maxRotationRad - minRotationRad));
                dist = (float)((rng.NextDouble() * 0.3 + 0.7) * radius);
                _derivedSidePositions[i] = AnchorDerivedPos + new Vector3(
                    Mathf.Cos(angle) * dist * 0.5f,
                    Mathf.Sin(angle) * dist,
                    0);
                _prevDerivedAngle = angle;
            }
        }
        */

        /// <summary>
        /// 获取 BaseSide 中指定单位的站位。
        /// 按当前单位数选队形：fi = BaseSide.Count - 1 → 队形 _baseSideFormations[fi]，单位在队形内按 IndexOf 取位。
        /// 队形缺失/单位越界/空配置 → 回退锚点中心。
        /// </summary>
        public Vector3 GetBaseSidePosition(FsUnitLogic unit, float yStep)
        {
            int idx = BaseSide.IndexOf(unit);
            if (idx < 0) return AnchorBasePos;
            int fi = BaseSide.Count - 1;              // 按当前单位数选队形（1→[0]、2→[1]、3→[2]）
            if (fi >= 0 && fi < _baseSideFormations.Count)
            {
                var formation = _baseSideFormations[fi];
                if (idx < formation.Length) return formation[idx];
            }
            return AnchorBasePos;                     // 队形缺失/越界 → 锚点中心
        }

        /// <summary>
        /// 获取 DerivedSide 中指定单位的站位。
        /// 按当前单位数选队形：fi = DerivedSide.Count - 1 → 队形 _derivedSideFormations[fi]，单位在队形内按 IndexOf 取位。
        /// 队形缺失/单位越界/空配置 → 回退 AnchorDerivedPos（保留 dir×DerivedDistance 分离，避免与 Base 重叠）。
        /// </summary>
        public Vector3 GetDerivedSidePosition(FsUnitLogic unit, float yStep)
        {
            int idx = DerivedSide.IndexOf(unit);
            if (idx < 0) return ApplyExtra(AnchorDerivedPos);
            int fi = DerivedSide.Count - 1;           // 按当前单位数选队形（1→[0]、2→[1]、3→[2]）
            if (fi >= 0 && fi < _derivedSideFormations.Count)
            {
                var formation = _derivedSideFormations[fi];
                if (idx < formation.Length) return ApplyExtra(formation[idx]);
            }
            return ApplyExtra(AnchorDerivedPos);      // 队形缺失/越界 → 衍生锚点
        }

        /// <summary>
        /// 对派生侧站位应用「影响半径」水平外推：Base↔Derived 间距按 ExtraDerivedDistance 拉长。
        /// 方向 dir 与 ComputeDerivedPos 一致（Player 朝 +X，Enemy 朝 −X）。
        /// </summary>
        private Vector3 ApplyExtra(Vector3 pos)
        {
            if (ExtraDerivedDistance <= 0f) return pos;
            float dir = Anchor.TeamID == BattleUnitTeam.Player ? 1f : -1f;
            pos.x += dir * ExtraDerivedDistance;
            return pos;
        }
    }

    /// <summary>
    /// 战斗站位管理器：基于对抗组 (ConfrontationGroup) 的近战站位系统。
    /// </summary>
    public class FsBattlePositionManager
    {
        private FsBattleLogic _battle;
        public bool IsEnabled;

        private List<ConfrontationGroup> _groups = new();
        private Dictionary<FsUnitLogic, ConfrontationGroup> _unitToGroup = new();
        private Dictionary<UnitLogicPosition, ConfrontationGroup> _groupByAnchor = new();
        /// <summary>对外暴露所有对抗组 (给Gizmo调试用)</summary>
        public IReadOnlyList<ConfrontationGroup> Groups => _groups;

        public FsBattlePositionManager(FsBattleLogic battle)
        {
            _battle = battle;
        }

        public bool IsMelee(FsUnitLogic unit) => unit != null && unit.IsMelee;

        public Vector3 GetBasePosition(FsUnitLogic unit)
        {
            var ap = _battle.DataService.GetTeamIndexPoint(unit.TeamID, unit.PositionID);
            return ap.Position;
        }

        public Vector3 GetBasePosition(BattleUnitTeam team, BattlePositionID posID)
        {
            var ap = _battle.DataService.GetTeamIndexPoint(team, posID);
            return ap.Position;
        }

        public Vector3 GetDerivedPosition(FsUnitLogic unit)
        {
            var setting = _battle.P10DataService.GetBattleSetting();
            var basePos = GetBasePosition(unit);
            var dir = unit.TeamID == BattleUnitTeam.Player ? Vector3.right : Vector3.left;
            var pos = basePos + dir * setting.PositionManager_DerivedDistance;
            return pos;
        }

        private static readonly BattleUnitTeam[] GroupTeams =
            { BattleUnitTeam.Player, BattleUnitTeam.Enermy };
        private static readonly BattlePositionRow[] GroupRows =
            { BattlePositionRow.Front, BattlePositionRow.Mid };

        /// <summary>
        /// 开局建 12 个常驻对决组壳（2队 × 2排 Front/Mid × 3列），空位也建空组。
        /// </summary>
        public void InitializeGroups()
        {
            _groups.Clear();
            _groupByAnchor.Clear();
            foreach (var team in GroupTeams)
            foreach (var row in GroupRows)
            for (int idx = 1; idx <= 3; idx++)
            {
                var posID = new BattlePositionID(row, idx);
                var group = CreateGroup(team, posID);
                _groupByAnchor[new UnitLogicPosition(posID, team)] = group;
            }
            // 校验日志：对决组壳建好后输出总数（预期 12 = 2队 × Front/Mid 2排 × 3列）
            FsBattleLogUnity.Log(_battle,
                $"【PositionManager 校验】InitializeGroups 完成：常驻对决组 {_groups.Count} 个（2队 × Front/Mid × 3列）",
                BattleLogType.BattlePhase);
        }

        /// <summary>
        /// 单位生成时归入其自身位置对应的对决组（Back/Append 无组则跳过）。
        /// </summary>
        public void OnUnitSpawned(FsUnitLogic unit)
        {
            if (unit == null) return;
            if (!IsEnabled)
            {
                FsBattleLogUnity.Log(_battle, $"【PositionManager 校验】单位 {unit.DisplayName} 生成时管理器未启用(IsEnabled=false)，未归入对决组", BattleLogType.BattlePhase);
                return;
            }
            AssignToOwnGroup(unit);
        }

        private void AssignToOwnGroup(FsUnitLogic unit, bool log = true)
        {
            var anchor = new UnitLogicPosition(unit.PositionID, unit.TeamID);
            if (_groupByAnchor.TryGetValue(anchor, out var group))
            {
                AddToGroup(unit, group);
                if (log)
                    FsBattleLogUnity.Log(_battle, $"【PositionManager 校验】单位 {unit.DisplayName} 归入对决组 {anchor}", BattleLogType.BattlePhase);
            }
            else if (log)
            {
                FsBattleLogUnity.Log(_battle, $"【PositionManager 校验】单位 {unit.DisplayName} 位置 {unit.PositionID} 无对应对决组（Back/Append），不归组", BattleLogType.BattlePhase);
            }
        }

        /// <summary>
        /// 计算攻击站位（纯查询，无副作用）：
        /// - 在对抗组内 → 返回分配的组内站位
        /// - 不在组内 → 返回自己的衍生位置（兜底）
        /// </summary>
        public Vector3 GetAttackPosition(FsUnitLogic attacker, FsUnitLogic target)
        {
            if (_unitToGroup.TryGetValue(attacker, out var group))
            {
                if (group.BaseSide.Contains(attacker))
                {
                    return group.GetBaseSidePosition(attacker, GetYStep());
                }
                if (group.DerivedSide.Contains(attacker))
                {
                    return group.GetDerivedSidePosition(attacker, GetYStep());
                }
            }
            // 兜底：自己的衍生位置
            return GetDerivedPosition(attacker);
        }

        /// <summary>
        /// 将单位加入指定对抗组。
        /// 内部判断归属侧（与 Anchor.TeamID 同队 → BaseSide，否则 → DerivedSide），
        /// 自动处理跨组迁移和重复加入。
        /// </summary>
        public void AddToGroup(FsUnitLogic unit, ConfrontationGroup group)
        {
            if (unit == null || group == null) return;

            // 已在目标组内 → 无需操作
            if (_unitToGroup.TryGetValue(unit, out var existingGroup) && existingGroup == group)
                return;

            // 在其他组内 → 先退出
            if (existingGroup != null)
                RemoveFromGroup(unit);

            // 判断归属侧
            bool toBaseSide = unit.TeamID == group.Anchor.TeamID;

            if (toBaseSide)
            {
                if (group.BaseSide.Contains(unit)) return;
                group.BaseSide.Add(unit);
            }
            else
            {
                if (group.DerivedSide.Contains(unit)) return;
                group.DerivedSide.Add(unit);
            }
            _unitToGroup[unit] = group;
            unit.RealTimeUnitLogicPosition = group.Anchor;
            RefreshGroupInfluence(group);
        }

        private ConfrontationGroup CreateGroup(BattleUnitTeam team, BattlePositionID posID)
        {
            var group = new ConfrontationGroup
            {
                Anchor = new UnitLogicPosition(posID, team),
                AnchorBasePos = GetBasePosition(team, posID),
                AnchorDerivedPos = ComputeDerivedPos(team, posID),
            };
            // 使用 BattleLocation 配置的对决组队形（Base 品红 / Derived 紫，相对 0,0,0），替代随机 GeneratePositions
            // 每侧 3 个队形（1/2/3 个单位），偏移按队伍朝向镜像（Player 保持 / Enemy 水平翻转），两侧共享 AnchorBasePos 锚点
            int mirrorX = team == BattleUnitTeam.Player ? 1 : -1;
            group.SetPositions(
                _battle.DataService.ConfrontationBaseFormations,
                _battle.DataService.ConfrontationDerivedFormations,
                mirrorX);
            // 旧随机站位（已注释，回退时恢复）：
            // int seed = (_battle.CurrentWaveData?.RandSeed ?? 0) + GetPosOffset(posID);
            // float radius = setting.PositionManager_ConfrontationRadius;
            // group.GeneratePositions(maxCount, radius, seed);
            _groups.Add(group);
            return group;
        }

        /// <summary>
        /// 近战独立索敌：找最前排对决组并加入。
        /// 返回命中敌人（已入组），或 null 表示前排组全满 / 无敌人（原地等待）。
        /// </summary>
        public FsUnitLogic TryJoinFrontmostGroup(FsUnitLogic attacker)
        {
            if (attacker == null) return null;

            // 收集存活敌人（仅 Front/Mid，排除 Back/Append 无组单位）
            var enemies = new List<FsUnitLogic>();
            _battle.EntityService.CollectUnits(enemies,
                (b, x) => x.TeamID != attacker.TeamID && x.IsLive() && GetGroup(x) != null);
            if (enemies.Count == 0) return null;

            // 最前排排：Front 有存活 → Front，否则 Mid
            var frontRow = enemies.Exists(x => x.PositionID.Row == BattlePositionRow.Front)
                ? BattlePositionRow.Front : BattlePositionRow.Mid;
            var frontEnemies = enemies.FindAll(x => x.PositionID.Row == frontRow);

            // 嘲讽优先（最前排范围内）
            var taunters = frontEnemies.FindAll(x => x.HasTaunt());
            var pool = taunters.Count > 0 ? taunters : frontEnemies;

            // 取「其组未满」且离自己最近的一个
            FsUnitLogic best = null;
            int bestDist = int.MaxValue;
            foreach (var enemy in pool)
            {
                var group = GetGroup(enemy);
                if (group == null || !CanAddToGroup(attacker, group)) continue;
                int dist = GetPositionDistance(attacker, enemy);
                if (dist < bestDist) { bestDist = dist; best = enemy; }
            }
            if (best == null) return null;   // 前排组全满 → 原地等待

            AddToGroup(attacker, GetGroup(best));   // attacker → DerivedSide
            return best;
        }

        /// <summary>
        /// 获取单位在对抗组中的有效位置（给 SelectTarget 等用）。
        /// 不在组内则返回实际位置。
        /// </summary>
        public Vector3 GetEffectivePosition(FsUnitLogic unit)
        {
            if (_unitToGroup.TryGetValue(unit, out var group))
            {
                if (group.BaseSide.Contains(unit))
                    return group.GetBaseSidePosition(unit, GetYStep());
                if (group.DerivedSide.Contains(unit))
                    return group.GetDerivedSidePosition(unit, GetYStep());
            }
            return unit.Position;
        }

        /// <summary>
        /// 获取单位所属的对抗组。不在任何组内返回 null。
        /// </summary>
        public ConfrontationGroup GetGroup(FsUnitLogic unit)
        {
            _unitToGroup.TryGetValue(unit, out var group);
            return group;
        }

        /// <summary>
        /// 获取单位的有效行 (Row)。
        /// 在对抗组内 → 返回锚点所在行；不在组内 → 返回自身行。
        /// </summary>
        public BattlePositionRow GetEffectiveRow(FsUnitLogic unit)
        {
            if (_unitToGroup.TryGetValue(unit, out var group))
            {
                return group.Anchor.PositionID.Row;
            }
            return unit.PositionID.Row;
        }

        /// <summary>
        /// 获取单位的有效行内位置索引 (Index)。
        /// 在对抗组内 → 返回锚点的 Index；不在组内 → 返回自身 Index。
        /// </summary>
        public int GetEffectiveRowIndex(FsUnitLogic unit)
        {
            if (_unitToGroup.TryGetValue(unit, out var group))
            {
                return group.Anchor.PositionID.Index;
            }
            return unit.PositionID.Index;
        }

        /// <summary>
        /// 计算单位在行频谱上的位置值。
        /// 以 selfTeam 为参考: 同队为负(Back=-3, Mid=-2, Front=-1)，敌队为正(Front=1, Mid=2, Back=3)。
        /// </summary>
        private int GetRowPositionValue(FsUnitLogic unit, BattleUnitTeam selfTeam)
        {
            int rowVal = (int)GetEffectiveRow(unit); // Front=1, Mid=2, Back=3
            return unit.TeamID == selfTeam ? -rowVal : rowVal;
        }

        /// <summary>
        /// 计算 self 与 target 之间的站位距离（越小越优）。
        /// distance = |Index差| * 3000 + |行位置差| * 1500
        /// 用于 TryJoinFrontmostGroup 前排组最近选择。
        /// </summary>
        public int GetPositionDistance(FsUnitLogic self, FsUnitLogic target)
        {
            int idxDist = Mathf.Abs(GetEffectiveRowIndex(self) - GetEffectiveRowIndex(target)) * 3000;
            int rowDist = Mathf.Abs(GetRowPositionValue(self, self.TeamID) - GetRowPositionValue(target, self.TeamID)) * 1500;
            return idxDist + rowDist;
        }

        /// <summary>
        /// 解除攻击者的近战锁定。
        /// </summary>
        public void ReleaseMeleeLock(FsUnitLogic attacker)
        {
            RemoveFromGroup(attacker);
        }

        /// <summary>
        /// 单位死亡时从对抗组中移除（组常驻，不因空侧解散）。
        /// </summary>
        public void OnUnitDead(FsUnitLogic deadUnit)
        {
            RemoveFromGroup(deadUnit);
        }

        /// <summary>
        /// 每个 wave 结束：清空所有组内容，并让存活单位归位到各自组。
        /// </summary>
        public void OnWaveEnd()
        {
            if (!IsEnabled) return;
            foreach (var group in _groups)
            {
                group.BaseSide.Clear();
                group.DerivedSide.Clear();
                group.ExtraDerivedDistance = 0f;
            }
            _unitToGroup.Clear();

            var live = new List<FsUnitLogic>();
            _battle.EntityService.CollectUnits(live, (b, x) => x.IsLive());
            foreach (var u in live)
                AssignToOwnGroup(u, false);   // 波次末归位批量重排，不打逐单位日志
        }

        /// <summary>
        /// 同排优选（基于有效位置）。
        /// </summary>
        public FsUnitLogic FindSameRowTarget(FsUnitLogic attacker, List<FsUnitLogic> candidates, FsUnitLogic fallback)
        {
            if (candidates == null || candidates.Count == 0) return fallback;

            var myRow = attacker.PositionID.Row;
            var sameRow = candidates.FindAll(x => x.PositionID.Row == myRow);
            if (sameRow.Count > 0)
            {
                int idx = _battle.RandomGen.Next(0, sameRow.Count);
                return sameRow[idx];
            }
            return fallback;
        }

        /// <summary>
        /// 战斗结束时解散所有对抗组，释放全部单位映射，不做位置移动。
        /// </summary>
        public void DisbandAllGroups()
        {
            foreach (var group in _groups)
            {
                foreach (var u in group.BaseSide)
                    _unitToGroup.Remove(u);
                foreach (var u in group.DerivedSide)
                    _unitToGroup.Remove(u);
                group.BaseSide.Clear();
                group.DerivedSide.Clear();
            }
            _groups.Clear();
            _groupByAnchor.Clear();
        }

        public void Clear()
        {
            _groups.Clear();
            _unitToGroup.Clear();
            _groupByAnchor.Clear();
            IsEnabled = false;
        }

        #region Internal
        private static int GetPosOffset(BattlePositionID posID) => posID.Value;

        /// <summary>
        /// 检查单位是否可以加入指定组的对应侧（未满员）。
        /// 归属侧判断：与 Anchor.TeamID 同队 → BaseSide，否则 → DerivedSide。
        /// 每侧上限 = 设置上限 PositionManager_ConfrontationMaxPerSide，且不超过 3。
        /// </summary>
        internal bool CanAddToGroup(FsUnitLogic unit, ConfrontationGroup group)
        {
            if (unit == null || group == null) return false;
            // 如果已经在该组内，不占新坑位
            if (_unitToGroup.TryGetValue(unit, out var existingGroup) && existingGroup == group)
                return true;
            bool toBaseSide = unit.TeamID == group.Anchor.TeamID;
            int max = GetSideCap();
            return toBaseSide ? group.BaseSide.Count < max : group.DerivedSide.Count < max;
        }

        /// <summary>
        /// 每侧入组上限 = 设置上限 PositionManager_ConfrontationMaxPerSide，且不超过 3（对决组队形最多 3 个站位）。
        /// 注意：以 battle setting 为准，不按队形 size 放大——默认上限 2 时每侧最多 2 个单位入组（只用到 1/2 个站位的队形）；
        /// 要启用「3 个站位」需把配置表 PositionManager_ConfrontationMaxPerSide 改为 3。
        /// </summary>
        private int GetSideCap()
        {
            int cap = _battle.P10DataService.GetBattleSetting().PositionManager_ConfrontationMaxPerSide;
            return Mathf.Min(cap, 3);
        }

        /// <summary>
        /// 重算对决组的影响半径水平外推距离：
        /// ExtraDerivedDistance = max(0, 组内最大影响半径 − 阈值)。仅当组内有单位 Radius 超阈值时非零。
        /// </summary>
        private void RefreshGroupInfluence(ConfrontationGroup group)
        {
            if (group == null) return;
            float threshold = _battle.P10DataService.GetBattleSetting().PositionManager_ConfrontationRadiusThreshold;
            group.ExtraDerivedDistance = Mathf.Max(0f, group.GetMaxInfluenceRadius() - threshold);
        }

        private float GetYStep()
        {
            return _battle.P10DataService.GetBattleSetting().PositionManager_ConfrontationYOffset;
        }

        private Vector3 ComputeDerivedPos(FsUnitLogic anchor)
        {
            var setting = _battle.P10DataService.GetBattleSetting();
            var basePos = GetBasePosition(anchor);
            var dir = anchor.TeamID == BattleUnitTeam.Player ? Vector3.right : Vector3.left;
            return basePos + dir * setting.PositionManager_DerivedDistance;
        }

        private Vector3 ComputeDerivedPos(BattleUnitTeam team, BattlePositionID posID)
        {
            var setting = _battle.P10DataService.GetBattleSetting();
            var basePos = GetBasePosition(team, posID);
            var dir = team == BattleUnitTeam.Player ? Vector3.right : Vector3.left;
            return basePos + dir * setting.PositionManager_DerivedDistance;
        }

        private void RemoveFromGroup(FsUnitLogic unit)
        {
            if (!_unitToGroup.TryGetValue(unit, out var group)) return;

            group.BaseSide.Remove(unit);
            group.DerivedSide.Remove(unit);
            _unitToGroup.Remove(unit);
            unit.RealTimeUnitLogicPosition = new UnitLogicPosition(unit.PositionID, unit.TeamID);
            RefreshGroupInfluence(group);
        }

        #endregion


    }
}
