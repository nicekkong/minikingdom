using System.Collections.Generic;
using NUnit.Framework;
using static MiniKingdom.Core.Tests.TestBattles;

namespace MiniKingdom.Core.Tests
{
    public class HeroTests
    {
        const float Dt = 1f / 60f;

        // 길은 y=0 직선(x 0~10), 길 폭(반) 1. 병사는 속도 1이라 나온 지 t초면 x=t.
        static readonly Vec2 At5 = new Vec2(5, 0);
        static readonly Vec2 FarFromPath = new Vec2(5, 3);

        static Battle Wave(float hp = 1000f, int gold = 1000, float armor = 0f, params SpawnGroup[] groups)
        {
            var b = Make(new[] { new WaveDef(groups) }, 20, hp, gold, minionArmor: armor);
            b.StartNextWave();
            return b;
        }

        static HeroStats Stats(HeroKind kind) => HeroCatalog.Stats(kind);

        static Hero Hire(Battle b, HeroKind kind, Vec2 pos)
        {
            Assert.AreEqual(HeroResult.Ok, b.TryHireHero(kind, pos));
            return b.Hero;
        }

        static void RunUntil(Battle b, List<BattleEvent> events, System.Func<bool> done, float maxSeconds = 30f)
        {
            for (int i = 0; i < (int)(maxSeconds * 60f) && !done(); i++)
            {
                b.Tick(Dt);
                b.DrainEvents(events);
            }
            Assert.IsTrue(done(), "시간 안에 조건이 이루어지지 않았다");
        }

        static Enemy EnemyById(Battle b, int id)
        {
            foreach (Enemy e in b.Enemies)
                if (e.Id == id) return e;
            return null;
        }

        [Test]
        public void Hire_costs_gold_once()
        {
            var b = Make(new[] { new WaveDef(Minions(1)) }, 20, 30f, 1000);
            var ev = new List<BattleEvent>();
            Assert.IsNull(b.Hero);
            Assert.IsFalse(b.HeroHired);

            Assert.AreEqual(HeroResult.Ok, b.TryHireHero(HeroKind.Knight, At5));
            b.DrainEvents(ev);
            Assert.AreEqual(1000 - 200, b.Gold);
            Assert.AreEqual(200, HeroCatalog.Cost(HeroKind.Knight));
            Assert.AreEqual(1, Count(ev, BattleEventType.HeroHired));
            Assert.IsTrue(b.HeroHired);
            Assert.AreEqual(HeroKind.Knight, b.Hero.Kind);
            Assert.AreEqual(HeroState.Standing, b.Hero.State);
            Assert.AreEqual(5f, b.Hero.PathDistance, 1e-4f);
            Assert.AreEqual(5f, b.Hero.Position.X, 1e-4f);
            Assert.AreEqual(b.Hero.MaxHp, b.Hero.Hp);

            Assert.AreEqual(HeroResult.AlreadyHired, b.TryHireHero(HeroKind.Mage, new Vec2(3, 0)));
            Assert.AreEqual(HeroResult.AlreadyHired, b.TryHireHero(HeroKind.Knight, At5));
            Assert.AreEqual(800, b.Gold);
            Assert.AreEqual(HeroKind.Knight, b.Hero.Kind);
        }

        [Test]
        public void Hire_needs_gold_and_path()
        {
            var poor = Make(new[] { new WaveDef(Minions(1)) }, 20, 30f, 100);
            Assert.AreEqual(HeroResult.NoGold, poor.TryHireHero(HeroKind.Knight, At5));
            Assert.AreEqual(100, poor.Gold);
            Assert.IsNull(poor.Hero);
            Assert.IsFalse(poor.HeroHired);

            var rich = Make(new[] { new WaveDef(Minions(1)) }, 20, 30f, 1000);
            Assert.AreEqual(HeroResult.NotOnPath, rich.CheckHeroSpot(FarFromPath));
            Assert.AreEqual(HeroResult.NotOnPath, rich.TryHireHero(HeroKind.Knight, FarFromPath));
            Assert.AreEqual(1000, rich.Gold);
            Assert.IsNull(rich.Hero);
            Assert.AreEqual(HeroResult.Ok, rich.CheckHeroSpot(new Vec2(5, 0.9f)), "길 폭 안은 길이다");
            Assert.AreEqual(HeroResult.Ok, rich.TryHireHero(HeroKind.Knight, new Vec2(5, 0.9f)));
            Assert.AreEqual(5f, rich.Hero.PathDistance, 1e-4f, "가장 가까운 길 위 지점에 선다");
            Assert.AreEqual(0f, rich.Hero.Position.Y, 1e-4f);
        }

        [Test]
        public void Hero_walks_along_path_then_stands()
        {
            var b = Wave(1000f, 1000, 0f, Minions(1));
            Hero h = Hire(b, HeroKind.Knight, new Vec2(8, 0));
            Assert.AreEqual(HeroResult.Ok, b.TryMoveHero(new Vec2(1, 0.5f)));
            Assert.AreEqual(HeroState.Walking, h.State);
            Assert.AreEqual(1f, h.Destination, 1e-4f);

            // 영웅 x = 8 - v t, 병사 x = t. 걷는 동안 서로 지나친다.
            float v = Stats(HeroKind.Knight).WalkSpeed;
            float arrive = 7f / v;
            Assert.Greater(arrive, 8f / (1f + v), "가정: 도착 전에 엇갈린다");
            var ev = new List<BattleEvent>();
            Run(b, arrive - 0.1f, ev);
            Assert.AreEqual(HeroState.Walking, h.State);
            Assert.AreEqual(8f - v * (arrive - 0.1f), h.PathDistance, 0.02f);
            Assert.AreEqual(h.PathDistance, h.Position.X, 1e-4f);
            Run(b, 0.2f, ev);
            Assert.AreEqual(HeroState.Standing, h.State);
            Assert.AreEqual(1f, h.PathDistance, 1e-4f);

            Assert.AreEqual(0, Count(ev, BattleEventType.EnemyBlocked), "걷는 동안은 막지 않는다");
            Assert.AreEqual(0, h.Blocking.Count);
            Run(b, 1f, ev);
            Assert.AreEqual(0, Count(ev, BattleEventType.EnemyBlocked), "앞선 적은 막지 않는다");
            Assert.Greater(b.Enemies[0].Distance, arrive + 0.5f);
        }

        [Test]
        public void Knight_blocks_three_and_lets_the_fourth_pass()
        {
            var b = Wave(1000f, 1000, 0f, Minions(4, 0.3f));
            Hero h = Hire(b, HeroKind.Knight, At5);
            Assert.AreEqual(3, Stats(HeroKind.Knight).BlockCount);
            var ev = new List<BattleEvent>();
            Run(b, 8f, ev);

            Assert.AreEqual(3, h.Blocking.Count);
            Assert.AreEqual(3, Count(ev, BattleEventType.EnemyBlocked));
            int stopped = 0, passed = 0;
            foreach (Enemy e in b.Enemies)
            {
                if (e.Distance <= 5f + 1e-4f && e.Distance >= 5f - Stats(HeroKind.Knight).BlockRange - 1e-4f) stopped++;
                else if (e.Distance > 6f) passed++;
            }
            Assert.AreEqual(3, stopped);
            Assert.AreEqual(1, passed);
        }

        [Test]
        public void Mage_blocks_one()
        {
            var b = Wave(1000f, 1000, 0f, Minions(2, 0.3f));
            Hero h = Hire(b, HeroKind.Mage, At5);
            Assert.AreEqual(1, Stats(HeroKind.Mage).BlockCount);
            Run(b, 7f);
            Assert.AreEqual(1, h.Blocking.Count);
            Assert.AreEqual(b.Enemies[0].Id, h.Blocking[0]);
            Assert.LessOrEqual(b.Enemies[0].Distance, 5f + 1e-4f);
            Assert.Greater(b.Enemies[1].Distance, 6f);
        }

        [Test]
        public void Blocked_enemy_hurts_hero_and_hero_hits_back()
        {
            // 맞기만: 체력이 아주 많은 병사.
            var tough = Wave(1e6f, 1000, 0f, Minions(1));
            Hero h = Hire(tough, HeroKind.Knight, At5);
            var ev = new List<BattleEvent>();
            RunUntil(tough, ev, () => h.Blocking.Count == 1);
            EnemyDef def = tough.Enemies[0].Def;
            Assert.Greater(def.HeroDamage, 0f);
            Assert.Greater(def.HeroInterval, 0f);
            ev.Clear();
            Run(tough, def.HeroInterval * 5f + 0.5f * def.HeroInterval, ev);
            Assert.AreEqual(5, Count(ev, BattleEventType.HeroHurt));
            foreach (BattleEvent e in ev)
                if (e.Type == BattleEventType.HeroHurt) Assert.AreEqual(def.HeroDamage, e.Amount, 1e-4f);
            Assert.AreEqual(h.MaxHp - 5f * def.HeroDamage, h.Hp, 1e-3f);
            Assert.Greater(Count(ev, BattleEventType.HeroAttacked), 0);
            Assert.Greater(Count(ev, BattleEventType.EnemyHit), 0);

            // 잡기: 기본 병사(체력 30, 보상 6). 둘째 병사는 멀리 늦게 나와 웨이브 보너스가 섞이지 않는다.
            var b = Wave(30f, 1000, 0f, Minions(1), Minions(1, startDelay: 100f));
            Hire(b, HeroKind.Knight, At5);
            int gold = b.Gold;
            var ev2 = new List<BattleEvent>();
            RunUntil(b, ev2, () => Count(ev2, BattleEventType.EnemyDied) == 1);
            Assert.AreEqual(gold + 6, b.Gold);
            Assert.AreEqual(0, b.Hero.Blocking.Count, "쓰러진 적은 막기에서 빠진다");
        }

        [Test]
        public void Frozen_blocked_enemy_does_not_hit()
        {
            var b = Wave(1e6f, 1000, 0f, Minions(1));
            Hero h = Hire(b, HeroKind.Knight, At5);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => h.Blocking.Count == 1);
            Enemy e = b.Enemies[0];
            // 서리 타워가 얼리는 길 그대로 얼린다.
            b.Freeze(e, 5f);
            Assert.AreEqual(5f, e.FrozenLeft, 1e-4f);
            ev.Clear();
            Run(b, 4.5f, ev);
            Assert.AreEqual(0, Count(ev, BattleEventType.HeroHurt));
            Assert.AreEqual(1, h.Blocking.Count, "얼어도 막힌 채다");
            Assert.AreEqual(h.MaxHp, h.Hp, 1e-4f);

            Run(b, 0.5f + e.Def.HeroInterval + 0.1f, ev);
            Assert.Greater(Count(ev, BattleEventType.HeroHurt), 0, "풀리면 다시 친다");
        }

        [Test]
        public void Unblocked_enemy_does_not_hit()
        {
            var b = Wave(1e6f, 1000, 0f, Minions(2, 0.3f));
            Hero h = Hire(b, HeroKind.Mage, At5);
            var ev = new List<BattleEvent>();
            Run(b, 7f, ev);
            float hurt = 0f;
            foreach (BattleEvent x in ev)
                if (x.Type == BattleEventType.HeroHurt)
                {
                    Assert.AreEqual(h.Blocking[0], x.Id, "막힌 적만 친다");
                    hurt += x.Amount;
                }
            Assert.AreEqual(h.MaxHp - hurt, h.Hp, 1e-3f);
        }

        [Test]
        public void Blocked_enemies_walk_on_when_hero_leaves()
        {
            var b = Wave(1e6f, 1000, 0f, Minions(2, 0.3f));
            Hero h = Hire(b, HeroKind.Knight, At5);
            RunUntil(b, new List<BattleEvent>(), () => h.Blocking.Count == 2);
            float before = b.Enemies[0].Distance;
            Run(b, 1f);
            Assert.AreEqual(before, b.Enemies[0].Distance, 1e-6f, "막힌 적은 그 자리에 있다");

            Assert.AreEqual(HeroResult.Ok, b.TryMoveHero(new Vec2(1, 0)));
            Assert.AreEqual(0, h.Blocking.Count);
            Run(b, Dt);
            Assert.Greater(b.Enemies[0].Distance, before, "바로 다시 걷는다");
            Run(b, 1f);
            Assert.Greater(b.Enemies[0].Distance, before + 0.9f);
            Assert.Greater(b.Enemies[1].Distance, 5f);
        }

        [Test]
        public void Blocked_enemies_walk_on_when_hero_dies()
        {
            var b = Wave(1e6f, 1000, 0f, Minions(3, 0.3f));
            Hero h = Hire(b, HeroKind.Mage, At5);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => h.Blocking.Count == 1);
            int blockedId = h.Blocking[0];
            RunUntil(b, ev, () => h.State == HeroState.Dead, 600f);
            Assert.AreEqual(1, Count(ev, BattleEventType.HeroDied));
            Assert.AreEqual(0f, h.Hp);
            Assert.AreEqual(0, h.Blocking.Count);
            Assert.AreEqual(Stats(HeroKind.Mage).RespawnSeconds, h.RespawnLeft, 0.02f);

            Enemy e = EnemyById(b, blockedId);
            float before = e.Distance;
            ev.Clear();
            Run(b, 1f, ev);
            Assert.Greater(e.Distance, before + 0.9f, "쓰러지면 바로 다시 걷는다");
            Assert.AreEqual(0, Count(ev, BattleEventType.HeroHurt), "쓰러진 영웅은 맞지 않는다");
            Assert.AreEqual(0, Count(ev, BattleEventType.EnemyBlocked), "쓰러진 영웅은 막지 않는다");
        }

        [Test]
        public void Hero_revives_in_place_after_respawn_seconds()
        {
            var b = Wave(1e6f, 1000, 0f, Minions(1), Minions(1, startDelay: 1000f));
            Hero h = Hire(b, HeroKind.Mage, At5);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => h.State == HeroState.Dead, 600f);
            float spot = h.PathDistance;
            float respawn = Stats(HeroKind.Mage).RespawnSeconds;

            ev.Clear();
            Run(b, respawn - 0.1f, ev);
            Assert.AreEqual(HeroState.Dead, h.State);
            Assert.AreEqual(0, Count(ev, BattleEventType.HeroRevived));
            Assert.AreEqual(0.1f, h.RespawnLeft, 0.02f);
            Run(b, 0.2f, ev);
            Assert.AreEqual(HeroState.Standing, h.State);
            Assert.AreEqual(1, Count(ev, BattleEventType.HeroRevived));
            Assert.AreEqual(h.MaxHp, h.Hp);
            Assert.AreEqual(spot, h.PathDistance, 1e-5f);
            Assert.AreEqual(spot, h.Destination, 1e-5f);
            Assert.AreEqual(0f, h.RespawnLeft);
        }

        [Test]
        public void Respawn_clock_runs_between_waves()
        {
            var b = Make(new[] { new WaveDef(Minions(1)), new WaveDef(Minions(1)) }, 20, 1e6f, 1000);
            b.StartNextWave();
            Hero h = Hire(b, HeroKind.Mage, At5);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => h.State == HeroState.Dead, 600f);
            // 쓰러진 뒤 병사가 지나가 웨이브가 끝난다.
            RunUntil(b, ev, () => b.State == BattleState.Intermission, 60f);
            float left = h.RespawnLeft;
            Assert.Greater(left, 1f);
            Run(b, 1f);
            Assert.AreEqual(BattleState.Intermission, b.State);
            Assert.AreEqual(left - 1f, h.RespawnLeft, 0.02f);
        }

        [Test]
        public void Dead_hero_refuses_moves()
        {
            var b = Wave(1e6f, 1000, 0f, Minions(1));
            Hero h = Hire(b, HeroKind.Mage, At5);
            RunUntil(b, new List<BattleEvent>(), () => h.State == HeroState.Dead, 600f);
            float spot = h.PathDistance;
            Assert.AreEqual(HeroResult.Dead, b.TryMoveHero(new Vec2(2, 0)));
            Assert.AreEqual(HeroState.Dead, h.State);
            Assert.AreEqual(spot, h.PathDistance);
            Assert.AreEqual(spot, h.Destination);
        }

        [Test]
        public void Move_needs_a_hero_and_the_path()
        {
            var b = Make(new[] { new WaveDef(Minions(1)) }, 20, 30f, 1000);
            Assert.AreEqual(HeroResult.NotNow, b.TryMoveHero(At5), "부르기 전");
            Hero h = Hire(b, HeroKind.Knight, At5);
            Assert.AreEqual(HeroResult.NotOnPath, b.TryMoveHero(FarFromPath));
            Assert.AreEqual(HeroState.Standing, h.State);
            Assert.AreEqual(5f, h.Destination, 1e-4f);
        }

        [Test]
        public void Hero_walks_while_preparing_and_between_waves()
        {
            var b = Make(new[] { new WaveDef(Minions(1)), new WaveDef(Minions(1)) }, 20, 30f, 1000);
            Hero h = Hire(b, HeroKind.Knight, new Vec2(2, 0));
            Assert.AreEqual(HeroResult.Ok, b.TryMoveHero(new Vec2(3, 0)));
            Run(b, 1f / Stats(HeroKind.Knight).WalkSpeed + 0.1f);
            Assert.AreEqual(HeroState.Standing, h.State);
            Assert.AreEqual(3f, h.PathDistance, 1e-4f);

            b.StartNextWave();
            RunUntil(b, new List<BattleEvent>(), () => b.State == BattleState.Intermission);
            Assert.AreEqual(HeroResult.Ok, b.TryMoveHero(new Vec2(4, 0)));
            Run(b, 1f / Stats(HeroKind.Knight).WalkSpeed + 0.1f);
            Assert.AreEqual(4f, h.PathDistance, 1e-4f);
        }

        [Test]
        public void Hero_regenerates_out_of_combat()
        {
            // 둘째 병사는 아주 늦게 나와 웨이브가 끝나지 않는다.
            var b = Wave(1e6f, 1000, 0f, Minions(1), Minions(1, startDelay: 1000f));
            Hero h = Hire(b, HeroKind.Knight, At5);
            HeroStats s = Stats(HeroKind.Knight);
            Assert.Greater(s.RegenPerSecond, 0f);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => h.MaxHp - h.Hp > 2.5f * s.RegenPerSecond, 120f);
            float hurt = h.Hp;

            Assert.AreEqual(HeroResult.Ok, b.TryMoveHero(new Vec2(1, 0)));
            Run(b, 1.9f);
            Assert.AreEqual(hurt, h.Hp, 1e-4f, "맞은 지 2초가 안 되면 회복하지 않는다");
            Run(b, 1.1f);
            Assert.AreEqual(hurt + s.RegenPerSecond * 1f, h.Hp, s.RegenPerSecond * 0.1f);

            RunUntil(b, ev, () => h.Hp >= h.MaxHp, 120f);
            Run(b, 1f);
            Assert.AreEqual(h.MaxHp, h.Hp, "가득 차면 멈춘다");
        }

        [Test]
        public void Blocking_hero_does_not_regenerate()
        {
            var b = Wave(1e6f, 1000, 0f, Minions(1));
            Hero h = Hire(b, HeroKind.Knight, At5);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Count(ev, BattleEventType.HeroHurt) >= 1);
            Enemy e = b.Enemies[0];
            b.Control(e, 5f); // 막힌 채로 4초 넘게 치지 않는다.
            float hp = h.Hp;
            Run(b, 4f);
            Assert.AreEqual(hp, h.Hp, 1e-4f);
        }

        [Test]
        public void Barbarian_cleave_hits_neighbors()
        {
            // 셋이 0.2 간격으로 붙어 온다.
            var b = Wave(1000f, 1000, 0f, Minions(3, 0.2f));
            Hero h = Hire(b, HeroKind.Barbarian, At5);
            HeroStats s = Stats(HeroKind.Barbarian);
            Assert.GreaterOrEqual(s.Splash, 0.45f, "가정: 옆의 적까지 닿는다");
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Count(ev, BattleEventType.HeroAttacked) >= 1);
            int hit = 0;
            foreach (Enemy e in b.Enemies)
                if (e.Hp < e.Def.Hp) hit++;
            Assert.GreaterOrEqual(hit, 2, "한 번 휘둘러 둘 넘게 맞는다");
            float total = 0f;
            foreach (Enemy e in b.Enemies) total += e.Def.Hp - e.Hp;
            Assert.AreEqual(s.Damage * hit, total, 1e-2f);
        }

        [Test]
        public void Knight_hits_one_at_a_time()
        {
            var b = Wave(1000f, 1000, 0f, Minions(3, 0.2f));
            Hire(b, HeroKind.Knight, At5);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Count(ev, BattleEventType.HeroAttacked) >= 1);
            int hit = 0;
            foreach (Enemy e in b.Enemies)
                if (e.Hp < e.Def.Hp) hit++;
            Assert.AreEqual(1, hit);
            Assert.AreEqual(DamageType.Physical, Stats(HeroKind.Knight).DamageType);
        }

        [Test]
        public void Mage_magic_ignores_shield_armor()
        {
            var b = Wave(1000f, 1000, 0.8f, Minions(1));
            Hire(b, HeroKind.Mage, At5);
            HeroStats s = Stats(HeroKind.Mage);
            Assert.AreEqual(DamageType.Magic, s.DamageType);
            Assert.Greater(s.AttackRange, 2f, "원거리");
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Count(ev, BattleEventType.HeroAttacked) >= 1);
            Enemy e = b.Enemies[0];
            Assert.AreEqual(s.Damage, e.Def.Hp - e.Hp, 1e-2f);
            Assert.Less(e.Distance, 5f - s.BlockRange, "막기 전, 사거리 안에서 먼저 쏜다");

            var k = Wave(1000f, 1000, 0.8f, Minions(1));
            Hire(k, HeroKind.Knight, At5);
            var ev2 = new List<BattleEvent>();
            RunUntil(k, ev2, () => Count(ev2, BattleEventType.HeroAttacked) >= 1);
            Enemy ke = k.Enemies[0];
            Assert.AreEqual(Stats(HeroKind.Knight).Damage * 0.2f, ke.Def.Hp - ke.Hp, 1e-2f, "물리는 갑옷에 깎인다");
        }

        [Test]
        public void Hero_commands_refused_after_the_end()
        {
            // 짐: 목숨 1, 병사가 그대로 통과한다.
            var lost = Make(new[] { new WaveDef(Minions(1)) }, 1, 1e6f, 1000);
            lost.StartNextWave();
            RunUntil(lost, new List<BattleEvent>(), () => lost.State == BattleState.Lost);
            Assert.AreEqual(HeroResult.NotNow, lost.CheckHeroSpot(At5));
            Assert.AreEqual(HeroResult.NotNow, lost.TryHireHero(HeroKind.Knight, At5));
            Assert.AreEqual(1000, lost.Gold);
            Assert.IsNull(lost.Hero);

            // 이김: 영웅을 부른 뒤 웨이브를 막는다.
            var won = Make(new[] { new WaveDef(Minions(1)) }, 20, 30f, 1000);
            Hire(won, HeroKind.Knight, At5);
            won.StartNextWave();
            RunUntil(won, new List<BattleEvent>(), () => won.State == BattleState.Won);
            Assert.AreEqual(HeroResult.NotNow, won.TryMoveHero(new Vec2(2, 0)));
            Assert.AreEqual(HeroResult.NotNow, won.TryHireHero(HeroKind.Mage, At5));
            Assert.AreEqual(5f, won.Hero.PathDistance, 1e-4f);
        }

        [Test]
        public void Respawn_seconds_are_15_to_20_and_differ()
        {
            CollectionAssert.AreEqual(new[] { HeroKind.Knight, HeroKind.Barbarian, HeroKind.Mage }, HeroCatalog.Kinds);
            var seen = new HashSet<float>();
            foreach (HeroKind kind in HeroCatalog.Kinds)
            {
                float r = Stats(kind).RespawnSeconds;
                Assert.That(r, Is.InRange(15f, 20f), kind.ToString());
                Assert.IsTrue(seen.Add(r), $"{kind} 부활 시간이 겹친다");
                Assert.AreEqual(HeroCatalog.Cost(kind), Stats(kind).Cost);
                Assert.Greater(Stats(kind).MaxHp, 0f);
                Assert.Greater(Stats(kind).WalkSpeed, 0f);
            }
            Assert.AreEqual(200, HeroCatalog.Cost(HeroKind.Knight));
            Assert.AreEqual(250, HeroCatalog.Cost(HeroKind.Barbarian));
            Assert.AreEqual(250, HeroCatalog.Cost(HeroKind.Mage));
            Assert.AreEqual(3, Stats(HeroKind.Knight).BlockCount);
            Assert.AreEqual(2, Stats(HeroKind.Barbarian).BlockCount);
            Assert.AreEqual(1, Stats(HeroKind.Mage).BlockCount);
            Assert.Greater(Stats(HeroKind.Knight).MaxHp, Stats(HeroKind.Barbarian).MaxHp);
            Assert.Greater(Stats(HeroKind.Barbarian).MaxHp, Stats(HeroKind.Mage).MaxHp);
        }

        [Test]
        public void King_hurts_heroes_most()
        {
            EnemyDef king = EnemyCatalog.All[EnemyKind.King];
            foreach (EnemyDef def in EnemyCatalog.All.Values)
            {
                Assert.Greater(def.HeroDamage, 0f, def.Kind.ToString());
                Assert.Greater(def.HeroInterval, 0f, def.Kind.ToString());
                if (def.Kind != EnemyKind.King)
                    Assert.Greater(king.HeroDamage / king.HeroInterval, def.HeroDamage / def.HeroInterval, def.Kind.ToString());
            }
        }

        [Test]
        public void Project_finds_nearest_path_distance()
        {
            var path = new MapPath(new[] { new Vec2(0, 0), new Vec2(4, 0), new Vec2(4, 3) });
            Assert.AreEqual(2f, path.Project(new Vec2(2, 1)), 1e-4f);
            Assert.AreEqual(0f, path.Project(new Vec2(-3, 0)), 1e-4f);
            Assert.AreEqual(6f, path.Project(new Vec2(5, 2)), 1e-4f);
            Assert.AreEqual(7f, path.Project(new Vec2(4, 9)), 1e-4f);
        }
    }
}
