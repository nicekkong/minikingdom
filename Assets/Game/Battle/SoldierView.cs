using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>지금 보이는 병사의 동작. Gone은 쓰러진 뒤 몸이 사라져 다시 나오기를 기다리는 동안이다.</summary>
    public enum SoldierPose { Idle, Walk, Attack, Dying, Gone }

    /// <summary>
    /// 훈련소 병사 한 명의 겉모습: 서기, 걷기, 치기, 맞을 때 번쩍임, 쓰러졌다가 사라짐, 탑에서 다시 나옴.
    /// 영웅(HeroView)보다 작고 발밑 빛이 없다. 돕는 병사는 붙잡힌 적 쪽으로 반 걸음 다가가 친다. 규칙은 하나도 바꾸지 않는다.
    /// </summary>
    public class SoldierView : MonoBehaviour
    {
        /// <summary>쓰러지기 시작한 뒤 몸이 사라지기까지의 시간(전투 시간).</summary>
        public const float FallSeconds = 1.0f;
        const float FadeSeconds = 0.15f;
        const float PopSeconds = 0.25f;
        const float FlashSeconds = 0.09f;
        const float TurnSpeed = 720f;     // 초당 도는 각도
        const float SideStep = 0.3f;      // 자리 1, 2가 길 가운데에서 옆으로 비켜 서는 거리
        const float SideSpeed = 0.8f;     // 옆자리를 옮겨 가는 속도(월드/초)
        const float HelpReach = 0.3f;     // 돕는 병사가 다가가는 최대 거리
        const float HelpGap = 0.45f;      // 다가가도 적과 이만큼은 떨어진다
        const float HelpSpeed = 1.4f;     // 다가가고 물러나는 속도(월드/초)

        static readonly int IdleState = Animator.StringToHash("Idle");
        static readonly int MoveState = Animator.StringToHash("Move");
        static readonly int AttackState = Animator.StringToHash("Attack");
        static readonly int DeathState = Animator.StringToHash("Death");

        [SerializeField] Tier _tier;
        [SerializeField] Transform _model;
        [SerializeField] Animator _animator;
        [SerializeField] SkinnedMeshRenderer _renderer;
        [SerializeField] Material _material;
        [SerializeField] Material _flashMaterial;
        [Tooltip("이 단계를 알아보는 주색. 효과도 이 색을 쓴다")]
        [SerializeField] Color _color = Color.white;
        [Tooltip("달리기 동작을 1배속으로 틀 때 발이 땅을 미는 속도(월드 단위/초)")]
        [SerializeField] float _strideSpeed = 1f;
        [SerializeField] float _height = 0.8f;
        [Tooltip("누르면 이 병사를 고른 것으로 보는 둘레(월드)")]
        [SerializeField] float _tapRadius = 0.3f;
        [SerializeField] float _attackSeconds = 1f;

        SoldierPose _pose;
        float _poseTime;
        float _flash;
        float _playing = -1f;
        float _arrive = -1f; // 탑에서 나온 뒤 지난 시간. 음수면 다 나왔다
        float _sinceSwing;
        Quaternion _facing;
        Vector3 _side, _help, _lookAt;
        bool _hasLook;
        Material _shown;
        Vector3 _modelScale;
        MapPath _path;

        public Tier Tier => _tier;
        public SoldierPose Pose => _pose;
        public Color MainColor => _color;
        public float Height => _height;
        public float TapRadius => _tapRadius;
        /// <summary>보여 주는 병사(Soldier.Id). 판을 다시 시작하면 바뀐다.</summary>
        public int SoldierId { get; private set; }
        public int TowerId { get; private set; }
        /// <summary>몸이 보인다(쓰러져 사라진 동안은 false).</summary>
        public bool BodyShown => _model.gameObject.activeSelf;
        /// <summary>맞아서 번쩍이는 중이다.</summary>
        public bool Flashing => _flash > 0f;
        /// <summary>마지막으로 휘두른 뒤 지난 시간(전투 시간). 누가 쳤는지 알림에 없을 때 가장 오래 쉰 병사를 고르는 데 쓴다.</summary>
        public float SinceSwing => _sinceSwing;
        /// <summary>모델의 원래 크기 배율.</summary>
        public float ModelScale
        {
            get
            {
                Prepare();
                return _modelScale.x;
            }
        }

        void Prepare()
        {
            if (_modelScale == Vector3.zero) _modelScale = _model.localScale;
        }

        /// <summary>
        /// 전투의 병사에 맞춰 처음부터 보인다. 같은 화면을 다음 판에 다시 쓰므로 지난 상태를 모두 지운다.
        /// 쓰러져 있는 병사(이어 하기)는 쓰러지는 동작 없이 사라진 채로 시작한다.
        /// </summary>
        public void Show(Soldier soldier, MapPath path)
        {
            Prepare();
            _path = path;
            SoldierId = soldier.Id;
            TowerId = soldier.TowerId;
            _flash = 0f;
            _arrive = -1f;
            _hasLook = false;
            _sinceSwing = float.MaxValue;
            _help = Vector3.zero;
            _side = SideOf(soldier);
            Wear(_material);
            _model.localScale = _modelScale;
            _model.localRotation = Quaternion.identity;
            Place(soldier);
            _facing = Quaternion.LookRotation(Facing(soldier));
            transform.rotation = _facing;
            if (soldier.State == SoldierState.Dead)
            {
                _pose = SoldierPose.Gone;
                _poseTime = 0f;
                SetBody(false);
                return;
            }
            SetBody(true);
            // 다시 켜진 Animator는 처음 상태로 돌아가 있으므로 같은 자세라도 새로 튼다.
            Enter(soldier.State == SoldierState.Walking ? SoldierPose.Walk : SoldierPose.Idle, 0f, restart: true);
        }

        /// <summary>탑 문에서 막 나왔다. 작게 튀어 오르며 나타난다. Show 뒤에 부른다.</summary>
        public void Arrive()
        {
            if (!BodyShown) return;
            _arrive = 0f;
            _model.localScale = _modelScale * 0.3f;
        }

        /// <summary>
        /// 병사의 자리와 동작을 맞춘다. target은 지금 치는 적의 겉모습 자리(없으면 null), helping은 그 적을 같은 훈련소의 다른 병사가 붙잡았다는 뜻이다.
        /// timeScale은 화면 배속, deltaTime은 배속을 곱한 시간.
        /// </summary>
        public void Follow(Soldier soldier, Vector3? target, bool helping, float timeScale, float deltaTime)
        {
            _poseTime += deltaTime;
            if (_sinceSwing < 1e6f) _sinceSwing += deltaTime;
            if (soldier.State == SoldierState.Dead)
            {
                if (_pose != SoldierPose.Dying && _pose != SoldierPose.Gone) Fall();
                if (_pose == SoldierPose.Dying && _poseTime >= FallSeconds) Vanish();
                SetPlaying(timeScale);
                React(deltaTime);
                return;
            }
            if (_pose == SoldierPose.Dying || _pose == SoldierPose.Gone)
            {
                // 다시 나오는 알림을 놓쳤어도 상태를 따라 탑에서 다시 보인다.
                Show(soldier, _path);
                Arrive();
            }

            bool walking = soldier.State == SoldierState.Walking;
            _side = Vector3.MoveTowards(_side, SideOf(soldier), SideSpeed * deltaTime);
            _help = Vector3.MoveTowards(_help, walking ? Vector3.zero : HelpStep(soldier, target, helping), HelpSpeed * deltaTime);
            Place(soldier);
            if (target.HasValue) LookAt(target.Value);
            else if (walking) _hasLook = false;

            if (_pose == SoldierPose.Attack && (walking || _poseTime >= _attackSeconds)) Enter(walking ? SoldierPose.Walk : SoldierPose.Idle, 0.12f);
            else if (_pose == SoldierPose.Walk && !walking) Enter(SoldierPose.Idle, 0.12f);
            else if (_pose == SoldierPose.Idle && walking) Enter(SoldierPose.Walk, 0.1f);
            Turn(soldier, deltaTime);
            SetPlaying(_pose == SoldierPose.Walk ? timeScale * soldier.Stats.MoveSpeed / _strideSpeed : timeScale);
            React(deltaTime);
        }

        /// <summary>전투가 끝난 뒤 그 자리에 선다. 쓰러지던 병사는 마저 사라진다.</summary>
        public void Stand(float timeScale, float deltaTime)
        {
            _poseTime += deltaTime;
            if (_pose == SoldierPose.Dying && _poseTime >= FallSeconds) Vanish();
            else if (_pose == SoldierPose.Walk || _pose == SoldierPose.Attack) Enter(SoldierPose.Idle, 0.2f);
            SetPlaying(timeScale);
            React(deltaTime);
        }

        /// <summary>한 번 친다. target은 맞은 적의 자리다.</summary>
        public void Attack(Vector3 target)
        {
            LookAt(target);
            _sinceSwing = 0f;
            if (_pose != SoldierPose.Idle && _pose != SoldierPose.Attack) return;
            Enter(SoldierPose.Attack, 0.05f, restart: true);
        }

        /// <summary>적에게 맞아 잠깐 번쩍인다.</summary>
        public void Hurt()
        {
            if (BodyShown) _flash = FlashSeconds;
        }

        /// <summary>그 자리에서 쓰러지기 시작한다. 조금 뒤 몸이 사라진다.</summary>
        public void Fall()
        {
            if (_pose == SoldierPose.Dying || _pose == SoldierPose.Gone) return;
            _flash = FlashSeconds;
            _arrive = -1f;
            _model.localScale = _modelScale;
            SetBody(true);
            Enter(SoldierPose.Dying, 0.05f, restart: true);
        }

        /// <summary>이 광선이 병사의 몸(발에서 머리까지 세운 기둥)을 tapRadius + extra 안으로 지나는지. 사라진 병사는 누를 수 없다.</summary>
        public bool HitTest(Ray ray, float extra = 0f)
        {
            if (!BodyShown) return false;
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

        void Enter(SoldierPose pose, float fade, bool restart = false)
        {
            if (_pose == pose && !restart) return;
            _pose = pose;
            _poseTime = 0f;
            int state = pose == SoldierPose.Walk ? MoveState : pose == SoldierPose.Attack ? AttackState : pose == SoldierPose.Dying ? DeathState : IdleState;
            AnimatorCullingMode culling = _animator.cullingMode;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // 화면 밖이어도 자세를 바로 잡는다
            if (fade <= 0f) _animator.Play(state, 0, 0f);
            else _animator.CrossFadeInFixedTime(state, fade, 0, 0f);
            _animator.Update(0f);
            _animator.cullingMode = culling;
        }

        void Vanish()
        {
            _pose = SoldierPose.Gone;
            _poseTime = 0f;
            _model.localScale = _modelScale;
            SetBody(false);
        }

        void SetBody(bool shown)
        {
            if (_model.gameObject.activeSelf != shown) _model.gameObject.SetActive(shown);
        }

        // 자리 0은 길 가운데, 1과 2는 양옆으로 비켜 서서 셋이 세모꼴로 길을 막는다.
        Vector3 SideOf(Soldier soldier)
        {
            if (soldier.Slot == 0 || _path == null) return Vector3.zero;
            Vector3 forward = RoadShape.DirectionAt(_path, soldier.Destination);
            return new Vector3(-forward.z, 0f, forward.x) * (soldier.Slot == 1 ? SideStep : -SideStep);
        }

        // 다른 병사가 붙잡은 적을 도울 때 그 적 쪽으로 반 걸음 다가간다.
        Vector3 HelpStep(Soldier soldier, Vector3? target, bool helping)
        {
            if (!helping || !target.HasValue) return Vector3.zero;
            Vector3 stand = Ground(soldier.Position) + _side;
            Vector3 to = target.Value - stand;
            to.y = 0f;
            float reach = Mathf.Min(HelpReach, to.magnitude - HelpGap);
            return reach > 0f ? to.normalized * reach : Vector3.zero;
        }

        void Place(Soldier soldier) => transform.position = Ground(soldier.Position) + _side + _help;

        static Vector3 Ground(Vec2 p) => new Vector3(p.X, 0f, p.Y);

        void LookAt(Vector3 target)
        {
            _lookAt = target;
            _hasLook = true;
        }

        // 걸을 때는 가는 쪽, 칠 때는 마지막으로 친 적 쪽, 그 밖에는 적이 오는 쪽(길 시작)을 본다.
        Vector3 Facing(Soldier soldier)
        {
            if (_path == null) return Vector3.back;
            if (soldier.State == SoldierState.Walking)
            {
                Vector3 to = Ground(_path.PointAt(soldier.Destination)) - Ground(soldier.Position);
                to.y = 0f;
                if (to.sqrMagnitude > 1e-4f) return to.normalized;
            }
            else if (_hasLook)
            {
                Vector3 to = _lookAt - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 1e-4f) return to.normalized;
            }
            return -RoadShape.DirectionAt(_path, soldier.PathDistance);
        }

        void Turn(Soldier soldier, float deltaTime)
        {
            _facing = Quaternion.RotateTowards(_facing, Quaternion.LookRotation(Facing(soldier)), TurnSpeed * deltaTime);
            transform.rotation = _facing;
        }

        // 번쩍임, 튀어 나오기, 쓰러진 뒤 작아지기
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
            if (_pose == SoldierPose.Dying && _poseTime > FallSeconds - FadeSeconds)
                _model.localScale = _modelScale * Mathf.Clamp01((FallSeconds - _poseTime) / FadeSeconds);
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
