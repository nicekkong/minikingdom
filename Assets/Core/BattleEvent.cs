namespace MiniKingdom.Core
{
    public enum BattleEventType
    {
        WaveStarted, WaveCleared, EnemySpawned, EnemyHit, EnemyDied, EnemyLeaked,
        TowerPlaced, TowerUpgraded, TowerSold, TowerFired, ProjectileImpact, FireStarted,
        Won, Lost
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
