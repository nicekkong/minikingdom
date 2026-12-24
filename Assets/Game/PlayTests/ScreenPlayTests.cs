#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace MiniKingdom.Game.PlayTests
{
    /// <summary>시작, 일시정지, 설정, 결과 화면을 실제 터치와 뒤로 가기로 오간다.</summary>
    public class ScreenPlayTests : TouchPlayTests
    {
        static T Screen<T>() where T : UiScreen => Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);

        static bool Open<T>() where T : UiScreen => Screen<T>().IsOpen;

        IEnumerator Press(string button)
        {
            yield return Wait(AfterFade);
            yield return Tap(Centre(button));
            yield return null;
        }

        // 시작을 누르고 지도를 고른다.
        IEnumerator PressStart(string map = MeadowVillage.Id)
        {
            yield return Press("Play");
            Assert.That(Open<MapSelectPanel>(), Is.True, "시작 다음에는 지도 고르기");
            yield return Press("Map " + map);
            yield return Wait(AfterFade);
        }

        static BoardSet Boards => Object.FindAnyObjectByType<BoardSet>();

        static bool ShowsOnly(string map) =>
            Boards.Shown == map && MapCatalog.All.All(m => Boards.Root(m.Id).activeSelf == (m.Id == map));

        IEnumerator LoseBattle()
        {
            BattleConfig slice = MeadowVillage.CreateBattle();
            _runner.Begin(new BattleConfig(slice.Map, slice.Waves, slice.Enemies, 5000, 1));
            Assert.That(_runner.Battle.TryPlace(TowerKind.Archer, Spot, out _), Is.True);
            _runner.Battle.StartNextWave();
            while (!_runner.Finished)
            {
                _runner.Step(0.1f);
                if (_runner.Battle.State == BattleState.Intermission) _runner.Battle.StartNextWave();
            }
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Lost));
            yield return null;
        }

        [UnityTest]
        public IEnumerator Start_screen_leads_to_a_running_battle()
        {
            Assert.That(_flow.Screen, Is.EqualTo(GameScreen.Title));
            Assert.That(Open<StartPanel>(), Is.True);
            Assert.That(GameObject.Find("Purse"), Is.Null, "HUD는 보이지 않는다");
            Assert.That(_runner.Battle.TryPlace(TowerKind.Archer, Spot, out _), Is.True);
            yield return Wait(AfterFade);
            yield return Tap(Camera.main.WorldToScreenPoint(new Vector3(Spot.X, 0.6f, Spot.Y)));
            Assert.That(_menu.IsOpen, Is.False, "판은 눌리지 않는다");

            yield return PressStart();
            Assert.That(_flow.Screen, Is.EqualTo(GameScreen.Battle));
            Assert.That(GameObject.Find("Title Screen"), Is.Null);
            yield return Tap(Centre("Next Wave"));
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Fighting));
            yield return Wait(1f);
            Assert.That(_runner.Battle.Enemies.Max(e => e.Distance), Is.GreaterThan(0.1f), "적이 움직인다");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Map_select_opens_the_chosen_board_and_restarts_on_it()
        {
            yield return Press("Play");
            Assert.That(Open<MapSelectPanel>() && !Open<StartPanel>(), Is.True);
            yield return Press("Maps Back");
            Assert.That(_flow.Screen, Is.EqualTo(GameScreen.Title));
            Assert.That(Open<StartPanel>(), Is.True);

            yield return PressStart(RiverBridge.Id);
            Assert.That(_flow.Screen, Is.EqualTo(GameScreen.Battle));
            Assert.That(_runner.Map.Id, Is.EqualTo(RiverBridge.Id));
            Assert.That(ShowsOnly(RiverBridge.Id), Is.True);
            yield return Tap(Centre("Next Wave"));
            yield return Wait(0.5f);
            Assert.That(_runner.Battle.Enemies, Is.Not.Empty);

            yield return Tap(Centre("Pause"));
            yield return Press("Restart");
            yield return Press("Confirm Yes");
            Assert.That(_runner.Map.Id, Is.EqualTo(RiverBridge.Id), "다시 하기는 같은 지도");
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Preparing));
            Assert.That(ShowsOnly(RiverBridge.Id), Is.True);

            yield return Wait(AfterFade);
            yield return Tap(Centre("Pause"));
            yield return Press("Home");
            yield return Press("Confirm Yes");
            Assert.That(_flow.Screen, Is.EqualTo(GameScreen.Title));
            Assert.That(ShowsOnly(RiverBridge.Id), Is.True, "시작 화면 뒤에는 마지막에 고른 판");
            yield return Wait(AfterFade);
            _flow.Back();
            Assert.That(Open<ConfirmDialog>(), Is.True, "시작 화면에서 뒤로 가면 끝낼지 묻는다");
            _flow.Back();

            yield return Press("Play");
            _flow.Back();
            yield return null;
            Assert.That(_flow.Screen, Is.EqualTo(GameScreen.Title), "지도 고르기에서 뒤로 가면 시작 화면");
            LogAssert.NoUnexpectedReceived();
        }

        // 웨이브를 막은 판이 저장돼 있을 때만 이어 하기가 나오고, 누르면 그 지도에서 저장한 대로 잇는다.
        [UnityTest]
        public IEnumerator Continue_shows_only_with_a_save()
        {
            Assert.That(GameObject.Find("Continue"), Is.Null, "저장이 없으면 없다");

            var battle = new Battle(RiverBridge.CreateBattle());
            Vec2 spot = Enumerable.Range(0, 400).Select(i => new Vec2(-7.5f + i % 20 * 0.75f, -4f + i / 20 * 0.4f)).First(p => battle.CheckPlacement(p) == PlacementResult.Ok);
            Assert.That(battle.TryPlace(TowerKind.Archer, spot, out _), Is.True);
            battle.StartNextWave();
            for (int i = 0; i < 20000 && battle.State == BattleState.Fighting; i++)
            {
                battle.Tick(0.05f);
                foreach (Enemy enemy in battle.Enemies) battle.Damage(enemy, 9999f);
            }
            SaveSlot.Save(battle.Snapshot(RiverBridge.Id));
            yield return Reload();
            Assert.That(GameObject.Find("Continue"), Is.Not.Null, "앱을 다시 켜면 이어 하기가 있다");
            Assert.That(ShowsOnly(RiverBridge.Id), Is.True, "시작 화면 뒤에는 저장한 지도");
            yield return Press("Continue");
            yield return Wait(AfterFade);
            Assert.That(_flow.Screen, Is.EqualTo(GameScreen.Battle));
            Assert.That(_runner.Map.Id, Is.EqualTo(RiverBridge.Id));
            Assert.That(_runner.Battle.WavesStarted, Is.EqualTo(1));
            Assert.That(_runner.Battle.Towers.Count, Is.EqualTo(1));
            Assert.That(ShowsOnly(RiverBridge.Id), Is.True);

            // 망가진 저장은 조용히 버리고 이어 하기를 보이지 않는다.
            PlayerPrefs.SetString("test.play.battle", "broken");
            yield return Reload();
            Assert.That(GameObject.Find("Continue"), Is.Null);
            Assert.That(SaveSlot.Has, Is.False);
            Assert.That(ShowsOnly(MeadowVillage.Id), Is.True);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Pause_panel_stops_enemies_and_blocks_everything_behind()
        {
            yield return PressStart();
            yield return Tap(Centre("Next Wave"));
            yield return Wait(1f);
            Vector2 card = Centre("Archer Card"), speed = Centre("Speed");
            yield return Tap(Centre("Pause"));
            Assert.That(_runner.Paused && Open<PausePanel>(), Is.True);
            float[] before = _runner.Battle.Enemies.Select(e => e.Distance).ToArray();
            yield return Wait(0.5f);
            Assert.That(_runner.Battle.Enemies.Select(e => e.Distance), Is.EqualTo(before));

            yield return Touch(1, TouchPhase.Began, card);
            for (int i = 1; i <= 5; i++) yield return Touch(1, TouchPhase.Moved, Vector2.Lerp(card, FingerFor(Spot), i / 5f));
            Assert.That(_placement.Active, Is.False);
            yield return Touch(1, TouchPhase.Ended, FingerFor(Spot));
            yield return Tap(speed);
            Assert.That(_runner.Battle.Towers, Is.Empty);
            Assert.That(_runner.Speed, Is.EqualTo(1));

            yield return Press("Resume");
            Assert.That(_runner.Paused, Is.False);
            yield return Wait(0.5f);
            Assert.That(_runner.Battle.Enemies[0].Distance, Is.GreaterThan(before[0]));
        }

        [UnityTest]
        public IEnumerator Giving_up_a_battle_is_confirmed_first()
        {
            yield return PressStart();
            _runner.Battle.TryPlace(TowerKind.Archer, Spot, out _);
            Battle battle = _runner.Battle;
            yield return Tap(Centre("Pause"));
            yield return Press("Restart");
            Assert.That(Open<ConfirmDialog>(), Is.True);
            yield return Press("Confirm No");
            Assert.That(_runner.Battle, Is.SameAs(battle));
            Assert.That(Open<PausePanel>(), Is.True);
            yield return Press("Restart");
            yield return Press("Confirm Yes");
            Assert.That(_runner.Battle, Is.Not.SameAs(battle));
            Assert.That(_flow.Screen, Is.EqualTo(GameScreen.Battle));
            Assert.That(_runner.Paused || Open<PausePanel>(), Is.False);

            yield return Wait(AfterFade);
            yield return Tap(Centre("Pause"));
            yield return Press("Home");
            yield return Press("Confirm Yes");
            Assert.That(_flow.Screen, Is.EqualTo(GameScreen.Title));
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Preparing));
            Assert.That(_runner.Paused, Is.False);
        }

        [UnityTest]
        public IEnumerator Pause_panel_does_not_flash_back_after_confirming()
        {
            yield return PressStart();
            _runner.Paused = true;
            yield return Wait(AfterFade);
            CanvasGroup content = Screen<PausePanel>().transform.Find("Safe/Content").GetComponent<CanvasGroup>();
            _flow.OpenSettings();
            yield return Wait(AfterFade);
            Assert.That(content.alpha, Is.Zero, "다른 창이 떠 있으면 감춘다");
            Assert.That(Screen<PausePanel>().GetComponent<CanvasRenderer>().GetAlpha(), Is.Zero, "그늘이 겹쳐 어두워지지 않는다");
            Screen<PausePanel>().Resume.onClick.Invoke();
            Assert.That(_runner.Paused, Is.True, "위에 창이 있으면 계속하기는 듣지 않는다");
            _flow.Back();
            yield return Wait(AfterFade);
            Assert.That(content.alpha, Is.EqualTo(1f));

            yield return Press("Restart");
            yield return Press("Confirm Yes");
            float shown = 0f;
            for (float t = 0f; t < AfterFade; t += Time.unscaledDeltaTime)
            {
                shown = Mathf.Max(shown, content.alpha);
                yield return null;
            }
            Assert.That(shown, Is.Zero, "사라지는 동안 다시 비치지 않는다");
            _runner.Paused = true;
            yield return Wait(AfterFade);
            Assert.That(content.alpha, Is.EqualTo(1f), "다음에 열면 보인다");
        }

        [UnityTest]
        public IEnumerator Loss_shows_the_result_then_a_fresh_battle()
        {
            yield return PressStart();
            var views = Object.FindAnyObjectByType<BattleViews>();
            yield return LoseBattle();
            Assert.That(_flow.Screen, Is.EqualTo(GameScreen.Battle), "마지막 장면을 먼저 보여 준다");
            _flow.HandleAppPause(true);
            _flow.Back();
            Assert.That(_runner.Paused, Is.False, "끝난 전투는 멈추지 않는다");
            yield return Wait(GameFlow.ResultDelay + AfterFade);
            Assert.That(Open<ResultPanel>(), Is.True);
            Assert.That(GameObject.Find("Gate") != null && GameObject.Find("Castle_Won") == null, Is.True);
            _flow.HandleAppPause(true);
            Assert.That(_runner.Paused, Is.False);

            yield return Press("Again");
            yield return null;
            Assert.That(_flow.Screen, Is.EqualTo(GameScreen.Battle));
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Preparing));
            Assert.That(_runner.Battle.Towers, Is.Empty);
            Assert.That(views.EnemyCount + views.FinishingCount + views.BurstCount + views.ProjectileCount + views.FireCount, Is.Zero);
            int leftovers = Object.FindObjectsByType<EnemyView>().Length + Object.FindObjectsByType<TowerView>().Length + Object.FindObjectsByType<ProjectileView>().Length
                + Object.FindObjectsByType<FireView>().Length + Object.FindObjectsByType<BoneBurst>().Length;
            Assert.That(leftovers, Is.Zero, "화면에 남은 것이 없다");
            yield return Wait(GameFlow.ResultDelay + 0.3f);
            Assert.That(_flow.Screen, Is.EqualTo(GameScreen.Battle), "지난 결과가 다시 뜨지 않는다");
            yield return Tap(Centre("Next Wave"));
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Fighting));
        }

        [UnityTest]
        public IEnumerator Back_closes_the_topmost_thing_first()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            IEnumerator Back()
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                yield return null;
            }
            bool quit = false;
            _flow.Quit = () => quit = true;

            yield return Back();
            Assert.That(Open<ConfirmDialog>(), Is.True, "시작 화면: 끝낼지 묻는다");
            _flow.StartBattle();
            Assert.That(_flow.Screen, Is.EqualTo(GameScreen.Title), "묻는 동안에는 시작하지 않는다");
            yield return Back();
            Assert.That(Open<ConfirmDialog>() || quit, Is.False);

            yield return PressStart();
            _runner.Battle.TryPlace(TowerKind.Archer, Spot, out Tower tower);
            _menu.Open(tower);
            yield return Back();
            Assert.That(_menu.IsOpen || _runner.Paused, Is.False, "타워 메뉴만 닫는다");
            yield return DragStart(1, "Archer Card", new Vec2(0f, 1.7f));
            Assert.That(_placement.Active, Is.True);
            yield return Back();
            Assert.That(_placement.Active || _runner.Paused, Is.False, "끌기만 취소한다");
            yield return Touch(1, TouchPhase.Ended, FingerFor(new Vec2(0f, 1.7f)));
            Assert.That(_runner.Battle.Towers.Count, Is.EqualTo(1));

            yield return Back();
            Assert.That(Open<PausePanel>(), Is.True);
            yield return Press("Pause Settings");
            Assert.That(Open<SettingsPanel>(), Is.True);
            yield return Back();
            Assert.That(Open<SettingsPanel>(), Is.False);
            Assert.That(Open<PausePanel>(), Is.True);
            yield return Press("Home");
            yield return Back();
            Assert.That(Open<ConfirmDialog>(), Is.False);
            Assert.That(Open<PausePanel>(), Is.True);
            yield return Back();
            Assert.That(_runner.Paused || Open<PausePanel>(), Is.False, "일시정지에서는 계속한다");

            _flow.Back();
            yield return Press("Home");
            yield return Press("Confirm Yes");
            yield return Back();
            yield return Press("Confirm Yes");
            Assert.That(quit, Is.True);
            InputSystem.RemoveDevice(keyboard);
        }

        [UnityTest]
        public IEnumerator Leaving_the_app_pauses_only_a_battle()
        {
            _flow.HandleAppPause(true);
            _flow.HandleAppPause(false);
            yield return null;
            Assert.That(_runner.Paused || Open<PausePanel>(), Is.False, "시작 화면");
            yield return PressStart();
            _flow.HandleAppPause(true);
            _flow.HandleAppPause(false);
            yield return null;
            Assert.That(_runner.Paused && Open<PausePanel>(), Is.True, "돌아오면 일시정지 화면이 있다");
        }

        [UnityTest]
        public IEnumerator Settings_change_at_once_and_are_shown_again()
        {
            GameSettings.HighQuality = true;
            yield return Press("Title Settings");
            yield return Wait(AfterFade);
            var music = GameObject.Find(Strings.Music + " Slider").GetComponent<Slider>();
            Vector2 knob = music.handleRect.position;
            Vector3[] corners = new Vector3[4];
            ((RectTransform)music.transform).GetWorldCorners(corners);
            yield return Touch(1, TouchPhase.Began, knob);
            yield return Touch(1, TouchPhase.Moved, new Vector2(corners[0].x - 30f, knob.y));
            yield return Touch(1, TouchPhase.Ended, new Vector2(corners[0].x - 30f, knob.y));
            Assert.That(GameSettings.Music, Is.Zero);
            yield return Tap(Centre("Haptics Switch"));
            Assert.That(GameSettings.Haptics, Is.False);
            yield return Tap(Centre("Quality Switch"));
            Assert.That(GameSettings.HighQuality, Is.False);
            Assert.That(QualitySettings.renderPipeline.name, Is.EqualTo("URP_Low"));
            yield return Tap(Centre("Quality Switch"));
            Assert.That(QualitySettings.renderPipeline.name, Is.EqualTo("URP_High"));
            yield return Tap(Centre("Close Settings"));
            Assert.That(Open<SettingsPanel>(), Is.False);

            GameSettings.Reload();
            yield return Press("Title Settings");
            Assert.That(music.value, Is.Zero);
            Assert.That(GameObject.Find("Haptics Switch").GetComponent<UiSwitch>().On, Is.False);
        }
    }
}
#endif
