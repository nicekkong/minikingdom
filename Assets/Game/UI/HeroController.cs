using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>영웅 조작이 지금 무엇을 기다리는지.</summary>
    public enum HeroMode
    {
        /// <summary>기다리는 것이 없다. 판을 누르면 영웅인지 먼저 본다.</summary>
        None,
        /// <summary>영웅 카드 3장이 떠 있다.</summary>
        Choosing,
        /// <summary>카드를 골랐고, 세울 길을 누르기를 기다린다.</summary>
        Placing,
        /// <summary>영웅을 골랐고, 걸어갈 길을 누르기를 기다린다.</summary>
        Selected,
        /// <summary>마법사의 유성이 떨어질 곳을 누르기를 기다린다.</summary>
        Aiming,
    }

    /// <summary>
    /// 영웅 부르기, 고르기, 옮기기, 특수 공격(유성 조준)을 판 누르기와 버튼으로 받는다. 판 누르기는 타워 메뉴보다 먼저 받는다.
    /// 멈추거나, 판이 끝나거나 바뀌거나, 타워를 끌기 시작하거나, 영웅이 쓰러지면 기다리던 것을 버린다.
    /// </summary>
    public class HeroController : MonoBehaviour
    {
        const float SelectedRing = 0.7f; // 고른 영웅 둘레에 그리는 원의 반지름(월드)

        [SerializeField] BattleRunner _runner;
        [SerializeField] PlacementController _placement;
        [SerializeField] Hud _hud;
        [SerializeField] TowerMenu _menu;
        [SerializeField] TowerInfoBubble _bubble;
        [SerializeField] BattleViews _views;
        [SerializeField] Camera _camera;
        [SerializeField] RangeRing _ring;

        Battle _battle; // 기다리기 시작한 전투. 다시 시작했는지 알아보는 데만 쓴다.
        HeroMode _mode;
        TowerStats _selectedLook, _aimLook;

        public HeroMode Mode => _mode;
        /// <summary>Placing일 때 고른 영웅.</summary>
        public HeroKind Picked { get; private set; }
        public bool CardsOpen => _mode == HeroMode.Choosing;

        // ---- 버튼 ----

        /// <summary>깃발이나 얼굴 버튼. 부르기 전이면 카드를 열고 닫고, 부른 뒤면 영웅을 고르거나 고르기를 푼다.</summary>
        public void PressHeroButton()
        {
            if (!Ready()) return;
            CloseOthers();
            Hero hero = _runner.Battle.Hero;
            if (hero == null) Enter(_mode == HeroMode.Choosing || _mode == HeroMode.Placing ? HeroMode.None : HeroMode.Choosing);
            else if (hero.State == HeroState.Dead)
            {
                Enter(HeroMode.None);
                _hud.Deny();
            }
            else Enter(_mode == HeroMode.Selected ? HeroMode.None : HeroMode.Selected);
        }

        /// <summary>영웅 카드를 고른다. 금화가 모자라면 금화를 흔들고 카드는 그대로 둔다.</summary>
        public void PickCard(HeroKind kind)
        {
            if (!Ready() || _mode != HeroMode.Choosing) return;
            if (_runner.Battle.Gold < HeroCatalog.Cost(kind))
            {
                _hud.DenyGold();
                return;
            }
            Picked = kind;
            Enter(HeroMode.Placing);
        }

        /// <summary>카드 판의 빈 곳을 눌렀다. 카드만 닫는다.</summary>
        public void CloseCards()
        {
            if (_mode == HeroMode.Choosing) Enter(HeroMode.None);
        }

        /// <summary>특수 공격 버튼. 마법사는 조준을 시작하고(다시 누르면 그만둔다), 기사와 바바리안은 곧바로 쓴다.</summary>
        public void PressSpecial()
        {
            if (!Ready()) return;
            CloseOthers();
            Hero hero = _runner.Battle.Hero;
            if (hero == null) return;
            if (_mode == HeroMode.Aiming)
            {
                Enter(HeroMode.None);
                return;
            }
            if (hero.State == HeroState.Dead || hero.SpecialLeft > 0f)
            {
                _hud.Deny();
                return;
            }
            if (hero.Kind == HeroKind.Mage)
            {
                Enter(HeroMode.Aiming);
                return;
            }
            Enter(HeroMode.None);
            if (_runner.Battle.TrySpecial(hero.Position) != HeroResult.Ok) _hud.Deny();
        }

        /// <summary>타워 카드를 누르거나 끌었다. 영웅 쪽에서 기다리던 것을 모두 버린다.</summary>
        public void Dismiss() => Enter(HeroMode.None);

        // ---- 판 누르기 ----

        /// <summary>
        /// 판의 한 점(화면 픽셀)을 누른다. 영웅 쪽이 받았으면 true이고, 그때는 타워 메뉴를 열지 않는다.
        /// 기다리는 것이 없으면 영웅을 누른 것만 받는다.
        /// </summary>
        public bool TapBoard(Vector2 screen)
        {
            Sync();
            if (_mode == HeroMode.None)
            {
                if (!TappedHero(screen)) return false;
                if (!Ready()) return true;
                CloseOthers();
                Enter(HeroMode.Selected);
                return true;
            }
            if (!Ready()) return true;
            Battle battle = _runner.Battle;
            Vec2 at = Ground(screen);
            switch (_mode)
            {
                case HeroMode.Placing:
                    switch (battle.TryHireHero(Picked, at))
                    {
                        case HeroResult.Ok:
                            Enter(HeroMode.None);
                            break;
                        case HeroResult.NoGold:
                            Enter(HeroMode.None);
                            _hud.DenyGold();
                            break;
                        case HeroResult.NotOnPath:
                            _hud.Deny(); // 길을 다시 누르기를 기다린다
                            break;
                        default:
                            Enter(HeroMode.None);
                            break;
                    }
                    break;
                case HeroMode.Selected:
                    // 영웅 자신이나 길이 아닌 곳을 누르면 고르기만 푼다.
                    if (!TappedHero(screen)) battle.TryMoveHero(at);
                    Enter(HeroMode.None);
                    break;
                case HeroMode.Aiming:
                    HeroResult result = battle.TrySpecial(at);
                    if (result == HeroResult.OutOfRange)
                    {
                        _hud.Deny(); // 원 안을 다시 누르기를 기다린다
                        break;
                    }
                    Enter(HeroMode.None);
                    if (result != HeroResult.Ok) _hud.Deny();
                    break;
                default:
                    Enter(HeroMode.None); // 카드가 떠 있을 때 판을 누르면 카드만 닫는다
                    break;
            }
            return true;
        }

        // ---- 안쪽 ----

        void Update() => Refresh();

        /// <summary>기다릴 까닭이 없어졌으면 버리고, 고른 영웅과 유성 사거리 원을 그린다.</summary>
        public void Refresh()
        {
            Sync();
            Hero hero = _runner.Battle.Hero;
            if (_mode == HeroMode.Selected) _ring.Show(hero.Position, _selectedLook ??= Look(SelectedRing), RingLook.Selected);
            else if (_mode == HeroMode.Aiming)
            {
                float range = _runner.Battle.HeroSpecialRange;
                if (_aimLook == null || !Mathf.Approximately(_aimLook.Range, range)) _aimLook = Look(range);
                _ring.Show(hero.Position, _aimLook, RingLook.Selected);
            }
            else _ring.Hide();
        }

        static TowerStats Look(float range) => new TowerStats(range: range, damage: 0f, interval: 1f);

        void Sync()
        {
            if (_mode == HeroMode.None) return;
            Battle battle = _runner.Battle;
            Hero hero = battle.Hero;
            bool stale = _battle != battle || _runner.Finished || _runner.Paused || _placement.Active;
            bool hiring = _mode == HeroMode.Choosing || _mode == HeroMode.Placing;
            // 부르는 중에는 아직 영웅이 없어야 하고, 고르거나 조준하는 중에는 살아 있는 영웅이 있어야 한다.
            bool lost = hiring ? hero != null : hero == null || hero.State == HeroState.Dead;
            if (stale || lost) Enter(HeroMode.None);
        }

        void Enter(HeroMode mode)
        {
            _mode = mode;
            _battle = mode == HeroMode.None ? null : _runner.Battle;
            if (mode == HeroMode.None) _ring.Hide();
        }

        // 멈춰 있으면 거절 소리를 낸다. 끝난 판은 아무 소리 없이 받지 않는다.
        bool Ready()
        {
            if (_runner.Finished) return false;
            if (!_runner.Paused) return true;
            _hud.Deny();
            return false;
        }

        // 영웅 버튼이나 영웅을 누르면 타워 메뉴와 카드 말풍선은 닫힌다.
        void CloseOthers()
        {
            _menu.Close();
            _bubble.Close();
        }

        /// <summary>살아 있는 영웅을 눌렀는지. 손가락 크기(48dp의 절반)보다 작은 영웅도 그만큼 넓게 눌린다.</summary>
        bool TappedHero(Vector2 screen)
        {
            Hero hero = _runner.Battle.Hero;
            HeroView view = _views.Hero;
            if (hero == null || hero.State == HeroState.Dead || view == null) return false;
            return view.HitTest(_camera.ScreenPointToRay(screen), Extra(view));
        }

        float Extra(HeroView view)
        {
            float pixels = 0.5f * Mathf.Max(UiButton.MinTouch / 1080f * _camera.pixelHeight, 48f * Screen.dpi / 160f);
            Vector3 middle = view.transform.position + Vector3.up * (view.Height * 0.5f);
            float worldPerPixel = _camera.orthographic
                ? 2f * _camera.orthographicSize / _camera.pixelHeight
                : 2f * Vector3.Distance(_camera.transform.position, middle) * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / _camera.pixelHeight;
            return Mathf.Max(0f, pixels * worldPerPixel - view.TapRadius);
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
