using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>날아가는 화살이나 돌. 높이와 시작점, 옆으로 벗어난 만큼은 겉모습에만 있다.</summary>
    public class ProjectileView : MonoBehaviour
    {
        const float ChestHeight = 0.38f;

        [SerializeField] TowerKind _kind;
        [SerializeField] Transform _model;
        [Tooltip("화염탄일 때만 켜는 불꽃(돌에만 있다)")]
        [SerializeField] GameObject _flames;

        Vector3 _startOffset;
        float _startHeight;
        float _startDistance;
        float _modelSize;
        float _arc;
        float _spin;

        public TowerKind Kind => _kind;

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
            transform.position = muzzle;
            _model.localRotation = Quaternion.identity;
            if (_kind == TowerKind.Archer) return;

            _arc = 0.9f + 0.28f * _startDistance;
            bool heavy = tier == Tier.BranchA || tier == Tier.FinalA;
            _model.localScale = Vector3.one * (_modelSize * (heavy ? 1.45f : 1f));
            _flames.SetActive(tier == Tier.BranchB || tier == Tier.FinalB);
        }

        /// <summary>targetOffset: 쫓는 적의 겉모습이 계산 위치에서 벗어난 만큼.</summary>
        public void Refresh(Projectile projectile, Vector3 targetOffset, float deltaTime)
        {
            float t = _kind == TowerKind.Archer
                ? Mathf.Clamp01(1f - Vector3.Distance(Ground(projectile.Position), Ground(projectile.To)) / _startDistance)
                : projectile.Progress;
            Vector3 next = Ground(projectile.Position) + _startOffset * (1f - t) + targetOffset * t;
            next.y = _kind == TowerKind.Archer
                ? Mathf.Lerp(_startHeight, ChestHeight, t)
                : Mathf.Lerp(_startHeight, 0.1f, t) + 4f * _arc * t * (1f - t);

            Vector3 moved = next - transform.position;
            if (moved.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(moved);
            else if (t <= 0f) transform.rotation = Quaternion.LookRotation(Ground(projectile.To) + Vector3.up * ChestHeight - next);
            transform.position = next;

            if (_kind != TowerKind.Catapult) return;
            _spin += 420f * deltaTime;
            _model.localRotation = Quaternion.Euler(_spin, 0f, 0f);
        }

        static Vector3 Ground(Vec2 p) => new Vector3(p.X, 0f, p.Y);
    }
}
