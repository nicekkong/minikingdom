using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>적 수치표.</summary>
    public static class EnemyCatalog
    {
        public static readonly IReadOnlyDictionary<EnemyKind, EnemyDef> All = new Dictionary<EnemyKind, EnemyDef>
        {
            { EnemyKind.Minion, new EnemyDef(EnemyKind.Minion, hp: 36f, speed: 1.1f, reward: 4, leakDamage: 1) },
            { EnemyKind.Rogue, new EnemyDef(EnemyKind.Rogue, hp: 22f, speed: 2.0f, reward: 5, leakDamage: 1) },
            { EnemyKind.Shield, new EnemyDef(EnemyKind.Shield, hp: 120f, speed: 0.75f, reward: 10, leakDamage: 2, armor: 0.6f) },
            { EnemyKind.Mage, new EnemyDef(EnemyKind.Mage, hp: 70f, speed: 0.9f, reward: 12, leakDamage: 2,
                reviveEvery: 5f, reviveRange: 2.5f, reviveCount: 2) },
            { EnemyKind.King, new EnemyDef(EnemyKind.King, hp: 3000f, speed: 0.5f, reward: 200, leakDamage: 20,
                armor: 0.3f, controlResist: 0.5f, summonCount: 6) },
        };
    }
}
