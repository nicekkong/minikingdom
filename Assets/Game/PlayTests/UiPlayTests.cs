#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace MiniKingdom.Game.PlayTests
{
    /// <summary>가상 터치스크린으로 실제 입력 경로(Input System, EventSystem, 버튼)를 따라 플레이한다.</summary>
    public class UiPlayTests
    {
        const float AfterGuard = 0.6f;
        static readonly Vec2 Spot = new Vec2(-3f, 1.7f);

        Touchscreen _touch;
        InputSettings.BackgroundBehavior _background;
        InputSettings.EditorInputBehaviorInPlayMode _editorInput;
        BattleRunner _runner;
        TowerMenu _menu;
        PlacementController _placement;

        [UnitySetUp]
        public IEnumerator Load()
        {
            // 배치 모드에는 포커스를 가진 창이 없다.
            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _touch = InputSystem.AddDevice<Touchscreen>();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Meadow.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            _runner = Object.FindAnyObjectByType<BattleRunner>();
            _menu = Object.FindAnyObjectByType<TowerMenu>();
            _placement = Object.FindAnyObjectByType<PlacementController>();
        }

        [TearDown]
        public void Unload()
        {
            InputSystem.RemoveDevice(_touch);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
        }

        IEnumerator Touch(int finger, TouchPhase phase, Vector2 at)
        {
            InputSystem.QueueStateEvent(_touch, new TouchState { touchId = finger, phase = phase, position = at });
            yield return null;
            yield return null;
        }

        IEnumerator Tap(Vector2 at)
        {
            yield return Touch(9, TouchPhase.Began, at);
            yield return Touch(9, TouchPhase.Ended, at);
        }

        static Vector2 Centre(string name)
        {
            var rect = (RectTransform)GameObject.Find(name).transform;
            return rect.TransformPoint(rect.rect.center); // 겹쳐 그리는 캔버스는 월드 좌표가 화면 픽셀이다
        }

        static Vector2 FingerFor(Vec2 spot)
        {
            Vector2 at = Camera.main.WorldToScreenPoint(new Vector3(spot.X, 0f, spot.Y));
            return at - new Vector2(0f, PlacementController.Lift * Camera.main.pixelHeight);
        }

        IEnumerator DragStart(int finger, string card, Vec2 to)
        {
            Vector2 from = Centre(card), target = FingerFor(to);
            yield return Touch(finger, TouchPhase.Began, from);
            for (int i = 1; i <= 5; i++) yield return Touch(finger, TouchPhase.Moved, Vector2.Lerp(from, target, i / 5f));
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
            Assert.That(battle.Gold, Is.EqualTo(250 - TowerCatalog.Cost(TowerKind.Archer, Tier.Base)));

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
            _runner.Paused = true; // 처치 보상이 섞이지 않게 멈추고 금화를 잰다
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
            BattleConfig slice = MeadowVillage.CreateSlice();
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
        public IEnumerator Next_wave_button_does_nothing_while_paused()
        {
            yield return Tap(Centre("Pause"));
            Assert.That(_runner.Paused, Is.True);
            yield return Tap(Centre("Next Wave"));
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Preparing));
            yield return Tap(Centre("Pause"));
            yield return Tap(Centre("Next Wave"));
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Fighting));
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
            Assert.That(_runner.Battle.Gold, Is.EqualTo(250));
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
