using System;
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

        /// <summary>해 줄 수 없다고 알리는 붉은 글 색. 카드 말풍선의 모자란 가격도 이 색이다.</summary>
        public static readonly Color DeniedColor = new Color(1f, .45f, .36f);

        [SerializeField] BattleRunner _runner;
        [SerializeField] PlacementController _placement;
        [SerializeField] TowerInfoBubble _bubble;
        [SerializeField] HeroController _heroes;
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
        [Header("다음 웨이브")]
        [SerializeField] UiButton _next;
        [SerializeField] GameObject _startFace;
        [SerializeField] GameObject _countdownFace;
        [SerializeField] RectTransform _startPulse;
        [SerializeField] Image _glow;
        [SerializeField] TMP_Text _seconds;
        [SerializeField] TMP_Text _bonus;
        [SerializeField] GameObject _hint;
        [Tooltip("금광이나 훈련소를 더 지을 수 없다고 알리는 쪽지")]
        [SerializeField] RectTransform _limitNote;
        [SerializeField] TMP_Text _limitText;

        Color _goldColor;
        Vector2 _goldRest, _noteRest;
        bool _ready;
        int _shownLives, _shownGold, _shownWave, _shownWaves, _shownSpeed, _shownSeconds, _shownBonus;
        float _shakeLeft, _noteLeft, _pulseTime;
        TowerKind _limitKind = TowerKind.Mine; // 쪽지가 알리는 종류

        void Awake()
        {
            _speed.onClick.AddListener(() => _runner.Speed = _runner.Speed == 1 ? 2 : 1);
            _pause.onClick.AddListener(() => { if (!_runner.Finished) _runner.Paused = true; });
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
        public void DenyGold()
        {
            _shakeLeft = ShakeSeconds;
            Denied?.Invoke();
        }

        /// <summary>금광이나 훈련소가 다 서 있을 때 까닭을 적은 쪽지를 흔들며 잠깐 띄운다.</summary>
        public void DenyLimit(TowerKind kind)
        {
            _limitKind = kind;
            _limitText.text = Strings.Problem(TowerCard.LimitOf(kind));
            _noteLeft = HintSeconds;
            Denied?.Invoke();
        }

        /// <summary>누른 일을 해 줄 수 없다고 거절 소리만 낸다. 영웅을 길이 아닌 곳에 세우거나 유성을 원 밖에 떨어뜨리려 할 때.</summary>
        public void Deny() => Denied?.Invoke();

        /// <summary>카드나 버튼이 누른 일을 해 줄 수 없었다.</summary>
        public event Action Denied;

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
            RefreshNext(battle, deltaTime);
            RefreshLimitNote(battle, deltaTime);
            RefreshHint(battle);
            ShakeGold(deltaTime);
        }

        void Prepare()
        {
            if (_ready) return;
            _ready = true;
            _goldColor = _gold.color;
            _goldRest = _goldGroup.anchoredPosition;
            _noteRest = _limitNote.anchoredPosition;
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

        // 첫 타워를 세우기 전에만 보인다. 카드 말풍선이 떠 있으면 같은 안내가 말풍선에 있으므로 숨긴다. 영웅 카드가 떠 있으면 그 뒤에 가리므로 숨긴다.
        void RefreshHint(Battle battle)
        {
            bool firstTime = battle.State == BattleState.Preparing && battle.Towers.Count == 0;
            SetActive(_hint, firstTime && !_placement.Active && !_limitNote.gameObject.activeSelf && !_bubble.IsOpen && !_heroes.CardsOpen);
        }

        // 금광이나 훈련소를 팔거나 새 판이 되어 자리가 나면 남은 시간과 상관없이 지운다.
        // 카드 말풍선이 떠 있으면 말풍선이 한도를 알리므로 쪽지는 띄우지 않는다.
        void RefreshLimitNote(Battle battle, float deltaTime)
        {
            _noteLeft = !TowerCard.AtLimit(battle, _limitKind) || _bubble.IsOpen ? 0f : Mathf.Max(0f, _noteLeft - deltaTime);
            SetActive(_limitNote.gameObject, !_placement.Active && _noteLeft > 0f);
            float shake = Mathf.Max(0f, _noteLeft - (HintSeconds - ShakeSeconds));
            _limitNote.anchoredPosition = _noteRest + Shake(shake);
        }

        static Vector2 Shake(float left) => new Vector2(Mathf.Sin(left * 55f) * ShakeDistance * (left / ShakeSeconds), 0f);

        void ShakeGold(float deltaTime)
        {
            if (_shakeLeft <= 0f) return;
            _shakeLeft = Mathf.Max(0f, _shakeLeft - deltaTime);
            float strength = _shakeLeft / ShakeSeconds;
            _goldGroup.anchoredPosition = _goldRest + Shake(_shakeLeft);
            _gold.color = Color.Lerp(_goldColor, DeniedColor, strength > 0f ? 1f : 0f);
        }

        static void SetActive(GameObject go, bool active)
        {
            if (go.activeSelf != active) go.SetActive(active);
        }
    }
}
