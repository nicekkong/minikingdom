using TMPro;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>웨이브가 시작되거나 끝날 때 위에서 잠깐 내려왔다 올라가는 나무 팻말. 입력을 막지 않는다.</summary>
    public class WaveSign : MonoBehaviour
    {
        public const float Seconds = 1.5f;
        const float DropSeconds = 0.32f;
        const float LiftSeconds = 0.22f;
        const float SwingDegrees = 3.5f;

        static readonly Color Plain = new Color(1f, .95f, .83f);
        static readonly Color Final = new Color(1f, .62f, .38f);
        static readonly Color Cleared = new Color(.80f, 1f, .52f);

        [Tooltip("위쪽 끝을 축으로 매달린 부분")]
        [SerializeField] RectTransform _board;
        [SerializeField] TMP_Text _title;
        [Tooltip("웨이브를 막아 냈을 때만 보이는 금화와 보상")]
        [SerializeField] GameObject _bonus;
        [SerializeField] TMP_Text _bonusText;
        [SerializeField] float _hiddenHeight = 320f;
        [Tooltip("보상을 함께 보일 때 글을 올리는 높이")]
        [SerializeField] float _titleLift = 19f;

        float _age;

        public bool Visible => gameObject.activeSelf;
        public string Text => _title.text;
        public string BonusText => _bonusText.text;

        public void ShowWave(int wave, int total) => Show(wave >= total ? Strings.LastWave : Strings.WaveNumber(wave), wave >= total ? Final : Plain, 0);

        /// <summary>bonus: 막아 낸 보상으로 받은 금화.</summary>
        public void ShowCleared(int bonus) => Show(Strings.WaveCleared, Cleared, bonus);

        void Show(string title, Color color, int bonus)
        {
            _title.text = title;
            _title.color = color;
            _title.rectTransform.anchoredPosition = new Vector2(0f, bonus > 0 ? _titleLift : 0f);
            _bonus.SetActive(bonus > 0);
            if (bonus > 0) _bonusText.text = Strings.Bonus(bonus);
            // 아직 내려와 있으면 다시 떨어뜨리지 않고 글만 바꾼다.
            _age = Visible ? Mathf.Min(_age, DropSeconds) : 0f;
            gameObject.SetActive(true);
            Refresh(0f);
        }

        public void Hide() => gameObject.SetActive(false);

        public void Refresh(float deltaTime)
        {
            if (!Visible) return;
            _age += deltaTime;
            float down = _age < Seconds - LiftSeconds ? Tween.OutBack(_age / DropSeconds, 1.2f) : 1f - Tween.In((_age - Seconds + LiftSeconds) / LiftSeconds);
            float swing = SwingDegrees * Mathf.Exp(-3.2f * _age) * Mathf.Sin(_age * 11f);
            _board.anchoredPosition = new Vector2(0f, _hiddenHeight * (1f - down));
            _board.localRotation = Quaternion.Euler(0f, 0f, swing);
            if (_age >= Seconds) Hide();
        }
    }
}
