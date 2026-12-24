using UnityEngine;
using UnityEngine.UI;

namespace MiniKingdom.Game
{
    /// <summary>시작 화면. 판 위에 제목과 시작 버튼, 저장이 있으면 이어 하기 버튼을 띄운다.</summary>
    public class StartPanel : UiScreen
    {
        [SerializeField] UiButton _play;
        [Tooltip("이어 할 저장이 있을 때만 보인다")]
        [SerializeField] UiButton _continue;
        [SerializeField] UiButton _settings;
        [SerializeField] RectTransform _playPulse;
        [SerializeField] Image _glow;
        [SerializeField] RectTransform _logo;

        Vector2 _logoRest;
        float _time;

        public UiButton Play => _play;
        public UiButton Continue => _continue;
        public UiButton Settings => _settings;

        void Awake() => _logoRest = _logo.anchoredPosition;

        public void ShowContinue(bool shown)
        {
            if (_continue.gameObject.activeSelf != shown) _continue.gameObject.SetActive(shown);
        }

        protected override void Update()
        {
            base.Update();
            _time += Time.unscaledDeltaTime;
            float beat = 0.5f - 0.5f * Mathf.Cos(_time * 3.2f);
            float scale = 1f + 0.03f * beat;
            _playPulse.localScale = new Vector3(scale, scale, 1f);
            _glow.color = new Color(1f, 1f, 1f, 0.5f + 0.5f * beat);
            _logo.anchoredPosition = _logoRest + new Vector2(0f, 6f * Mathf.Sin(_time * 1.3f));
        }
    }
}
