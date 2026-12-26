using MiniKingdom.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 왼쪽 아래의 영웅 버튼. 부르기 전에는 깃발이고 누르면 영웅 카드 3장이 뜬다. 부른 뒤에는 얼굴과 체력 막대가 되고,
    /// 위에 특수 공격 버튼이 생긴다. 쓰러지면 얼굴과 묘비 위에 부활까지 남은 초가 보인다. 판이 끝나면 숨는다.
    /// 무엇을 할지는 <see cref="HeroController"/>가 정하고, 여기서는 보이기만 한다.
    /// </summary>
    public class HeroPanel : MonoBehaviour
    {
        const float GraveTagHeight = 1.15f; // 묘비 위 남은 초 쪽지의 높이(월드)
        static readonly Color HpFull = new Color(.42f, .86f, .25f), HpLow = new Color(.92f, .25f, .16f);

        [SerializeField] BattleRunner _runner;
        [SerializeField] HeroController _controller;
        [SerializeField] BattleViews _views;
        [SerializeField] Camera _camera;
        [SerializeField] RectTransform _root;
        [Header("깃발과 얼굴")]
        [SerializeField] UiButton _button;
        [SerializeField] GameObject _flagFace;
        [SerializeField] GameObject _heroFace;
        [SerializeField] Image _face;
        [Tooltip("HeroKind 순서")]
        [SerializeField] Sprite[] _faces = new Sprite[0];
        [SerializeField] Image _hpFill;
        [SerializeField] GameObject _deadShade;
        [SerializeField] TMP_Text _respawn;
        [SerializeField] GameObject _selected;
        [Header("특수 공격")]
        [SerializeField] UiButton _special;
        [SerializeField] Image _specialIcon;
        [Tooltip("HeroKind 순서")]
        [SerializeField] Sprite[] _specialIcons = new Sprite[0];
        [SerializeField] Image _cooldown;
        [SerializeField] TMP_Text _cooldownText;
        [SerializeField] GameObject _aiming;
        [Header("영웅 카드")]
        [SerializeField] RectTransform _cards;
        [Tooltip("HeroKind 순서")]
        [SerializeField] UiButton[] _cardButtons = new UiButton[0];
        [SerializeField] TMP_Text[] _cardPrices = new TMP_Text[0];
        [Header("안내")]
        [SerializeField] RectTransform _note;
        [SerializeField] TMP_Text _noteText;
        [Tooltip("쪽지 왼쪽의 그림. 부르기와 옮기기는 깃발, 조준은 특수 공격 그림")]
        [SerializeField] Image _noteIcon;
        [SerializeField] Sprite _noteFlag;
        [SerializeField] RectTransform _graveTag;
        [SerializeField] TMP_Text _graveText;

        Color? _priceColor;
        int _shownRespawn = -1, _shownCooldown = -1, _shownGrave = -1;
        HeroMode _shownNote = (HeroMode)(-1);

        void Awake()
        {
            _button.onClick.AddListener(_controller.PressHeroButton);
            _special.onClick.AddListener(_controller.PressSpecial);
            for (int i = 0; i < _cardButtons.Length; i++)
            {
                var kind = (HeroKind)i;
                _cardButtons[i].onClick.AddListener(() => _controller.PickCard(kind));
            }
            // 카드 판의 빈 곳을 누르면 카드를 닫는다. 카드를 누른 것은 카드 버튼이 먼저 받는다.
            var trigger = _cards.gameObject.AddComponent<EventTrigger>();
            var click = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            click.callback.AddListener(_ => _controller.CloseCards());
            trigger.triggers.Add(click);
        }

        void LateUpdate() => Refresh();

        public void Refresh()
        {
            Battle battle = _runner.Battle;
            Hero hero = battle.Hero;
            bool shown = !_runner.Finished;
            bool hired = hero != null;
            SetActive(_button.gameObject, shown);
            SetActive(_special.gameObject, shown && hired);
            SetActive(_flagFace, !hired);
            SetActive(_heroFace, hired);
            _button.Dimmed = _runner.Paused;
            if (hired) RefreshHero(hero);

            SetActive(_cards.gameObject, shown && _controller.CardsOpen);
            if (_cards.gameObject.activeSelf) RefreshCards(battle);
            RefreshNote(shown);
            RefreshGraveTag(hero, shown);
        }

        void RefreshHero(Hero hero)
        {
            bool dead = hero.State == HeroState.Dead;
            Sprite face = _faces[(int)hero.Kind];
            if (_face.sprite != face) _face.sprite = face;
            float hp = dead ? 0f : hero.Hp / hero.MaxHp;
            _hpFill.fillAmount = hp;
            _hpFill.color = Color.Lerp(HpLow, HpFull, Mathf.InverseLerp(0.25f, 0.7f, hp));
            SetActive(_deadShade, dead);
            if (dead && Changed(ref _shownRespawn, Mathf.CeilToInt(hero.RespawnLeft))) _respawn.text = Strings.Seconds(_shownRespawn);
            SetActive(_selected, _controller.Mode == HeroMode.Selected);

            Sprite icon = _specialIcons[(int)hero.Kind];
            if (_specialIcon.sprite != icon) _specialIcon.sprite = icon;
            float cooldown = hero.Stats.SpecialCooldown;
            bool cooling = hero.SpecialLeft > 0f;
            _cooldown.fillAmount = cooling && cooldown > 0f ? hero.SpecialLeft / cooldown : 0f;
            SetActive(_cooldownText.gameObject, cooling);
            if (cooling && Changed(ref _shownCooldown, Mathf.CeilToInt(hero.SpecialLeft))) _cooldownText.text = Strings.Number(_shownCooldown);
            // 쿨타임은 어두운 원이 알려 준다. 버튼까지 흐리면 무엇인지 알아보기 어렵다.
            _special.Dimmed = dead || _runner.Paused;
            SetActive(_aiming, _controller.Mode == HeroMode.Aiming);
        }

        void RefreshCards(Battle battle)
        {
            for (int i = 0; i < _cardButtons.Length; i++)
            {
                bool poor = battle.Gold < HeroCatalog.Cost((HeroKind)i);
                _cardButtons[i].Dimmed = poor;
                _priceColor ??= _cardPrices[i].color; // 붉게 바꾸기 전에 기억한다
                _cardPrices[i].color = poor ? Hud.DeniedColor : _priceColor.Value;
            }
        }

        void RefreshNote(bool shown)
        {
            HeroMode mode = shown ? _controller.Mode : HeroMode.None;
            bool show = mode == HeroMode.Placing || mode == HeroMode.Selected || mode == HeroMode.Aiming;
            SetActive(_note.gameObject, show);
            if (!show || _shownNote == mode) return;
            _shownNote = mode;
            string text = mode == HeroMode.Placing ? Strings.TapPathToHire : mode == HeroMode.Aiming ? Strings.TapToAimMeteor : Strings.TapPathToMove;
            _noteText.text = text;
            Hero hero = _runner.Battle.Hero;
            _noteIcon.sprite = mode == HeroMode.Aiming && hero != null ? _specialIcons[(int)hero.Kind] : _noteFlag;
            // 글 왼쪽 여백(그림 자리)과 오른쪽 여백 36만큼 둘러 쪽지 폭을 글에 맞춘다.
            _note.sizeDelta = new Vector2(_noteText.rectTransform.anchoredPosition.x + _noteText.GetPreferredValues(text).x + 36f, _note.sizeDelta.y);
        }

        // 묘비 바로 위에 남은 초를 띄운다. 모래 길 위의 작은 묘비도 이 쪽지로 바로 찾는다.
        void RefreshGraveTag(Hero hero, bool shown)
        {
            HeroView view = _views.Hero;
            bool show = shown && hero != null && hero.State == HeroState.Dead && view != null && view.GraveShown;
            SetActive(_graveTag.gameObject, show);
            if (!show) return;
            if (Changed(ref _shownGrave, Mathf.CeilToInt(hero.RespawnLeft))) _graveText.text = Strings.Seconds(_shownGrave);
            Rect canvas = _root.rect;
            Vector3 viewport = _camera.WorldToViewportPoint(view.transform.position + Vector3.up * GraveTagHeight);
            _graveTag.anchoredPosition = new Vector2((viewport.x - 0.5f) * canvas.width, (viewport.y - 0.5f) * canvas.height);
        }

        static bool Changed(ref int shown, int value)
        {
            if (shown == value) return false;
            shown = value;
            return true;
        }

        static void SetActive(GameObject go, bool active)
        {
            if (go.activeSelf != active) go.SetActive(active);
        }
    }
}
