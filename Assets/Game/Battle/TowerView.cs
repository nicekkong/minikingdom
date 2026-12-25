using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>타워 한 단계의 겉모습: 목표 쪽으로 돌기, 쏘는 동작, 서리 파동과 금광의 출렁임.</summary>
    public class TowerView : MonoBehaviour
    {
        const float TurnSpeed = 540f;      // 도/초
        const float ArcherRecoil = 0.22f;  // 초
        const float ArmSwing = 0.10f;
        const float ArmReturn = 0.75f;
        /// <summary>새로 세운 타워가 위에서 내려와 판에 닿기까지의 시간(초).</summary>
        public const float FallSeconds = 0.10f;
        /// <summary>업그레이드한 부품이 떨어져 맞물리기까지의 시간(초).</summary>
        public const float AssembleSeconds = 0.25f;
        const float PressSeconds = 0.12f;  // 닿은 뒤 눌렸다 펴지는 시간
        const float SettleSeconds = 0.16f;
        const float FallHeight = 1.5f;
        const float PartHeight = 1.1f;
        const float PulseSeconds = 0.3f;

        enum Entrance { None, Fall, Assemble }

        [SerializeField] TowerKind _kind;
        [SerializeField] Tier _tier;
        [Tooltip("목표를 향해 도는 부분. 궁수 타워는 궁수마다 하나씩이다.")]
        [SerializeField] Transform[] _aimers = new Transform[0];
        [Tooltip("투석기 팔. 궁수 타워에는 없다.")]
        [SerializeField] Transform _arm;
        [Tooltip("팔 끝에 올려 둔 돌. 쏘면 사라졌다가 팔이 돌아오면 다시 나타난다.")]
        [SerializeField] GameObject _load;
        [SerializeField] float _armSwingAngle = 95f;
        [Tooltip("투사체가 나오는 곳. aimers와 짝을 이룬다.")]
        [SerializeField] Transform[] _muzzles = new Transform[0];

        Vector3[] _restPositions;
        Vector3 _target;
        bool _hasTarget;
        bool _snap;
        int _shooter;
        float _sinceShot = float.MaxValue;
        Entrance _entrance;
        float _entranceTime;
        float _sincePulse = float.MaxValue;

        public TowerKind Kind => _kind;
        public Tier Tier => _tier;
        public int TowerId { get; private set; }
        /// <summary>마지막으로 쏜 자리.</summary>
        public Vector3 Muzzle => _muzzles[_shooter].position;

        public void Show(Tower tower)
        {
            TowerId = tower.Id;
            transform.SetPositionAndRotation(new Vector3(tower.Position.X, 0f, tower.Position.Y), Quaternion.identity);
            Rest();
        }

        /// <summary>쏘지 않고 쉬는 자세로 되돌린다.</summary>
        public void Rest()
        {
            if (_restPositions == null)
            {
                _restPositions = new Vector3[_aimers.Length];
                for (int i = 0; i < _aimers.Length; i++) _restPositions[i] = _aimers[i].localPosition;
            }
            _sinceShot = float.MaxValue;
            _sincePulse = float.MaxValue;
            _hasTarget = false;
            Enter(Entrance.None);
            // 쉴 때는 화면 앞쪽을 본다.
            for (int i = 0; i < _aimers.Length; i++) _aimers[i].localRotation = Quaternion.Euler(0f, 180f, 0f);
            Pose();
        }

        /// <summary>위에서 내려와 판에 탁 놓인다. 겉모습뿐이라 그동안에도 쏠 수 있다.</summary>
        public void FallIn() => Enter(Entrance.Fall);

        /// <summary>위쪽 부품이 떨어져 새 모습으로 맞물린다.</summary>
        public void Assemble() => Enter(Entrance.Assemble);

        void Enter(Entrance entrance)
        {
            _entrance = entrance;
            _entranceTime = 0f;
            StepEntrance(0f);
        }

        void StepEntrance(float deltaTime)
        {
            _entranceTime += deltaTime;
            Vector3 at = transform.position;
            at.y = 0f;
            float landing = _entrance == Entrance.Fall ? FallSeconds : AssembleSeconds, after = _entranceTime - landing;
            float stretch = 0f;
            if (_entrance == Entrance.None || after >= PressSeconds + SettleSeconds) _entrance = Entrance.None;
            else if (after >= PressSeconds) stretch = 0.06f * Tween.Bump((after - PressSeconds) / SettleSeconds);
            else if (after >= 0f) stretch = (_entrance == Entrance.Fall ? -0.24f : -0.13f) * Tween.Bump(after / PressSeconds);
            else if (_entrance == Entrance.Fall)
            {
                at.y = FallHeight * (1f - Tween.In(_entranceTime / landing));
                stretch = 0.12f;
            }
            else stretch = -0.22f * (1f - Tween.Out(_entranceTime / landing)); // 몸통이 낮은 데서 솟아오른다
            transform.position = at;
            transform.localScale = Tween.Stretch(stretch);
        }

        // 위쪽 부품이 아직 떠 있는 높이. 여럿이면 차례로 내려온다.
        float PartLift(int part)
        {
            if (_entrance != Entrance.Assemble) return 0f;
            float share = (_entranceTime - 0.04f * part) / (AssembleSeconds - 0.04f * (_aimers.Length - 1));
            return PartHeight * (1f - Tween.In(share));
        }

        /// <summary>방향을 이어받는다(업그레이드로 모습이 바뀔 때).</summary>
        public void FaceLike(TowerView other)
        {
            foreach (Transform aimer in _aimers) aimer.rotation = other._aimers[0].rotation;
        }

        public void AimAt(Vector3 point)
        {
            _target = point;
            _hasTarget = true;
        }

        public void ClearAim() => _hasTarget = false;

        /// <summary>한 발 쏜다. 궁수가 여럿이면 번갈아 쏜다.</summary>
        public void Fire()
        {
            _sinceShot = 0f;
            _snap = true;
            _shooter = (_shooter + 1) % _aimers.Length;
        }

        /// <summary>서리 파동을 내거나 금화를 낼 때 한 번 위로 출렁인다.</summary>
        public void Pulse() => _sincePulse = 0f;

        public void Refresh(float deltaTime)
        {
            if (_sinceShot < 10f) _sinceShot += deltaTime;
            if (_entrance != Entrance.None) StepEntrance(deltaTime);
            else if (_sincePulse <= PulseSeconds)
            {
                _sincePulse += deltaTime;
                transform.localScale = _sincePulse < PulseSeconds ? Tween.Stretch(0.07f * Tween.Bump(_sincePulse / PulseSeconds)) : Vector3.one;
            }
            if (_hasTarget)
            {
                foreach (Transform aimer in _aimers)
                {
                    Vector3 to = _target - aimer.position;
                    to.y = 0f;
                    if (to.sqrMagnitude < 1e-4f) continue;
                    Quaternion wanted = Quaternion.LookRotation(to);
                    aimer.rotation = _snap ? wanted : Quaternion.RotateTowards(aimer.rotation, wanted, TurnSpeed * deltaTime);
                }
                _snap = false;
            }
            Pose();
        }

        void Pose()
        {
            if (_arm != null)
            {
                // 빠르게 올려 쏘고 천천히 되감는다.
                float raised = _sinceShot < ArmSwing
                    ? _sinceShot / ArmSwing
                    : 1f - Mathf.SmoothStep(0f, 1f, (_sinceShot - ArmSwing - 0.12f) / ArmReturn);
                _arm.localRotation = Quaternion.Euler(_armSwingAngle * Mathf.Clamp01(raised), 0f, 0f);
                _load.SetActive(_sinceShot > ArmSwing + ArmReturn);
                float kick = Mathf.Clamp01(1f - _sinceShot / 0.3f);
                _aimers[0].localPosition = _restPositions[0] + _aimers[0].localRotation * Vector3.back * (0.06f * kick) + Vector3.up * PartLift(0);
                return;
            }
            for (int i = 0; i < _aimers.Length; i++)
            {
                float kick = i == _shooter ? Mathf.Clamp01(1f - _sinceShot / ArcherRecoil) : 0f;
                _aimers[i].localPosition = _restPositions[i] + _aimers[i].localRotation * new Vector3(0f, 0.05f * Mathf.Sin(kick * Mathf.PI), -0.10f * kick) + Vector3.up * PartLift(i);
            }
        }
    }
}
