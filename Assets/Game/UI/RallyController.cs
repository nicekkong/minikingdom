using System.Collections.Generic;
using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 타워 메뉴의 '집합 장소' 버튼으로 훈련소 병사가 설 곳을 고른다. 고르는 동안 탑 둘레에 집합 범위 원과 지금의 집합 장소를 그린다.
    /// 원 안의 길을 누르면 병사가 그리로 걸어가고 메뉴가 닫힌다. 원 밖이나 길이 아닌 곳은 거절 소리를 내고 계속 기다린다(영웅 배치와 같은 R8).
    /// 고르는 동안에는 타워 메뉴 판을 숨기고(원을 가리지 않게, R9), 원을 가리지 않는 화면 아래 구석에 안내와 '그만두기' 버튼을 띄운다.
    /// 그만두면 메뉴 판이 다시 나온다.
    /// 메뉴가 닫히거나, 그 훈련소가 없어지거나, 멈추거나, 판이 끝나거나 바뀌거나, 타워를 끌기 시작하거나, 영웅 조작이 시작되면 고르기를 버린다.
    /// 영웅을 누른 것은 이것보다 먼저다(TowerMenu가 영웅 쪽에 먼저 묻는다).
    /// </summary>
    public class RallyController : MonoBehaviour
    {
        const float PointRing = 0.45f; // 지금의 집합 장소에 그리는 작은 원의 반지름(월드)

        [SerializeField] BattleRunner _runner;
        [SerializeField] PlacementController _placement;
        [SerializeField] Hud _hud;
        [SerializeField] TowerMenu _menu;
        [SerializeField] HeroController _heroes;
        [SerializeField] Camera _camera;
        [Tooltip("탑 둘레의 집합 범위")]
        [SerializeField] RangeRing _ring;
        [Tooltip("지금의 집합 장소")]
        [SerializeField] RangeRing _point;
        [Tooltip("고르는 동안 뜨는 안내와 그만두기 버튼")]
        [SerializeField] UiButton _stop;
        [SerializeField] RectTransform _root;
        [SerializeField] RectTransform _safeArea;
        [Tooltip("왼쪽 아래(영웅 버튼 줄 위)와 오른쪽 아래(웨이브 버튼 위)의 자리. 안전 영역 모서리에서")]
        [SerializeField] Vector2 _leftAt = new Vector2(14f, 334f), _rightAt = new Vector2(-16f, 196f);

        Battle _battle; // 고르기 시작한 전투. 다시 시작했는지 알아보는 데만 쓴다.
        Tower _tower;
        TowerStats _rangeLook, _pointLook;

        /// <summary>집합 장소를 누르기를 기다리는 중인지.</summary>
        public bool Active => _tower != null;

        /// <summary>집합 장소를 고르는 훈련소.</summary>
        public Tower Tower => _tower;

        void Awake()
        {
            _stop.onClick.AddListener(Cancel);
            _stop.gameObject.SetActive(false);
        }

        /// <summary>'집합 장소' 버튼. 고르는 중이면 그만두고, 아니면 그 훈련소의 집합 장소 고르기를 시작한다. 멈춰 있으면 거절한다.</summary>
        public void Press(Tower tower)
        {
            Sync();
            if (Active)
            {
                Cancel();
                return;
            }
            if (!Ready() || tower == null || tower.Kind != TowerKind.Barracks) return;
            _heroes.Dismiss(); // 영웅 카드나 조준과 함께 기다리지 않는다
            _battle = _runner.Battle;
            _tower = tower;
            _menu.ShowPanel();
            Refresh();
        }

        /// <summary>고르기를 그만둔다. 집합 장소는 그대로다.</summary>
        public void Cancel()
        {
            _tower = null;
            _battle = null;
            _ring.Hide();
            _point.Hide();
            if (_stop != null) _stop.gameObject.SetActive(false);
            if (_menu != null) _menu.ShowPanel();
        }

        /// <summary>
        /// 판의 한 점(화면 픽셀)을 누른다. 고르는 중이면 이쪽이 받아 true이고, 그때는 타워 메뉴가 다른 타워를 열지 않는다.
        /// 옮기면 고르기를 마치고 메뉴를 닫는다.
        /// </summary>
        public bool TapBoard(Vector2 screen)
        {
            Sync();
            if (!Active) return false;
            if (!Ready()) return true;
            switch (_runner.Battle.TrySetRally(_tower.Id, Ground(screen)))
            {
                case RallyResult.Ok:
                    Cancel();
                    _menu.Close();
                    break;
                case RallyResult.OutOfRange:
                case RallyResult.NotOnPath:
                    _hud.Deny(); // 원 안의 길을 다시 누르기를 기다린다
                    break;
                default:
                    Cancel();
                    _hud.Deny();
                    break;
            }
            return true;
        }

        // ---- 안쪽 ----

        void Update() => Refresh();

        /// <summary>기다릴 까닭이 없어졌으면 버리고, 집합 범위 원과 지금의 집합 장소를 그린다.</summary>
        public void Refresh()
        {
            Sync();
            if (!Active) return;
            _ring.Show(_tower.Position, _rangeLook ??= Look(SoldierCatalog.RallyRange), RingLook.Selected);
            _point.Show(_runner.Battle.RallyOf(_tower.Id), _pointLook ??= Look(PointRing), RingLook.Valid);
            PlaceStop();
        }

        /// <summary>
        /// 안내와 그만두기 버튼을 탑의 반대쪽 아래 구석에 둔다. 그쪽이 집합 범위 원과 겹치면 다른 쪽에 둔다.
        /// 둘 다 겹치면(아주 좁은 화면) 덜 겹치는 쪽이다.
        /// </summary>
        void PlaceStop()
        {
            if (!_stop.gameObject.activeSelf) _stop.gameObject.SetActive(true);
            Rect ring = RingInCanvas();
            bool towerLeft = ring.center.x <= SafeCentreX();
            bool away = towerLeft; // 탑이 왼쪽이면 오른쪽 구석
            float first = Overlap(away, ring), second = Overlap(!away, ring);
            Put(second < first ? !away : away);
        }

        float SafeCentreX()
        {
            Vector2 min = _root.InverseTransformPoint(_safeArea.TransformPoint(_safeArea.rect.min));
            Vector2 max = _root.InverseTransformPoint(_safeArea.TransformPoint(_safeArea.rect.max));
            return (min.x + max.x) * 0.5f;
        }

        // 그 구석에 두었을 때 원의 테두리 상자와 겹치는 넓이
        float Overlap(bool right, Rect ring)
        {
            Put(right);
            Rect bar = StopInCanvas();
            float w = Mathf.Min(bar.xMax, ring.xMax) - Mathf.Max(bar.xMin, ring.xMin), h = Mathf.Min(bar.yMax, ring.yMax) - Mathf.Max(bar.yMin, ring.yMin);
            return w > 0f && h > 0f ? w * h : 0f;
        }

        void Put(bool right)
        {
            var stop = (RectTransform)_stop.transform;
            Vector2 corner = right ? new Vector2(1f, 0f) : Vector2.zero;
            stop.anchorMin = stop.anchorMax = corner; // 누를 때 가운데로 줄어들도록 중심점은 가운데 그대로
            stop.anchoredPosition = (right ? _rightAt : _leftAt) + Vector2.Scale(stop.rect.size, new Vector2(.5f, .5f) - corner);
        }

        /// <summary>그만두기 버튼의 캔버스 안 사각형(누르는 영역 포함).</summary>
        public Rect StopInCanvas()
        {
            var stop = (RectTransform)_stop.transform;
            Vector4 pad = _stop.targetGraphic.raycastPadding;
            Vector2 min = _root.InverseTransformPoint(stop.TransformPoint(stop.rect.min));
            Vector2 max = _root.InverseTransformPoint(stop.TransformPoint(stop.rect.max));
            return Rect.MinMaxRect(min.x + pad.x, min.y + pad.y, max.x - pad.z, max.y - pad.w);
        }

        /// <summary>집합 범위 원(땅 위)이 화면에서 차지하는 상자. 캔버스 좌표.</summary>
        public Rect RingInCanvas()
        {
            Rect canvas = _root.rect;
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            for (int i = 0; i < 32; i++)
            {
                float a = i * Mathf.PI * 2f / 32f;
                Vector3 view = _camera.WorldToViewportPoint(new Vector3(_tower.Position.X + Mathf.Cos(a) * SoldierCatalog.RallyRange, 0f,
                    _tower.Position.Y + Mathf.Sin(a) * SoldierCatalog.RallyRange));
                float x = (view.x - 0.5f) * canvas.width, y = (view.y - 0.5f) * canvas.height;
                xMin = Mathf.Min(xMin, x); xMax = Mathf.Max(xMax, x); yMin = Mathf.Min(yMin, y); yMax = Mathf.Max(yMax, y);
            }
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        static TowerStats Look(float range) => new TowerStats(range: range, damage: 0f, interval: 1f);

        void Sync()
        {
            if (!Active) return;
            bool stale = _battle != _runner.Battle || _runner.Finished || _runner.Paused || _placement.Active
                || _menu.Tower != _tower || _heroes.Mode != HeroMode.None || !Stands(_tower);
            if (stale) Cancel();
        }

        bool Stands(Tower tower)
        {
            IReadOnlyList<Tower> towers = _runner.Battle.Towers;
            for (int i = 0; i < towers.Count; i++)
                if (towers[i] == tower) return true;
            return false;
        }

        // 멈춰 있으면 거절 소리를 낸다. 끝난 판은 아무 소리 없이 받지 않는다(R3: 전투 규칙에는 멈춤이 없어 화면이 막는다).
        bool Ready()
        {
            if (_runner.Finished) return false;
            if (!_runner.Paused) return true;
            _hud.Deny();
            return false;
        }

        Vec2 Ground(Vector2 screen)
        {
            Ray ray = _camera.ScreenPointToRay(screen);
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance)) return new Vec2(float.MaxValue, float.MaxValue);
            Vector3 ground = ray.GetPoint(distance);
            return new Vec2(ground.x, ground.z);
        }
    }
}
