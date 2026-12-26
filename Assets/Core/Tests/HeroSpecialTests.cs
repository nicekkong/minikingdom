using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static MiniKingdom.Core.Tests.TestBattles;

namespace MiniKingdom.Core.Tests
{
    public class HeroSpecialTests
    {
        const float Dt = 1f / 60f;

        // 길은 y=0 직선(x 0~10), 길 폭(반) 1. 병사는 속도 1, 영웅에게 1초마다 5 피해.
        static readonly Vec2 At5 = new Vec2(5, 0);

        static HeroStats Stats(HeroKind kind) => HeroCatalog.Stats(kind);

        static Battle Wave(float hp, params SpawnGroup[] groups)
        {
            var b = Make(new[] { new WaveDef(groups) }, 20, hp, 1000);
            b.StartNextWave();
            return b;
        }

        static Hero Hire(Battle b, HeroKind kind, Vec2 pos)
        {
            Assert.AreEqual(HeroResult.Ok, b.TryHireHero(kind, pos));
            return b.Hero;
        }

        static void RunUntil(Battle b, List<BattleEvent> events, System.Func<bool> done, float maxSeconds = 60f)
        {
            for (int i = 0; i < (int)(maxSeconds * 60f) && !done(); i++)
            {
                b.Tick(Dt);
                b.DrainEvents(events);
            }
            Assert.IsTrue(done(), "시간 안에 조건이 이루어지지 않았다");
        }

        [Test]
        public void Special_then_cooldown()
        {
            foreach (HeroKind kind in HeroCatalog.Kinds)
            {
                var b = Make(new[] { new WaveDef(Minions(1)) }, 20, 30f, 1000);
                Hero h = Hire(b, kind, At5);
                var ev = new List<BattleEvent>();
                Assert.AreEqual(0f, h.SpecialLeft);

                Assert.AreEqual(HeroResult.Ok, b.TrySpecial(h.Position), kind.ToString());
                b.DrainEvents(ev);
                Assert.AreEqual(Stats(kind).SpecialCooldown, h.SpecialLeft, 1e-6f, kind.ToString());
                BattleEvent special = ev.Single(x => x.Type == BattleEventType.HeroSpecial);
                Assert.AreEqual((int)kind, special.Id);
                Assert.AreEqual(Stats(kind).SpecialRadius, special.Amount, 1e-6f);

                Assert.AreEqual(HeroResult.Cooling, b.TrySpecial(h.Position), kind.ToString());
                Run(b, Stats(kind).SpecialCooldown - 0.5f);
                Assert.AreEqual(HeroResult.Cooling, b.TrySpecial(h.Position), kind.ToString());
                Run(b, 0.6f);
                Assert.AreEqual(0f, h.SpecialLeft, kind.ToString());
                Assert.AreEqual(HeroResult.Ok, b.TrySpecial(h.Position), kind.ToString());
            }
        }

        [Test]
        public void Special_needs_a_hero_and_an_open_battle()
        {
            var b = Make(new[] { new WaveDef(Minions(1)) }, 20, 30f, 1000);
            Assert.AreEqual(HeroResult.NotNow, b.TrySpecial(At5), "부르기 전");
            Assert.AreEqual(0f, b.HeroSpecialRange);

            var won = Make(new[] { new WaveDef(Minions(1)) }, 20, 30f, 1000);
            Hero h = Hire(won, HeroKind.Knight, At5);
            won.StartNextWave();
            Run(won, 15f);
            Assert.AreEqual(BattleState.Won, won.State);
            Assert.AreEqual(HeroResult.NotNow, won.TrySpecial(h.Position), "끝난 판");
            Assert.AreEqual(0f, h.SpecialLeft);
        }

        [Test]
        public void Dead_hero_cannot_special()
        {
            var b = Wave(1e6f, Minions(1));
            Hero h = Hire(b, HeroKind.Mage, At5);
            RunUntil(b, new List<BattleEvent>(), () => h.State == HeroState.Dead);
            Assert.AreEqual(HeroResult.Dead, b.TrySpecial(h.Position));
            Assert.AreEqual(0f, h.SpecialLeft, "쿨타임을 쓰지 않는다");
        }

        [Test]
        public void Taunt_stops_everyone_in_radius_beyond_block_count()
        {
            var b = Wave(1e6f, Minions(5, 0.3f));
            Hero h = Hire(b, HeroKind.Knight, At5);
            var ev = new List<BattleEvent>();
            // 맨 앞이 4.3에 오면(막히기 직전) 다섯 마리가 3.1~4.3에 있다(기사에서 반경 2 안).
            RunUntil(b, ev, () => b.Enemies.Count == 5 && b.Enemies[0].Distance >= 4.3f);
            Assert.Greater(5, Stats(HeroKind.Knight).BlockCount);

            Assert.AreEqual(HeroResult.Ok, b.TrySpecial(default));
            Assert.AreEqual(Stats(HeroKind.Knight).SpecialSeconds, h.TauntLeft, 1e-6f);
            float[] before = b.Enemies.Select(e => e.Distance).ToArray();
            foreach (Enemy e in b.Enemies) Assert.AreEqual(Stats(HeroKind.Knight).SpecialSeconds, e.TauntLeft, 1e-6f);

            ev.Clear();
            Run(b, 2.5f, ev);
            for (int i = 0; i < 5; i++) Assert.AreEqual(before[i], b.Enemies[i].Distance, 1e-5f, $"{i}번째 적이 걸었다");
            var attackers = new HashSet<int>(ev.Where(x => x.Type == BattleEventType.HeroHurt).Select(x => x.Id));
            Assert.AreEqual(5, attackers.Count, "다섯 마리 모두 기사를 친다");
        }

        [Test]
        public void Taunt_does_not_pull()
        {
            var b = Wave(1e6f, Minions(1));
            Hero h = Hire(b, HeroKind.Knight, At5);
            RunUntil(b, new List<BattleEvent>(), () => b.Enemies.Count == 1 && b.Enemies[0].Distance >= 3.5f);
            Enemy e = b.Enemies[0];
            float before = e.Distance;

            Assert.AreEqual(HeroResult.Ok, b.TrySpecial(default));
            Run(b, Stats(HeroKind.Knight).SpecialSeconds - 0.1f);
            Assert.AreEqual(before, e.Distance, 1e-5f, "끌어오지 않고 그 자리에 멈춘다");
            Assert.IsFalse(e.Blocked);

            Run(b, 0.5f);
            Assert.AreEqual(0f, e.TauntLeft);
            Assert.AreEqual(0f, h.TauntLeft);
            Assert.Greater(e.Distance, before, "도발이 끝나면 다시 걷는다");
        }

        [Test]
        public void Taunt_reduces_knight_damage()
        {
            var b = Wave(1e6f, Minions(1));
            Hero h = Hire(b, HeroKind.Knight, At5);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => ev.Any(x => x.Type == BattleEventType.HeroHurt));
            float full = ev.Last(x => x.Type == BattleEventType.HeroHurt).Amount;
            Assert.AreEqual(5f, full, 1e-6f);

            Assert.AreEqual(HeroResult.Ok, b.TrySpecial(default));
            ev.Clear();
            Run(b, Stats(HeroKind.Knight).SpecialSeconds - 0.1f, ev);
            List<float> hurt = ev.Where(x => x.Type == BattleEventType.HeroHurt).Select(x => x.Amount).ToList();
            Assert.Greater(hurt.Count, 0);
            foreach (float amount in hurt) Assert.AreEqual(full * Stats(HeroKind.Knight).SpecialPower, amount, 1e-5f);
            Assert.LessOrEqual(hurt.Count, 3, "막히고 도발된 적도 간격(1초)마다 한 번만 친다");

            ev.Clear();
            Run(b, 1.5f, ev);
            Assert.AreEqual(full, ev.Last(x => x.Type == BattleEventType.HeroHurt).Amount, 1e-6f, "도발이 끝나면 그대로 받는다");
        }

        [Test]
        public void King_taunt_is_shorter()
        {
            var path = new MapPath(new[] { new Vec2(0, 0), new Vec2(30, 0) });
            var map = new MapDef("test", path, 1f, new Vec2(-5, -5), new Vec2(35, 5), new List<Circle>());
            var wave = new WaveDef(new SpawnGroup(EnemyKind.King, 1, 0f, 0f), new SpawnGroup(EnemyKind.Minion, 1, 0f, 0f));
            var b = new Battle(new BattleConfig(map, new[] { wave }, EnemyCatalog.All, 5000, 20));
            Hero h = Hire(b, HeroKind.Knight, new Vec2(1.5f, 0));
            b.StartNextWave();
            b.Tick(Dt);
            Enemy king = b.Enemies.Single(e => e.Def.Kind == EnemyKind.King);
            Enemy minion = b.Enemies.Single(e => e.Def.Kind == EnemyKind.Minion);

            Assert.AreEqual(HeroResult.Ok, b.TrySpecial(default));
            float seconds = Stats(HeroKind.Knight).SpecialSeconds;
            Assert.AreEqual(0.5f, king.Def.ControlResist);
            Assert.AreEqual(seconds * (1f - king.Def.ControlResist), king.TauntLeft, 1e-5f);
            Assert.AreEqual(seconds, minion.TauntLeft, 1e-5f);

            float kingBefore = king.Distance, minionBefore = minion.Distance;
            Run(b, seconds * 0.5f + 0.2f);
            Assert.Greater(king.Distance, kingBefore, "왕은 먼저 풀려 걷는다");
            Assert.AreEqual(minionBefore, minion.Distance, 1e-5f, "병사는 아직 멈춰 있다");
        }

        [Test]
        public void Frozen_or_stunned_taunted_enemy_does_not_hit()
        {
            foreach (bool freeze in new[] { true, false })
            {
                var b = Wave(1e6f, Minions(1));
                Hire(b, HeroKind.Knight, At5);
                RunUntil(b, new List<BattleEvent>(), () => b.Enemies.Count == 1 && b.Enemies[0].Distance >= 3.5f);
                Enemy e = b.Enemies[0];
                Assert.AreEqual(HeroResult.Ok, b.TrySpecial(default));
                if (freeze) b.Freeze(e, 5f);
                else b.Control(e, 5f); // 얼리지 않은 기절만
                Assert.AreEqual(freeze ? 5f : 0f, e.FrozenLeft, 1e-4f);
                var ev = new List<BattleEvent>();
                Run(b, Stats(HeroKind.Knight).SpecialSeconds, ev);
                Assert.AreEqual(0, Count(ev, BattleEventType.HeroHurt), freeze ? "얼림" : "기절");
            }
        }

        // 영웅을 5에 세우고 병사가 enemyAt에 오면 9 쪽으로 걷게 한다. 한 Tick 뒤라 걷는 중이다.
        static Battle WalkingHero(HeroKind kind, float enemyAt, out Hero h)
        {
            var b = Wave(1e6f, Minions(1));
            h = Hire(b, kind, At5);
            RunUntil(b, new List<BattleEvent>(), () => b.Enemies.Count == 1 && b.Enemies[0].Distance >= enemyAt);
            Assert.AreEqual(HeroResult.Ok, b.TryMoveHero(new Vec2(9, 0)));
            b.Tick(Dt);
            Assert.AreEqual(HeroState.Walking, h.State);
            return b;
        }

        [Test]
        public void Walking_knight_stops_and_taunts()
        {
            Battle b = WalkingHero(HeroKind.Knight, 3.5f, out Hero h);
            Enemy e = b.Enemies[0];
            Assert.AreEqual(HeroResult.Ok, b.TrySpecial(default));
            Assert.AreEqual(HeroState.Standing, h.State, "멈춰서 쓴다");
            Assert.AreEqual(h.PathDistance, h.Destination);
            Assert.Greater(e.TauntLeft, 0f);

            float stoodAt = h.PathDistance, enemyAt = e.Distance;
            var ev = new List<BattleEvent>();
            Run(b, 1.5f, ev);
            Assert.AreEqual(stoodAt, h.PathDistance, "도발 동안 기사는 그 자리에 있다");
            Assert.AreEqual(enemyAt, e.Distance, 1e-5f);
            Assert.Greater(ev.Count(x => x.Type == BattleEventType.HeroHurt && x.Id == e.Id), 0, "도발된 적이 기사를 친다");

            Assert.AreEqual(HeroResult.Ok, b.TryMoveHero(new Vec2(9, 0)));
            Assert.AreEqual(0f, h.TauntLeft);
            Assert.AreEqual(0f, e.TauntLeft, "다시 걸으면 도발이 끝난다");
            Run(b, 0.5f);
            Assert.Greater(e.Distance, enemyAt);
        }

        [Test]
        public void Walking_barbarian_stops_and_spins()
        {
            HeroStats s = Stats(HeroKind.Barbarian);
            Battle b = WalkingHero(HeroKind.Barbarian, 4f, out Hero h);
            Enemy e = b.Enemies[0];
            float hp = e.Hp;
            Assert.AreEqual(HeroResult.Ok, b.TrySpecial(default));
            Assert.AreEqual(HeroState.Standing, h.State, "멈춰서 쓴다");
            Assert.AreEqual(h.PathDistance, h.Destination);
            Assert.AreEqual(s.SpecialSeconds, h.SpinLeft, 1e-6f);
            Assert.AreEqual(s.SpecialPower * WhirlwindHit(s), hp - e.Hp, 1e-3f, "바로 한 번 친다");

            float stoodAt = h.PathDistance;
            Run(b, 1f);
            Assert.AreEqual(stoodAt, h.PathDistance, "도는 동안 그 자리에 있다");
        }

        static float WhirlwindHit(HeroStats s) => s.SpecialSeconds / (float)System.Math.Round(s.SpecialSeconds / 0.5f);

        [Test]
        public void Walking_mage_casts_and_keeps_walking()
        {
            Battle b = WalkingHero(HeroKind.Mage, 2f, out Hero h);
            Assert.AreEqual(HeroResult.Ok, b.TrySpecial(h.Position));
            Assert.AreEqual(HeroState.Walking, h.State, "마법사는 걸으며 쓴다");
            Assert.AreEqual(9f, h.Destination, 1e-4f);
        }

        [Test]
        public void Taunt_ends_when_knight_walks_away()
        {
            var b = Wave(1e6f, Minions(1));
            Hire(b, HeroKind.Knight, At5);
            RunUntil(b, new List<BattleEvent>(), () => b.Enemies.Count == 1 && b.Enemies[0].Distance >= 3.5f);
            Enemy e = b.Enemies[0];
            Assert.AreEqual(HeroResult.Ok, b.TrySpecial(default));
            float before = e.Distance;
            Assert.AreEqual(HeroResult.Ok, b.TryMoveHero(new Vec2(9, 0)));
            Assert.AreEqual(0f, b.Hero.TauntLeft);
            Assert.AreEqual(0f, e.TauntLeft);
            Run(b, 0.5f);
            Assert.Greater(e.Distance, before);
        }

        // 바바리안이 병사 둘을 막고 선 판. 셋째 병사는 늦게 나와 회오리가 끝날 때까지 반경 밖이다.
        static Battle BarbarianHoldingTwo(out Hero h)
        {
            var b = Wave(1e6f, Minions(2, 0.3f), Minions(1, 0f, 5.2f));
            h = Hire(b, HeroKind.Barbarian, At5);
            Hero hero = h;
            RunUntil(b, new List<BattleEvent>(), () => hero.Blocking.Count == 2 && b.Enemies.Count == 3);
            return b;
        }

        [Test]
        public void Whirlwind_hits_all_in_radius_for_seconds()
        {
            HeroStats s = Stats(HeroKind.Barbarian);
            Battle spun = BarbarianHoldingTwo(out Hero h);
            Battle plain = BarbarianHoldingTwo(out _);

            Assert.AreEqual(HeroResult.Ok, spun.TrySpecial(default));
            Assert.AreEqual(s.SpecialSeconds, h.SpinLeft, 1e-6f);
            Run(spun, s.SpecialSeconds - 0.1f);
            Run(plain, s.SpecialSeconds - 0.1f);
            Assert.Greater(h.SpinLeft, 0f);
            Assert.AreEqual(2, h.Blocking.Count, "도는 동안에도 막는다");

            Run(spun, 0.2f);
            Run(plain, 0.2f);
            Assert.AreEqual(0f, h.SpinLeft);
            Assert.Greater(h.PathDistance - spun.Enemies[2].Distance, s.SpecialRadius, "셋째 적은 끝까지 반경 밖이었다");
            float total = s.SpecialPower * s.SpecialSeconds;
            for (int i = 0; i < 2; i++)
                Assert.AreEqual(total, plain.Enemies[i].Hp - spun.Enemies[i].Hp, 1e-2f, $"{i}번째 막힌 적");
            Assert.AreEqual(plain.Enemies[2].Hp, spun.Enemies[2].Hp, "반경 밖의 적은 맞지 않는다");
        }

        [Test]
        public void Meteor_out_of_range_is_refused_and_keeps_cooldown()
        {
            var b = Make(new[] { new WaveDef(Minions(1)) }, 20, 30f, 1000);
            Hero h = Hire(b, HeroKind.Mage, At5);
            Assert.AreEqual(Stats(HeroKind.Mage).AttackRange, b.HeroSpecialRange);
            var ev = new List<BattleEvent>();

            Assert.AreEqual(HeroResult.OutOfRange, b.TrySpecial(new Vec2(5f + b.HeroSpecialRange + 0.1f, 0)));
            Assert.AreEqual(HeroResult.OutOfRange, b.TrySpecial(new Vec2(5f, b.HeroSpecialRange + 0.1f)));
            b.DrainEvents(ev);
            Assert.AreEqual(0f, h.SpecialLeft);
            Assert.AreEqual(0, Count(ev, BattleEventType.HeroSpecial));

            Assert.AreEqual(HeroResult.Ok, b.TrySpecial(new Vec2(5f - b.HeroSpecialRange, 0)), "원의 끝은 된다");
        }

        [Test]
        public void Knight_and_barbarian_have_no_special_range()
        {
            foreach (HeroKind kind in new[] { HeroKind.Knight, HeroKind.Barbarian })
            {
                var b = Make(new[] { new WaveDef(Minions(1)) }, 20, 30f, 1000);
                Hire(b, kind, At5);
                Assert.AreEqual(0f, b.HeroSpecialRange);
                Assert.AreEqual(HeroResult.Ok, b.TrySpecial(new Vec2(100, 100)), "target은 보지 않는다");
            }
        }

        // 마법사는 8에 서서 맨 앞 병사를 7.4에서 막는다. 병사 셋이 3 간격이라 맨 앞이 7.3이면 4.3과 1.3에 둘이 있다.
        static Battle MageWithThree()
        {
            var b = Wave(1e6f, Minions(3, 3f));
            Hire(b, HeroKind.Mage, new Vec2(8f, 0));
            RunUntil(b, new List<BattleEvent>(), () => b.Enemies.Count == 3 && b.Enemies[0].Distance >= 7.3f);
            return b;
        }

        [Test]
        public void Meteor_damages_and_stuns_in_radius()
        {
            HeroStats s = Stats(HeroKind.Mage);
            Battle hit = MageWithThree();
            Battle plain = MageWithThree();
            // 가운데 병사가 지연 동안 걸어갈 곳을 노린다. 떨어질 때 다른 둘은 반경 밖이다.
            var target = new Vec2(hit.Enemies[1].Distance + Battle.MeteorDelay * 1f, 0);
            var ev = new List<BattleEvent>();

            Assert.AreEqual(HeroResult.Ok, hit.TrySpecial(target));
            hit.DrainEvents(ev);
            Assert.AreEqual(target.X, ev.Single(x => x.Type == BattleEventType.HeroSpecial).Position.X, 1e-6f);
            Run(hit, Battle.MeteorDelay - 0.1f, ev);
            Run(plain, Battle.MeteorDelay - 0.1f);
            Assert.AreEqual(0, Count(ev, BattleEventType.MeteorImpact), "바로 떨어지지 않는다");
            Assert.AreEqual(plain.Enemies[1].Hp, hit.Enemies[1].Hp);

            Run(hit, 0.2f, ev);
            Run(plain, 0.2f);
            BattleEvent impact = ev.Single(x => x.Type == BattleEventType.MeteorImpact);
            Assert.AreEqual(target.X, impact.Position.X, 1e-6f);
            Assert.AreEqual(target.Y, impact.Position.Y, 1e-6f);
            Assert.AreEqual(s.SpecialRadius, impact.Amount, 1e-6f);

            Assert.AreEqual(s.SpecialPower, plain.Enemies[1].Hp - hit.Enemies[1].Hp, 1e-2f, "반경 안은 마법 피해");
            Assert.Greater(hit.Enemies[1].StunLeft, s.SpecialSeconds - 0.2f, "반경 안은 기절");
            foreach (int i in new[] { 0, 2 })
            {
                Assert.AreEqual(plain.Enemies[i].Hp, hit.Enemies[i].Hp, $"{i}번째 적은 멀쩡하다");
                Assert.AreEqual(0f, hit.Enemies[i].StunLeft, $"{i}번째 적은 기절하지 않는다");
            }
        }
    }
}
