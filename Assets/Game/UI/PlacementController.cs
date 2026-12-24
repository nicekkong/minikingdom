using System;
using MiniKingdom.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 타워 카드를 끌어 판 위에 놓는다. 미리보기는 손가락보다 위에 뜨고, 놓이는 자리는 미리보기 자리다.
    /// Begin/Move/End는 장면 없이도 쓸 수 있다.
    /// </summary>
    public class PlacementController : MonoBehaviour
    {
        /// <summary>미리보기가 손가락보다 위에 뜨는 높이(화면 높이 비율).</summary>
        public const float Lift = 0.12f;
        const float TagHeight = 1.9f; // 안내 쪽지가 뜨는 높이(월드)

        const float TagPadding = 112f; // 쪽지에서 글을 뺀 너비

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly Color ValidTint = new Color(.92f, 1f, .88f, .88f);
        static readonly Color InvalidTint = new Color(1f, .42f, .36f, .85f);

        [SerializeField] BattleRunner _runner;
        [SerializeField] Camera _camera;
        [Tooltip("TowerKind 순서")]
        [SerializeField] GameObject[] _ghosts = new GameObject[0];
        [SerializeField] RangeRing _ring;
        [Header("화면")]
        [SerializeField] Canvas _canvas;
        [Tooltip("여기에 손가락을 놓으면 취소한다")]
        [SerializeField] RectTransform _cancelArea;
        [SerializeField] RectTransform _tag;
        [SerializeField] TMP_Text _tagText;

        Battle _battle; // 끌기를 시작한 전투. 다시 시작했는지 알아보는 데만 쓴다.
        MaterialPropertyBlock _tint;
        MeshRenderer[][] _ghostParts;
        bool _moved;
        bool _overCancel;
        bool _wasPaused;
        int _pointerId;

        public bool Active { get; private set; }
        public TowerKind Kind { get; private set; }
        public Vec2 Position { get; private set; }
        public PlacementResult Result { get; private set; }
        public bool Valid => Active && _moved && Result == PlacementResult.Ok;

        public void Init(BattleRunner runner) => _runner = runner;

        // ---- 배치 ----

        /// <summary>미리보기를 시작한다. 이미 있으면 바꾼다. 금화가 모자라거나 전투가 끝났으면 false.</summary>
        public bool Begin(TowerKind kind)
        {
            Cancel();
            if (_runner.Finished || _runner.Battle.Gold < TowerCatalog.Cost(kind, Tier.Base)) return false;
            _battle = _runner.Battle;
            _wasPaused = _runner.Paused;
            Kind = kind;
            Active = true;
            return true;
        }

        /// <summary>미리보기를 판 위의 자리로 옮긴다.</summary>
        public void Move(Vec2 world)
        {
            if (!Active) return;
            _moved = true;
            Position = world;
            Result = _runner.Battle.CheckPlacement(Kind, world); // 물 위, 금광 수도 여기서 알린다
            Show();
        }

        /// <summary>판 위에 놓으려 했지만 지을 수 없었다.</summary>
        public event Action Refused;

        /// <summary>손을 뗀다. 지었으면 true.</summary>
        public bool End(bool overUi, bool insideScreen)
        {
            bool build = Active && _moved && !overUi && insideScreen && _battle == _runner.Battle;
            TowerKind kind = Kind;
            Vec2 at = Position;
            Cancel();
            if (!build) return false;
            if (_runner.Battle.TryPlace(kind, at, out _)) return true;
            Refused?.Invoke();
            return false;
        }

        public void Cancel()
        {
            Active = false;
            _moved = false;
            _overCancel = false;
            _battle = null;
            foreach (GameObject ghost in _ghosts) ghost.SetActive(false);
            if (_ring != null) _ring.Hide();
            if (_tag != null) _tag.gameObject.SetActive(false);
        }

        void Update() => Refresh();

        /// <summary>끄는 동안 전투가 바뀌거나 끝나거나 멈추면 취소한다.</summary>
        public void Refresh()
        {
            if (!Active) return;
            if (_battle != _runner.Battle || _runner.Finished || (_runner.Paused && !_wasPaused)) Cancel();
        }

        internal void OnApplicationFocus(bool focused)
        {
            if (!focused) Cancel();
        }

        internal void OnApplicationPause(bool paused)
        {
            if (paused) Cancel();
        }

        // ---- 손가락 ----

        /// <summary>카드에서 끌기 시작. 이미 다른 손가락이 끌고 있으면 무시하고 false.</summary>
        public bool BeginDrag(TowerKind kind, PointerEventData pointer)
        {
            if (Active || !Begin(kind)) return false;
            _pointerId = pointer.pointerId;
            Aim(pointer.position);
            return true;
        }

        public void Drag(PointerEventData pointer)
        {
            if (Active && pointer.pointerId == _pointerId) Aim(pointer.position);
        }

        public void EndDrag(PointerEventData pointer)
        {
            if (!Active || pointer.pointerId != _pointerId) return;
            if (WasCanceled(pointer))
            {
                Cancel();
                return;
            }
            Aim(pointer.position);
            End(IsOverCancelArea(pointer.position), IsInsideScreen(pointer.position));
        }

        // 전화나 홈 동작으로 끊긴 터치도 손을 뗀 것처럼 전달되므로 따로 확인한다.
        static bool WasCanceled(PointerEventData pointer)
        {
            if (!(pointer is ExtendedPointerEventData extended) || !(extended.device is Touchscreen screen)) return false;
            foreach (var touch in screen.touches)
                if (touch.touchId.ReadValue() == extended.touchId) return touch.phase.ReadValue() == TouchPhase.Canceled;
            return false;
        }

        /// <summary>손가락 자리(화면 픽셀)에 맞춰 미리보기를 옮긴다.</summary>
        public void Aim(Vector2 pointer)
        {
            if (!Active) return;
            _overCancel = IsOverCancelArea(pointer);
            Ray ray = _camera.ScreenPointToRay(Lifted(pointer));
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance)) return;
            Vector3 ground = ray.GetPoint(distance);
            Move(new Vec2(ground.x, ground.z));
        }

        public bool IsOverCancelArea(Vector2 pointer) =>
            _cancelArea != null && RectTransformUtility.RectangleContainsScreenPoint(_cancelArea, pointer, _canvas.worldCamera);

        bool IsInsideScreen(Vector2 pointer) =>
            _camera.pixelRect.Contains(pointer) && _camera.pixelRect.Contains(Lifted(pointer));

        Vector2 Lifted(Vector2 pointer) => pointer + new Vector2(0f, Lift * _camera.pixelHeight);

        // ---- 미리보기 ----

        void Show()
        {
            bool good = Valid && !_overCancel;
            var at = new Vector3(Position.X, 0f, Position.Y);
            for (int i = 0; i < _ghosts.Length; i++)
            {
                bool mine = i == (int)Kind;
                if (_ghosts[i].activeSelf != mine) _ghosts[i].SetActive(mine);
                if (!mine) continue;
                _ghosts[i].transform.position = at;
                if (_tint == null) _tint = new MaterialPropertyBlock();
                _tint.SetColor(BaseColor, good ? ValidTint : InvalidTint);
                foreach (MeshRenderer part in PartsOf(i)) part.SetPropertyBlock(_tint);
            }
            if (_ring != null) _ring.Show(Position, TowerCatalog.Stats(Kind, Tier.Base), good ? RingLook.Valid : RingLook.Invalid);
            if (_tag == null) return;

            if (_tag.gameObject.activeSelf == good) _tag.gameObject.SetActive(!good);
            if (good) return;
            string reason = _overCancel ? Strings.ReleaseToCancel : Strings.Problem(Result);
            if (!ReferenceEquals(_tagText.text, reason))
            {
                _tagText.text = reason;
                _tag.sizeDelta = new Vector2(TagPadding + _tagText.preferredWidth, _tag.sizeDelta.y);
            }
            PlaceTag(at + Vector3.up * TagHeight);
        }

        MeshRenderer[] PartsOf(int ghost)
        {
            if (_ghostParts == null) _ghostParts = new MeshRenderer[_ghosts.Length][];
            return _ghostParts[ghost] ?? (_ghostParts[ghost] = _ghosts[ghost].GetComponentsInChildren<MeshRenderer>(true));
        }

        void PlaceTag(Vector3 world)
        {
            Rect canvas = ((RectTransform)_canvas.transform).rect;
            Vector3 view = _camera.WorldToViewportPoint(world);
            Vector2 half = _tag.rect.size * 0.5f;
            _tag.anchoredPosition = new Vector2(
                Mathf.Clamp((view.x - 0.5f) * canvas.width, canvas.xMin + half.x, canvas.xMax - half.x),
                Mathf.Clamp((view.y - 0.5f) * canvas.height, canvas.yMin + half.y, canvas.yMax - half.y));
        }
    }
}
