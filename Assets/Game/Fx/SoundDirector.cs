using System;
using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 효과음과 음악을 낸다. 같은 효과음은 0.05초 안에 다시 내지 않고 4개까지만 겹치며, 모두 합쳐 24개를 넘지 않는다.
    /// 전투 소리는 멈추면 함께 멈추고 다시 시작하면 바로 사라진다. 화면 조작 소리는 멈춰 있어도 난다.
    /// </summary>
    public class SoundDirector : MonoBehaviour
    {
        public const float RepeatGap = 0.05f;
        public const int VoicesPerSfx = 4;
        public const int MaxVoices = 24;
        const float PanWidth = 0.7f;
        const float CrossfadeSeconds = 1.4f;
        const float DuckSpeed = 2.5f;       // 초당 변화
        const float PausedDuck = 0.45f;
        const float ThemeDuck = 0.12f;      // 승패 음악과 배경 음악은 조가 달라 거의 들리지 않게 낮춘다
        const float FireFadeSeconds = 0.3f;
        const float LongestStep = 0.1f;     // 앱이 뒤에 있던 시간은 소리의 시간으로 치지 않는다
        const float ReviveSeconds = 0.5f;

        class Voice
        {
            public AudioSource Source;
            public Sfx Sfx;
            public float Level;  // 설정을 곱하기 전의 크기
            public float Left;   // 남은 시간(초). 0이면 쉬고 있다
            public bool Busy => Left > 0f;
        }

        [SerializeField] SoundBank _bank;
        [SerializeField] BattleRunner _runner;
        [SerializeField] GameFlow _flow;
        [SerializeField] Hud _hud;
        [SerializeField] PlacementController _placement;
        [SerializeField] Camera _camera;

        Voice[] _voices;
        float[] _sinceLast;
        AudioSource _menu, _battleTrack, _fire;
        float _menuShare, _battleShare, _fireShare;
        float _duck = 1f;
        float _sinceRevive;
        bool _frozen;
        Battle _battle;

        public SoundBank Bank => _bank;

        void OnEnable()
        {
            Prepare();
            GameSettings.Changed += ApplyVolumes;
            UiButton.Clicked += OnButton;
            _hud.GoldDenied += OnDenied;
            _placement.Refused += OnDenied;
        }

        void OnDisable()
        {
            GameSettings.Changed -= ApplyVolumes;
            UiButton.Clicked -= OnButton;
            _hud.GoldDenied -= OnDenied;
            _placement.Refused -= OnDenied;
        }

        void OnButton(UiButton button)
        {
            if (!button.Dimmed) Play(Sfx.Button); // 흐린 버튼은 왜 안 되는지 알리는 쪽이 소리를 낸다
        }

        void OnDenied() => Play(Sfx.Denied);

        void LateUpdate() => Frame(Time.unscaledDeltaTime);

        internal void Frame(float realSeconds) => Step(Mathf.Min(realSeconds, LongestStep));

        /// <summary>효과음을 낸다. at이 있으면 화면에서 보이는 쪽으로 조금 치우친다. 너무 잦거나 자리가 없으면 내지 않고 false.</summary>
        public bool Play(Sfx sfx, Vector3? at = null)
        {
            Prepare();
            Follow();
            int kind = (int)sfx;
            if (GameSettings.Sfx <= 0f || _sinceLast[kind] < RepeatGap) return false;
            int same = Playing(sfx);
            if (same >= VoicesPerSfx) return false;
            Voice voice = FreeVoice(IsImportant(sfx));
            if (voice == null) return false;

            AudioClip clip = _bank.Next(sfx);
            float spread = _bank.PitchSpread(sfx), pitch = 1f + UnityEngine.Random.Range(-spread, spread);
            _sinceLast[kind] = 0f;
            voice.Sfx = sfx;
            voice.Level = _bank.Volume(sfx) / (1f + 0.25f * same); // 겹칠수록 작게 내어 한꺼번에 커지지 않게 한다
            voice.Left = clip.length / pitch;
            AudioSource source = voice.Source;
            source.clip = clip;
            source.pitch = pitch;
            source.priority = IsImportant(sfx) ? 0 : 128;
            source.panStereo = at.HasValue ? PanWidth * Mathf.Clamp(_camera.WorldToViewportPoint(at.Value).x * 2f - 1f, -1f, 1f) : 0f;
            source.volume = voice.Level * GameSettings.Sfx;
            source.Play();
            if (_frozen && !IsUi(sfx)) source.Pause();
            return true;
        }

        public static bool IsImportant(Sfx sfx) => sfx == Sfx.Leak || sfx == Sfx.WaveStart || sfx == Sfx.Win || sfx == Sfx.Lose;

        static bool IsUi(Sfx sfx) => sfx == Sfx.Button || sfx == Sfx.Denied;

        Voice FreeVoice(bool important)
        {
            Voice victim = null;
            foreach (Voice voice in _voices)
            {
                if (!voice.Busy) return voice;
                if (!IsImportant(voice.Sfx) && (victim == null || voice.Left < victim.Left)) victim = voice; // 곧 끝날 것부터 내준다
            }
            return important ? victim : null;
        }

        // ---- 상태 확인 ----

        public int Playing(Sfx sfx)
        {
            int count = 0;
            if (_voices == null) return 0;
            foreach (Voice voice in _voices) if (voice.Busy && voice.Sfx == sfx) count++;
            return count;
        }

        /// <summary>울리고 있는 전투 소리의 수(타는 소리 포함).</summary>
        public int BattleVoices
        {
            get
            {
                int count = _fireShare > 0f ? 1 : 0;
                if (_voices != null) foreach (Voice voice in _voices) if (voice.Busy && !IsUi(voice.Sfx)) count++;
                return count;
            }
        }

        internal float SfxVolume(Sfx sfx)
        {
            foreach (Voice voice in _voices) if (voice.Busy && voice.Sfx == sfx) return voice.Source.volume;
            return 0f;
        }

        internal AudioSource MenuTrack => _menu;
        internal AudioSource BattleTrack => _battleTrack;
        internal AudioSource FireTrack => _fire;

        // ---- 진행 ----

        internal void Step(float deltaTime)
        {
            Prepare();
            Follow();
            Freeze(_runner.Paused);
            for (int i = 0; i < _sinceLast.Length; i++) _sinceLast[i] += deltaTime;
            foreach (Voice voice in _voices)
            {
                if (!voice.Busy || _frozen && !IsUi(voice.Sfx)) continue;
                voice.Left -= deltaTime;
                if (!voice.Busy) voice.Source.Stop();
            }
            StepFire(deltaTime);
            StepMusic(deltaTime);
            Revive(deltaTime);
        }

        // 이어폰을 꽂거나 빼면 기기가 모든 소리를 끊는다. 울리고 있어야 할 음악과 타는 소리를 다시 튼다.
        // 파일을 여는 동안 거듭 틀지 않게 가끔만 본다.
        void Revive(float deltaTime)
        {
            _sinceRevive += deltaTime;
            if (_sinceRevive < ReviveSeconds) return;
            _sinceRevive = 0f;
            if (_menuShare > 0f && !_menu.isPlaying) _menu.Play();
            if (_battleShare > 0f && !_battleTrack.isPlaying) _battleTrack.Play();
            if (_fireShare > 0f && !_frozen && !_fire.isPlaying) _fire.Play();
        }

        /// <summary>전투가 새로 시작했으면 지난 전투의 소리를 모두 끈다.</summary>
        void Follow()
        {
            if (_battle == _runner.Battle) return;
            _battle = _runner.Battle;
            foreach (Voice voice in _voices)
            {
                if (!voice.Busy || IsUi(voice.Sfx)) continue;
                voice.Left = 0f;
                voice.Source.Stop();
            }
            _fire.Stop();
            _fireShare = 0f;
        }

        void Freeze(bool frozen)
        {
            if (_frozen == frozen) return;
            _frozen = frozen;
            foreach (Voice voice in _voices) if (voice.Busy && !IsUi(voice.Sfx)) Hold(voice.Source);
            Hold(_fire);

            void Hold(AudioSource source)
            {
                if (frozen) source.Pause();
                else source.UnPause();
            }
        }

        void StepFire(float deltaTime)
        {
            if (_frozen) return;
            int fires = _runner.Finished ? 0 : _battle.Fires.Count;
            float target = fires == 0 ? 0f : Mathf.Min(1f, 0.7f + 0.1f * fires);
            if (_fireShare == 0f && target == 0f) return;
            if (_fireShare == 0f) _fire.Play();
            _fireShare = Mathf.MoveTowards(_fireShare, target, deltaTime / FireFadeSeconds);
            _fire.volume = _fireShare * _bank.FireVolume * GameSettings.Sfx;
            if (_fireShare == 0f) _fire.Stop();
        }

        void StepMusic(float deltaTime)
        {
            // 전투가 끝나면 승패 음악이 앞에 나오고, 그 뒤로 시작 화면의 음악이 천천히 올라온다.
            bool fighting = _flow.Screen == GameScreen.Battle && !_runner.Finished;
            bool theme = Playing(Sfx.Win) + Playing(Sfx.Lose) > 0;
            _duck = Mathf.MoveTowards(_duck, theme ? ThemeDuck : _frozen ? PausedDuck : 1f, DuckSpeed * deltaTime);
            Fade(_menu, ref _menuShare, !fighting, _bank.MenuVolume, deltaTime);
            Fade(_battleTrack, ref _battleShare, fighting, _bank.BattleVolume, deltaTime);
        }

        void Fade(AudioSource track, ref float share, bool on, float level, float deltaTime)
        {
            if (share == 0f)
            {
                if (!on) return;
                track.Play();
            }
            share = Mathf.MoveTowards(share, on ? 1f : 0f, deltaTime / CrossfadeSeconds);
            track.volume = Mathf.Sqrt(share) * level * _duck * GameSettings.Music; // 제곱근이라 바뀌는 가운데가 꺼지지 않는다
            if (share == 0f) track.Stop();
        }

        // 설정은 이미 나고 있는 소리에도 바로 먹힌다. 음악은 매 프레임 다시 정한다.
        internal void ApplyVolumes()
        {
            foreach (Voice voice in _voices) if (voice.Busy) voice.Source.volume = voice.Level * GameSettings.Sfx;
            _fire.volume = _fireShare * _bank.FireVolume * GameSettings.Sfx;
        }

        internal void Prepare()
        {
            if (_voices != null) return;
            _sinceLast = new float[Enum.GetValues(typeof(Sfx)).Length];
            for (int i = 0; i < _sinceLast.Length; i++) _sinceLast[i] = RepeatGap;
            _voices = new Voice[MaxVoices];
            for (int i = 0; i < _voices.Length; i++) _voices[i] = new Voice { Source = Source(null, false) };
            _fire = Source(_bank.FireLoop, true);
            _menu = Source(_bank.MenuMusic, true);
            _battleTrack = Source(_bank.BattleMusic, true);
            _menu.priority = _battleTrack.priority = 0;
        }

        AudioSource Source(AudioClip clip, bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.hideFlags = HideFlags.DontSave;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.clip = clip;
            source.loop = loop;
            source.volume = 0f;
            return source;
        }
    }
}
