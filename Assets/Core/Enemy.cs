namespace MiniKingdom.Core
{
    public enum EnemyKind { Minion, Rogue, Shield, Mage, King }

    /// <summary>적 종류별 능력치.</summary>
    public class EnemyDef
    {
        public readonly EnemyKind Kind;
        public readonly float Hp;
        public readonly float Speed;
        public readonly int Reward;
        public readonly int LeakDamage;
        /// <summary>물리 피해를 줄이는 비율 0~1.</summary>
        public readonly float Armor;
        /// <summary>기절과 얼림 시간을 줄이는 비율 0~1. 0보다 크면 풀린 뒤 걸려 있던 시간만큼 면역이다.</summary>
        public readonly float ControlResist;
        /// <summary>이 간격(초)마다 쓰러진 병사를 되살린다. 지난 같은 시간 안에 쓰러진 것만. 0이면 되살리지 않는다.</summary>
        public readonly float ReviveEvery;
        public readonly float ReviveRange;
        public readonly int ReviveCount;
        /// <summary>체력이 75, 50, 25%로 떨어질 때마다 부르는 병사 수.</summary>
        public readonly int SummonCount;
        /// <summary>막혀 있을 때 HeroInterval초마다 영웅에게 주는 피해.</summary>
        public readonly float HeroDamage;
        public readonly float HeroInterval;
        /// <summary>훈련소 병사에게 붙잡혀 있을 때 SoldierInterval초마다 그 병사에게 주는 피해. 영웅 값과 따로 둔다.</summary>
        public readonly float SoldierDamage;
        public readonly float SoldierInterval;

        /// <summary>영웅과 병사를 치는 피해와 간격은 기본값이 없다. 모든 적이 제 값을 적어야 한다.</summary>
        public EnemyDef(EnemyKind kind, float hp, float speed, int reward, int leakDamage,
            float heroDamage, float heroInterval, float soldierDamage, float soldierInterval,
            float armor = 0f, float controlResist = 0f,
            float reviveEvery = 0f, float reviveRange = 0f, int reviveCount = 0, int summonCount = 0)
        {
            Kind = kind;
            Hp = hp;
            Speed = speed;
            Reward = reward;
            LeakDamage = leakDamage;
            Armor = armor;
            ControlResist = controlResist;
            ReviveEvery = reviveEvery;
            ReviveRange = reviveRange;
            ReviveCount = reviveCount;
            SummonCount = summonCount;
            HeroDamage = heroDamage;
            HeroInterval = heroInterval;
            SoldierDamage = soldierDamage;
            SoldierInterval = soldierInterval;
        }
    }

    /// <summary>길 위를 걷는 적 한 마리. 상태는 Battle만 바꾼다.</summary>
    public class Enemy
    {
        public int Id { get; }
        public EnemyDef Def { get; }
        public float Hp { get; internal set; }
        /// <summary>쓰러뜨리면 받는 금화. 0이면 현상금도 없다.</summary>
        public int Reward { get; internal set; }
        /// <summary>길을 따라 걸은 거리.</summary>
        public float Distance { get; internal set; }
        public float StunLeft { get; internal set; }
        /// <summary>얼어 있는 남은 시간. 그동안은 StunLeft도 함께 간다(화면이 얼음을 씌우는 데 쓴다).</summary>
        public float FrozenLeft { get; internal set; }
        /// <summary>지금 받는 감속 비율 0~1. 느려지지 않았으면 0.</summary>
        public float Slow { get; internal set; }
        public float SlowLeft { get; internal set; }
        public bool Alive { get; internal set; }
        /// <summary>마법사가 되살린 적. 다시 되살아나지 않는다.</summary>
        public bool Revived { get; internal set; }
        /// <summary>영웅에게 막혀 멈춰 있다.</summary>
        public bool Blocked { get; internal set; }
        /// <summary>붙잡고 있는 훈련소 병사의 Id. 붙잡히지 않았으면 0. 영웅의 막기(Blocked)와는 따로이며 둘이 함께 서지 않는다.</summary>
        public int SoldierHolder { get; internal set; }
        /// <summary>기사의 도발로 멈춰서 기사를 공격하는 남은 시간.</summary>
        public float TauntLeft { get; internal set; }

        internal float ReviveClock;    // 마지막 되살리기 뒤 살아 있은 시간
        internal int SummonsDone;      // 넘은 체력 문턱 수
        internal float ControlLockout; // 저항이 있는 적이 새 기절, 얼림을 받지 않는 남은 시간
        internal float Vulnerable;     // 한파로 더 받는 피해 비율
        internal float VulnerableLeft; // 한파 감속이 남은 시간(다른 감속은 늘리지 않는다)
        internal float BurnAccum; // 아직 EnemyHit로 알리지 않은 불 피해
        internal float BurnClock; // 마지막 알림 뒤 불에 탄 시간
        internal float HeroCooldown; // 막힌 뒤 다음에 영웅을 칠 때까지 남은 시간
        internal float SoldierCooldown; // 붙잡힌 뒤 다음에 병사를 칠 때까지 남은 시간

        internal Enemy(int id, EnemyDef def)
        {
            Id = id;
            Def = def;
            Hp = def.Hp;
            Reward = def.Reward;
            Alive = true;
        }
    }
}
