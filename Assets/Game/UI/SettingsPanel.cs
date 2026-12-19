using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniKingdom.Game
{
    /// <summary>설정 화면. 바꾼 값은 바로 GameSettings에 들어가고, 닫을 때 디스크에 적는다.</summary>
    public class SettingsPanel : UiScreen
    {
        [SerializeField] UiButton _close;
        [SerializeField] Slider _music;
        [SerializeField] TMP_Text _musicText;
        [SerializeField] Slider _sfx;
        [SerializeField] TMP_Text _sfxText;
        [SerializeField] UiSwitch _haptics;
        [SerializeField] UiSwitch _quality;

        public UiButton Close => _close;

        void Awake()
        {
            _music.onValueChanged.AddListener(value =>
            {
                GameSettings.Music = value;
                ShowVolumes();
            });
            _sfx.onValueChanged.AddListener(value =>
            {
                GameSettings.Sfx = value;
                ShowVolumes();
            });
            _haptics.Toggled += on => GameSettings.Haptics = on;
            _quality.Toggled += high => GameSettings.HighQuality = high;
        }

        protected override void Opened()
        {
            _music.SetValueWithoutNotify(GameSettings.Music);
            _sfx.SetValueWithoutNotify(GameSettings.Sfx);
            _haptics.Set(GameSettings.Haptics, true);
            _quality.Set(GameSettings.HighQuality, true);
            ShowVolumes();
        }

        protected override void Closed() => GameSettings.Save();

        void ShowVolumes()
        {
            _musicText.text = Strings.Percent(GameSettings.Music);
            _sfxText.text = Strings.Percent(GameSettings.Sfx);
        }
    }
}
