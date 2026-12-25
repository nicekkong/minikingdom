using System.Collections.Generic;
using NUnit.Framework;
using static MiniKingdom.Core.Tests.TestBattles;

namespace MiniKingdom.Core.Tests
{
    public class FrostTests
    {
        const float Dt = 1f / 60f;

        // 길은 y=0 직선(x 0~10), 병사는 속도 1이라 나온 지 t초면 x=t.
        static readonly Vec2 Beside5 = new Vec2(5, 2);
        static readonly Vec2 Below5 = new Vec2(5, -2);

        static Battle Wave(float armor, float resist, params SpawnGroup[] groups)
        {
            var b = Make(new[] { new WaveDef(groups) }, 20, 1000f, 5000, minionArmor: armor, minionControlResist: resist);
            b.StartNextWave();
            return b;
        }

        static Battle Wave(params SpawnGroup[] groups) => Wave(0f, 0f, groups);

        static Tower Place(Battle b, TowerKind kind, Tier tier, Vec2 pos)
        {
            Assert.IsTrue(b.TryPlace(kind, pos, out Tower t));
            t.Tier = tier;
            return t;
        }

        static Tower Frost(Battle b, Tier tier, Vec2 pos) => Place(b, TowerKind.Frost, tier, pos);

        static TowerStats Stats(Tier tier) => TowerCatalog.Stats(TowerKind.Frost, tier);

        static List<BattleEvent> Ticks(Battle b, int n)
        {
            var ev = new List<BattleEvent>();
            Run(b, n * Dt, ev);
            return ev;
        }

        [Test]
        public void Frost_pulses_magic_damage_at_every_tier()
        {
            foreach (Tier tier in (Tier[])System.Enum.GetValues(typeof(Tier)))
            {
                Assert.AreEqual(AttackStyle.Pulse, TowerCatalog.Style(TowerKind.Frost, tier), tier.ToString());
                Assert.Greater(TowerCatalog.Cost(TowerKind.Frost, tier), 0, tier.ToString());
            }
            Assert.AreEqual(DamageType.Magic, TowerCatalog.DamageOf(TowerKind.Frost));
        }

        [Test]
        public void Pulse_slows_everyone_in_range()
        {
            TowerStats s = Stats(Tier.Base);
            var b = Wave(0.6f, 0f, Minions(3), Minions(1, startDelay: 5.5f));
            Ticks(b, 6 * 60); // x=6, 5, 4, 0.5
            // 앞의 셋은 (5,2)에서 2~2.24, 넷째는 4.9 떨어져 있다.
            Assert.That(s.Range, Is.InRange(2.24f, 4.8f), "가정");
            Tower t = Frost(b, Tier.Base, Beside5);
            var ev = Ticks(b, 1);

            Assert.AreEqual(1, Count(ev, BattleEventType.FrostPulse));
            BattleEvent pulse = ev.Find(e => e.Type == BattleEventType.FrostPulse);
            Assert.AreEqual(t.Id, pulse.Id);
            Assert.AreEqual(t.Position.Y, pulse.Position.Y, 1e-4f);
            Assert.AreEqual(s.Range, pulse.Amount, 1e-4f);
            Assert.AreEqual(3, Count(ev, BattleEventType.EnemyHit));
            Assert.AreEqual(0, b.Projectiles.Count);

            for (int i = 0; i < 3; i++)
            {
                Enemy e = b.Enemies[i];
                Assert.AreEqual(s.Slow, e.Slow, 1e-4f);
                Assert.AreEqual(s.SlowTime, e.SlowLeft, 1e-4f);
                Assert.AreEqual(1000f - s.Damage, e.Hp, 1e-3f, "갑옷을 무시한다");
            }
            Assert.AreEqual(0f, b.Enemies[3].Slow);
            Assert.AreEqual(1000f, b.Enemies[3].Hp, 1e-3f);
        }

        [Test]
        public void Strongest_slow_wins_and_does_not_stack()
        {
            var b = Wave(Minions(1));
            Ticks(b, 5 * 60);
            Enemy e = b.Enemies[0];
            e.Slow = 0.1f;
            e.SlowLeft = 5f;
            Frost(b, Tier.FinalB, Beside5);
            Frost(b, Tier.Base, Below5);
            Ticks(b, 1);

            Assert.AreEqual(Stats(Tier.FinalB).Slow, e.Slow, 1e-4f);
            Assert.AreEqual(5f - Dt, e.SlowLeft, 1e-4f, "남은 시간은 긴 쪽");
        }

        [Test]
        public void Slowed_enemy_walks_slower()
        {
            TowerStats s = Stats(Tier.Base);
            var b = Wave(Minions(1));
            Ticks(b, 5 * 60);
            Tower t = Frost(b, Tier.Base, Beside5);
            Ticks(b, 1);
            Assert.IsTrue(b.TrySell(t.Id, out _));
            Enemy e = b.Enemies[0];
            float speed = e.Def.Speed;

            float from = e.Distance;
            Ticks(b, 60);
            Assert.AreEqual(speed * (1f - s.Slow), e.Distance - from, 1e-3f);

            from = e.Distance;
            Ticks(b, 60);
            Assert.That(s.SlowTime, Is.InRange(1f, 2f), "가정: 둘째 1초 안에 풀린다");
            float slowed = s.SlowTime - 1f;
            Assert.AreEqual(speed * (1f - slowed * s.Slow), e.Distance - from, 1e-3f, "감속은 시간이 지나면 풀린다");
            Assert.AreEqual(0f, e.Slow);
            Assert.AreEqual(0f, e.SlowLeft);
        }

        [TestCase(Tier.BranchA)]
        [TestCase(Tier.FinalA)]
        public void Freeze_comes_every_few_seconds(Tier tier)
        {
            TowerStats s = Stats(tier);
            var b = Wave(Minions(1));
            Ticks(b, 5 * 60);
            Enemy e = b.Enemies[0];
            Frost(b, tier, Beside5);

            var frozenAt = new List<int>();
            var ev = new List<BattleEvent>();
            int pulses = 0;
            for (int i = 0; i < 12 * 60; i++)
            {
                e.Distance = 5f; // 사거리 안에 붙들어 둔다.
                ev.Clear();
                b.Tick(Dt);
                b.DrainEvents(ev);
                if (Count(ev, BattleEventType.FrostPulse) == 0) continue;
                if (Count(ev, BattleEventType.Frozen) > 0)
                {
                    Assert.AreEqual(1, Count(ev, BattleEventType.Frozen));
                    Assert.AreEqual(e.Id, ev.Find(x => x.Type == BattleEventType.Frozen).Id);
                    Assert.AreEqual(s.FreezeTime, e.FrozenLeft, 1e-4f);
                    Assert.AreEqual(s.FreezeTime, e.StunLeft, 1e-4f);
                    frozenAt.Add(pulses);
                }
                pulses++;
            }

            int every = (int)System.Math.Ceiling(s.FreezeEvery / s.Interval);
            var expected = new List<int>();
            for (int p = 0; p < pulses; p += every) expected.Add(p);
            Assert.Greater(expected.Count, 2);
            CollectionAssert.AreEqual(expected, frozenAt);
        }

        [Test]
        public void Frozen_enemy_stands_still_and_thaws()
        {
            TowerStats s = Stats(Tier.BranchA);
            var b = Wave(Minions(1));
            Ticks(b, 5 * 60);
            Tower t = Frost(b, Tier.BranchA, Beside5);
            Ticks(b, 1);
            Assert.IsTrue(b.TrySell(t.Id, out _));
            Enemy e = b.Enemies[0];
            float from = e.Distance;

            Ticks(b, (int)(s.FreezeTime * 60f) - 1);
            Assert.AreEqual(from, e.Distance, 1e-4f);
            Assert.Greater(e.FrozenLeft, 0f);
            Ticks(b, 2);
            Assert.AreEqual(0f, e.FrozenLeft);
            Assert.Greater(e.Distance, from);
        }

        [Test]
        public void Chill_makes_slowed_enemies_take_more()
        {
            TowerStats s = Stats(Tier.BranchB);
            var b = Wave(Minions(1));
            Ticks(b, 5 * 60);
            Tower t = Frost(b, Tier.BranchB, Beside5);
            var ev = Ticks(b, 1);
            Assert.AreEqual(s.Damage * (1f + s.Vulnerable), ev.Find(x => x.Type == BattleEventType.EnemyHit).Amount, 1e-3f, "파동 자신도");

            Enemy e = b.Enemies[0];
            float hp = e.Hp;
            b.Damage(e, 10f);
            Assert.AreEqual(10f * (1f + s.Vulnerable), hp - e.Hp, 1e-3f);

            Assert.IsTrue(b.TrySell(t.Id, out _));
            Ticks(b, (int)(s.SlowTime * 60f) + 2);
            hp = e.Hp;
            b.Damage(e, 10f);
            Assert.AreEqual(10f, hp - e.Hp, 1e-3f, "감속이 풀리면 끝");
        }

        [Test]
        public void Strongest_chill_wins_and_applies_after_armor()
        {
            var b = Wave(0.5f, 0f, Minions(1));
            Ticks(b, 5 * 60);
            Frost(b, Tier.FinalB, Beside5);
            Frost(b, Tier.BranchB, Below5);
            Ticks(b, 1);

            Enemy e = b.Enemies[0];
            float hp = e.Hp;
            b.Damage(e, 10f);
            Assert.AreEqual(10f * 0.5f * (1f + Stats(Tier.FinalB).Vulnerable), hp - e.Hp, 1e-3f);
        }

        [Test]
        public void Plain_slow_does_not_keep_chill_alive()
        {
            var b = Wave(Minions(1));
            Ticks(b, 5 * 60);
            Enemy e = b.Enemies[0];
            Tower chill = Frost(b, Tier.BranchB, Beside5);
            Ticks(b, 1);
            Assert.IsTrue(b.TrySell(chill.Id, out _));
            Frost(b, Tier.Base, Beside5);
            for (int i = 0; i < 3 * 60; i++)
            {
                e.Distance = 5f;
                b.Tick(Dt);
            }

            Assert.Greater(e.SlowLeft, 0f);
            float hp = e.Hp;
            b.Damage(e, 10f);
            Assert.AreEqual(10f, hp - e.Hp, 1e-3f);
        }

        [Test]
        public void Chill_boosts_fire_and_beam_too()
        {
            var b = Wave(Minions(1));
            Ticks(b, 150);
            Enemy e = b.Enemies[0];
            e.Vulnerable = 0.4f;
            e.VulnerableLeft = 100f;

            Tower beam = Place(b, TowerKind.Magic, Tier.BranchB, Beside5);
            float hp = e.Hp;
            Ticks(b, 1);
            Assert.AreEqual(beam.Stats.Damage * Dt * 1.4f, hp - e.Hp, 1e-3f, "광선");
            Assert.IsTrue(b.TrySell(beam.Id, out _));

            Tower fire = Place(b, TowerKind.Catapult, Tier.BranchB, Below5);
            var hits = new List<BattleEvent>();
            for (int i = 0; i < 5 * 60 && hits.Count < 2; i++)
                hits.AddRange(Ticks(b, 1).FindAll(x => x.Type == BattleEventType.EnemyHit));
            Assert.AreEqual(2, hits.Count);
            Assert.AreEqual(fire.Stats.FireDps * Battle.DamageReportSeconds * 1.4f, hits[1].Amount, 1e-2f, "불 알림 한 번치");
        }

        [Test]
        public void Control_resist_shortens_freeze_and_stun()
        {
            var b = Wave(0f, 0.5f, Minions(1));
            Ticks(b, 5 * 60);
            Enemy e = b.Enemies[0];
            Tower frost = Frost(b, Tier.BranchA, Beside5);
            Ticks(b, 1);
            Assert.AreEqual(Stats(Tier.BranchA).FreezeTime * 0.5f, e.FrozenLeft, 1e-4f);
            Assert.AreEqual(e.FrozenLeft, e.StunLeft, 1e-4f);
            Assert.IsTrue(b.TrySell(frost.Id, out _));
            Ticks(b, 2 * 60);

            Tower catapult = Place(b, TowerKind.Catapult, Tier.BranchA, Below5);
            for (int i = 0; i < 2 * 60 && e.StunLeft <= 0f; i++) b.Tick(Dt);
            Assert.AreEqual(catapult.Stats.Stun * 0.5f, e.StunLeft, 1e-4f);
            Assert.AreEqual(0f, e.FrozenLeft, "기절은 얼음이 아니다");
        }

        [Test]
        public void Boulder_leads_a_slowed_enemy_by_its_slowed_speed()
        {
            var b = Wave(Minions(1));
            Ticks(b, 5 * 60);
            Enemy e = b.Enemies[0];
            e.Slow = 0.5f;
            e.SlowLeft = 100f;
            Place(b, TowerKind.Catapult, Tier.Base, Below5);
            Ticks(b, 1);

            float walk = e.Def.Speed * 0.5f * TowerCatalog.BoulderFlightTime;
            Assert.AreEqual(e.Distance + walk, b.Projectiles[0].To.X, 1e-3f);
        }

        [Test]
        public void No_pulse_without_enemies()
        {
            float range = Stats(Tier.Base).Range;
            // (5,2)의 서리탑 사거리에 길 위의 병사가 들어오는 x. 속도 1이라 x초 뒤다.
            float enter = 5f - (float)System.Math.Sqrt(range * range - 4f);
            Assert.That(enter, Is.InRange(1f, 4.5f), "가정");
            var b = Wave(Minions(1));
            Frost(b, Tier.Base, Beside5);
            int quiet = (int)((enter - 0.25f) * 60f);
            Assert.AreEqual(0, Count(Ticks(b, quiet), BattleEventType.FrostPulse), "아직 사거리 밖");
            var ev = Ticks(b, 30);
            Assert.AreEqual(1, Count(ev, BattleEventType.FrostPulse), "들어오면 바로 쏜다");
        }
    }
}
