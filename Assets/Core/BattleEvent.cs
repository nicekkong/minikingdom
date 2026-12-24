namespace MiniKingdom.Core
{
    public enum BattleEventType
    {
        WaveStarted, WaveCleared, EnemySpawned, EnemyHit, EnemyDied, EnemyLeaked,
        TowerPlaced, TowerUpgraded, TowerSold, TowerFired, ProjectileImpact, FireStarted,
        Won, Lost,
        /// <summary>번개가 다음 적에게 튐. Id=투사체, Position=다음 적 위치, Amount=피해.</summary>
        ChainJumped,
        /// <summary>광선이 0.5초마다(대상이 바뀌면 바로) 모아 알림. Id=타워, Position=적 위치, Amount=그동안의 피해.</summary>
        BeamTick,
        /// <summary>서리 타워의 파동. Id=타워, Position=타워, Amount=사거리.</summary>
        FrostPulse,
        /// <summary>적이 얼어붙음(얼릴 때마다 적마다 한 번). Id=적, Position=적 위치, Amount=얼어 있는 시간.</summary>
        Frozen,
        /// <summary>웨이브를 막아 금광이 번 금화(금광마다 한 번). Id=타워, Position=타워, Amount=금화.</summary>
        MinePaid,
        /// <summary>현상금 금광의 사거리 안에서 쓰러진 적의 추가 금화. Id=적, Position=적 위치, Amount=금화.</summary>
        BountyPaid,
        /// <summary>마법사가 병사를 되살림. Id=새 적, Position=되살아난 위치, Amount=마법사 Id.</summary>
        EnemyRevived,
        /// <summary>왕이 병사를 소환함(넘은 문턱마다 한 번). Id=왕, Position=왕, Amount=소환 수.</summary>
        KingSummoned
    }

    /// <summary>화면과 소리가 읽어 가는 전투 사건. Amount의 뜻은 종류마다 다르다(피해량, 보상, 누수 피해 등).</summary>
    public readonly struct BattleEvent
    {
        public readonly BattleEventType Type;
        public readonly int Id;
        public readonly Vec2 Position;
        public readonly float Amount;

        public BattleEvent(BattleEventType type, int id, Vec2 position, float amount)
        {
            Type = type;
            Id = id;
            Position = position;
            Amount = amount;
        }
    }
}
