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
        KingSummoned,
        /// <summary>영웅을 부름. Id=(int)HeroKind, Position=선 곳, Amount=값.</summary>
        HeroHired,
        /// <summary>영웅의 통상 공격(휘두를 때마다 한 번). Id=대상 적, Position=적 위치, Amount=피해.</summary>
        HeroAttacked,
        /// <summary>막히거나 도발된 적이 영웅을 침. Id=적, Position=영웅, Amount=피해.</summary>
        HeroHurt,
        /// <summary>영웅이 쓰러짐. Id=(int)HeroKind, Position=영웅, Amount=부활까지 남은 시간.</summary>
        HeroDied,
        /// <summary>영웅이 쓰러진 자리에서 일어남. Id=(int)HeroKind, Position=영웅, Amount=체력.</summary>
        HeroRevived,
        /// <summary>적이 영웅에게 막혀 멈춤. Id=적, Position=적 위치, Amount=0.</summary>
        EnemyBlocked,
        /// <summary>영웅이 특수 공격을 씀. Id=(int)HeroKind, Position=중심(유성은 떨어질 곳), Amount=반경.</summary>
        HeroSpecial,
        /// <summary>유성이 땅에 떨어짐. Id=0, Position=떨어진 곳, Amount=반경.</summary>
        MeteorImpact,
        /// <summary>훈련소 병사가 탑에서 나옴(지을 때와 부활할 때). Id=병사, Position=탑, Amount=체력.</summary>
        SoldierSpawned,
        /// <summary>병사의 공격(칠 때마다 한 번). Id=맞은 적, Position=적 위치, Amount=갑옷을 빼기 전 피해.</summary>
        SoldierAttacked,
        /// <summary>붙잡힌 적이 병사를 침. Id=친 적, Position=병사, Amount=피해.</summary>
        SoldierHurt,
        /// <summary>병사가 쓰러짐. Id=병사, Position=병사, Amount=부활까지 남은 시간.</summary>
        SoldierDied,
        /// <summary>훈련소의 집합 장소가 바뀜. Id=탑, Position=새 집합 장소(길 위), Amount=0.</summary>
        RallyMoved,
        /// <summary>적이 병사에게 붙잡혀 멈춤. Id=적, Position=적 위치, Amount=병사 Id.</summary>
        EnemyHeld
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
