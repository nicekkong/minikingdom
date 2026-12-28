using System;
using MiniKingdom.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MiniKingdom.Game
{
    public enum GameScreen { Title, MapSelect, Battle, Result }

    /// <summary>
    /// 시작 화면, 지도 고르기, 전투, 결과의 흐름. 지금 어디인지는 Screen 하나로, 멈췄는지는 BattleRunner.Paused 하나로만 안다.
    /// 보이는 화면은 매번 그 둘에서 정한다. 고른 지도는 따로 들고 있지 않고 BattleRunner의 전투 지도가 곧 그것이다.
    /// </summary>
    public class GameFlow : MonoBehaviour
    {
        /// <summary>마지막 장면을 볼 수 있게 전투가 끝나고 이만큼(초) 뒤에 결과를 띄운다.</summary>
        public const float ResultDelay = 1.2f;

        [SerializeField] BattleRunner _runner;
        [SerializeField] PlacementController _placement;
        [SerializeField] TowerMenu _menu;
        [SerializeField] HeroController _heroes;
        [SerializeField] RallyController _rally;
        [SerializeField] BoardSet _boards;
        [Header("화면")]
        [SerializeField] UiScreen _hud;
        [SerializeField] StartPanel _title;
        [SerializeField] MapSelectPanel _maps;
        [SerializeField] PausePanel _pause;
        [SerializeField] ResultPanel _result;
        [SerializeField] SettingsPanel _settings;
        [SerializeField] ConfirmDialog _confirm;

        float _sinceEnd;
        int _sleep; // 마지막으로 정한 값. 0은 아직 정하지 않았다는 뜻이다

        public GameScreen Screen { get; private set; } = GameScreen.Title;

        /// <summary>게임을 끝낸다. 테스트에서 바꿔 끼운다.</summary>
        internal Action Quit = Application.Quit;

        void Awake()
        {
            _title.Play.onClick.AddListener(OpenMaps);
            _title.Continue.onClick.AddListener(ContinueBattle);
            _title.Settings.onClick.AddListener(OpenSettings);
            _maps.Back.onClick.AddListener(CloseMaps);
            for (int i = 0; i < _maps.Cards.Count; i++)
            {
                string id = MapCatalog.All[i].Id;
                _maps.Cards[i].onClick.AddListener(() => StartBattle(id));
            }
            _pause.Resume.onClick.AddListener(Resume);
            _pause.Restart.onClick.AddListener(() => _confirm.Ask(Strings.AskRestart, Strings.ProgressIsLost, Strings.Restart, PlayAgain));
            _pause.Settings.onClick.AddListener(OpenSettings);
            _pause.Home.onClick.AddListener(() => _confirm.Ask(Strings.AskHome, Strings.ProgressIsLost, Strings.Leave, GoHome));
            _result.Again.onClick.AddListener(PlayAgain);
            _result.Home.onClick.AddListener(GoHome);
            _settings.Close.onClick.AddListener(() => _settings.Show(false));
            ShowLaunchBoard();
            Sync(true);
        }

        // 앱을 켜면 이어 할 판이 있을 때만 이어 하기가 나오고, 시작 화면 뒤에는 그 판의 지도가 보인다.
        void ShowLaunchBoard()
        {
            bool saved = SaveSlot.TryLoad(out BattleSave save);
            if (saved && _runner.Map.Id != save.MapId) _runner.Begin(MapCatalog.Find(save.MapId).Create());
            _boards.Show(_runner.Map.Id);
            _title.ShowContinue(saved);
        }

        void Update()
        {
            // 안드로이드의 뒤로 가기는 Esc로 온다.
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Back();
            Step(Mathf.Min(Time.unscaledDeltaTime, UiScreen.LongestStep));
        }

        internal void Step(float deltaTime)
        {
            if (Screen == GameScreen.Battle && _runner.Finished)
            {
                _sinceEnd += deltaTime;
                if (_sinceEnd >= ResultDelay) Screen = GameScreen.Result;
            }
            Sync(false);
        }

        internal void Sync(bool instant)
        {
            _hud.Show(Screen == GameScreen.Battle, instant);
            _title.Show(Screen == GameScreen.Title, instant);
            _maps.Show(Screen == GameScreen.MapSelect, instant);
            _pause.Show(Screen == GameScreen.Battle && _runner.Paused, instant);
            _result.Show(Screen == GameScreen.Result, instant);
            // 다시 하기나 그만두기를 고르면 일시정지도 함께 닫히므로, 사라지는 동안 다시 드러내지 않는다.
            if (AskingOrSetting || _pause.IsOpen) _pause.Cover(AskingOrSetting);
            KeepScreenOn(Screen == GameScreen.Battle && !_runner.Paused);
        }

        // 전투는 손대지 않고 보기만 할 때가 많다. 그동안 화면이 꺼지면 안 된다.
        void KeepScreenOn(bool on)
        {
            int sleep = on ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
            if (_sleep == sleep) return;
            _sleep = sleep;
            UnityEngine.Screen.sleepTimeout = sleep;
        }

        bool AskingOrSetting => _settings.IsOpen || _confirm.IsOpen;

        // ---- 흐름 ----

        /// <summary>시작 화면 뒤에 보이던 지도로 새 판을 시작한다.</summary>
        internal void StartBattle() => StartBattle(_runner.Map.Id);

        /// <summary>
        /// 그 지도로 새 판을 시작한다. 시작 화면 뒤의 판은 늘 막 연 판이므로, 같은 지도면 그 판을 그대로 쓴다.
        /// </summary>
        internal void StartBattle(string mapId)
        {
            if (AskingOrSetting) return;
            SaveSlot.Clear(); // 새 판을 시작하면 지난 저장은 버린다.
            _title.ShowContinue(false);
            if (_runner.Map.Id != mapId) _runner.Begin(MapCatalog.Find(mapId).Create());
            _boards.Show(mapId);
            Go(GameScreen.Battle);
        }

        /// <summary>저장한 판을 그 지도 위에서 잇는다. 이을 수 없으면 저장을 버리고 이어 하기 없이 시작 화면에 남는다.</summary>
        internal void ContinueBattle()
        {
            if (AskingOrSetting) return;
            if (SaveSlot.TryLoad(out BattleSave save) && _runner.Resume(MapCatalog.Find(save.MapId).Create(), save))
            {
                _title.ShowContinue(false);
                _boards.Show(save.MapId);
                Go(GameScreen.Battle);
                return;
            }
            SaveSlot.Clear();
            _title.ShowContinue(false);
        }

        internal void OpenMaps()
        {
            if (AskingOrSetting) return;
            Go(GameScreen.MapSelect);
        }

        void CloseMaps() => Go(GameScreen.Title);

        void Resume()
        {
            if (AskingOrSetting) return;
            _runner.Paused = false;
            Sync(false);
        }

        internal void PlayAgain()
        {
            SaveSlot.Clear();
            _runner.Restart();
            Go(GameScreen.Battle);
        }

        // 시작 화면 뒤에는 늘 마지막에 고른 지도의 빈 판이 보이고, 다음 전투도 그 판에서 시작한다.
        internal void GoHome()
        {
            SaveSlot.Clear();
            _title.ShowContinue(false);
            _runner.Restart();
            Go(GameScreen.Title);
        }

        void Go(GameScreen screen)
        {
            Screen = screen;
            _sinceEnd = 0f;
            Sync(false);
        }

        internal void OpenSettings() => _settings.Show(true);

        /// <summary>뒤로 가기. 맨 위에 있는 것부터 하나씩 닫는다.</summary>
        internal void Back()
        {
            if (_confirm.IsOpen) _confirm.Show(false);
            else if (_settings.IsOpen) _settings.Show(false);
            else if (Screen == GameScreen.Title) _confirm.Ask(Strings.AskQuit, Strings.SeeYou, Strings.Quit, () => Quit());
            else if (Screen == GameScreen.MapSelect) CloseMaps();
            else if (Screen == GameScreen.Result) GoHome();
            else if (_runner.Paused) Resume();
            else if (_heroes.Mode != HeroMode.None) _heroes.Dismiss(); // 카드, 세우기, 고르기, 조준을 그만둔다
            else if (_rally.Active) _rally.Cancel(); // 집합 장소 고르기만 그만두고 메뉴는 남긴다
            else if (_menu.IsOpen) _menu.Close();
            else if (_placement.Active) _placement.Cancel();
            else if (!_runner.Finished) _runner.Paused = true;
        }

        // ---- 앱 전환 ----

        // 편집기와 컴퓨터에서는 다른 창을 눌러도 멈추지 않는다.
        void OnApplicationPause(bool paused)
        {
            if (Application.isMobilePlatform) HandleAppPause(paused);
        }

        // 알림창을 내리거나 화면을 나눠 쓰면 뒤로 가지 않고 포커스만 잃는다.
        void OnApplicationFocus(bool focused)
        {
            if (Application.isMobilePlatform) HandleAppPause(!focused);
        }

        /// <summary>전투 중일 때만 멈춘다. 시작 화면과 결과 화면에는 멈출 것이 없다.</summary>
        internal void HandleAppPause(bool paused)
        {
            if (paused) GameSettings.Save();
            if (Screen == GameScreen.Battle) _runner.HandleAppPause(paused);
        }
    }
}
