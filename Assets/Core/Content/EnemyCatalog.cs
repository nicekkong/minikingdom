using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>
    /// 적 수치표. 영웅을 치는 피해(HeroDamage, HeroInterval)는 HeroBalanceTests가 지키는 값이다.
    /// 병사를 치는 피해(SoldierDamage, SoldierInterval)는 영웅 값에서 시작한 임시값이다(Task 3에서 맞춤).
    /// </summary>
    public static class EnemyCatalog
    {
        public static readonly IReadOnlyDictionary<EnemyKind, EnemyDef> All = new Dictionary<EnemyKind, EnemyDef>
        {
            { EnemyKind.Minion, new EnemyDef(EnemyKind.Minion, hp: 36f, speed: 1.3f, reward: 3, leakDamage: 1,
                heroDamage: 4f, heroInterval: 1.0f, soldierDamage: 4f, soldierInterval: 1.0f) },
            { EnemyKind.Rogue, new EnemyDef(EnemyKind.Rogue, hp: 22f, speed: 2.2f, reward: 2, leakDamage: 1,
                heroDamage: 3f, heroInterval: 0.8f, soldierDamage: 3f, soldierInterval: 0.8f) },
            { EnemyKind.Shield, new EnemyDef(EnemyKind.Shield, hp: 200f, speed: 0.9f, reward: 8, leakDamage: 2, armor: 0.8f,
                heroDamage: 7f, heroInterval: 1.3f, soldierDamage: 7f, soldierInterval: 1.3f) },
            { EnemyKind.Mage, new EnemyDef(EnemyKind.Mage, hp: 80f, speed: 1.0f, reward: 6, leakDamage: 2,
                reviveEvery: 5f, reviveRange: 2.5f, reviveCount: 2,
                heroDamage: 6f, heroInterval: 1.2f, soldierDamage: 6f, soldierInterval: 1.2f) },
            { EnemyKind.King, new EnemyDef(EnemyKind.King, hp: 5000f, speed: 0.6f, reward: 200, leakDamage: 20,
                armor: 0.3f, controlResist: 0.5f, summonCount: 6,
                heroDamage: 120f, heroInterval: 1.5f, soldierDamage: 120f, soldierInterval: 1.5f) },
        };
    }
}
