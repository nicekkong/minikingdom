using System.Collections.Generic;
using NUnit.Framework;
using static MiniKingdom.Core.Tests.TestBattles;

namespace MiniKingdom.Core.Tests
{
    public class BattleFlowTests
    {
        [Test]
        public void Nothing_spawns_before_first_wave()
        {
            var b = Make();
            var ev = new List<BattleEvent>();
            Run(b, 5f, ev);
            Assert.AreEqual(0, b.Enemies.Count);
            Assert.AreEqual(BattleState.Preparing, b.State);
            Assert.AreEqual(0, ev.Count);
        }

        [Test]
        public void Group_spawns_at_interval()
        {
            var b = Make(new[] { new WaveDef(Minions(3, 1f)) });
            var ev = new List<BattleEvent>();
            Assert.IsTrue(b.StartNextWave());
            Run(b, 0.5f, ev);
            Assert.AreEqual(1, b.Enemies.Count);
            Run(b, 1f, ev);
            Assert.AreEqual(2, b.Enemies.Count);
            Run(b, 1f, ev);
            Assert.AreEqual(3, b.Enemies.Count);
            Assert.AreEqual(3, Count(ev, BattleEventType.EnemySpawned));
        }

        [Test]
        public void Spawn_times_do_not_depend_on_tick_size()
        {
            var big = Make(new[] { new WaveDef(Minions(3, 1f, 0.25f)) });
            var small = Make(new[] { new WaveDef(Minions(3, 1f, 0.25f)) });
            big.StartNextWave();
            small.StartNextWave();
            big.Tick(3.0f);
            Run(small, 3.0f);
            Assert.AreEqual(3, big.Enemies.Count);
            Assert.AreEqual(3, small.Enemies.Count);
            for (int i = 0; i < 3; i++)
                Assert.AreEqual(small.Enemies[i].Distance, big.Enemies[i].Distance, 1e-3f);
        }

        [Test]
        public void Leak_costs_lives_and_gives_no_gold()
        {
            var b = Make();
            var ev = new List<BattleEvent>();
            b.StartNextWave();
            Run(b, 10.5f, ev);
            Assert.AreEqual(19, b.Lives);
            Assert.AreEqual(StartGold + 50, b.Gold);
            Assert.AreEqual(0, b.Enemies.Count);
            Assert.AreEqual(1, Count(ev, BattleEventType.EnemyLeaked));
            Assert.AreEqual(0, Count(ev, BattleEventType.EnemyDied));
        }

        [Test]
        public void Lives_never_go_below_zero()
        {
            var b = Make(1, 3, 2);
            b.StartNextWave();
            Run(b, 14f);
            Assert.AreEqual(0, b.Lives);
            Assert.AreEqual(BattleState.Lost, b.State);
        }

        [Test]
        public void Kill_pays_reward_once()
        {
            var b = Make();
            var ev = new List<BattleEvent>();
            b.StartNextWave();
            Run(b, 0.1f);
            var e = b.Enemies[0];
            b.Damage(e, 100f);
            b.Damage(e, 100f);
            b.DrainEvents(ev);
            Assert.AreEqual(StartGold + 6, b.Gold);
            Assert.AreEqual(1, Count(ev, BattleEventType.EnemyDied));
            Assert.AreEqual(1, Count(ev, BattleEventType.EnemyHit));
            Assert.IsFalse(e.Alive);
            b.Tick(1f / 60f);
            Assert.AreEqual(0, b.Enemies.Count);
            var died = ev.Find(x => x.Type == BattleEventType.EnemyDied);
            Assert.AreEqual(6f, died.Amount);
            Assert.AreEqual(e.Id, died.Id);
        }

        [Test]
        public void Hit_event_carries_damage_and_position()
        {
            var b = Make();
            var ev = new List<BattleEvent>();
            b.StartNextWave();
            Run(b, 2f);
            var e = b.Enemies[0];
            b.Damage(e, 10f);
            b.DrainEvents(ev);
            var hit = ev.Find(x => x.Type == BattleEventType.EnemyHit);
            Assert.AreEqual(10f, hit.Amount);
            Assert.AreEqual(e.Distance, hit.Position.X, 1e-4f);
            Assert.AreEqual(20f, e.Hp, 1e-4f);
        }

        [Test]
        public void Damage_during_iteration_in_tick_is_safe()
        {
            var b = Make(1, 3);
            b.StartNextWave();
            Run(b, 2.5f);
            Assert.AreEqual(3, b.Enemies.Count);
            for (int i = 0; i < b.Enemies.Count; i++) b.Damage(b.Enemies[i], 100f);
            b.Tick(1f / 60f);
            Assert.AreEqual(0, b.Enemies.Count);
        }

        [Test]
        public void Early_call_pays_remaining_seconds()
        {
            var b = Make();
            b.StartNextWave();
            Run(b, 0.1f);
            b.Damage(b.Enemies[0], 100f);
            b.Tick(0.01f);
            Assert.AreEqual(BattleState.Intermission, b.State);
            b.Tick(3.79f);
            Assert.AreEqual(8.2f, b.Countdown, 0.02f);
            Assert.AreEqual(9, b.EarlyCallBonus);
            int gold = b.Gold;
            Assert.IsTrue(b.StartNextWave());
            Assert.AreEqual(gold + 9, b.Gold);
            Assert.AreEqual(BattleState.Fighting, b.State);
            Assert.AreEqual(2, b.WavesStarted);
        }

        [Test]
        public void Intermission_ends_by_itself()
        {
            var b = Make();
            var ev = new List<BattleEvent>();
            b.StartNextWave();
            Run(b, 0.1f);
            b.Damage(b.Enemies[0], 100f);
            b.Tick(0.01f);
            Assert.AreEqual(1, b.WavesStarted);
            b.DrainEvents(new List<BattleEvent>());
            Run(b, 11.9f, ev);
            Assert.AreEqual(1, b.WavesStarted);
            Run(b, 0.2f, ev);
            Assert.AreEqual(2, b.WavesStarted);
            Assert.AreEqual(BattleState.Fighting, b.State);
            Assert.AreEqual(1, Count(ev, BattleEventType.WaveStarted));
        }

        [Test]
        public void Clearing_last_wave_wins()
        {
            var b = Make(1);
            var ev = new List<BattleEvent>();
            b.StartNextWave();
            Run(b, 0.1f);
            b.Damage(b.Enemies[0], 100f);
            Run(b, 0.1f, ev);
            Assert.AreEqual(BattleState.Won, b.State);
            Assert.AreEqual(1, Count(ev, BattleEventType.Won));
            Assert.AreEqual(1, Count(ev, BattleEventType.WaveCleared));
            Assert.AreEqual(0, Count(ev, BattleEventType.Lost));
            Assert.AreEqual(StartGold + 6 + 50, b.Gold);
            int gold = b.Gold;
            Run(b, 20f, ev);
            Assert.AreEqual(gold, b.Gold);
            Assert.AreEqual(1, Count(ev, BattleEventType.Won));
        }

        [Test]
        public void Last_enemy_leaking_at_one_life_loses()
        {
            var b = Make(1, 1, 1);
            var ev = new List<BattleEvent>();
            b.StartNextWave();
            Run(b, 10.5f, ev);
            Assert.AreEqual(BattleState.Lost, b.State);
            Assert.AreEqual(0, b.Lives);
            Assert.AreEqual(0, Count(ev, BattleEventType.Won));
            Assert.AreEqual(1, Count(ev, BattleEventType.Lost));
            Assert.IsFalse(b.StartNextWave());
        }

        [Test]
        public void Start_is_refused_while_fighting()
        {
            var b = Make();
            Assert.IsTrue(b.StartNextWave());
            Assert.IsFalse(b.StartNextWave());
            Assert.AreEqual(1, b.WavesStarted);
        }
    }
}
