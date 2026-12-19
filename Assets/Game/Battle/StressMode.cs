#if MK_STRESS || UNITY_EDITOR // 부하 버전과 편집기 테스트에서만 쓴다. 일반 버전에는 들어가지 않는다
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 무거운 전투를 켜 둔 채 설정을 바꿔 가며 프레임을 재고, 끝나면 앱을 닫을 때까지 표를 화면에 남긴다.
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
            public float Average, Low, Worst;
            public float? Main, Render, Gpu;
            public int ThermalBefore, ThermalAfter, FewestEnemies, Frames;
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
        int _thermal, _fewest, _skip;

        public bool Done { get; private set; }
        public IReadOnlyList<Result> Results => _results;

#if MK_STRESS && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => new GameObject("Stress").AddComponent<StressMode>();
#endif

        void Start()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            _runner = FindAnyObjectByType<BattleRunner>();
            _stress = new StressBattle();
            _runner.Begin(_stress.Config);
            _stress.Prepare(_runner.Battle);
            FindAnyObjectByType<GameFlow>().StartBattle();
            _panel = new StressPanel(transform);
            foreach (string line in DeviceLines()) Log(line);
            Use(0);
        }

        void Update()
        {
            if (Done) return;
            if (_runner.Paused)
            {
                if (_measuring || _warm > 0f) Use(_index); // 앱이 뒤로 갔다 왔으면 이 설정을 처음부터 다시 잰다
                return;
            }
            float frame = Time.unscaledDeltaTime;
            _stress.Feed(_runner.Battle, Time.deltaTime, _runner.Speed);
            if (!_measuring) WarmUp(frame);
            else Measure(frame);
            if (!Done) Label(frame);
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
            _fewest = int.MaxValue;
            _meter.Clear();
            _measuring = true;
            _skip = 3; // 방금 한 준비에 걸린 시간은 재지 않는다
        }

        void Measure(float frame)
        {
            if (_skip-- > 0) return;
            _meter.Add(frame);
            _meter.AddTimings();
            _fewest = Mathf.Min(_fewest, _runner.Battle.Enemies.Count);
            if (_meter.Seconds < MeasureSeconds) return;
            Setup setup = Setups[_index];
            var result = new Result
            {
                Name = setup.Name, LogName = setup.LogName, Frames = _meter.Count, FewestEnemies = _fewest,
                Average = _meter.AverageFps, Low = _meter.LowFps, Worst = _meter.WorstMilliseconds,
                Main = _meter.MainMilliseconds, Render = _meter.RenderMilliseconds, Gpu = _meter.GpuMilliseconds,
                ThermalBefore = _thermal, ThermalAfter = ThermalStatus(),
            };
            _results.Add(result);
            Log(string.Format(CultureInfo.InvariantCulture,
                "result config={0} avg_fps={1:0.0} low1_fps={2:0.0} worst_ms={3:0.0} cpu_main_ms={4} cpu_render_ms={5} gpu_ms={6} thermal={7}->{8} enemies_min={9} towers={10} frames={11}",
                result.LogName, result.Average, result.Low, result.Worst, Number(result.Main), Number(result.Render), Number(result.Gpu),
                result.ThermalBefore, result.ThermalAfter, result.FewestEnemies, _runner.Battle.Towers.Count, result.Frames));
            if (_index + 1 < Setups.Length) Use(_index + 1);
            else Finish();
        }

        void Finish()
        {
            Done = true;
            _runner.Paused = true; // 사진을 찍는 동안 폰이 더 뜨거워지지 않게 한다
            FindAnyObjectByType<GameFlow>().enabled = false; // 뒤로 가기를 눌러도 앱을 닫을 때까지 표가 남는다
            _panel.ShowTable(DeviceLines(), _results);
            Log("done");
        }

        void Label(float frame)
        {
            _sinceLabel += frame;
            if (_sinceLabel < 0.5f) return;
            _sinceLabel = 0f;
            float left = _measuring ? MeasureSeconds - _meter.Seconds : WarmUpSeconds - _warm;
            _panel.ShowProgress(Strings.Stress.Progress(_index + 1, Setups.Length, Setups[_index].Name, _measuring, Mathf.CeilToInt(left), _runner.Battle.Enemies.Count));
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
