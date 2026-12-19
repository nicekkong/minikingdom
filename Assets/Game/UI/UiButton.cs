using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MiniKingdom.Game
{
    /// <summary>누르면 살짝 작아지는 버튼. 흐려져 있어도 눌리므로, 왜 안 되는지 알려 줄 수 있다.</summary>
    public class UiButton : Button
    {
        /// <summary>48dp. 기준 화면 높이 1080이 가장 작은 폰의 360dp일 때의 크기다.</summary>
        public const float MinTouch = 144f;
        const float PressedScale = 0.92f;
        const float ScaleSpeed = 1.6f; // 초당 배율 변화
        static readonly Color DimmedTint = new Color(.56f, .52f, .50f);

        Graphic[] _graphics;
        float _scale = 1f;
        bool _dimmed;

        /// <summary>마지막으로 누르기 시작한 때(Time.unscaledTime). 뗀 때가 아니다.</summary>
        public float PressedAt { get; private set; } = float.NegativeInfinity;

        public bool Dimmed
        {
            get => _dimmed;
            set
            {
                if (_dimmed == value) return;
                _dimmed = value;
                ApplyTint();
            }
        }

        public override void OnPointerDown(PointerEventData pointer)
        {
            base.OnPointerDown(pointer);
            PressedAt = Time.unscaledTime;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (_dimmed) ApplyTint();
        }

        // 비쳐 보이게 하면 글이 읽기 어려워지므로 어둡게만 한다.
        void ApplyTint()
        {
            if (_graphics == null) _graphics = GetComponentsInChildren<Graphic>(true);
            foreach (Graphic graphic in _graphics) graphic.canvasRenderer.SetColor(_dimmed ? DimmedTint : Color.white);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            SetScale(1f);
        }

        void Update()
        {
            float target = IsPressed() ? PressedScale : 1f;
            if (_scale != target) SetScale(Mathf.MoveTowards(_scale, target, ScaleSpeed * Time.unscaledDeltaTime));
        }

        void SetScale(float scale)
        {
            _scale = scale;
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
