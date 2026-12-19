using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;
using UnityEngine;

namespace MiniKingdom.Game.Tests
{
    public class BattleRunnerTests
    {
        GameObject _go;
        BattleRunner _runner;
        List<BattleEvent> _heard;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("runner", typeof(BattleRunner));
            _runner = _go.GetComponent<BattleRunner>();
            _heard = new List<BattleEvent>();
            _runner.OnBattleEvent += _heard.Add;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        void Run(float seconds)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds * 60f); i++) _runner.Step(BattleClock.Step);
        }

        [Test]
        public void First_wave_waits_for_the_player()
        {
            Run(3f);
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Preparing));
            Assert.That(_runner.Battle.StartNextWave(), Is.True);
            Run(0.1f);
            Assert.That(_heard.Select(e => e.Type), Is.EqualTo(new[] { BattleEventType.WaveStarted, BattleEventType.EnemySpawned }));
        }

        [Test]
        public void Nothing_moves_while_paused()
        {
            _runner.Battle.StartNextWave();
            Run(1f);
            float before = _runner.Battle.Enemies[0].Distance;
            _runner.Paused = true;
            Run(2f);
            Assert.That(_runner.Battle.Enemies[0].Distance, Is.EqualTo(before));
            Assert.That(_runner.TimeScale, Is.Zero);
            _runner.Paused = false;
            Run(0.5f);
            Assert.That(_runner.Battle.Enemies[0].Distance, Is.GreaterThan(before));
        }

        [Test]
        public void Building_while_paused_is_announced_at_once()
        {
            _runner.Paused = true;
            Assert.That(_runner.Battle.TryPlace(TowerKind.Archer, new Vec2(-3f, 1.7f), out _), Is.True);
            _runner.Step(BattleClock.Step);
            Assert.That(_heard.Single().Type, Is.EqualTo(BattleEventType.TowerPlaced));
        }

        [Test]
        public void Double_speed_covers_twice_the_distance()
        {
            _runner.Battle.StartNextWave();
            Run(1f);
            float single = _runner.Battle.Enemies[0].Distance;
            _runner.Restart();
            _runner.Speed = 2;
            _runner.Battle.StartNextWave();
            Run(1f);
            Assert.That(_runner.Battle.Enemies[0].Distance, Is.EqualTo(single * 2f).Within(0.06f));
            _runner.Speed = 5;
            Assert.That(_runner.Speed, Is.EqualTo(2));
        }

        [Test]
        public void Restart_inside_an_event_drops_the_old_battle()
        {
            Battle old = _runner.Battle;
            _runner.OnBattleEvent += e =>
            {
                if (e.Type == BattleEventType.WaveStarted && _runner.Battle == old) _runner.Restart();
            };
            old.StartNextWave();
            _runner.Step(0.1f);
            Assert.That(_runner.Battle, Is.Not.SameAs(old));
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Preparing));
            Assert.That(_heard.Count, Is.EqualTo(1));
        }
    }
}
