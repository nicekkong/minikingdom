using MiniKingdom.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MiniKingdom.Game
{
    /// <summary>아래쪽 타워 카드. 끌면 배치가 시작된다.</summary>
    [RequireComponent(typeof(UiButton))]
    public class TowerCard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        [SerializeField] TowerKind _kind;
        [SerializeField] BattleRunner _runner;
        [SerializeField] PlacementController _placement;
        [SerializeField] Hud _hud;
        [SerializeField] UiButton _button;
        [SerializeField] TMP_Text _price;

        public TowerKind Kind => _kind;

        int Cost => TowerCatalog.Cost(_kind, Tier.Base);
        bool Affordable => _runner.Battle.Gold >= Cost;

        void Awake() => _price.text = Strings.Number(Cost);

        void Update() => Refresh();

        public void Refresh() => _button.Dimmed = !Affordable;

        public void OnBeginDrag(PointerEventData pointer)
        {
            if (_placement.Active) return; // 둘째 손가락
            if (!Affordable) _hud.DenyGold();
            else _placement.BeginDrag(_kind, pointer);
        }

        public void OnDrag(PointerEventData pointer) => _placement.Drag(pointer);

        public void OnEndDrag(PointerEventData pointer) => _placement.EndDrag(pointer);

        public void OnPointerClick(PointerEventData pointer)
        {
            if (pointer.dragging || _placement.Active) return;
            if (Affordable) _hud.ShowDragHint();
            else _hud.DenyGold();
        }
    }
}
