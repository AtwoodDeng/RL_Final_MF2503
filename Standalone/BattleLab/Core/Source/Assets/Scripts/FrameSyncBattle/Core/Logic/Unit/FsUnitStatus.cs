using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Hotfix;

namespace FrameSyncBattle
{
    public partial class FsUnitLogic
    {
        public FsUnitStateFlags StateFlags { get; private set; }
        public FsUnitProperty Property { get; private set; }
        public float CurrentAttackTimeScaler { get; private set; } = 1f;

        public void InitStatus(FsUnitPropertyData basic)
        {
            if (basic == null)
            {
                FsDebug.LogError($"FsUnitLogic.InitStatus: PropertyData is null for unit {this.Id}, ViewModel={this.ViewModel}");
                return;
            }

            StateFlags = new FsUnitStateFlags();
            
            Property = new FsUnitProperty(PropertyChangeCallback);
            Property.SetPropertyBase(FsUnitPropertyType.HpMax,basic.HpMax);
            Property.SetPropertyBase(FsUnitPropertyType.MpMax,basic.MpMax);
            Property.SetPropertyBase(FsUnitPropertyType.Attack,basic.Attack);
            Property.SetPropertyBase(FsUnitPropertyType.MagicAttack,basic.MagicAttack);
            Property.SetPropertyBase(FsUnitPropertyType.Defend,basic.Defend);
            Property.SetPropertyBase(FsUnitPropertyType.MagicDefend,basic.MagicDefend);
            
            Property.SetPropertyBase(FsUnitPropertyType.PhysicsDmgPct,basic.PhysicsDmgPct);
            Property.SetPropertyBase(FsUnitPropertyType.PhysicsDefPct,basic.PhysicsDefPct);
            Property.SetPropertyBase(FsUnitPropertyType.MagicDmgPct,basic.MagicDmgPct);
            Property.SetPropertyBase(FsUnitPropertyType.MagicDefPct,basic.MagicDefPct);
            Property.SetPropertyBase(FsUnitPropertyType.AllDmgPct,basic.AllDmgPct);
            Property.SetPropertyBase(FsUnitPropertyType.AllDefPct,basic.AllDefPct);


            Property.SetPropertyBase(FsUnitPropertyType.CriticalPct,basic.CriticalPct);
            Property.SetPropertyBase(FsUnitPropertyType.CriticalBonusPct,basic.CriticalBonus);
            Property.SetPropertyBase(FsUnitPropertyType.CriticalPctDef,basic.CriticalPctDef);

            Property.SetPropertyBase(FsUnitPropertyType.AccuratePct,basic.Accurate);
            Property.SetPropertyBase(FsUnitPropertyType.DodgePct,basic.Dodge);
            
            Property.SetPropertyBase(FsUnitPropertyType.CauseHealPct,basic.CauseHealPct);
            Property.SetPropertyBase(FsUnitPropertyType.GetHealPct,basic.GetHealPct);
            Property.SetPropertyBase(FsUnitPropertyType.EffectAccuratePct, basic.EffectAccuratePct);
            Property.SetPropertyBase(FsUnitPropertyType.EffectDefPct, basic.EffectDefPct);
            // Property.SetPropertyBase(FsUnitPropertyType.AttackRange,(int) (basic.AttackRange*100));
            // Property.SetPropertyBase(FsUnitPropertyType.MoveSpeed,(int) (basic.MoveSpeed*100));
            Property.SetPropertyBase(FsUnitPropertyType.AttackInterval,basic.AttackInterval);
            Property.SetPropertyBase(FsUnitPropertyType.AttackSpdPct,basic.AttackSpeed);
            Property.SetPropertyBase(FsUnitPropertyType.Level,basic.Level);
            Property.SetPropertyBase(FsUnitPropertyType.Star,basic.Star);
            Property.SetPropertyBase(FsUnitPropertyType.MpRecoverRate,basic.MpRecoverRate);
            
            HpPercent = 1f;
            MpPercent = 0.5f;
        }

        private void PropertyChangeCallback(FsUnitPropertyType propertyType, int last, int value)
        {
            //资源类最大值属性变化时 应该保留当前百分比
            switch (propertyType)
            {
                case FsUnitPropertyType.HpMax:
                    if (last != 0)
                    {
                        var hpPct = _hpCurrent * 1f / last;
                        HpPercent = hpPct;
                    }
                    break;
                case FsUnitPropertyType.MpMax:
                    if (last != 0)
                    {
                        var mpPct = _mpCurrent * 1f / last;
                        MpPercent = mpPct;
                    }
                    break;
                case FsUnitPropertyType.MoveSpeed:
                    this.MoveService?.UpdateMoveSpeed(value);
                    break;
                case FsUnitPropertyType.AttackSpdPct:
                    this.CurrentAttackTimeScaler = 1f + value / 1000f;
                    // 如果当前正在普通攻击技能状态，实时更新动画速度
                    // 单位移除时 UnitAI 会先清理 SkillHandler；体系卡属性随后回退仍会触发本回调。
                    // 回放重算的清理顺序尤其容易进入此分支，因此 SkillHandler 也必须判空。
                    if (!IsRemoved && UnitAI != null && UnitAI.CurrentBaseState == AIBaseState.Skill && UnitAI.SkillHandler?.CastingSkill?.IsAttackSkill == true)
                    {
                        SetAnimationSpeedMultiplyer(this.CurrentAttackTimeScaler);
                    }
                    break;
            }
        }
        
        /// <summary>
        /// p=100% 代表加速100% 所以返回应该为0.5 让时间缩短一半
        /// </summary>
        /// <param name="p"></param>
        /// <returns></returns>
        private static float SpeedToTimePct(float p)
        {
            if (p == 0) return 1f;
            float abp = Math.Abs(p);
            if (p > 0)
            {
                p = 1 / (1 + abp);
            }
            else
            {
                p = 1 + abp;
            }

            return p;
        }

        #region Resources&Property

        private int _hpCurrent = 0;
        private int _armorCurrent = 0;

        public int HpCurrent
        {
            get { return _hpCurrent; }
            set { _hpCurrent = Mathf.Clamp(value,0,HpMax); }
        }
        public int ArmorCurrent
        {
            get { return _armorCurrent; }
            set { _armorCurrent = Mathf.Clamp(value,0,int.MaxValue); }
        }

        public float HpPercent
        {
            get
            {
                if (HpMax == 0) return 0;
                return HpCurrent*1f/HpMax;
            }
            set
            {
                value = Mathf.Clamp(value,0f,1f);
                HpCurrent = (int) (value * HpMax);
            }
        }

        public float ArmorPercent
        {
            get
            {
                // 护甲条以「护甲上限（HpMax × ArmorMaxPct）」为满格。
                // 英雄对决模式下 HpMax 已 × DuelHpScale、护甲上限已 ÷ 该系数，
                // 分母同样用 HpMax ÷ 系数，避免护甲条永远只有 1/系数的填充。
                var armorRefHp = GetArmorPercentReferenceHp();
                if (armorRefHp == 0) return 0;
                return ArmorCurrent*1f/armorRefHp;
            }
            set
            {
                value = Mathf.Clamp(value,0f,1f);
                ArmorCurrent = (int) (value * GetArmorPercentReferenceHp());
            }
        }

        /// <summary>护甲百分比的分母：普通模式 = HpMax；英雄对决模式 = HpMax ÷ DuelHpScale。</summary>
        private int GetArmorPercentReferenceHp()
        {
            var hpMax = HpMax;
            if (hpMax <= 0) return 0;

            var battle = RefBattle;
            float duelScale = battle != null ? battle.DuelHpScale : 1f;
            if ( duelScale > 0f && !Mathf.Approximately(duelScale, 1f) )
            {
                int scaled = (int)(hpMax / duelScale);
                return scaled > 0 ? scaled : 1;
            }
            return hpMax;
        }
        
        private int _mpCurrent = 0;

        public int MpCurrent
        {
            get { return _mpCurrent; }
            set { _mpCurrent = Mathf.Clamp(value, 0, MpMax); }
        }
        public float MpPercent
        {
            get
            {
                if (MpMax == 0) return 0;
                return MpCurrent*1f/MpMax;
            }
            set
            {
                value = Mathf.Clamp(value,0f,1f);
                MpCurrent = (int) (value * MpMax);
            }
        }
        public int HpMax => Property.Get(FsUnitPropertyType.HpMax);

        public int MpMax => Property.Get(FsUnitPropertyType.MpMax);

        /// <summary>
        /// 行动条（普攻/大招基础 CD）进度 0~1。
        /// 攻击间隔未配置（AttackInterval=0，例如 Hero.xlsx 里写的是已弃用的 18 号属性的怪物）时，
        /// 原式会得到 NaN/Inf，并直接写进状态条 fillAmount（Mathf.Clamp01 不会拦 NaN），这里视为「已就绪」。
        /// </summary>
        public float ActionPercent
        {
            get
            {
                var interval = SkillHandler.GetBaseCoolDownInterval();
                if (interval <= 0f) return 1.0f;
                return 1.0f - SkillHandler.GetBaseCoolDownTimer() / interval;
            }
        }

        /// <summary>
        /// 这个接口只是记录是否是数值上死亡，单位死亡状态切换依然使用IsDead
        /// </summary>
        public bool IsLogicallyDead => HpCurrent <= 0;


        public void ReceiveDamage( FsDamageInfo dmgInfo )
        {
            for ( int i = 0; i < dmgInfo.DmgCnt;  ++ i )
            {
                // 护甲是「第二血条」：先扣护甲，扣空后的溢出部分继续打到 HP（见 Docs/leveldesign/P10关卡怪物属性设计.md 1.2）。
                // 注意：ArmorCurrent 的 setter 会把负值夹成 0，所以溢出量必须先在局部变量里算出来，
                // 否则 `HpCurrent += ArmorCurrent` 拿到的恒为 0，溢出伤害会被静默丢弃（护甲变成一次性无敌）。
                var damage = (int)dmgInfo.FinalDamageList[i];
                if ( ArmorCurrent > 0 )
                {
                    var armorLeft = ArmorCurrent - damage;
                    if ( armorLeft >= 0 )
                    {
                        ArmorCurrent = armorLeft;
                    }
                    else
                    {
                        ArmorCurrent = 0;
                        HpCurrent += armorLeft;   // armorLeft 为负，即溢出伤害
                    }
                }else {
                    HpCurrent -= damage;
                }
            }
            HpCurrent = Mathf.Clamp(HpCurrent,0,HpMax);
        }

        public void ReceiveHeal( FsDamageInfo dmgInfo )
        {
            for ( int i = 0; i < dmgInfo.DmgCnt;  ++ i )
            {
                HpCurrent += (int)dmgInfo.FinalDamageList[i];
            }
            HpCurrent = Mathf.Clamp(HpCurrent,0,HpMax);
        }

        public void ReceiveMp( FsMpUseInfo mpInfo )
        {
            MpCurrent += mpInfo.GetMpChange();

            MpCurrent = Mathf.Clamp( MpCurrent , 0 , MpMax);
            
            // UnityEngine.Debug.Log($"ReceiveMp Type {mpInfo.Type} Change {mpInfo.GetMpChange()} From Skill {mpInfo.Skill.Id} Current MP {MpCurrent}");
        }

        public void ReceiveArmor( FsArmorInfo armorInfo )
        {
            ArmorCurrent += armorInfo.GetFinalArmor();
            ArmorCurrent = Mathf.Clamp( ArmorCurrent , 0 , int.MaxValue);

            // 护甲上限：加甲后立即夹紧（armor ≤ HpMax × ArmorMaxPct），
            // 保证护甲实时不超上限、护甲条 UI 与本回合内的 [ARM] 加甲口径一致。
            RefBattle?.GlobalDynamicService?.ApplyArmorCap(this);
        }

        /// <summary>
        /// 清空护甲（波次结束由单位状态机 SState_FinishWave、死亡由 SetDead 调用）。
        ///
        /// 【不触发事件】直接置 0，不走 ARM 结算与 GE_AnyUnitArmorBefore/After 事件链，
        /// 因此不会触发「有护甲时反击」这类护甲触发器，也不会产生护甲飘字。
        /// 【与破甲的区别】破甲走 ReceiveDamage：扣穿后溢出回填 HP 并置 0；这里是账目清零，不涉及 HP。
        /// </summary>
        public void ClearArmor()
        {
            _armorCurrent = 0;
        }

        // public void AddBuff( FsBattleLogic battle, FsBuffCastInfo buffInfo )
        // {
        //     for ( int i = 0; i < buffInfo.BuffCnt;  ++ i )
        //     {
        //         if ( buffInfo.castBuffIncrease[i] > 0 )
        //         {
        //             BuffHandler.AddBuff(battle, buffInfo.Source,null,buffInfo.FinalBuffKey,buffInfo.castBuffIncrease[i],buffInfo.FinalLastTime);

        //         }
        //     }

        // }

        
        public void AddBuff( FsBattleLogic battle, FsCmd cmd , FsBuffCastInfo parentInfo , FsBuffSingleCasterInfo buffInfo )
        {
            BuffHandler.AddBuff(battle, cmd, parentInfo, buffInfo);
        }

        #endregion
    }
}
