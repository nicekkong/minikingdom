using System;
using TMPro;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>되돌릴 수 없는 일을 하기 전에 한 번 묻는 작은 창.</summary>
    public class ConfirmDialog : UiScreen
    {
        [SerializeField] TMP_Text _question;
        [SerializeField] TMP_Text _detail;
        [SerializeField] TMP_Text _yesText;
        [SerializeField] UiButton _yes;
        [SerializeField] UiButton _no;

        Action _onYes;

        void Awake()
        {
            _no.onClick.AddListener(() => Show(false));
            _yes.onClick.AddListener(() =>
            {
                Action chosen = _onYes;
                Show(false);
                chosen?.Invoke();
            });
        }

        public void Ask(string question, string detail, string yes, Action onYes)
        {
            _question.text = question;
            _detail.text = detail;
            _yesText.text = yes;
            _onYes = onYes;
            Show(true);
        }

        protected override void Closed() => _onYes = null;
    }
}
