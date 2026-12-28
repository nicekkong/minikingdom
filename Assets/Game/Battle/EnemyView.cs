using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>적 한 마리의 겉모습: 걷기, 영웅이나 병사와 싸우기, 맞을 때 번쩍임, 느려지면 푸른 빛, 얼면 얼음 덩어리, 땅에서 솟아오름, 쓰러짐, 성으로 사라짐.</summary>
    public class EnemyView : MonoBehaviour
    {
        /// <summary>길 가운데에서 옆으로 벗어나는 최대 거리. 겉모습에만 쓴다.</summary>
        public const float MaxSideOffset = 0.25f;
        /// <summary>죽은 뒤 쓰러져서 뼈로 흩어지기까지의 시간.</summary>
        public const float CollapseSeconds = 0.62f;
        const float LeaveSeconds = 0.35f;
        const float FlashSeconds = 0.09f;
        const float FlinchSeconds = 0.18f;
        /// <summary>되살아나거나 불려 나온 적이 땅에서 다 솟아오르기까지의 시간.</summary>
        public const float RiseSeconds = 0.45f;

        static readonly int MoveState = Animator.StringToHash("Move");
        static readonly int DeathState = Animator.StringToHash("Death");
        static readonly int IdleState = Animator.StringToHash("Idle");
        static readonly int AttackState = Animator.StringToHash("Attack");

        // Fighting: 영웅에게 막히거나, 훈련소 병사에게 붙잡히거나, 도발당해 멈춰 서서 친다.
        enum Phase { Walking, Fighting, Standing, Collapsing, Leaving }

        [SerializeField] EnemyKind _kind;
        [SerializeField] Transform _model;
        [SerializeField] Animator _animator;
        [SerializeField] SkinnedMeshRenderer _renderer;
        [SerializeField] Material _material;
        [SerializeField] Material _flashMaterial;
        [Tooltip("번개에 맞았을 때의 보랏빛 번쩍임. 흰 번쩍임이 번개 줄을 가리지 않게 한다")]
        [SerializeField] Material _arcaneFlashMaterial;
        [Tooltip("서리에 느려진 동안 입는 푸르게 빛나는 재질")]
        [SerializeField] Material _chillMaterial;
        [Tooltip("얼어 있는 동안 몸을 감싸는 얼음 덩어리")]
        [SerializeField] GameObject _ice;
        [Tooltip("걷기 동작을 1배속으로 틀 때 발이 땅을 미는 속도(월드 단위/초)")]
        [SerializeField] float _strideSpeed = 1f;
        [SerializeField] float _height = 0.75f;
        [Tooltip("체력 막대의 크기 배율. 왕은 크게 그린다.")]
        [SerializeField] float _barScale = 1f;
        [SerializeField] float _deathClipSeconds = 2f;
        [Tooltip("영웅이나 병사를 한 번 휘두르는 동작의 길이")]
        [SerializeField] float _attackSeconds = 1f;

        MapPath _path;
        Phase _phase;
        float _side;
        float _speed;
        float _phaseTime;
        float _flash;
        float _flinch;
        float _playing;
        float _rise = -1f; // 솟아오른 시간. 음수면 솟아오르고 있지 않다
        float _swing = -1f; // 휘두른 뒤 지난 시간. 음수면 휘두르고 있지 않다
        bool _chilled;
        bool _arcane;
        Material _shown;
        Vector3 _modelScale;

        public EnemyKind Kind => _kind;
        public float Height => _height;
        public float BarScale => _barScale;
        /// <summary>길 위의 계산 위치에서 겉모습이 벗어난 만큼.</summary>
        public Vector3 VisualOffset { get; private set; }
        /// <summary>쓰러지는 동작이나 성으로 들어가는 동작이 끝났다.</summary>
        public bool Finished { get; private set; }
        public bool Collapsed => Finished && _phase == Phase.Collapsing;
        /// <summary>느려져서 푸르게 빛난다.</summary>
        public bool Chilled => _chilled;
        /// <summary>얼음 덩어리에 갇혀 있다.</summary>
        public bool Frozen => _ice.activeSelf;
        /// <summary>땅에서 솟아오르는 중이다.</summary>
        public bool Rising => _rise >= 0f;
        /// <summary>영웅이나 병사 앞에 멈춰 서서 싸우고 있다(걷기 동작 대신 공격 동작).</summary>
        public bool Fighting => _phase == Phase.Fighting;

        /// <summary>번호마다 늘 같은, -1~1에 고르게 퍼진 값.</summary>
        public static float Spread(int id, int salt = 0) => Mathf.Repeat(id * 0.6180340f + salt * 0.7548777f, 1f) * 2f - 1f;

        public void Show(Enemy enemy, MapPath path)
        {
            if (_modelScale == Vector3.zero) _modelScale = _model.localScale;
            _path = path;
            _phase = Phase.Walking;
            _side = Spread(enemy.Id) * MaxSideOffset;
            _speed = enemy.Def.Speed;
            _phaseTime = _flash = _flinch = 0f;
            _playing = -1f;
            Finished = false;
            _chilled = false;
            _rise = -1f;
            _swing = -1f;
            Wear(_material);
            SetFrozen(false);
            _model.localRotation = Quaternion.identity;
            _model.localScale = _modelScale;
            _model.localPosition = Vector3.zero;
            StartWalking(0.5f + 0.5f * Spread(enemy.Id, 1));
            Walk(enemy.Distance);
        }

        // 돌려 쓰는 것이 한 프레임 동안 쓰러진 자세로 보이지 않게 걷는 자세를 바로 입힌다.
        void StartWalking(float from)
        {
            AnimatorCullingMode culling = _animator.cullingMode;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // 화면 밖이어도 뼈를 움직이게
            _animator.Play(MoveState, 0, from);
            _animator.Update(0f);
            _animator.cullingMode = culling;
        }

        /// <summary>땅속에서 솟아올라 걷기 시작한다(되살아나거나 불려 나온 적). Show 뒤에 부른다.</summary>
        public void Rise()
        {
            _rise = 0f;
            StepRise(0f);
        }

        /// <summary>살아 있는 적의 자리를 맞춘다. timeScale은 화면 배속, deltaTime은 배속을 곱한 시간.</summary>
        public void Follow(Enemy enemy, float timeScale, float deltaTime)
        {
            Walk(enemy.Distance);
            bool frozen = enemy.FrozenLeft > 0f, stunned = enemy.StunLeft > 0f;
            _chilled = enemy.SlowLeft > 0f;
            SetFrozen(frozen);
            Fight(enemy.Blocked || enemy.SoldierHolder != 0 || enemy.TauntLeft > 0f, deltaTime);
            float pace = _phase == Phase.Fighting ? timeScale : timeScale * _speed * RoadShape.VisualPace(enemy.Distance) / _strideSpeed;
            SetPlaying(stunned ? 0f : pace);
            // 얼음에 갇힌 적은 흔들리지 않는다.
            React(deltaTime, stunned && !frozen ? Mathf.Sin(enemy.StunLeft * 22f) * 7f : 0f);
            if (_rise >= 0f) StepRise(deltaTime);
        }

        // 막히거나 붙잡히거나 도발당하면 멈춰 서서 한 번 휘두르고, 그 뒤로는 칠 때마다(Swing) 휘두른다. 풀려나면 다시 걷는다.
        void Fight(bool fighting, float deltaTime)
        {
            if (fighting && _phase == Phase.Walking)
            {
                _phase = Phase.Fighting;
                Swing();
            }
            else if (!fighting && _phase == Phase.Fighting)
            {
                _phase = Phase.Walking;
                _swing = -1f;
                _animator.CrossFadeInFixedTime(MoveState, 0.12f, 0);
            }
            if (_swing < 0f) return;
            _swing += deltaTime;
            if (_swing < _attackSeconds) return;
            _swing = -1f;
            _animator.CrossFadeInFixedTime(IdleState, 0.15f, 0);
        }

        /// <summary>영웅이나 병사를 친다. 싸우는 중이 아니면 무시한다.</summary>
        public void Swing()
        {
            if (_phase != Phase.Fighting) return;
            _swing = 0f;
            _animator.CrossFadeInFixedTime(AttackState, 0.06f, 0, 0f);
        }

        // 몸이 땅 밑에서 올라오며 커진다.
        void StepRise(float deltaTime)
        {
            _rise += deltaTime;
            float t = Tween.Out(_rise / RiseSeconds);
            _model.localScale = _modelScale * Mathf.Lerp(0.35f, 1f, t);
            _model.localPosition = Vector3.down * (_height * 0.7f * (1f - t));
            if (_rise >= RiseSeconds) EndRise();
        }

        void EndRise()
        {
            if (_rise < 0f) return;
            _rise = -1f;
            _model.localScale = _modelScale;
            _model.localPosition = Vector3.zero;
        }

        void SetFrozen(bool frozen)
        {
            if (_ice.activeSelf != frozen) _ice.SetActive(frozen);
        }

        /// <summary>전투가 끝난 뒤 살아남은 적이 그 자리에 멈춰 선다.</summary>
        public void Stand(float timeScale, float deltaTime)
        {
            if (_phase != Phase.Standing)
            {
                EndRise();
                _swing = -1f;
                SetFrozen(false);
                _chilled = false;
                _phase = Phase.Standing;
                _animator.CrossFadeInFixedTime(IdleState, 0.2f, 0);
            }
            SetPlaying(timeScale);
            React(deltaTime, 0f);
        }

        /// <summary>arcane이면 번개에 맞은 것이라 보랏빛으로 번쩍인다.</summary>
        public void Hit(bool arcane = false)
        {
            _arcane = arcane;
            _flash = FlashSeconds;
            _flinch = FlinchSeconds;
        }

        /// <summary>그 자리에서 쓰러지기 시작한다.</summary>
        public void Collapse()
        {
            EndRise();
            SetFrozen(false);
            _chilled = false;
            _swing = -1f;
            _phase = Phase.Collapsing;
            _phaseTime = 0f;
            _flash = FlashSeconds; // 마지막에 맞은 빛깔 그대로 번쩍인다
            _flinch = 0f;
            _animator.CrossFadeInFixedTime(DeathState, 0.05f, 0);
        }

        /// <summary>길 끝을 지나 성문 안으로 작아지며 사라진다.</summary>
        public void Leave()
        {
            EndRise();
            SetFrozen(false);
            _chilled = false;
            _phase = Phase.Leaving;
            _phaseTime = 0f;
        }

        /// <summary>전투에서 빠진 뒤의 동작을 진행한다.</summary>
        public void Finish(float timeScale, float deltaTime)
        {
            _phaseTime += deltaTime;
            if (_phase == Phase.Collapsing)
            {
                SetPlaying(timeScale * _deathClipSeconds / CollapseSeconds);
                React(deltaTime, 0f);
                Finished = _phaseTime >= CollapseSeconds;
                return;
            }
            SetPlaying(timeScale * _speed / _strideSpeed);
            Walk(_path.Length + _speed * _phaseTime);
            React(deltaTime, 0f);
            _model.localScale = _modelScale * Mathf.Clamp01(1f - _phaseTime / LeaveSeconds);
            Finished = _phaseTime >= LeaveSeconds;
        }

        void Walk(float distance)
        {
            float shown = RoadShape.VisualDistance(distance);
            Vector3 forward = RoadShape.DirectionAt(_path, shown);
            Vector3 position = RoadShape.PointAt(_path, shown) + new Vector3(-forward.z, 0f, forward.x) * _side;
            Vec2 actual = _path.PointAt(distance);
            VisualOffset = position - new Vector3(actual.X, 0f, actual.Y);
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
        }

        // 번쩍임, 움찔, 기절 흔들림
        void React(float deltaTime, float sway)
        {
            if (_flash > 0f) _flash -= deltaTime;
            Wear(_flash > 0f ? (_arcane ? _arcaneFlashMaterial : _flashMaterial) : _chilled ? _chillMaterial : _material);
            if (_flinch <= 0f && sway == 0f && _phase <= Phase.Standing && _model.localScale == _modelScale)
            {
                _model.localRotation = Quaternion.identity;
                return;
            }
            _flinch = Mathf.Max(0f, _flinch - deltaTime);
            float bend = Mathf.Sin(_flinch / FlinchSeconds * Mathf.PI);
            _model.localRotation = Quaternion.Euler(-16f * bend, 0f, sway);
            _model.localScale = Vector3.Scale(_modelScale, new Vector3(1f + 0.10f * bend, 1f - 0.12f * bend, 1f + 0.10f * bend));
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
