using MiniKingdom.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MiniKingdom.Game
{
    /// <summary>목숨, 금화, 웨이브, 배속, 멈춤, 다음 웨이브. 글은 값이 바뀔 때만 다시 쓴다.</summary>
    public class Hud : MonoBehaviour
    {
        const float ShakeSeconds = 0.4f;
        const float ShakeDistance = 12f;
        const float HintSeconds = 3f;

        static readonly Color DeniedColor = new Color(1f, .45f, .36f);

        [SerializeField] BattleRunner _runner;
        [SerializeField] PlacementController _placement;
        [SerializeField] TMP_Text _lives;
        [SerializeField] TMP_Text _gold;
        [SerializeField] RectTransform _goldGroup;
        [SerializeField] TMP_Text _wave;
        [Header("오른쪽 위")]
        [SerializeField] UiButton _speed;
        [SerializeField] TMP_Text _speedText;
        [SerializeField] Image _speedIcon;
        [SerializeField] Sprite _speedOne;
        [SerializeField] Sprite _speedTwo;
        [SerializeField] UiButton _pause;
        [SerializeField] Image _pauseIcon;
        [SerializeField] Sprite _pauseSprite;
        [SerializeField] Sprite _playSprite;
        [Header("다음 웨이브")]
        [SerializeField] UiButton _next;
        [SerializeField] GameObject _startFace;
        [SerializeField] GameObject _countdownFace;
        [SerializeField] RectTransform _startPulse;
        [SerializeField] Image _glow;
        [SerializeField] TMP_Text _seconds;
        [SerializeField] TMP_Text _bonus;
        [SerializeField] GameObject _hint;

        Color _goldColor;
        Vector2 _goldRest;
        bool _ready;
        int _shownLives, _shownGold, _shownWave, _shownWaves, _shownSpeed, _shownSeconds, _shownBonus;
        bool _shownPaused;
        float _shakeLeft, _hintLeft, _pulseTime;

        void Awake()
        {
            _speed.onClick.AddListener(() => _runner.Speed = _runner.Speed == 1 ? 2 : 1);
            _pause.onClick.AddListener(() => _runner.Paused = !_runner.Paused);
            _next.onClick.AddListener(CallNextWave);
        }

        /// <summary>다음 웨이브를 부른다. 멈춰 있는 동안에는 아무 일도 없다.</summary>
        internal void CallNextWave()
        {
            if (!_runner.Paused) _runner.Battle.StartNextWave();
        }

        void Start()
        {
            // 손끝의 작은 떨림을 끌기로 보지 않는다(약 1.5mm).
            if (EventSystem.current != null) EventSystem.current.pixelDragThreshold = Mathf.Max(10, Mathf.RoundToInt(Screen.dpi * 0.06f));
        }

        void Update() => Refresh(Time.unscaledDeltaTime);

        /// <summary>금화가 모자랄 때 금화 표시를 흔든다.</summary>
        public void DenyGold() => _shakeLeft = ShakeSeconds;

        public void ShowDragHint() => _hintLeft = HintSeconds;

        public void Refresh(float deltaTime)
        {
            Prepare();
            Battle battle = _runner.Battle;
            if (Changed(ref _shownLives, battle.Lives)) _lives.text = Strings.Number(battle.Lives);
            if (Changed(ref _shownGold, battle.Gold)) _gold.text = Strings.Number(battle.Gold);
            int wave = Mathf.Max(1, battle.WavesStarted);
            if (Changed(ref _shownWave, wave) | Changed(ref _shownWaves, _runner.WaveCount)) _wave.text = Strings.Wave(wave, _shownWaves);
            if (Changed(ref _shownSpeed, _runner.Speed))
            {
                _speedText.text = Strings.Speed(_shownSpeed);
                _speedIcon.sprite = _shownSpeed == 1 ? _speedOne : _speedTwo;
            }
            if (_shownPaused != _runner.Paused)
            {
                _shownPaused = _runner.Paused;
                _pauseIcon.sprite = _shownPaused ? _playSprite : _pauseSprite;
            }
            RefreshNext(battle, deltaTime);
            RefreshHint(battle, deltaTime);
            ShakeGold(deltaTime);
        }

        void Prepare()
        {
            if (_ready) return;
            _ready = true;
            _goldColor = _gold.color;
            _goldRest = _goldGroup.anchoredPosition;
            _shownLives = _shownGold = _shownWave = _shownWaves = _shownSpeed = _shownSeconds = _shownBonus = -1;
        }

        static bool Changed(ref int shown, int value)
        {
            if (shown == value) return false;
            shown = value;
            return true;
        }

        void RefreshNext(Battle battle, float deltaTime)
        {
            bool preparing = battle.State == BattleState.Preparing;
            bool waiting = battle.State == BattleState.Intermission;
            SetActive(_next.gameObject, preparing || waiting);
            _next.Dimmed = _runner.Paused;
            SetActive(_startFace, preparing);
            SetActive(_countdownFace, waiting);
            if (waiting)
            {
                int seconds = Mathf.CeilToInt(battle.Countdown);
                if (Changed(ref _shownSeconds, seconds)) _seconds.text = Strings.Seconds(seconds);
                if (Changed(ref _shownBonus, battle.EarlyCallBonus)) _bonus.text = Strings.Bonus(battle.EarlyCallBonus);
            }
            if (!preparing) return;
            _pulseTime += deltaTime;
            float beat = 0.5f - 0.5f * Mathf.Cos(_pulseTime * 3.6f);
            float scale = 1f + 0.035f * beat;
            _startPulse.localScale = new Vector3(scale, scale, 1f);
            Color glow = _glow.color;
            glow.a = 0.55f + 0.45f * beat;
            _glow.color = glow;
        }

        // 첫 타워를 세우기 전에는 늘, 그 뒤에는 카드를 짧게 눌렀을 때만 잠깐 보인다.
        void RefreshHint(Battle battle, float deltaTime)
        {
            _hintLeft = Mathf.Max(0f, _hintLeft - deltaTime);
            bool firstTime = battle.State == BattleState.Preparing && battle.Towers.Count == 0;
            SetActive(_hint, !_placement.Active && (firstTime || _hintLeft > 0f));
        }

        void ShakeGold(float deltaTime)
        {
            if (_shakeLeft <= 0f) return;
            _shakeLeft = Mathf.Max(0f, _shakeLeft - deltaTime);
            float strength = _shakeLeft / ShakeSeconds;
            _goldGroup.anchoredPosition = _goldRest + new Vector2(Mathf.Sin(_shakeLeft * 55f) * ShakeDistance * strength, 0f);
            _gold.color = Color.Lerp(_goldColor, DeniedColor, strength > 0f ? 1f : 0f);
        }

        static void SetActive(GameObject go, bool active)
        {
            if (go.activeSelf != active) go.SetActive(active);
        }
    }
}
