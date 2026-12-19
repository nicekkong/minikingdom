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
        };
    }
}
