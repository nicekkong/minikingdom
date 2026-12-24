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
        /// <summary>광선이 지금 닿아 있는 적. 광선이 아니거나 쏘지 않으면 null.</summary>
        public int? BeamTargetId { get; internal set; }
        /// <summary>광선의 지금 배율. 쏘지 않으면 1.</summary>
        public float BeamPower { get; internal set; } = 1f;
        public TowerStats Stats => TowerCatalog.Stats(Kind, Tier);

        internal float Cooldown;   // 다음 공격까지 남은 시간(0 이하면 쏠 수 있다)
        internal int BurstLeft;    // 이번 연발에서 아직 안 쏜 화살 수
        internal float BurstTimer; // 다음 연발 화살까지 남은 시간
        internal float SinceFreeze = float.PositiveInfinity; // 마지막 얼림 뒤 지난 시간(첫 파동은 바로 얼린다)
        internal float BeamTime;   // 지금 대상을 계속 쏜 시간
        internal float BeamAccum;  // 아직 BeamTick으로 알리지 않은 광선 피해
        internal float BeamClock;  // 마지막 알림 뒤 광선을 쏜 시간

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
