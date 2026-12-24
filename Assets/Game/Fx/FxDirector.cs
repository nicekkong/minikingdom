using System.Collections.Generic;
using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 전투에서 일어난 일을 보고 먼지, 파편, 숫자, 흔들림, 소리, 진동으로 바꾼다. 규칙은 하나도 바꾸지 않는다.
    /// 전투 효과는 배속을 따르고, 멈추면 함께 멈춘다.
    /// </summary>
    public class FxDirector : MonoBehaviour
    {
        const float ChestHeight = 0.42f;
        const float LeakSoundGap = 0.3f;
        const float BuzzGap = 0.5f;
        const float CrashShakeSeconds = 0.15f;
        const float CrashShakeGap = 0.45f;

        enum CueKind { Landed, Assembled }

        struct Cue
        {
            public CueKind Kind;
            public float Wait;
            public Vector3 At;
            public bool Grand; // 마지막 단계로 올렸다
        }

        [SerializeField] BattleRunner _runner;
        [SerializeField] BattleViews _views;
        [SerializeField] BattleCamera _camera;
        [SerializeField] SoundDirector _sound;
        [SerializeField] RewardPopups _rewards;
        [SerializeField] WaveSign _sign;
        [SerializeField] LeakFlash _flash;
        [Header("입자")]
        [SerializeField] ParticleSystem _dust;
        [SerializeField] ParticleSystem _rings;
        [SerializeField] ParticleSystem _debris;
        [SerializeField] ParticleSystem _shards;
        [SerializeField] ParticleSystem _sparks;

        static readonly Color32 Earth = new Color32(250, 230, 188, 250);
        static readonly Color32 Soil = new Color32(150, 106, 66, 235);
        static readonly Color32 RingTint = new Color32(255, 240, 205, 190);
        static readonly Color32 GoldRing = new Color32(255, 214, 96, 230);
        static readonly Color32 Spark = new Color32(255, 222, 130, 255);
        static readonly Color32[] Sparks = { Spark };
        static readonly Color32 HitSpark = new Color32(255, 138, 28, 255); // 맞은 적의 흰 번쩍임과 구별되는 짙은 주황
        static readonly Color32[] HitSparks = { HitSpark };
        static readonly Color32[] Embers = { new Color32(255, 150, 50, 255), new Color32(255, 206, 90, 255) };
        static readonly Color32[] Rubble = { new Color32(138, 138, 146, 255), new Color32(110, 108, 118, 255), new Color32(150, 104, 62, 255), new Color32(176, 170, 164, 255) };
        static readonly Color32[] Parts = { new Color32(176, 116, 62, 255), new Color32(156, 156, 166, 255), new Color32(206, 148, 84, 255), new Color32(196, 196, 204, 255) };
        static readonly Color32[] Golds = { new Color32(255, 206, 60, 255), new Color32(255, 232, 130, 255), new Color32(246, 168, 34, 255) };

        readonly List<Cue> _cues = new List<Cue>(32);
        ParticleSystem[] _systems;
        Battle _battle;
        bool _connected;
        bool _arrowLanded; // 바로 앞 알림이 화살 명중이었다
        float _sinceLeakSound, _sinceBuzz, _sinceCrash;
        float _particleSpeed = 1f;

        /// <summary>보이는 입자의 수.</summary>
        public int ParticleCount
        {
            get
            {
                int count = 0;
                foreach (ParticleSystem system in Systems) count += system.particleCount;
                return count;
            }
        }

        ParticleSystem[] Systems => _systems ?? (_systems = new[] { _dust, _rings, _debris, _shards, _sparks });

        void OnEnable() => Connect();

        void OnDisable() => Disconnect();

        public void Connect()
        {
            if (_connected) return;
            _runner.OnBattleEvent += Handle;
            _connected = true;
        }

        public void Disconnect()
        {
            if (!_connected) return;
            _runner.OnBattleEvent -= Handle;
            _connected = false;
        }

        void LateUpdate() => Refresh(Time.deltaTime);

        /// <summary>deltaTime은 배속을 곱하지 않은 실제 시간이다.</summary>
        public void Refresh(float deltaTime)
        {
            FollowRestart();
            float timeScale = _runner.TimeScale, elapsed = deltaTime * timeScale;
            _sinceLeakSound += deltaTime;
            _sinceBuzz += deltaTime;
            _sinceCrash += deltaTime;
            for (int i = _cues.Count - 1; i >= 0; i--)
            {
                Cue cue = _cues[i];
                cue.Wait -= elapsed;
                _cues[i] = cue;
                if (cue.Wait > 0f) continue;
                _cues.RemoveAt(i);
                Fire(cue);
            }
            StepParticles(timeScale, elapsed);
            _rewards.Refresh(elapsed);
            // 팻말과 번쩍임은 읽고 느낄 시간이 필요하므로 배속을 따르지 않는다.
            if (_runner.Paused) return;
            _sign.Refresh(deltaTime);
            _flash.Refresh(deltaTime);
        }

        void StepParticles(float timeScale, float elapsed)
        {
            if (!Application.isPlaying)
            {
                // 편집 모드에서는 입자가 스스로 움직이지 않는다.
                foreach (ParticleSystem system in Systems) system.Simulate(elapsed, false, false, false);
                return;
            }
            if (_particleSpeed == timeScale) return;
            _particleSpeed = timeScale;
            foreach (ParticleSystem system in Systems)
            {
                ParticleSystem.MainModule main = system.main;
                main.simulationSpeed = timeScale;
            }
        }

        // 다시 시작하면 지난 전투의 흔적을 바로 지운다.
        void FollowRestart()
        {
            if (_battle == _runner.Battle) return;
            _battle = _runner.Battle;
            _cues.Clear();
            foreach (ParticleSystem system in Systems) system.Clear();
            _rewards.Clear();
            _sign.Hide();
            _flash.Hide();
            _camera.StopShake();
            _arrowLanded = false;
            _sinceLeakSound = _sinceBuzz = _sinceCrash = float.MaxValue;
        }

        // ---- 전투 알림 ----

        void Handle(BattleEvent e)
        {
            FollowRestart();
            var at = new Vector3(e.Position.X, 0f, e.Position.Y);
            bool arrowLanded = _arrowLanded;
            _arrowLanded = false;
            switch (e.Type)
            {
                case BattleEventType.TowerPlaced:
                    _cues.Add(new Cue { Kind = CueKind.Landed, Wait = TowerView.FallSeconds, At = at });
                    break;
                case BattleEventType.TowerUpgraded:
                    var tier = (Tier)(int)e.Amount;
                    _cues.Add(new Cue { Kind = CueKind.Assembled, Wait = TowerView.AssembleSeconds, At = at, Grand = tier == Tier.FinalA || tier == Tier.FinalB });
                    GatherParts(at);
                    _sound.Play(Sfx.Upgrade, at);
                    break;
                case BattleEventType.TowerSold:
                    DustRing(at, 8, 0.55f, 1.0f, Earth);
                    Burst(_shards, at + Vector3.up * 0.5f, 6, 1.1f, 2.6f, 0.09f, 0.5f, Golds);
                    _rewards.Show((int)e.Amount, at + Vector3.up * 1.0f);
                    _sound.Play(Sfx.Sell, at);
                    break;
                case BattleEventType.TowerFired:
                    _sound.Play(_views.TryGetTower(e.Id, out TowerView tower) && TowerCatalog.Style(tower.Kind, tower.Tier) == AttackStyle.Boulder ? Sfx.CatapultFire : Sfx.ArrowFire, at);
                    break;
                case BattleEventType.ProjectileImpact:
                    if (e.Amount <= 0f) _arrowLanded = true; // 맞은 적은 바로 다음 알림에 온다
                    else Crash(at, e.Amount);
                    break;
                case BattleEventType.EnemyHit:
                    if (arrowLanded) Pierce(_views.TryGetEnemy(e.Id, out EnemyView hit) ? hit.transform.position : at);
                    break;
                case BattleEventType.FireStarted:
                    Burst(_sparks, at + Vector3.up * 0.1f, 8, e.Amount * 0.8f, 2.2f, 0.34f, 0.5f, Embers);
                    _sound.Play(Sfx.FireBurn, at);
                    break;
                case BattleEventType.EnemyDied:
                    _rewards.Show((int)e.Amount, at + Vector3.up * 1.15f); // 체력 막대보다 위
                    _sound.Play(Sfx.EnemyDie, at);
                    break;
                case BattleEventType.EnemyLeaked:
                    Leak(at);
                    break;
                case BattleEventType.WaveStarted:
                    _sign.ShowWave(e.Id, _runner.WaveCount);
                    _sound.Play(Sfx.WaveStart);
                    break;
                case BattleEventType.WaveCleared:
                    if (e.Id >= _runner.WaveCount) break; // 마지막이면 곧바로 승리 알림이 온다
                    _sign.ShowCleared((int)e.Amount);
                    _sound.Play(Sfx.WaveClear);
                    break;
                case BattleEventType.Won:
                    _sound.Play(Sfx.Win);
                    break;
                case BattleEventType.Lost:
                    _sign.Hide();
                    _sound.Play(Sfx.Lose);
                    break;
            }
        }

        void Fire(Cue cue)
        {
            if (cue.Kind == CueKind.Landed)
            {
                DustRing(cue.At, 16, 0.58f, 1.7f, Earth);
                Ring(cue.At, 2.3f, 0.30f, RingTint);
                _sound.Play(Sfx.Place, cue.At);
            }
            else
            {
                Burst(_shards, cue.At + Vector3.up * 0.85f, cue.Grand ? 24 : 14, cue.Grand ? 2.9f : 2.4f, cue.Grand ? 3.6f : 2.8f, 0.14f, 0.65f, Golds);
                Burst(_sparks, InFront(cue.At + Vector3.up * 0.9f, 1.4f), cue.Grand ? 9 : 6, 1.9f, 1.4f, 0.62f, 0.42f, Sparks);
                Ring(cue.At, cue.Grand ? 2.9f : 2.2f, 0.34f, GoldRing);
                DustRing(cue.At, 8, 0.58f, 1.2f, Earth);
            }
            Haptics.Tick();
        }

        // 돌이 떨어졌다. 적과 체력 막대를 가리지 않게 먼지는 낮고 짧게 퍼진다.
        void Crash(Vector3 at, float splash)
        {
            DustRing(at, 10, 0.16f, splash * 2.4f, Soil);
            Ring(at, splash * 2f, 0.26f, RingTint);
            Burst(_debris, at + Vector3.up * 0.08f, 10, splash * 2.1f, 4.2f, 0.17f, 0.6f, Rubble);
            // 투석기가 여럿이어도 화면이 계속 떨리지 않게, 흔들림 사이에 쉬는 틈을 둔다.
            if (_sinceCrash >= CrashShakeGap)
            {
                _camera.Shake(0.08f, CrashShakeSeconds);
                _sinceCrash = 0f;
            }
            _sound.Play(Sfx.BoulderHit, at);
        }

        void Pierce(Vector3 enemy)
        {
            Vector3 at = InFront(enemy + Vector3.up * ChestHeight, 0.8f);
            Emit(_sparks, at, Vector3.zero, 1.5f, 0.14f, HitSpark);
            Burst(_sparks, at, 5, 3.2f, 1.2f, 0.42f, 0.22f, HitSparks);
            _sound.Play(Sfx.ArrowHit, at);
        }

        void Leak(Vector3 at)
        {
            bool fresh = _flash.Show();
            _camera.Shake(fresh ? 0.2f : 0.06f, fresh ? 0.4f : 0.2f);
            if (_sinceLeakSound >= LeakSoundGap && _sound.Play(Sfx.Leak, at)) _sinceLeakSound = 0f;
            if (_sinceBuzz < BuzzGap) return;
            _sinceBuzz = 0f;
            Haptics.Leak();
        }

        // ---- 입자 ----

        // 빛은 몸속에 묻히지 않게 카메라 쪽으로 조금 당긴다.
        Vector3 InFront(Vector3 at, float distance) => Vector3.MoveTowards(at, _camera.RestPosition, distance);

        static int Scaled(int count) => GameSettings.HighQuality ? count : (count + 1) / 2;

        static float Random(float low, float high) => UnityEngine.Random.Range(low, high);

        static void Emit(ParticleSystem system, Vector3 at, Vector3 velocity, float size, float seconds, Color32 color)
        {
            var particle = new ParticleSystem.EmitParams
            {
                position = at, velocity = velocity, startSize = size, startLifetime = seconds, startColor = color,
                rotation3D = new Vector3(0f, 0f, Random(0f, 360f)),
            };
            system.Emit(particle, 1);
        }

        static void Burst(ParticleSystem system, Vector3 at, int count, float spread, float up, float size, float seconds, Color32[] colors)
        {
            count = Scaled(count);
            float turn = Random(0f, 360f);
            for (int i = 0; i < count; i++)
            {
                float angle = (turn + (i + Random(-0.3f, 0.3f)) * 360f / count) * Mathf.Deg2Rad, speed = spread * Random(0.55f, 1.15f);
                var velocity = new Vector3(Mathf.Cos(angle) * speed, up * Random(0.6f, 1.1f), Mathf.Sin(angle) * speed);
                Emit(system, at + velocity * 0.03f, velocity, size * Random(0.7f, 1.3f), seconds * Random(0.75f, 1.1f), colors[i % colors.Length]);
            }
        }

        // 바닥을 따라 밖으로 밀려나는 먼지
        void DustRing(Vector3 at, int count, float radius, float speed, Color32 color)
        {
            count = Scaled(count);
            float turn = Random(0f, 360f);
            for (int i = 0; i < count; i++)
            {
                float angle = (turn + (i + Random(-0.25f, 0.25f)) * 360f / count) * Mathf.Deg2Rad;
                var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Emit(_dust, at + outward * radius + Vector3.up * Random(0.08f, 0.16f), outward * (speed * Random(0.8f, 1.2f)) + Vector3.up * Random(0.15f, 0.4f), Random(0.36f, 0.54f), Random(0.34f, 0.52f), color);
            }
        }

        // 바닥에 퍼지는 둥근 물결. 크기는 다 퍼졌을 때의 지름이다.
        void Ring(Vector3 at, float size, float seconds, Color32 color) => Emit(_rings, at + Vector3.up * 0.06f, Vector3.zero, size, seconds, color);

        // 나무와 돌 조각이 사방에서 타워로 모여든다.
        void GatherParts(Vector3 at)
        {
            int count = Scaled(12);
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Random(-0.3f, 0.3f)) * 2f * Mathf.PI / count;
                Vector3 goal = at + Vector3.up * Random(0.2f, 1.0f), from = goal + new Vector3(Mathf.Cos(angle) * 1.1f, Random(0.7f, 1.5f), Mathf.Sin(angle) * 1.1f);
                const float seconds = TowerView.AssembleSeconds;
                Vector3 velocity = (goal - from) / seconds;
                velocity.y -= 0.5f * _debris.main.gravityModifier.constant * Physics.gravity.y * seconds; // 떨어지는 만큼 미리 올린다
                Emit(_debris, from, velocity, Random(0.15f, 0.24f), seconds, Parts[i % Parts.Length]);
            }
        }
    }
}
