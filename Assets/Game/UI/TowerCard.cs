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
        /// <summary>금광은 서 있는 수가 한도에 닿으면 더 지을 수 없다. 팔면 다시 된다.</summary>
        bool Available => _kind != TowerKind.Mine || _runner.Battle.MinesLeft > 0;

        void Awake() => _price.text = Strings.Number(Cost);

        void Update() => Refresh();

        public void Refresh() => _button.Dimmed = !Affordable || !Available;

        public void OnBeginDrag(PointerEventData pointer)
        {
            if (_placement.Active || !Available) return; // 둘째 손가락, 또는 더 지을 수 없는 금광
            if (!Affordable) _hud.DenyGold();
            else _placement.BeginDrag(_kind, pointer);
        }

        public void OnDrag(PointerEventData pointer) => _placement.Drag(pointer);

        public void OnEndDrag(PointerEventData pointer) => _placement.EndDrag(pointer);

        public void OnPointerClick(PointerEventData pointer)
        {
            if (pointer.dragging || _placement.Active || !Available) return;
            if (Affordable) _hud.ShowDragHint();
            else _hud.DenyGold();
        }
    }
}
