using System;
using System.Collections.Generic;

namespace FrameSyncBattle
{
    /// <summary>Damage and healing measure actual HP changes. Damage taken includes armor consumed by enemy hits.</summary>
    public readonly struct BattleHeroReport
    {
        public int HeroId { get; }
        public int SlotId { get; }
        public long Damage { get; }
        public long Healing { get; }
        public long DamageTaken { get; }
        public bool IsDead { get; }

        internal BattleHeroReport(int heroId, int slotId, long damage, long healing, long damageTaken, bool isDead)
        {
            HeroId = heroId;
            SlotId = slotId;
            Damage = damage;
            Healing = healing;
            DamageTaken = damageTaken;
            IsDead = isDead;
        }
    }

    /// <summary>One immutable entry in the whole-battle player damage ranking.</summary>
    public sealed class BattleHeroDamage
    {
        public int HeroId { get; }
        public int SlotId { get; }
        public long Damage { get; }

        internal BattleHeroDamage(int heroId, int slotId, long damage)
        {
            HeroId = heroId;
            SlotId = slotId;
            Damage = damage;
        }
    }

    /// <summary>
    /// Detached result data: deaths, entity removal and subsequent battle cleanup cannot change it.
    /// TotalDamage includes the entire attributed player roster, not just the visible top three.
    /// </summary>
    public sealed class BattleDamageSnapshot
    {
        public bool IsInitialized { get; }
        public IReadOnlyList<BattleHeroDamage> RankedHeroes { get; }
        public long TotalDamage { get; }

        internal BattleDamageSnapshot(bool initialized, List<BattleHeroDamage> heroes, long totalDamage)
        {
            IsInitialized = initialized;
            RankedHeroes = heroes.AsReadOnly();
            TotalDamage = totalDamage;
        }
    }

    /// <summary>
    /// Tracks damage and healing across waves. Each hit is observed immediately after
    /// ReceiveDamage, before reactive equipment, triggers or death cleanup.
    /// </summary>
    public sealed class BattleDamageStatistics
    {
        private sealed class HeroTotal
        {
            public int HeroId;
            public int SlotId;
            public int RegistrationOrder;
            public long Damage;
            public long HpDamage;
            public long Healing;
            public long DamageTaken;
            public bool IsDead;
        }

        private readonly Dictionary<FsUnitLogic, HeroTotal> roster = new Dictionary<FsUnitLogic, HeroTotal>();
        private int reportVersion;

        public int ReportVersion
        {
            get { RefreshDeathStates(); return reportVersion; }
        }

        private void RefreshDeathStates()
        {
            if (FrozenSnapshot != null) return;
            foreach (var pair in roster)
            {
                bool dead = pair.Key.IsDead;
                if (dead == pair.Value.IsDead) continue;
                pair.Value.IsDead = dead;
                reportVersion++;
            }
        }

        /// <summary>Copies value snapshots into a reusable view buffer. Reading never freezes the battle.</summary>
        public void CopyReportTo(List<BattleHeroReport> rows)
        {
            RefreshDeathStates();
            rows.Clear();
            foreach (var hero in roster.Values)
                rows.Add(new BattleHeroReport(hero.HeroId, hero.SlotId, hero.HpDamage, hero.Healing,
                    hero.DamageTaken, hero.IsDead));
        }
        public bool IsInitialized { get; private set; }
        public BattleDamageSnapshot FrozenSnapshot { get; private set; }

        /// <summary>Called only when a new battle is initialized, never at a wave boundary.</summary>
        public void Reset()
        {
            roster.Clear();
            reportVersion++;
            IsInitialized = false;
            FrozenSnapshot = null;
        }

        public void BeginBattle()
        {
            Reset();
            IsInitialized = true;
        }

        /// <summary>
        /// Registers the initial player formation, including heroes that later deal zero damage.
        /// Use the original deployment slot, not a position changed by melee movement.
        /// </summary>
        public void RegisterHero(FsUnitLogic unit, int heroId, int slotId)
        {
            if (!IsInitialized || FrozenSnapshot != null || unit == null || heroId <= 0
                || unit.TeamID != BattleUnitTeam.Player || unit.IsTeamHost || roster.ContainsKey(unit)) return;

            roster.Add(unit, new HeroTotal
            {
                HeroId = heroId,
                SlotId = slotId,
                RegistrationOrder = roster.Count
            });
            reportVersion++;
        }

        /// <summary>
        /// DOT uses DamageInfo.Source (the original applier). Summons use their explicit DamageOwner
        /// chain; unknown environment/team sources are excluded instead of guessing by HeroId.
        /// Source objects remain valid for attribution after their death or removal.
        /// </summary>
        public void RecordDamage(FsDamageInfo info, int hpBefore, int armorBefore)
        {
            if (!IsInitialized || FrozenSnapshot != null || info == null || info.Target == null
                || info.IsHeal()
                || info.HasProcessTags(FsDamageInfoProcessTag.IsHeal)) return;

            var target = info.Target;
            var reportSource = info.GetReportSource();
            long hpLoss = Math.Max(0L, (long)hpBefore - target.HpCurrent);
            long armorLoss = Math.Max(0L, (long)armorBefore - target.ArmorCurrent);
            long totalLoss = hpLoss + armorLoss;
            if (target.TeamID == BattleUnitTeam.Player)
            {
                if (totalLoss > 0 && reportSource != null && IsEnemy(reportSource.TeamID) && roster.TryGetValue(target, out var defender))
                {
                    defender.DamageTaken = AddPositive(defender.DamageTaken, totalLoss);
                    reportVersion++;
                }
                return;
            }
            if (!IsEnemy(target.TeamID)) return;

            // Victory keeps its original combat-source and HP + armor rules.
            var victoryOwner = FindOwner(info.Source);
            if (victoryOwner != null)
            {
                victoryOwner.Damage = AddPositive(victoryOwner.Damage, totalLoss);
            }
            if (hpLoss == 0) return;
            var reportOwner = ReferenceEquals(reportSource, info.Source) ? victoryOwner : FindOwner(reportSource);
            if (reportOwner != null)
            {
                reportOwner.HpDamage = AddPositive(reportOwner.HpDamage, hpLoss);
                reportVersion++;
            }
        }

        private static bool IsEnemy(BattleUnitTeam team)
        {
            return team == BattleUnitTeam.Enermy || team == BattleUnitTeam.Enermy2;
        }

        public void RecordHealing(FsUnitLogic source, FsUnitLogic target, int hpBefore)
        {
            if (!IsInitialized || FrozenSnapshot != null || target == null ||
                target.TeamID != BattleUnitTeam.Player || target.HpCurrent <= hpBefore) return;
            var owner = FindOwner(source);
            if (owner == null) return;
            owner.Healing = AddPositive(owner.Healing, (long)target.HpCurrent - hpBefore);
            reportVersion++;
        }

        private HeroTotal FindOwner(FsUnitLogic source)
        {
            var hero = ResolveReportHero(source);
            return hero != null ? roster[hero] : null;
        }

        public FsUnitLogic ResolveReportHero(FsUnitLogic source)
        {
            // Bound malformed/cyclic owner chains without allocating a collection on every hit.
            for (int depth = 0; source != null && depth < 32; depth++)
            {
                if (source.TeamID != BattleUnitTeam.Player || source.IsTeamHost) return null;
                if (roster.ContainsKey(source)) return source;
                source = source.Data?.DamageOwner;
            }
            return null;
        }

        /// <summary>Idempotent; called before the final battle event can open a result page.</summary>
        public BattleDamageSnapshot Freeze()
        {
            if (FrozenSnapshot != null) return FrozenSnapshot;
            RefreshDeathStates();

            var totals = new List<HeroTotal>(roster.Values);
            totals.Sort((left, right) =>
            {
                int byDamage = right.Damage.CompareTo(left.Damage);
                if (byDamage != 0) return byDamage;
                int bySlot = left.SlotId.CompareTo(right.SlotId);
                return bySlot != 0 ? bySlot : left.RegistrationOrder.CompareTo(right.RegistrationOrder);
            });

            long total = 0;
            var heroes = new List<BattleHeroDamage>(totals.Count);
            foreach (var hero in totals)
            {
                total = AddPositive(total, hero.Damage);
                heroes.Add(new BattleHeroDamage(hero.HeroId, hero.SlotId, hero.Damage));
            }
            FrozenSnapshot = new BattleDamageSnapshot(IsInitialized, heroes, total);
            return FrozenSnapshot;
        }

        private static long AddPositive(long current, long value)
        {
            return value > long.MaxValue - current ? long.MaxValue : current + value;
        }
    }
}
