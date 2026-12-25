using TMPro;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>일시정지 화면.</summary>
    public class PausePanel : UiScreen
    {
        [SerializeField] BattleRunner _runner;
        [SerializeField] TMP_Text _map;
        [SerializeField] TMP_Text _progress;
        [SerializeField] UiButton _resume;
        [SerializeField] UiButton _restart;
        [SerializeField] UiButton _settings;
        [SerializeField] UiButton _home;

        public UiButton Resume => _resume;
        public UiButton Restart => _restart;
        public UiButton Settings => _settings;
        public UiButton Home => _home;

        protected override void Opened()
        {
            _map.text = Strings.MapName(_runner.Map.Id);
            _progress.text = Strings.Wave(Mathf.Max(1, _runner.Battle.WavesStarted), _runner.WaveCount);
        }
    }
}
