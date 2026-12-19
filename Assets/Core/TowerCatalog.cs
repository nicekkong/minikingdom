using System;
using System.Collections.Generic;

namespace MiniKingdom.Core
{
    public enum TowerKind { Archer, Catapult }

    public enum Tier { Base, Reinforced, BranchA, BranchB, FinalA, FinalB }

    public enum TargetPriority { First, Strongest, Closest }

    /// <summary>타워 한 단계의 능력치. 값이 0이면 그 능력이 없다.</summary>
    public class TowerStats
    {
        public readonly float Range;
        public readonly float MinRange;
        public readonly float Damage;
        public readonly float Interval;
        public readonly float Splash;
        public readonly float Stun;
        public readonly float FireDps;
        public readonly float FireTime;
        /// <summary>한 번 공격에 쏘는 화살 수. 1이면 단발.</summary>
        public readonly int Burst;

        public TowerStats(float range, float damage, float interval, float minRange = 0f, float splash = 0f,
            float stun = 0f, float fireDps = 0f, float fireTime = 0f, int burst = 1)
        {
            Range = range;
            MinRange = minRange;
            Damage = damage;
            Interval = interval;
            Splash = splash;
            Stun = stun;
            FireDps = fireDps;
            FireTime = fireTime;
            Burst = burst;
        }
    }

    /// <summary>타워 수치표. 비용은 그 단계로 올라가는 값이다.</summary>
    public static class TowerCatalog
    {
        public const float Radius = 0.55f;
        public const float ArrowSpeed = 12f;
        public const float BurstInterval = 0.08f;
        public const float BoulderFlightTime = 0.8f;
        const float CatapultMinRange = 1.0f;

        static readonly int[] ArcherCost = { 100, 80, 150, 160, 260, 280 };
        static readonly int[] CatapultCost = { 150, 110, 190, 180, 320, 300 };

        // Tier enum 순서: Base, Reinforced, BranchA, BranchB, FinalA, FinalB
        static readonly TowerStats[] Archer =
        {
            new TowerStats(range: 3.0f, damage: 7f, interval: 0.7f),
            new TowerStats(range: 3.8f, damage: 16f, interval: 0.65f),
            new TowerStats(range: 3.8f, damage: 15f, interval: 0.9f, burst: 3),
            new TowerStats(range: 6.0f, damage: 60f, interval: 1.2f),
            new TowerStats(range: 4.0f, damage: 18f, interval: 0.9f, burst: 5),
            new TowerStats(range: 7.0f, damage: 130f, interval: 1.1f),
        };

        static readonly TowerStats[] Catapult =
        {
            new TowerStats(range: 4.0f, damage: 18f, interval: 2.4f, minRange: CatapultMinRange, splash: 1.0f),
            new TowerStats(range: 4.2f, damage: 32f, interval: 2.2f, minRange: CatapultMinRange, splash: 1.3f),
            new TowerStats(range: 4.2f, damage: 60f, interval: 2.4f, minRange: CatapultMinRange, splash: 1.4f, stun: 0.6f),
            new TowerStats(range: 4.4f, damage: 32f, interval: 2.2f, minRange: CatapultMinRange, splash: 1.3f, fireDps: 14f, fireTime: 3f),
            new TowerStats(range: 4.5f, damage: 120f, interval: 2.4f, minRange: CatapultMinRange, splash: 1.7f, stun: 1.0f),
            new TowerStats(range: 4.8f, damage: 45f, interval: 2.1f, minRange: CatapultMinRange, splash: 1.6f, fireDps: 28f, fireTime: 4f),
        };

        public static TowerStats Stats(TowerKind kind, Tier tier) => Table(kind)[Index(tier)];

        public static int Cost(TowerKind kind, Tier tier) =>
            (kind == TowerKind.Archer ? ArcherCost : CatapultCost)[Index(tier)];

        static readonly Tier[] None = new Tier[0];
        static readonly Tier[] ToReinforced = { Tier.Reinforced };
        static readonly Tier[] ToBranches = { Tier.BranchA, Tier.BranchB };
        static readonly Tier[] ToFinalA = { Tier.FinalA };
        static readonly Tier[] ToFinalB = { Tier.FinalB };

        /// <summary>한 단계에서 바로 올라갈 수 있는 다음 단계들. 끝 단계는 비어 있다.</summary>
        public static IReadOnlyList<Tier> NextTiers(Tier tier)
        {
            switch (tier)
            {
                case Tier.Base: return ToReinforced;
                case Tier.Reinforced: return ToBranches;
                case Tier.BranchA: return ToFinalA;
                case Tier.BranchB: return ToFinalB;
                default: return None;
            }
        }

        static TowerStats[] Table(TowerKind kind) => kind == TowerKind.Archer ? Archer : Catapult;

        static int Index(Tier tier)
        {
            int i = (int)tier;
            if (i < 0 || i >= ArcherCost.Length) throw new ArgumentOutOfRangeException(nameof(tier));
            return i;
        }
    }
}
