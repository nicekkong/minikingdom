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

            float dmg = TowerCatalog.Stats(TowerKind.Archer, Tier.Base).Damage;
            Assert.AreEqual(30f - dmg, b.Enemies[0].Hp, 1e-4f);
            var hit = ev.Find(e => e.Type == BattleEventType.EnemyHit);
            Assert.AreEqual(dmg, hit.Amount, 1e-4f);
        }

        [TestCase(TowerKind.Archer)]
        [TestCase(TowerKind.Catapult)]
        public void Projectile_knows_its_tower_and_target(TowerKind kind)
        {
            var b = OneWave(1, 1f);
            Place(b, TowerKind.Archer, new Vec2(14f, 4f)); // 사거리 밖. 번호가 1이 아닌 타워로 확인하려고 놓는다.
            Tower shooter = Place(b, kind, Beside5);
            RunUntil(b, new List<BattleEvent>(), () => b.Projectiles.Count > 0);

            Assert.AreEqual(shooter.Id, b.Projectiles[0].TowerId);
            Assert.AreEqual(kind == TowerKind.Archer ? b.Enemies[0].Id : (int?)null, b.Projectiles[0].TargetId);
        }

        [Test]
        public void Archer_ignores_enemy_out_of_range()
        {
            var b = OneWave(1, 1f, 30f);
            Place(b, TowerKind.Archer, new Vec2(5, -4.4f)); // 길에서 4.4 떨어져 사거리 밖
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
        public void First_priority_picks_furthest_even_when_not_first_in_list()
        {
            // 병사가 먼저 나오고 도적이 늦게 나와 병사를 앞지른다. 목록 순서는 병사, 도적이다.
            var b = Make(new[] { new WaveDef(Minions(1), new SpawnGroup(EnemyKind.Rogue, 1, 1f, 2f)) }, 20, 1000f, 1000);
            b.StartNextWave();
            Run(b, 6f); // 병사 x=6, 도적 x=8
            Tower t = Place(b, TowerKind.Archer, new Vec2(7, 2));
            Run(b, 1f / 60f);

            Assert.AreEqual(EnemyKind.Minion, b.Enemies[0].Def.Kind);
            Assert.AreEqual(EnemyKind.Rogue, b.Enemies[1].Def.Kind);
            Assert.Greater(b.Enemies[1].Distance, b.Enemies[0].Distance);
            Assert.AreEqual(b.Enemies[1].Id, t.TargetId);
        }

        [Test]
        public void Burst_repicks_target_when_the_first_dies()
        {
            var b = OneWave(2, 0.5f);
            Run(b, 4f); // 선두 x=4, 둘째 x=3.5
            Tower t = Place(b, TowerKind.Archer, new Vec2(3, 2), Tier.FinalA);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Has(ev, BattleEventType.TowerFired));
            Enemy first = b.Enemies[0];
            Enemy second = b.Enemies[1];
            Assert.AreEqual(first.Id, t.TargetId);

            b.Damage(first, 5000f);
            ev.Clear();
            Run(b, 0.6f, ev);

            Assert.AreEqual(4, Count(ev, BattleEventType.TowerFired)); // 연발 5발 중 남은 4발
            Assert.AreEqual(second.Id, t.TargetId);
            Assert.AreEqual(4, ev.FindAll(e => e.Type == BattleEventType.EnemyHit && e.Id == second.Id).Count);
        }

        [Test]
        public void Burst_drops_remaining_arrows_when_nothing_is_in_range()
        {
            var b = Make(new[] { new WaveDef(Minions(1)), new WaveDef(Minions(1)) }, 20, 1000f, 1000);
            b.StartNextWave();
            Tower t = Place(b, TowerKind.Archer, Beside5, Tier.FinalA);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Has(ev, BattleEventType.TowerFired));

            b.Damage(b.Enemies[0], 5000f);
            ev.Clear();
            Run(b, 0.6f, ev); // 웨이브 사이: 사거리 안에 아무도 없다

            Assert.AreEqual(BattleState.Intermission, b.State);
            Assert.AreEqual(0, Count(ev, BattleEventType.TowerFired));
            Assert.AreEqual(0, t.BurstLeft);
        }

        [Test]
        public void Catapult_ignores_enemies_inside_min_range()
        {
            // 길 반폭을 줄여 타워를 길 가까이(0.7)에 놓을 수 있게 한다. 최소 사거리는 1.0.
            var b = Make(new[] { new WaveDef(Minions(1)) }, 20, 1000f, 1000, 0.1f);
            b.StartNextWave();
            Run(b, 5f); // 병사 x=5
            Tower t = Place(b, TowerKind.Catapult, new Vec2(5, 0.7f));
            var ev = new List<BattleEvent>();
            Run(b, 0.2f, ev);

            Assert.AreEqual(0, Count(ev, BattleEventType.TowerFired));
            Assert.IsNull(t.TargetId);

            RunUntil(b, ev, () => Has(ev, BattleEventType.TowerFired)); // 병사가 최소 사거리를 벗어나면 쏜다
            Assert.IsNotNull(t.TargetId);
        }

        [Test]
        public void Damage_and_place_do_nothing_after_won()
        {
            var b = OneWave(1, 1f, 30f);
            Run(b, 0.1f);
            b.Damage(b.Enemies[0], 5000f);
            Run(b, 0.1f);
            Assert.AreEqual(BattleState.Won, b.State);

            int gold = b.Gold;
            var stranger = new Enemy(99, new EnemyDef(EnemyKind.Minion, 30f, 1f, 6, 1, TestBattles.HeroDamage, TestBattles.HeroInterval, TestBattles.SoldierDamage, TestBattles.SoldierInterval));
            b.Damage(stranger, 10f);
            Assert.AreEqual(30f, stranger.Hp);
            Assert.IsFalse(b.TryPlace(TowerKind.Archer, Beside5, out Tower t));
            Assert.IsNull(t);
            Assert.AreEqual(gold, b.Gold);
            Assert.AreEqual(0, b.Towers.Count);
        }

        [Test]
        public void Damage_and_place_do_nothing_after_lost()
        {
            var b = Make(new[] { new WaveDef(Minions(2, 2f)) }, 1, 1000f, 1000);
            b.StartNextWave();
            RunUntil(b, new List<BattleEvent>(), () => b.State == BattleState.Lost);

            int gold = b.Gold;
            Enemy alive = b.Enemies[0]; // 둘째 병사는 아직 길 위에 있다
            Assert.IsTrue(alive.Alive);
            b.Damage(alive, 5000f);
            Assert.AreEqual(1000f, alive.Hp);
            Assert.IsFalse(b.TryPlace(TowerKind.Archer, Beside5, out _));
            Assert.AreEqual(gold, b.Gold);
            Assert.AreEqual(0, b.Towers.Count);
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
        public void Burn_reports_keep_half_second_spacing_after_leaving_the_fire()
        {
            var b = OneWave(1, 1f);
            Place(b, TowerKind.Catapult, Beside5, Tier.BranchB);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Has(ev, BattleEventType.FireStarted));
            // 불은 떨어진 바로 그 Tick부터 탄다. 그 피해(아직 알리지 않은 몫)도 합에 든다.
            float hpBefore = b.Enemies[0].Hp + b.Enemies[0].BurnAccum;

            // 불 시작 뒤 2초(다음 돌이 떨어지기 전). 적은 1.2초 만에 반지름 1.2의 불을 벗어난다.
            var times = new List<float>();
            var amounts = new List<float>();
            for (int i = 1; i <= 120; i++)
            {
                b.Tick(1f / 60f);
                ev.Clear();
                b.DrainEvents(ev);
                foreach (var e in ev)
                {
                    if (e.Type != BattleEventType.EnemyHit) continue;
                    times.Add(i / 60f);
                    amounts.Add(e.Amount);
                }
            }

            Assert.GreaterOrEqual(times.Count, 3);
            for (int i = 1; i < times.Count; i++)
                Assert.GreaterOrEqual(times[i] - times[i - 1], 0.5f - 0.01f, "알림 간격 " + i);
            float sum = 0f;
            foreach (float a in amounts)
            {
                Assert.Greater(a, 0.01f, "거의 0인 알림");
                sum += a;
            }
            Assert.AreEqual(hpBefore - b.Enemies[0].Hp, sum, 1e-3f);
        }

        [Test]
        public void Towers_keep_cooling_and_clear_target_between_waves()
        {
            var b = Make(new[] { new WaveDef(Minions(1)), new WaveDef(Minions(1)) }, 20, 30f, 1000);
            b.StartNextWave();
            Place(b, TowerKind.Archer, Beside5);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => b.State == BattleState.Intermission);
            Run(b, 1f / 60f);
            Assert.IsNull(b.Towers[0].TargetId);

            RunUntil(b, ev, () => b.State == BattleState.Fighting && b.Enemies.Count > 0);
            ev.Clear();
            for (int i = 0; i < 600 && !Has(ev, BattleEventType.TowerFired); i++)
            {
                float before = b.Enemies[0].Distance;
                b.Tick(1f / 60f);
                b.DrainEvents(ev);
                if (!Has(ev, BattleEventType.TowerFired)) continue;
                // 사거리 경계(x = 5 - sqrt(사거리^2 - 2^2))를 넘은 바로 그 Tick이어야 한다.
                float range = b.Towers[0].Stats.Range;
                float edge = 5f - (float)System.Math.Sqrt(range * range - 4f);
                Assert.Less(before, edge);
                Assert.GreaterOrEqual(b.Enemies[0].Distance, edge - 1e-3f);
            }
            Assert.IsTrue(Has(ev, BattleEventType.TowerFired));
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
