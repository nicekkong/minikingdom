namespace MiniKingdom.Core
{
    /// <summary>날아가는 화살, 번개나 돌. 쏜 순간의 능력치를 모두 들고 있어서 타워가 팔려도 끝까지 날아간다.</summary>
    public class Projectile
    {
        public int Id { get; }
        public TowerKind Kind { get; }
        /// <summary>쏜 순간의 공격 방식과 피해 종류.</summary>
        public AttackStyle Style { get; }
        public DamageType DamageType { get; }
        /// <summary>쏜 타워. 이미 팔렸을 수 있다.</summary>
        public int TowerId { get; }
        /// <summary>화살이나 번개가 쫓는 적. 땅을 겨누는 돌은 null.</summary>
        public int? TargetId => Target?.Id;
        /// <summary>현재 구간의 시작과 끝. 화살과 번개는 목표를 따라가므로 매 Tick 새 구간이 된다.</summary>
        public Vec2 From { get; internal set; }
        public Vec2 To { get; internal set; }
        /// <summary>현재 구간에서 간 비율 0~1.</summary>
        public float Progress { get; internal set; }
        /// <summary>From과 To 사이 Progress 지점. 화면은 이 값을 쓴다.</summary>
        public Vec2 Position => From + (To - From) * Progress;

        // 쏜 순간의 능력치
        internal Enemy Target; // 화살과 번개만. 돌은 떨어질 곳(To)만 정해져 있다.
        internal float Damage;
        internal float Splash;
        internal float Stun;
        internal float FireDps;
        internal float FireTime;
        internal int Chain;
        internal float ChainRange;
        internal float ChainFalloff;
        internal float Elapsed; // 돌이 난 시간

        internal Projectile(int id, int towerId, TowerKind kind, Tier tier, Vec2 from, Vec2 to)
        {
            Id = id;
            TowerId = towerId;
            Kind = kind;
            Style = TowerCatalog.Style(kind, tier);
            DamageType = TowerCatalog.DamageOf(kind);
            From = from;
            To = to;
        }
    }
}
