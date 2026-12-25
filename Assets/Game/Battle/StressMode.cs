#if MK_STRESS || UNITY_EDITOR // 부하 버전과 편집기 테스트에서만 쓴다. 일반 버전에는 들어가지 않는다
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 무거운 전투를 켜 둔 채 설정을 바꿔 가며 프레임을 재고, 끝나면 앱을 닫을 때까지 표를 화면에 남긴다.
    /// 전투가 달라지면 값을 비교할 수 없으므로 그동안 터치와 뒤로 가기는 받지 않는다.
    /// 컴퓨터에 연결했을 때를 위해 같은 내용을 기기 기록에도 적는다: adb logcat -s MK_STRESS
    /// </summary>
    [DefaultExecutionOrder(-20)] // 전투(-10)가 나아가기 전에 적을 채운다
    public class StressMode : MonoBehaviour
    {
        public const string LogTag = "MK_STRESS";

        struct Setup
        {
            public string Name, LogName;
            public bool HighQuality, EnemyShadows;
        }

        /// <summary>한 설정의 결과. 잴 수 없는 값은 null이다.</summary>
        public struct Result
        {
            public string Name, LogName;
            public float Average, Low, Worst, AverageEnemies;
            public float? Main, Render, Gpu;
            public int ThermalBefore, ThermalAfter, FewestEnemies, FewestTowers, Frames;
        }

        static readonly Setup[] Setups =
        {
            new Setup { Name = Strings.Stress.High, LogName = "high", HighQuality = true, EnemyShadows = true },
            new Setup { Name = Strings.Stress.Low, LogName = "low", HighQuality = false, EnemyShadows = true },
            new Setup { Name = Strings.Stress.NoEnemyShadows, LogName = "high_no_enemy_shadows", HighQuality = true, EnemyShadows = false },
        };

        internal float WarmUpSeconds = 5f, MeasureSeconds = 25f;

        readonly FpsMeter _meter = new FpsMeter();
        readonly List<Result> _results = new List<Result>();
        BattleRunner _runner;
        StressBattle _stress;
        StressPanel _panel;
        int _index;
        float _warm, _sinceLabel;
        bool _measuring;
        int _thermal, _fewest, _fewestTowers, _skip;
        long _enemies;

        public bool Done { get; private set; }
        internal bool Measuring => _measuring && !Done;
        public IReadOnlyList<Result> Results => _results;

        /// <summary>부하 시험이 저장할 때 쓰는 이름. 부하 APK는 앱 ID(.stress)가 달라 게임과 저장이 원래 따로지만, 에디터와 테스트는 게임과 같은 PlayerPrefs를 쓰므로 이름으로 가른다.</summary>
        const string Keys = "stress.";

        static void UseOwnKeys()
        {
            SaveSlot.UseKeys(Keys);
            GameSettings.UseKeys(Keys);
        }

#if MK_STRESS && !UNITY_EDITOR
        // 장면이 열리면 GameFlow가 바로 저장을 읽으므로 그 전에 이름을 바꾼다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void KeepApart() => UseOwnKeys();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => new GameObject("Stress").AddComponent<StressMode>();
#endif

        void Start()
        {
            UseOwnKeys(); // StartBattle이 저장을 지운다
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            _runner = FindAnyObjectByType<BattleRunner>();
            _stress = new StressBattle();
            _runner.Begin(_stress.Config);
            _stress.Prepare(_runner.Battle);
            var flow = FindAnyObjectByType<GameFlow>();
            flow.StartBattle();
            flow.enabled = false; // 뒤로 가기를 받지 않는다
            FindAnyObjectByType<EventSystem>().enabled = false; // 배속, 판매 같은 버튼과 터치를 받지 않는다
            _panel = new StressPanel(transform);
            foreach (string line in DeviceLines()) Log(line);
            Use(0);
        }

        void Update()
        {
            if (Done) return;
            if (Application.isMobilePlatform && !Application.isFocused) _runner.Paused = true;
            else if (_runner.Paused)
            {
                // 앱이 뒤로 갔다 왔으면 저절로 이어 가고, 이 설정을 처음부터 다시 잰다.
                _runner.Paused = false;
                Use(_index);
            }
            if (_runner.Paused) return;
            float frame = Time.unscaledDeltaTime;
            _stress.Feed(_runner.Battle, Time.deltaTime, _runner.Speed);
            if (!_measuring) WarmUp(frame);
            else Measure(frame);
            if (!Done && !_measuring) Label(frame);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && !Done && _runner != null && Application.isMobilePlatform) _runner.Paused = true;
        }

        void Use(int index)
        {
            _index = index;
            _warm = 0f;
            _measuring = false;
            GameSettings.HighQuality = Setups[index].HighQuality;
            ShowEnemyShadows(Setups[index].EnemyShadows);
        }

        static void ShowEnemyShadows(bool on)
        {
            foreach (EnemyView enemy in FindObjectsByType<EnemyView>(FindObjectsInactive.Include))
                foreach (SkinnedMeshRenderer part in enemy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    part.shadowCastingMode = on ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        void WarmUp(float frame)
        {
            _warm += Mathf.Min(frame, 0.1f);
            if (_warm < WarmUpSeconds) return;
            ShowEnemyShadows(Setups[_index].EnemyShadows); // 그사이 새로 만든 적도 맞춘다
            _thermal = ThermalStatus();
            _fewest = _fewestTowers = int.MaxValue;
            _enemies = 0;
            _meter.Clear();
            _measuring = true;
            _skip = 3; // 방금 한 준비에 걸린 시간은 재지 않는다
            // 글자를 새로 그리는 일이 값에 섞이지 않게, 재는 동안에는 글을 바꾸지 않는다.
            _panel.ShowProgress(Strings.Stress.Measuring(_index + 1, Setups.Length, Setups[_index].Name, Mathf.RoundToInt(MeasureSeconds)));
        }

        void Measure(float frame)
        {
            if (_skip-- > 0) return;
            _meter.Add(frame);
            _meter.AddTimings();
            int enemies = _runner.Battle.Enemies.Count;
            _enemies += enemies;
            _fewest = Mathf.Min(_fewest, enemies);
            _fewestTowers = Mathf.Min(_fewestTowers, _runner.Battle.Towers.Count);
            if (_meter.Seconds < MeasureSeconds) return;
            Setup setup = Setups[_index];
            var result = new Result
            {
                Name = setup.Name, LogName = setup.LogName, Frames = _meter.Count, FewestEnemies = _fewest, FewestTowers = _fewestTowers, AverageEnemies = (float)_enemies / _meter.Count,
                Average = _meter.AverageFps, Low = _meter.LowFps, Worst = _meter.WorstMilliseconds,
                Main = _meter.MainMilliseconds, Render = _meter.RenderMilliseconds, Gpu = _meter.GpuMilliseconds,
                ThermalBefore = _thermal, ThermalAfter = ThermalStatus(),
            };
            _results.Add(result);
            Log(string.Format(CultureInfo.InvariantCulture,
                "result config={0} avg_fps={1:0.0} low1_fps={2:0.0} worst_ms={3:0.0} cpu_main_ms={4} cpu_render_ms={5} gpu_ms={6} thermal={7}->{8} enemies_min={9} enemies_avg={10:0.0} towers_min={11} frames={12}",
                result.LogName, result.Average, result.Low, result.Worst, Number(result.Main), Number(result.Render), Number(result.Gpu),
                result.ThermalBefore, result.ThermalAfter, result.FewestEnemies, result.AverageEnemies, result.FewestTowers, result.Frames));
            if (_index + 1 < Setups.Length) Use(_index + 1);
            else Finish();
        }

        void Finish()
        {
            Done = true;
            _runner.Paused = true; // 사진을 찍는 동안 폰이 더 뜨거워지지 않게 한다
            _panel.ShowTable(DeviceLines(), _results);
            Log("done");
        }

        void Label(float frame)
        {
            _sinceLabel += frame;
            if (_sinceLabel < 0.5f) return;
            _sinceLabel = 0f;
            _panel.ShowProgress(Strings.Stress.WarmingUp(_index + 1, Setups.Length, Setups[_index].Name, Mathf.CeilToInt(WarmUpSeconds - _warm)));
        }

        internal static string Number(float? milliseconds) => milliseconds.HasValue ? milliseconds.Value.ToString("0.0", CultureInfo.InvariantCulture) : "-";

        static string[] DeviceLines() => new[]
        {
            Strings.Stress.Version(Application.version),
            $"{SystemInfo.deviceModel} / {SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceType}",
            string.Format(CultureInfo.InvariantCulture, "{0} x {1} / {2:0.#}Hz / {3}MB / {4}", Screen.width, Screen.height,
                Screen.currentResolution.refreshRateRatio.value, SystemInfo.systemMemorySize, SystemInfo.operatingSystem),
        };

#if UNITY_ANDROID && !UNITY_EDITOR
        static void Log(string line)
        {
            using (var log = new AndroidJavaClass("android.util.Log")) log.CallStatic<int>("i", LogTag, line);
        }

        // 0(정상)~6(강제 종료 직전). API 29부터 있고, 알 수 없으면 -1.
        static int ThermalStatus()
        {
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var power = activity.Call<AndroidJavaObject>("getSystemService", "power"))
                    return power.Call<int>("getCurrentThermalStatus");
            }
            catch (AndroidJavaException)
            {
                return -1;
            }
        }
#else
        static void Log(string line) => Debug.Log($"[{LogTag}] {line}");

        static int ThermalStatus() => -1;
#endif
    }
}
#endif
