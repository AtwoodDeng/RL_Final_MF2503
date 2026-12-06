using System;
using System.Collections.Generic;
using UnityEngine;

namespace FrameSyncBattle
{
    public class FsPlayerControlUnitLogic : FsUnitLogic
    {
        public float FireInterval = 0.1f;

        public float NextFireTime = 0;

        public override void Init(FsBattleLogic battle, BattleUnitTeam team, FsEntityType entityType, object initData)
        {
            base.Init(battle, team, entityType, initData);
            // GameAI = null;
            UnitAI = null;
        }

        protected override void LogicUpdate(FsBattleLogic battle, FsCmd cmd)
        {
            base.LogicUpdate(battle, cmd);
            if (IsDead) return;
            int xInput = 0;
            int yInput = 0;
            if (cmd != null && this.CanMove())
            {
                xInput += cmd.ButtonContains(FsButton.A) ? -1 : 0;
                xInput += cmd.ButtonContains(FsButton.D) ? 1 : 0;
                yInput += cmd.ButtonContains(FsButton.S) ? -1 : 0;
                yInput += cmd.ButtonContains(FsButton.W) ? 1 : 0;
            }
            if (xInput != 0 || yInput != 0)
            {
                // var speed = Property.Get(FsUnitPropertyType.MoveSpeed);
                var speed = 10f;
                Vector3 vel = new Vector3(xInput, 0, yInput).normalized * (speed * battle.GetFrameDeltaTime(cmd));
                this.SetPosition(Position + vel).SetEuler(Quaternion.LookRotation(vel).eulerAngles);
                // this.PlayLoopAnimation(AnimationConstant.Move);
                FsDebug.LogWarning($"Should Play Move Animation But the Animation Handler is refractoried.. ");
            }
            else
            {
                // this.PlayLoopAnimation(AnimationConstant.Idle);
                FsDebug.LogWarning($"Should Play Move Animation But the Animation Handler is refractoried.. ");

            }
            
            //移动后再处理射击 让逻辑中的单位位置和发射位置对上
            if (cmd != null && cmd.ButtonContains(FsButton.Fire) && this.CanAttack())
            {
                //一次逻辑帧时间可能也会发射多次子弹
                while (battle.LogicTime >= NextFireTime)
                {
                    NextFireTime = battle.LogicTime + FireInterval;
                    TestAttack(battle,cmd);
                    //TestMissile(battle,cmd);
                    //TestBullet(battle,cmd);
                }
            }
        }

        private void TestAttack(FsBattleLogic battle, FsCmd cmd)
        {
            List<FsUnitLogic> targets = new List<FsUnitLogic>();
            battle.EntityService.CollectUnits(targets, TargetFilter);
            if (targets.Count <= 0) return;
            var target = targets[battle.RandomGen.Next(targets.Count)];
            // NormalAttack.AttackTarget(target);
        }

        
        private void TestBullet(FsBattleLogic battle,FsCmd cmd)
        {
            //显示上会对不上 因为view层是落后一逻辑帧的...而且新增的逻辑对象 在下一帧才会执行到逻辑看起来会停在原地一会
            Vector3 euler = new Vector3(0, cmd.FireYaw, 0);
            Vector3 firePosition = this.Position;
            // var bullet = battle.AddEntity<FsBulletLogic>(this.TeamID, FsEntityType.Missile,
                // firePosition,euler,new FsBulletInitData()
                    // {Owner = this, FlySpeed = 50, LifeTime = 1f});
            // bullet.SetModel("test_missile", 1f);
        }
        
        private void TestMissile(FsBattleLogic battle,FsCmd cmd)
        {
            Vector3 start = this.Position + Quaternion.Euler(this.Euler) * Vector3.up;
            /*
            var missile = battle.AddEntity<FsMissileLogic>(this.Team,"missile",new FsEntityInitData(){Euler = this.Euler,Position = start});
            missile.SetBase("cube",10,0.5f, 45)
                .AimTarget(start,Vector3.zero)
                .Fire(null,null);
            */
            
            List<FsUnitLogic> targets = new List<FsUnitLogic>();
            battle.EntityService.CollectUnits(targets, TargetFilter);
            if (targets.Count <= 0) return;
            var target = targets[battle.RandomGen.Next(targets.Count)];
            var lockMissile = battle.AddEntity<FsMissileLogic>(this.TeamID,FsEntityType.Missile,start,Euler,new FsEntityInitData());
            lockMissile.SetModel("test_missile", 1f);
            lockMissile.SetBase(10, 0.5f, battle.RandomGen.Next(-90, 90)).AimTarget(start,target,true).Fire(this,null, (
                (logic, missileLogic, valid) =>
                {
                    if (valid)
                    {
                        // FsDamageInfo damageInfo = FsDamageInfo.CreateAttackDamage(missileLogic.Source,missileLogic.Target,1f);
                        // logic.ProcessDamage(damageInfo,cmd);
                    }
                }));

        }
        
        private bool TargetFilter(FsBattleLogic battle, FsUnitLogic target)
        {
            return battle.EntityService.IsEntityValidTobeTargeted(this,target) && battle.EntityService.IsEnemy(this,target);
        }

        
    }
}