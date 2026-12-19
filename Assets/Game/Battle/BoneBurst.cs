using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>쓰러진 적이 뼈 조각으로 흩어지는 효과. 물리 없이 던진 물체의 식으로 움직인다.</summary>
    public class BoneBurst : MonoBehaviour
    {
        public const float Seconds = 0.52f;
        const float Gravity = 11f;
        const float ShrinkFrom = 0.28f;

        [SerializeField] Transform[] _pieces = new Transform[0];
        [Tooltip("도적일 때만 보이는 조각(두건)")]
        [SerializeField] GameObject _roguePiece;

        Vector3[] _sizes;
        Vector3[] _velocities;
        Vector3[] _spins;
        float _age;
        int _count; // 이번에 쓰는 조각 수. 낮은 화질에서는 절반이다.

        public bool Finished => _age >= Seconds;

        /// <summary>조각마다 쓸 자리를 미리 잡는다.</summary>
        public void Prepare()
        {
            if (_sizes != null) return;
            _sizes = new Vector3[_pieces.Length];
            _velocities = new Vector3[_pieces.Length];
            _spins = new Vector3[_pieces.Length];
            for (int i = 0; i < _pieces.Length; i++) _sizes[i] = _pieces[i].localScale;
        }

        public void Show(Vector3 position, Quaternion rotation, EnemyKind kind, int seed)
        {
            Prepare();
            _age = 0f;
            transform.SetPositionAndRotation(position, rotation);
            _count = GameSettings.HighQuality ? _pieces.Length : _pieces.Length / 2;
            for (int i = 0; i < _pieces.Length; i++)
                _pieces[i].gameObject.SetActive(i < _count && (_pieces[i].gameObject != _roguePiece || kind == EnemyKind.Rogue));
            for (int i = 0; i < _count; i++)
            {
                float angle = (i + 0.5f * EnemyView.Spread(seed, i)) * 2f * Mathf.PI / _count;
                float speed = 0.9f + 0.35f * EnemyView.Spread(seed, i + 7);
                _velocities[i] = new Vector3(Mathf.Cos(angle) * speed, 2.2f + 0.6f * EnemyView.Spread(seed, i + 13), Mathf.Sin(angle) * speed);
                _spins[i] = new Vector3(420f * EnemyView.Spread(seed, i + 3), 300f * EnemyView.Spread(seed, i + 5), 380f);
            }
            Refresh(0f);
        }

        public void Refresh(float deltaTime)
        {
            _age += deltaTime;
            float size = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ShrinkFrom, Seconds, _age));
            for (int i = 0; i < _count; i++)
            {
                Vector3 v = _velocities[i];
                float height = Mathf.Max(0.03f, 0.18f + v.y * _age - 0.5f * Gravity * _age * _age);
                _pieces[i].localPosition = new Vector3(v.x * _age, height, v.z * _age) + new Vector3(v.x, 0f, v.z) * 0.08f;
                _pieces[i].localRotation = Quaternion.Euler(_spins[i] * _age);
                _pieces[i].localScale = _sizes[i] * size;
            }
        }
    }
}
