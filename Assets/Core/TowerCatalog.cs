using System;
using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>순서는 저장 형식이 쓰므로 바꾸지 않고, 새 종류는 끝에 붙인다. Barracks는 '훈련소'다.</summary>
    public enum TowerKind { Archer, Catapult, Magic, Frost, Mine, Barracks }

    /// <summary>공격이 적에게 닿는 방식. None은 공격하지 않는다.</summary>
    public enum AttackStyle { Arrow, Boulder, Bolt, Beam, Pulse, None }

    /// <summary>갑옷은 물리 피해만 줄인다.</summary>
    public enum DamageType { Physical, Magic }

    /// <summary>순서는 저장 형식이 쓰므로 바꾸거나 중간에 끼워 넣지 않는다.</summary>
    public enum Tier { Base, Reinforced, BranchA, BranchB, FinalA, FinalB }

    /// <summary>순서는 저장 형식이 쓰므로 바꾸거나 중간에 끼워 넣지 않는다.</summary>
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
        /// <summary>번개가 튀는 수.</summary>
        public readonly int Chain;
        public readonly float ChainRange;
        /// <summary>튈 때마다 피해에 곱하는 값.</summary>
        public readonly float ChainFalloff;
        /// <summary>광선 배율이 초당 늘어나는 양. 광선의 Damage는 초당 피해이고 Interval은 0(끊김 없음)이다.</summary>
        public readonly float BeamRamp;
        public readonly float BeamMax;
        /// <summary>적의 속도를 줄이는 비율 0~1.</summary>
        public readonly float Slow;
        public readonly float SlowTime;
        public readonly float FreezeEvery;
        public readonly float FreezeTime;
        /// <summary>느려진 적이 더 받는 피해 비율.</summary>
        public readonly float Vulnerable;
        /// <summary>웨이브마다 버는 금화.</summary>
        public readonly int Income;
        /// <summary>사거리 안에서 쓰러진 적에게 더 받는 금화.</summary>
        public readonly int Bounty;

        public TowerStats(float range, float damage, float interval, float minRange = 0f, float splash = 0f,
            float stun = 0f, float fireDps = 0f, float fireTime = 0f, int burst = 1,
            int chain = 0, float chainRange = 0f, float chainFalloff = 1f, float beamRamp = 0f, float beamMax = 0f,
            float slow = 0f, float slowTime = 0f, float freezeEvery = 0f, float freezeTime = 0f, float vulnerable = 0f,
            int income = 0, int bounty = 0)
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
            Chain = chain;
            ChainRange = chainRange;
            ChainFalloff = chainFalloff;
            BeamRamp = beamRamp;
            BeamMax = beamMax;
            Slow = slow;
            SlowTime = slowTime;
            FreezeEvery = freezeEvery;
            FreezeTime = freezeTime;
            Vulnerable = vulnerable;
            Income = income;
            Bounty = bounty;
        }
    }

    /// <summary>타워 수치표. 비용은 그 단계로 올라가는 값이다.</summary>
    public static class TowerCatalog
    {
        public const float Radius = 0.55f;
        public const float ArrowSpeed = 12f;
        public const float BoltSpeed = 10f;
        public const float BurstInterval = 0.08f;
        public const float BoulderFlightTime = 0.8f;
        const float CatapultMinRange = 1.0f;
        /// <summary>한 번에 서 있을 수 있는 금광 수.</summary>
        public const int MaxMines = 3;
        /// <summary>한 판에 서 있을 수 있는 훈련소 수.</summary>
        public const int MaxBarracks = 3;

        static readonly int[] ArcherCost = { 100, 80, 150, 160, 260, 280 };
        static readonly int[] CatapultCost = { 150, 110, 190, 180, 320, 300 };
        static readonly int[] MagicCost = { 120, 100, 180, 180, 300, 300 };

        static readonly int[] FrostCost = { 110, 90, 170, 160, 280, 260 };
        static readonly int[] MineCost = { 150, 120, 200, 200, 320, 320 };
        static readonly int[] BarracksCost = { 130, 100, 180, 190, 300, 320 }; // 기본 130은 의뢰인이 정했다. 나머지는 BarracksBalanceTests가 지키는 값이다.

        // Tier enum 순서: Base, Reinforced, BranchA, BranchB, FinalA, FinalB
        static readonly TowerStats[] Archer =
        {
            new TowerStats(range: 3.0f, damage: 7f, interval: 0.7f),
            new TowerStats(range: 3.8f, damage: 12f, interval: 0.65f),
            new TowerStats(range: 3.8f, damage: 11f, interval: 0.9f, burst: 3),
            new TowerStats(range: 6.0f, damage: 45f, interval: 1.2f),
            new TowerStats(range: 4.0f, damage: 13f, interval: 0.9f, burst: 5),
            new TowerStats(range: 7.0f, damage: 95f, interval: 1.1f),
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

        static readonly TowerStats[] Magic =
        {
            new TowerStats(range: 3.2f, damage: 12f, interval: 1.0f),
            new TowerStats(range: 3.5f, damage: 22f, interval: 0.95f),
            new TowerStats(range: 3.5f, damage: 20f, interval: 1.0f, chain: 3, chainRange: 1.6f, chainFalloff: 0.8f),
            new TowerStats(range: 3.6f, damage: 20f, interval: 0f, beamRamp: 0.5f, beamMax: 3f),
            new TowerStats(range: 3.8f, damage: 34f, interval: 0.9f, chain: 5, chainRange: 1.8f, chainFalloff: 0.85f),
            new TowerStats(range: 4.0f, damage: 24f, interval: 0f, beamRamp: 0.6f, beamMax: 4f), // 서리 B와 둘만으로 깨지 않게 34에서 낮췄다
        };

        static readonly TowerStats[] Frost =
        {
            new TowerStats(range: 2.6f, damage: 2f, interval: 1.0f, slow: 0.35f, slowTime: 1.5f),
            new TowerStats(range: 3.0f, damage: 3f, interval: 1.0f, slow: 0.45f, slowTime: 1.5f),
            new TowerStats(range: 3.0f, damage: 3f, interval: 1.0f, slow: 0.45f, slowTime: 1.5f, freezeEvery: 4f, freezeTime: 0.8f),
            new TowerStats(range: 3.0f, damage: 3f, interval: 1.0f, slow: 0.45f, slowTime: 1.5f, vulnerable: 0.2f),
            new TowerStats(range: 3.3f, damage: 4f, interval: 1.0f, slow: 0.5f, slowTime: 1.5f, freezeEvery: 3f, freezeTime: 1.2f),
            new TowerStats(range: 3.3f, damage: 4f, interval: 1.0f, slow: 0.5f, slowTime: 1.5f, vulnerable: 0.4f),
        };

        // 금광은 공격하지 않는다. BranchB 갈래만 현상금 사거리가 있다.
        static readonly TowerStats[] Mine =
        {
            new TowerStats(range: 0f, damage: 0f, interval: 0f, income: 25),
            new TowerStats(range: 0f, damage: 0f, interval: 0f, income: 40),
            new TowerStats(range: 0f, damage: 0f, interval: 0f, income: 60),
            new TowerStats(range: 3.0f, damage: 0f, interval: 0f, income: 45, bounty: 2),
            new TowerStats(range: 0f, damage: 0f, interval: 0f, income: 95),
            new TowerStats(range: 3.2f, damage: 0f, interval: 0f, income: 60, bounty: 4),
        };

        // 훈련소는 스스로 공격하지 않는다. 병사의 능력치는 SoldierCatalog에 따로 있다.
        static readonly TowerStats[] Barracks =
        {
            new TowerStats(range: 0f, damage: 0f, interval: 0f),
            new TowerStats(range: 0f, damage: 0f, interval: 0f),
            new TowerStats(range: 0f, damage: 0f, interval: 0f),
            new TowerStats(range: 0f, damage: 0f, interval: 0f),
            new TowerStats(range: 0f, damage: 0f, interval: 0f),
            new TowerStats(range: 0f, damage: 0f, interval: 0f),
        };

        /// <summary>모든 타워, 카드 순서(TowerKind 순서와 같다).</summary>
        public static readonly IReadOnlyList<TowerKind> Kinds =
            new[] { TowerKind.Archer, TowerKind.Catapult, TowerKind.Magic, TowerKind.Frost, TowerKind.Mine, TowerKind.Barracks };

        public static TowerStats Stats(TowerKind kind, Tier tier)
        {
            int i = Index(tier);
            return Table(kind)[i];
        }

        public static int Cost(TowerKind kind, Tier tier)
        {
            int i = Index(tier);
            switch (kind)
            {
                case TowerKind.Archer: return ArcherCost[i];
                case TowerKind.Catapult: return CatapultCost[i];
                case TowerKind.Magic: return MagicCost[i];
                case TowerKind.Frost: return FrostCost[i];
                case TowerKind.Mine: return MineCost[i];
                case TowerKind.Barracks: return BarracksCost[i];
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        public static AttackStyle Style(TowerKind kind, Tier tier)
        {
            switch (kind)
            {
                case TowerKind.Archer: return AttackStyle.Arrow;
                case TowerKind.Catapult: return AttackStyle.Boulder;
                case TowerKind.Magic:
                    return tier == Tier.BranchB || tier == Tier.FinalB ? AttackStyle.Beam : AttackStyle.Bolt;
                case TowerKind.Frost: return AttackStyle.Pulse;
                default: return AttackStyle.None;
            }
        }

        public static DamageType DamageOf(TowerKind kind) =>
            kind == TowerKind.Magic || kind == TowerKind.Frost ? DamageType.Magic : DamageType.Physical;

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

        static TowerStats[] Table(TowerKind kind)
        {
            switch (kind)
            {
                case TowerKind.Archer: return Archer;
                case TowerKind.Catapult: return Catapult;
                case TowerKind.Magic: return Magic;
                case TowerKind.Frost: return Frost;
                case TowerKind.Mine: return Mine;
                case TowerKind.Barracks: return Barracks;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        static int Index(Tier tier)
        {
            int i = (int)tier;
            if (i < 0 || i >= ArcherCost.Length) throw new ArgumentOutOfRangeException(nameof(tier));
            return i;
        }
    }
}
