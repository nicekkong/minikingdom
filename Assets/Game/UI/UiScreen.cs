using UnityEngine;
using UnityEngine.UI;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 짧게 나타나고 사라지는 화면. 열리는 순간부터 뒤쪽 입력을 막고, 닫히는 순간 바로 풀어 준다.
    /// 게임이 멈춰 있어도 움직이도록 실제 시간을 쓴다.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class UiScreen : MonoBehaviour
    {
        public const float FadeSeconds = 0.18f;
        /// <summary>열린 뒤 이 시간(초)이 지나야 버튼이 눌린다. 앞 화면을 두 번 누른 것이 새 화면의 버튼을 누르지 않게 한다.</summary>
        public const float InputGuard = 0.3f;
        /// <summary>한 프레임이 오래 걸려도 움직임은 이만큼(초)까지만 나아간다.</summary>
        public const float LongestStep = 0.05f;
        const float SmallScale = 0.9f;

        [Tooltip("나타날 때 살짝 커지는 부분. 없으면 흐려지기만 한다")]
        [SerializeField] RectTransform _content;
        [Tooltip("뒤를 어둡게 덮는 그늘. 위에 다른 창이 뜨면 걷는다")]
        [SerializeField] Graphic _shade;

        CanvasGroup _group, _contentGroup;
        float _shown, _openFor, _visible = 1f;
        bool _covered;

        public bool IsOpen { get; private set; }

        /// <summary>여닫는다. 이미 그 상태면 아무 일도 없다. instant면 움직임 없이 바로 끝난다.</summary>
        public void Show(bool open, bool instant = false)
        {
            if (open != IsOpen)
            {
                IsOpen = open;
                _openFor = 0f;
                if (open)
                {
                    if (_shown <= 0f)
                    {
                        _covered = false;
                        _visible = 1f;
                    }
                    gameObject.SetActive(true);
                    Opened();
                }
                else Closed();
            }
            else if (!instant) return;
            if (instant)
            {
                _shown = open ? 1f : 0f;
                _visible = _covered ? 0f : 1f;
                _openFor = InputGuard;
            }
            Step(0f);
        }

        /// <summary>위에 다른 창이 떠 있는 동안 내용과 그늘을 감춘다. 창도 어둠도 겹치지 않게 하며, 뒤쪽 입력은 계속 막는다.</summary>
        public void Cover(bool covered) => _covered = covered;

        protected virtual void Opened() { }

        protected virtual void Closed() { }

        protected virtual void Update() => Step(Mathf.Min(Time.unscaledDeltaTime, LongestStep));

        void Step(float deltaTime)
        {
            if (_group == null) _group = GetComponent<CanvasGroup>();
            if (IsOpen) _openFor += deltaTime;
            _shown = Mathf.MoveTowards(_shown, IsOpen ? 1f : 0f, deltaTime / FadeSeconds);
            _group.alpha = _shown;
            _group.blocksRaycasts = IsOpen;
            _group.interactable = IsOpen && _openFor >= InputGuard;
            if (_content != null)
            {
                float rest = 1f - _shown;
                float scale = Mathf.LerpUnclamped(SmallScale, 1f, 1f - rest * rest * (1f - 1.8f * _shown)); // 끝에서 살짝 넘쳤다 돌아온다
                _content.localScale = new Vector3(scale, scale, 1f);
                if (_contentGroup == null) _contentGroup = _content.GetComponent<CanvasGroup>();
                _visible = Mathf.MoveTowards(_visible, _covered ? 0f : 1f, deltaTime / FadeSeconds);
                _contentGroup.alpha = _visible;
                if (_shade != null) _shade.canvasRenderer.SetAlpha(_visible);
            }
            if (!IsOpen && _shown <= 0f && gameObject.activeSelf) gameObject.SetActive(false);
        }
    }
}
