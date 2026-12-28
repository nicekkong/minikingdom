using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static MiniKingdom.Core.Tests.TestBattles;

namespace MiniKingdom.Core.Tests
{
    /// <summary>훈련소 병사 규칙. 영웅과 같이 지켜야 하는 것은 같은 상황을 영웅과 병사 양쪽에 돌린다(Side).</summary>
    public class SoldierTests
    {
        const float Dt = 1f / 60f;
        const float Eps = 1e-3f;

        // 길은 y=0 직선(x 0~10), 길 폭(반) 1. 병사(적)는 속도 1이라 나온 지 t초면 x=t.
        // 훈련소를 (5, 2)에 지으면 집합 장소는 길 위 (5, 0)이다.
        static readonly Vec2 TowerSpot = new Vec2(5, 2);
        static readonly Vec2 Rally5 = new Vec2(5, 0);

        public enum Side { Hero, Soldier }

        static Battle Wave(float hp = 1e6f, float armor = 0f, float soldierDamage = SoldierDamage, int lives = 20,
            params SpawnGroup[] groups)
        {
            var b = Make(new[] { new WaveDef(groups) }, lives, hp, 5000, minionArmor: armor, soldierDamage: soldierDamage);
            b.StartNextWave();
            return b;
        }

        static Tower Build(Battle b, Vec2 at)
        {
            Assert.IsTrue(b.TryPlace(TowerKind.Barracks, at, out Tower t));
            return t;
        }

        static void Upgrade(Battle b, Tower t, params Tier[] path)
        {
            foreach (Tier to in path) Assert.IsTrue(b.TryUpgrade(t.Id, t.Tier, to), $"{t.Tier} → {to}");
        }

        static IEnumerable<int> HeldBySoldiers(Battle b) => b.Soldiers.SelectMany(s => s.Holding);

        static Enemy EnemyById(Battle b, int id) => b.Enemies.FirstOrDefault(e => e.Id == id);

        static void RunUntil(Battle b, List<BattleEvent> events, Func<bool> done, float maxSeconds = 30f)
        {
            for (int i = 0; i < (int)(maxSeconds * 60f) && !done(); i++)
            {
                b.Tick(Dt);
                b.DrainEvents(events);
            }
            Assert.IsTrue(done(), "시간 안에 조건이 이루어지지 않았다");
        }

        // ---- 영웅과 병사 양쪽에 돌리는 도우미 ----

        // 그 자리(길 위 x)에서 막는 쪽을 세운다. 영웅은 기사(셋을 막음), 병사는 훈련소 하나(셋).
        static void Stand(Battle b, Side side, float x)
        {
            if (side == Side.Hero) Assert.AreEqual(HeroResult.Ok, b.TryHireHero(HeroKind.Knight, new Vec2(x, 0)));
            else Build(b, new Vec2(x, 2));
        }

        static List<int> Held(Battle b, Side side) =>
            side == Side.Hero ? b.Hero.Blocking.ToList() : HeldBySoldiers(b).ToList();

        static BattleEventType Hurt(Side side) => side == Side.Hero ? BattleEventType.HeroHurt : BattleEventType.SoldierHurt;
        static BattleEventType Attacked(Side side) => side == Side.Hero ? BattleEventType.HeroAttacked : BattleEventType.SoldierAttacked;

        // ---- 짓기와 채 수 ----

        [Test]
        public void Barracks_costs_130_and_soldier_numbers_follow_the_rules()
        {
            Assert.AreEqual(130, TowerCatalog.Cost(TowerKind.Barracks, Tier.Base));
            Assert.AreEqual(3, TowerCatalog.MaxBarracks);
            Assert.AreEqual(5, (int)TowerKind.Barracks, "저장 형식 때문에 끝에 붙인다");
            foreach (Tier tier in (Tier[])Enum.GetValues(typeof(Tier)))
            {
                SoldierStats s = SoldierCatalog.Stats(tier);
                Assert.Greater(TowerCatalog.Cost(TowerKind.Barracks, tier), 0, tier.ToString());
                Assert.Greater(s.MaxHp, 0f, tier.ToString());
                Assert.Greater(s.Damage, 0f, tier.ToString());
                Assert.Greater(s.Interval, 0f, tier.ToString());
                Assert.Greater(s.RespawnSeconds, 0f, tier.ToString());
                Assert.Less(s.RespawnSeconds, 10f, $"{tier}: 부활은 10초 안쪽");
                Assert.Less(s.RespawnSeconds, HeroCatalog.Kinds.Min(k => HeroCatalog.Stats(k).RespawnSeconds), "영웅보다 짧게");
                Assert.Greater(s.RegenPerSecond, 0f, tier.ToString());
                Assert.Greater(s.MoveSpeed, 0f, tier.ToString());
                Assert.Greater(s.HoldRange, 0f, tier.ToString());
                bool armored = tier == Tier.BranchA || tier == Tier.FinalA;
                bool spear = tier == Tier.BranchB || tier == Tier.FinalB;
                Assert.AreEqual(armored ? 2 : 1, s.HoldCount, tier.ToString());
                if (spear) Assert.That(s.ArmorPierce, Is.GreaterThan(0f).And.LessThan(1f), tier.ToString());
                else Assert.AreEqual(0f, s.ArmorPierce, tier.ToString());
            }
            Assert.AreEqual(AttackStyle.None, TowerCatalog.Style(TowerKind.Barracks, Tier.Base), "탑 자체는 쏘지 않는다");
        }

        [Test]
        public void Barracks_spawns_three_soldiers_on_nearest_path()
        {
            var b = Make(new[] { new WaveDef(Minions(1)) }, 20, 30f, 1000);
            var ev = new List<BattleEvent>();
            Tower t = Build(b, TowerSpot);
            b.DrainEvents(ev);

            IReadOnlyList<Soldier> soldiers = b.SoldiersOf(t.Id);
            Assert.AreEqual(3, soldiers.Count);
            Assert.AreEqual(3, b.Soldiers.Count);
            Assert.AreEqual(3, Count(ev, BattleEventType.SoldierSpawned));
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, soldiers.Select(s => s.Slot));
            Assert.That(soldiers.Select(s => s.Id), Is.Unique);
            foreach (Soldier s in soldiers)
            {
                Assert.AreNotEqual(0, s.Id);
                Assert.AreEqual(t.Id, s.TowerId);
                Assert.AreEqual(SoldierState.Walking, s.State);
                Assert.AreEqual(0f, Vec2.Distance(TowerSpot, s.Position), Eps, "탑에서 나온다");
                Assert.AreEqual(s.MaxHp, s.Hp);
                Assert.AreEqual(SoldierCatalog.Stats(Tier.Base).MaxHp, s.MaxHp);
            }

            var map = new MapPath(new[] { new Vec2(0, 0), new Vec2(10, 0) });
            Vec2 nearest = map.PointAt(map.Project(TowerSpot));
            Assert.AreEqual(0f, Vec2.Distance(nearest, b.RallyOf(t.Id)), Eps);

            Run(b, 3f); // 첫 웨이브 전에도 걷는다.
            foreach (Soldier s in soldiers)
            {
                Assert.AreEqual(SoldierState.Standing, s.State);
                Assert.LessOrEqual(Vec2.Distance(Rally5, s.Position), SoldierCatalog.StandSpacing + Eps, "집합 장소 둘레에 선다");
                Assert.AreEqual(0f, s.Position.Y, Eps, "길 위에 선다");
                Assert.AreEqual(s.PathDistance, s.Destination, Eps);
            }
            Assert.That(soldiers.Select(s => s.Position.X), Is.Unique, "조금씩 떨어져 선다");
        }

        [Test]
        public void Fourth_barracks_is_refused()
        {
            var b = Make(new[] { new WaveDef(Minions(1)) }, 20, 30f, 1000);
            Assert.AreEqual(3, b.BarracksLeft);
            Tower first = Build(b, new Vec2(1, 2));
            Build(b, new Vec2(3.5f, 2));
            Build(b, new Vec2(6, 2));
            Assert.AreEqual(0, b.BarracksLeft);
            Assert.AreEqual(9, b.Soldiers.Count);

            var spot = new Vec2(8.5f, 2);
            Assert.AreEqual(PlacementResult.BarracksLimit, b.CheckPlacement(TowerKind.Barracks, spot));
            Assert.AreEqual(PlacementResult.Ok, b.CheckPlacement(TowerKind.Archer, spot), "다른 탑은 된다");
            int gold = b.Gold;
            Assert.IsFalse(b.TryPlace(TowerKind.Barracks, spot, out _));
            Assert.AreEqual(gold, b.Gold);

            Assert.IsTrue(b.TrySell(first.Id, out _));
            Assert.AreEqual(1, b.BarracksLeft);
            Assert.AreEqual(6, b.Soldiers.Count);
            Assert.AreEqual(0, b.SoldiersOf(first.Id).Count);
            Assert.AreEqual(PlacementResult.Ok, b.CheckPlacement(TowerKind.Barracks, spot));
            Build(b, spot);
        }

        // ---- 막기와 싸우기 ----

        [TestCase(Tier.Base, 1)]
        [TestCase(Tier.BranchA, 2)]
        public void Soldier_holds_one_enemy_and_armored_branch_holds_two(Tier tier, int hold)
        {
            var b = Wave(groups: Minions(10, 0.3f));
            Tower t = Build(b, TowerSpot);
            if (tier == Tier.BranchA) Upgrade(b, t, Tier.Reinforced, Tier.BranchA);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => HeldBySoldiers(b).Count() == 3 * hold);
            Run(b, 2f, ev);

            foreach (Soldier s in b.SoldiersOf(t.Id)) Assert.AreEqual(hold, s.Holding.Count, $"병사 {s.Slot}");
            Assert.AreEqual(3 * hold, HeldBySoldiers(b).Count());
            Assert.AreEqual(3 * hold, Count(ev, BattleEventType.EnemyHeld));
            foreach (int id in HeldBySoldiers(b))
            {
                Enemy e = EnemyById(b, id);
                Assert.AreNotEqual(0, e.SoldierHolder);
                Assert.IsFalse(e.Blocked, "영웅이 막은 표시와는 따로다");
            }
            Assert.IsTrue(b.Enemies.Any(e => e.SoldierHolder == 0 && e.Distance > 6f), "다 차면 나머지는 지나간다");
        }

#if NET5_0_OR_GREATER
        // 컴퓨터의 Core 시험에서만 잰다. Unity(Mono)에서는 할당량을 믿을 만하게 읽을 수 없다.
        // 9: 아홉 명이 하나씩 붙잡는다. 4: 둘째 훈련소의 두 명이 돕는다(동료가 붙잡은 적을 찾는 길).
        [TestCase(9)]
        [TestCase(4)]
        public void Tick_with_fighting_soldiers_allocates_nothing(int enemies)
        {
            var b = Wave(soldierDamage: 0.01f, groups: Minions(enemies, 0.3f));
            foreach (float x in new[] { 3f, 5.5f, 8f }) Build(b, new Vec2(x, 2));
            var ev = new List<BattleEvent>(1024);
            RunUntil(b, ev, () => HeldBySoldiers(b).Count() == enemies);
            Run(b, 3f, ev); // 걷기를 마치고 목록 크기가 자리 잡게 한다.

            int attacks = 0, hurts = 0;
            long allocated = 0;
            for (int i = 0; i < 300; i++)
            {
                ev.Clear();
                long before = GC.GetAllocatedBytesForCurrentThread();
                b.Tick(Dt);
                b.DrainEvents(ev);
                allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                foreach (BattleEvent e in ev)
                {
                    if (e.Type == BattleEventType.SoldierAttacked) attacks++;
                    if (e.Type == BattleEventType.SoldierHurt) hurts++;
                }
            }

            Assert.Greater(attacks, 0, "병사가 싸우는 중이어야 한다");
            Assert.Greater(hurts, 0, "적도 병사를 치는 중이어야 한다");
            Assert.AreEqual(enemies, HeldBySoldiers(b).Count());
            Assert.AreEqual(0L, allocated);
        }
#endif

        [Test]
        public void Idle_soldiers_help_against_held_enemy()
        {
            var b = Wave(groups: Minions(1));
            Tower t = Build(b, TowerSpot);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => HeldBySoldiers(b).Count() == 1);
            Enemy e = b.Enemies[0];
            Assert.AreEqual(1, b.SoldiersOf(t.Id).Count(s => s.Holding.Count == 1));

            SoldierStats s0 = SoldierCatalog.Stats(Tier.Base);
            Run(b, 0.5f, ev); // 돕는 병사도 칠 차례가 된다.
            foreach (Soldier s in b.SoldiersOf(t.Id)) Assert.AreEqual(e.Id, s.TargetId, $"병사 {s.Slot}가 그 적을 친다");

            ev.Clear();
            float hp = e.Hp;
            float seconds = 10f * s0.Interval;
            Run(b, seconds, ev);
            int hits = Count(ev, BattleEventType.SoldierAttacked);
            Assert.That(hits, Is.InRange(3 * 10 - 3, 3 * 10 + 3), "세 병사가 모두 친다");
            Assert.That(hp - e.Hp, Is.InRange(s0.Damage * 27f, s0.Damage * 33f), "한 명일 때의 약 3배");
            foreach (BattleEvent x in ev)
                if (x.Type == BattleEventType.SoldierAttacked) Assert.AreEqual(e.Id, x.Id);
        }

        [Test]
        public void Passing_enemy_is_not_hit()
        {
            var b = Wave(groups: Minions(4, 0.3f));
            Build(b, TowerSpot);
            var ev = new List<BattleEvent>();
            Run(b, 8f, ev);

            var held = new HashSet<int>(ev.Where(x => x.Type == BattleEventType.EnemyHeld).Select(x => x.Id));
            Assert.AreEqual(3, held.Count);
            foreach (BattleEvent x in ev)
                if (x.Type == BattleEventType.SoldierAttacked) Assert.IsTrue(held.Contains(x.Id), "막힌 적만 친다");
            Enemy passing = b.Enemies.Single(e => !held.Contains(e.Id));
            Assert.Greater(passing.Distance, 6f);
            Assert.AreEqual(passing.Def.Hp, passing.Hp, "지나가는 적은 맞지 않는다");
        }

        [Test]
        public void Held_enemy_hurts_soldier_with_its_own_numbers()
        {
            var b = Wave(groups: Minions(1));
            Tower t = Build(b, TowerSpot);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => HeldBySoldiers(b).Count() == 1);
            Soldier holder = b.SoldiersOf(t.Id).Single(s => s.Holding.Count == 1);
            EnemyDef def = b.Enemies[0].Def;
            Assert.AreEqual(SoldierDamage, def.SoldierDamage);
            Assert.AreEqual(SoldierInterval, def.SoldierInterval);

            ev.Clear();
            Run(b, def.SoldierInterval * 5f + 0.5f * def.SoldierInterval, ev);
            Assert.AreEqual(5, Count(ev, BattleEventType.SoldierHurt));
            foreach (BattleEvent x in ev)
                if (x.Type == BattleEventType.SoldierHurt)
                {
                    Assert.AreEqual(def.SoldierDamage, x.Amount, 1e-4f);
                    Assert.AreEqual(b.Enemies[0].Id, x.Id);
                }
            Assert.AreEqual(holder.MaxHp - 5f * def.SoldierDamage, holder.Hp, 1e-3f);
            foreach (Soldier s in b.SoldiersOf(t.Id))
                if (s != holder) Assert.AreEqual(s.MaxHp, s.Hp, "막지 않은 병사는 맞지 않는다");
            Assert.AreEqual(0, Count(ev, BattleEventType.HeroHurt));
        }

        [Test]
        public void Soldier_regenerates_out_of_combat()
        {
            var b = Wave(groups: Minions(1, startDelay: 100f));
            Tower t = Build(b, TowerSpot);
            Run(b, 3f);
            Soldier s = b.SoldiersOf(t.Id)[0];
            s.Hp = 10f;
            Run(b, SoldierCatalog.RegenDelay + 1f);
            Assert.Greater(s.Hp, 10f);
            Run(b, 60f);
            Assert.AreEqual(s.MaxHp, s.Hp, 1e-4f);
        }

        // ---- 영웅과 같이 지키는 것 ----

        [Test]
        public void Frozen_or_stunned_held_enemy_does_not_hit_soldier([Values] Side side, [Values] bool frozen)
        {
            var b = Wave(groups: Minions(1));
            Stand(b, side, 5f);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Held(b, side).Count == 1);
            Enemy e = b.Enemies[0];
            if (frozen) b.Freeze(e, 5f);
            else b.Control(e, 5f);
            Assert.AreEqual(5f, e.StunLeft, 1e-4f);

            ev.Clear();
            Run(b, 4.5f, ev);
            Assert.AreEqual(0, Count(ev, Hurt(side)));
            Assert.AreEqual(1, Held(b, side).Count, "얼거나 기절해도 막힌 채다");
            Assert.Greater(Count(ev, Attacked(side)), 0, "막는 쪽은 계속 친다");

            Run(b, 0.5f + 1f + 0.1f, ev);
            Assert.Greater(Count(ev, Hurt(side)), 0, "풀리면 다시 친다");
        }

        [Test]
        public void Held_enemy_death_frees_the_slot_at_once([Values] Side side)
        {
            var b = Wave(groups: Minions(5, 0.3f));
            Stand(b, side, 5f);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Held(b, side).Count == 3);
            Enemy e = EnemyById(b, Held(b, side)[0]);

            b.Damage(e, e.Hp, DamageType.Magic);
            Assert.IsFalse(e.Alive);
            Assert.IsFalse(Held(b, side).Contains(e.Id), "같은 순간에 자리가 빈다");
            Assert.AreEqual(2, Held(b, side).Count);
            Assert.IsFalse(e.Blocked);
            Assert.AreEqual(0, e.SoldierHolder);

            RunUntil(b, ev, () => Held(b, side).Count == 3, 5f);
        }

        [Test]
        public void Soldier_kill_pays_reward_but_revived_pays_nothing([Values] Side side)
        {
            // 잡기: 기본 병사(체력 30, 보상 6). 둘째 병사는 멀리 늦게 나와 웨이브 보너스가 섞이지 않는다.
            var b = Wave(30f, groups: new[] { Minions(1), Minions(1, startDelay: 100f) });
            Stand(b, side, 5f);
            b.DrainEvents(new List<BattleEvent>());
            int gold = b.Gold;
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Count(ev, BattleEventType.EnemyDied) == 1);
            Assert.Greater(Count(ev, Attacked(side)), 0);
            Assert.AreEqual(gold + 6, b.Gold);

            // 되살아난 해골은 금화가 없다.
            Battle r = Revival(side, out Enemy risen);
            var rev = new List<BattleEvent>();
            r.DrainEvents(rev);
            rev.Clear();
            int before = r.Gold;
            RunUntil(r, rev, () => !risen.Alive);
            Assert.AreEqual(before, r.Gold);
            BattleEvent died = rev.Single(x => x.Type == BattleEventType.EnemyDied);
            Assert.AreEqual(risen.Id, died.Id);
            Assert.AreEqual(0f, died.Amount);
            Assert.IsTrue(rev.Any(x => x.Type == Attacked(side) && x.Id == risen.Id), "막는 쪽이 잡았다");
        }

        [Test]
        public void Revived_skeleton_is_held_again([Values] Side side)
        {
            Battle b = Revival(side, out Enemy risen);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Held(b, side).Contains(risen.Id));
            Assert.IsTrue(risen.Revived);
            float at = risen.Distance;
            Run(b, 1f, ev);
            Assert.AreEqual(at, risen.Distance, 1e-6f, "막힌 채 서 있다");
        }

        // 진짜 적 수치로 마법사가 해골을 되살리게 하고, 그 앞(x=17)에 막는 쪽을 세운다. 마법사는 되살린 뒤 바로 쓰러뜨린다.
        static Battle Revival(Side side, out Enemy risen)
        {
            var path = new MapPath(new[] { new Vec2(0, 0), new Vec2(100, 0) });
            var map = new MapDef("test", path, 1f, new Vec2(-5, -5), new Vec2(105, 5), new List<Circle>());
            // 도적은 멀리 늦게 나와 웨이브 보너스가 섞이지 않는다.
            var groups = new[]
            {
                new SpawnGroup(EnemyKind.Mage, 1, 0f, 0f), new SpawnGroup(EnemyKind.Minion, 1, 0f, 0f),
                new SpawnGroup(EnemyKind.Rogue, 1, 0f, 100f),
            };
            var b = new Battle(new BattleConfig(map, new[] { new WaveDef(groups) }, EnemyCatalog.All, 5000, 20));
            b.StartNextWave();
            b.Tick(Dt);
            Enemy mage = b.Enemies.Single(e => e.Def.Kind == EnemyKind.Mage);
            Enemy minion = b.Enemies.Single(e => e.Def.Kind == EnemyKind.Minion);
            mage.Distance = 10f;
            float corpse = 10f + 5f * mage.Def.Speed; // 5초 뒤 마법사가 있을 곳
            minion.Distance = corpse;
            b.Damage(minion, minion.Hp, DamageType.Magic);
            Stand(b, side, 17f);

            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Count(ev, BattleEventType.EnemyRevived) == 1, 10f);
            risen = b.Enemies.Single(e => e.Alive && e.Def.Kind == EnemyKind.Minion);
            Assert.IsTrue(risen.Revived);
            Assert.AreEqual(0, risen.Reward);
            b.Damage(mage, mage.Hp, DamageType.Magic);
            return b;
        }

        // ---- 쓰러짐, 업그레이드, 팔기 ----

        [Test]
        public void Dead_soldier_respawns_at_tower_and_walks_back()
        {
            // 둘째 병사는 늦게 나와 웨이브가 끝나지 않는다(웨이브 보너스가 섞이지 않는다).
            var b = Wave(soldierDamage: 40f, groups: new[] { Minions(1), Minions(1, startDelay: 100f) });
            Tower t = Build(b, TowerSpot);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Count(ev, BattleEventType.SoldierDied) == 1);
            Soldier dead = b.SoldiersOf(t.Id).Single(s => s.State == SoldierState.Dead);
            BattleEvent died = ev.Single(x => x.Type == BattleEventType.SoldierDied);
            Assert.AreEqual(dead.Id, died.Id);
            SoldierStats s0 = SoldierCatalog.Stats(Tier.Base);
            Assert.AreEqual(s0.RespawnSeconds, dead.RespawnLeft, 0.02f);
            Assert.Less(dead.RespawnLeft, 10f);
            Assert.AreEqual(0f, dead.Hp);
            Assert.AreEqual(0, dead.Holding.Count, "쓰러지면 붙잡던 적을 놓는다");
            Assert.AreNotEqual(dead.Id, b.Enemies[0].SoldierHolder);

            int gold = b.Gold;
            ev.Clear();
            Run(b, s0.RespawnSeconds - 0.5f, ev);
            Assert.AreEqual(SoldierState.Dead, dead.State);
            RunUntil(b, ev, () => dead.State != SoldierState.Dead, 1f);
            Assert.AreEqual(SoldierState.Walking, dead.State);
            Assert.LessOrEqual(Vec2.Distance(TowerSpot, dead.Position), s0.MoveSpeed * Dt + Eps, "탑에서 새로 나온다");
            Assert.AreEqual(dead.MaxHp, dead.Hp);
            Assert.IsTrue(ev.Any(x => x.Type == BattleEventType.SoldierSpawned && x.Id == dead.Id));
            Assert.AreEqual(gold, b.Gold, "금화 없이 나온다");

            RunUntil(b, ev, () => dead.State == SoldierState.Standing, 5f);
            Assert.LessOrEqual(Vec2.Distance(Rally5, dead.Position), SoldierCatalog.StandSpacing + Eps);
        }

        [Test]
        public void Upgrade_refits_living_soldiers_and_keeps_dead_waiting()
        {
            var b = Wave(soldierDamage: 40f, groups: Minions(1));
            Tower t = Build(b, TowerSpot);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => Count(ev, BattleEventType.SoldierDied) == 1);
            Run(b, 1f, ev);
            Soldier dead = b.SoldiersOf(t.Id).Single(s => s.State == SoldierState.Dead);
            Soldier hurt = b.SoldiersOf(t.Id).First(s => s.State != SoldierState.Dead);
            hurt.Hp = 5f;
            float waiting = dead.RespawnLeft;

            Upgrade(b, t, Tier.Reinforced);
            SoldierStats s1 = SoldierCatalog.Stats(Tier.Reinforced);
            Assert.Greater(s1.MaxHp, SoldierCatalog.Stats(Tier.Base).MaxHp);
            foreach (Soldier s in b.SoldiersOf(t.Id))
            {
                Assert.AreEqual(Tier.Reinforced, s.Tier, "새 무장");
                Assert.AreEqual(s1.MaxHp, s.MaxHp);
                if (s == dead) continue;
                Assert.AreEqual(s1.MaxHp, s.Hp, "살아 있는 병사는 체력이 새 최대치로 찬다");
            }
            Assert.AreEqual(SoldierState.Dead, dead.State);
            Assert.AreEqual(0f, dead.Hp);
            Assert.AreEqual(waiting, dead.RespawnLeft, 1e-6f, "쓰러진 병사는 남은 시간을 그대로 기다린다");

            RunUntil(b, ev, () => dead.State != SoldierState.Dead, waiting + 0.1f);
            Assert.AreEqual(s1.MaxHp, dead.Hp, "새 단계로 나온다");
        }

        [Test]
        public void Selling_barracks_releases_held_enemies()
        {
            var b = Wave(groups: Minions(3, 0.3f));
            Tower t = Build(b, TowerSpot);
            RunUntil(b, new List<BattleEvent>(), () => HeldBySoldiers(b).Count() == 3);
            var before = b.Enemies.ToDictionary(e => e.Id, e => e.Distance);
            Run(b, 1f);
            foreach (Enemy e in b.Enemies) Assert.AreEqual(before[e.Id], e.Distance, 1e-6f, "붙잡힌 적은 그 자리에 있다");

            Assert.IsTrue(b.TrySell(t.Id, out _));
            Assert.AreEqual(0, b.Soldiers.Count);
            Assert.AreEqual(0, b.SoldiersOf(t.Id).Count);
            foreach (Enemy e in b.Enemies) Assert.AreEqual(0, e.SoldierHolder);

            Run(b, Dt);
            foreach (Enemy e in b.Enemies) Assert.Greater(e.Distance, before[e.Id], "바로 다시 걷는다");
            Run(b, 1f);
            foreach (Enemy e in b.Enemies) Assert.Greater(e.Distance, before[e.Id] + 0.9f);
        }

        // ---- 영웅과 함께 ----

        [Test]
        public void Enemy_is_held_by_one_side_only()
        {
            var b = Wave(groups: Minions(8, 0.3f));
            Assert.AreEqual(HeroResult.Ok, b.TryHireHero(HeroKind.Knight, Rally5));
            Build(b, TowerSpot);
            Hero h = b.Hero;
            bool heroHeld = false, soldierHeld = false;
            for (int i = 0; i < 15 * 60; i++)
            {
                b.Tick(Dt);
                b.DrainEvents(new List<BattleEvent>());
                var bySoldiers = new HashSet<int>(HeldBySoldiers(b));
                Assert.AreEqual(bySoldiers.Count, HeldBySoldiers(b).Count(), "두 병사가 한 적을 같이 붙잡지 않는다");
                foreach (int id in h.Blocking)
                {
                    Assert.IsFalse(bySoldiers.Contains(id), "영웅이 막은 적을 병사가 붙잡지 않는다");
                    Assert.AreEqual(0, EnemyById(b, id).SoldierHolder);
                }
                foreach (Enemy e in b.Enemies)
                    Assert.IsFalse(e.Blocked && e.SoldierHolder != 0, $"적 {e.Id}는 한쪽에만 막힌다");
                heroHeld |= h.Blocking.Count > 0;
                soldierHeld |= bySoldiers.Count > 0;
            }
            Assert.IsTrue(heroHeld && soldierHeld, "두 쪽 모두 막았다");
            Assert.AreEqual(6, h.Blocking.Count + HeldBySoldiers(b).Count(), "막기 자리는 영웅 셋, 병사 셋");

            // 병사가 붙잡은 적 바로 위에 영웅이 서도 영웅은 그 적을 다시 막지 않는다.
            var c = Wave(groups: Minions(1));
            Build(c, TowerSpot);
            RunUntil(c, new List<BattleEvent>(), () => HeldBySoldiers(c).Count() == 1);
            Enemy held = c.Enemies[0];
            Assert.AreEqual(HeroResult.Ok, c.TryHireHero(HeroKind.Knight, new Vec2(held.Distance + 0.2f, 0)));
            Run(c, 2f);
            Assert.AreEqual(0, c.Hero.Blocking.Count);
            Assert.IsFalse(held.Blocked);
            Assert.AreNotEqual(0, held.SoldierHolder);

            // 영웅이 막은 적 바로 위에 병사가 서도 병사는 그 적을 다시 붙잡지 않는다.
            var d = Wave(groups: Minions(1));
            Assert.AreEqual(HeroResult.Ok, d.TryHireHero(HeroKind.Knight, new Vec2(4.5f, 0)));
            RunUntil(d, new List<BattleEvent>(), () => d.Hero.Blocking.Count == 1);
            Enemy blocked = d.Enemies[0];
            Build(d, new Vec2(blocked.Distance + 0.2f, 2));
            Run(d, 3f);
            Assert.IsTrue(d.Soldiers.All(s => s.State == SoldierState.Standing));
            Assert.AreEqual(0, HeldBySoldiers(d).Count());
            Assert.AreEqual(0, blocked.SoldierHolder);
            Assert.IsTrue(blocked.Blocked);
        }

        [Test]
        public void Freed_enemy_can_be_held_again()
        {
            // 병사가 쓰러지면 앞에 선 영웅이 이어 막는다.
            var b = Wave(soldierDamage: 40f, groups: Minions(1));
            Build(b, new Vec2(3, 2));
            Assert.AreEqual(HeroResult.Ok, b.TryHireHero(HeroKind.Knight, new Vec2(7, 0)));
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => HeldBySoldiers(b).Count() == 1);
            Enemy e = b.Enemies[0];
            RunUntil(b, ev, () => b.Hero.Blocking.Contains(e.Id), 40f);
            Assert.AreEqual(0, e.SoldierHolder);
            Assert.Greater(Count(ev, BattleEventType.SoldierDied), 0);

            // 영웅이 떠나면 앞에 선 병사가 이어 붙잡는다.
            var c = Wave(groups: Minions(1));
            Assert.AreEqual(HeroResult.Ok, c.TryHireHero(HeroKind.Knight, new Vec2(3, 0)));
            Build(c, new Vec2(7, 2));
            RunUntil(c, ev, () => c.Hero.Blocking.Count == 1);
            Enemy f = c.Enemies[0];
            Assert.AreEqual(HeroResult.Ok, c.TryMoveHero(new Vec2(0.5f, 0)));
            RunUntil(c, ev, () => f.SoldierHolder != 0, 10f);
            Assert.IsFalse(f.Blocked);
        }

        [Test]
        public void Taunt_pulls_soldier_held_enemy_to_knight()
        {
            var b = Wave(groups: Minions(1));
            Build(b, TowerSpot);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => HeldBySoldiers(b).Count() == 1);
            Enemy e = b.Enemies[0];
            int holder = e.SoldierHolder;
            float at = e.Distance;
            Assert.AreEqual(HeroResult.Ok, b.TryHireHero(HeroKind.Knight, new Vec2(6, 0)));
            Assert.LessOrEqual(Vec2.Distance(b.Hero.Position, new Vec2(at, 0)), HeroCatalog.Stats(HeroKind.Knight).SpecialRadius);
            Assert.AreEqual(HeroResult.Ok, b.TrySpecial(default));
            Assert.Greater(e.TauntLeft, 0f);

            ev.Clear();
            Run(b, 3f, ev);
            Assert.Greater(ev.Count(x => x.Type == BattleEventType.HeroHurt && x.Id == e.Id), 0, "도발된 적은 기사를 친다");
            Assert.AreEqual(0, Count(ev, BattleEventType.SoldierHurt), "병사는 치지 않는다");
            Assert.Greater(ev.Count(x => x.Type == BattleEventType.SoldierAttacked && x.Id == e.Id), 0, "병사는 계속 친다");
            Assert.AreEqual(holder, e.SoldierHolder, "병사 자리는 그대로다");
            Assert.IsFalse(b.Hero.Blocking.Contains(e.Id));
            Assert.AreEqual(at, e.Distance, 1e-6f);

            Run(b, 1f + 1.1f, ev);
            Assert.Greater(Count(ev, BattleEventType.SoldierHurt), 0, "도발이 끝나면 다시 병사를 친다");
        }

        // ---- 집합 장소 ----

        [Test]
        public void Rally_inside_range_moves_soldiers()
        {
            var b = Wave(groups: Minions(1));
            Tower t = Build(b, TowerSpot);
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => HeldBySoldiers(b).Count() == 1);
            Enemy e = b.Enemies[0];
            float at = e.Distance;

            var spot = new Vec2(6.5f, 0.4f); // 길 위, 탑에서 범위 안
            Assert.LessOrEqual(Vec2.Distance(TowerSpot, spot), SoldierCatalog.RallyRange);
            Assert.AreEqual(RallyResult.Ok, b.CheckRally(t.Id, spot));
            ev.Clear();
            Assert.AreEqual(RallyResult.Ok, b.TrySetRally(t.Id, spot));
            b.DrainEvents(ev);
            BattleEvent moved = ev.Single(x => x.Type == BattleEventType.RallyMoved);
            Assert.AreEqual(t.Id, moved.Id);
            Assert.AreEqual(0f, Vec2.Distance(new Vec2(6.5f, 0), moved.Position), Eps, "길 위 가장 가까운 점");
            Assert.AreEqual(0f, Vec2.Distance(new Vec2(6.5f, 0), b.RallyOf(t.Id)), Eps);
            Assert.AreEqual(0, HeldBySoldiers(b).Count(), "걷기 시작하면 놓는다");
            Assert.AreEqual(0, e.SoldierHolder);
            foreach (Soldier s in b.SoldiersOf(t.Id)) Assert.AreEqual(SoldierState.Walking, s.State);

            Run(b, Dt);
            Assert.Greater(e.Distance, at, "놓인 적은 바로 걷는다");
            RunUntil(b, ev, () => b.SoldiersOf(t.Id).All(s => s.State == SoldierState.Standing), 5f);
            foreach (Soldier s in b.SoldiersOf(t.Id))
                Assert.LessOrEqual(Vec2.Distance(new Vec2(6.5f, 0), s.Position), SoldierCatalog.StandSpacing + Eps);
        }

        [Test]
        public void Rally_out_of_range_or_off_path_is_refused()
        {
            var b = Make(new[] { new WaveDef(Minions(1)) }, 20, 30f, 1000);
            Tower t = Build(b, TowerSpot);
            Assert.IsTrue(b.TryPlace(TowerKind.Archer, new Vec2(2, 2), out Tower archer));
            Run(b, 3f);
            b.DrainEvents(new List<BattleEvent>());
            Vec2 rally = b.RallyOf(t.Id);
            var positions = b.SoldiersOf(t.Id).Select(s => s.Position).ToList();

            var far = new Vec2(9, 0); // 길 위지만 범위 밖
            Assert.Greater(Vec2.Distance(TowerSpot, far), SoldierCatalog.RallyRange);
            Assert.AreEqual(RallyResult.OutOfRange, b.CheckRally(t.Id, far));
            Assert.AreEqual(RallyResult.OutOfRange, b.TrySetRally(t.Id, far));
            var offPath = new Vec2(5, 1.5f); // 범위 안이지만 길 밖
            Assert.AreEqual(RallyResult.NotOnPath, b.CheckRally(t.Id, offPath));
            Assert.AreEqual(RallyResult.NotOnPath, b.TrySetRally(t.Id, offPath));
            Assert.AreEqual(RallyResult.NotBarracks, b.TrySetRally(archer.Id, new Vec2(2, 0)));
            Assert.AreEqual(RallyResult.NotBarracks, b.TrySetRally(999, Rally5));

            var ev = new List<BattleEvent>();
            b.DrainEvents(ev);
            Assert.AreEqual(0, Count(ev, BattleEventType.RallyMoved));
            Assert.AreEqual(0f, Vec2.Distance(rally, b.RallyOf(t.Id)), 1e-6f);
            CollectionAssert.AreEqual(positions, b.SoldiersOf(t.Id).Select(s => s.Position));
            foreach (Soldier s in b.SoldiersOf(t.Id)) Assert.AreEqual(SoldierState.Standing, s.State);
        }

        // 일시정지는 화면(BattleRunner)이 Tick과 명령을 멈추므로 계산 쪽에서는 끝난 판만 본다(화면 시험은 Task 5).
        [Test]
        public void Rally_refused_after_end()
        {
            // 이긴 판: 병사들이 하나뿐인 적을 잡는다.
            var won = Make(new[] { new WaveDef(Minions(1)) }, 20, 10f, 1000);
            Tower t = Build(won, TowerSpot);
            won.StartNextWave();
            RunUntil(won, new List<BattleEvent>(), () => won.State == BattleState.Won);
            Assert.AreEqual(RallyResult.NotNow, won.CheckRally(t.Id, new Vec2(6, 0)));
            Assert.AreEqual(RallyResult.NotNow, won.TrySetRally(t.Id, new Vec2(6, 0)));
            Assert.AreEqual(0f, Vec2.Distance(Rally5, won.RallyOf(t.Id)), Eps);

            // 진 판: 셋을 붙잡아도 넷째가 지나간다.
            var lost = Wave(lives: 1, groups: Minions(4, 0.3f));
            Tower u = Build(lost, TowerSpot);
            RunUntil(lost, new List<BattleEvent>(), () => lost.State == BattleState.Lost);
            Assert.AreEqual(RallyResult.NotNow, lost.TrySetRally(u.Id, new Vec2(6, 0)));
        }

        [Test]
        public void Walking_soldiers_do_not_hold_a_passing_enemy()
        {
            var b = Wave(groups: Minions(1));
            Tower t = Build(b, new Vec2(7, 2));
            Enemy e = null;
            RunUntil(b, new List<BattleEvent>(), () => (e = b.Enemies.FirstOrDefault()) != null && e.Distance >= 4.5f);
            Assert.IsTrue(b.SoldiersOf(t.Id).All(s => s.State == SoldierState.Standing));
            Assert.AreEqual(0, e.SoldierHolder);

            // 병사들이 (5, 0)으로 걸어가는 동안 마주 오던 적과 엇갈린다.
            Assert.AreEqual(RallyResult.Ok, b.TrySetRally(t.Id, Rally5));
            var ev = new List<BattleEvent>();
            Run(b, 1.3f, ev);
            Assert.IsTrue(b.SoldiersOf(t.Id).All(s => s.State == SoldierState.Standing), "다 걸어갔다");
            Assert.Greater(e.Distance, 5.35f + 0.1f, "적은 걷는 병사들을 지나쳤다");
            Run(b, 2f, ev);
            Assert.AreEqual(0, Count(ev, BattleEventType.EnemyHeld), "걷는 동안은 막지 않는다");
            Assert.AreEqual(0, e.SoldierHolder);
        }

        // ---- 다른 탑과 함께 ----

        [Test]
        public void Catapult_hits_soldier_held_enemy()
        {
            // 빠른 도적(속도 2)이 붙잡혀 서 있으면 돌은 앞질러 겨누지 않고 그 자리를 겨눈다.
            var b = Wave(groups: new SpawnGroup(EnemyKind.Rogue, 1, 0f, 0f));
            Build(b, TowerSpot);
            RunUntil(b, new List<BattleEvent>(), () => HeldBySoldiers(b).Count() == 1);
            Enemy rogue = b.Enemies[0];
            Assert.AreEqual(EnemyKind.Rogue, rogue.Def.Kind);
            var held = new Vec2(rogue.Distance, 0);

            Assert.IsTrue(b.TryPlace(TowerKind.Catapult, new Vec2(rogue.Distance, -2.5f), out _));
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => b.Projectiles.Count > 0, 1f);
            Assert.AreEqual(0f, Vec2.Distance(held, b.Projectiles[0].To), 0.01f, "붙잡힌 적이 선 곳을 겨눈다");
            RunUntil(b, ev, () => Count(ev, BattleEventType.ProjectileImpact) > 0, 2f);
            BattleEvent impact = ev.First(x => x.Type == BattleEventType.ProjectileImpact);
            Assert.LessOrEqual(Vec2.Distance(held, impact.Position), 0.01f, "돌이 그 적에게 떨어진다");
        }

        [Test]
        public void Catapult_hits_hero_blocked_enemy()
        {
            // 빠른 도적(속도 2)이 영웅에게 막혀 서 있으면 돌은 그 자리를 겨눈다.
            var b = ToughRogue();
            Stand(b, Side.Hero, 5f);
            RunUntil(b, new List<BattleEvent>(), () => Held(b, Side.Hero).Count == 1);
            AssertBoulderHitsStandingRogue(b);
        }

        [Test]
        public void Catapult_hits_taunted_enemy()
        {
            // 기사의 함성에 멈춘 적은 막히지 않았어도 걷지 않는다. 돌은 그 자리를 겨눈다.
            var b = ToughRogue();
            Assert.AreEqual(HeroResult.Ok, b.TryHireHero(HeroKind.Knight, Rally5));
            // 영웅보다 앞선 적은 막지 않으므로, 영웅을 지나친 곳에서 함성을 지르면 도발만 걸린다.
            RunUntil(b, new List<BattleEvent>(), () =>
            {
                Enemy e = b.Enemies.FirstOrDefault();
                if (e != null && !e.Blocked && e.Distance > 5.2f) return true;
                if (e != null && e.Blocked) Assert.AreEqual(HeroResult.Ok, b.TryMoveHero(new Vec2(3, 0)));
                return false;
            });
            Assert.AreEqual(HeroResult.Ok, b.TrySpecial(b.Hero.Position));
            Enemy rogue = b.Enemies[0];
            Assert.IsFalse(rogue.Blocked);
            Assert.Greater(rogue.TauntLeft, TowerCatalog.BoulderFlightTime);
            AssertBoulderHitsStandingRogue(b);
        }

        // 기사가 쳐도 쓰러지지 않는 빠른 도적 하나(돌이 떨어지기 전에 판이 끝나지 않게).
        static Battle ToughRogue()
        {
            var b = Make(new[] { new WaveDef(new SpawnGroup(EnemyKind.Rogue, 1, 0f, 0f)) }, startGold: 5000, rogueHp: 1e6f);
            b.StartNextWave();
            return b;
        }

        // 지금 서 있는 도적 옆에 투석기를 놓고, 첫 돌이 그 자리를 겨눠 맞히는지 본다.
        static void AssertBoulderHitsStandingRogue(Battle b)
        {
            Enemy rogue = b.Enemies[0];
            var stood = new Vec2(rogue.Distance, 0);

            Assert.IsTrue(b.TryPlace(TowerKind.Catapult, new Vec2(rogue.Distance, -2.5f), out _));
            var ev = new List<BattleEvent>();
            RunUntil(b, ev, () => b.Projectiles.Count > 0, 1f);
            Assert.AreEqual(0f, Vec2.Distance(stood, b.Projectiles[0].To), 0.01f, "서 있는 적의 자리를 겨눈다");
            RunUntil(b, ev, () => Count(ev, BattleEventType.ProjectileImpact) > 0, 2f);
            BattleEvent impact = ev.First(x => x.Type == BattleEventType.ProjectileImpact);
            Assert.LessOrEqual(Vec2.Distance(stood, impact.Position), 0.01f, "돌이 그 적에게 떨어진다");
            Assert.IsTrue(ev.Any(x => x.Type == BattleEventType.EnemyHit && x.Id == rogue.Id && x.Amount >= 18f), "돌에 맞는다");
        }

        // ---- 창병 ----

        [Test]
        public void Spear_branch_pierces_armor()
        {
            float FirstHit(Tier branch)
            {
                var b = Wave(armor: 0.8f, groups: Minions(1));
                Tower t = Build(b, TowerSpot);
                Upgrade(b, t, Tier.Reinforced, branch);
                var ev = new List<BattleEvent>();
                RunUntil(b, ev, () => Count(ev, BattleEventType.EnemyHit) > 0);
                return ev.First(x => x.Type == BattleEventType.EnemyHit).Amount;
            }

            SoldierStats a = SoldierCatalog.Stats(Tier.BranchA), spear = SoldierCatalog.Stats(Tier.BranchB);
            float hitA = FirstHit(Tier.BranchA), hitB = FirstHit(Tier.BranchB);
            Assert.AreEqual(a.Damage * (1f - 0.8f), hitA, 1e-3f, "방패병은 갑옷만큼 깎인다");
            Assert.AreEqual(spear.Damage * (1f - 0.8f * (1f - spear.ArmorPierce)), hitB, 1e-3f, "창병은 갑옷을 일부 뚫는다");
            Assert.Greater(hitB, hitA);
            Assert.Greater(hitB, spear.Damage * (1f - 0.8f), "뚫지 않았을 때보다 세다");
        }
    }
}
