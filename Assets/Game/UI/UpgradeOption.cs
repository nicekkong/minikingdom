using MiniKingdom.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniKingdom.Game
{
    /// <summary>타워 메뉴 안의 종이 카드 한 장. 올라갈 단계의 그림, 이름, 설명, 값을 보여 준다.</summary>
    public class UpgradeOption : MonoBehaviour
    {
        [SerializeField] UiButton _button;
        [SerializeField] Image _picture;
        [SerializeField] TMP_Text _name;
        [SerializeField] TMP_Text _line;
        [SerializeField] GameObject _priceTag;
        [SerializeField] TMP_Text _price;
        [Header("큰 카드에만 있는 것")]
        [SerializeField] GameObject _maxBadge;
        [SerializeField] GameObject _stats;
        [SerializeField] TMP_Text _damageNow;
        [SerializeField] TMP_Text _damageNext;
        [SerializeField] TMP_Text _rangeNow;
        [SerializeField] TMP_Text _rangeNext;
        [Tooltip("화살 수나 불 피해가 바뀔 때만 나오는 셋째 줄")]
        [SerializeField] GameObject _extra;
        [SerializeField] TMP_Text _extraLabel;
        [SerializeField] TMP_Text _extraNow;
        [SerializeField] TMP_Text _extraNext;
        [Tooltip("위에서 아래로: 이름, 설명, 공격력, 사거리")]
        [SerializeField] RectTransform[] _lines = new RectTransform[0];

        // 셋째 줄이 들어갈 만큼 위의 줄들을 올리는 거리. 글자 크기는 그대로다.
        static readonly float[] Raise = { 8f, 16f, 23f, 29f };

        Vector2[] _rest;

        public UiButton Button => _button;
        public Tier Tier { get; private set; }
        public int Cost { get; private set; }

        /// <summary>from에서 to로 올리는 카드로 채운다.</summary>
        public void ShowUpgrade(TowerKind kind, Tier from, Tier to, Sprite picture)
        {
            Fill(kind, to, picture);
            Cost = TowerCatalog.Cost(kind, to);
            _price.text = Strings.Number(Cost);
            SetUpgradable(true);
            if (_stats == null) return;
            TowerStats now = TowerCatalog.Stats(kind, from), next = TowerCatalog.Stats(kind, to);
            _damageNow.text = Strings.Stat(now.Damage);
            _damageNext.text = Strings.Stat(next.Damage);
            _rangeNow.text = Strings.Stat(now.Range);
            _rangeNext.text = Strings.Stat(next.Range);
            if (now.Burst != next.Burst) ShowExtra(Strings.Arrows, now.Burst, next.Burst);
            else if (now.FireDps != next.FireDps) ShowExtra(Strings.Burn, now.FireDps, next.FireDps);
            else Arrange(false);
        }

        void ShowExtra(string label, float now, float next)
        {
            _extraLabel.text = label;
            _extraNow.text = Strings.Stat(now);
            _extraNext.text = Strings.Stat(next);
            Arrange(true);
        }

        void Arrange(bool extra)
        {
            if (_rest == null) _rest = System.Array.ConvertAll(_lines, line => line.anchoredPosition);
            for (int i = 0; i < _lines.Length; i++) _lines[i].anchoredPosition = _rest[i] + new Vector2(0f, extra ? Raise[i] : 0f);
            _extra.SetActive(extra);
        }

        /// <summary>더 올릴 수 없는 타워를 보여 준다.</summary>
        public void ShowMax(TowerKind kind, Tier tier, Sprite picture)
        {
            Fill(kind, tier, picture);
            SetUpgradable(false);
            if (_stats != null) Arrange(false);
            _button.Dimmed = false;
        }

        void Fill(TowerKind kind, Tier tier, Sprite picture)
        {
            gameObject.SetActive(true);
            Tier = tier;
            _picture.sprite = picture;
            _name.text = Strings.TowerName(kind, tier);
            _line.text = Strings.TowerLine(kind, tier);
        }

        void SetUpgradable(bool upgradable)
        {
            _button.interactable = upgradable;
            _priceTag.SetActive(upgradable);
            if (_maxBadge != null) _maxBadge.SetActive(!upgradable);
            if (_stats != null) _stats.SetActive(upgradable);
        }
    }
}
