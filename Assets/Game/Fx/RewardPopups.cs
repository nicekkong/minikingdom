using System.Collections.Generic;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>받은 금화를 그 자리에서 떠오르는 숫자로 보여 준다. 가까이에서 거의 함께 받은 것은 하나로 더한다.</summary>
    public class RewardPopups : MonoBehaviour
    {
        public const int Max = 14;
        const float MergeDistance = 1.1f;
        const float MergeSeconds = 0.45f;

        [SerializeField] RewardPopup _prefab;
        [SerializeField] Camera _camera;

        readonly List<RewardPopup> _shown = new List<RewardPopup>(Max);
        ViewPool<RewardPopup> _pool;

        public int Count => _shown.Count;
        /// <summary>지금 보이는 숫자를 모두 더한 값.</summary>
        public int Total
        {
            get
            {
                int total = 0;
                foreach (RewardPopup popup in _shown) total += popup.Amount;
                return total;
            }
        }
        internal int Created => _pool?.CreatedCount ?? 0;

        void Start() => Pool.Prewarm(Max);

        ViewPool<RewardPopup> Pool => _pool ?? (_pool = new ViewPool<RewardPopup>(() => Instantiate(_prefab, transform)));

        public void Show(int amount, Vector3 at)
        {
            RewardPopup near = null;
            float best = float.MaxValue;
            foreach (RewardPopup popup in _shown)
            {
                float distance = Vector3.Distance(popup.Origin, at);
                // 자리가 다 찼으면 멀더라도 가장 가까운 것에 더해 받은 돈이 빠지지 않게 한다.
                bool joins = popup.Age < MergeSeconds && distance < MergeDistance || _shown.Count >= Max;
                if (!joins || distance >= best) continue;
                best = distance;
                near = popup;
            }
            if (near != null)
            {
                near.Add(amount);
                return;
            }
            RewardPopup fresh = Pool.Get();
            fresh.Show(amount, at);
            fresh.Refresh(0f, _camera.transform);
            _shown.Add(fresh);
        }

        public void Refresh(float deltaTime)
        {
            for (int i = _shown.Count - 1; i >= 0; i--)
            {
                _shown[i].Refresh(deltaTime, _camera.transform);
                if (!_shown[i].Finished) continue;
                Pool.Release(_shown[i]);
                _shown.RemoveAt(i);
            }
        }

        public void Clear()
        {
            foreach (RewardPopup popup in _shown) Pool.Release(popup);
            _shown.Clear();
        }
    }
}
