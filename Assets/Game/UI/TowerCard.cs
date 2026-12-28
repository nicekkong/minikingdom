using MiniKingdom.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MiniKingdom.Game
{
    /// <summary>아래쪽 타워 카드. 누르면 설명 말풍선이 뜨고, 끌면 배치가 시작된다.</summary>
    [RequireComponent(typeof(UiButton))]
    public class TowerCard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        [SerializeField] TowerKind _kind;
        [SerializeField] BattleRunner _runner;
        [SerializeField] PlacementController _placement;
        [SerializeField] Hud _hud;
        [SerializeField] TowerInfoBubble _bubble;
        [SerializeField] HeroController _heroes;
        [SerializeField] UiButton _button;
        [SerializeField] TMP_Text _price;
        [Tooltip("더 지을 수 없을 때 붙는 자물쇠. 금화가 모자란 카드와 달라 보이게 한다")]
        [SerializeField] Graphic _lock;

        public TowerKind Kind => _kind;

        int Cost => TowerCatalog.Cost(_kind, Tier.Base);
        bool Affordable => _runner.Battle.Gold >= Cost;
        bool Available => !AtLimit(_runner.Battle, _kind);

        /// <summary>금광과 훈련소는 서 있는 수가 한도에 닿으면 더 지을 수 없다. 팔면 다시 된다.</summary>
        public static bool AtLimit(Battle battle, TowerKind kind) =>
            (kind == TowerKind.Mine && battle.MinesLeft <= 0) || (kind == TowerKind.Barracks && battle.BarracksLeft <= 0);

        /// <summary>한도가 있는 종류를 더 지을 수 없을 때의 까닭.</summary>
        public static PlacementResult LimitOf(TowerKind kind) => kind == TowerKind.Barracks ? PlacementResult.BarracksLimit : PlacementResult.MineLimit;

        void Awake() => _price.text = Strings.Number(Cost);

        void Update() => Refresh();

        public void Refresh()
        {
            bool locked = !Available;
            _button.Dimmed = locked || !Affordable;
            if (_lock.gameObject.activeSelf != locked) _lock.gameObject.SetActive(locked);
            // 흐려질 때 카드의 그림이 모두 어두워지므로 자물쇠만 다시 밝힌다.
            if (locked) _lock.canvasRenderer.SetColor(Color.white);
        }

        public void OnBeginDrag(PointerEventData pointer)
        {
            _bubble.Close();
            _heroes.Dismiss();
            if (_placement.Active) return; // 둘째 손가락
            if (!Available) _hud.DenyLimit(_kind);
            else if (!Affordable) _hud.DenyGold();
            else _placement.BeginDrag(_kind, pointer);
        }

        public void OnDrag(PointerEventData pointer) => _placement.Drag(pointer);

        public void OnEndDrag(PointerEventData pointer) => _placement.EndDrag(pointer);

        public void OnPointerClick(PointerEventData pointer)
        {
            if (pointer.dragging || _placement.Active) return;
            _heroes.Dismiss(); // 영웅 카드나 조준은 닫는다
            // 지을 수 없을 때도 무엇인지는 보여 준다.
            _bubble.Toggle(_kind, (RectTransform)transform);
            if (!Available) _hud.DenyLimit(_kind);
            else if (!Affordable) _hud.DenyGold();
        }
    }
}
