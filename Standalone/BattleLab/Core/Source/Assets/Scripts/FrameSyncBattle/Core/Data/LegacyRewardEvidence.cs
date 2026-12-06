using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Game.Hotfix;
namespace FrameSyncBattle
{
    /// <summary>Source references only. Resource amounts are resolved by the server.</summary>
    public static class LegacyRewardEvidence
    {
        private static readonly ConditionalWeakTable<FsBattleLogic,Dictionary<string,RewardEvidence>> records=new ConditionalWeakTable<FsBattleLogic,Dictionary<string,RewardEvidence>>();
        public static void Record(FsBattleLogic battle,IWaveData wave,int eventId,int kind,int rounds=1,int critical=0)
        {
            if(battle==null||wave==null||battle.IsReplayMode||eventId<=0)return;
            var mode=battle.StartData?.BigMapData?.BattleType;
            if(mode!=MapLevelBattleType.NormalBattle&&mode!=MapLevelBattleType.ChallengeBattle&&mode!=MapLevelBattleType.TowerBattle)return;
            int map=checked((int)wave.MapLevelId.Value);var ledger=records.GetOrCreateValue(battle);
            ledger[map+":"+kind+":"+eventId]=new RewardEvidence{MapLevelId=map,EventId=eventId,Kind=kind,Rounds=rounds,CriticalRounds=critical};
        }
        public static RewardEvidence[] Capture(FsBattleLogic battle)=>records.TryGetValue(battle,out var ledger)?ledger.Values.OrderBy(e=>e.MapLevelId).ThenBy(e=>e.Kind).ThenBy(e=>e.EventId).Select(e=>e.Clone()).ToArray():Array.Empty<RewardEvidence>();
    }
}
