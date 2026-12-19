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
            yield return new WaitForSecondsRealtime(0.4f);
            int refund = battle.RefundFor(tower);
            gold = battle.Gold;
            yield return Tap(Centre("Sell"));
            Assert.That(battle.Towers, Is.Empty);
            Assert.That(battle.Gold, Is.EqualTo(gold + refund));
            Assert.That(_menu.IsOpen, Is.False);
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
