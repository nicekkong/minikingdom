#if UNITY_EDITOR
using System.Collections;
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
    public abstract class TouchPlayTests
    {
        protected const float AfterGuard = 0.6f;
        protected const float AfterFade = UiScreen.InputGuard + 0.1f;
        protected static readonly Vec2 Spot = new Vec2(-3f, 1.7f);

        Touchscreen _touch;
        InputSettings.BackgroundBehavior _background;
        InputSettings.EditorInputBehaviorInPlayMode _editorInput;
        protected BattleRunner _runner;
        protected TowerMenu _menu;
        protected PlacementController _placement;
        protected GameFlow _flow;

        [UnitySetUp]
        public IEnumerator Load()
        {
            // 개발자가 저장해 둔 설정을 읽지도 바꾸지도 않는다.
            GameSettings.UseKeys("test.play.");
            GameSettings.DeleteAll();
            // 배치 모드에는 포커스를 가진 창이 없다.
            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _touch = InputSystem.AddDevice<Touchscreen>();
            yield return Reload();
        }

        /// <summary>장면을 처음부터 다시 연다. 앱을 끄고 다시 켠 것과 같다.</summary>
        protected IEnumerator Reload()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Meadow.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            _runner = Object.FindAnyObjectByType<BattleRunner>();
            _menu = Object.FindAnyObjectByType<TowerMenu>();
            _placement = Object.FindAnyObjectByType<PlacementController>();
            _flow = Object.FindAnyObjectByType<GameFlow>();
        }

        [TearDown]
        public void Unload()
        {
            Time.timeScale = 1f;
            SaveSlot.Clear(); // 웨이브를 막으며 남긴 저장이 다음 테스트의 시작 화면을 바꾸지 않게 한다
            GameSettings.DeleteAll();
            GameSettings.UseKeys(GameSettings.DefaultKeys);
            InputSystem.RemoveDevice(_touch);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
        }

        protected IEnumerator Touch(int finger, TouchPhase phase, Vector2 at)
        {
            InputSystem.QueueStateEvent(_touch, new TouchState { touchId = finger, phase = phase, position = at });
            yield return null;
            yield return null;
        }

        protected IEnumerator Tap(Vector2 at)
        {
            yield return Touch(9, TouchPhase.Began, at);
            yield return Touch(9, TouchPhase.Ended, at);
        }

        protected static Vector2 Centre(string name)
        {
            var rect = (RectTransform)GameObject.Find(name).transform;
            return rect.TransformPoint(rect.rect.center); // 겹쳐 그리는 캔버스는 월드 좌표가 화면 픽셀이다
        }

        protected static Vector2 FingerFor(Vec2 spot)
        {
            Vector2 at = Camera.main.WorldToScreenPoint(new Vector3(spot.X, 0f, spot.Y));
            return at - new Vector2(0f, PlacementController.Lift * Camera.main.pixelHeight);
        }

        protected IEnumerator DragStart(int finger, string card, Vec2 to)
        {
            Vector2 from = Centre(card), target = FingerFor(to);
            yield return Touch(finger, TouchPhase.Began, from);
            for (int i = 1; i <= 5; i++) yield return Touch(finger, TouchPhase.Moved, Vector2.Lerp(from, target, i / 5f));
        }

        protected static WaitForSecondsRealtime Wait(float seconds) => new WaitForSecondsRealtime(seconds);
    }
}
#endif
