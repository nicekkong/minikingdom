using System.Collections.Generic;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 화면 비율이 바뀌어도 길과 성이 HUD와 타워 카드 사이에 들어오게 카메라 위치를 맞춘다.
    /// 각도와 시야각은 그대로 두고 거리만 바꾼다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class BattleCamera : MonoBehaviour
    {
        public const float MaxShake = 0.25f;
        const float ShakeFrequency = 22f;

        struct ActiveShake
        {
            public float Strength;
            public float Duration;
            public float Remaining;
        }

        [Tooltip("항상 보여야 하는 점(월드 좌표)")]
        [SerializeField] Vector3[] _framePoints = new Vector3[0];
        [Tooltip("위쪽 HUD가 가리는 화면 비율")]
        [SerializeField] float _topInset = 0.12f;
        [Tooltip("아래쪽 타워 카드가 가리는 화면 비율")]
        [SerializeField] float _bottomInset = 0.18f;
        [Tooltip("좌우 여백 비율")]
        [SerializeField] float _sideInset = 0.02f;

        readonly List<ActiveShake> _shakes = new List<ActiveShake>();
        Camera _camera;
        Vector3 _restPosition;
        float _fittedAspect;
        float _shakeTime;

        /// <summary>흔들림이 없을 때의 위치.</summary>
        public Vector3 RestPosition => _restPosition;

        /// <summary>지금 맞추고 있는 점. 지도를 바꾸면 BoardSet이 그 판의 점으로 바꾼다.</summary>
        public IReadOnlyList<Vector3> FramePoints => _framePoints;

        Camera Cam
        {
            get
            {
                if (_camera == null) _camera = GetComponent<Camera>();
                return _camera;
            }
        }

        /// <summary>항상 보여야 하는 점을 바꾸고 바로 다시 맞춘다. 흔들리던 중이면 새 자리를 기준으로 계속 흔들린다.</summary>
        public void SetFrame(Vector3[] points)
        {
            _framePoints = points;
            Fit(Cam.aspect);
        }

        /// <summary>화면을 잠깐 흔든다. 여러 번 겹쳐도 합친 세기는 <see cref="MaxShake"/>를 넘지 않는다.</summary>
        public void Shake(float strength, float seconds)
        {
            if (strength <= 0f || seconds <= 0f) return;
            _shakes.Add(new ActiveShake { Strength = strength, Duration = seconds, Remaining = seconds });
        }

        /// <summary>남은 흔들림을 모두 없애고 바로 멈춘 위치로 돌아간다.</summary>
        public void StopShake()
        {
            if (_shakes.Count == 0) return;
            _shakes.Clear();
            Step(0f);
        }

        void OnEnable() => Fit(Cam.aspect);

        void LateUpdate()
        {
            if (!Mathf.Approximately(Cam.aspect, _fittedAspect)) Fit(Cam.aspect);
            Step(Time.deltaTime);
        }

        /// <summary>모든 점이 안전 영역에 들어오는 가장 가까운 위치를 바로 계산한다.</summary>
        public void Fit(float aspect)
        {
            _fittedAspect = aspect;
            if (_framePoints.Length == 0)
            {
                _restPosition = transform.position;
                return;
            }

            // 화면 가장자리를 깊이 1에서의 기울기로 나타낸다.
            float tanY = Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float tanX = tanY * aspect;
            float left = -tanX * (1f - 2f * _sideInset), right = -left;
            float bottom = tanY * (2f * _bottomInset - 1f);
            float top = tanY * (1f - 2f * _topInset);

            // 깊이 z에 있는 점 x가 보이려면 left*(z-cz) <= x-cx <= right*(z-cz) 이다.
            // 이 조건을 모두 만족하는 가장 큰 cz(가장 가까운 거리)를 구한다.
            float lowX = float.MinValue, highX = float.MaxValue;
            float lowY = float.MinValue, highY = float.MaxValue;
            Quaternion toCamera = Quaternion.Inverse(transform.rotation);
            foreach (Vector3 point in _framePoints)
            {
                Vector3 p = toCamera * point;
                lowX = Mathf.Max(lowX, p.x - right * p.z);
                highX = Mathf.Min(highX, p.x - left * p.z);
                lowY = Mathf.Max(lowY, p.y - top * p.z);
                highY = Mathf.Min(highY, p.y - bottom * p.z);
            }
            float cz = Mathf.Min((highX - lowX) / (right - left), (highY - lowY) / (top - bottom));
            float cx = 0.5f * (lowX + right * cz + highX + left * cz);
            float cy = 0.5f * (lowY + top * cz + highY + bottom * cz);

            _restPosition = transform.rotation * new Vector3(cx, cy, cz);
            transform.position = _restPosition;
        }

        /// <summary>흔들림을 시간만큼 진행한다. 늘 멈춘 위치에서 다시 계산하므로 카메라가 밀려나지 않는다.</summary>
        internal void Step(float deltaTime)
        {
            float strength = 0f;
            for (int i = _shakes.Count - 1; i >= 0; i--)
            {
                ActiveShake shake = _shakes[i];
                shake.Remaining -= deltaTime;
                if (shake.Remaining <= 0f)
                {
                    _shakes.RemoveAt(i);
                    continue;
                }
                _shakes[i] = shake;
                strength += shake.Strength * shake.Remaining / shake.Duration;
            }

            if (_shakes.Count == 0)
            {
                _shakeTime = 0f;
                transform.position = _restPosition;
                return;
            }

            _shakeTime += deltaTime * ShakeFrequency;
            var offset = new Vector2(Mathf.PerlinNoise(_shakeTime, 0.37f) - 0.5f, Mathf.PerlinNoise(0.71f, _shakeTime) - 0.5f) * 4f;
            offset = Vector2.ClampMagnitude(offset, 1f) * Mathf.Min(strength, MaxShake);
            transform.position = _restPosition + transform.rotation * offset;
        }
    }
}
