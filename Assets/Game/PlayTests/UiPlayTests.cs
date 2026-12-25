#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace MiniKingdom.Game.PlayTests
{
    /// <summary>전투 중의 손가락 조작. 시작 버튼을 누른 다음부터다.</summary>
    public class UiPlayTests : TouchPlayTests
    {
        [UnitySetUp]
        public IEnumerator EnterBattle()
        {
            _flow.StartBattle();
            yield return Wait(AfterFade);
        }

        [UnityTest]
        public IEnumerator Player_builds_starts_and_upgrades_with_a_finger()
        {
            yield return DragStart(1, "Archer Card", Spot);
            Assert.That(_placement.Active, Is.True, "끌면 미리보기가 뜬다");
            yield return Touch(1, TouchPhase.Ended, FingerFor(Spot));
            Battle battle = _runner.Battle;
            Assert.That(battle.Towers.Count, Is.EqualTo(1));
            Tower tower = battle.Towers[0];
            Assert.That(Vec2.Distance(tower.Position, Spot), Is.LessThan(0.02f), "미리보기 자리에 선다");
            Assert.That(battle.Gold, Is.EqualTo(MeadowVillage.CreateBattle().StartGold - TowerCatalog.Cost(TowerKind.Archer, Tier.Base)));

            yield return Tap(Centre("Speed"));
            Assert.That(_runner.Speed, Is.EqualTo(2));
            yield return Tap(Centre("Next Wave"));
            Assert.That(battle.State, Is.EqualTo(BattleState.Fighting));

            int upgradeCost = TowerCatalog.Cost(TowerKind.Archer, Tier.Reinforced);
            float end = Time.realtimeSinceStartup + 40f;
            while (battle.WavesStarted < 2 && Time.realtimeSinceStartup < end) yield return null; // 두 번째 웨이브는 저절로 온다
            Assert.That(battle.WavesStarted, Is.EqualTo(2));
            Assert.That(battle.Gold, Is.GreaterThanOrEqualTo(upgradeCost));

            yield return Tap(Camera.main.WorldToScreenPoint(new Vector3(Spot.X, 0.6f, Spot.Y)));
            Assert.That(_menu.Tower, Is.SameAs(tower));
            yield return new WaitForSecondsRealtime(AfterGuard);
            Time.timeScale = 0f; // 처치 보상이 섞이지 않게 시간을 세우고 금화를 잰다
            yield return null;
            int gold = battle.Gold;
            yield return Tap(Centre("Upgrade"));
            Assert.That(tower.Tier, Is.EqualTo(Tier.Reinforced));
            Assert.That(battle.Gold, Is.EqualTo(gold - upgradeCost));
            yield return Tap(Centre("Branch A"));
            Assert.That(tower.Tier, Is.EqualTo(Tier.Reinforced), "바로 이어진 누름은 갈래를 사지 않는다");

            yield return Tap(Centre("Priority"));
            Assert.That(tower.Priority, Is.EqualTo(TargetPriority.Strongest));
            yield return new WaitForSecondsRealtime(AfterGuard);
            int refund = battle.RefundFor(tower);
            gold = battle.Gold;
            yield return Tap(Centre("Sell"));
            Assert.That(battle.Towers, Is.Empty);
            Assert.That(battle.Gold, Is.EqualTo(gold + refund));
            Assert.That(_menu.IsOpen, Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>금화가 넉넉한 판에 타워를 하나 세운다.</summary>
        Tower RichTower()
        {
            BattleConfig slice = MeadowVillage.CreateBattle();
            _runner.Begin(new BattleConfig(slice.Map, slice.Waves, slice.Enemies, 5000, slice.StartLives));
            Assert.That(_runner.Battle.TryPlace(TowerKind.Archer, Spot, out Tower tower), Is.True);
            return tower;
        }

        static Vector2 TowerOnScreen() => Camera.main.WorldToScreenPoint(new Vector3(Spot.X, 0.6f, Spot.Y));

        [UnityTest]
        public IEnumerator Press_begun_too_soon_does_not_buy_a_branch_when_released_late()
        {
            Tower tower = RichTower();
            yield return Tap(TowerOnScreen());
            yield return new WaitForSecondsRealtime(AfterGuard);
            yield return Tap(Centre("Upgrade"));
            Assert.That(tower.Tier, Is.EqualTo(Tier.Reinforced));
            Vector2 branch = Centre("Branch A");
            yield return Touch(5, TouchPhase.Began, branch);
            yield return new WaitForSecondsRealtime(AfterGuard);
            yield return Touch(5, TouchPhase.Ended, branch);
            Assert.That(tower.Tier, Is.EqualTo(Tier.Reinforced), "일찍 누른 것은 늦게 떼어도 사지 않는다");
            yield return Tap(branch);
            Assert.That(tower.Tier, Is.EqualTo(Tier.BranchA), "기다렸다가 새로 누르면 산다");
        }

        [UnityTest]
        public IEnumerator Double_tap_that_opens_the_menu_buys_nothing()
        {
            Tower tower = RichTower();
            // 타워를 고르는 반경 안이면서, 메뉴가 열리면 업그레이드 카드가 놓이는 자리
            Vector2 at = TowerOnScreen() + new Vector2(130f / 1080f * Camera.main.pixelHeight, 0f);
            yield return Tap(at);
            Assert.That(_menu.Tower, Is.SameAs(tower));
            var card = (RectTransform)GameObject.Find("Upgrade").transform;
            Assert.That(RectTransformUtility.RectangleContainsScreenPoint(card, at, null), Is.True, "둘째 누름이 카드 위여야 뜻이 있다");
            yield return Tap(at);
            Assert.That(tower.Tier, Is.EqualTo(Tier.Base));
            yield return new WaitForSecondsRealtime(AfterGuard);
            yield return Tap(at);
            Assert.That(tower.Tier, Is.EqualTo(Tier.Reinforced), "기다렸다가 누르면 산다");
        }

        // 눌린 버튼은 작아져 보이지만 누르는 자리는 그대로여야 한다.
        [UnityTest]
        public IEnumerator Press_near_any_edge_still_clicks_after_a_short_hold()
        {
            BattleConfig slice = MeadowVillage.CreateBattle();
            _runner.Begin(new BattleConfig(slice.Map, slice.Waves, slice.Enemies, TowerCatalog.Cost(TowerKind.Archer, Tier.Base), slice.StartLives));
            Assert.That(_runner.Battle.TryPlace(TowerKind.Archer, Spot, out Tower tower), Is.True);
            foreach (string name in new[] { "Speed", "Archer Card", "Next Wave" }) yield return PressEdges(name);
            _menu.Open(tower);
            yield return null;
            yield return null;
            foreach (string name in new[] { "Upgrade", "Priority" }) yield return PressEdges(name); // 금화가 없어 사지지는 않는다
            _flow.OpenSettings();
            yield return Wait(AfterFade);
            yield return PressEdges("Haptics Switch");
        }

        static Rect TouchOnScreen(UiButton button)
        {
            var rect = (RectTransform)button.transform;
            Vector4 padding = button.targetGraphic.raycastPadding;
            Vector2 min = rect.TransformPoint(rect.rect.min + new Vector2(padding.x, padding.y)), max = rect.TransformPoint(rect.rect.max - new Vector2(padding.z, padding.w));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        IEnumerator PressEdges(string name)
        {
            var button = GameObject.Find(name).GetComponent<UiButton>();
            Rect rest = TouchOnScreen(button);
            float inside = 2f * button.transform.lossyScale.x;
            foreach (Vector2 at in new[]
            {
                new Vector2(rest.xMin + inside, rest.center.y), new Vector2(rest.xMax - inside, rest.center.y),
                new Vector2(rest.center.x, rest.yMin + inside), new Vector2(rest.center.x, rest.yMax - inside),
            })
            {
                int clicks = 0;
                void Count(UiButton clicked) => clicks += clicked == button ? 1 : 0;
                UiButton.Clicked += Count;
                try
                {
                    yield return Touch(7, TouchPhase.Began, at);
                    yield return Wait(0.2f);
                    Assert.That(button.transform.localScale.x, Is.EqualTo(0.92f).Within(1e-3f), name + ": 눌린 모습");
                    Rect held = TouchOnScreen(button);
                    Assert.That(Vector2.Distance(held.min, rest.min) + Vector2.Distance(held.max, rest.max), Is.LessThan(0.05f), $"{name}: {rest} -> {held}");
                    yield return Touch(7, TouchPhase.Ended, at);
                    Assert.That(clicks, Is.EqualTo(1), $"{name} {at} / {rest}");
                }
                finally
                {
                    UiButton.Clicked -= Count;
                }
                yield return Wait(0.2f);
                if (!button.isActiveAndEnabled) yield break; // 웨이브가 시작되면 사라지는 버튼
                Rect after = TouchOnScreen(button);
                Assert.That(Vector2.Distance(after.min, rest.min) + Vector2.Distance(after.max, rest.max), Is.LessThan(0.05f), name + ": 놓으면 처음과 같다");
            }
        }

        [UnityTest]
        public IEnumerator Buttons_pressed_right_after_restart_leave_the_old_battle_alone()
        {
            Tower tower = RichTower();
            yield return Tap(TowerOnScreen());
            yield return new WaitForSecondsRealtime(AfterGuard);
            Battle old = _runner.Battle;
            UiButton priority = GameObject.Find("Priority").GetComponent<UiButton>(), sell = GameObject.Find("Sell").GetComponent<UiButton>();
            _runner.Restart();
            priority.onClick.Invoke(); // 메뉴가 스스로 닫히기 전, 같은 프레임
            sell.onClick.Invoke();
            Assert.That(tower.Priority, Is.EqualTo(TargetPriority.First));
            Assert.That(old.Towers.Count, Is.EqualTo(1));
            Assert.That(_menu.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator Double_tap_on_the_tower_keeps_the_menu_open()
        {
            Tower tower = RichTower();
            yield return Tap(TowerOnScreen());
            Assert.That(_menu.Tower, Is.SameAs(tower));
            yield return Tap(TowerOnScreen());
            Assert.That(_menu.Tower, Is.SameAs(tower), "곧바로 이어진 누름은 닫지 않는다");
            yield return Wait(AfterGuard);
            yield return Tap(TowerOnScreen());
            Assert.That(_menu.IsOpen, Is.False, "기다렸다가 누르면 닫는다");
        }

        /// <summary>금화가 넉넉한 판에 금광을 한도까지 세운다.</summary>
        List<Tower> FullOfMines()
        {
            BattleConfig slice = MeadowVillage.CreateBattle();
            _runner.Begin(new BattleConfig(slice.Map, slice.Waves, slice.Enemies, 5000, slice.StartLives));
            var mines = new List<Tower>();
            for (float y = -4.4f; y <= 4.4f && mines.Count < TowerCatalog.MaxMines; y += 0.3f)
            for (float x = -8f; x <= 8f && mines.Count < TowerCatalog.MaxMines; x += 0.3f)
                if (_runner.Battle.TryPlace(TowerKind.Mine, new Vec2(x, y), out Tower mine)) mines.Add(mine);
            Assert.That(_runner.Battle.MinesLeft, Is.Zero);
            return mines;
        }

        static GameObject Hidden(string name) => Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include).Single(t => t.name == name).gameObject;

        [UnityTest]
        public IEnumerator Capped_mine_card_says_why_on_tap_and_on_drag()
        {
            List<Tower> mines = FullOfMines();
            var sound = Object.FindAnyObjectByType<SoundDirector>();
            yield return null;
            GameObject note = Hidden("Limit Note"), hint = Hidden("Drag Hint");
            Assert.That(note.activeInHierarchy, Is.False, "누르기 전");

            // 누르면 말풍선이 까닭을 쓰므로 쪽지는 겹쳐 띄우지 않는다.
            yield return Tap(Centre("Mine Card"));
            Transform limit = Bubble().transform.Find("Limit Line");
            Assert.That(limit.gameObject.activeInHierarchy, Is.True, "누름");
            Assert.That(limit.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("금광은 3개까지예요"));
            Assert.That(note.activeInHierarchy, Is.False, "말풍선과 겹치지 않는다");
            Assert.That(hint.activeInHierarchy, Is.False, "끌기 안내와 겹치지 않는다");
            Assert.That(sound.Playing(Sfx.Denied), Is.EqualTo(1));
            Assert.That(sound.Playing(Sfx.Button), Is.Zero);
            yield return Wait(0.5f);
            yield return Tap(Centre("Mine Card"));
            Assert.That(Bubble().IsOpen, Is.False);
            Assert.That(note.activeInHierarchy, Is.True, "말풍선이 없으면 예전처럼 쪽지로 알린다");
            yield return Wait(3.3f);
            Assert.That(note.activeInHierarchy, Is.False, "잠깐만 보인다");

            yield return DragStart(1, "Mine Card", Spot);
            Assert.That(note.activeInHierarchy, Is.True, "끌기");
            Assert.That(_placement.Active, Is.False);
            Assert.That(sound.Playing(Sfx.Denied), Is.EqualTo(1));
            yield return Touch(1, TouchPhase.Ended, FingerFor(Spot));
            Assert.That(_runner.Battle.Towers.Count, Is.EqualTo(TowerCatalog.MaxMines));

            Assert.That(_runner.Battle.TrySell(mines[0].Id, out _), Is.True);
            yield return null;
            yield return null;
            Assert.That(note.activeInHierarchy, Is.False, "자리가 나면 바로 사라진다");
            LogAssert.NoUnexpectedReceived();
        }

        // ---- 카드 설명 말풍선 ----

        static TowerInfoBubble Bubble() => Object.FindAnyObjectByType<TowerInfoBubble>(FindObjectsInactive.Include);

        [UnityTest]
        public IEnumerator Tapping_a_card_opens_then_closes_its_bubble()
        {
            TowerInfoBubble bubble = Bubble();
            Assert.That(bubble.IsOpen, Is.False, "처음에는 닫혀 있다");
            _runner.Battle.StartNextWave();
            float end = Time.realtimeSinceStartup + 10f;
            while (_runner.Battle.Enemies.Count == 0 && Time.realtimeSinceStartup < end) yield return null;
            Enemy enemy = _runner.Battle.Enemies[0];
            float walked = enemy.Distance;

            yield return Tap(Centre("Magic Card"));
            Assert.That(bubble.Shown, Is.EqualTo(TowerKind.Magic));
            yield return Tap(Centre("Frost Card"));
            Assert.That(bubble.Shown, Is.EqualTo(TowerKind.Frost), "다른 카드를 누르면 그 카드로 바뀐다");
            yield return Wait(0.3f);
            Assert.That(Time.timeScale, Is.GreaterThan(0f), "게임은 멈추지 않는다");
            Assert.That(_runner.Paused, Is.False);
            Assert.That(enemy.Distance, Is.GreaterThan(walked), "말풍선이 떠 있어도 적은 걷는다");
            yield return Tap(Centre("Frost Card"));
            Assert.That(bubble.IsOpen, Is.False, "같은 카드를 다시 누르면 닫힌다");
            Assert.That(bubble.gameObject.activeSelf, Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator First_board_tap_only_closes_the_bubble()
        {
            Tower tower = RichTower();
            TowerInfoBubble bubble = Bubble();
            yield return Tap(Centre("Catapult Card"));
            Assert.That(bubble.Shown, Is.EqualTo(TowerKind.Catapult));
            yield return Tap(TowerOnScreen());
            Assert.That(bubble.IsOpen, Is.False, "판을 누르면 말풍선이 닫힌다");
            Assert.That(_menu.IsOpen, Is.False, "그 누름으로 타워 메뉴가 열리지 않는다");
            yield return Tap(TowerOnScreen());
            Assert.That(_menu.Tower, Is.SameAs(tower), "한 번 더 누르면 메뉴가 열린다");
            yield return Tap(Centre("Archer Card"));
            Assert.That(bubble.Shown, Is.EqualTo(TowerKind.Archer));
            Assert.That(_menu.IsOpen, Is.False, "둘이 함께 떠 있지 않는다");
        }

        [UnityTest]
        public IEnumerator Dragging_a_card_closes_the_bubble_and_still_places()
        {
            TowerInfoBubble bubble = Bubble();
            yield return Tap(Centre("Archer Card"));
            Assert.That(bubble.Shown, Is.EqualTo(TowerKind.Archer));
            int before = _runner.Battle.Towers.Count;
            yield return DragStart(1, "Archer Card", Spot);
            Assert.That(bubble.IsOpen, Is.False, "끌기 시작하면 닫힌다");
            Assert.That(_placement.Active, Is.True);
            yield return Touch(1, TouchPhase.Ended, FingerFor(Spot));
            Assert.That(_runner.Battle.Towers.Count, Is.EqualTo(before + 1));
            Assert.That(bubble.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator Poor_or_capped_card_still_explains()
        {
            BattleConfig slice = MeadowVillage.CreateBattle();
            _runner.Begin(new BattleConfig(slice.Map, slice.Waves, slice.Enemies, 0, slice.StartLives));
            var hud = Object.FindAnyObjectByType<Hud>();
            int denied = 0;
            void Count() => denied++;
            hud.Denied += Count;
            TowerInfoBubble bubble = Bubble();
            try
            {
                yield return Tap(Centre("Catapult Card"));
                Assert.That(bubble.Shown, Is.EqualTo(TowerKind.Catapult), "금화가 모자라도 설명은 보인다");
                Assert.That(bubble.transform.Find("Price/Amount").GetComponent<TMP_Text>().color, Is.EqualTo(Hud.DeniedColor), "모자란 가격은 붉다");
                Assert.That(denied, Is.EqualTo(1), "금화가 모자라다는 알림도 그대로");
            }
            finally
            {
                hud.Denied -= Count;
            }

            FullOfMines();
            yield return null;
            Assert.That(bubble.IsOpen, Is.False, "새 판이면 닫힌다");
            yield return Tap(Centre("Mine Card"));
            Assert.That(bubble.Shown, Is.EqualTo(TowerKind.Mine), "금광이 다 서도 설명은 보인다");
            Assert.That(bubble.transform.Find("Limit Line").gameObject.activeInHierarchy, Is.True);
            Assert.That(bubble.transform.Find("Limit Line").GetComponentInChildren<TMP_Text>().text, Is.EqualTo(Strings.Problem(PlacementResult.MineLimit)));
            Assert.That(bubble.transform.Find("Drag Line").gameObject.activeInHierarchy, Is.False, "끌 수 없으니 끌기 안내 대신");
            Assert.That(Hidden("Limit Note").activeInHierarchy, Is.False, "같은 말을 쪽지로 겹쳐 띄우지 않는다");
            Assert.That(bubble.transform.Find("Price/Amount").GetComponent<TMP_Text>().color, Is.Not.EqualTo(Hud.DeniedColor), "금화는 넉넉하다");
        }

        [UnityTest]
        public IEnumerator Bubble_is_gone_after_pause_restart_and_result()
        {
            TowerInfoBubble bubble = Bubble();
            yield return Tap(Centre("Archer Card"));
            Assert.That(bubble.IsOpen, Is.True);
            yield return Tap(Centre("Pause"));
            Assert.That(_runner.Paused, Is.True);
            Assert.That(bubble.IsOpen, Is.False, "일시정지");

            _runner.Paused = false;
            yield return Wait(AfterFade);
            yield return Tap(Centre("Archer Card"));
            Assert.That(bubble.IsOpen, Is.True);
            _flow.PlayAgain();
            yield return null;
            Assert.That(bubble.IsOpen, Is.False, "다시 하기");
            Assert.That(bubble.gameObject.activeSelf, Is.False);

            yield return Wait(AfterFade);
            BattleConfig slice = MeadowVillage.CreateBattle();
            _runner.Begin(new BattleConfig(slice.Map, slice.Waves, slice.Enemies, slice.StartGold, 1));
            yield return Tap(Centre("Archer Card"));
            Assert.That(bubble.IsOpen, Is.True);
            _runner.Battle.StartNextWave();
            while (!_runner.Finished)
            {
                _runner.Step(0.1f);
                if (_runner.Battle.State == BattleState.Intermission) _runner.Battle.StartNextWave();
            }
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Lost));
            yield return null;
            Assert.That(bubble.IsOpen, Is.False, "진 판");
            yield return Wait(GameFlow.ResultDelay + 0.2f);
            Assert.That(_flow.Screen, Is.EqualTo(GameScreen.Result));
            Assert.That(bubble.gameObject.activeInHierarchy, Is.False, "결과 화면");
        }

        [UnityTest]
        public IEnumerator Second_finger_does_not_disturb_the_drag()
        {
            yield return DragStart(1, "Archer Card", Spot);
            yield return DragStart(2, "Catapult Card", new Vec2(0f, 1.7f));
            Assert.That(_placement.Kind, Is.EqualTo(TowerKind.Archer));
            yield return Touch(2, TouchPhase.Ended, FingerFor(new Vec2(0f, 1.7f)));
            Assert.That(_runner.Battle.Towers, Is.Empty);
            Assert.That(_placement.Active, Is.True);
            yield return Touch(1, TouchPhase.Ended, FingerFor(Spot));
            Assert.That(_runner.Battle.Towers.Single().Kind, Is.EqualTo(TowerKind.Archer));
        }

        [UnityTest]
        public IEnumerator Touch_taken_by_the_system_builds_nothing()
        {
            yield return DragStart(1, "Archer Card", Spot);
            Assert.That(_placement.Valid, Is.True);
            yield return Touch(1, TouchPhase.Canceled, FingerFor(Spot));
            Assert.That(_placement.Active, Is.False);
            Assert.That(_runner.Battle.Towers, Is.Empty);
        }

        [UnityTest]
        public IEnumerator Returning_the_card_to_the_tray_cancels()
        {
            yield return DragStart(1, "Archer Card", Spot);
            yield return Touch(1, TouchPhase.Moved, Centre("Catapult Card"));
            yield return Touch(1, TouchPhase.Ended, Centre("Catapult Card"));
            Assert.That(_placement.Active, Is.False);
            Assert.That(_runner.Battle.Towers, Is.Empty);
            Assert.That(_runner.Battle.Gold, Is.EqualTo(MeadowVillage.CreateBattle().StartGold));
        }

        [UnityTest]
        public IEnumerator Mouse_can_drag_a_card_too()
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            Vector2 from = Centre("Archer Card"), to = FingerFor(Spot);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = from });
            yield return null;
            for (int i = 0; i <= 5; i++)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = Vector2.Lerp(from, to, i / 5f) }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
                yield return null;
            }
            InputSystem.QueueStateEvent(mouse, new MouseState { position = to });
            yield return null;
            yield return null;
            InputSystem.RemoveDevice(mouse);
            Assert.That(_runner.Battle.Towers.Count, Is.EqualTo(1));
        }
    }
}
#endif
