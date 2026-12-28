using System;

namespace MiniKingdom.Core
{
    /// <summary>훈련소 병사 한 단계의 능력치. 거리는 지도 단위, 시간은 초다. 영웅 능력치(HeroStats)와 따로 둔다.</summary>
    public readonly struct SoldierStats
    {
        public readonly float MaxHp;
        public readonly float Damage;
        public readonly float Interval;
        /// <summary>한 명이 한 번에 붙잡는 적 수.</summary>
        public readonly int HoldCount;
        /// <summary>적의 물리 방어(Armor) 가운데 무시하는 비율 0~1.</summary>
        public readonly float ArmorPierce;
        public readonly float RespawnSeconds;
        /// <summary>싸우지 않을 때 초당 차는 체력.</summary>
        public readonly float RegenPerSecond;
        public readonly float MoveSpeed;
        /// <summary>병사 바로 앞(길의 진행 거리로) 이만큼 안에 든 적을 붙잡는다.</summary>
        public readonly float HoldRange;

        public SoldierStats(float maxHp, float damage, float interval, int holdCount, float armorPierce,
            float respawnSeconds, float regenPerSecond, float moveSpeed, float holdRange)
        {
            MaxHp = maxHp;
            Damage = damage;
            Interval = interval;
            HoldCount = holdCount;
            ArmorPierce = armorPierce;
            RespawnSeconds = respawnSeconds;
            RegenPerSecond = regenPerSecond;
            MoveSpeed = moveSpeed;
            HoldRange = holdRange;
        }
    }

    /// <summary>
    /// 훈련소 병사 수치표. 3명, 막는 수(중갑병 갈래 2), 창병 갈래의 갑옷 뚫기, 부활 10초 안쪽은 의뢰인이 정했다.
    /// 나머지 숫자는 BarracksBalanceTests가 지키는 값이다. 부활 시간을 줄이면 병사가 적을 더 오래 붙잡아 판이 길어진다(봇 시간 상한).
    /// </summary>
    public static class SoldierCatalog
    {
        /// <summary>훈련소 하나가 내보내는 병사 수.</summary>
        public const int Count = 3;
        /// <summary>탑 중심에서 집합 장소(누른 곳)까지의 최대 거리.</summary>
        public const float RallyRange = 3.0f;
        /// <summary>세 병사가 집합 장소 둘레에 서는 간격(길의 진행 거리로).</summary>
        public const float StandSpacing = 0.35f;
        /// <summary>마지막으로 맞은 뒤 이만큼 지나야 회복한다.</summary>
        public const float RegenDelay = 2f;

        // Tier enum 순서: Base, Reinforced, BranchA(중갑병), BranchB(창병), FinalA(왕실 근위대), FinalB(장창 부대)
        static readonly SoldierStats[] All =
        {
            new SoldierStats(maxHp: 50f, damage: 4f, interval: 1.0f, holdCount: 1, armorPierce: 0f,
                respawnSeconds: 9.5f, regenPerSecond: 5f, moveSpeed: 1.6f, holdRange: 0.5f),
            new SoldierStats(maxHp: 90f, damage: 7f, interval: 1.0f, holdCount: 1, armorPierce: 0f,
                respawnSeconds: 9.5f, regenPerSecond: 7f, moveSpeed: 1.6f, holdRange: 0.5f),
            new SoldierStats(maxHp: 150f, damage: 6f, interval: 1.0f, holdCount: 2, armorPierce: 0f,
                respawnSeconds: 9.5f, regenPerSecond: 10f, moveSpeed: 1.4f, holdRange: 0.5f),
            new SoldierStats(maxHp: 100f, damage: 12f, interval: 1.1f, holdCount: 1, armorPierce: 0.5f,
                respawnSeconds: 9.5f, regenPerSecond: 7f, moveSpeed: 1.6f, holdRange: 0.6f),
            new SoldierStats(maxHp: 200f, damage: 8f, interval: 1.0f, holdCount: 2, armorPierce: 0f,
                respawnSeconds: 9.5f, regenPerSecond: 12f, moveSpeed: 1.4f, holdRange: 0.5f),
            new SoldierStats(maxHp: 130f, damage: 20f, interval: 1.1f, holdCount: 1, armorPierce: 0.6f,
                respawnSeconds: 9.5f, regenPerSecond: 9f, moveSpeed: 1.6f, holdRange: 0.6f),
        };

        public static SoldierStats Stats(Tier tier)
        {
            int i = (int)tier;
            if (i < 0 || i >= All.Length) throw new ArgumentOutOfRangeException(nameof(tier));
            return All[i];
        }
    }
}
