using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MiniKingdom.Game.Tests
{
    /// <summary>실제 장면에서 전투를 돌리며 화면 오브젝트가 전투 상태와 맞는지 본다.</summary>
    public class BattleViewsTests
    {
        static readonly Vec2 NearRoad = new Vec2(-3f, 2.4f);
        // 시험용 병사가 막혔을 때 영웅을 치는 힘과 간격. 영웅이 쉽게 쓰러지지 않는 약한 값이다.
        const float MinionHeroDamage = 5f, MinionHeroInterval = 1f;

        BattleRunner _runner;
        BattleViews _views;

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Meadow.unity");
            _runner = Object.FindAnyObjectByType<BattleRunner>();
            _views = Object.FindAnyObjectByType<BattleViews>();
            _views.Connect();
        }

        [TearDown]
        public void TearDown() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);

        void Begin(int minions, float interval, float hp = 1000f, int gold = 5000, int lives = 20)
        {
            var defs = new Dictionary<EnemyKind, EnemyDef> { { EnemyKind.Minion, new EnemyDef(EnemyKind.Minion, hp, 1.1f, 4, 1, heroDamage: MinionHeroDamage, heroInterval: MinionHeroInterval, soldierDamage: MinionHeroDamage, soldierInterval: MinionHeroInterval) } };
            var waves = new[] { new WaveDef(new SpawnGroup(EnemyKind.Minion, minions, interval, 0f)), new WaveDef(new SpawnGroup(EnemyKind.Minion, 1, 1f, 0f)) };
            _runner.Begin(new BattleConfig(MeadowVillage.Map, waves, defs, gold, lives));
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
            for (int i = 0; i < 60 * 60; i++)
            {
                if (done()) return;
                Frame();
            }
            Assert.Fail("시간 안에 조건이 이루어지지 않았다");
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

        // 적 다섯 종류가 모두 제 모습으로 나온다. 다른 적의 모습을 빌리지 않는다.
        [Test]
        public void Every_enemy_kind_shows_its_own_view([Values] EnemyKind kind)
        {
            var defs = new Dictionary<EnemyKind, EnemyDef> { { kind, EnemyCatalog.All[kind] } };
            var waves = new[] { new WaveDef(new SpawnGroup(kind, 1, 1f, 0f)) };
            _runner.Begin(new BattleConfig(MeadowVillage.Map, waves, defs, 5000, 20));
            _runner.Battle.StartNextWave();
            Frames(1f);
            Assert.That(_views.TryGetEnemy(_runner.Battle.Enemies[0].Id, out EnemyView view), Is.True);
            Assert.That(view.Kind, Is.EqualTo(kind));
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

        // 영웅에게 막힌 적은 걷기 대신 공격 동작을 한다. 영웅이 떠나면 다시 걷는다.
        [Test]
        public void Blocked_enemy_plays_attack()
        {
            Begin(minions: 1, interval: 1f);
            MapPath path = MeadowVillage.Map.Path;
            Assert.That(_runner.Battle.TryHireHero(HeroKind.Knight, path.PointAt(6f)), Is.EqualTo(HeroResult.Ok));
            _runner.Battle.StartNextWave();
            RunUntil(() => _runner.Battle.Enemies.Count == 1 && _runner.Battle.Enemies[0].Blocked);
            Frame();
            Assert.That(_views.TryGetEnemy(_runner.Battle.Enemies[0].Id, out EnemyView enemy), Is.True);
            Assert.That(enemy.Fighting, Is.True, "막히면 싸운다");
            var animator = enemy.GetComponentInChildren<Animator>();
            animator.Update(0f); // 편집 모드에서는 Animator가 스스로 움직이지 않는다
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Attack") || animator.GetNextAnimatorStateInfo(0).IsName("Attack"), Is.True, "공격 동작");

            Assert.That(_runner.Battle.TryMoveHero(path.PointAt(14f)), Is.EqualTo(HeroResult.Ok));
            Frame();
            Assert.That(enemy.Fighting, Is.False, "영웅이 떠나면 다시 걷는다");
            Assert.That(_views.Hero.Pose, Is.EqualTo(HeroPose.Walk));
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
            Begin(minions: 40, interval: 0.2f, hp: 60f);
            PlaceFireCatapults();
            _runner.Battle.TryPlace(TowerKind.Archer, NearRoad, out _);
            _runner.Battle.StartNextWave();
            RunUntil(() => _views.ProjectileCount > 0 && _views.FireCount > 0 && _views.BurstCount > 0 && _views.FinishingCount > 0);
            _runner.Restart();
            Frame();
            Assert.That(_views.EnemyCount + _views.FinishingCount + _views.BurstCount + _views.ProjectileCount + _views.FireCount, Is.Zero);
            foreach (string parent in new[] { "Enemies", "Towers", "Projectiles", "Fx" })
                foreach (Transform child in GameObject.Find(parent).transform)
                    Assert.That(child.gameObject.activeSelf, Is.EqualTo(child.name == "Health Bars" || child.name == "Beams"), child.name);
        }

        // ---- 전투가 끝난 뒤 ----

        [Test]
        public void After_winning_everything_in_the_air_and_burning_finishes()
        {
            Begin(minions: 1, interval: 1f, hp: 1e6f);
            SkipSecondWave();
            PlaceFireCatapults();
            _runner.Battle.StartNextWave();
            RunUntil(BoulderAndFire);
            _runner.Battle.Damage(_runner.Battle.Enemies[0], 1e9f);
            Frame();
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Won));
            ExpectEverythingToFinish();
        }

        [Test]
        public void After_losing_effects_finish_and_survivors_stand_idle()
        {
            // 같은 전투를 먼저 한 번 돌려, 돌과 불이 함께 있을 때 새어 나간 적의 수를 찾는다.
            int lives = 0;
            BeginNearCastle(lives: 999);
            RunUntil(() =>
            {
                bool leakedNow = 999 - _runner.Battle.Lives > lives;
                lives = 999 - _runner.Battle.Lives;
                return leakedNow && BoulderAndFire();
            });

            BeginNearCastle(lives);
            RunUntil(() => _runner.Battle.State == BattleState.Lost);
            Assert.That(BoulderAndFire(), Is.True);
            ExpectEverythingToFinish();

            Assert.That(_views.EnemyCount, Is.GreaterThan(0));
            foreach (Enemy enemy in _runner.Battle.Enemies)
            {
                _views.TryGetEnemy(enemy.Id, out EnemyView view);
                Vector3 before = view.transform.position;
                Animator animator = Awaken(view);
                animator.Update(0.5f);
                Frame();
                Assert.That(view.transform.position, Is.EqualTo(before));
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), Is.True);
            }
        }

        void BeginNearCastle(int lives)
        {
            Begin(minions: 40, interval: 0.35f, hp: 1e6f, lives: lives);
            PlaceFireCatapults(nearCastle: true);
            _runner.Battle.StartNextWave();
        }

        void ExpectEverythingToFinish()
        {
            ProjectileView boulder = ActiveProjectile();
            Vector3 from = boulder.transform.position;
            Frame();
            Assert.That(boulder.transform.position, Is.Not.EqualTo(from), "끝난 뒤에도 돌은 마저 날아간다");
            Frames(1f);
            Assert.That(_views.ProjectileCount, Is.Zero, "돌");
            Assert.That(_views.FireCount, Is.Zero, "불");
            Assert.That(boulder.gameObject.activeSelf, Is.False);
            Frames(0.3f);
            Assert.That(_views.FinishingCount + _views.BurstCount, Is.Zero, "쓰러지는 적");
            Frames(0.2f);
            Assert.That(_views.ProjectileCount + _views.FireCount, Is.Zero, "전투 목록에 남아 있어도 다시 나타나지 않는다");
        }

        bool BoulderAndFire() => _views.FireCount > 0 && _runner.Battle.Projectiles.Any(p => p.Kind == TowerKind.Catapult && p.Progress > 0.1f && p.Progress < 0.8f);

        static ProjectileView ActiveProjectile() => GameObject.Find("Projectiles").GetComponentsInChildren<ProjectileView>().First(p => p.Style == AttackStyle.Boulder);

        // 두 번째 웨이브 없이 끝나는 전투로 바꾼다.
        void SkipSecondWave()
        {
            var defs = new Dictionary<EnemyKind, EnemyDef> { { EnemyKind.Minion, new EnemyDef(EnemyKind.Minion, 1e6f, 1.1f, 4, 1, heroDamage: MinionHeroDamage, heroInterval: MinionHeroInterval, soldierDamage: MinionHeroDamage, soldierInterval: MinionHeroInterval) } };
            _runner.Begin(new BattleConfig(MeadowVillage.Map, new[] { new WaveDef(new SpawnGroup(EnemyKind.Minion, 1, 1f, 0f)) }, defs, 5000, 20));
        }

        // 집합 장소(가장 가까운 길 위)가 입구에서 가장 가까운 훈련소 자리
        Vec2 EarliestBarracksSpot()
        {
            Battle battle = _runner.Battle;
            MapPath path = _runner.Map.Path;
            Vec2 best = default;
            float first = float.MaxValue;
            for (float y = -4.4f; y <= 4.4f; y += 0.2f)
            for (float x = -8f; x <= 8f; x += 0.2f)
            {
                var p = new Vec2(x, y);
                if (battle.CheckPlacement(TowerKind.Barracks, p) != PlacementResult.Ok || path.DistanceTo(p) > 1.6f) continue;
                float along = path.Project(p);
                if (along >= first || along < 1.5f) continue;
                first = along;
                best = p;
            }
            Assert.That(first, Is.LessThan(float.MaxValue), "훈련소 자리가 없다");
            return best;
        }

        void PlaceFireCatapults(bool nearCastle = false)
        {
            Vec2[] spots = nearCastle
                ? new[] { new Vec2(6.4f, -2.4f), new Vec2(3.6f, -0.8f) }
                : new[] { new Vec2(-1f, 2.3f), new Vec2(-2.2f, 1.15f) };
            foreach (Vec2 spot in spots)
            {
                Assert.That(_runner.Battle.TryPlace(TowerKind.Catapult, spot, out Tower tower), Is.True);
                Assert.That(_runner.Battle.TryUpgrade(tower.Id, Tier.Base, Tier.Reinforced), Is.True);
                Assert.That(_runner.Battle.TryUpgrade(tower.Id, Tier.Reinforced, Tier.BranchB), Is.True);
            }
        }

        // ---- 배속과 멈춤 ----

        [Test]
        public void Pause_and_speed_drive_the_animations()
        {
            Begin(minions: 1, interval: 1f);
            _runner.Battle.StartNextWave();
            Frames(3f);
            _views.TryGetEnemy(_runner.Battle.Enemies[0].Id, out EnemyView view);
            var animator = view.GetComponentInChildren<Animator>();
            float single = animator.speed;
            Assert.That(single, Is.GreaterThan(0.5f));
            _runner.Speed = 2;
            Frame();
            Assert.That(animator.speed, Is.EqualTo(single * 2f).Within(1e-3f));
            _runner.Paused = true;
            Frame();
            Assert.That(animator.speed, Is.Zero);
            _runner.Paused = false;
            Frame();
            Assert.That(animator.speed, Is.EqualTo(single * 2f).Within(1e-3f));
        }

        [Test]
        public void Pause_and_speed_drive_the_effects()
        {
            int FramesToVanish(int speed, int pausedFrames)
            {
                Begin(minions: 1, interval: 1f);
                _runner.Speed = speed;
                _runner.Battle.StartNextWave();
                Frames(2f);
                _runner.Battle.Damage(_runner.Battle.Enemies[0], 1e9f);
                RunUntil(() => _views.FinishingCount == 1);
                _runner.Paused = true;
                Animator dying = GameObject.Find("Enemies").GetComponentInChildren<Animator>();
                for (int i = 0; i < pausedFrames; i++) Frame();
                if (pausedFrames > 0) Assert.That(dying.speed, Is.Zero);
                Assert.That(_views.FinishingCount, Is.EqualTo(1));
                _runner.Paused = false;
                int frames = 0;
                while (_views.FinishingCount + _views.BurstCount > 0 && frames < 600) { Frame(); frames++; }
                return frames;
            }
            int normal = FramesToVanish(1, 0);
            Assert.That(normal, Is.InRange(60, 72));
            Assert.That(FramesToVanish(1, 120), Is.EqualTo(normal).Within(1));
            Assert.That(FramesToVanish(2, 0), Is.EqualTo(normal / 2).Within(2));
        }

        // ---- 한 프레임에 여러 일 ----

        [Test]
        public void Many_deaths_in_one_frame_each_get_their_own_collapse()
        {
            Begin(minions: 12, interval: 0.1f);
            _runner.Battle.StartNextWave();
            Frames(4f);
            int[] doomed = _runner.Battle.Enemies.Select(e => e.Id).Where(id => id % 2 == 0).ToArray();
            foreach (int id in doomed) _runner.Battle.Damage(_runner.Battle.Enemies.First(e => e.Id == id), 1e9f);
            Frame();
            Assert.That(_views.FinishingCount, Is.EqualTo(doomed.Length));
            Assert.That(_views.EnemyCount, Is.EqualTo(12 - doomed.Length));
            foreach (Enemy enemy in _runner.Battle.Enemies) Assert.That(_views.TryGetEnemy(enemy.Id, out _), Is.True);
            Frames(EnemyView.CollapseSeconds + 0.05f);
            Assert.That(_views.BurstCount, Is.EqualTo(doomed.Length));
            Frames(BoneBurst.Seconds + 0.05f);
            Assert.That(_views.FinishingCount + _views.BurstCount, Is.Zero);
        }

        [Test]
        public void Upgrade_and_sale_in_one_frame_do_not_mix_up_towers()
        {
            Begin(minions: 1, interval: 1f);
            var spots = new[] { new Vec2(-3f, 2.4f), new Vec2(-1f, 2.3f), new Vec2(0.5f, 2.3f) };
            var towers = new Tower[spots.Length];
            for (int i = 0; i < spots.Length; i++) Assert.That(_runner.Battle.TryPlace(TowerKind.Archer, spots[i], out towers[i]), Is.True);
            Frame();
            _views.TryGetTower(towers[2].Id, out TowerView untouched);

            _runner.Battle.TrySell(towers[0].Id, out _);
            _runner.Battle.TryUpgrade(towers[1].Id, Tier.Base, Tier.Reinforced);
            Frame();
            Assert.That(_views.TryGetTower(towers[0].Id, out _), Is.False);
            Assert.That(_views.TryGetTower(towers[1].Id, out TowerView upgraded), Is.True);
            Assert.That(upgraded.Tier, Is.EqualTo(Tier.Reinforced));
            Assert.That(upgraded.transform.position.x, Is.EqualTo(spots[1].X).Within(1e-4f));
            Assert.That(_views.TryGetTower(towers[2].Id, out TowerView still), Is.True);
            Assert.That(still, Is.SameAs(untouched));
            Assert.That(GameObject.Find("Towers").GetComponentsInChildren<TowerView>().Length, Is.EqualTo(2));
        }

        // ---- 다시 쓰기와 미리 만들기 ----

        [Test]
        public void Reused_view_stands_up_at_once()
        {
            Begin(minions: 1, interval: 1f);
            _runner.Battle.StartNextWave();
            Frame();
            EnemyView view = GameObject.Find("Enemies").GetComponentInChildren<EnemyView>();
            Transform head = view.GetComponentsInChildren<Transform>().First(t => t.name == "head");
            float standing = view.Height * 0.4f;
            Animator animator = Awaken(view);
            animator.Play("Death", 0, 0.95f);
            animator.Update(0f);
            Assert.That(head.position.y, Is.LessThan(standing), "쓰러진 자세에서 시작한다");
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            _runner.Restart();
            _runner.Battle.StartNextWave();
            Frame();
            Assert.That(view.gameObject.activeSelf, Is.True, "같은 것을 다시 쓴다");
            Assert.That(head.position.y, Is.GreaterThan(standing));
            Assert.That(animator.cullingMode, Is.EqualTo(AnimatorCullingMode.CullUpdateTransforms));
        }

        [Test]
        public void Prewarmed_pools_are_enough_for_a_big_wave()
        {
            _views.Prewarm();
            int enemies = GameObject.Find("Enemies").transform.childCount, projectiles = GameObject.Find("Projectiles").transform.childCount;
            Assert.That(enemies, Is.GreaterThanOrEqualTo(80));
            Assert.That(GameObject.Find("Enemies").GetComponentsInChildren<EnemyView>(), Is.Empty);
            Begin(minions: 50, interval: 0.1f);
            _runner.Battle.TryPlace(TowerKind.Archer, NearRoad, out _);
            _runner.Battle.StartNextWave();
            Frames(8f);
            Assert.That(_views.EnemyCount, Is.EqualTo(50));
            Assert.That(GameObject.Find("Enemies").transform.childCount, Is.EqualTo(enemies));
            Assert.That(GameObject.Find("Projectiles").transform.childCount, Is.EqualTo(projectiles));
        }

        // ---- 새 타워와 적 ----

        // 적 종류마다 체력이 아주 많은 한 무리를 내보낸다.
        void BeginKinds(float hp, params (EnemyKind kind, int count)[] groups)
        {
            var defs = new Dictionary<EnemyKind, EnemyDef>();
            // 마법사와 왕이 부르는 병사의 정의도 있어야 한다.
            foreach (EnemyKind kind in groups.Select(g => g.kind).Append(EnemyKind.Minion))
            {
                EnemyDef d = EnemyCatalog.All[kind];
                defs[kind] = new EnemyDef(kind, hp, d.Speed, d.Reward, d.LeakDamage, d.HeroDamage, d.HeroInterval, d.SoldierDamage, d.SoldierInterval, d.Armor, d.ControlResist, d.ReviveEvery, d.ReviveRange, d.ReviveCount, d.SummonCount);
            }
            var wave = new WaveDef(groups.Select(g => new SpawnGroup(g.kind, g.count, 0.4f, 0f)).ToArray());
            _runner.Begin(new BattleConfig(MeadowVillage.Map, new[] { wave, wave }, defs, 50000, 999));
        }

        // near에서 가장 가까운, 지을 수 있는 자리.
        Vec2 Free(Vec2 near)
        {
            for (float r = 0f; r < 2f; r += 0.1f)
            for (int i = 0; i < 24; i++)
            {
                var at = new Vec2(near.X + r * Mathf.Cos(i * Mathf.PI / 12f), near.Y + r * Mathf.Sin(i * Mathf.PI / 12f));
                if (_runner.Battle.CheckPlacement(at) == PlacementResult.Ok) return at;
            }
            throw new System.InvalidOperationException($"{near.X}, {near.Y} 근처에 자리가 없다");
        }

        Tower Build(TowerKind kind, Vec2 at, Tier tier)
        {
            Assert.That(_runner.Battle.TryPlace(kind, at, out Tower tower), Is.True, $"{kind} {at.X}, {at.Y}");
            foreach (Tier step in new[] { Tier.Reinforced, tier == Tier.FinalA || tier == Tier.BranchA ? Tier.BranchA : Tier.BranchB, tier })
                if (tower.Tier != tier) _runner.Battle.TryUpgrade(tower.Id, tower.Tier, step);
            Assert.That(tower.Tier, Is.EqualTo(tier));
            return tower;
        }

        [Test]
        public void Magic_tower_shoots_its_own_bolt()
        {
            Begin(minions: 3, interval: 1f);
            _runner.Battle.TryPlace(TowerKind.Magic, NearRoad, out _);
            _runner.Battle.StartNextWave();
            RunUntil(() => _views.ProjectileCount == 1);
            ProjectileView bolt = GameObject.Find("Projectiles").GetComponentsInChildren<ProjectileView>().Single();
            Assert.That(bolt.Style, Is.EqualTo(AttackStyle.Bolt));
            Assert.That(_runner.Battle.Projectiles[0].Style, Is.EqualTo(AttackStyle.Bolt));
        }

        // 번개에 맞은 적은 하얗지 않고 보랏빛으로 번쩍인다. 흰 번쩍임이 튀는 번개 줄을 가리지 않게 한다.
        [TestCase(TowerKind.Magic, Tier.FinalA, "EnemyFlashArcane")]
        [TestCase(TowerKind.Archer, Tier.Base, "EnemyFlash")]
        public void Lightning_hits_flash_violet(TowerKind kind, Tier tier, string flash)
        {
            Begin(minions: 4, interval: 0.3f, hp: 1e6f);
            Build(kind, NearRoad, tier);
            int hit = -1;
            _runner.OnBattleEvent += e => { if (e.Type == BattleEventType.EnemyHit && hit < 0) hit = e.Id; };
            _runner.Battle.StartNextWave();
            RunUntil(() => hit >= 0);
            Assert.That(_views.TryGetEnemy(hit, out EnemyView view), Is.True);
            Assert.That(view.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial.name, Is.EqualTo(flash));
        }

        // 광선과 번개 줄은 체력 막대보다 먼저 그려 막대를 가리지 않는다.
        [Test]
        public void Beams_draw_under_health_bars()
        {
            int bars = GameObject.Find("Health Bars").GetComponent<MeshRenderer>().sharedMaterial.renderQueue;
            foreach (GlowLines lines in Object.FindObjectsByType<GlowLines>(FindObjectsSortMode.None))
                Assert.That(lines.GetComponent<MeshRenderer>().sharedMaterial.renderQueue, Is.LessThan(bars), lines.name);
        }

        // 왕 막대의 눈금은 Core가 정한 부르는 문턱 수와 같다.
        [Test]
        public void King_bar_notches_follow_the_summon_thresholds()
        {
            Assert.That(BattleViews.KingNotches, Is.EqualTo(Battle.SummonThresholds));
        }

        // 광선은 배율이 오를수록 굵어지고, 대상이 없으면 사라진다.
        [Test]
        public void Beam_reaches_its_target_and_thickens_with_the_ramp()
        {
            Begin(minions: 1, interval: 1f, hp: 1e6f);
            Tower tower = Build(TowerKind.Magic, NearRoad, Tier.BranchB);
            _runner.Battle.StartNextWave();
            RunUntil(() => tower.BeamTargetId.HasValue);
            Frame();
            Assert.That(_views.BeamCount, Is.EqualTo(1));
            Assert.That(_views.TryGetBeam(tower.Id, out float thin), Is.True);
            RunUntil(() => tower.BeamPower >= tower.Stats.BeamMax - 0.01f);
            Frame();
            _views.TryGetBeam(tower.Id, out float thick);
            Assert.That(thick, Is.GreaterThan(thin * 1.8f));
            _runner.Battle.Damage(_runner.Battle.Enemies[0], 1e9f);
            Frame();
            Assert.That(_views.BeamCount, Is.Zero);
        }

        [Test]
        public void Chilled_enemy_glows_blue_and_frozen_one_sits_in_ice()
        {
            Begin(minions: 1, interval: 1f, hp: 1e6f);
            Build(TowerKind.Frost, NearRoad, Tier.BranchA);
            _runner.Battle.StartNextWave();
            Enemy enemy = null;
            RunUntil(() => (enemy = _runner.Battle.Enemies.FirstOrDefault()) != null && enemy.FrozenLeft > 0f);
            Frame();
            _views.TryGetEnemy(enemy.Id, out EnemyView view);
            Assert.That(view.Frozen && view.Chilled, Is.True);
            Assert.That(view.GetComponentInChildren<Animator>().speed, Is.Zero);
            RunUntil(() => enemy.FrozenLeft <= 0f);
            Frame();
            Assert.That(view.Frozen, Is.False);
            Assert.That(view.Chilled, Is.True, "얼음이 녹아도 한동안 느리다");
            RunUntil(() => enemy.SlowLeft <= 0f); // 파동은 1초마다 오고 감속은 1.5초라 사거리를 벗어나야 풀린다
            Frame();
            Assert.That(view.Chilled, Is.False);
            Assert.That(view.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial.name, Is.EqualTo("Skeleton"));
        }

        // 되살아나거나 불려 나온 병사는 땅에서 솟아오르고, 처음부터 길에 서 있던 적은 그렇지 않다.
        [Test]
        public void Revived_and_summoned_minions_rise_from_the_ground()
        {
            BeginKinds(1e6f, (EnemyKind.King, 1));
            _runner.Battle.StartNextWave();
            Frames(3f);
            Enemy king = _runner.Battle.Enemies[0];
            _views.TryGetEnemy(king.Id, out EnemyView kingView);
            Assert.That(kingView.Rising, Is.False);
            _runner.Battle.Damage(king, king.Def.Hp * 0.3f, DamageType.Magic);
            Frame();
            Frame();
            Enemy[] summoned = _runner.Battle.Enemies.Where(e => e.Def.Kind == EnemyKind.Minion).ToArray();
            Assert.That(summoned.Length, Is.EqualTo(king.Def.SummonCount));
            foreach (Enemy minion in summoned)
            {
                Assert.That(_views.TryGetEnemy(minion.Id, out EnemyView view), Is.True);
                Assert.That(view.Rising, Is.True);
            }
            Frames(0.6f);
            foreach (Enemy minion in summoned)
            {
                _views.TryGetEnemy(minion.Id, out EnemyView view);
                Assert.That(view.Rising, Is.False);
            }
        }

        [Test]
        public void King_shows_a_big_bar_even_at_full_health()
        {
            BeginKinds(1e6f, (EnemyKind.King, 1), (EnemyKind.Minion, 1));
            _runner.Battle.StartNextWave();
            Frames(1.5f);
            var bars = Object.FindAnyObjectByType<HealthBars>();
            Assert.That(_runner.Battle.Enemies.Count, Is.EqualTo(2));
            Assert.That(bars.Count, Is.EqualTo(1), "다치지 않은 병사의 막대는 없다");
            _views.TryGetEnemy(_runner.Battle.Enemies.First(e => e.Def.Kind == EnemyKind.King).Id, out EnemyView king);
            Assert.That(king.BarScale, Is.GreaterThan(2f));
        }

        // 미리 만들어 둔 것만으로 모든 공격 방식과 모든 적, 불, 뼈, 광선을 처음 보여 준다.
        [Test]
        public void First_use_of_every_style_and_enemy_creates_nothing()
        {
            _views.Prewarm();
            var parents = new[] { "Enemies", "Projectiles", "Fx" };
            int[] before = parents.Select(n => GameObject.Find(n).GetComponentsInChildren<Transform>(true).Length).ToArray();
            BeginKinds(150f, (EnemyKind.Minion, 6), (EnemyKind.Rogue, 3), (EnemyKind.Shield, 2), (EnemyKind.Mage, 2), (EnemyKind.King, 1));
            Build(TowerKind.Archer, NearRoad, Tier.FinalA);
            Build(TowerKind.Catapult, new Vec2(-1f, 2.3f), Tier.FinalB);
            Build(TowerKind.Magic, new Vec2(0.5f, 2.3f), Tier.FinalA);
            Build(TowerKind.Magic, new Vec2(-2.2f, 1.15f), Tier.FinalB);
            Build(TowerKind.Frost, Free(new Vec2(1.9f, 2.3f)), Tier.FinalA);
            Build(TowerKind.Mine, Free(new Vec2(-4.4f, 2.3f)), Tier.FinalB);
            var seen = new HashSet<AttackStyle>();
            _runner.Battle.StartNextWave();
            for (int i = 0; i < 20 * 60; i++)
            {
                Frame();
                foreach (Projectile p in _runner.Battle.Projectiles) seen.Add(p.Style);
                if (_runner.Battle.Towers.Any(t => t.BeamTargetId.HasValue)) seen.Add(AttackStyle.Beam);
            }
            Assert.That(seen, Is.SupersetOf(new[] { AttackStyle.Arrow, AttackStyle.Boulder, AttackStyle.Bolt, AttackStyle.Beam }));
            Assert.That(_runner.Kills, Is.GreaterThan(5));
            int[] after = parents.Select(n => GameObject.Find(n).GetComponentsInChildren<Transform>(true).Length).ToArray();
            Assert.That(after, Is.EqualTo(before));
        }

        // ---- 메모리 ----

        [Test]
        public void Playing_a_wave_allocates_nothing_beyond_the_rules()
        {
            void Setup()
            {
                Begin(minions: 40, interval: 0.2f, hp: 60f);
                PlaceFireCatapults();
                _runner.Battle.TryPlace(TowerKind.Archer, NearRoad, out _);
                _runner.Battle.TryPlace(TowerKind.Archer, new Vec2(1.2f, 2.3f), out _);
                // 병사도 붙잡고, 맞고, 함께 친다. 병사 화면도 메모리를 잡으면 안 된다. 적이 타워에 쓰러지기 전에 닿도록 길 앞쪽에 짓는다.
                Assert.That(_runner.Battle.TryPlace(TowerKind.Barracks, EarliestBarracksSpot(), out _), Is.True);
                _runner.Battle.StartNextWave();
            }
            void Wave(System.Action<System.Action> step, System.Action<System.Action> refresh)
            {
                System.Action doStep = () => _runner.Step(BattleClock.Step), doRefresh = () => _views.Refresh(BattleClock.Step);
                for (int i = 0; i < 25 * 60; i++)
                {
                    step(doStep);
                    refresh(doRefresh);
                }
            }
            Setup();
            Wave(a => a(), a => a()); // 풀과 목록이 찰 때까지 같은 웨이브를 먼저 돌린다

            Setup();
            int inStep = 0, inRefresh = 0, hits = 0, deaths = 0, shots = 0, held = 0;
            System.Action<BattleEvent> tally = e =>
            {
                if (e.Type == BattleEventType.EnemyHeld) held++;
                if (e.Type == BattleEventType.EnemyHit) hits++;
                if (e.Type == BattleEventType.EnemyDied) deaths++;
                if (e.Type == BattleEventType.TowerFired) shots++;
            };
            _runner.OnBattleEvent += tally;
            Wave(a => inStep += Allocations(a), a => inRefresh += Allocations(a));
            _runner.OnBattleEvent -= tally;
            Assert.That(deaths, Is.GreaterThan(10));
            Assert.That(held, Is.GreaterThan(0), "병사가 적을 붙잡았다");

            // 같은 전투를 화면 없이 돌리면 전투 규칙이 스스로 잡는 양만 남는다.
            _views.enabled = false;
            _views.Disconnect();
            Setup();
            int rulesOnly = 0;
            Wave(a => rulesOnly += Allocations(a), a => { });
            TestContext.WriteLine($"25초 동안 맞음 {hits}, 죽음 {deaths}, 발사 {shots}. 메모리 할당 횟수: 화면 {inRefresh}, 계산과 알림 {inStep}, 규칙만 {rulesOnly}");
            Assert.That(Allocations(() => new object()), Is.GreaterThan(0), "재는 방법이 맞는지 확인");
            Assert.That(inRefresh, Is.Zero);
            Assert.That(inStep, Is.EqualTo(rulesOnly), "알림을 듣는 화면 쪽이 메모리를 잡으면 안 된다");
        }

        internal static int Allocations(System.Action action)
        {
            UnityEngine.Profiling.Recorder recorder = UnityEngine.Profiling.Recorder.Get("GC.Alloc");
            recorder.FilterToCurrentThread();
            recorder.enabled = false;
            recorder.enabled = true;
            action();
            recorder.enabled = false;
            int count = recorder.sampleBlockCount;
            recorder.CollectFromAllThreads();
            return count;
        }

        static Animator Awaken(EnemyView view)
        {
            var animator = view.GetComponentInChildren<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // 편집 모드에서는 화면에 그려지지 않아 멈춰 있다
            animator.speed = 1f;
            return animator;
        }
    }
}
