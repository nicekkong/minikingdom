#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MiniKingdom.Game.PlayTests
{
    /// <summary>훈련소 메뉴의 '집합 장소' 버튼과 판 누르기를 손가락으로 해 본다. 원 안의 길, 원 밖, 길 밖, 다시 누르기, 멈춤, 뒤로 가기, 영웅이 먼저.</summary>
    public class RallyPlayTests : TouchPlayTests
    {
        RallyController _rally;
        HeroController _heroes;
        BattleViews _views;
        Tower _barracks;

        Hud Hud => Object.FindAnyObjectByType<Hud>();

        static RangeRing Ring(string name) => Object.FindObjectsByType<RangeRing>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(r => r.name == name);

        static Vector2 OnScreen(Vec2 world) => Camera.main.WorldToScreenPoint(new Vector3(world.X, 0f, world.Y));

        static Vector2 TowerOnScreen(Tower tower) => Camera.main.WorldToScreenPoint(new Vector3(tower.Position.X, 0.8f, tower.Position.Y));

        // 그 점을 누르면 HUD나 메뉴가 아니라 판이 받는지
        static bool OverBoard(Vector2 point)
        {
            var hits = new List<RaycastResult>();
            EventSystem events = EventSystem.current;
            events.RaycastAll(new PointerEventData(events) { position = point }, hits);
            return hits.Count > 0 && hits[0].gameObject.name == "Board Tap";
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

        int CountDenials(Action act)
        {
            int count = 0;
            void Count() => count++;
            Hud.Denied += Count;
            try { act(); }
            finally { Hud.Denied -= Count; }
            return count;
        }

        IEnumerator CountDenials(IEnumerator act, Action<int> result)
        {
            int count = 0;
            void Count() => count++;
            Hud.Denied += Count;
            yield return act;
            Hud.Denied -= Count;
            result(count);
        }

        // 시작 화면을 지나 훈련소 하나를 지은 판. 적은 약하고 느리다.
        IEnumerator Fight()
        {
            _flow.StartBattle();
            yield return Wait(AfterFade);
            var defs = new Dictionary<EnemyKind, EnemyDef>
            {
                { EnemyKind.Minion, new EnemyDef(EnemyKind.Minion, 100000f, 1.1f, 4, 1, heroDamage: 1f, heroInterval: 1f, soldierDamage: 1f, soldierInterval: 1f) },
            };
            var waves = new[] { new WaveDef(new SpawnGroup(EnemyKind.Minion, 1, 1f, 0f)), new WaveDef(new SpawnGroup(EnemyKind.Minion, 1, 1f, 0f)) };
            _runner.Begin(new BattleConfig(MeadowVillage.Map, waves, defs, 5000, 999));
            _rally = Object.FindAnyObjectByType<RallyController>();
            _heroes = Object.FindAnyObjectByType<HeroController>();
            _views = Object.FindAnyObjectByType<BattleViews>();
            Assert.That(_runner.Battle.TryPlace(TowerKind.Barracks, Spot, out _barracks), Is.True);
            yield return null;
        }

        // 훈련소를 눌러 메뉴를 열고 집합 장소 버튼을 누른다. 영웅이 훈련소 앞에 서 있으면 훈련소를 누른 것도 영웅이 받으므로 메뉴를 바로 연다.
        IEnumerator Aim(bool openDirectly = false)
        {
            if (_menu.Tower != _barracks && openDirectly)
            {
                _menu.Open(_barracks);
                yield return Wait(AfterGuard);
            }
            if (_menu.Tower != _barracks)
            {
                yield return Tap(TowerOnScreen(_barracks));
                Assert.That(_menu.Tower, Is.SameAs(_barracks), "훈련소를 누르면 메뉴가 열린다");
                yield return Wait(AfterGuard);
            }
            yield return Tap(Centre("Rally Button"));
            Assert.That(_rally.Active, Is.True, "집합 장소 버튼을 누르면 고르기를 기다린다");
            yield return null;
        }

        // 길 위의 점 가운데 조건에 맞는 곳. 고르는 동안에는 메뉴 판이 숨으므로 원 안의 길 어디든 고를 수 있다(R9).
        Vec2 PathPoint(Func<Vec2, bool> wanted)
        {
            MapPath path = _runner.Map.Path;
            for (float d = 0f; d <= path.Length; d += 0.1f)
            {
                Vec2 p = path.PointAt(d);
                if (wanted(p)) return p;
            }
            Assert.Fail("알맞은 길 위의 점이 없다");
            return default;
        }

        float FromTower(Vec2 p) => Vec2.Distance(p, _barracks.Position);

        Vec2 InsideRing() => PathPoint(p => FromTower(p) < SoldierCatalog.RallyRange - 0.4f && Vec2.Distance(p, _runner.Battle.RallyOf(_barracks.Id)) > 1f);

        Vec2 OutsideRing() => PathPoint(p => FromTower(p) > SoldierCatalog.RallyRange + 0.6f && FromTower(p) < SoldierCatalog.RallyRange + 3f);

        // 원 안이지만 길이 아닌 풀밭
        Vec2 OffPathInRing()
        {
            Vec2 at = _barracks.Position;
            for (float y = -2f; y <= 2f; y += 0.2f)
            for (float x = -2f; x <= 2f; x += 0.2f)
            {
                var p = new Vec2(at.X + x, at.Y + y);
                if (FromTower(p) < 1.0f || FromTower(p) > SoldierCatalog.RallyRange - 0.4f) continue;
                if (_runner.Map.Path.DistanceTo(p) < _runner.Map.PathHalfWidth + 0.4f) continue;
                if (_runner.Battle.Towers.Any(t => Vec2.Distance(t.Position, p) < 1.2f)) continue;
                if (OverBoard(OnScreen(p))) return p;
            }
            Assert.Fail("원 안의 풀밭이 없다");
            return default;
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Rally_tap_inside_ring_moves_soldiers()
        {
            yield return Fight();
            Time.timeScale = 4f;
            yield return Until(() => _runner.Battle.SoldiersOf(_barracks.Id).All(s => s.State == SoldierState.Standing));
            Time.timeScale = 1f;
            Vec2 before = _runner.Battle.RallyOf(_barracks.Id);
            yield return Aim();
            RangeRing ring = Ring("Rally Range"), point = Ring("Rally Point");
            Assert.That(ring.Visible && point.Visible, Is.True, "집합 범위 원과 지금의 집합 장소가 보인다");
            Assert.That(Vector3.Distance(ring.transform.position, new Vector3(_barracks.Position.X, ring.transform.position.y, _barracks.Position.Y)), Is.LessThan(0.01f), "원은 탑 둘레");
            Assert.That(Vector3.Distance(point.transform.position, new Vector3(before.X, point.transform.position.y, before.Y)), Is.LessThan(0.01f));
            Assert.That(Named("Tower Menu").activeSelf, Is.False, "메뉴 판은 숨어 원을 가리지 않는다");
            GameObject stop = Named("Rally Stop");
            Assert.That(stop.activeInHierarchy, Is.True, "안내와 그만두기 버튼이 뜬다");
            Assert.That(stop.transform.Find("Label").GetComponent<TMP_Text>().text, Is.EqualTo(Strings.TapPathInRing));
            Assert.That(stop.transform.Find("Value").GetComponent<TMP_Text>().text, Is.EqualTo(Strings.StopRally));
            Assert.That(stop.transform.Find("Aiming").gameObject.activeSelf, Is.True, "금빛 테");

            Vec2 target = InsideRing();
            yield return Tap(OnScreen(target));
            Vec2 rally = _runner.Battle.RallyOf(_barracks.Id);
            Assert.That(Vec2.Distance(rally, target), Is.LessThan(0.3f), "누른 길이 집합 장소가 된다");
            Assert.That(_runner.Battle.SoldiersOf(_barracks.Id).All(s => s.State == SoldierState.Walking), Is.True, "병사가 걸어간다");
            Assert.That(_rally.Active, Is.False);
            Assert.That(_menu.IsOpen, Is.False, "옮기면 메뉴가 닫힌다");
            yield return null;
            Assert.That(ring.Visible || point.Visible, Is.False);
            Time.timeScale = 4f;
            yield return Until(() => _runner.Battle.SoldiersOf(_barracks.Id).All(s => s.State == SoldierState.Standing));
            Time.timeScale = 1f;
            yield return null;
            foreach (SoldierView view in _views.SoldiersOf(_barracks.Id))
                Assert.That(Vector2.Distance(new Vector2(view.transform.position.x, view.transform.position.z), new Vector2(rally.X, rally.Y)), Is.LessThan(0.8f), "새 집합 장소 둘레에 선다");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Rally_tap_outside_ring_is_refused_and_keeps_waiting()
        {
            yield return Fight();
            Vec2 before = _runner.Battle.RallyOf(_barracks.Id);
            yield return Aim();
            int denied = 0;
            yield return CountDenials(Tap(OnScreen(OutsideRing())), n => denied = n);
            Assert.That(denied, Is.EqualTo(1), "원 밖의 길은 거절 소리");
            Assert.That(_rally.Active && _menu.Tower == _barracks, Is.True, "계속 기다린다");
            yield return CountDenials(Tap(OnScreen(OffPathInRing())), n => denied = n);
            Assert.That(denied, Is.EqualTo(1), "길이 아닌 곳도 거절 소리");
            Assert.That(_rally.Active, Is.True, "계속 기다린다");
            Assert.That(Vec2.Distance(_runner.Battle.RallyOf(_barracks.Id), before), Is.LessThan(0.001f), "집합 장소는 그대로");

            // 고르는 동안 다른 타워(원 밖, 메뉴 판에 가리지 않는 곳)를 눌러도 그 메뉴로 바꾸지 않는다.
            Assert.That(_runner.Battle.TryPlace(TowerKind.Archer, new Vec2(-7.3f, 0.2f), out Tower archer), Is.True);
            Assert.That(OverBoard(TowerOnScreen(archer)), Is.True, "판이 받는 곳");
            yield return CountDenials(Tap(TowerOnScreen(archer)), n => denied = n);
            Assert.That(denied, Is.EqualTo(1), "원 밖이라 거절 소리");
            Assert.That(_menu.Tower, Is.SameAs(_barracks));
            Assert.That(_rally.Active, Is.True);

            yield return Tap(OnScreen(InsideRing()));
            Assert.That(_rally.Active, Is.False, "원 안의 길을 누르면 끝난다");
            LogAssert.NoUnexpectedReceived();
        }

        static GameObject Named(string name) =>
            Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(r => r.name == name).gameObject;

        // 그만두기 버튼을 누르면 고르기만 그만두고 메뉴 판이 다시 나온다.
        [UnityTest, Timeout(60000)]
        public IEnumerator Stop_button_cancels_and_brings_the_menu_back()
        {
            yield return Fight();
            Vec2 before = _runner.Battle.RallyOf(_barracks.Id);
            yield return Aim();
            yield return Tap(Centre("Rally Stop"));
            Assert.That(_rally.Active, Is.False, "그만두기 버튼을 누르면 그만둔다");
            Assert.That(_menu.Tower, Is.SameAs(_barracks), "메뉴는 그대로");
            yield return null;
            Assert.That(Ring("Rally Range").Visible, Is.False);
            Assert.That(Named("Rally Stop").activeSelf, Is.False);
            Assert.That(Named("Tower Menu").activeSelf, Is.True, "메뉴 판이 돌아온다");
            Assert.That(Vec2.Distance(_runner.Battle.RallyOf(_barracks.Id), before), Is.LessThan(0.001f));

            // 그만둔 뒤 판을 누르면 보통 누름이다(빈 곳은 메뉴를 닫는다).
            yield return Tap(OnScreen(InsideRing()));
            Assert.That(_menu.IsOpen, Is.False);
            Assert.That(Vec2.Distance(_runner.Battle.RallyOf(_barracks.Id), before), Is.LessThan(0.001f), "고르지 않을 때는 옮기지 않는다");
            LogAssert.NoUnexpectedReceived();
        }

        // R9: 예전에 메뉴 판이 가리던 원 안의 길도 이제 누를 수 있다. 고르는 동안 원 안의 길은 모두 판이 받는다.
        [UnityTest, Timeout(60000)]
        public IEnumerator Path_once_under_the_menu_is_accepted()
        {
            yield return Fight();
            yield return Wait(AfterGuard);
            yield return Tap(TowerOnScreen(_barracks));
            Assert.That(_menu.Tower, Is.SameAs(_barracks));
            yield return Wait(AfterGuard);
            var panel = (RectTransform)Named("Tower Menu").transform;
            var corners = new Vector3[4];
            panel.GetWorldCorners(corners); // 화면 겹침 캔버스라 월드 모서리가 곧 화면 픽셀이다
            Rect under = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            Vec2 covered = PathPoint(p => FromTower(p) < SoldierCatalog.RallyRange - 0.4f && under.Contains(OnScreen(p)));
            Assert.That(OverBoard(OnScreen(covered)), Is.False, "메뉴 판이 열려 있으면 그 아래 길은 판이 받지 못한다");

            yield return Aim(); // 메뉴가 열려 있으므로 집합 장소 버튼만 누른다
            MapPath path = _runner.Map.Path;
            int inRing = 0;
            for (float d = 0f; d <= path.Length; d += 0.1f)
            {
                Vec2 p = path.PointAt(d);
                if (FromTower(p) >= SoldierCatalog.RallyRange - 0.2f) continue;
                inRing++;
                Assert.That(OverBoard(OnScreen(p)), Is.True, $"{p.X:0.00}, {p.Y:0.00}: 원 안의 길을 판이 받는다");
            }
            Assert.That(inRing, Is.GreaterThan(10));
            yield return Tap(OnScreen(covered));
            Assert.That(Vec2.Distance(_runner.Battle.RallyOf(_barracks.Id), covered), Is.LessThan(0.3f), "예전에 가려진 길이 집합 장소가 된다");
            Assert.That(_rally.Active, Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        // Review Focus 4: 고르는 중에 그 훈련소가 팔리거나, 멈추거나, 판이 끝나면 고르기가 풀린다. 멈춘 동안의 버튼은 거절한다(R3).
        [UnityTest, Timeout(60000)]
        public IEnumerator Rally_aim_ends_when_barracks_is_gone_or_paused()
        {
            yield return Fight();
            yield return Aim();
            _runner.Paused = true;
            yield return null;
            Assert.That(_rally.Active, Is.False, "멈추면 풀린다");
            Assert.That(Ring("Rally Range").Visible, Is.False);
            Assert.That(CountDenials(() => _rally.Press(_barracks)), Is.EqualTo(1), "멈춘 동안의 집합 장소 버튼은 거절한다");
            Assert.That(_rally.Active, Is.False);
            Vec2 before = _runner.Battle.RallyOf(_barracks.Id);
            Assert.That(_rally.TapBoard(OnScreen(InsideRing())), Is.False);
            Assert.That(Vec2.Distance(_runner.Battle.RallyOf(_barracks.Id), before), Is.LessThan(0.001f), "멈춘 동안 옮기지 않는다");
            _runner.Paused = false;
            yield return Wait(AfterFade);

            yield return Aim();
            Assert.That(_runner.Battle.TrySell(_barracks.Id, out _), Is.True);
            yield return null;
            Assert.That(_rally.Active, Is.False, "팔리면 풀린다");
            Assert.That(Ring("Rally Range").Visible || Ring("Rally Point").Visible, Is.False);

            Assert.That(_runner.Battle.TryPlace(TowerKind.Barracks, Spot, out _barracks), Is.True);
            yield return Wait(AfterGuard);
            yield return Aim();
            _runner.Battle.StartNextWave();
            // 병사가 적을 붙잡아 새지 않으므로 적을 쓰러뜨려 이긴다.
            for (int i = 0; i < 100000 && !_runner.Finished; i++)
            {
                foreach (Enemy enemy in _runner.Battle.Enemies.ToArray()) _runner.Battle.Damage(enemy, 1e9f);
                _runner.Step(0.1f);
                if (_runner.Battle.State == BattleState.Intermission) _runner.Battle.StartNextWave();
            }
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Won));
            yield return null;
            Assert.That(_rally.Active, Is.False, "판이 끝나면 풀린다");
            Assert.That(Ring("Rally Range").Visible, Is.False);

            _flow.PlayAgain();
            yield return Wait(AfterFade);
            Assert.That(_runner.Battle.TryPlace(TowerKind.Barracks, Spot, out _barracks), Is.True);
            yield return Aim();
            _runner.Restart();
            yield return null;
            Assert.That(_rally.Active, Is.False, "판이 바뀌면 풀린다");
            LogAssert.NoUnexpectedReceived();
        }

        // 뒤로 가기는 집합 장소 고르기를 먼저 그만두고, 그다음 메뉴를 닫고, 그다음에 멈춘다.
        [UnityTest, Timeout(60000)]
        public IEnumerator Back_closes_rally_aim_before_pausing()
        {
            yield return Fight();
            yield return Aim();
            _flow.Back();
            Assert.That(_rally.Active, Is.False);
            Assert.That(_menu.Tower, Is.SameAs(_barracks), "고르기만 그만둔다");
            Assert.That(_runner.Paused, Is.False);
            _flow.Back();
            Assert.That(_menu.IsOpen, Is.False);
            Assert.That(_runner.Paused, Is.False);
            _flow.Back();
            Assert.That(_runner.Paused, Is.True, "기다리는 것이 없으면 멈춘다");
            LogAssert.NoUnexpectedReceived();
        }

        // 병사와 함께 선 영웅을 누르면 영웅을 고른다. 훈련소 메뉴도, 집합 장소 고르기도 영웅보다 뒤다.
        [UnityTest, Timeout(60000)]
        public IEnumerator Hero_tap_beats_soldier_and_tower_menu()
        {
            yield return Fight();
            Battle battle = _runner.Battle;
            Vec2 rally = battle.RallyOf(_barracks.Id);
            Assert.That(battle.TryHireHero(HeroKind.Knight, rally), Is.EqualTo(HeroResult.Ok), "병사가 설 자리에 영웅을 세운다");
            Time.timeScale = 4f;
            yield return Until(() => battle.SoldiersOf(_barracks.Id).All(s => s.State == SoldierState.Standing) && battle.Hero.State == HeroState.Standing);
            Time.timeScale = 1f;
            yield return null;
            HeroView hero = _views.Hero;
            Vector2 at = Camera.main.WorldToScreenPoint(hero.transform.position + Vector3.up * (hero.Height * 0.5f));
            Assert.That(_views.SoldiersOf(_barracks.Id).Min(v => Vector2.Distance(Camera.main.WorldToScreenPoint(v.transform.position), at)),
                Is.LessThan(UiButton.MinTouch / 1080f * Camera.main.pixelHeight), "영웅을 누른 곳에 병사도 있다");

            yield return Tap(at);
            Assert.That(_heroes.Mode, Is.EqualTo(HeroMode.Selected), "영웅이 먼저다");
            Assert.That(_menu.IsOpen, Is.False);
            _heroes.Dismiss();
            yield return Wait(AfterGuard);

            // 집합 장소를 고르는 동안에도 영웅을 누르면 영웅을 고르고, 고르기는 풀리며 집합 장소는 그대로다.
            yield return Aim(openDirectly: true);
            yield return Tap(at);
            Assert.That(_heroes.Mode, Is.EqualTo(HeroMode.Selected), "고르는 중에도 영웅이 먼저다");
            Assert.That(_rally.Active, Is.False);
            Assert.That(_menu.IsOpen, Is.False);
            Assert.That(Vec2.Distance(battle.RallyOf(_barracks.Id), rally), Is.LessThan(0.001f));
            _heroes.Dismiss();

            // 영웅 버튼을 누르면 메뉴와 고르기가 함께 닫힌다.
            yield return Wait(AfterGuard);
            yield return Aim(openDirectly: true);
            yield return Tap(Centre("Hero Button"));
            Assert.That(_rally.Active, Is.False);
            Assert.That(_menu.IsOpen, Is.False);
            Assert.That(Named("Rally Stop").activeSelf, Is.False, "그만두기 버튼은 영웅 조작과 함께 뜨지 않는다");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
#endif
