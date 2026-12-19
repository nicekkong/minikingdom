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
        }

        /// <summary>더 올릴 수 없는 타워를 보여 준다.</summary>
        public void ShowMax(TowerKind kind, Tier tier, Sprite picture)
        {
            Fill(kind, tier, picture);
            SetUpgradable(false);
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
