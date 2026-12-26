using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>영웅 한 명의 능력치. 거리는 지도 단위, 시간은 초다. 값이 0이면 그 능력이 없다.</summary>
    public readonly struct HeroStats
    {
        public readonly int Cost;
        public readonly float MaxHp;
        /// <summary>한 번에 막는 적 수.</summary>
        public readonly int BlockCount;
        /// <summary>영웅 바로 앞(길의 진행 거리로) 이만큼 안에 든 적을 막는다.</summary>
        public readonly float BlockRange;
        public readonly float AttackRange;
        public readonly float Damage;
        public readonly float Interval;
        public readonly DamageType DamageType;
        /// <summary>통상 공격이 맞은 적 둘레 이 반경 안의 다른 적도 친다.</summary>
        public readonly float Splash;
        public readonly float WalkSpeed;
        public readonly float RespawnSeconds;
        /// <summary>싸우지 않을 때 초당 차는 체력.</summary>
        public readonly float RegenPerSecond;
        public readonly float SpecialCooldown;
        public readonly float SpecialRadius;
        public readonly float SpecialSeconds;
        /// <summary>
        /// 특수 공격의 세기. 기사: 도발 동안 받는 피해 배율. 바바리안: 회오리의 초당 피해. 마법사: 유성의 피해.
        /// SpecialSeconds는 기사의 도발 시간, 바바리안이 도는 시간, 유성이 거는 기절 시간이다.
        /// </summary>
        public readonly float SpecialPower;

        public HeroStats(int cost, float maxHp, int blockCount, float blockRange, float attackRange, float damage,
            float interval, DamageType damageType, float splash, float walkSpeed, float respawnSeconds,
            float regenPerSecond, float specialCooldown, float specialRadius, float specialSeconds, float specialPower)
        {
            Cost = cost;
            MaxHp = maxHp;
            BlockCount = blockCount;
            BlockRange = blockRange;
            AttackRange = attackRange;
            Damage = damage;
            Interval = interval;
            DamageType = damageType;
            Splash = splash;
            WalkSpeed = walkSpeed;
            RespawnSeconds = respawnSeconds;
            RegenPerSecond = regenPerSecond;
            SpecialCooldown = specialCooldown;
            SpecialRadius = specialRadius;
            SpecialSeconds = specialSeconds;
            SpecialPower = specialPower;
        }
    }

    /// <summary>영웅 수치표. 값, 막는 수, 부활 시간 범위(15~20초)는 의뢰인이 정했다. 나머지는 HeroBalanceTests가 지키는 값이다.</summary>
    public static class HeroCatalog
    {
        public static readonly IReadOnlyList<HeroKind> Kinds = new[] { HeroKind.Knight, HeroKind.Barbarian, HeroKind.Mage };

        static readonly Dictionary<HeroKind, HeroStats> All = new Dictionary<HeroKind, HeroStats>
        {
            { HeroKind.Knight, new HeroStats(cost: 200, maxHp: 480f, blockCount: 3, blockRange: 0.6f, attackRange: 0.8f,
                damage: 12f, interval: 0.85f, damageType: DamageType.Physical, splash: 0f, walkSpeed: 2.0f,
                respawnSeconds: 15f, regenPerSecond: 12f,
                specialCooldown: 16f, specialRadius: 2.2f, specialSeconds: 3.5f, specialPower: 0.5f) },
            { HeroKind.Barbarian, new HeroStats(cost: 250, maxHp: 300f, blockCount: 2, blockRange: 0.6f, attackRange: 0.8f,
                damage: 12f, interval: 1.3f, damageType: DamageType.Physical, splash: 0.6f, walkSpeed: 2.2f,
                respawnSeconds: 17.5f, regenPerSecond: 10f,
                specialCooldown: 18f, specialRadius: 1.6f, specialSeconds: 3f, specialPower: 20f) },
            { HeroKind.Mage, new HeroStats(cost: 250, maxHp: 160f, blockCount: 1, blockRange: 0.6f, attackRange: 3.0f,
                damage: 18f, interval: 1.2f, damageType: DamageType.Magic, splash: 0f, walkSpeed: 1.8f,
                respawnSeconds: 20f, regenPerSecond: 6f,
                specialCooldown: 20f, specialRadius: 1.6f, specialSeconds: 1.5f, specialPower: 150f) },
        };

        public static HeroStats Stats(HeroKind kind) => All[kind];

        public static int Cost(HeroKind kind) => All[kind].Cost;
    }
}
