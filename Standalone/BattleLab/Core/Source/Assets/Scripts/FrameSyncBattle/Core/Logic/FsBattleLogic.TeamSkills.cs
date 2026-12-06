using System;
using System.Collections.Generic;
using UnityEngine;

namespace FrameSyncBattle
{
    public partial class FsBattleLogic
    {
        private readonly Dictionary<BattleUnitTeam, FsTeamHostLogic> teamHosts = new();
        private readonly List<FsUnitLogic> pendingSkillUnits = new();
        private readonly List<P10PassiveSkill_Aura> activeAuras = new();
        private int unitInitializationDepth;
        private bool installingUnitSkills;
        private bool refreshingAuras;
        private bool clearingTeamSkills;
        public bool DeferAuraActivation => unitInitializationDepth > 0 || installingUnitSkills;

        // UI 状态只读查询：不因打开详情界面而创建团队宿主。
        public FsTeamHostLogic FindExistingTeamHost(BattleUnitTeam team)
        {
            return teamHosts.TryGetValue(team, out var host) ? host : null;
        }

        public FsTeamHostLogic GetOrCreateTeamHost(BattleUnitTeam team)
        {
            if (teamHosts.TryGetValue(team, out var host)) return host;
            host = AddEntity<FsTeamHostLogic>(team, FsEntityType.TeamHost, Vector3.zero, Vector3.zero,
                new FsUnitInitData { Id = "TEAM_HOST_" + team, PropertyData = new FsUnitPropertyData() });
            teamHosts.Add(team, host);
            return host;
        }

        public void BeginUnitInitializationBatch() => unitInitializationDepth++;

        public void EndUnitInitializationBatch()
        {
            if (unitInitializationDepth <= 0) throw new InvalidOperationException("Unbalanced unit initialization batch");
            if (--unitInitializationDepth != 0) return;
            InstallPendingUnitSkills();
            RefreshAuraMembers();
        }

        internal void QueueUnitSkillInitialization(FsUnitLogic unit)
        {
            pendingSkillUnits.Add(unit);
            if (!DeferAuraActivation)
            {
                InstallPendingUnitSkills();
                RefreshAuraMembers();
            }
        }

        private void InstallPendingUnitSkills()
        {
            if (installingUnitSkills) return;
            installingUnitSkills = true;
            try
            {
                // Resolve every host before installing the first skill in this creation batch.
                for (int i = 0; i < pendingSkillUnits.Count; i++)
                    GetOrCreateTeamHost(pendingSkillUnits[i].TeamID);
                for (int i = 0; i < pendingSkillUnits.Count; i++)
                    pendingSkillUnits[i].InstallInitialSkills(this);
                pendingSkillUnits.Clear();
            }
            finally { installingUnitSkills = false; }
        }

        internal void RegisterAura(P10PassiveSkill_Aura aura)
        {
            if (!activeAuras.Contains(aura)) activeAuras.Add(aura);
            if (!DeferAuraActivation && !clearingTeamSkills) aura.RefreshMembers(this);
        }

        internal void UnregisterAura(P10PassiveSkill_Aura aura) => activeAuras.Remove(aura);

        /// <summary>出生安装完成、死亡、复活及移除时刷新；不消耗触发次数。</summary>
        public void RefreshAuraMembers()
        {
            if (DeferAuraActivation || clearingTeamSkills || refreshingAuras) return;
            refreshingAuras = true;
            try
            {
                foreach (var aura in activeAuras.ToArray()) aura.RefreshMembers(this);
            }
            finally { refreshingAuras = false; }
        }

        private void ClearTeamSkillRuntime()
        {
            clearingTeamSkills = true;
            // Revert contributions while member properties and handlers are still intact.
            foreach (var aura in activeAuras.ToArray()) aura.ClearContributions(this);
            activeAuras.Clear();
            teamHosts.Clear();
            pendingSkillUnits.Clear();
            unitInitializationDepth = 0;
        }
    }
}
