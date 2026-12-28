using MiniKingdom.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniKingdom.Game
{
    /// <summary>타워 메뉴 안의 종이 카드 한 장. 올라갈 단계의 그림, 이름, 설명, 값과 바뀌는 능력치를 보여 준다.</summary>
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
        [Tooltip("첫째 줄. 공격하는 타워는 공격력, 금광은 웨이브 금화")]
        [SerializeField] GameObject _damageRow;
        [SerializeField] TMP_Text _damageLabel;
        [SerializeField] TMP_Text _damageNow;
        [SerializeField] TMP_Text _damageNext;
        [Tooltip("둘째 줄. 공격하는 타워는 사거리")]
        [SerializeField] GameObject _rangeRow;
        [SerializeField] TMP_Text _rangeLabel;
        [SerializeField] TMP_Text _rangeNow;
        [SerializeField] TMP_Text _rangeNext;
        [Tooltip("화살 수, 불 피해, 튀는 수처럼 갈래의 능력치가 바뀔 때만 나오는 셋째 줄")]
        [SerializeField] GameObject _extra;
        [SerializeField] TMP_Text _extraLabel;
        [SerializeField] TMP_Text _extraNow;
        [SerializeField] TMP_Text _extraNext;
        [Tooltip("위에서 아래로: 이름, 설명, 공격력, 사거리")]
        [SerializeField] RectTransform[] _lines = new RectTransform[0];

        // 셋째 줄이 들어갈 만큼 위의 줄들을 올리는 거리. 글자 크기는 그대로다.
        static readonly float[] Raise = { 8f, 16f, 23f, 29f };

        Vector2[] _rest;
        int _rows;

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
            _rows = 0;
            if (kind == TowerKind.Mine)
            {
                // 금광은 공격하지 않으므로 바뀌는 것만 보인다.
                if (now.Income != next.Income) Row(Strings.Income, Strings.Stat(now.Income), Strings.Stat(next.Income));
                if (now.Bounty != next.Bounty) Row(Strings.Bounty, Strings.Stat(now.Bounty), Strings.Stat(next.Bounty));
                if (now.Range != next.Range) Row(Strings.Range, Strings.Stat(now.Range), Strings.Stat(next.Range));
            }
            else if (kind == TowerKind.Barracks)
            {
                // 훈련소는 스스로 치지 않으므로 병사 한 명의 능력치를 보인다. 셋째 줄은 갈래의 능력(막는 수, 방패 뚫기)이 바뀔 때만.
                SoldierStats was = SoldierCatalog.Stats(from), will = SoldierCatalog.Stats(to);
                Row(Strings.SoldierHp, Strings.Stat(was.MaxHp), Strings.Stat(will.MaxHp));
                Row(Strings.Damage, Strings.Stat(was.Damage), Strings.Stat(will.Damage));
                if (was.HoldCount != will.HoldCount) Row(Strings.HoldCount, Strings.Stat(was.HoldCount), Strings.Stat(will.HoldCount));
                else if (was.ArmorPierce != will.ArmorPierce) Row(Strings.ArmorPierce, Strings.Ratio(was.ArmorPierce), Strings.Ratio(will.ArmorPierce));
            }
            else
            {
                Row(Strings.Damage, Strings.Stat(now.Damage), Strings.Stat(next.Damage));
                Row(Strings.Range, Strings.Stat(now.Range), Strings.Stat(next.Range));
                // 셋째 줄은 갈래를 나타내는 것 하나만. 함께 바뀌는 감속보다 얼림처럼 그 갈래만의 능력을 먼저 보인다.
                if (now.Burst != next.Burst) Row(Strings.Arrows, Strings.Stat(now.Burst), Strings.Stat(next.Burst));
                else if (now.FireDps != next.FireDps) Row(Strings.Burn, Strings.Stat(now.FireDps), Strings.Stat(next.FireDps));
                else if (now.Chain != next.Chain) Row(Strings.Chain, Strings.Stat(now.Chain), Strings.Stat(next.Chain));
                else if (now.FreezeTime != next.FreezeTime) Row(Strings.Freeze, Strings.SecondsStat(now.FreezeTime), Strings.SecondsStat(next.FreezeTime));
                else if (now.Vulnerable != next.Vulnerable) Row(Strings.Vulnerable, Strings.Ratio(now.Vulnerable), Strings.Ratio(next.Vulnerable));
                else if (now.Slow != next.Slow) Row(Strings.Slow, Strings.Ratio(now.Slow), Strings.Ratio(next.Slow));
            }
            _damageRow.SetActive(_rows > 0);
            _rangeRow.SetActive(_rows > 1);
            Arrange(_rows > 2);
        }

        // 위에서부터 빈 줄에 채운다.
        void Row(string label, string now, string next)
        {
            switch (_rows++)
            {
                case 0: Put(_damageLabel, _damageNow, _damageNext); break;
                case 1: Put(_rangeLabel, _rangeNow, _rangeNext); break;
                default: Put(_extraLabel, _extraNow, _extraNext); break;
            }

            void Put(TMP_Text labelText, TMP_Text nowText, TMP_Text nextText)
            {
                labelText.text = label;
                nowText.text = now;
                nextText.text = next;
            }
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
