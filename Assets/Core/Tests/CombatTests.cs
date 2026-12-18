using System.Collections.Generic;
using NUnit.Framework;
using static MiniKingdom.Core.Tests.TestBattles;

namespace MiniKingdom.Core.Tests
{
    public class CombatTests
    {
        // 길은 y=0 직선(x 0~10). 길 폭 1 + 타워 반지름 0.55 때문에 |y| >= 1.55 에 놓는다.
        static readonly Vec2 Beside5 = new Vec2(5, 2);

        static Battle OneWave(int minions, float interval, float hp = 1000f, int gold = 1000)
        {
            var b = Make(new[] { new WaveDef(Minions(minions, interval)) }, 20, hp, gold);
            b.StartNextWave();
            return b;
        }

        static Battle WithGold(int gold) => Make(new[] { new WaveDef(Minions(1)) }, 20, 1000f, gold);

        static Tower Place(Battle b, TowerKind kind, Vec2 pos, Tier tier = Tier.Base)
        {
            Assert.IsTrue(b.TryPlace(kind, pos, out Tower t));
            t.Tier = tier;
            return t;
        }

        // 조건이 참이 될 때까지 1/60초씩 진행한다. 사건은 events에 쌓는다.
        static void RunUntil(Battle b, List<BattleEvent> events, System.Func<bool> done, float maxSeconds = 20f)
        {
            for (int i = 0; i < (int)(maxSeconds * 60f) && !done(); i++)
            {
                b.Tick(1f / 60f);
                b.DrainEvents(events);
            }
            Assert.IsTrue(done(), "시간 안에 조건이 이루어지지 않았다");
        }

        static bool Has(List<BattleEvent> ev, BattleEventType type) => Count(ev, type) > 0;

        [Test]
        public void Archer_hits_enemy_in_range()
        {
            var b = OneWave(1, 1f, 30f);
            Place(b, TowerKind.Archer, Beside5);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Has(ev, BattleEventType.EnemyHit));

            Assert.AreEqual(22f, b.Enemies[0].Hp, 1e-4f);
            var hit = ev.Find(e => e.Type == BattleEventType.EnemyHit);
            Assert.AreEqual(8f, hit.Amount, 1e-4f);
        }

        [Test]
        public void Archer_ignores_enemy_out_of_range()
        {
            var b = OneWave(1, 1f, 30f);
            Place(b, TowerKind.Archer, new Vec2(5, -4.4f)); // 길에서 4.4 떨어져 사거리 3.5 밖
            var ev = new List<BattleEvent>();
            Run(b, 9f, ev);
            Assert.AreEqual(0, Count(ev, BattleEventType.TowerFired));
            Assert.AreEqual(30f, b.Enemies[0].Hp, 1e-4f);
        }

        // 두 마리(0.5초 간격)가 모두 사거리 안에 있는 때에 우선순위가 고르는 적을 본다.
        static Battle TwoInRange(out Tower tower)
        {
            var b = OneWave(2, 0.5f);
            tower = Place(b, TowerKind.Archer, new Vec2(3, 2));
            Run(b, 4f); // 선두 x=4, 둘째 x=3.5
            return b;
        }

        [Test]
        public void First_priority_picks_furthest_along()
        {
            var b = TwoInRange(out Tower t);
            Assert.AreEqual(b.Enemies[0].Id, t.TargetId);
        }

        [Test]
        public void Strongest_priority_picks_highest_hp()
        {
            var b = TwoInRange(out Tower t);
            Assert.Less(b.Enemies[0].Hp, b.Enemies[1].Hp); // 선두만 맞아 왔다
            t.Priority = TargetPriority.Strongest;
            Run(b, 1f / 60f);
            Assert.AreEqual(b.Enemies[1].Id, t.TargetId);
        }

        [Test]
        public void Closest_priority_picks_nearest()
        {
            var b = TwoInRange(out Tower t);
            t.Priority = TargetPriority.Closest;
            Run(b, 1f / 60f);
            Assert.AreEqual(b.Enemies[1].Id, t.TargetId); // 타워(3,2)에 둘째(3.5)가 더 가깝다
        }

        [Test]
        public void Burst_fires_all_arrows()
        {
            var b = OneWave(1, 1f);
            Place(b, TowerKind.Archer, Beside5, Tier.FinalA);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Has(ev, BattleEventType.TowerFired));
            Run(b, 0.6f, ev); // 연발이 끝나고 다음 공격(0.9초 뒤) 전
            Assert.AreEqual(TowerCatalog.Stats(TowerKind.Archer, Tier.FinalA).Burst, Count(ev, BattleEventType.TowerFired));
            Assert.AreEqual(5, Count(ev, BattleEventType.TowerFired));
        }

        [Test]
        public void Catapult_leads_a_moving_target()
        {
            var b = Make(new[] { new WaveDef(new SpawnGroup(EnemyKind.Rogue, 1, 1f, 0f)) }, 20, 30f, 1000);
            b.StartNextWave();
            Place(b, TowerKind.Catapult, Beside5);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Has(ev, BattleEventType.ProjectileImpact));

            Assert.AreEqual(20f - TowerCatalog.Stats(TowerKind.Catapult, Tier.Base).Damage, b.Enemies[0].Hp, 1e-4f);
        }

        [Test]
        public void Splash_hits_all_inside_only()
        {
            var b = OneWave(4, 0.4f); // 간격 0.4: 중심에서 0, 0.4, 0.8, 1.2 떨어진다
            Place(b, TowerKind.Catapult, Beside5);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Has(ev, BattleEventType.ProjectileImpact));

            float dmg = TowerCatalog.Stats(TowerKind.Catapult, Tier.Base).Damage;
            Assert.AreEqual(4, b.Enemies.Count);
            for (int i = 0; i < 3; i++) Assert.AreEqual(1000f - dmg, b.Enemies[i].Hp, 1e-3f, "안쪽 " + i);
            Assert.AreEqual(1000f, b.Enemies[3].Hp, 1e-3f);
        }

        [Test]
        public void Stun_stops_movement_and_does_not_stack()
        {
            var b = OneWave(1, 1f);
            Place(b, TowerKind.Catapult, Beside5, Tier.BranchA);
            Place(b, TowerKind.Catapult, new Vec2(5, -2), Tier.BranchA); // 같은 순간에 같은 적을 맞힌다
            float stun = TowerCatalog.Stats(TowerKind.Catapult, Tier.BranchA).Stun;
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Count(ev, BattleEventType.ProjectileImpact) >= 2);

            Enemy e = b.Enemies[0];
            Assert.AreEqual(stun, e.StunLeft, 1e-4f);
            float d0 = e.Distance;
            Run(b, stun - 0.1f);
            Assert.AreEqual(d0, e.Distance, 1e-3f);
            Run(b, 0.2f);
            Assert.Greater(e.Distance, d0 + 0.05f);
        }

        [Test]
        public void Overlapping_fires_do_not_add_up()
        {
            var b = OneWave(1, 1f);
            Place(b, TowerKind.Catapult, Beside5, Tier.BranchB);
            Place(b, TowerKind.Catapult, new Vec2(5, -2), Tier.BranchB);
            float dps = TowerCatalog.Stats(TowerKind.Catapult, Tier.BranchB).FireDps;
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Count(ev, BattleEventType.FireStarted) >= 2);
            Assert.AreEqual(2, b.Fires.Count);

            float before = b.Enemies[0].Hp;
            Run(b, 1f);
            Assert.AreEqual(dps, before - b.Enemies[0].Hp, 0.05f);
        }

        [Test]
        public void Burning_reports_a_hit_every_half_second()
        {
            var b = OneWave(1, 1f);
            Place(b, TowerKind.Catapult, Beside5, Tier.BranchB);
            float dps = TowerCatalog.Stats(TowerKind.Catapult, Tier.BranchB).FireDps;
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Has(ev, BattleEventType.FireStarted));
            Assert.AreEqual(TowerCatalog.Stats(TowerKind.Catapult, Tier.BranchB).Splash,
                ev.Find(e => e.Type == BattleEventType.FireStarted).Amount, 1e-4f);

            ev.Clear();
            Run(b, 1f, ev);
            Assert.AreEqual(2, Count(ev, BattleEventType.EnemyHit));
            float sum = 0f;
            foreach (var e in ev) if (e.Type == BattleEventType.EnemyHit) sum += e.Amount;
            Assert.AreEqual(dps, sum, 0.05f);
        }

        [Test]
        public void Arrow_to_dead_target_disappears()
        {
            var b = OneWave(1, 1f, 30f);
            Place(b, TowerKind.Archer, Beside5);
            int goldAfterPlace = b.Gold;
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Has(ev, BattleEventType.TowerFired));
            Assert.AreEqual(1, b.Projectiles.Count);

            b.Damage(b.Enemies[0], 999f);
            Assert.DoesNotThrow(() => Run(b, 0.5f, ev));

            Assert.AreEqual(0, b.Projectiles.Count);
            Assert.AreEqual(1, Count(ev, BattleEventType.EnemyDied));
            Assert.AreEqual(0, Count(ev, BattleEventType.ProjectileImpact));
            Assert.AreEqual(goldAfterPlace + 6 + 50, b.Gold); // 처치 보상 6 + 웨이브 보너스 40+10
        }

        [Test]
        public void Placing_charges_gold_or_refuses()
        {
            var b = WithGold(250);
            Assert.IsTrue(b.TryPlace(TowerKind.Archer, Beside5, out Tower t));
            Assert.AreEqual(150, b.Gold);
            Assert.AreEqual(100, t.Invested);
            Assert.AreEqual(1, b.Towers.Count);

            var poor = WithGold(99);
            Assert.IsFalse(poor.TryPlace(TowerKind.Archer, Beside5, out Tower none));
            Assert.IsNull(none);
            Assert.AreEqual(99, poor.Gold);
            Assert.AreEqual(0, poor.Towers.Count);
        }

        [Test]
        public void Placing_on_the_path_is_refused_without_charge()
        {
            var b = WithGold(250);
            Assert.AreEqual(PlacementResult.OnPath, b.CheckPlacement(new Vec2(5, 0)));
            Assert.IsFalse(b.TryPlace(TowerKind.Archer, new Vec2(5, 0), out _));
            Assert.AreEqual(250, b.Gold);
        }
    }
}
