using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using FrameSyncBattle;
using Game.Hotfix;

static class Program
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int passed;
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); Console.WriteLine("PASS " + message); passed++; }
    static void Set(object obj, Type type, string name, object value) => type.GetProperty(name, Any).SetValue(obj, value);
    sealed class Unit : FsUnitLogic
    {
        public bool Hold = true;
        public int HoldCalls;
        public override bool IsUnitHold() { HoldCalls++; return Hold; }
        public Unit(FsBattleLogic b, int id, int hp = 100)
        {
            Set(this, typeof(FsEntityLogic), "Id", id);
            Set(this, typeof(FsEntityLogic), "TeamID", BattleUnitTeam.Player);
            Set(this, typeof(FsEntityLogic), "EntityType", FsEntityType.Unit);
            Set(this, typeof(FsEntityLogic), "InitData", new FsUnitInitData { Id = id.ToString() });
            InitStatus(new FsUnitPropertyData { HpMax = hp });
            SkillHandler = new SkillHandler_V2(this); BuffHandler = new BuffHandler(this);
            b.EntityService.UpdateEntityCache(this, true);
        }
        public void Dead(bool pending) { IsDead = true; HpCurrent = 0; PendingRelive = pending; DeadTimer = 3; }
        public void Removed() { IsRemoved = true; }
        public void AddSet(FsBattleLogic b)
        {
            Set(this, typeof(FsUnitLogic), "EquipmentSets", new EquipmentSetRuntime(b, this, new[] {
                new EquipmentSetEffectDefinition { EffectKey="test", SetID="test", TriggerType=EquipmentSetTriggerType.Always,
                    EffectType=EquipmentSetEffectType.MaxHpPercent, Value=20, MaxStack=1 }
            }));
        }
    }
    sealed class WaitPlayers : FsBattleWave_WaitAllPlayer_State
    {
        public WaitPlayers(FsBattleLogic b, params FsUnitLogic[] units) : base(null,b) { WaveTransitionPlayerUnits.AddRange(units); }
    }
    sealed class WaitUnits : FsBattleWave_WaitAllUnit_State
    {
        public WaitUnits(FsBattleLogic b, params FsUnitLogic[] units) : base(null,b) { WaveTransitionUnits.AddRange(units); }
    }
    static FsBattleLogic Battle(out P10BattleSetting settings)
    {
        var b = new FsBattleLogic();
        Set(b,typeof(FsBattleLogic),"EntityService",new FsEntityService(b));
        Set(b,typeof(FsBattleLogic),"DataService",new FsBattleDataService());
        Set(b,typeof(FsBattleLogic),"RandomGen",new Random(42));
        Set(b,typeof(FsBattleLogic),"LogicEventHandler",new GameEventHandler<FsBattleEvent>());
        typeof(FsBattleLogic).GetField("m_cmd",Any).SetValue(b,new FsCmd());
        var p10=(P10DataService)RuntimeHelpers.GetUninitializedObject(typeof(P10DataService));
        settings=new P10BattleSetting(); typeof(P10DataService).GetField("BattleSetting",Any).SetValue(p10,settings);
        Set(b,typeof(FsBattleLogic),"P10DataService",p10);
        return b;
    }
    static void Main()
    {
        var b=Battle(out var setting); var alive=new Unit(b,1); var dead=new Unit(b,2);
        var wait=new WaitPlayers(b,alive,dead);
        Check(wait.IsAllUnitsHold(b),"living Hold ready");
        alive.Hold=false; Check(!wait.IsAllUnitsHold(b),"moving/casting blocks transition"); alive.Hold=true;
        dead.Dead(true); Check(wait.IsAllUnitsHold(b),"pending corpse does not deadlock transition");
        dead.PendingRelive=false; Check(!wait.IsAllUnitsHold(b),"ordinary death waits for removal");
        dead.Removed(); var calls=dead.HoldCalls; Check(wait.IsAllUnitsHold(b) && dead.HoldCalls==calls,"removed member is never queried for Hold");
        Check(new WaitUnits(b,dead).IsAllUnitsHold(b),"fight wait also excludes removed member");
        alive.Dead(true); Check(wait.ProcessFrame(b,new FsCmd()).winTeam==FsBattleWave_Team.EnermyTeam,"all dead with no enemy is defeat");
        Set(dead,typeof(FsEntityLogic),"EntityType",FsEntityType.TeamHost);
        Check(!b.HasLivingPlayerUnits(),"TeamHost is not a survivor");
        var host=new Unit(b,99); Set(host,typeof(FsEntityLogic),"EntityType",FsEntityType.TeamHost);
        Check(!b.HasLivingPlayerUnits(),"positive HP TeamHost cannot prevent defeat");

        b=Battle(out setting); var u=new Unit(b,3,0); u.Dead(true); int revives=0;
        b.LogicEventHandler.GRegist<GE_BattlePhaseUnitRevive>(_=>revives++);
        u.SetRelive(b); u.SetRelive(b);
        Check(u.IsDead && u.PendingRelive && u.HpCurrent==0 && revives==0,"zero max HP rejects repeated revive without events");
        u.Property.SetPropertyBase(FsUnitPropertyType.HpMax,100); u.SetRelive(b);
        Check(!u.IsDead && !u.PendingRelive && u.HpCurrent==(int)Math.Ceiling(100*setting.Fight_ReviveHpPct) && u.DeadTimer==0 && revives==1,"positive max HP revives once at configured fraction");
        u.SetRelive(b); Check(revives==1,"already alive cannot duplicate revive");
        u.Dead(true); setting.Fight_ReviveEnable=0; u.SetRelive(b);
        Check(!u.IsDead && u.HpCurrent==1 && !u.PendingRelive && u.DeadTimer==0,"legacy revive clears stale pending and timer");
        u.Property.SetPropertyBase(FsUnitPropertyType.HpMax,0); u.Dead(true); u.SetRelive(b);
        Check(u.IsDead && !u.PendingRelive && u.HpCurrent==0,"disabled revive zero HP returns to normal death removal");

        b=Battle(out setting); u=new Unit(b,4); u.AddSet(b); int max=u.HpMax;
        Check(max>100,"equipment max HP bonus active");
        u.Dead(true); u.EquipmentSets.Clear(); u.SetRelive(b);
        Check(!u.IsDead && u.HpMax==max && u.HpCurrent==(int)Math.Ceiling(max*.15f),"revive restores equipment before calculating health");
        u.Dead(true); u.EquipmentSets.Clear(); u.Property.Modify(FsUnitPropertyType.HpMax,NumericOperation.Pct,FsPropertyLevel.Lv1,-2000);
        int raw=u.Property.GetRaw(FsUnitPropertyType.HpMax); u.SetRelive(b); u.SetRelive(b);
        Check(u.IsDead && u.Property.GetRaw(FsUnitPropertyType.HpMax)==raw,"failed equipment revive rolls back without stacking");

        b=Battle(out setting); u=new Unit(b,5); int deaths=0;
        b.LogicEventHandler.GRegist<GE_BattlePhaseUnitDead>(_=>deaths++);
        u.Property.Modify(FsUnitPropertyType.HpMax,NumericOperation.Pct,FsPropertyLevel.Lv1,-1010);
        Check(!u.IsDead && u.HpCurrent==0,"property calculation defers death until settlement");
        b.SettleEventPlayerDeaths(); b.SettleEventPlayerDeaths();
        Check(u.IsDead && deaths==1 && !b.HasLivingPlayerUnits(),"settlement processes zero HP death exactly once");
        var end=new FsBattleWave_FinishWave_FinishEvent_State(null,b);
        var manager=new FsBattleWave_StateManager(new FsBattleWave_P10Battle_WaitNext_Processor(),b);
        manager.CreateFsm(new List<GameFramework.Fsm.FsmState<FsBattleWave_StateManager>> { end }, "lifecycle-defeat");
        FsBattleWave_Team eventWinner=FsBattleWave_Team.None;
        b.LogicEventHandler.GRegist<GE_BattlePhase_FinishWave>(evt=>eventWinner=evt.winTeam);
        manager.StartFsm(typeof(FsBattleWave_FinishWave_FinishEvent_State));
        Check(eventWinner==FsBattleWave_Team.EnermyTeam && manager.ProcessFrame(b,new FsCmd()).winTeam==FsBattleWave_Team.EnermyTeam,
            "final event all-dead emits and returns defeat instead of level completion");

        b=Battle(out setting); u=new Unit(b,6);
        u.Property.Modify(FsUnitPropertyType.HpMax,NumericOperation.Pct,FsPropertyLevel.Lv1,-1010);
        u.Property.Modify(FsUnitPropertyType.HpMax,NumericOperation.Pct,FsPropertyLevel.Lv1,1010); u.HpCurrent=50;
        b.SettleEventPlayerDeaths();
        Check(!u.IsDead && u.HpCurrent==50,"temporary zero restored before settlement does not kill");
        Console.WriteLine($"{passed} lifecycle checks passed");
    }
}
