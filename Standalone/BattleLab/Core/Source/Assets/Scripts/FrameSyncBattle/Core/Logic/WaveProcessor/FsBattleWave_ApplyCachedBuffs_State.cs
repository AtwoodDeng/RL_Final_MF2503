using System.Collections.Generic;
using GameFramework.Fsm;

namespace FrameSyncBattle
{
    /// <summary>
    /// 战前施放缓存 Buff 状态。
    ///
    /// 逐条施放缓存中的 BBUF 记录，每条等待 Fight_CacheBuffDisplayDuration 秒后施放下一条；
    /// 最后一条等待结束后进入下一状态（正式开战）。空缓存直接通过，不增加等待。
    ///
    /// 施放为整场有效：通过 [BUF]{buffKey#5#0#0#0#0} 的 DirectModifyLastTime(5) 把 LastTime 置 0，
    /// 复用 IsInfinite（LastTime <= 0）语义，战斗结束由 RemoveAllBuffs 统一清理。
    /// </summary>
    public class FsBattleWave_ApplyCachedBuffs_State : FsBattleWave_State
    {
        private FsBattleWave_State _next;
        private List<FsBattleBuffCacheCastItem> _snapshot;
        private int _cursor = -1;   // 当前正在展示（已施放）的条目下标，-1 表示尚未施放
        private float _waitTimer;   // 当前条目已等待时间（秒）

        public FsBattleWave_ApplyCachedBuffs_State(IFsBattleWaveProcessor processor, FsBattleLogic battle) : base(processor, battle)
        {
        }

        public void SetNext(FsBattleWave_State nextState)
        {
            _next = nextState;
        }

        protected override void OnEnter(GameFramework.Fsm.IFsm<FsBattleWave_StateManager> fsm)
        {
            base.OnEnter(fsm);
            _snapshot = battle.BuffCacheService.GetCastSnapshot();
            _cursor = -1;
            _waitTimer = 0f;
        }

        public override FsBattleWaveProcessResult ProcessFrame(FsBattleLogic battle, FsCmd cmd)
        {
            // 无缓存：直接进入下一状态。
            if (_snapshot == null || _snapshot.Count == 0)
            {
                if (_next != null)
                    ChangeState(owner.Fsm, _next.GetType());
                return FsBattleWaveProcessResult.NoResult();
            }

            // 尚未施放任何条目：先施放第一条。
            if (_cursor < 0)
            {
                CastItem(_snapshot[0]);
                _cursor = 0;
                _waitTimer = 0f;
                return FsBattleWaveProcessResult.NoResult();
            }

            // 等待当前条目展示时长。
            _waitTimer += battle.GetFrameDeltaTime(cmd);
            var duration = battle.P10DataService.GetBattleSetting().Fight_CacheBuffDisplayDuration;
            if (_waitTimer < duration)
                return FsBattleWaveProcessResult.NoResult();

            // 展示时长到：最后一条已完成 → 切换下一状态；否则施放下一条。
            if (_cursor >= _snapshot.Count - 1)
            {
                if (_next != null)
                    ChangeState(owner.Fsm, _next.GetType());
                return FsBattleWaveProcessResult.NoResult();
            }

            _cursor++;
            CastItem(_snapshot[_cursor]);
            _waitTimer = 0f;
            return FsBattleWaveProcessResult.NoResult();
        }

        private void CastItem(FsBattleBuffCacheCastItem item)
        {
            if (item == null)
                return;

            // 标记本场已使用（无论是否有目标都算使用，避免失败条目卡住开场）。
            battle.BuffCacheService.MarkUsed(item.EntryId);

            // 施放范围 0 = 无单位，不施放。
            if (item.Scope == 0)
                return;

            // 收集目标单位（每场重新收集）。
            var targets = new List<FsUnitLogic>();
            switch (item.Scope)
            {
                case 1:
                    battle.EntityService.CollectAlivePlayerUnits(targets);
                    break;
                case 2:
                    battle.EntityService.CollectUnits(targets, (b, unit) =>
                        unit.EntityType == FsEntityType.Unit && unit.TeamID == BattleUnitTeam.Enermy && unit.IsLive());
                    break;
                case 3:
                    battle.EntityService.CollectUnits(targets, (b, unit) =>
                        unit.EntityType == FsEntityType.Unit && unit.IsLive());
                    break;
            }

            // DirectModifyLastTime(5) 置 LastTime=0 → infinite（整场有效）。
            var buffConfig = FsBuffCasterConfig.Parse("[BUF]{" + item.BuffKey + "#5#0#0#0#0}");
            foreach (var target in targets)
            {
                if (target == null) continue;

                var buffInfo = P10Ext.CreateBuffCastInfo(battle, null, target, buffConfig);
                if (buffInfo == null) continue;

                battle.ProcessBuff(buffInfo, battle.GetCurrentCmd(), false, false);
                FsBuffCastInfo.Remove(buffInfo);
            }
        }
    }
}
