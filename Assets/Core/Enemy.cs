namespace MiniKingdom.Core
{
    public enum EnemyKind { Minion, Rogue }

    /// <summary>적 종류별 능력치.</summary>
    public class EnemyDef
    {
        public readonly EnemyKind Kind;
        public readonly float Hp;
        public readonly float Speed;
        public readonly int Reward;
        public readonly int LeakDamage;

        public EnemyDef(EnemyKind kind, float hp, float speed, int reward, int leakDamage)
        {
            Kind = kind;
            Hp = hp;
            Speed = speed;
            Reward = reward;
            LeakDamage = leakDamage;
        }
    }

    /// <summary>길 위를 걷는 적 한 마리. 상태는 Battle만 바꾼다.</summary>
    public class Enemy
    {
        public int Id { get; }
        public EnemyDef Def { get; }
        public float Hp { get; internal set; }
        /// <summary>길을 따라 걸은 거리.</summary>
        public float Distance { get; internal set; }
        public float StunLeft { get; internal set; }
        public bool Alive { get; internal set; }

        internal float BurnAccum; // 아직 EnemyHit로 알리지 않은 불 피해
        internal float BurnClock; // 마지막 알림 뒤 불에 탄 시간

        internal Enemy(int id, EnemyDef def)
        {
            Id = id;
            Def = def;
            Hp = def.Hp;
            Alive = true;
        }
    }
}
