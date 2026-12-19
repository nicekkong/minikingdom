using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace MiniKingdom.Game.Tests
{
    /// <summary>실제 장면에서 전투를 돌리며 화면 오브젝트가 전투 상태와 맞는지 본다.</summary>
    public class BattleViewsTests
    {
        static readonly Vec2 NearRoad = new Vec2(-3f, 2.4f);

        BattleRunner _runner;
        BattleViews _views;

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Meadow.unity");
            _runner = Object.FindFirstObjectByType<BattleRunner>();
            _views = Object.FindFirstObjectByType<BattleViews>();
            _views.Connect();
        }

        [TearDown]
        public void TearDown() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);

        void Begin(int minions, float interval, float hp = 1000f, int gold = 5000)
        {
            var defs = new Dictionary<EnemyKind, EnemyDef> { { EnemyKind.Minion, new EnemyDef(EnemyKind.Minion, hp, 1.1f, 4, 1) } };
            var waves = new[] { new WaveDef(new SpawnGroup(EnemyKind.Minion, minions, interval, 0f)), new WaveDef(new SpawnGroup(EnemyKind.Minion, 1, 1f, 0f)) };
            _runner.Begin(new BattleConfig(MeadowVillage.Map, waves, defs, gold, 20));
        }

        void Frames(float seconds)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds * 60f); i++) Frame();
        }

        void Frame()
        {
            _runner.Step(BattleClock.Step);
            _views.Refresh(BattleClock.Step);
        }

        void RunUntil(System.Func<bool> done)
        {
            for (int i = 0; i < 60 * 60 && !done(); i++) Frame();
            Assert.That(done(), Is.True, "시간 안에 조건이 이루어지지 않았다");
        }

        [Test]
        public void Each_living_enemy_has_one_view_near_its_path_point()
        {
            Begin(minions: 12, interval: 0.35f);
            _runner.Battle.StartNextWave();
            Frames(6f);
            Assert.That(_views.EnemyCount, Is.EqualTo(_runner.Battle.Enemies.Count));
            foreach (Enemy enemy in _runner.Battle.Enemies.Where(e => e.Distance > 1.5f))
            {
                Assert.That(_views.TryGetEnemy(enemy.Id, out EnemyView view), Is.True);
                Vec2 p = MeadowVillage.Map.Path.PointAt(enemy.Distance);
                float off = Vector3.Distance(view.transform.position, new Vector3(p.X, 0f, p.Y));
                Assert.That(off, Is.LessThan(EnemyView.MaxSideOffset + 0.01f));
            }
        }

        [Test]
        public void Neighbours_spread_across_the_road()
        {
            float[] sides = Enumerable.Range(1, 40).Select(id => EnemyView.Spread(id)).ToArray();
            Assert.That(sides.All(s => s >= -1f && s <= 1f), Is.True);
            Assert.That(sides.Count(s => s < -0.33f), Is.InRange(9, 18));
            Assert.That(sides.Count(s => s > 0.33f), Is.InRange(9, 18));
            for (int i = 1; i < sides.Length; i++) Assert.That(Mathf.Abs(sides[i] - sides[i - 1]), Is.GreaterThan(0.3f));
        }

        [Test]
        public void Dead_enemy_collapses_and_is_gone_within_the_limit()
        {
            Begin(minions: 1, interval: 1f, hp: 1f);
            _runner.Battle.TryPlace(TowerKind.Archer, NearRoad, out _);
            _runner.Battle.StartNextWave();
            RunUntil(() => _views.FinishingCount == 1);
            Assert.That(_views.EnemyCount, Is.Zero);
            RunUntil(() => _views.BurstCount == 1);
            Assert.That(EnemyView.CollapseSeconds + BoneBurst.Seconds, Is.LessThan(1.2f));
            Frames(BoneBurst.Seconds + 0.05f);
            Assert.That(_views.FinishingCount + _views.BurstCount, Is.Zero);
        }

        [Test]
        public void Leaked_enemy_walks_into_the_castle_and_vanishes()
        {
            Begin(minions: 1, interval: 1f);
            _runner.Battle.StartNextWave();
            RunUntil(() => _views.FinishingCount == 1);
            Assert.That(_runner.Battle.Lives, Is.EqualTo(19));
            Frames(0.5f);
            Assert.That(_views.FinishingCount + _views.BurstCount + _views.EnemyCount, Is.Zero);
        }

        [Test]
        public void Tower_view_follows_place_upgrade_and_sell()
        {
            Begin(minions: 1, interval: 1f);
            Assert.That(_runner.Battle.TryPlace(TowerKind.Catapult, NearRoad, out Tower tower), Is.True);
            Frame();
            Assert.That(_views.TryGetTower(tower.Id, out TowerView view), Is.True);
            Assert.That(view.Tier, Is.EqualTo(Tier.Base));

            Assert.That(_runner.Battle.TryUpgrade(tower.Id, Tier.Base, Tier.Reinforced), Is.True);
            Frame();
            _views.TryGetTower(tower.Id, out TowerView upgraded);
            Assert.That(upgraded.Tier, Is.EqualTo(Tier.Reinforced));
            Assert.That(view.gameObject.activeSelf, Is.False);

            _runner.Battle.TrySell(tower.Id, out _);
            Frame();
            Assert.That(_views.TryGetTower(tower.Id, out _), Is.False);
            Assert.That(upgraded.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void Catapult_faces_where_it_shoots()
        {
            Begin(minions: 3, interval: 1f);
            _runner.Battle.TryPlace(TowerKind.Catapult, NearRoad, out Tower tower);
            _runner.Battle.StartNextWave();
            RunUntil(() => _views.ProjectileCount == 1);
            _views.TryGetTower(tower.Id, out TowerView view);
            Vec2 to = _runner.Battle.Projectiles[0].To - tower.Position;
            float angle = Vector3.Angle(view.transform.Find("Engine").forward, new Vector3(to.X, 0f, to.Y));
            Assert.That(angle, Is.LessThan(25f)); // 돌은 적이 걸어갈 곳을 겨누므로 조금 다르다
        }

        [Test]
        public void Restart_clears_every_view()
        {
            Begin(minions: 10, interval: 0.35f, hp: 30f);
            _runner.Battle.TryPlace(TowerKind.Archer, NearRoad, out _);
            _runner.Battle.StartNextWave();
            RunUntil(() => _views.FinishingCount > 0);
            _runner.Restart();
            Frame();
            Assert.That(_views.EnemyCount + _views.FinishingCount + _views.BurstCount + _views.ProjectileCount, Is.Zero);
            foreach (string parent in new[] { "Enemies", "Towers", "Projectiles" })
                foreach (Transform child in GameObject.Find(parent).transform) Assert.That(child.gameObject.activeSelf, Is.False, child.name);
        }

        [Test]
        public void Frames_do_not_allocate_once_warm()
        {
            Begin(minions: 40, interval: 0.2f);
            _runner.Battle.TryPlace(TowerKind.Archer, NearRoad, out _);
            _runner.Battle.TryPlace(TowerKind.Catapult, new Vec2(-1f, 2.3f), out _);
            _runner.Battle.StartNextWave();
            Frames(14f); // 모두 나오고 풀이 찰 때까지
            Assert.That(() => { for (int i = 0; i < 60; i++) _views.Refresh(BattleClock.Step); }, Is.Not.AllocatingGCMemory());
        }
    }
}
