using MiniKingdom.Core;
using NUnit.Framework;
using UnityEngine;

namespace MiniKingdom.Game.Tests
{
    public class PlacementControllerTests
    {
        static readonly Vec2 Open = new Vec2(-3f, 1.7f);
        static readonly Vec2 OnRoad = new Vec2(0f, 0f);

        GameObject _go;
        BattleRunner _runner;
        PlacementController _placement;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("placement", typeof(BattleRunner), typeof(PlacementController));
            _runner = _go.GetComponent<BattleRunner>();
            _placement = _go.GetComponent<PlacementController>();
            _placement.Init(_runner);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        void Drag(Vec2 to)
        {
            Assert.That(_placement.Begin(TowerKind.Archer), Is.True);
            _placement.Move(to);
        }

        void AssertNothingBuilt()
        {
            Assert.That(_placement.Active, Is.False);
            Assert.That(_runner.Battle.Gold, Is.EqualTo(MeadowVillage.CreateBattle().StartGold));
            Assert.That(_runner.Battle.Towers.Count, Is.Zero);
        }

        [Test]
        public void Drop_on_valid_spot_builds()
        {
            Drag(Open);
            Assert.That(_placement.Valid, Is.True);
            Assert.That(_placement.End(false, true), Is.True);
            Assert.That(_runner.Battle.Gold, Is.EqualTo(MeadowVillage.CreateBattle().StartGold - TowerCatalog.Cost(TowerKind.Archer, Tier.Base)));
            Assert.That(_runner.Battle.Towers.Count, Is.EqualTo(1));
            Assert.That(Vec2.Distance(_runner.Battle.Towers[0].Position, Open), Is.Zero);
            Assert.That(_placement.Active, Is.False);
        }

        [Test]
        public void Drop_over_ui_cancels()
        {
            Drag(Open);
            Assert.That(_placement.End(true, true), Is.False);
            AssertNothingBuilt();
        }

        [Test]
        public void Drop_outside_screen_cancels()
        {
            Drag(Open);
            Assert.That(_placement.End(false, false), Is.False);
            AssertNothingBuilt();
        }

        [Test]
        public void Drop_on_path_cancels()
        {
            Drag(OnRoad);
            Assert.That(_placement.Active, Is.True);
            Assert.That(_placement.Valid, Is.False);
            Assert.That(_placement.End(false, true), Is.False);
            AssertNothingBuilt();
        }

        [Test]
        public void Second_begin_replaces_first()
        {
            Drag(Open);
            Assert.That(_placement.Begin(TowerKind.Catapult), Is.True);
            Assert.That(_placement.Valid, Is.False, "새로 시작하면 앞의 자리는 잊는다");
            _placement.Move(Open);
            Assert.That(_placement.End(false, true), Is.True);
            Assert.That(_runner.Battle.Towers.Count, Is.EqualTo(1));
            Assert.That(_runner.Battle.Towers[0].Kind, Is.EqualTo(TowerKind.Catapult));
        }

        [Test]
        public void Drop_without_moving_builds_nothing()
        {
            Assert.That(_placement.Begin(TowerKind.Archer), Is.True);
            Assert.That(_placement.End(false, true), Is.False);
            AssertNothingBuilt();
        }

        [Test]
        public void Cannot_begin_without_gold()
        {
            Assert.That(_runner.Battle.TryPlace(TowerKind.Catapult, Open, out _), Is.True);
            Assert.That(_runner.Battle.TryPlace(TowerKind.Archer, new Vec2(0f, 1.7f), out _), Is.True);
            Assert.That(_placement.Begin(TowerKind.Archer), Is.False);
            Assert.That(_placement.Active, Is.False);
        }

        [Test]
        public void Restart_during_a_drag_cancels()
        {
            Drag(Open);
            _runner.Restart();
            _placement.Refresh();
            AssertNothingBuilt();
        }

        [Test]
        public void Drop_right_after_restart_builds_nothing()
        {
            Drag(Open);
            _runner.Restart();
            Assert.That(_placement.End(false, true), Is.False);
            AssertNothingBuilt();
        }

        [Test]
        public void Losing_focus_during_a_drag_cancels()
        {
            Drag(Open);
            _placement.OnApplicationFocus(true);
            Assert.That(_placement.Active, Is.True, "포커스를 얻는 것은 상관없다");
            _placement.OnApplicationFocus(false);
            Assert.That(_placement.End(false, true), Is.False);
            AssertNothingBuilt();
        }

        [Test]
        public void Going_to_background_during_a_drag_cancels()
        {
            Drag(Open);
            _placement.OnApplicationPause(true);
            Assert.That(_placement.End(false, true), Is.False);
            AssertNothingBuilt();
        }

        [Test]
        public void Building_while_already_paused_is_allowed()
        {
            _runner.Restart(); // 처음 시작하면 멈춤이 풀리므로 먼저 시작한다
            _runner.Paused = true;
            Drag(Open);
            _placement.Refresh();
            Assert.That(_runner.Paused, Is.True);
            Assert.That(_placement.End(false, true), Is.True);
        }

        [Test]
        public void Pausing_during_a_drag_cancels()
        {
            Drag(Open);
            _runner.Paused = true;
            _placement.Refresh();
            AssertNothingBuilt();
        }
    }
}
