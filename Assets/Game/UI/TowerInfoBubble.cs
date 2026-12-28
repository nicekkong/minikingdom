using System.Collections.Generic;
using MiniKingdom.Core;
using TMPro;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 카드를 누르면 그 카드 위에 뜨는 타워 설명. 게임은 멈추지 않는다.
    /// 아무것도 누를 수 없는 그림이라 아래 카드와 판을 누르는 데 걸리지 않는다.
    /// 메뉴가 열리거나, 배치가 시작되거나, 멈추거나, 판이 끝나거나 바뀌면 스스로 닫힌다.
    /// </summary>
    public class TowerInfoBubble : MonoBehaviour
    {
        const float Margin = 14f;     // 안전 영역 가장자리와 띄우는 만큼
        const float Lift = 40f;       // 카드 판 위쪽 가장자리에서 판 아래까지
        public const int CornerRadius = 30; // 판의 둥근 모서리. 장면을 만들 때와 화살표를 놓을 때 같이 쓴다.

        [SerializeField] BattleRunner _runner;
        [SerializeField] PlacementController _placement;
        [SerializeField] TowerMenu _menu;
        [SerializeField] RectTransform _root;
        [SerializeField] RectTransform _safeArea;
        [SerializeField] RectTransform _tray;
        [SerializeField] RectTransform _tail;
        [SerializeField] TMP_Text _name;
        [SerializeField] TMP_Text _price;
        [SerializeField] TMP_Text _role;
        [Tooltip("능력치 칸. 쓰지 않는 칸은 숨긴다")]
        [SerializeField] RectTransform[] _stats = new RectTransform[0];
        [SerializeField] TMP_Text[] _statLabels = new TMP_Text[0];
        [SerializeField] TMP_Text[] _statValues = new TMP_Text[0];
        [SerializeField] RectTransform _goodAgainst;
        [SerializeField] TMP_Text _goodLabel;
        [SerializeField] TMP_Text _goodText;
        [SerializeField] GameObject _dragLine;
        [SerializeField] GameObject _limitLine;
        [SerializeField] TMP_Text _limitText;

        Battle _battle; // 연 전투. 다시 시작했는지 알아보는 데만 쓴다.
        TowerKind _kind;
        Color? _priceColor; // 장면에 구워 둔 가격 금색

        public bool IsOpen => gameObject.activeSelf && _battle != null;
        public TowerKind? Shown => IsOpen ? _kind : (TowerKind?)null;

        /// <summary>닫혀 있거나 다른 카드면 그 카드 위에 열고, 같은 카드면 닫는다.</summary>
        public void Toggle(TowerKind kind, RectTransform card)
        {
            if (Shown == kind) Close();
            else Open(kind, card);
        }

        void Open(TowerKind kind, RectTransform card)
        {
            if (_runner.Finished || _runner.Paused || _placement.Active) return;
            _menu.Close(); // 둘이 함께 떠 있지 않는다
            _priceColor ??= _price.color; // 빨갛게 바꾸기 전에 기억한다
            _battle = _runner.Battle;
            _kind = kind;
            Fill();
            gameObject.SetActive(true);
            Place(card);
            Refresh();
        }

        public void Close()
        {
            _battle = null;
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        void Update() => Refresh();

        /// <summary>금화와 금광 수가 바뀌면 가격 색과 한도 줄을 고친다. 더 보일 까닭이 없으면 닫는다.</summary>
        public void Refresh()
        {
            if (!IsOpen) return;
            if (_battle != _runner.Battle || _runner.Finished || _runner.Paused || _placement.Active || _menu.IsOpen)
            {
                Close();
                return;
            }
            _price.color = _runner.Battle.Gold < TowerCatalog.Cost(_kind, Tier.Base) ? Hud.DeniedColor : _priceColor.Value;
            bool capped = TowerCard.AtLimit(_runner.Battle, _kind);
            if (_limitLine.activeSelf != capped) _limitLine.SetActive(capped);
            if (_dragLine.activeSelf == capped) _dragLine.SetActive(!capped);
        }

        void Fill()
        {
            _name.text = Strings.TowerName(_kind, Tier.Base);
            _price.text = Strings.Number(TowerCatalog.Cost(_kind, Tier.Base));
            _role.text = Strings.TowerRole(_kind);
            _limitText.text = Strings.Problem(TowerCard.LimitOf(_kind));

            IReadOnlyList<TowerInfo.Row> rows = TowerInfo.Rows(_kind);
            float width = ((RectTransform)_stats[0].parent).rect.width / rows.Count;
            for (int i = 0; i < _stats.Length; i++)
            {
                bool used = i < rows.Count;
                _stats[i].gameObject.SetActive(used);
                if (!used) continue;
                // 줄 수만큼 칸을 고르게 나눈다.
                _stats[i].anchoredPosition = new Vector2(width * (i + 0.5f), _stats[i].anchoredPosition.y);
                _stats[i].sizeDelta = new Vector2(width, _stats[i].sizeDelta.y);
                _statLabels[i].text = rows[i].Label;
                _statValues[i].text = rows[i].Value;
            }

            // 금광은 공격하지 않으므로 "좋은 상대" 이름표 없이 한 줄로 쓴다.
            bool attacks = _kind != TowerKind.Mine;
            _goodLabel.gameObject.SetActive(attacks);
            _goodText.text = Strings.GoodAgainst(_kind);
            RectTransform text = _goodText.rectTransform;
            float left = attacks ? _goodLabel.rectTransform.rect.width : 0f;
            text.anchoredPosition = new Vector2(left, text.anchoredPosition.y);
            text.sizeDelta = new Vector2(_goodAgainst.rect.width - left, text.sizeDelta.y);
        }

        /// <summary>누른 카드 위, 카드 판에서 조금 띄운다. 화면 끝에 닿으면 판만 안쪽으로 밀고 화살표는 카드를 가리킨다.</summary>
        void Place(RectTransform card)
        {
            var panel = (RectTransform)transform;
            Vector2 at = Local(card, card.rect.center);
            float trayTop = Local(_tray, new Vector2(0f, _tray.rect.yMax)).y;
            Vector2 min = Local(_safeArea, _safeArea.rect.min), max = Local(_safeArea, _safeArea.rect.max);
            float half = panel.rect.width * 0.5f;
            float x = Mathf.Clamp(at.x, min.x + Margin + half, max.x - Margin - half);
            // 중심점은 아래 가운데다.
            panel.position = _root.TransformPoint(new Vector3(x, trayTop + Lift, 0f));
            float reach = half - (_tail.rect.width * 0.5f + CornerRadius); // 화살표가 둥근 모서리에 걸리지 않게
            _tail.anchoredPosition = new Vector2(Mathf.Clamp(at.x - x, -reach, reach), _tail.anchoredPosition.y);
        }

        Vector2 Local(RectTransform rect, Vector2 point) => _root.InverseTransformPoint(rect.TransformPoint(point));
    }
}
