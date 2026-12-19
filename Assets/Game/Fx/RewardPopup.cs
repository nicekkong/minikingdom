using TMPro;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>금화 그림과 "+4" 같은 숫자 하나.</summary>
    public class RewardPopup : MonoBehaviour
    {
        const float Seconds = 0.85f;
        const float FadeSeconds = 0.22f;
        const float Rise = 0.62f;
        const float BounceSeconds = 0.18f;
        const float TowardsCamera = 3.2f;  // 타워와 체력 막대에 가리지 않게 당긴다
        const float DigitWidth = 0.20f;

        [SerializeField] TextMeshPro _text;
        [SerializeField] Transform _coin;

        float _sinceChange;

        public int Amount { get; private set; }
        public Vector3 Origin { get; private set; }
        public float Age { get; private set; }
        public bool Finished => Age >= Seconds;

        public void Show(int amount, Vector3 at)
        {
            Origin = at;
            Age = 0f;
            Amount = 0;
            Add(amount);
        }

        public void Add(int amount)
        {
            Amount += amount;
            _sinceChange = 0f;
            _text.SetText("+{0}", Amount);
            // 금화와 숫자를 합친 너비의 가운데가 원점에 오게 한다.
            float digits = Amount < 10 ? 2f : Amount < 100 ? 3f : 4f, left = -0.5f * (digits * DigitWidth + 0.36f);
            _coin.localPosition = new Vector3(left + 0.16f, 0f, 0f);
            _text.transform.localPosition = new Vector3(left + 0.35f, 0f, 0f);
        }

        /// <summary>적어도 seconds초 동안은 더 보이게 한다.</summary>
        public void StayFor(float seconds) => Age = Mathf.Min(Age, Seconds - seconds);

        public void Refresh(float deltaTime, Transform view)
        {
            Age += deltaTime;
            _sinceChange += deltaTime;
            Vector3 at = Origin + Vector3.up * (Rise * Tween.Out(Age / Seconds));
            Vector3 toEye = view.position - at;
            float share = TowardsCamera / toEye.magnitude;
            // 글자의 알파를 바꾸면 메시를 다시 만들어야 하므로, 사라질 때는 작아지게만 한다.
            float size = (1f - share) * (1f + 0.45f * Tween.Bump(_sinceChange / BounceSeconds)) * Tween.Out((Seconds - Age) / FadeSeconds);
            transform.SetPositionAndRotation(at + toEye * share, view.rotation);
            transform.localScale = new Vector3(size, size, size);
        }
    }
}
