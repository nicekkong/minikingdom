using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniKingdom.Game
{
    /// <summary>좌우로 움직이는 손잡이가 있는 스위치. 글과 색, 손잡이 자리로 켜짐을 함께 보여 준다.</summary>
    [RequireComponent(typeof(UiButton))]
    public class UiSwitch : MonoBehaviour
    {
        const float SlideSeconds = 0.12f;

        [SerializeField] RectTransform _knob;
        [SerializeField] Image _track;
        [SerializeField] Sprite _onTrack;
        [SerializeField] Sprite _offTrack;
        [SerializeField] TMP_Text _label;
        [SerializeField] bool _quality; // 글이 켬과 끔 대신 높음과 낮음

        float _travel;
        float _at;

        public bool On { get; private set; }

        public event Action<bool> Toggled;

        void Awake() => GetComponent<UiButton>().onClick.AddListener(() =>
        {
            Set(!On, false);
            Toggled?.Invoke(On);
        });

        public void Set(bool on, bool instant)
        {
            if (_travel == 0f) _travel = Mathf.Abs(_knob.anchoredPosition.x);
            On = on;
            _track.sprite = on ? _onTrack : _offTrack;
            _label.text = _quality ? Strings.Quality(on) : Strings.OnOff(on);
            _label.rectTransform.anchoredPosition = new Vector2(on ? -_travel * 0.6f : _travel * 0.6f, _label.rectTransform.anchoredPosition.y);
            if (instant) Slide(1f);
        }

        void Update() => Slide(Time.unscaledDeltaTime / SlideSeconds);

        void Slide(float step)
        {
            if (_travel == 0f) return;
            _at = Mathf.MoveTowards(_at, On ? 1f : -1f, step * 2f);
            _knob.anchoredPosition = new Vector2(_at * _travel, _knob.anchoredPosition.y);
        }
    }
}
