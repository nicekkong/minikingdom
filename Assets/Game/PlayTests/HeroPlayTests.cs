#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using MiniKingdom.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MiniKingdom.Game.PlayTests
{
    /// <summary>영웅을 실제로 재생한다: 부르기, 걷기, 쓰러져 묘비, 부활, 세 특수 공격과 유성의 효과와 소리.</summary>
    public class HeroPlayTests : TouchPlayTests
    {
        const float Near = 6f, Far = 12f; // 길을 따라 영웅을 세울 거리

        BattleViews _views;
        FxDirector _fx;
        SoundDirector _sound;

        static Vec2 OnPath(float distance) => MeadowVillage.Map.Path.PointAt(distance);

        // heroDamage가 크면 막힌 적의 한 방에 영웅이 쓰러진다.
        void Begin(int minions, float heroDamage)
        {
            _views = Object.FindAnyObjectByType<BattleViews>();
            _fx = Object.FindAnyObjectByType<FxDirector>();
            _sound = Object.FindAnyObjectByType<SoundDirector>();
            var defs = new Dictionary<EnemyKind, EnemyDef>
            {
                { EnemyKind.Minion, new EnemyDef(EnemyKind.Minion, 100000f, 1.1f, 4, 1, heroDamage: heroDamage, heroInterval: 0.5f, soldierDamage: heroDamage, soldierInterval: 0.5f) },
            };
            var waves = new[] { new WaveDef(new SpawnGroup(EnemyKind.Minion, minions, 0.6f, 0f)), new WaveDef(new SpawnGroup(EnemyKind.Minion, 1, 1f, 0f)) };
            _runner.Begin(new BattleConfig(MeadowVillage.Map, waves, defs, 5000, 999));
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

        [UnityTest, Timeout(120000)]
        public IEnumerator HeroView_follows_battle_state()
        {
            _flow.StartBattle();
            Begin(minions: 1, heroDamage: 1000f);
            yield return null;
            Assert.That(_views.Hero, Is.Null, "부르기 전에는 영웅이 없다");

            Assert.That(_runner.Battle.TryHireHero(HeroKind.Knight, OnPath(Near)), Is.EqualTo(HeroResult.Ok));
            yield return null;
            HeroView hero = _views.Hero;
            Assert.That(hero != null && hero.gameObject.activeInHierarchy, Is.True, "부르면 보인다");
            Assert.That(hero.Kind, Is.EqualTo(HeroKind.Knight));
            Assert.That(hero.BodyShown && !hero.GraveShown, Is.True);
            Vec2 at = _runner.Battle.Hero.Position;
            Assert.That(Vector3.Distance(hero.transform.position, new Vector3(at.X, 0f, at.Y)), Is.LessThan(0.05f));

            Assert.That(_runner.Battle.TryMoveHero(OnPath(Far)), Is.EqualTo(HeroResult.Ok));
            yield return null;
            yield return null;
            Assert.That(hero.Pose, Is.EqualTo(HeroPose.Walk), "걸으면 걷기 동작을 한다");
            var animator = hero.GetComponentInChildren<Animator>();
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Move") || animator.GetNextAnimatorStateInfo(0).IsName("Move"), Is.True);
            Time.timeScale = 3f;
            _runner.Speed = 2;
            yield return Until(() => _runner.Battle.Hero.State == HeroState.Standing);
            yield return null;
            Assert.That(hero.Pose, Is.EqualTo(HeroPose.Idle), "다 걸으면 선다");

            // 막힌 적의 한 방에 쓰러진다. 조금 뒤 몸이 사라지고 묘비가 선다.
            _runner.Battle.StartNextWave();
            yield return Until(() => _runner.Battle.Hero.State == HeroState.Dead);
            yield return null;
            Assert.That(hero.Pose, Is.EqualTo(HeroPose.Dying));
            yield return Until(() => hero.GraveShown);
            Assert.That(hero.BodyShown, Is.False, "묘비만 남는다");
            Vector3 grave = hero.transform.position;

            // 쓰러진 자리에서 다시 선다.
            yield return Until(() => _runner.Battle.Hero.State != HeroState.Dead, 30f);
            yield return null;
            Assert.That(hero.GraveShown, Is.False);
            Assert.That(hero.BodyShown, Is.True);
            Assert.That(hero.Pose, Is.EqualTo(HeroPose.Rising));
            Assert.That(Vector3.Distance(hero.transform.position, grave), Is.LessThan(0.01f));
            yield return Until(() => hero.Pose == HeroPose.Idle);

            _runner.Restart();
            yield return null;
            Assert.That(_views.Hero, Is.Null, "다시 시작하면 영웅도 사라진다");
            Assert.That(hero.gameObject.activeSelf, Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        // 다시 시작하거나 이어 해서 같은 영웅을 또 부르면 같은 화면을 다시 쓴다. 지난 판의 묘비와 동작이 남지 않는다.
        [UnityTest, Timeout(120000)]
        public IEnumerator Reused_hero_view_starts_clean()
        {
            _flow.StartBattle();
            Begin(minions: 1, heroDamage: 1000f);
            yield return null;
            Assert.That(_runner.Battle.TryHireHero(HeroKind.Knight, OnPath(Near)), Is.EqualTo(HeroResult.Ok));
            yield return null;
            HeroView hero = _views.Hero;
            Time.timeScale = 3f;
            _runner.Battle.StartNextWave();
            yield return Until(() => hero.GraveShown);
            Time.timeScale = 1f;

            _runner.Restart();
            yield return null;
            Assert.That(_runner.Battle.TryHireHero(HeroKind.Knight, OnPath(Near)), Is.EqualTo(HeroResult.Ok));
            yield return null;
            Assert.That(_views.Hero, Is.SameAs(hero), "같은 화면을 다시 쓴다");
            Assert.That(hero.GraveShown, Is.False, "지난 판의 묘비가 없다");
            Assert.That(hero.BodyShown, Is.True);
            Assert.That(hero.Pose, Is.EqualTo(HeroPose.Idle));

            // 걷는 중에 다시 시작하고, 걷는 채로 저장한 판을 이어 한다. 걷기 자세가 같아도 동작을 새로 튼다.
            Assert.That(_runner.Battle.TryMoveHero(OnPath(Far)), Is.EqualTo(HeroResult.Ok));
            yield return null;
            yield return null;
            Assert.That(hero.Pose, Is.EqualTo(HeroPose.Walk));
            var defs = new Dictionary<EnemyKind, EnemyDef> { { EnemyKind.Minion, new EnemyDef(EnemyKind.Minion, 1f, 1.1f, 4, 1, heroDamage: 1f, heroInterval: 0.5f, soldierDamage: 1f, soldierInterval: 0.5f) } };
            var waves = new[] { new WaveDef(new SpawnGroup(EnemyKind.Minion, 1, 1f, 0f)), new WaveDef(new SpawnGroup(EnemyKind.Minion, 1, 1f, 0f)) };
            var config = new BattleConfig(MeadowVillage.Map, waves, defs, 5000, 20);
            var saved = new Battle(config);
            Assert.That(saved.TryHireHero(HeroKind.Knight, OnPath(Near)), Is.EqualTo(HeroResult.Ok));
            saved.StartNextWave();
            for (int i = 0; i < 60 * 60 && saved.State == BattleState.Fighting; i++) saved.Tick(1f / 60f);
            Assert.That(saved.State, Is.EqualTo(BattleState.Intermission));
            Assert.That(saved.TryMoveHero(OnPath(Far)), Is.EqualTo(HeroResult.Ok));
            Assert.That(saved.Hero.State, Is.EqualTo(HeroState.Walking));

            _runner.Restart();
            yield return null;
            Assert.That(_runner.Resume(config, saved.Snapshot(MeadowVillage.Id)), Is.True);
            yield return null;
            Assert.That(_views.Hero, Is.SameAs(hero));
            Assert.That(hero.Pose, Is.EqualTo(HeroPose.Walk));
            var animator = hero.GetComponentInChildren<Animator>();
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Move") || animator.GetNextAnimatorStateInfo(0).IsName("Move"), Is.True, "걷는 동작");
            Assert.That(hero.GraveShown, Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        // 세 특수 공격과 유성 낙하마다 효과가 나고 그 소리가 한 번 난다.
        [UnityTest, Timeout(120000)]
        public IEnumerator Hero_specials_play_fx_and_sfx()
        {
            _flow.StartBattle();
            var cases = new[] { (HeroKind.Knight, Sfx.HeroTaunt), (HeroKind.Barbarian, Sfx.HeroWhirl), (HeroKind.Mage, Sfx.MeteorCall) };
            foreach ((HeroKind kind, Sfx sfx) in cases)
            {
                Begin(minions: 4, heroDamage: 1f);
                yield return null;
                yield return null;
                Assert.That(_runner.Battle.TryHireHero(kind, OnPath(Near)), Is.EqualTo(HeroResult.Ok), kind.ToString());
                yield return Wait(1.2f); // 부를 때의 효과와 소리가 사라진다
                int before = _fx.ParticleCount;
                Assert.That(_sound.Playing(sfx), Is.Zero);

                Vec2 target = kind == HeroKind.Mage ? OnPath(Near - 1.5f) : default;
                Assert.That(_runner.Battle.TrySpecial(target), Is.EqualTo(HeroResult.Ok), kind.ToString());
                yield return null;
                Assert.That(_fx.ParticleCount, Is.GreaterThan(before), kind + ": 효과가 난다");
                Assert.That(_sound.Playing(sfx), Is.EqualTo(1), kind + ": 소리가 한 번 난다");
                Assert.That(_views.Hero.Pose, Is.EqualTo(HeroPose.Special), kind.ToString());
                if (kind != HeroKind.Mage) continue;

                Assert.That(_fx.MeteorFalling, Is.True, "유성이 떨어진다");
                bool landed = false;
                void Look(BattleEvent e) => landed |= e.Type == BattleEventType.MeteorImpact;
                _runner.OnBattleEvent += Look;
                int falling = 0;
                for (float waited = 0f; !landed; waited += Time.unscaledDeltaTime)
                {
                    Assert.That(waited, Is.LessThan(5f), "유성이 떨어지지 않았다");
                    falling = _fx.ParticleCount; // 떨어지는 동안 흘리는 불똥
                    yield return null;
                }
                _runner.OnBattleEvent -= Look;
                Assert.That(_fx.MeteorFalling, Is.False);
                Assert.That(_fx.ParticleCount, Is.GreaterThan(falling + 10), "유성이 떨어진 자리에 효과가 난다");
                Assert.That(_sound.Playing(Sfx.MeteorImpact), Is.EqualTo(1));
            }
            LogAssert.NoUnexpectedReceived();
        }
        // ---- 영웅 조작 화면 ----

        HeroController Controller => Object.FindAnyObjectByType<HeroController>();
        Hud Hud => Object.FindAnyObjectByType<Hud>();

        static Vector2 OnScreen(Vec2 world) => Camera.main.WorldToScreenPoint(new Vector3(world.X, 0f, world.Y));

        Vector2 HeroOnScreen()
        {
            HeroView view = _views.Hero;
            return Camera.main.WorldToScreenPoint(view.transform.position + Vector3.up * (view.Height * 0.5f));
        }

        static Vector2 OnPathScreen(float distance) => OnScreen(OnPath(distance));

        // 그 점을 누르면 HUD가 아니라 판이 받는지
        static bool OverBoard(Vector2 point)
        {
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            var events = UnityEngine.EventSystems.EventSystem.current;
            events.RaycastAll(new UnityEngine.EventSystems.PointerEventData(events) { position = point }, hits);
            return hits.Count > 0 && hits[0].gameObject.name == "Board Tap";
        }

        // "부모/자식"처럼 쓰면 보이는 부모 아래에서 찾는다.
        static Transform Seek(string path)
        {
            int slash = path.IndexOf('/');
            GameObject top = GameObject.Find(slash < 0 ? path : path.Substring(0, slash));
            if (top == null || slash < 0) return top == null ? null : top.transform;
            return top.transform.Find(path.Substring(slash + 1));
        }

        static T Find<T>(string path) where T : Component => Seek(path).GetComponent<T>();

        /// <summary>그 이름(경로)의 것이 화면에 켜져 있는지.</summary>
        static bool Shown(string path)
        {
            Transform t = Seek(path);
            return t != null && t.gameObject.activeInHierarchy;
        }

        // 늘 길 밖인 풀밭(타워를 지을 수 있는 자리)
        static readonly Vec2 Grass = new Vec2(-3f, 1.7f);

        int CountDenials(System.Action act)
        {
            int count = 0;
            void Count() => count++;
            Hud.Denied += Count;
            try { act(); }
            finally { Hud.Denied -= Count; }
            return count;
        }

        IEnumerator Fight(int minions, float heroDamage, int gold = 5000)
        {
            _flow.StartBattle();
            yield return Wait(AfterFade);
            var defs = new Dictionary<EnemyKind, EnemyDef>
            {
                { EnemyKind.Minion, new EnemyDef(EnemyKind.Minion, 100000f, 1.1f, 4, 1, heroDamage: heroDamage, heroInterval: 0.5f, soldierDamage: heroDamage, soldierInterval: 0.5f) },
            };
            var waves = new[] { new WaveDef(new SpawnGroup(EnemyKind.Minion, minions, 0.6f, 0f)), new WaveDef(new SpawnGroup(EnemyKind.Minion, 1, 1f, 0f)) };
            _runner.Begin(new BattleConfig(MeadowVillage.Map, waves, defs, gold, 999));
            _views = Object.FindAnyObjectByType<BattleViews>();
            yield return null;
        }

        IEnumerator Hire(HeroKind kind, float distance = Near)
        {
            yield return Tap(Centre("Hero Button"));
            yield return Tap(Centre(kind + " Hero"));
            yield return Tap(OnPathScreen(distance));
            Assert.That(_runner.Battle.Hero?.Kind, Is.EqualTo(kind), "길을 누르면 영웅이 선다");
            yield return null;
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Hire_flow_places_hero_on_tapped_path()
        {
            yield return Fight(1, 1f, gold: MeadowVillage.CreateBattle().StartGold);
            int gold = _runner.Battle.Gold;
            Assert.That(Shown("Hero Cards"), Is.False, "처음에는 카드가 없다");
            yield return Tap(Centre("Hero Button"));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Choosing));
            Assert.That(Shown("Hero Cards"), Is.True, "깃발을 누르면 카드 3장이 뜬다");
            yield return Tap(Centre("Hero Button"));
            Assert.That(Shown("Hero Cards"), Is.False, "깃발을 다시 누르면 닫힌다");

            yield return Tap(Centre("Hero Button"));
            yield return Tap(Centre("Knight Hero"));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Placing));
            Assert.That(Controller.Picked, Is.EqualTo(HeroKind.Knight));
            Assert.That(Shown("Hero Note"), Is.True, "길을 누르라는 쪽지가 뜬다");
            int denied = 0;
            void Count() => denied++;
            Hud.Denied += Count;
            yield return Tap(OnScreen(Grass));
            Hud.Denied -= Count;
            Assert.That(denied, Is.EqualTo(1), "길이 아니면 거절 소리가 난다");
            Assert.That(_runner.Battle.HeroHired, Is.False);
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Placing), "다시 누르기를 기다린다");
            Assert.That(_menu.IsOpen, Is.False);

            yield return Tap(OnPathScreen(Near));
            Hero hero = _runner.Battle.Hero;
            Assert.That(hero, Is.Not.Null);
            Assert.That(hero.Kind, Is.EqualTo(HeroKind.Knight));
            Assert.That(Vec2.Distance(hero.Position, OnPath(Near)), Is.LessThan(0.3f), "누른 길에 선다");
            Assert.That(_runner.Battle.Gold, Is.EqualTo(gold - HeroCatalog.Cost(HeroKind.Knight)));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None));
            Assert.That(Shown("Hero Note"), Is.False);
            yield return null;
            Assert.That(Shown("Hero Face"), Is.True, "깃발이 얼굴로 바뀐다");
            Assert.That(Shown("Flag Face"), Is.False);
            Assert.That(Shown("Hero Special"), Is.True, "특수 공격 버튼이 생긴다");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Hire_without_gold_shakes_gold()
        {
            yield return Fight(1, 1f, gold: 150);
            yield return Tap(Centre("Hero Button"));
            int denied = 0;
            void Count() => denied++;
            Hud.Denied += Count;
            yield return Tap(Centre("Barbarian Hero"));
            Hud.Denied -= Count;
            Assert.That(denied, Is.EqualTo(1), "금화가 모자라면 금화를 흔든다");
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Choosing), "카드는 그대로 떠 있다");
            Assert.That(Find<UiButton>("Barbarian Hero").Dimmed, Is.True, "살 수 없는 카드는 흐리다");
            Assert.That(Find<RectTransform>("Barbarian Hero").Find("Price/Amount").GetComponent<TMP_Text>().color, Is.EqualTo(Hud.DeniedColor));
            Assert.That(_runner.Battle.HeroHired, Is.False);
            Assert.That(_runner.Battle.Gold, Is.EqualTo(150));
            LogAssert.NoUnexpectedReceived();
        }

        // 길 가까이 선 타워와 영웅이 겹친 곳을 누르면 영웅을 고른다. 고른 동안 다른 곳을 누르면 고르기만 풀고 메뉴는 열지 않는다.
        [UnityTest, Timeout(60000)]
        public IEnumerator Tap_on_hero_beats_tower_menu()
        {
            yield return Fight(1, 1f, 100000);
            Battle battle = _runner.Battle;
            yield return Hire(HeroKind.Knight);
            yield return Wait(AfterGuard);
            // 영웅을 누른 곳이 타워를 누른 곳이기도 하고, 타워 꼭대기는 영웅에서 먼 자리를 가까운 것부터 찾는다.
            Vec2 stand = battle.Hero.Position;
            Vector2 at = HeroOnScreen();
            var spots = new List<Vec2>();
            for (float y = -4.4f; y <= 4.4f; y += 0.1f)
            for (float x = -8f; x <= 8f; x += 0.1f)
            {
                var p = new Vec2(x, y);
                if (battle.CheckPlacement(TowerKind.Archer, p) == PlacementResult.Ok && Vec2.Distance(p, stand) < 3f) spots.Add(p);
            }
            spots.Sort((a, b) => Vec2.Distance(a, stand).CompareTo(Vec2.Distance(b, stand)));
            Tower tower = null;
            Vector2 towerTop = default;
            int tried = 0;
            string why = "";
            foreach (Vec2 spot in spots)
            {
                if (!battle.TryPlace(TowerKind.Archer, spot, out Tower placed)) continue;
                tried++;
                towerTop = Camera.main.WorldToScreenPoint(new Vector3(spot.X, 1.2f, spot.Y));
                _menu.Tap(at);
                bool overlaps = _menu.Tower == placed;
                _menu.Close();
                _menu.Tap(towerTop);
                bool topHits = _menu.Tower == placed;
                _menu.Close();
                // 고른 동안 그 점을 누르면 고르기만 풀려야 한다. 길 위면 영웅이 그리로 걸어가 버린다.
                Ray ray = Camera.main.ScreenPointToRay(towerTop);
                new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float far);
                Vector3 floor = ray.GetPoint(far);
                bool offPath = battle.CheckHeroSpot(new Vec2(floor.x, floor.z)) == HeroResult.NotOnPath;
                bool board = OverBoard(towerTop), away = !Controller.TapBoard(towerTop);
                bool apart = offPath && board && away;
                Controller.Dismiss();
                why += $"{(overlaps ? 1 : 0)}{(topHits ? 1 : 0)}{(offPath ? 1 : 0)}{(board ? 1 : 0)}{(away ? 1 : 0)} ";
                if (overlaps && topHits && apart)
                {
                    tower = placed;
                    break;
                }
                battle.TrySell(placed.Id, out _);
            }
            Assert.That(tower, Is.Not.Null, $"영웅과 겹쳐 눌리는 타워 자리가 있다 (자리 {spots.Count}, 놓아 봄 {tried}, {battle.State}, 금화 {battle.Gold}) {why}");
            yield return Wait(AfterGuard);

            yield return Tap(at);
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Selected), "영웅이 먼저다");
            Assert.That(_menu.IsOpen, Is.False);
            Assert.That(Shown("Hero Button/Selected"), Is.True, "얼굴 버튼이 빛난다");
            yield return Wait(AfterGuard);
            yield return Tap(towerTop);
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None), "고르기만 푼다");
            Assert.That(_menu.IsOpen, Is.False, "고른 동안의 누름은 타워 메뉴를 열지 않는다");
            Assert.That(Vec2.Distance(battle.Hero.Position, stand), Is.LessThan(0.05f), "길 밖을 눌렀으니 영웅은 그대로다");
            yield return Wait(AfterGuard);
            yield return Tap(towerTop);
            Assert.That(_menu.Tower, Is.SameAs(tower), "고르기가 풀린 뒤에는 타워 메뉴가 열린다");

            yield return Tap(Centre("Hero Button"));
            Assert.That(_menu.IsOpen, Is.False, "영웅 버튼을 누르면 타워 메뉴가 닫힌다");
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Selected), "얼굴 버튼을 눌러도 고른다");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Selected_hero_walks_to_tapped_path()
        {
            yield return Fight(1, 1f);
            yield return Hire(HeroKind.Barbarian);
            Hero hero = _runner.Battle.Hero;
            yield return Tap(HeroOnScreen());
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Selected));
            yield return null;
            Assert.That(Shown("Hero Range"), Is.True, "고른 영웅 둘레에 원이 보인다");
            Assert.That(Shown("Hero Note"), Is.True);

            yield return Tap(HeroOnScreen());
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None), "영웅 자신을 누르면 고르기를 푼다");

            yield return Tap(HeroOnScreen());
            float start = hero.PathDistance;
            yield return Tap(OnScreen(Grass));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None), "길 밖을 누르면 고르기만 푼다");
            Assert.That(hero.State, Is.EqualTo(HeroState.Standing));
            Assert.That(hero.PathDistance, Is.EqualTo(start));

            yield return Tap(HeroOnScreen());
            yield return Tap(OnPathScreen(Far));
            Assert.That(hero.State, Is.EqualTo(HeroState.Walking), "누른 길로 걸어간다");
            Assert.That(hero.Destination, Is.EqualTo(Far).Within(0.4f));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None));
            yield return null;
            Assert.That(Shown("Hero Range"), Is.False);
            Time.timeScale = 4f;
            yield return Until(() => hero.State == HeroState.Standing);
            Assert.That(hero.PathDistance, Is.EqualTo(Far).Within(0.4f));
            LogAssert.NoUnexpectedReceived();
        }

        // 고르거나 조준하던 영웅이 쓰러지면 기다리던 것을 버린다. 얼굴 버튼과 묘비 위에는 부활까지 남은 초가 보인다.
        [UnityTest, Timeout(120000)]
        public IEnumerator Hero_death_cancels_selection_and_aim()
        {
            foreach (HeroKind kind in new[] { HeroKind.Knight, HeroKind.Mage })
            {
                yield return Fight(1, 100000f);
                yield return Hire(kind);
                if (kind == HeroKind.Mage)
                {
                    yield return Tap(Centre("Hero Special"));
                    Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Aiming));
                }
                else
                {
                    yield return Tap(HeroOnScreen());
                    Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Selected));
                }
                _runner.Battle.StartNextWave();
                Time.timeScale = 3f;
                yield return Until(() => _runner.Battle.Hero.State == HeroState.Dead);
                yield return null;
                Time.timeScale = 1f;
                Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None), kind + ": 쓰러지면 풀린다");
                Assert.That(Shown("Hero Range"), Is.False, kind + ": 원이 사라진다");
                Assert.That(Shown("Hero Note"), Is.False);
                Assert.That(Shown("Hero Face/Dead"), Is.True, "얼굴이 어두워진다");
                string seconds = Strings.Seconds(Mathf.CeilToInt(_runner.Battle.Hero.RespawnLeft));
                Assert.That(Find<TMP_Text>("Hero Face/Dead/Respawn").text, Is.EqualTo(seconds), "부활까지 남은 초");

                int denied = CountDenials(Controller.PressHeroButton);
                Assert.That(denied, Is.EqualTo(1), "쓰러진 영웅은 고를 수 없다");
                Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None));
                Assert.That(Controller.TapBoard(OnPathScreen(Far)), Is.False, "쓰러진 영웅의 묘비를 누른 것은 판이 받는다");
                yield return Until(() => _views.Hero.GraveShown);
                yield return null;
                Assert.That(Shown("Hero Grave Tag"), Is.True, "묘비 위에 남은 초가 뜬다");
                Assert.That(Find<TMP_Text>("Hero Grave Tag/Grave Seconds").text, Is.EqualTo(Strings.Seconds(Mathf.CeilToInt(_runner.Battle.Hero.RespawnLeft))));
            }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Meteor_aim_out_of_range_is_refused()
        {
            yield return Fight(1, 1f);
            yield return Hire(HeroKind.Mage, Far);
            Hero mage = _runner.Battle.Hero;
            float range = _runner.Battle.HeroSpecialRange;
            yield return Tap(Centre("Hero Special"));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Aiming));
            yield return null;
            Assert.That(Shown("Hero Range"), Is.True, "사거리 원이 보인다");
            Assert.That(Shown("Hero Special/Aiming"), Is.True);
            Assert.That(Find<TMP_Text>("Hero Note/Text").text, Is.EqualTo(Strings.TapToAimMeteor));

            Vec2 far = OnPath(Far + range + 2f);
            Assert.That(Vec2.Distance(far, mage.Position), Is.GreaterThan(range + 0.5f));
            int denied = 0;
            void Count() => denied++;
            Hud.Denied += Count;
            yield return Tap(OnScreen(far));
            Hud.Denied -= Count;
            Assert.That(denied, Is.EqualTo(1), "원 밖은 거절 소리가 난다");
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Aiming), "조준은 그대로다");
            Assert.That(mage.SpecialLeft, Is.Zero, "쿨타임을 쓰지 않는다");
            Assert.That(_menu.IsOpen, Is.False);

            yield return Tap(OnPathScreen(Far - range * 0.5f));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None));
            Assert.That(mage.SpecialLeft, Is.GreaterThan(0f), "원 안에 떨어진다");
            yield return null;
            Assert.That(Shown("Hero Range"), Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        // 조준하는 동안 쪽지에는 깃발 대신 유성 그림이 있다. 특수 버튼을 다시 누르면 조준을 그만두고 쿨타임도 쓰지 않는다.
        [UnityTest, Timeout(60000)]
        public IEnumerator Special_button_again_cancels_aim()
        {
            yield return Fight(1, 1f);
            yield return Hire(HeroKind.Mage, Far);
            yield return Tap(Centre("Hero Special"));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Aiming));
            yield return null;
            Assert.That(Find<Image>("Hero Note/Icon").sprite.name, Does.Contain("meteor"), "조준 쪽지는 유성 그림");
            yield return Tap(Centre("Hero Special"));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None));
            Assert.That(_runner.Battle.Hero.SpecialLeft, Is.Zero, "쿨타임을 쓰지 않는다");
            yield return null;
            Assert.That(Shown("Hero Range"), Is.False);
            Assert.That(Shown("Hero Note"), Is.False);

            yield return Tap(HeroOnScreen());
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Selected));
            yield return null;
            Assert.That(Find<Image>("Hero Note/Icon").sprite.name, Does.Contain("flag"), "옮기기 쪽지는 다시 깃발");
            LogAssert.NoUnexpectedReceived();
        }

        // 세울 길을 기다리는 동안 깃발을 다시 누르면 부르기를 그만둔다. 금화는 그대로다.
        [UnityTest, Timeout(60000)]
        public IEnumerator Flag_again_cancels_placing()
        {
            yield return Fight(1, 1f);
            int gold = _runner.Battle.Gold;
            yield return Tap(Centre("Hero Button"));
            yield return Tap(Centre("Knight Hero"));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Placing));
            yield return Tap(Centre("Hero Button"));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None));
            yield return null;
            Assert.That(Shown("Hero Note") || Shown("Hero Cards"), Is.False);
            Assert.That(_runner.Battle.HeroHired, Is.False);
            Assert.That(_runner.Battle.Gold, Is.EqualTo(gold));
            LogAssert.NoUnexpectedReceived();
        }

        // 카드 판의 카드가 아닌 곳(제목 줄)을 누르면 카드만 닫힌다.
        [UnityTest, Timeout(60000)]
        public IEnumerator Blank_card_panel_closes_cards()
        {
            yield return Fight(1, 1f);
            yield return Tap(Centre("Hero Button"));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Choosing));
            var panel = (RectTransform)GameObject.Find("Hero Cards").transform;
            Vector2 blank = panel.TransformPoint(new Vector2(panel.rect.center.x, panel.rect.yMax - 36f));
            yield return Tap(blank);
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None));
            yield return null;
            Assert.That(Shown("Hero Cards"), Is.False);
            Assert.That(_runner.Battle.HeroHired, Is.False);
            Assert.That(_menu.IsOpen || _runner.Paused, Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        // 뒤로 가기는 영웅 쪽에서 기다리던 것(카드, 세우기, 고르기, 조준)을 먼저 그만두고, 그다음에 멈춘다.
        [UnityTest, Timeout(60000)]
        public IEnumerator Back_dismisses_hero_mode_before_pausing()
        {
            yield return Fight(1, 1f);
            yield return Tap(Centre("Hero Button"));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Choosing));
            _flow.Back();
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None));
            Assert.That(_runner.Paused, Is.False, "카드만 닫는다");

            yield return Hire(HeroKind.Mage, Far);
            yield return Tap(Centre("Hero Special"));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Aiming));
            _flow.Back();
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None));
            Assert.That(_runner.Paused, Is.False, "조준만 그만둔다");
            Assert.That(_runner.Battle.Hero.SpecialLeft, Is.Zero);

            yield return Tap(HeroOnScreen());
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Selected));
            _flow.Back();
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None));
            Assert.That(_runner.Paused, Is.False, "고르기만 푼다");

            _flow.Back();
            Assert.That(_runner.Paused, Is.True, "기다리는 것이 없으면 멈춘다");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Special_button_shows_cooldown_then_ready()
        {
            yield return Fight(1, 1f);
            yield return Hire(HeroKind.Knight);
            var special = Find<UiButton>("Hero Special");
            Image cooldown = special.transform.Find("Cooldown").GetComponent<Image>();
            Assert.That(cooldown.fillAmount, Is.Zero, "처음에는 쓸 수 있다");
            Assert.That(special.Dimmed, Is.False);
            yield return Tap(Centre("Hero Special"));
            Hero hero = _runner.Battle.Hero;
            Assert.That(hero.SpecialLeft, Is.GreaterThan(0f), "기사는 누르면 곧바로 쓴다");
            yield return null;
            Assert.That(cooldown.fillAmount, Is.EqualTo(hero.SpecialLeft / hero.Stats.SpecialCooldown).Within(0.05f));
            Assert.That(special.Dimmed, Is.False, "쿨타임은 버튼을 흐리지 않고 어두운 원으로 보인다");
            Assert.That(special.transform.Find("Cooldown Seconds").gameObject.activeSelf, Is.True, "남은 초가 보인다");
            Assert.That(CountDenials(Controller.PressSpecial), Is.EqualTo(1), "쿨타임 중에는 거절한다");

            float before = cooldown.fillAmount;
            Time.timeScale = 8f;
            yield return Wait(0.5f);
            Assert.That(cooldown.fillAmount, Is.LessThan(before), "둥글게 걷혀 간다");
            yield return Until(() => hero.SpecialLeft <= 0f);
            yield return null;
            Time.timeScale = 1f;
            Assert.That(cooldown.fillAmount, Is.Zero);
            Assert.That(special.transform.Find("Cooldown Seconds").gameObject.activeSelf, Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Paused_refuses_hero_commands()
        {
            yield return Fight(1, 1f);
            _runner.Paused = true;
            Assert.That(CountDenials(Controller.PressHeroButton), Is.EqualTo(1));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None), "멈춘 동안에는 카드가 뜨지 않는다");
            _runner.Paused = false;
            yield return Wait(AfterFade);
            yield return Tap(Centre("Hero Button"));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Choosing));
            _runner.Paused = true;
            yield return null;
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None), "멈추면 카드가 닫힌다");
            Assert.That(CountDenials(() => Controller.PickCard(HeroKind.Knight)), Is.EqualTo(1), "멈춘 동안의 누름은 거절한다");
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None));
            _runner.Paused = false;
            yield return Wait(AfterFade); // 일시정지 화면이 닫힌다

            yield return Hire(HeroKind.Mage);
            Hero mage = _runner.Battle.Hero;
            yield return Tap(HeroOnScreen());
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.Selected));
            _runner.Paused = true;
            yield return null;
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None), "멈추면 고르기가 풀린다");
            Assert.That(Find<UiButton>("Hero Button").Dimmed && Find<UiButton>("Hero Special").Dimmed, Is.True, "멈춘 동안 영웅 버튼은 흐리다");
            Assert.That(CountDenials(Controller.PressSpecial), Is.EqualTo(1));
            Assert.That(mage.SpecialLeft, Is.Zero, "특수 공격을 쓰지 않는다");
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None), "조준도 시작하지 않는다");
            Vector2 hero = HeroOnScreen();
            int denied = CountDenials(() => Assert.That(Controller.TapBoard(hero), Is.True, "영웅을 누른 것은 영웅 쪽이 받는다"));
            Assert.That(denied, Is.EqualTo(1));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None), "멈춘 동안에는 고를 수 없다");
            float at = mage.PathDistance;
            Assert.That(CountDenials(Controller.PressHeroButton), Is.EqualTo(1));
            Assert.That(Controller.Mode, Is.EqualTo(HeroMode.None));
            _runner.Paused = false;
            yield return Wait(0.2f);
            Assert.That(mage.State, Is.EqualTo(HeroState.Standing));
            Assert.That(mage.PathDistance, Is.EqualTo(at), "멈춘 동안 아무 명령도 받지 않았다");
            LogAssert.NoUnexpectedReceived();
        }

        // 웨이브를 막으며 남긴 저장에서 이어 하면 얼굴 버튼, 체력, 쿨타임이 그대로 돌아온다.
        [UnityTest, Timeout(60000)]
        public IEnumerator Continue_restores_hero_panel()
        {
            var defs = new Dictionary<EnemyKind, EnemyDef>
            {
                { EnemyKind.Minion, new EnemyDef(EnemyKind.Minion, 60f, 1.1f, 4, 1, heroDamage: 30f, heroInterval: 0.5f, soldierDamage: 30f, soldierInterval: 0.5f) },
            };
            var waves = new[] { new WaveDef(new SpawnGroup(EnemyKind.Minion, 2, 0.6f, 0f)), new WaveDef(new SpawnGroup(EnemyKind.Minion, 1, 1f, 0f)) };
            var battle = new Battle(new BattleConfig(MeadowVillage.Map, waves, defs, 5000, 20));
            Assert.That(battle.TryHireHero(HeroKind.Barbarian, OnPath(Near)), Is.EqualTo(HeroResult.Ok));
            battle.StartNextWave();
            for (int i = 0; i < 60 * 120 && battle.State == BattleState.Fighting; i++)
            {
                battle.Tick(1f / 60f);
                if (battle.Hero.Blocking.Count > 0 && battle.Hero.SpecialLeft <= 0f) battle.TrySpecial(battle.Hero.Position);
            }
            Assert.That(battle.State, Is.EqualTo(BattleState.Intermission));
            Hero saved = battle.Hero;
            Assert.That(saved.Hp, Is.LessThan(saved.MaxHp), "다친 채로 저장한다");
            Assert.That(saved.SpecialLeft, Is.GreaterThan(1f), "쿨타임이 남은 채로 저장한다");
            SaveSlot.Save(battle.Snapshot(MeadowVillage.Id));

            yield return Reload();
            yield return Wait(AfterFade);
            yield return Tap(Centre("Continue"));
            yield return Wait(AfterFade);
            Hero hero = _runner.Battle.Hero;
            Assert.That(hero.Kind, Is.EqualTo(HeroKind.Barbarian));
            Assert.That(Shown("Hero Face"), Is.True, "얼굴 버튼이 돌아온다");
            Assert.That(Shown("Flag Face"), Is.False);
            Assert.That(Find<Image>("Hero Face/Face").sprite.name, Does.Contain("Barbarian"));
            Assert.That(Find<Image>("Hero Face/Hp").fillAmount, Is.EqualTo(hero.Hp / hero.MaxHp).Within(0.02f), "체력");
            Assert.That(Find<Image>("Hero Face/Hp").fillAmount, Is.LessThan(1f));
            Assert.That(Find<Image>("Hero Special/Icon").sprite.name, Does.Contain("whirl"));
            Assert.That(Find<Image>("Hero Special/Cooldown").fillAmount, Is.EqualTo(hero.SpecialLeft / hero.Stats.SpecialCooldown).Within(0.02f), "쿨타임");
            Assert.That(Find<Image>("Hero Special/Cooldown").fillAmount, Is.GreaterThan(0f));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
#endif
