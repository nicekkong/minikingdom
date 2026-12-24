using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>날아가는 화살, 번개나 돌. 높이와 시작점, 옆으로 벗어난 만큼은 겉모습에만 있다.</summary>
    public class ProjectileView : MonoBehaviour
    {
        const float ChestHeight = 0.38f;
        const float TailLength = 1.5f;
        const float BoltTail = 0.7f;

        [Tooltip("이 모습이 그리는 공격 방식. 풀도 이것으로 나눈다.")]
        [SerializeField] AttackStyle _style;
        [SerializeField] Transform _model;
        [Tooltip("화염탄일 때만 켜는 불꽃(돌에만 있다)")]
        [SerializeField] GameObject _flames;
        [Tooltip("화살과 번개 뒤로 늘어지는 꼬리. 길이 1인 모양이다(돌에는 없다)")]
        [SerializeField] Transform _tail;

        Vector3 _startOffset;
        float _startHeight;
        float _startDistance;
        float _modelSize;
        float _arc;
        float _spin;
        Vector3 _ground;       // 높이를 뺀 지금 자리
        Vector3 _goal;
        Vector3 _targetOffset;
        float _flown;          // 돌이 날아간 비율

        public AttackStyle Style => _style;
        bool Homing => _style != AttackStyle.Boulder;
        float Speed => _style == AttackStyle.Bolt ? TowerCatalog.BoltSpeed : TowerCatalog.ArrowSpeed;
        /// <summary>떨어질 자리에 닿았다. Coast로 움직일 때만 쓴다.</summary>
        public bool Landed { get; private set; }

        /// <summary>muzzle: 실제로 보이는 발사 위치. tier: 쏜 타워의 단계(돌의 크기와 불꽃을 정한다).</summary>
        public void Show(Projectile projectile, Vector3 muzzle, Tier tier)
        {
            if (_modelSize == 0f) _modelSize = _model.localScale.x;
            Vector3 at = Ground(projectile.Position);
            _startOffset = muzzle - at;
            _startHeight = muzzle.y;
            _startOffset.y = 0f;
            _startDistance = Mathf.Max(0.01f, Vector3.Distance(at, Ground(projectile.To)));
            _spin = 0f;
            Landed = false;
            transform.position = muzzle;
            _model.localRotation = Quaternion.identity;
            if (Homing)
            {
                _tail.localScale = new Vector3(1f, 1f, 0f);
                return;
            }

            _arc = 0.9f + 0.28f * _startDistance;
            bool heavy = tier == Tier.BranchA || tier == Tier.FinalA;
            _model.localScale = Vector3.one * (_modelSize * (heavy ? 1.45f : 1f));
            _flames.SetActive(tier == Tier.BranchB || tier == Tier.FinalB);
        }

        /// <summary>targetOffset: 쫓는 적의 겉모습이 계산 위치에서 벗어난 만큼.</summary>
        public void Refresh(Projectile projectile, Vector3 targetOffset, float deltaTime)
        {
            _ground = Ground(projectile.Position);
            _goal = Ground(projectile.To);
            _targetOffset = targetOffset;
            _flown = projectile.Progress;
            Move(deltaTime);
        }

        /// <summary>전투 계산이 끝난 뒤 남은 길을 스스로 마저 날아간다.</summary>
        public void Coast(float deltaTime)
        {
            if (Homing)
            {
                _ground = Vector3.MoveTowards(_ground, _goal, Speed * deltaTime);
                Landed = _ground == _goal;
            }
            else
            {
                float before = _flown;
                _flown = Mathf.Min(1f, _flown + deltaTime / TowerCatalog.BoulderFlightTime);
                if (before < 1f) _ground = Vector3.Lerp(_ground, _goal, (_flown - before) / (1f - before));
                Landed = _flown >= 1f;
            }
            Move(deltaTime);
        }

        void Move(float deltaTime)
        {
            float t = Homing ? Mathf.Clamp01(1f - Vector3.Distance(_ground, _goal) / _startDistance) : _flown;
            Vector3 next = _ground + _startOffset * (1f - t) + _targetOffset * t;
            next.y = Homing
                ? Mathf.Lerp(_startHeight, ChestHeight, t)
                : Mathf.Lerp(_startHeight, 0.1f, t) + 4f * _arc * t * (1f - t);

            Vector3 moved = next - transform.position;
            if (moved.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(moved);
            else if (t <= 0f) transform.rotation = Quaternion.LookRotation(_goal + Vector3.up * ChestHeight - next);
            transform.position = next;

            if (Homing)
            {
                // 쏜 자리보다 뒤로는 늘어지지 않는다. 번개는 꼬리가 짧고 수정이 빙글 돈다.
                float tail = _style == AttackStyle.Bolt ? BoltTail : TailLength;
                _tail.localScale = new Vector3(1f, 1f, Mathf.Min(tail, _tail.localScale.z + moved.magnitude));
                if (_style != AttackStyle.Bolt) return;
                _spin += 900f * deltaTime;
                _model.localRotation = Quaternion.Euler(0f, 0f, _spin);
                return;
            }
            _spin += 420f * deltaTime;
            _model.localRotation = Quaternion.Euler(_spin, 0f, 0f);
        }

        static Vector3 Ground(Vec2 p) => new Vector3(p.X, 0f, p.Y);
    }
}
