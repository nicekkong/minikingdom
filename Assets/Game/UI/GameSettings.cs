using System;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>플레이어가 고르는 설정. 바꾸면 바로 알리고 PlayerPrefs에 적는다.</summary>
    public static class GameSettings
    {
        internal const string DefaultKeys = "settings.";
        const float DefaultMusic = 0.7f, DefaultSfx = 1f;

        static string _keys = DefaultKeys;
        static bool _loaded;
        static float _music, _sfx;
        static bool _haptics, _highQuality;

        /// <summary>값이 정말로 바뀌었을 때만 온다.</summary>
        public static event Action Changed;

        /// <summary>배경 음악 크기, 0~1.</summary>
        public static float Music
        {
            get { Load(); return _music; }
            set { Load(); SetVolume(ref _music, value, "music"); }
        }

        /// <summary>효과음 크기, 0~1.</summary>
        public static float Sfx
        {
            get { Load(); return _sfx; }
            set { Load(); SetVolume(ref _sfx, value, "sfx"); }
        }

        /// <summary>진동.</summary>
        public static bool Haptics
        {
            get { Load(); return _haptics; }
            set { Load(); SetFlag(ref _haptics, value, "haptics"); }
        }

        public static bool HighQuality
        {
            get { Load(); return _highQuality; }
            set { Load(); SetFlag(ref _highQuality, value, "highQuality"); }
        }

        /// <summary>디스크에 바로 적는다. 끄는 동안 매번 적지 않도록 설정 창을 닫을 때 부른다.</summary>
        public static void Save() => PlayerPrefs.Save();

        // 6GB 폰도 시스템 몫을 빼고 5.5GB쯤으로 알려 주므로 그보다 조금 낮게 잡는다.
        internal static bool HighQualityByDefault(int memoryMegabytes) => memoryMegabytes >= 5400;

        static void SetVolume(ref float current, float value, string key)
        {
            value = Mathf.Clamp01(value);
            if (current == value) return;
            current = value;
            PlayerPrefs.SetFloat(_keys + key, value);
            Changed?.Invoke();
        }

        static void SetFlag(ref bool current, bool value, string key)
        {
            if (current == value) return;
            current = value;
            PlayerPrefs.SetInt(_keys + key, value ? 1 : 0);
            Changed?.Invoke();
        }

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _music = Mathf.Clamp01(PlayerPrefs.GetFloat(_keys + "music", DefaultMusic));
            _sfx = Mathf.Clamp01(PlayerPrefs.GetFloat(_keys + "sfx", DefaultSfx));
            _haptics = PlayerPrefs.GetInt(_keys + "haptics", 1) != 0;
            _highQuality = PlayerPrefs.GetInt(_keys + "highQuality", HighQualityByDefault(SystemInfo.systemMemorySize) ? 1 : 0) != 0;
        }

        // ---- 테스트용 ----

        /// <summary>저장된 값을 다시 읽는다.</summary>
        internal static void Reload() => _loaded = false;

        /// <summary>저장할 때 쓰는 이름을 바꾼다. 테스트가 개발자의 설정을 지우지 않게 한다.</summary>
        internal static void UseKeys(string keys)
        {
            _keys = keys;
            Reload();
        }

        internal static void DeleteAll()
        {
            foreach (string key in new[] { "music", "sfx", "haptics", "highQuality" }) PlayerPrefs.DeleteKey(_keys + key);
            Reload();
        }
    }
}
