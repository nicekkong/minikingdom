using System;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>짧은 진동. 안드로이드에서만 울리고, 설정에서 끄면 울리지 않는다.</summary>
    public static class Haptics
    {
        public const int TickMilliseconds = 20;
        public const int LeakMilliseconds = 120;

        /// <summary>실제로 울리는 곳(길이 밀리초, 세기 0~1). 테스트에서 바꿔 끼운다.</summary>
        internal static Action<int, float> Motor = Vibrate;

        /// <summary>타워를 세우거나 올렸을 때.</summary>
        public static void Tick() => Buzz(TickMilliseconds, 0.5f);

        /// <summary>적이 성에 닿았을 때.</summary>
        public static void Leak() => Buzz(LeakMilliseconds, 1f);

        static void Buzz(int milliseconds, float strength)
        {
            if (GameSettings.Haptics) Motor(milliseconds, strength);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject _vibrator;
        static AndroidJavaClass _effects;
        static bool _searched, _hasStrength;

        // 최소 버전이 API 29라 VibrationEffect(26)는 늘 있다. VIBRATE 권한은 편집기의 AndroidPermissions이 넣는다.
        static void Vibrate(int milliseconds, float strength)
        {
            try
            {
                if (!_searched)
                {
                    _searched = true;
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                        _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    if (_vibrator == null || !_vibrator.Call<bool>("hasVibrator")) _vibrator = null;
                    else
                    {
                        _effects = new AndroidJavaClass("android.os.VibrationEffect");
                        _hasStrength = _vibrator.Call<bool>("hasAmplitudeControl");
                    }
                }
                if (_vibrator == null) return;
                int amplitude = _hasStrength ? Mathf.Clamp(Mathf.RoundToInt(strength * 255f), 1, 255) : -1; // -1은 기기 기본 세기
                using (var effect = _effects.CallStatic<AndroidJavaObject>("createOneShot", (long)milliseconds, amplitude))
                    _vibrator.Call("vibrate", effect);
            }
            catch (AndroidJavaException e)
            {
                _vibrator = null; // 진동이 안 되는 기기에서도 게임은 계속된다
                Debug.LogWarning("[MK] 진동을 쓸 수 없다: " + e.Message);
            }
        }
#else
        static void Vibrate(int milliseconds, float strength) { }
#endif
    }
}
