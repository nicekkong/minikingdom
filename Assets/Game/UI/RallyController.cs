using System.Collections.Generic;
using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 타워 메뉴의 '집합 장소' 버튼으로 훈련소 병사가 설 곳을 고른다. 고르는 동안 탑 둘레에 집합 범위 원과 지금의 집합 장소를 그린다.
    /// 원 안의 길을 누르면 병사가 그리로 걸어가고, 원 밖이나 길이 아닌 곳은 거절 소리를 내고 계속 기다린다(영웅 배치와 같은 R8). 같은 버튼을 다시 누르면 그만둔다.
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

        Battle _battle; // 고르기 시작한 전투. 다시 시작했는지 알아보는 데만 쓴다.
        Tower _tower;
        TowerStats _rangeLook, _pointLook;

        /// <summary>집합 장소를 누르기를 기다리는 중인지.</summary>
        public bool Active => _tower != null;

        /// <summary>집합 장소를 고르는 훈련소.</summary>
        public Tower Tower => _tower;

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
            Refresh();
        }

        /// <summary>고르기를 그만둔다. 집합 장소는 그대로다.</summary>
        public void Cancel()
        {
            _tower = null;
            _battle = null;
            _ring.Hide();
            _point.Hide();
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
