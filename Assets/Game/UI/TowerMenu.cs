using System.Collections.Generic;
using MiniKingdom.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 판을 눌러 고른 타워 옆에 업그레이드, 우선순위, 판매를 보여 준다. 겨누지 않는 금광과 서리 탑에는 우선순위가 없다.
    /// 훈련소는 우선순위 자리에 '집합 장소' 버튼이 온다.
    /// </summary>
    public class TowerMenu : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
    {
        const float TowerHeight = 1.7f;   // 누를 수 있는 타워의 높이(월드)
        const float Gap = 96f;            // 타워 중심에서 메뉴까지
        const float Margin = 14f;
        const float TopMargin = 126f;     // 위쪽 HUD를 가리지 않는다
        const float RepeatGuard = 0.5f;   // 메뉴가 열리거나 바뀐 뒤 이 시간(초) 안에 누르기 시작한 것은 사거나 팔지 않는다

        [SerializeField] BattleRunner _runner;
        [SerializeField] PlacementController _placement;
        [SerializeField] Hud _hud;
        [SerializeField] TowerInfoBubble _bubble;
        [SerializeField] HeroController _heroes;
        [SerializeField] RallyController _rally;
        [SerializeField] Camera _camera;
        [SerializeField] RangeRing _ring;
        [SerializeField] GameObject _tapSurface;
        [SerializeField] RectTransform _root;
        [SerializeField] RectTransform _safeArea;
        [SerializeField] RectTransform _panel;
        [SerializeField] TMP_Text _title;
        [SerializeField] Image[] _pips = new Image[0];
        [SerializeField] UpgradeOption _single;
        [SerializeField] UpgradeOption _branchA;
        [SerializeField] UpgradeOption _branchB;
        [SerializeField] UiButton _priority;
        [SerializeField] TMP_Text _priorityText;
        [SerializeField] Image _priorityIcon;
        [Tooltip("TargetPriority 순서")]
        [SerializeField] Sprite[] _priorityIcons = new Sprite[0];
        [Header("훈련소")]
        [SerializeField] UiButton _rallyButton;
        [SerializeField] TMP_Text _rallyLabel;
        [SerializeField] TMP_Text _rallyValue;
        [Tooltip("집합 장소를 고르는 동안 버튼 둘레에 빛나는 테")]
        [SerializeField] GameObject _rallyFrame;
        [SerializeField] UiButton _sell;
        [SerializeField] TMP_Text _refund;
        [Tooltip("TowerKind 순서로 종류마다 6단계")]
        [SerializeField] Sprite[] _portraits = new Sprite[0];

        static readonly Color PipOn = new Color(1f, .80f, .25f);
        static readonly Color PipOff = new Color(.20f, .10f, .05f, .75f);

        Battle _battle; // 메뉴를 연 전투. 다시 시작했는지 알아보는 데만 쓴다.
        Tower _tower;
        Tier _shownTier;
        float _acceptFrom;
        float _openedAt;
        float _pressedAt;
        bool _shownAiming;

        public bool IsOpen => _tower != null;
        public Tower Tower => _tower;

        void Awake()
        {
            _single.Button.onClick.AddListener(() => Upgrade(_single));
            _branchA.Button.onClick.AddListener(() => Upgrade(_branchA));
            _branchB.Button.onClick.AddListener(() => Upgrade(_branchB));
            _priority.onClick.AddListener(NextPriority);
            _rallyButton.onClick.AddListener(PressRally);
            _sell.onClick.AddListener(Sell);
            Close();
        }

        // ---- 판 누르기 ----

        public void OnPointerDown(PointerEventData pointer) => _pressedAt = Time.unscaledTime;

        public void OnPointerClick(PointerEventData pointer)
        {
            // 메뉴나 HUD의 빈 곳을 누른 것도 여기로 올라오므로 판을 누른 것만 받는다.
            if (pointer.pointerPressRaycast.gameObject != _tapSurface || pointer.button != PointerEventData.InputButton.Left) return;
            // 영웅이 먼저다. 길 가까이 선 타워와 영웅이 겹쳐도 영웅을 고르고, 영웅을 고른 동안의 누름은 영웅이 받는다.
            if (!_placement.Active && _heroes.TapBoard(pointer.position)) return;
            // 집합 장소를 고르는 동안의 누름은 그쪽이 받는다. 다른 타워를 눌러도 메뉴를 바꾸지 않는다.
            if (_rally.TapBoard(pointer.position)) return;
            // 카드 말풍선이 떠 있으면 첫 누름은 말풍선만 닫는다. 잘못 누른 타워의 메뉴가 열리지 않게 한다.
            if (_bubble.IsOpen)
            {
                _bubble.Close();
                return;
            }
            if (!_placement.Active) Tap(pointer.position, _pressedAt);
        }

        /// <summary>
        /// 화면의 한 점을 누른다. 가까운 타워가 있으면 열고, 없거나 이미 고른 타워면 닫는다.
        /// 메뉴를 연 타워를 곧바로 다시 누른 것(pressedAt)은 두 번 누름이므로 무시한다.
        /// </summary>
        public void Tap(Vector2 point, float pressedAt = float.PositiveInfinity)
        {
            Tower tower = TowerAt(point);
            if (tower != null && tower == _tower && pressedAt < _openedAt + RepeatGuard) return;
            if (tower == null || tower == _tower) Close();
            else Open(tower);
        }

        Tower TowerAt(Vector2 point)
        {
            float best = Mathf.Max(UiButton.MinTouch / 1080f * _camera.pixelHeight, 48f * Screen.dpi / 160f);
            Tower nearest = null;
            foreach (Tower tower in _runner.Battle.Towers)
            {
                var foot = new Vector3(tower.Position.X, 0f, tower.Position.Y);
                Vector2 a = _camera.WorldToScreenPoint(foot), b = _camera.WorldToScreenPoint(foot + Vector3.up * TowerHeight);
                float t = Mathf.Clamp01(Vector2.Dot(point - a, b - a) / (b - a).sqrMagnitude);
                float distance = Vector2.Distance(point, a + (b - a) * t);
                if (distance >= best) continue;
                best = distance;
                nearest = tower;
            }
            return nearest;
        }

        // ---- 열고 닫기 ----

        public void Open(Tower tower)
        {
            if (_runner.Finished) return;
            _battle = _runner.Battle;
            _tower = tower;
            _openedAt = Time.unscaledTime;
            _acceptFrom = _openedAt + RepeatGuard;
            _panel.gameObject.SetActive(true);
            Fill();
            Place();
            Refresh();
        }

        public void Close()
        {
            if (_rally != null) _rally.Cancel();
            _tower = null;
            _battle = null;
            _panel.gameObject.SetActive(false);
            _ring.Hide();
        }

        void Update() => Refresh();

        public void Refresh()
        {
            if (!StillValid()) return;
            if (_shownTier != _tower.Tier) Fill();
            ShowRally();
            foreach (UpgradeOption option in Options)
                if (option.gameObject.activeSelf && option.Button.interactable) option.Button.Dimmed = _runner.Battle.Gold < option.Cost;
        }

        /// <summary>보여 주는 타워가 지금 전투에 그대로 서 있으면 true. 아니면 메뉴를 닫는다.</summary>
        bool StillValid()
        {
            if (!IsOpen) return false;
            if (_battle == _runner.Battle && !_runner.Finished && !_placement.Active && Stands(_tower)) return true;
            Close();
            return false;
        }

        bool Stands(Tower tower)
        {
            IReadOnlyList<Tower> towers = _runner.Battle.Towers;
            for (int i = 0; i < towers.Count; i++)
                if (towers[i] == tower) return true;
            return false;
        }

        UpgradeOption[] _options;
        UpgradeOption[] Options => _options ?? (_options = new[] { _single, _branchA, _branchB });

        // ---- 내용 ----

        void Fill()
        {
            _shownTier = _tower.Tier;
            TowerKind kind = _tower.Kind;
            _title.text = Strings.TowerName(kind, _shownTier);
            int level = LevelOf(_shownTier);
            for (int i = 0; i < _pips.Length; i++) _pips[i].color = i <= level ? PipOn : PipOff;

            foreach (UpgradeOption option in Options) option.gameObject.SetActive(false);
            IReadOnlyList<Tier> next = TowerCatalog.NextTiers(_shownTier);
            if (next.Count == 0) _single.ShowMax(kind, _shownTier, Portrait(kind, _shownTier));
            else if (next.Count == 1) _single.ShowUpgrade(kind, _shownTier, next[0], Portrait(kind, next[0]));
            else
            {
                _branchA.ShowUpgrade(kind, _shownTier, next[0], Portrait(kind, next[0]));
                _branchB.ShowUpgrade(kind, _shownTier, next[1], Portrait(kind, next[1]));
            }
            _refund.text = Strings.Bonus(_runner.Battle.RefundFor(_tower));
            // 금광은 공격하지 않고 서리 파동은 사거리 안의 모두에게 닿으므로 고를 대상이 없다(R17).
            AttackStyle style = TowerCatalog.Style(kind, _shownTier);
            bool aims = style != AttackStyle.None && style != AttackStyle.Pulse;
            _priority.gameObject.SetActive(aims);
            if (aims) ShowPriority();
            _rallyButton.gameObject.SetActive(kind == TowerKind.Barracks);
            _shownAiming = !_rally.Active; // 글을 다시 쓴다
            ShowRally();
            _ring.Show(_tower.Position, _tower.Stats, RingLook.Selected);
        }

        static int LevelOf(Tier tier)
        {
            switch (tier)
            {
                case Tier.Base: return 0;
                case Tier.Reinforced: return 1;
                case Tier.BranchA:
                case Tier.BranchB: return 2;
                default: return 3;
            }
        }

        Sprite Portrait(TowerKind kind, Tier tier) => _portraits[(int)kind * 6 + (int)tier];

        void ShowPriority()
        {
            _priorityText.text = Strings.PriorityName(_tower.Priority);
            _priorityIcon.sprite = _priorityIcons[(int)_tower.Priority];
        }

        /// <summary>타워 옆, 화면 가운데 쪽에 둔다. 항상 안전 영역 안에 다 들어온다.</summary>
        void Place()
        {
            Rect canvas = _root.rect;
            Vector3 view = _camera.WorldToViewportPoint(new Vector3(_tower.Position.X, TowerHeight * 0.4f, _tower.Position.Y));
            var at = new Vector2((view.x - 0.5f) * canvas.width, (view.y - 0.5f) * canvas.height);
            Vector2 half = _panel.rect.size * 0.5f;
            Vector2 min = _root.InverseTransformPoint(_safeArea.TransformPoint(_safeArea.rect.min));
            Vector2 max = _root.InverseTransformPoint(_safeArea.TransformPoint(_safeArea.rect.max));
            float side = at.x <= (min.x + max.x) * 0.5f ? 1f : -1f;
            _panel.anchoredPosition = new Vector2(
                Mathf.Clamp(at.x + side * (Gap + half.x), min.x + Margin + half.x, max.x - Margin - half.x),
                Mathf.Clamp(at.y, min.y + Margin + half.y, max.y - TopMargin - half.y));
        }

        // 고르는 동안에는 테가 빛나고, 무엇을 누를지와 다시 누르면 그만둔다는 것을 쓴다.
        void ShowRally()
        {
            if (!_rallyButton.gameObject.activeSelf) return;
            bool aiming = _rally.Active;
            if (aiming == _shownAiming) return;
            _shownAiming = aiming;
            _rallyFrame.SetActive(aiming);
            _rallyLabel.text = aiming ? Strings.TapPathInRing : Strings.RallyLabel;
            _rallyValue.text = aiming ? Strings.StopRally : Strings.Rally;
        }

        // ---- 버튼 ----

        void PressRally()
        {
            if (!StillValid() || _tower.Kind != TowerKind.Barracks) return;
            _rally.Press(_tower);
            ShowRally();
        }

        // 뗀 때가 아니라 누르기 시작한 때로 판단한다.
        bool PressedInTime(UiButton button) => button.PressedAt >= _acceptFrom;

        void Upgrade(UpgradeOption option)
        {
            if (!StillValid() || !PressedInTime(option.Button)) return;
            if (_runner.Battle.Gold < option.Cost)
            {
                _hud.DenyGold();
                return;
            }
            if (!_runner.Battle.TryUpgrade(_tower.Id, _shownTier, option.Tier)) return;
            _acceptFrom = Time.unscaledTime + RepeatGuard;
            Fill();
        }

        void NextPriority()
        {
            if (!StillValid() || !_priority.gameObject.activeSelf) return;
            int count = _priorityIcons.Length;
            _runner.Battle.SetPriority(_tower.Id, (TargetPriority)(((int)_tower.Priority + 1) % count));
            ShowPriority();
        }

        void Sell()
        {
            if (!StillValid() || !PressedInTime(_sell)) return;
            _runner.Battle.TrySell(_tower.Id, out _);
            Close();
        }
    }
}
