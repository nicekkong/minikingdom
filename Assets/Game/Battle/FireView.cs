using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>땅에 남은 불: 그을린 자리와 일렁이는 불꽃.</summary>
    public class FireView : MonoBehaviour
    {
        const float GrowSeconds = 0.18f;
        const float FadeSeconds = 0.45f;

        [Tooltip("불꽃 묶음. 서로 엇갈려 일렁인다.")]
        [SerializeField] Transform[] _flames = new Transform[0];

        float _radius;
        float _age;

        public void Show(FirePatch patch)
        {
            _radius = patch.Radius;
            _age = 0f;
            transform.SetPositionAndRotation(new Vector3(patch.Position.X, 0f, patch.Position.Y), Quaternion.identity);
            Refresh(patch, 0f);
        }

        public void Refresh(FirePatch patch, float deltaTime)
        {
            _age += deltaTime;
            float strength = Mathf.Clamp01(_age / GrowSeconds) * Mathf.Clamp01(patch.TimeLeft / FadeSeconds);
            float size = _radius * Mathf.Lerp(0.6f, 1f, strength);
            transform.localScale = new Vector3(size, 1f, size);
            for (int i = 0; i < _flames.Length; i++)
            {
                float phase = _age * (9f + 2.3f * i) + i * 2.1f;
                float height = strength * (1f + 0.22f * Mathf.Sin(phase) + 0.10f * Mathf.Sin(phase * 2.7f));
                _flames[i].localScale = new Vector3(1f, Mathf.Max(0.01f, height), 1f);
                _flames[i].localRotation = Quaternion.Euler(0f, 5f * Mathf.Sin(phase * 0.6f), 0f);
            }
        }
    }
}
