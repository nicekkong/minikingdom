using System;
using System.Collections.Generic;
using NUnit.Framework;
using static MiniKingdom.Core.Tests.TestBattles;

namespace MiniKingdom.Core.Tests
{
    public class CatalogTests
    {
        static readonly Tier[] Tiers = (Tier[])Enum.GetValues(typeof(Tier));

        // 병사 하나가 나와 있는, 갑옷 0.6짜리 전투.
        static Battle Armored()
        {
            var b = Make(new[] { new WaveDef(Minions(1)) }, minionHp: 1000f, startGold: 1000, minionArmor: 0.6f);
            b.StartNextWave();
            Run(b, 0.1f);
            return b;
        }

        [Test]
        [Ignore("Task 4에서 켠다")]
        public void Every_kind_has_six_tiers_with_costs()
        {
            foreach (TowerKind kind in TowerCatalog.Kinds)
            foreach (Tier tier in Tiers)
            {
                Assert.IsNotNull(TowerCatalog.Stats(kind, tier), $"{kind} {tier}");
                Assert.Greater(TowerCatalog.Cost(kind, tier), 0, $"{kind} {tier}");
            }
        }

        [Test]
        public void Archer_shoots_arrows_and_catapult_throws_boulders()
        {
            foreach (Tier tier in Tiers)
            {
                Assert.AreEqual(AttackStyle.Arrow, TowerCatalog.Style(TowerKind.Archer, tier), tier.ToString());
                Assert.AreEqual(AttackStyle.Boulder, TowerCatalog.Style(TowerKind.Catapult, tier), tier.ToString());
            }
        }

        [Test]
        public void Armor_cuts_physical_but_not_magic_or_fire()
        {
            var b = Armored();
            Enemy e = b.Enemies[0];

            float hp = e.Hp;
            b.Damage(e, 10f, DamageType.Physical);
            Assert.AreEqual(4f, hp - e.Hp, 1e-3f, "물리");

            hp = e.Hp;
            b.Damage(e, 10f);
            Assert.AreEqual(4f, hp - e.Hp, 1e-3f, "종류를 안 적으면 물리");

            hp = e.Hp;
            b.Damage(e, 10f, DamageType.Magic);
            Assert.AreEqual(10f, hp - e.Hp, 1e-3f, "마법");

            // 화염탄: 떨어지는 돌은 물리라서 깎이고, 뒤이은 불은 그대로 들어간다.
            Assert.IsTrue(b.TryPlace(TowerKind.Catapult, new Vec2(5, 2), out Tower tower));
            tower.Tier = Tier.BranchB;
            var hits = new List<BattleEvent>();
            var events = new List<BattleEvent>();
            b.DrainEvents(events); // 위에서 직접 준 피해 알림은 버린다.
            for (int i = 0; i < 20 * 60 && hits.Count < 2; i++)
            {
                b.Tick(1f / 60f);
                events.Clear();
                b.DrainEvents(events);
                hits.AddRange(events.FindAll(x => x.Type == BattleEventType.EnemyHit));
            }
            Assert.AreEqual(2, hits.Count, "돌과 불 알림이 하나씩 와야 한다");
            TowerStats s = tower.Stats;
            Assert.AreEqual(s.Damage * 0.4f, hits[0].Amount, 1e-3f, "돌");
            Assert.AreEqual(s.FireDps * 0.5f, hits[1].Amount, 1e-2f, "불 0.5초");
        }
    }
}
