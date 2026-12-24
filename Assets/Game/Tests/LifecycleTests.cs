using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;
using UnityEngine;

namespace MiniKingdom.Game.Tests
{
    public class LifecycleTests
    {
        GameObject _go;
        BattleRunner _runner;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("runner", typeof(BattleRunner));
            _runner = _go.GetComponent<BattleRunner>();
            _runner.Restart();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        void Run(float seconds)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds * 60f); i++) _runner.Step(BattleClock.Step);
        }

        [Test]
        public void Going_to_background_pauses()
        {
            _runner.HandleAppPause(true);
            Assert.That(_runner.Paused, Is.True);
        }

        [Test]
        public void Returning_stays_paused()
        {
            _runner.HandleAppPause(true);
            _runner.HandleAppPause(false);
            Assert.That(_runner.Paused, Is.True);
        }

        [Test]
        public void Returning_does_not_pause_by_itself()
        {
            _runner.HandleAppPause(false);
            Assert.That(_runner.Paused, Is.False);
        }

        [Test]
        public void Pause_freezes_battle()
        {
            _runner.Battle.StartNextWave();
            Run(1f);
            Assert.That(_runner.Battle.Enemies, Is.Not.Empty);
            float[] before = _runner.Battle.Enemies.Select(e => e.Distance).ToArray();
            _runner.HandleAppPause(true);
            Run(1f);
            Assert.That(_runner.Battle.Enemies.Select(e => e.Distance), Is.EqualTo(before));
        }

        [Test]
        public void Finished_battle_is_not_paused()
        {
            Lose();
            _runner.HandleAppPause(true);
            Assert.That(_runner.Paused, Is.False, "마지막 화살과 불이 마무리되어야 한다");
        }

        [Test]
        public void Restart_resets_everything()
        {
            _runner.Battle.TryPlace(TowerKind.Archer, new Vec2(-3f, 1.7f), out _);
            _runner.Speed = 2;
            _runner.Battle.StartNextWave();
            Run(20f);
            Assert.That(_runner.Kills, Is.GreaterThan(0));
            _runner.Paused = true;
            _runner.Restart();
            Assert.That(_runner.Battle.Gold, Is.EqualTo(MeadowVillage.CreateBattle().StartGold));
            Assert.That(_runner.Battle.Lives, Is.EqualTo(20));
            Assert.That(_runner.Battle.Lives, Is.EqualTo(_runner.StartLives));
            Assert.That(_runner.Battle.Towers, Is.Empty);
            Assert.That(_runner.Battle.Enemies, Is.Empty);
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Preparing));
            Assert.That(_runner.Speed, Is.EqualTo(1));
            Assert.That(_runner.Paused, Is.False);
            Assert.That(_runner.Kills, Is.Zero);
        }

        void Lose()
        {
            BattleConfig slice = MeadowVillage.CreateBattle();
            _runner.Begin(new BattleConfig(slice.Map, slice.Waves, slice.Enemies, 250, 1));
            _runner.Battle.StartNextWave();
            for (int i = 0; i < 120 && !_runner.Finished; i++) Run(1f);
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Lost));
        }
    }
}
