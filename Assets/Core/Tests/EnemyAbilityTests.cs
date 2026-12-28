using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static MiniKingdom.Core.Tests.TestBattles;

namespace MiniKingdom.Core.Tests
{
    public class EnemyAbilityTests
    {
        const float Dt = 1f / 60f;

        static EnemyDef Def(EnemyKind kind) => EnemyCatalog.All[kind];

        // 길은 y=0 직선(x 0~100)이라 Distance가 곧 x다. 적 수치는 카탈로그 그대로다.
        static Battle Make(params SpawnGroup[] groups)
        {
            var path = new MapPath(new[] { new Vec2(0, 0), new Vec2(100, 0) });
            var map = new MapDef("test", path, 1f, new Vec2(-5, -5), new Vec2(105, 5), new List<Circle>());
            var b = new Battle(new BattleConfig(map, new[] { new WaveDef(groups) }, EnemyCatalog.All, 5000, 20));
            b.StartNextWave();
            b.Tick(Dt); // 시작 지연 0인 묶음의 첫 마리를 내보낸다.
            return b;
        }

        static SpawnGroup Group(EnemyKind kind, int count) => new SpawnGroup(kind, count, 0f, 0f);

        static List<Enemy> Of(Battle b, EnemyKind kind) => b.Enemies.Where(e => e.Alive && e.Def.Kind == kind).ToList();

        static List<BattleEvent> Drain(Battle b)
        {
            var ev = new List<BattleEvent>();
            b.DrainEvents(ev);
            return ev;
        }

        static void Kill(Battle b, Enemy e) => b.Damage(e, e.Hp, DamageType.Magic);

        // 마법사를 10에 두고, 병사들을 distances에 둔 뒤 쓰러뜨린다. 5초 뒤 마법사는 10 + 5 * 속도에 있다.
        static float MageAt5 => 10f + 5f * Def(EnemyKind.Mage).Speed;

        static void KillMinionsAt(Battle b, params float[] distances)
        {
            List<Enemy> minions = Of(b, EnemyKind.Minion);
            for (int i = 0; i < distances.Length; i++)
            {
                minions[i].Distance = distances[i];
                Kill(b, minions[i]);
            }
        }

        [Test]
        public void Shield_takes_less_from_arrows_than_from_bolts()
        {
            float Taken(TowerKind kind)
            {
                var b = Make(Group(EnemyKind.Shield, 1));
                Assert.IsTrue(b.TryPlace(kind, new Vec2(1, 2), out _));
                Drain(b);
                var ev = new List<BattleEvent>();
                Run(b, 0.6f, ev); // 첫 발이 맞을 만큼, 둘째 발 전
                return ev.First(x => x.Type == BattleEventType.EnemyHit).Amount;
            }

            float armor = Def(EnemyKind.Shield).Armor;
            Assert.Greater(armor, 0f);
            Assert.AreEqual(TowerCatalog.Stats(TowerKind.Archer, Tier.Base).Damage * (1f - armor), Taken(TowerKind.Archer), 1e-3f);
            Assert.AreEqual(TowerCatalog.Stats(TowerKind.Magic, Tier.Base).Damage, Taken(TowerKind.Magic), 1e-3f);
        }

        [Test]
        public void Mage_revives_recent_minions_nearby_once()
        {
            var b = Make(Group(EnemyKind.Mage, 2), Group(EnemyKind.Minion, 4));
            EnemyDef mageDef = Def(EnemyKind.Mage);
            foreach (Enemy m in Of(b, EnemyKind.Mage)) m.Distance = 10f;
            Run(b, 1f);
            foreach (Enemy m in Of(b, EnemyKind.Mage)) m.Distance = 10f + mageDef.Speed;
            float range = mageDef.ReviveRange;
            float[] near = { MageAt5 - 1f, MageAt5, MageAt5 + 1f };
            KillMinionsAt(b, near[0], near[1], near[2], MageAt5 + range + 0.5f);
            Drain(b);

            var ev = new List<BattleEvent>();
            Run(b, mageDef.ReviveEvery - 1f + 0.1f, ev);

            // 마법사 둘이 2마리씩 되살릴 수 있어도 가까운 시체는 셋뿐이고, 먼 시체는 그대로다.
            List<BattleEvent> revived = ev.FindAll(x => x.Type == BattleEventType.EnemyRevived);
            Assert.AreEqual(3, revived.Count);
            Assert.That(revived.Select(x => x.Position.X).OrderBy(x => x), Is.EqualTo(near).Within(1e-3f));
            List<Enemy> mages = Of(b, EnemyKind.Mage);
            Assert.AreEqual(mageDef.ReviveCount, revived.Count(x => (int)x.Amount == mages[0].Id), "한 마법사는 정해진 수까지만");
            Assert.AreEqual(1, revived.Count(x => (int)x.Amount == mages[1].Id));

            List<Enemy> minions = Of(b, EnemyKind.Minion);
            CollectionAssert.AreEquivalent(revived.Select(x => x.Id), minions.Select(e => e.Id));
            foreach (Enemy e in minions)
            {
                Assert.IsTrue(e.Revived);
                Assert.AreEqual(Def(EnemyKind.Minion).Hp * 0.5f, e.Hp, 1e-3f);
            }

            // 되살아난 적은 다시 쓰러뜨려도 되살아나지 않는다.
            foreach (Enemy e in minions)
            {
                e.Distance = mages[0].Distance + mageDef.Speed;
                Kill(b, e);
            }
            ev.Clear();
            Run(b, mageDef.ReviveEvery, ev);
            Assert.AreEqual(0, Count(ev, BattleEventType.EnemyRevived));
        }

        [Test]
        public void Mage_ignores_old_deaths()
        {
            var b = Make(Group(EnemyKind.Mage, 1), Group(EnemyKind.Minion, 1));
            EnemyDef mageDef = Def(EnemyKind.Mage);
            Of(b, EnemyKind.Mage)[0].Distance = 10f;
            KillMinionsAt(b, 10f + 2f * mageDef.ReviveEvery * mageDef.Speed); // 둘째 때 사거리 안

            var ev = new List<BattleEvent>();
            Run(b, 2f * mageDef.ReviveEvery + 0.1f, ev);

            Assert.AreEqual(0, Count(ev, BattleEventType.EnemyRevived));
        }

        [Test]
        public void Revived_enemies_pay_nothing()
        {
            var b = Make(Group(EnemyKind.Mage, 1), Group(EnemyKind.Minion, 1));
            Of(b, EnemyKind.Mage)[0].Distance = 10f;
            KillMinionsAt(b, MageAt5);
            var mine = new Vec2(MageAt5, 2);
            Assert.IsTrue(b.TryPlace(TowerKind.Mine, mine, out Tower t));
            t.Tier = Tier.FinalB;
            Run(b, Def(EnemyKind.Mage).ReviveEvery + 0.1f);
            Enemy revived = Of(b, EnemyKind.Minion).Single();
            Assert.AreEqual(0, revived.Reward);
            Drain(b);
            int gold = b.Gold;

            Kill(b, revived);

            Assert.AreEqual(gold, b.Gold);
            Assert.AreEqual(0, Count(Drain(b), BattleEventType.BountyPaid));
        }

        [Test]
        public void Mage_death_stops_revival()
        {
            var b = Make(Group(EnemyKind.Mage, 1), Group(EnemyKind.Minion, 1));
            Enemy mage = Of(b, EnemyKind.Mage)[0];
            mage.Distance = 10f;
            KillMinionsAt(b, MageAt5);
            Run(b, 1f);
            Kill(b, mage);

            var ev = new List<BattleEvent>();
            Run(b, 6f, ev);

            Assert.AreEqual(0, Count(ev, BattleEventType.EnemyRevived));
            Assert.AreEqual(BattleState.Won, b.State);
        }

        [Test]
        public void King_summons_at_each_quarter_once()
        {
            var b = Make(Group(EnemyKind.King, 1));
            Enemy king = b.Enemies[0];
            king.Distance = 10f;
            float max = king.Def.Hp;
            int count = king.Def.SummonCount;
            Drain(b);

            b.Damage(king, max * 0.2f, DamageType.Magic); // 80%
            b.Tick(Dt);
            Assert.AreEqual(1, b.Enemies.Count);

            b.Damage(king, max * 0.35f, DamageType.Magic); // 45%: 75와 50을 함께 넘는다
            Assert.AreEqual(1, b.Enemies.Count, "소환은 Tick에서");
            b.Tick(Dt);
            List<BattleEvent> ev = Drain(b);
            List<Enemy> minions = Of(b, EnemyKind.Minion);
            Assert.AreEqual(2 * count, minions.Count);
            List<BattleEvent> summons = ev.FindAll(x => x.Type == BattleEventType.KingSummoned);
            Assert.AreEqual(2, summons.Count);
            foreach (BattleEvent s in summons)
            {
                Assert.AreEqual(king.Id, s.Id);
                Assert.AreEqual(count, s.Amount);
                Assert.AreEqual(king.Distance, s.Position.X, 1e-3f);
            }
            for (int i = 0; i < count; i++)
            {
                Assert.AreEqual(king.Distance - 0.3f * (i + 1), minions[i].Distance, 1e-3f);
                Assert.AreEqual(0, minions[i].Reward);
                Assert.IsFalse(minions[i].Revived);
            }

            Run(b, 0.5f, ev);
            Assert.AreEqual(2 * count, Of(b, EnemyKind.Minion).Count, "넘은 문턱은 다시 부르지 않는다");
            b.Damage(king, max * 0.2f, DamageType.Magic); // 25% 바로 그 값
            b.Tick(Dt);
            b.Damage(king, max * 0.1f, DamageType.Magic);
            b.Tick(Dt);
            Assert.AreEqual(3 * count, Of(b, EnemyKind.Minion).Count);
        }

        [Test]
        public void King_summons_do_not_start_before_the_path()
        {
            var b = Make(Group(EnemyKind.King, 1));
            Enemy king = b.Enemies[0];
            b.Damage(king, king.Def.Hp * 0.3f, DamageType.Magic);
            b.Tick(Dt);

            foreach (Enemy e in Of(b, EnemyKind.Minion)) Assert.AreEqual(0f, e.Distance);
        }

        [Test]
        public void Wave_waits_for_summoned_enemies()
        {
            var b = Make(Group(EnemyKind.King, 1));
            Enemy king = b.Enemies[0];
            b.Damage(king, king.Def.Hp * 0.3f, DamageType.Magic);
            b.Tick(Dt);
            Kill(b, king);
            b.Tick(Dt);
            Assert.AreEqual(BattleState.Fighting, b.State);

            foreach (Enemy e in Of(b, EnemyKind.Minion)) Kill(b, e);
            b.Tick(Dt);
            Assert.AreEqual(BattleState.Won, b.State);
        }

        [Test]
        public void King_leak_ends_the_game_at_once()
        {
            var b = Make(Group(EnemyKind.King, 1));
            b.Enemies[0].Distance = 100f;
            b.Tick(Dt);

            Assert.AreEqual(0, b.Lives);
            Assert.AreEqual(BattleState.Lost, b.State);
        }

        // offset: 거석마다 첫 발을 늦추는 간격. 0이면 모두 함께 쏜다.
        [TestCase(0f)]
        [TestCase(0.6f)]
        [TestCase(1.3f)]
        public void King_walks_at_least_half_the_time_under_heavy_control(float offset)
        {
            // 왕이 100초 내내 모든 타워의 사거리 안에 머물도록 x -1~1을 오가는 길.
            var points = new List<Vec2>();
            for (int i = 0; i <= 40; i++) points.Add(new Vec2(i % 2 == 0 ? -1f : 1f, 0f));
            var map = new MapDef("loop", new MapPath(points), 0.5f, new Vec2(-6, -6), new Vec2(6, 6), new List<Circle>());
            EnemyDef real = Def(EnemyKind.King);
            var king = new EnemyDef(EnemyKind.King, 1e9f, real.Speed, real.Reward, real.LeakDamage,
                real.HeroDamage, real.HeroInterval, real.SoldierDamage, real.SoldierInterval, real.Armor, real.ControlResist, summonCount: real.SummonCount);
            var enemies = new Dictionary<EnemyKind, EnemyDef> { { EnemyKind.King, king } };
            var b = new Battle(new BattleConfig(map, new[] { new WaveDef(Group(EnemyKind.King, 1)) }, enemies, 100000, 20));

            int catapults = 0;
            void Place(TowerKind kind, float x, float y)
            {
                Assert.IsTrue(b.TryPlace(kind, new Vec2(x, y), out Tower t));
                t.Tier = Tier.FinalA;
                if (kind == TowerKind.Catapult) t.Cooldown = offset * catapults++;
            }
            foreach (float x in new[] { -1.5f, 0f, 1.5f }) Place(TowerKind.Frost, x, 1.5f);
            foreach (float x in new[] { -2.1f, -0.7f, 0.7f, 2.1f }) Place(TowerKind.Catapult, x, -1.8f);

            b.StartNextWave();
            b.Tick(Dt);
            Enemy e = b.Enemies[0];
            var ev = new List<BattleEvent>();
            float moved = 0f;
            for (int i = 0; i < 100 * 60; i++)
            {
                float before = e.Distance;
                b.Tick(Dt);
                b.DrainEvents(ev);
                if (e.Distance > before) moved += Dt;
            }

            Assert.IsTrue(e.Alive);
            Assert.Greater(Count(ev, BattleEventType.Frozen), 0);
            Assert.Greater(Count(ev, BattleEventType.ProjectileImpact), 0);
            Assert.GreaterOrEqual(moved, 50f);
        }

        [Test]
        public void Resistant_enemy_ignores_control_until_its_immunity_ends()
        {
            var b = TestBattles.Make(new[] { new WaveDef(Minions(1)) }, minionControlResist: 0.5f);
            b.StartNextWave();
            b.Tick(Dt);
            Enemy e = b.Enemies[0];

            Assert.AreEqual(1f, b.Control(e, 2f), 1e-4f); // 저항 뒤 1초
            Run(b, 0.5f);
            Assert.AreEqual(0f, b.Control(e, 2f), "걸려 있는 동안은 늘어나지 않는다");
            Assert.AreEqual(0.5f, e.StunLeft, 1e-3f);
            Run(b, 1f); // 풀린 지 0.5초
            Assert.AreEqual(0f, b.Control(e, 2f), "걸려 있던 1초 동안은 다시 걸리지 않는다");
            Assert.AreEqual(0f, e.StunLeft);
            Run(b, 0.5f);
            Assert.AreEqual(1f, b.Control(e, 2f), 1e-4f);
        }

        [Test]
        public void Enemy_without_resist_can_be_controlled_again_at_once()
        {
            var b = TestBattles.Make(1);
            b.StartNextWave();
            b.Tick(Dt);
            Enemy e = b.Enemies[0];

            Assert.AreEqual(1f, b.Control(e, 1f), 1e-4f);
            Run(b, 0.5f);
            Assert.AreEqual(1f, b.Control(e, 1f), 1e-4f);
            Assert.AreEqual(1f, e.StunLeft, 1e-3f);
            Run(b, 1f);
            Assert.AreEqual(1f, b.Control(e, 1f), 1e-4f);
        }
    }
}
