using System;
using System.Collections.Generic;
using NUnit.Framework;
using static MiniKingdom.Core.Tests.TestBattles;

namespace MiniKingdom.Core.Tests
{
    public class MagicTests
    {
        const float Dt = 1f / 60f;

        // 길은 y=0 직선(x 0~10), 병사는 속도 1이라 나온 지 t초면 x=t.
        static readonly Vec2 Beside5 = new Vec2(5, 2);

        static Battle Wave(float hp, float armor, params SpawnGroup[] groups)
        {
            var b = Make(new[] { new WaveDef(groups) }, 20, hp, 1000, minionArmor: armor);
            b.StartNextWave();
            return b;
        }

        static Tower Place(Battle b, Tier tier, Vec2 pos)
        {
            Assert.IsTrue(b.TryPlace(TowerKind.Magic, pos, out Tower t));
            t.Tier = tier;
            return t;
        }

        static TowerStats Stats(Tier tier) => TowerCatalog.Stats(TowerKind.Magic, tier);

        // 번개 한 발이 맞을 때까지 진행하고, 그때까지의 사건을 돌려준다.
        static List<BattleEvent> FirstImpact(Battle b)
        {
            var ev = new List<BattleEvent>();
            for (int i = 0; i < 120 && Count(ev, BattleEventType.ProjectileImpact) == 0; i++)
            {
                b.Tick(Dt);
                b.DrainEvents(ev);
            }
            Assert.AreEqual(1, Count(ev, BattleEventType.ProjectileImpact));
            return ev;
        }

        static void Ticks(Battle b, int n, List<BattleEvent> ev = null)
        {
            for (int i = 0; i < n; i++)
            {
                b.Tick(Dt);
                if (ev != null) b.DrainEvents(ev);
            }
        }

        [Test]
        public void Magic_shoots_bolts_or_a_beam_and_deals_magic_damage()
        {
            foreach (Tier tier in (Tier[])Enum.GetValues(typeof(Tier)))
            {
                bool beam = tier == Tier.BranchB || tier == Tier.FinalB;
                Assert.AreEqual(beam ? AttackStyle.Beam : AttackStyle.Bolt, TowerCatalog.Style(TowerKind.Magic, tier), tier.ToString());
                Assert.Greater(TowerCatalog.Cost(TowerKind.Magic, tier), 0, tier.ToString());
            }
            Assert.AreEqual(DamageType.Magic, TowerCatalog.DamageOf(TowerKind.Magic));
        }

        [Test]
        public void Bolt_ignores_armor()
        {
            var b = Wave(1000f, 0.6f, Minions(1));
            Ticks(b, 5 * 60);
            Place(b, Tier.Base, Beside5);
            Ticks(b, 1);
            Assert.AreEqual(1, b.Projectiles.Count);
            Assert.AreEqual(AttackStyle.Bolt, b.Projectiles[0].Style);
            Assert.AreEqual(b.Enemies[0].Id, b.Projectiles[0].TargetId);

            var ev = FirstImpact(b);
            Assert.AreEqual(Stats(Tier.Base).Damage, ev.Find(e => e.Type == BattleEventType.EnemyHit).Amount, 1e-3f);
            Assert.AreEqual(1000f - Stats(Tier.Base).Damage, b.Enemies[0].Hp, 1e-3f);
        }

        [Test]
        public void Chain_jumps_to_nearest_unhit_enemies_with_falloff()
        {
            TowerStats s = Stats(Tier.BranchA);
            var b = Wave(1000f, 0f, Minions(s.Chain + 2));
            Ticks(b, (s.Chain + 2) * 60); // 1.0 간격으로 늘어선다
            Assert.AreEqual(s.Chain + 2, b.Enemies.Count);
            Place(b, Tier.BranchA, Beside5);

            var ev = FirstImpact(b);
            var hits = ev.FindAll(e => e.Type == BattleEventType.EnemyHit);
            var jumps = ev.FindAll(e => e.Type == BattleEventType.ChainJumped);
            Assert.AreEqual(s.Chain + 1, hits.Count);
            Assert.AreEqual(s.Chain, jumps.Count);

            int bolt = ev.Find(e => e.Type == BattleEventType.ProjectileImpact).Id;
            for (int i = 0; i <= s.Chain; i++)
            {
                float damage = s.Damage * (float)Math.Pow(s.ChainFalloff, i);
                Assert.AreEqual(b.Enemies[i].Id, hits[i].Id, $"{i}번째");
                Assert.AreEqual(damage, hits[i].Amount, 1e-3f, $"{i}번째");
                if (i == 0) continue;
                Assert.AreEqual(bolt, jumps[i - 1].Id);
                Assert.AreEqual(damage, jumps[i - 1].Amount, 1e-3f);
                Assert.AreEqual(b.Enemies[i].Distance, jumps[i - 1].Position.X, 0.02f);
            }
            Assert.AreEqual(1000f, b.Enemies[s.Chain + 1].Hp, 1e-3f, "마지막 적은 안 맞는다");
        }

        [Test]
        public void Chain_picks_the_nearest_not_the_first_in_list()
        {
            // 나오는 때 0, 1.4, 2.0초: 가운데 적에서 앞은 1.4, 뒤는 0.6 떨어져 있다.
            var b = Wave(1000f, 0f, Minions(1), Minions(1, startDelay: 1.4f), Minions(1, startDelay: 2.0f));
            Ticks(b, 5 * 60);
            b.Damage(b.Enemies[0], 100f);
            b.Damage(b.Enemies[2], 100f);
            Tower t = Place(b, Tier.BranchA, Beside5);
            t.Priority = TargetPriority.Strongest;

            var hits = FirstImpact(b).FindAll(e => e.Type == BattleEventType.EnemyHit && e.Amount != 100f);
            Assert.AreEqual(b.Enemies[1].Id, hits[0].Id);
            Assert.AreEqual(b.Enemies[2].Id, hits[1].Id, "목록 앞의 적(1.4)이 아니라 가까운 적(0.6)");
            Assert.AreEqual(2, hits.Count, "그 적에서 남은 적까지는 2.0이라 끊긴다");
        }

        [Test]
        public void Chain_stops_when_no_one_is_near()
        {
            float gap = Stats(Tier.BranchA).ChainRange + 1f;
            var b = Wave(1000f, 0f, Minions(2, gap));
            Ticks(b, 5 * 60);
            Place(b, Tier.BranchA, Beside5);

            var ev = FirstImpact(b);
            Assert.AreEqual(1, Count(ev, BattleEventType.EnemyHit));
            Assert.AreEqual(0, Count(ev, BattleEventType.ChainJumped));
            Assert.AreEqual(1000f, b.Enemies[1].Hp, 1e-3f);
        }

        [Test]
        public void Beam_ramps_on_one_target_and_resets_on_switch()
        {
            TowerStats s = Stats(Tier.BranchB);
            var b = Wave(1000f, 0.6f, Minions(2));
            Ticks(b, 150); // x=2.5, 1.5
            Tower t = Place(b, Tier.BranchB, Beside5);
            var ev = new List<BattleEvent>();

            Ticks(b, 1, ev);
            Enemy first = b.Enemies[0];
            Assert.AreEqual(first.Id, t.BeamTargetId);
            Assert.AreEqual(1f, t.BeamPower, 1e-4f);
            Assert.AreEqual(1000f - s.Damage * Dt, first.Hp, 1e-3f, "갑옷을 무시한다");

            Ticks(b, 120, ev);
            Assert.AreEqual(1f + s.BeamRamp * 2f, t.BeamPower, 1e-3f);
            Assert.AreEqual(0, b.Projectiles.Count);
            Assert.AreEqual(0, Count(ev, BattleEventType.TowerFired));
            Assert.AreEqual(0, Count(ev, BattleEventType.EnemyHit));

            b.Damage(first, 5000f);
            Ticks(b, 1, ev);
            Assert.AreEqual(b.Enemies[0].Id, t.BeamTargetId);
            Assert.AreNotEqual(first.Id, t.BeamTargetId);
            Assert.AreEqual(1f, t.BeamPower, 1e-4f);
        }

        [Test]
        public void Beam_resets_when_the_target_leaves_range()
        {
            var b = Wave(1000f, 0f, Minions(1));
            Ticks(b, 7 * 60);
            Tower t = Place(b, Tier.BranchB, Beside5);
            Ticks(b, 30);
            Assert.IsNotNull(t.BeamTargetId);
            Assert.Greater(t.BeamPower, 1f);

            Ticks(b, 60); // x=8.5: 사거리 밖
            Assert.IsNull(t.BeamTargetId);
            Assert.AreEqual(1f, t.BeamPower, 1e-4f);
        }

        [Test]
        public void Beam_power_caps_at_max()
        {
            TowerStats s = Stats(Tier.BranchB);
            var b = Wave(1000f, 0f, Minions(1));
            Ticks(b, 126); // x=2.1
            Tower t = Place(b, Tier.BranchB, Beside5);
            Ticks(b, (int)((s.BeamMax - 1f) / s.BeamRamp * 60f) + 30);
            Assert.AreEqual(s.BeamMax, t.BeamPower, 1e-4f);

            float hp = b.Enemies[0].Hp;
            Ticks(b, 1);
            Assert.AreEqual(s.Damage * s.BeamMax * Dt, hp - b.Enemies[0].Hp, 1e-3f);
        }

        [Test]
        public void Beam_events_come_every_half_second()
        {
            var b = Wave(1000f, 0f, Minions(1));
            Ticks(b, 150);
            Tower t = Place(b, Tier.BranchB, Beside5);
            var at = new List<int>();
            var ev = new List<BattleEvent>();
            float reported = 0f;
            for (int i = 1; i <= 120; i++)
            {
                ev.Clear();
                Ticks(b, 1, ev);
                foreach (var e in ev)
                {
                    if (e.Type != BattleEventType.BeamTick) continue;
                    Assert.AreEqual(t.Id, e.Id);
                    Assert.AreEqual(b.Enemies[0].Distance, e.Position.X, 1e-3f);
                    reported += e.Amount;
                    at.Add(i);
                }
            }
            CollectionAssert.AreEqual(new[] { 30, 60, 90, 120 }, at);
            Assert.AreEqual(1000f - b.Enemies[0].Hp, reported, 1e-2f);
        }

        [Test]
        public void Beam_reports_the_rest_before_the_enemy_dies()
        {
            float hp = Stats(Tier.BranchB).Damage * 0.3f;
            var b = Wave(hp, 0f, Minions(1));
            Ticks(b, 150);
            Tower t = Place(b, Tier.BranchB, Beside5);
            var ev = new List<BattleEvent>();
            Ticks(b, 60, ev);

            int tick = ev.FindIndex(e => e.Type == BattleEventType.BeamTick);
            int died = ev.FindIndex(e => e.Type == BattleEventType.EnemyDied);
            Assert.Greater(died, -1);
            Assert.That(tick, Is.InRange(0, died - 1));
            Assert.AreEqual(1, Count(ev, BattleEventType.BeamTick));
            Assert.GreaterOrEqual(ev[tick].Amount, hp);
            Assert.IsNull(t.BeamTargetId);
        }

        [Test]
        public void Beam_reports_the_rest_when_something_else_finishes_the_target()
        {
            var b = Wave(1000f, 0f, Minions(1));
            Ticks(b, 200);
            Tower beam = Place(b, Tier.BranchB, Beside5);
            Ticks(b, 5);
            Assert.IsTrue(b.TryPlace(TowerKind.Archer, new Vec2(5, -2), out Tower archer));
            Ticks(b, 1);
            Assert.AreEqual(1, b.Projectiles.Count);
            Enemy e = b.Enemies[0];
            e.Hp = archer.Stats.Damage; // 광선이 조금 깎은 뒤 화살이 끝낸다.

            var ev = new List<BattleEvent>();
            b.DrainEvents(ev);
            for (int i = 0; i < 60 && e.Alive; i++)
            {
                ev.Clear();
                Ticks(b, 1, ev);
            }

            Assert.IsFalse(e.Alive);
            Assert.IsNull(beam.BeamTargetId);
            int hit = ev.FindIndex(x => x.Type == BattleEventType.EnemyHit);
            int tick = ev.FindIndex(x => x.Type == BattleEventType.BeamTick);
            int died = ev.FindIndex(x => x.Type == BattleEventType.EnemyDied);
            Assert.Greater(hit, -1, "화살이 끝냈다");
            Assert.That(tick, Is.InRange(0, died - 1));
            Assert.AreEqual(1, Count(ev, BattleEventType.BeamTick));
        }

        [Test]
        public void Beam_keeps_its_target_while_alive_and_in_range()
        {
            var b = Wave(1000f, 0f, Minions(2));
            Ticks(b, 200);
            Enemy first = b.Enemies[0], second = b.Enemies[1];
            b.Damage(second, 100f);
            Tower t = Place(b, Tier.BranchB, Beside5);
            t.Priority = TargetPriority.Strongest;
            Ticks(b, 1);
            Assert.AreEqual(first.Id, t.BeamTargetId);

            b.Damage(first, 500f);
            Assert.Greater(second.Hp, first.Hp);
            Ticks(b, 60);
            Assert.AreEqual(first.Id, t.BeamTargetId);
            Assert.Greater(t.BeamPower, 1f);
        }
    }
}
