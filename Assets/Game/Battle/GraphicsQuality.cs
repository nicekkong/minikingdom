using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>화질 설정을 그래픽에 적용한다. 장면이 열릴 때와 설정이 바뀔 때 바로 바뀐다. 뼈 조각 수는 BoneBurst가 맡는다.</summary>
    [DefaultExecutionOrder(-100)]
    public class GraphicsQuality : MonoBehaviour
    {
        // ProjectSetup이 가장 낮은 단계에만 URP_Low를 넣는다. 높음은 안드로이드 기본 단계다.
        internal const int LowLevel = 0, HighLevel = 2;

        [Tooltip("Bloom을 끄는 볼륨. 낮은 화질에서만 켠다")]
        [SerializeField] Behaviour _noBloom;

        /// <summary>안드로이드는 따로 정하지 않으면 30으로 묶는다. 120Hz 화면에서도 60으로 고르게 그린다.</summary>
        internal const int FramesPerSecond = 60;

        bool _applied, _high;

        // 화질 단계의 vSync는 모두 꺼 두어(ProjectSetup) 이 값이 그대로 쓰인다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void SetFrameRate() => Application.targetFrameRate = FramesPerSecond;

        internal void Init(Behaviour noBloom) => _noBloom = noBloom;

        void OnEnable()
        {
            GameSettings.Changed += Apply;
            RememberEditorLevel();
            Apply();
        }

        void OnDisable()
        {
            GameSettings.Changed -= Apply;
            RestoreEditorLevel();
        }

        internal void Apply()
        {
            bool high = GameSettings.HighQuality;
            if (_applied && high == _high) return;
            _applied = true;
            _high = high;
            QualitySettings.SetQualityLevel(high ? HighLevel : LowLevel, true);
            _noBloom.enabled = !high;
        }

#if UNITY_EDITOR
        int _editorLevel;

        // 편집기에서 바꾼 화질 단계는 재생이 끝나도 남으므로 되돌린다.
        void RememberEditorLevel() => _editorLevel = QualitySettings.GetQualityLevel();

        void RestoreEditorLevel()
        {
            QualitySettings.SetQualityLevel(_editorLevel, true);
            _applied = false;
        }
#else
        void RememberEditorLevel() { }
        void RestoreEditorLevel() { }
#endif
    }
}
