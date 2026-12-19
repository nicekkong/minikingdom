using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>노치와 둥근 모서리를 피해 자기 영역을 안전 영역에 맞춘다.</summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeArea : MonoBehaviour
    {
        Rect _safe;
        Vector2 _screen;

        void OnEnable() => Follow();

        void Update() => Follow();

        void Follow()
        {
            var screen = new Vector2(Screen.width, Screen.height);
            if (Screen.safeArea != _safe || screen != _screen) Apply(Screen.safeArea, screen);
        }

        /// <summary>화면 픽셀로 나타낸 안전 영역에 맞춘다.</summary>
        public void Apply(Rect safe, Vector2 screen)
        {
            _safe = safe;
            _screen = screen;
            if (screen.x <= 0f || screen.y <= 0f) return;
            var area = (RectTransform)transform;
            area.anchorMin = new Vector2(safe.xMin / screen.x, safe.yMin / screen.y);
            area.anchorMax = new Vector2(safe.xMax / screen.x, safe.yMax / screen.y);
            area.offsetMin = Vector2.zero;
            area.offsetMax = Vector2.zero;
        }
    }
}
