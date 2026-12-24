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

            yield return Tap(Centre("Mine Card"));
            Assert.That(note.activeInHierarchy, Is.True, "누름");
            Assert.That(note.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("금광은 3개까지예요"));
            Assert.That(hint.activeInHierarchy, Is.False, "끌기 안내와 겹치지 않는다");
            Assert.That(sound.Playing(Sfx.Denied), Is.EqualTo(1));
            Assert.That(sound.Playing(Sfx.Button), Is.Zero);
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
