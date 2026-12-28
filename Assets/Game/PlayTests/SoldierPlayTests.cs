#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MiniKingdom.Game.PlayTests
{
    /// <summary>훈련소 병사를 실제로 재생한다: 나와서 걷기, 서기, 치기, 쓰러져 사라짐, 다시 나옴, 붙잡힌 적의 공격, 체력 막대, 다시 쓰는 화면.</summary>
    public class SoldierPlayTests : TouchPlayTests
    {
        BattleViews _views;

        // soldierDamage가 크면 붙잡힌 적의 한 방에 병사가 쓰러진다.
        BattleConfig Config(int minions, float soldierDamage, float hp = 100000f) =>
            new BattleConfig(MeadowVillage.Map,
                new[] { new WaveDef(new SpawnGroup(EnemyKind.Minion, minions, 0.6f, 0f)), new WaveDef(new SpawnGroup(EnemyKind.Minion, 1, 1f, 0f)) },
                new Dictionary<EnemyKind, EnemyDef>
                {
                    { EnemyKind.Minion, new EnemyDef(EnemyKind.Minion, hp, 1.1f, 4, 1, heroDamage: 1f, heroInterval: 1f, soldierDamage: soldierDamage, soldierInterval: 0.5f) },
                }, 5000, 999);

        Tower Begin(int minions, float soldierDamage)
        {
            _views = Object.FindAnyObjectByType<BattleViews>();
            _runner.Begin(Config(minions, soldierDamage));
            Assert.That(_runner.Battle.TryPlace(TowerKind.Barracks, Spot, out Tower barracks), Is.True, "훈련소를 짓는다");
            return barracks;
        }

        IEnumerator Until(Func<bool> done, float seconds = 20f)
        {
            float waited = 0f;
            while (!done())
            {
                waited += Time.unscaledDeltaTime;
                Assert.That(waited, Is.LessThan(seconds), "시간 안에 조건이 이루어지지 않았다");
                yield return null;
            }
        }

        SoldierView ViewOf(Soldier soldier) => _views.SoldiersOf(soldier.TowerId).First(v => v.SoldierId == soldier.Id);

        static Vector3 Ground(Vec2 p) => new Vector3(p.X, 0f, p.Y);

        [UnityTest, Timeout(120000)]
        public IEnumerator SoldierView_follows_battle_state()
        {
            _flow.StartBattle();
            Tower barracks = Begin(minions: 1, soldierDamage: 1000f);
            yield return null;
            IReadOnlyList<SoldierView> views = _views.SoldiersOf(barracks.Id);
            Assert.That(views.Count, Is.EqualTo(SoldierCatalog.Count), "세 병사가 보인다");
            Assert.That(views.Select(v => v.SoldierId).Distinct().Count(), Is.EqualTo(3));
            foreach (SoldierView view in views)
            {
                Assert.That(view.BodyShown && view.Tier == Tier.Base, Is.True);
                Assert.That(Vector3.Distance(view.transform.position, Ground(barracks.Position)), Is.LessThan(0.6f), "탑에서 나온다");
            }
            yield return null;
            Assert.That(views.All(v => v.Pose == SoldierPose.Walk), Is.True, "집합 장소로 걷는다");
            var animator = views[0].GetComponentInChildren<Animator>();
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Move") || animator.GetNextAnimatorStateInfo(0).IsName("Move"), Is.True);

            Time.timeScale = 3f;
            yield return Until(() => _runner.Battle.Soldiers.All(s => s.State == SoldierState.Standing));
            yield return null;
            Assert.That(views.All(v => v.Pose == SoldierPose.Idle), Is.True, "다 걸으면 선다");
            foreach (Soldier s in _runner.Battle.SoldiersOf(barracks.Id))
                Assert.That(Vector3.Distance(ViewOf(s).transform.position, Ground(s.Position)), Is.LessThan(0.35f), "설 곳에 선다(자리 1, 2는 옆으로 0.3 비켜 선다)");

            // 붙잡은 적을 친다. 적의 한 방에 쓰러지고 조금 뒤 사라진다.
            _runner.Battle.StartNextWave();
            yield return Until(() => views.Any(v => v.Pose == SoldierPose.Attack), 30f);
            yield return Until(() => _runner.Battle.Soldiers.Any(s => s.State == SoldierState.Dead), 30f);
            Soldier fallen = _runner.Battle.Soldiers.First(s => s.State == SoldierState.Dead);
            SoldierView body = ViewOf(fallen);
            yield return null;
            Assert.That(body.Pose, Is.EqualTo(SoldierPose.Dying), "쓰러지는 동작");
            yield return Until(() => !body.BodyShown);
            Assert.That(body.Pose, Is.EqualTo(SoldierPose.Gone), "쓰러진 뒤 사라진다");

            // 탑에서 다시 나와 걷는다.
            yield return Until(() => fallen.State != SoldierState.Dead, 30f);
            yield return null;
            Assert.That(body.BodyShown, Is.True, "다시 나온다");
            Assert.That(ViewOf(fallen), Is.SameAs(body), "같은 병사의 화면이다");
            Assert.That(body.Pose, Is.EqualTo(SoldierPose.Walk));

            _runner.Restart();
            yield return null;
            Assert.That(_views.SoldiersOf(barracks.Id), Is.Empty, "다시 시작하면 병사도 사라진다");
            Assert.That(views.Count == 0 || views.All(v => !v.gameObject.activeSelf), Is.True);
            LogAssert.NoUnexpectedReceived();
        }

        // 병사에게 붙잡힌 적은 영웅에게 막힌 적처럼 멈춰 서서 병사를 친다.
        [UnityTest, Timeout(120000)]
        public IEnumerator Held_enemy_plays_attack_against_soldier()
        {
            _flow.StartBattle();
            Begin(minions: 1, soldierDamage: 1f);
            Time.timeScale = 3f;
            yield return Until(() => _runner.Battle.Soldiers.All(s => s.State == SoldierState.Standing));
            _runner.Battle.StartNextWave();
            yield return Until(() => _runner.Battle.Enemies.Any(e => e.SoldierHolder != 0), 30f);
            yield return null;
            yield return null;
            Enemy held = _runner.Battle.Enemies.First(e => e.SoldierHolder != 0);
            Assert.That(held.Blocked, Is.False, "영웅이 아니라 병사가 붙잡았다");
            Assert.That(_views.TryGetEnemy(held.Id, out EnemyView enemy), Is.True);
            Assert.That(enemy.Fighting, Is.True, "멈춰 서서 병사를 친다");
            var animator = enemy.GetComponentInChildren<Animator>();
            yield return Until(() => animator.GetCurrentAnimatorStateInfo(0).IsName("Attack") || animator.GetNextAnimatorStateInfo(0).IsName("Attack"));
            LogAssert.NoUnexpectedReceived();
        }

        // 병사의 막대는 다쳤을 때만 보이고, 영웅의 막대보다 작고 금빛 테두리가 없다.
        [UnityTest, Timeout(120000)]
        public IEnumerator Soldier_hp_bar_is_smaller_than_hero_bar()
        {
            _flow.StartBattle();
            Begin(minions: 1, soldierDamage: 5f);
            MapPath path = MeadowVillage.Map.Path;
            Assert.That(_runner.Battle.TryHireHero(HeroKind.Knight, path.PointAt(path.Length - 2f)), Is.EqualTo(HeroResult.Ok));
            Time.timeScale = 3f;
            yield return Until(() => _runner.Battle.Soldiers.All(s => s.State == SoldierState.Standing));
            var bars = Object.FindAnyObjectByType<HealthBars>();
            yield return null;
            Assert.That(Enumerable.Range(0, bars.Count).Count(i => bars.KindOf(i) == HealthBars.BarKind.Soldier), Is.Zero, "다치지 않은 병사는 막대가 없다");

            _runner.Battle.StartNextWave();
            yield return Until(() => _runner.Battle.Soldiers.Any(s => s.State != SoldierState.Dead && s.Hp < s.MaxHp), 30f);
            Time.timeScale = 0f;
            yield return null;
            int soldier = Enumerable.Range(0, bars.Count).First(i => bars.KindOf(i) == HealthBars.BarKind.Soldier);
            int hero = Enumerable.Range(0, bars.Count).Single(i => bars.KindOf(i) == HealthBars.BarKind.Hero);
            Assert.That(bars.SizeOf(soldier).x, Is.LessThan(bars.SizeOf(hero).x * 0.8f), "영웅 막대보다 짧다");
            Assert.That(bars.SizeOf(soldier).y, Is.LessThan(bars.SizeOf(hero).y), "영웅 막대보다 얇다");
            Assert.That(bars.EdgeOf(soldier), Is.Not.EqualTo(bars.EdgeOf(hero)), "금빛 테두리가 없다");
            Time.timeScale = 1f;
            LogAssert.NoUnexpectedReceived();
        }

        // 판을 다시 시작하거나 이어 하면 같은 병사 화면을 다시 쓴다. 지난 판의 쓰러짐, 사라짐, 번쩍임, 동작이 남지 않는다(v0.3 영웅의 실수).
        // 이어 할 때는 병사가 나오는 알림이 없으므로 전투 상태만으로 세운다.
        [UnityTest, Timeout(120000)]
        public IEnumerator Reused_soldier_view_starts_clean()
        {
            _flow.StartBattle();
            Tower barracks = Begin(minions: 3, soldierDamage: 1000f);
            Time.timeScale = 3f;
            yield return Until(() => _runner.Battle.Soldiers.All(s => s.State == SoldierState.Standing));
            _runner.Battle.StartNextWave();
            yield return Until(() => _views.SoldiersOf(barracks.Id).Any(v => v.Pose == SoldierPose.Gone), 30f);
            // 첫 판에 실제로 쓴 세 화면만 모은다. 미리 만들어 둔 화면까지 넣으면 다시 쓰는지 알 수 없다.
            var used = new HashSet<SoldierView>(_views.SoldiersOf(barracks.Id));
            Assert.That(used.Count, Is.EqualTo(SoldierCatalog.Count));
            Time.timeScale = 1f;

            _runner.Restart();
            yield return null;
            Assert.That(_runner.Battle.TryPlace(TowerKind.Barracks, Spot, out Tower again), Is.True);
            // 새로 나온 병사는 문 앞에서 작게 튀어 오른다. 다 나온 뒤에 크기를 본다(아직 걸어가는 중이다).
            yield return new WaitForSeconds(0.35f);
            IReadOnlyList<SoldierView> views = _views.SoldiersOf(again.Id);
            Assert.That(views.Count, Is.EqualTo(3));
            Assert.That(views.All(used.Contains), Is.True, "같은 화면을 다시 쓴다");
            foreach (SoldierView view in views) AssertClean(view, SoldierPose.Walk);

            // 한 명이 쓰러진 채로 저장한 판을 이어 한다. 쓰러진 병사는 쓰러지는 동작 없이 사라진 채로, 나머지는 서 있다.
            // 저장은 웨이브 사이에서만 된다. 약한 적 하나의 첫 웨이브를 규칙만으로 끝낸 뒤 저장한다.
            BattleConfig config = Config(minions: 1, soldierDamage: 0f, hp: 1f);
            var saved = new Battle(config);
            Assert.That(saved.TryPlace(TowerKind.Barracks, Spot, out _), Is.True);
            saved.StartNextWave();
            for (int i = 0; i < 20000 && saved.State != BattleState.Intermission; i++) saved.Tick(BattleClock.Step);
            BattleSave save = saved.Snapshot(MeadowVillage.Id);
            Assert.That(save, Is.Not.Null, "첫 웨이브 뒤에 저장한다: " + saved.State);
            SavedSoldier dead = save.Barracks[0].Soldiers.First(s => s.Slot == 1);
            dead.State = SoldierState.Dead;
            dead.Hp = 0f;
            dead.RespawnLeft = 5f;

            _runner.Restart();
            yield return null;
            Assert.That(_runner.Resume(config, save), Is.True);
            yield return null;
            Tower resumed = _runner.Battle.Towers.Single(t => t.Kind == TowerKind.Barracks);
            views = _views.SoldiersOf(resumed.Id);
            Assert.That(views.Count, Is.EqualTo(3), "알림 없이도 전투 상태에서 병사를 세운다");
            foreach (Soldier s in _runner.Battle.SoldiersOf(resumed.Id))
            {
                SoldierView view = ViewOf(s);
                if (s.State == SoldierState.Dead)
                {
                    Assert.That(view.Pose, Is.EqualTo(SoldierPose.Gone), "쓰러진 병사는 사라진 채다");
                    Assert.That(view.BodyShown, Is.False);
                }
                else AssertClean(view, SoldierPose.Idle);
            }
            LogAssert.NoUnexpectedReceived();
        }

        static void AssertClean(SoldierView view, SoldierPose pose)
        {
            Assert.That(view.BodyShown, Is.True, "몸이 보인다");
            Assert.That(view.Pose, Is.EqualTo(pose));
            Assert.That(view.Flashing, Is.False, "지난 판의 번쩍임이 없다");
            Transform model = view.transform.Find("Model");
            Assert.That(model.localScale.x, Is.EqualTo(view.ModelScale).Within(1e-3f), "쓰러질 때 줄인 크기가 남지 않는다");
            var animator = view.GetComponentInChildren<Animator>();
            string state = pose == SoldierPose.Walk ? "Move" : "Idle";
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName(state) || animator.GetNextAnimatorStateInfo(0).IsName(state), Is.True, "동작을 새로 튼다: " + state);
        }
    }
}
#endif
