namespace MiniKingdom.Core
{
    /// <summary>놓인 타워 한 기. 상태는 Battle만 바꾼다(우선순위만 화면에서 바꾼다).</summary>
    public class Tower
    {
        public int Id { get; }
        public TowerKind Kind { get; }
        public Tier Tier { get; internal set; }
        public Vec2 Position { get; }
        public TargetPriority Priority { get; set; }
        /// <summary>지금까지 이 타워에 들인 금화(판매 환급의 기준).</summary>
        public int Invested { get; internal set; }
        /// <summary>지금 겨누고 있는 적. 없으면 null.</summary>
        public int? TargetId { get; internal set; }
        public TowerStats Stats => TowerCatalog.Stats(Kind, Tier);

        internal float Cooldown;   // 다음 공격까지 남은 시간(0 이하면 쏠 수 있다)
        internal int BurstLeft;    // 이번 연발에서 아직 안 쏜 화살 수
        internal float BurstTimer; // 다음 연발 화살까지 남은 시간

        internal Tower(int id, TowerKind kind, Vec2 position, int invested)
        {
            Id = id;
            Kind = kind;
            Tier = Tier.Base;
            Position = position;
            Priority = TargetPriority.First;
            Invested = invested;
        }
    }
}
