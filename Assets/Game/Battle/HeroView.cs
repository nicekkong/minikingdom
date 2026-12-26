using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>지금 보이는 영웅의 동작.</summary>
    public enum HeroPose { Idle, Walk, Attack, Special, Dying, Grave, Rising }

    /// <summary>
    /// 길 위에 선 영웅 한 명의 겉모습: 서기, 걷기, 공격, 특수 공격, 맞을 때 번쩍임, 쓰러짐, 묘비, 일어남.
    /// 발밑에는 영웅 색의 둥근 빛이 있다. 규칙은 하나도 바꾸지 않는다.
    /// </summary>
    public class HeroView : MonoBehaviour
    {
        /// <summary>쓰러지기 시작한 뒤 몸이 사라지고 묘비가 서기까지의 시간(전투 시간).</summary>
        public const float GraveDelay = 1.1f;
        const float PopSeconds = 0.3f;
        const float FlashSeconds = 0.09f;
        const float TurnSpeed = 540f; // 초당 도는 각도
        const float FadeSeconds = 0.12f;
        static readonly Quaternion GraveFacing = Quaternion.Euler(0f, 165f, 0f);

        static readonly int IdleState = Animator.StringToHash("Idle");
        static readonly int MoveState = Animator.StringToHash("Move");
        static readonly int AttackState = Animator.StringToHash("Attack");
        static readonly int SpecialState = Animator.StringToHash("Special");
        static readonly int DeathState = Animator.StringToHash("Death");
        static readonly int RiseState = Animator.StringToHash("Rise");

        [SerializeField] HeroKind _kind;
        [SerializeField] Transform _model;
        [SerializeField] Animator _animator;
        [SerializeField] SkinnedMeshRenderer _renderer;
        [SerializeField] Material _material;
        [SerializeField] Material _flashMaterial;
        [Tooltip("쓰러진 자리에 서는 묘비. 처음에는 꺼 둔다")]
        [SerializeField] Transform _grave;
        [Tooltip("발밑의 영웅 색 빛")]
        [SerializeField] GameObject _halo;
        [Tooltip("영웅을 알아보는 주색. 효과도 이 색을 쓴다")]
        [SerializeField] Color _color = Color.white;
        [Tooltip("달리기 동작을 1배속으로 틀 때 발이 땅을 미는 속도(월드 단위/초)")]
        [SerializeField] float _strideSpeed = 1f;
        [SerializeField] float _height = 0.9f;
        [Tooltip("누르면 이 영웅을 고른 것으로 보는 둘레(월드)")]
        [SerializeField] float _tapRadius = 0.45f;
        [SerializeField] float _attackSeconds = 1f;
        [SerializeField] float _specialSeconds = 1f;
        [SerializeField] float _riseSeconds = 1f;

        MapPath _path;
        HeroPose _pose;
        float _poseTime;
        float _flash;
        float _playing = -1f;
        float _arrive = -1f; // 불려 나온 뒤 지난 시간. 음수면 다 나왔다
        Quaternion _facing;
        Vector3 _lookAt;
        bool _hasLook;
        Material _shown;
        Vector3 _modelScale, _graveScale;

        public HeroKind Kind => _kind;
        public HeroPose Pose => _pose;
        public Color MainColor => _color;
        public float Height => _height;
        public float TapRadius => _tapRadius;
        /// <summary>쓰러진 자리에 묘비가 서 있다.</summary>
        public bool GraveShown => _grave.gameObject.activeSelf;
        /// <summary>몸이 보인다(묘비만 남으면 false).</summary>
        public bool BodyShown => _model.gameObject.activeSelf;

        void Prepare()
        {
            if (_modelScale != Vector3.zero) return;
            _modelScale = _model.localScale;
            _graveScale = _grave.localScale;
        }

        /// <summary>전투의 영웅에 맞춰 처음 보인다. 저장에서 이어 하면 쓰러진 채로 시작할 수도 있다.</summary>
        public void Show(Hero hero, MapPath path)
        {
            Prepare();
            // 같은 영웅 화면을 다음 판에 다시 쓰므로 지난 판의 묘비를 치운다.
            _grave.gameObject.SetActive(false);
            _grave.localScale = _graveScale;
            _path = path;
            _flash = 0f;
            _arrive = -1f;
            _hasLook = false;
            Wear(_material);
            _model.localScale = _modelScale;
            _model.localRotation = Quaternion.identity;
            Place(hero.PathDistance);
            _facing = Quaternion.LookRotation(-RoadShape.DirectionAt(_path, Shown(hero.PathDistance)));
            transform.rotation = _facing;
            if (hero.State == HeroState.Dead) ToGrave(false);
            else
            {
                SetBody(true);
                // 다시 켜진 Animator는 처음 상태로 돌아가 있으므로 같은 자세라도 새로 튼다.
                Enter(hero.State == HeroState.Walking ? HeroPose.Walk : HeroPose.Idle, 0f, restart: true);
            }
        }

        /// <summary>막 불려 나왔다. 작게 튀어 오르며 나타난다. Show 뒤에 부른다.</summary>
        public void Arrive() => _arrive = 0f;

        /// <summary>살아 있거나 쓰러진 영웅의 자리와 동작을 맞춘다. timeScale은 화면 배속, deltaTime은 배속을 곱한 시간.</summary>
        public void Follow(Hero hero, float timeScale, float deltaTime)
        {
            _poseTime += deltaTime;
            Place(hero.PathDistance);
            if (hero.State == HeroState.Dead)
            {
                if (_pose != HeroPose.Dying && _pose != HeroPose.Grave) Fall();
                if (_pose == HeroPose.Dying && _poseTime >= GraveDelay) ToGrave(true);
            }
            else
            {
                if (_pose == HeroPose.Dying || _pose == HeroPose.Grave) Revive();
                bool walking = hero.State == HeroState.Walking;
                bool spinning = hero.SpinLeft > 0f;
                if (spinning && _pose != HeroPose.Special) Enter(HeroPose.Special, 0.08f);
                else if (_pose == HeroPose.Special && SpecialDone(spinning)) Enter(walking ? HeroPose.Walk : HeroPose.Idle, 0.15f);
                else if (_pose == HeroPose.Attack && (walking || _poseTime >= _attackSeconds)) Enter(walking ? HeroPose.Walk : HeroPose.Idle, 0.15f);
                else if (_pose == HeroPose.Rising && _poseTime >= _riseSeconds) Enter(walking ? HeroPose.Walk : HeroPose.Idle, 0.2f);
                else if (_pose == HeroPose.Walk && !walking) Enter(HeroPose.Idle, 0.15f);
                else if (_pose == HeroPose.Idle && walking) Enter(HeroPose.Walk, 0.12f);
                Turn(hero, deltaTime);
            }
            SetPlaying(_pose == HeroPose.Walk ? timeScale * hero.Stats.WalkSpeed * RoadShape.VisualPace(hero.PathDistance) / _strideSpeed : timeScale);
            React(deltaTime);
        }

        bool SpecialDone(bool spinning) => !spinning && _poseTime >= _specialSeconds;

        /// <summary>전투가 끝난 뒤 그 자리에 선다. 쓰러져 있었으면 묘비가 그대로 있다.</summary>
        public void Stand(float timeScale, float deltaTime)
        {
            _poseTime += deltaTime;
            if (_pose == HeroPose.Dying && _poseTime >= GraveDelay) ToGrave(true);
            else if (_pose != HeroPose.Idle && _pose != HeroPose.Dying && _pose != HeroPose.Grave) Enter(HeroPose.Idle, 0.2f);
            SetPlaying(timeScale);
            React(deltaTime);
        }

        /// <summary>통상 공격을 휘두른다. target은 맞은 적의 자리다.</summary>
        public void Attack(Vector3 target)
        {
            LookAt(target);
            if (_pose == HeroPose.Special || _pose == HeroPose.Walk || !BodyShown) return;
            Enter(HeroPose.Attack, 0.05f, restart: true);
        }

        /// <summary>특수 공격을 쓴다. 유성은 떨어질 곳을 바라보며 부른다.</summary>
        public void Special(Vector3 target)
        {
            if (_kind == HeroKind.Mage) LookAt(target);
            Enter(HeroPose.Special, 0.06f, restart: true);
        }

        /// <summary>적에게 맞아 잠깐 번쩍인다.</summary>
        public void Hurt() => _flash = FlashSeconds;

        /// <summary>그 자리에서 쓰러지기 시작한다. 조금 뒤 몸이 사라지고 묘비가 선다.</summary>
        public void Fall()
        {
            if (_pose == HeroPose.Dying || _pose == HeroPose.Grave) return;
            _flash = FlashSeconds;
            _arrive = -1f;
            _model.localScale = _modelScale;
            SetBody(true);
            Enter(HeroPose.Dying, 0.05f, restart: true);
        }

        /// <summary>묘비가 사라지고 쓰러진 자리에서 일어난다.</summary>
        public void Revive()
        {
            if (_pose != HeroPose.Dying && _pose != HeroPose.Grave) return;
            _grave.gameObject.SetActive(false);
            _model.localScale = _modelScale;
            SetBody(true);
            Enter(HeroPose.Rising, 0f, restart: true);
        }

        /// <summary>이 광선이 영웅의 몸(발에서 머리까지 세운 기둥)을 tapRadius + extra 안으로 지나는지. 누른 곳이 영웅인지 볼 때 쓴다.</summary>
        public bool HitTest(Ray ray, float extra = 0f)
        {
            Vector3 foot = transform.position, head = foot + Vector3.up * _height;
            float reach = _tapRadius + extra;
            // 광선과 선분 사이의 가장 가까운 거리
            Vector3 u = ray.direction.normalized, v = head - foot, w = ray.origin - foot;
            float b = Vector3.Dot(u, v), c = Vector3.Dot(v, v), d = Vector3.Dot(u, w), e = Vector3.Dot(v, w);
            float denominator = c - b * b;
            float s = denominator > 1e-6f ? Mathf.Clamp01((e - b * d) / denominator) : 0f;
            float t = Mathf.Max(0f, b * s - d);
            return Vector3.Distance(ray.origin + u * t, foot + v * s) <= reach;
        }

        // ---- 안쪽 ----

        void Enter(HeroPose pose, float fade, bool restart = false)
        {
            if (_pose == pose && !restart) return;
            _pose = pose;
            _poseTime = 0f;
            int state = StateOf(pose);
            AnimatorCullingMode culling = _animator.cullingMode;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // 화면 밖이어도 자세를 바로 잡는다
            if (fade <= 0f) _animator.Play(state, 0, 0f);
            else _animator.CrossFadeInFixedTime(state, fade, 0, 0f);
            _animator.Update(0f);
            _animator.cullingMode = culling;
        }

        static int StateOf(HeroPose pose)
        {
            switch (pose)
            {
                case HeroPose.Walk: return MoveState;
                case HeroPose.Attack: return AttackState;
                case HeroPose.Special: return SpecialState;
                case HeroPose.Dying: return DeathState;
                case HeroPose.Rising: return RiseState;
                default: return IdleState;
            }
        }

        void ToGrave(bool pop)
        {
            _pose = HeroPose.Grave;
            _poseTime = pop ? 0f : PopSeconds;
            SetBody(false);
            _grave.gameObject.SetActive(true);
            _grave.localScale = pop ? Vector3.zero : _graveScale;
            _grave.rotation = GraveFacing; // 새긴 앞면과 기댄 무기가 화면 쪽을 본다
        }

        void SetBody(bool shown)
        {
            if (_model.gameObject.activeSelf != shown) _model.gameObject.SetActive(shown);
            if (_halo.activeSelf != shown) _halo.SetActive(shown);
        }

        float Shown(float distance) => RoadShape.VisualDistance(distance);

        void Place(float distance) => transform.position = RoadShape.PointAt(_path, Shown(distance));

        void LookAt(Vector3 target)
        {
            _lookAt = target;
            _hasLook = true;
        }

        // 걸을 때는 가는 쪽, 서 있을 때는 마지막으로 친 적 쪽, 그 전에는 적이 오는 쪽(길 시작)을 본다.
        void Turn(Hero hero, float deltaTime)
        {
            float shown = Shown(hero.PathDistance);
            Vector3 forward = RoadShape.DirectionAt(_path, shown);
            Vector3 want;
            if (hero.State == HeroState.Walking)
            {
                _hasLook = false;
                want = hero.Destination >= hero.PathDistance ? forward : -forward;
            }
            else if (_hasLook)
            {
                want = _lookAt - transform.position;
                want.y = 0f;
                if (want.sqrMagnitude < 1e-4f) want = -forward;
            }
            else want = -forward;
            _facing = Quaternion.RotateTowards(_facing, Quaternion.LookRotation(want.normalized), TurnSpeed * deltaTime);
            transform.rotation = _facing;
        }

        // 번쩍임, 튀어 나오기, 묘비 서기
        void React(float deltaTime)
        {
            if (_flash > 0f) _flash -= deltaTime;
            Wear(_flash > 0f ? _flashMaterial : _material);
            if (_arrive >= 0f)
            {
                _arrive += deltaTime;
                float t = _arrive / PopSeconds;
                _model.localScale = _modelScale * Mathf.LerpUnclamped(0.3f, 1f, Tween.OutBack(t));
                if (t >= 1f)
                {
                    _arrive = -1f;
                    _model.localScale = _modelScale;
                }
            }
            if (_pose == HeroPose.Dying && _poseTime > GraveDelay - FadeSeconds)
                _model.localScale = _modelScale * Mathf.Clamp01((GraveDelay - _poseTime) / FadeSeconds);
            if (_pose == HeroPose.Grave && _poseTime < PopSeconds)
                _grave.localScale = _graveScale * Mathf.Max(0f, Tween.OutBack(_poseTime / PopSeconds));
            else if (_pose == HeroPose.Grave) _grave.localScale = _graveScale;
        }

        void Wear(Material material)
        {
            if (ReferenceEquals(_shown, material)) return;
            _shown = material;
            _renderer.sharedMaterial = material;
        }

        void SetPlaying(float speed)
        {
            if (Mathf.Approximately(speed, _playing)) return;
            _playing = speed;
            _animator.speed = speed;
        }
    }
}
