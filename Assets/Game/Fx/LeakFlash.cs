using UnityEngine;
using UnityEngine.UI;

namespace MiniKingdom.Game
{
    /// <summary>적이 성에 닿으면 화면 가장자리가 한 번 붉어진다. 잇달아 닿아도 깜빡거리지 않게 쉬는 시간을 둔다.</summary>
    [RequireComponent(typeof(Image))]
    public class LeakFlash : MonoBehaviour
    {
        public const float Seconds = 0.38f;
        /// <summary>이 시간(초) 안에는 다시 번쩍이지 않는다.</summary>
        public const float Rest = 1f;
        const float RiseSeconds = 0.05f;
        const float Strength = 0.9f;

        Image _image;
        float _age = float.MaxValue;

        public bool Visible => gameObject.activeSelf;

        /// <summary>번쩍인다. 방금 번쩍였으면 아무 일도 없고 false.</summary>
        public bool Show()
        {
            if (_age < Rest) return false;
            _age = 0f;
            gameObject.SetActive(true);
            Refresh(0f);
            return true;
        }

        public void Hide()
        {
            _age = float.MaxValue;
            gameObject.SetActive(false);
        }

        /// <summary>꺼져 있을 때도 쉬는 시간을 재야 하므로 밖에서 부른다.</summary>
        public void Refresh(float deltaTime)
        {
            if (_age >= Rest) return;
            _age += deltaTime;
            if (!Visible) return;
            if (_image == null) _image = GetComponent<Image>();
            float fade = 1f - Mathf.Clamp01((_age - RiseSeconds) / (Seconds - RiseSeconds));
            _image.canvasRenderer.SetAlpha(Strength * Mathf.Min(1f, 0.4f + _age / RiseSeconds) * fade);
            if (_age >= Seconds) gameObject.SetActive(false);
        }
    }
}
