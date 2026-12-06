#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Game.Hotfix;

namespace FrameSyncBattle
{
    /// <summary>
    /// P10 Editor 战斗审计。
    /// 只记录正式战斗逻辑已经算出的值，不参与任何战斗计算，不进入正式包。
    /// </summary>
    public static class P10BattleAuditTrace
    {
        public sealed class ModifierRecord
        {
            public int Frame;
            public string SourceSkillKey;
            public string Target;
            public int ParamX;
            public int ValueA;
            public int ValueB;
            public int Delta;
            public int Before;
            public int After;
        }

        public sealed class SkillSnapshot
        {
            public string Key;
            public string Type;
        }

        public sealed class BuffSnapshot
        {
            public string Key;
            public string Id;
            public int Count;
            public int MaxLayerCount;
            public int ExtraValuePct;
        }

        public sealed class UnitSnapshot
        {
            public string UnitId;
            public string DisplayName;
            public int HeroId;
            public string Team;
            public string Position;
            public int Hp;
            public int Mp;
            public int Armor;
            public readonly Dictionary<FsUnitPropertyType, int> Properties = new Dictionary<FsUnitPropertyType, int>();
            public readonly List<SkillSnapshot> Skills = new List<SkillSnapshot>();
            public readonly List<BuffSnapshot> Buffs = new List<BuffSnapshot>();
            public readonly List<string> SelectionKeys = new List<string>();
        }

        public sealed class DamageRecord
        {
            public long Id;
            public int Frame;
            public DateTime Time;
            public bool Completed;
            public string SkillKey;
            public string SourceUnitId;
            public string SourceName;
            public int SourceHeroId;
            public string TargetUnitId;
            public string TargetName;
            public int TargetHeroId;
            public bool IsHeal;
            public P10PropType PropType;
            public int ConfigVarPct;
            public int ConfigDmgCnt;
            public FsDamageType DamageType;
            public FsDamageInfoTag Tags;
            public float InitialDamageBase;
            public float InitialMainValue;
            public float InitialValuePct;
            public int InitialDmgCnt;
            public float DamageBase;
            public float MainValue;
            public float ValuePct;
            public int ExtraSelfValue;
            public int ExtraValuePct;
            public int ValueAdd;
            public int ExtraFlatDamage;
            public int ActualDmgCnt;
            public int ExtraDmgCnt;
            public int ExtraDamageBase;
            public int ExtraCriticalPct;
            public int ExtraCriticalBonus;
            public int ExtraAccurate;
            public int ExtraPhysicsDmgPct;
            public int ExtraMagicDmgPct;
            public int ExtraAllDmgPct;
            public int ExtraDefend;
            public int ExtraMagicDefend;
            public int ExtraCriticalPctDef;
            public int ExtraDodge;
            public int ExtraPhysicsDefPct;
            public int ExtraMagicDefPct;
            public int ExtraAllDefPct;
            public int ExtraDefReduce;
            public int DamageAddByStep;
            public int ExtraCauseHealPct;
            public int ExtraGetHealPct;
            public int SuperCritMark;
            public int MagicIncExp;
            public int HpBefore;
            public int HpAfter;
            public int ArmorBefore;
            public int ArmorAfter;
            public float CalculatedTotal;
            public readonly List<float> FinalValues = new List<float>();
            public readonly List<FsDamageInfoProcessTag> ProcessTags = new List<FsDamageInfoProcessTag>();
            public UnitSnapshot SourceSnapshot;
            public UnitSnapshot TargetSnapshot;
            public UnitSnapshot TargetAfterSnapshot;
            public readonly List<string> GlobalSelectionKeys = new List<string>();
            public readonly List<ModifierRecord> Modifiers = new List<ModifierRecord>();

            public int AppliedHpDelta => IsHeal ? HpAfter - HpBefore : HpBefore - HpAfter;
            public int AppliedArmorDelta => IsHeal ? 0 : ArmorBefore - ArmorAfter;
            public int AppliedTotal => AppliedHpDelta + AppliedArmorDelta;

            public bool HasCritical
            {
                get
                {
                    for (int i = 0; i < ProcessTags.Count; i++)
                    {
                        if ((ProcessTags[i] & FsDamageInfoProcessTag.IsCritical) != 0) return true;
                    }
                    return false;
                }
            }

            public bool HasMiss
            {
                get
                {
                    if (ProcessTags.Count == 0) return false;
                    for (int i = 0; i < ProcessTags.Count; i++)
                    {
                        if ((ProcessTags[i] & FsDamageInfoProcessTag.IsMiss) == 0) return false;
                    }
                    return true;
                }
            }
        }

        private static readonly List<DamageRecord> s_Records = new List<DamageRecord>();
        private static readonly Dictionary<FsDamageInfo, DamageRecord> s_ActiveByInfo = new Dictionary<FsDamageInfo, DamageRecord>();
        private static FsBattleLogic s_Battle;
        private static long s_NextId;
        private const int Capacity = 2000;

        private static readonly FsUnitPropertyType[] AuditProperties =
        {
            FsUnitPropertyType.HpMax,
            FsUnitPropertyType.MpMax,
            FsUnitPropertyType.Attack,
            FsUnitPropertyType.MagicAttack,
            FsUnitPropertyType.Defend,
            FsUnitPropertyType.MagicDefend,
            FsUnitPropertyType.PhysicsDmgPct,
            FsUnitPropertyType.PhysicsDefPct,
            FsUnitPropertyType.MagicDmgPct,
            FsUnitPropertyType.MagicDefPct,
            FsUnitPropertyType.AllDmgPct,
            FsUnitPropertyType.AllDefPct,
            FsUnitPropertyType.AttackSpdPct,
            FsUnitPropertyType.AttackInterval,
            FsUnitPropertyType.CriticalPct,
            FsUnitPropertyType.CriticalBonusPct,
            FsUnitPropertyType.CriticalPctDef,
            FsUnitPropertyType.AccuratePct,
            FsUnitPropertyType.DodgePct,
            FsUnitPropertyType.CauseHealPct,
            FsUnitPropertyType.GetHealPct,
            FsUnitPropertyType.EffectAccuratePct,
            FsUnitPropertyType.EffectDefPct,
            FsUnitPropertyType.MpRecoverRate,
            FsUnitPropertyType.Level,
            FsUnitPropertyType.Star,
        };

        public static IReadOnlyList<DamageRecord> Records => s_Records;
        // Stream completed evidence before the bounded editor history drops it.
        // Subscribers must not mutate battle state. Standalone audit consumers
        // unsubscribe at the end of each run.
        public static event Action<FsBattleLogic, DamageRecord> RecordCompleted;

        public static void Clear()
        {
            s_Records.Clear();
            s_ActiveByInfo.Clear();
            s_Battle = null;
            s_NextId = 0;
        }

        public static long BeginDamage(FsBattleLogic battle, FsDamageInfo info)
        {
            if (battle == null || info == null || info.Target == null) return 0;

            if (!ReferenceEquals(s_Battle, battle))
            {
                s_Records.Clear();
                s_ActiveByInfo.Clear();
                s_Battle = battle;
                s_NextId = 0;
            }

            var record = new DamageRecord
            {
                Id = ++s_NextId,
                Frame = battle.FrameIndex,
                Time = DateTime.Now,
                SkillKey = info.Skill?.Key ?? string.Empty,
                SourceUnitId = info.Source?.Data?.Id ?? string.Empty,
                SourceName = info.Source?.DisplayName ?? string.Empty,
                SourceHeroId = info.Source?.HeroId ?? 0,
                TargetUnitId = info.Target.Data?.Id ?? string.Empty,
                TargetName = info.Target.DisplayName ?? string.Empty,
                TargetHeroId = info.Target.HeroId,
                PropType = info.DamageBasePropType,
                ConfigVarPct = info.VarPct,
                ConfigDmgCnt = info.InitDmgCnt,
                DamageType = info.DamageType,
                Tags = info.Tags,
                InitialDamageBase = info.DamageBase,
                InitialMainValue = info.MainValue,
                InitialValuePct = info.ValuePct,
                InitialDmgCnt = info.DmgCnt,
                HpBefore = info.Target.HpCurrent,
                ArmorBefore = info.Target.ArmorCurrent,
            };

            var selected = battle.GetSelectedSkillKeys();
            if (selected != null)
            {
                foreach (var key in selected)
                {
                    if (!string.IsNullOrEmpty(key)) record.GlobalSelectionKeys.Add(key);
                }
                record.GlobalSelectionKeys.Sort(StringComparer.Ordinal);
            }

            s_Records.Add(record);
            s_ActiveByInfo[info] = record;
            Trim();
            return record.Id;
        }

        public static void CaptureBeforeApply(FsBattleLogic battle, FsDamageInfo info)
        {
            if (!TryGet(info, out var record)) return;

            record.IsHeal = info.IsHeal();
            record.DamageBase = info.DamageBase;
            record.MainValue = info.MainValue;
            record.ValuePct = info.ValuePct;
            record.ExtraSelfValue = info.ExtraSelfValue;
            record.ExtraValuePct = info.ExtraValuePct;
            record.ValueAdd = info.ValueAdd;
            record.ExtraFlatDamage = info.ExtraFlatDamage;
            record.ActualDmgCnt = info.DmgCnt;
            record.ExtraDmgCnt = info.ExtraDmgCnt;
            record.ExtraDamageBase = info.ExtraDamageBase;
            record.ExtraCriticalPct = info.ExtraCriticalPct;
            record.ExtraCriticalBonus = info.ExtraCriticalBonus;
            record.ExtraAccurate = info.ExtraAccurate;
            record.ExtraPhysicsDmgPct = info.ExtraPhysicsDmgPct;
            record.ExtraMagicDmgPct = info.ExtraMagicDmgPct;
            record.ExtraAllDmgPct = info.ExtraAllDmgPct;
            record.ExtraDefend = info.ExtraDefend;
            record.ExtraMagicDefend = info.ExtraMagicDefend;
            record.ExtraCriticalPctDef = info.ExtraCriticalPctDef;
            record.ExtraDodge = info.ExtraDodge;
            record.ExtraPhysicsDefPct = info.ExtraPhysicsDefPct;
            record.ExtraMagicDefPct = info.ExtraMagicDefPct;
            record.ExtraAllDefPct = info.ExtraAllDefPct;
            record.ExtraDefReduce = info.ExtraDefReduce;
            record.DamageAddByStep = info.DamageAddByStep;
            record.ExtraCauseHealPct = info.ExtraCauseHealPct;
            record.ExtraGetHealPct = info.ExtraGetHealPct;
            record.SuperCritMark = info.SuperCritMark;
            record.MagicIncExp = info.MagicIncExp;
            record.HpBefore = info.Target?.HpCurrent ?? record.HpBefore;
            record.ArmorBefore = info.Target?.ArmorCurrent ?? record.ArmorBefore;

            record.FinalValues.Clear();
            if (info.FinalDamageList != null)
            {
                for (int i = 0; i < info.FinalDamageList.Length; i++) record.FinalValues.Add(info.FinalDamageList[i]);
                record.CalculatedTotal = info.FinalDamageList.Sum();
            }

            record.ProcessTags.Clear();
            if (info.ProcessTagsList != null)
            {
                for (int i = 0; i < info.ProcessTagsList.Length; i++) record.ProcessTags.Add(info.ProcessTagsList[i]);
            }

            record.SourceSnapshot = CaptureUnit(info.Source);
            record.TargetSnapshot = CaptureUnit(info.Target);
        }

        public static void Complete(FsBattleLogic battle, FsDamageInfo info)
        {
            if (!TryGet(info, out var record)) return;
            record.HpAfter = info.Target?.HpCurrent ?? record.HpBefore;
            record.ArmorAfter = info.Target?.ArmorCurrent ?? record.ArmorBefore;
            record.TargetAfterSnapshot = CaptureUnit(info.Target);
            record.Completed = true;
            s_ActiveByInfo.Remove(info);
            RecordCompleted?.Invoke(battle, record);
        }

        public static void RecordModifier(FsBattleLogic battle, FsDamageInfo info, SkillBase sourceSkill, string target, int paramX, int valueA, int valueB, int delta, int before, int after)
        {
            if (!TryGet(info, out var record)) return;
            record.Modifiers.Add(new ModifierRecord { Frame = battle?.FrameIndex ?? record.Frame, SourceSkillKey = sourceSkill?.Key ?? string.Empty, Target = target ?? string.Empty, ParamX = paramX, ValueA = valueA, ValueB = valueB, Delta = delta, Before = before, After = after });
        }

        public static int GetModifierValue(FsDamageInfo info, DamageInfoModifierTarget target)
        {
            if (info == null) return 0;

            switch (target)
            {
                case DamageInfoModifierTarget.DamagePct: return info.ExtraValuePct;
                case DamageInfoModifierTarget.DmgCnt: return info.ExtraDmgCnt;
                case DamageInfoModifierTarget.DmgAdd: return info.ValueAdd;
                case DamageInfoModifierTarget.DirectValueAdd: return info.ExtraFlatDamage;
                case DamageInfoModifierTarget.ExtraCriticalPct: return info.ExtraCriticalPct;
                case DamageInfoModifierTarget.ExtraCriticalBonus: return info.ExtraCriticalBonus;
                case DamageInfoModifierTarget.ExtraAccurate: return info.ExtraAccurate;
                case DamageInfoModifierTarget.ExtraDamageBase: return info.ExtraDamageBase;
                case DamageInfoModifierTarget.ExtraPhysicsDmgPct: return info.ExtraPhysicsDmgPct;
                case DamageInfoModifierTarget.ExtraMagicDmgPct: return info.ExtraMagicDmgPct;
                case DamageInfoModifierTarget.ExtraAllDmgPct: return info.ExtraAllDmgPct;
                case DamageInfoModifierTarget.ExtraEffectAccurate: return info.ExtraEffectAccurate;
                case DamageInfoModifierTarget.ModifyDamageByStep: return info.DamageAddByStep;
                case DamageInfoModifierTarget.ExtraCauseHealPct: return info.ExtraCauseHealPct;
                case DamageInfoModifierTarget.ExtraDefend: return info.ExtraDefend;
                case DamageInfoModifierTarget.ExtraMagicDefend: return info.ExtraMagicDefend;
                case DamageInfoModifierTarget.ExtraCriticalPctDef: return info.ExtraCriticalPctDef;
                case DamageInfoModifierTarget.ExtraDodge: return info.ExtraDodge;
                case DamageInfoModifierTarget.ExtraPhysicsDefPct: return info.ExtraPhysicsDefPct;
                case DamageInfoModifierTarget.ExtraMagicDefPct: return info.ExtraMagicDefPct;
                case DamageInfoModifierTarget.ExtraAllDefPct: return info.ExtraAllDefPct;
                case DamageInfoModifierTarget.ExtraDefReduce: return info.ExtraDefReduce;
                case DamageInfoModifierTarget.ExtraGetHealPct: return info.ExtraGetHealPct;
                case DamageInfoModifierTarget.ExtraSelfValue: return info.ExtraSelfValue;
                case DamageInfoModifierTarget.SuperCritMark: return info.SuperCritMark;
                case DamageInfoModifierTarget.MagicIncExpAdd: return info.MagicIncExp;
                default: return 0;
            }
        }

        public static DamageRecord Get(long id)
        {
            for (int i = s_Records.Count - 1; i >= 0; i--)
            {
                if (s_Records[i].Id == id) return s_Records[i];
            }
            return null;
        }

        private static bool TryGet(FsDamageInfo info, out DamageRecord record)
        {
            record = null;
            return info != null && s_ActiveByInfo.TryGetValue(info, out record);
        }

        private static UnitSnapshot CaptureUnit(FsUnitLogic unit)
        {
            if (unit == null || unit.Data == null) return null;

            var result = new UnitSnapshot
            {
                UnitId = unit.Data.Id,
                DisplayName = unit.DisplayName ?? unit.Data.Id,
                HeroId = unit.HeroId,
                Team = unit.TeamID.ToString(),
                Position = SafePosition(unit),
                Hp = unit.HpCurrent,
                Mp = unit.MpCurrent,
                Armor = unit.ArmorCurrent,
            };

            if (unit.Property != null)
            {
                for (int i = 0; i < AuditProperties.Length; i++)
                {
                    var type = AuditProperties[i];
                    result.Properties[type] = unit.Property.Get(type);
                }
            }

            if (unit.SkillHandler != null)
            {
                var skills = unit.SkillHandler.GetSkills();
                if (skills != null)
                {
                    foreach (var skill in skills)
                    {
                        if (skill == null || string.IsNullOrEmpty(skill.Key)) continue;
                        result.Skills.Add(new SkillSnapshot { Key = skill.Key, Type = skill.SkillType.ToString() });
                    }
                }

                var selections = unit.SkillHandler.GetAllSkillSelectionId();
                if (selections != null)
                {
                    foreach (var key in selections)
                    {
                        if (!string.IsNullOrEmpty(key)) result.SelectionKeys.Add(key);
                    }
                }
            }

            if (unit.BuffHandler != null)
            {
                unit.BuffHandler.ForEachBuff(buff =>
                {
                    if (buff == null) return;
                    result.Buffs.Add(new BuffSnapshot { Key = string.IsNullOrEmpty(buff.RuntimeKey) ? buff.Id : buff.RuntimeKey, Id = buff.Id, Count = buff.Count, MaxLayerCount = buff.MaxLayerCount, ExtraValuePct = buff.ExtraValuePct });
                });
            }

            result.Skills.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.Ordinal));
            result.Buffs.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.Ordinal));
            result.SelectionKeys.Sort(StringComparer.Ordinal);
            return result;
        }

        private static string SafePosition(FsUnitLogic unit)
        {
            try { return unit.PositionID.Display; }
            catch { return "-"; }
        }

        private static void Trim()
        {
            if (s_Records.Count <= Capacity) return;
            s_Records.RemoveRange(0, s_Records.Count - Capacity);
        }
    }
}
#endif
