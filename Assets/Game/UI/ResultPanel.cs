using MiniKingdom.Core;
using TMPro;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>승패 화면.</summary>
    public class ResultPanel : UiScreen
    {
        const float RaysTurn = 10f; // 초당 각도

        [SerializeField] BattleRunner _runner;
        [Tooltip("이겼을 때만 보이는 것")]
        [SerializeField] GameObject[] _wonOnly = new GameObject[0];
        [Tooltip("졌을 때만 보이는 것")]
        [SerializeField] GameObject[] _lostOnly = new GameObject[0];
        [SerializeField] RectTransform _rays;
        [SerializeField] TMP_Text _line;
        [SerializeField] TMP_Text _waveLabel;
        [SerializeField] TMP_Text _wave;
        [SerializeField] TMP_Text _kills;
        [SerializeField] TMP_Text _lives;
        [SerializeField] UiButton _again;
        [SerializeField] UiButton _home;

        public UiButton Again => _again;
        public UiButton Home => _home;

        protected override void Opened()
        {
            Battle battle = _runner.Battle;
            bool won = battle.State == BattleState.Won;
            foreach (GameObject part in _wonOnly) part.SetActive(won);
            foreach (GameObject part in _lostOnly) part.SetActive(!won);
            if (won) _line.text = battle.Lives == _runner.StartLives ? Strings.WonPerfectly : Strings.WonLine(_runner.Map.Id);
            else _line.text = Strings.LostLine(_runner.WaveCount - battle.WavesStarted + 1);
            _waveLabel.text = won ? Strings.WavesHeld : Strings.WaveReached;
            _wave.text = Strings.Of(battle.WavesStarted, _runner.WaveCount);
            _kills.text = Strings.Number(_runner.Kills);
            _lives.text = Strings.Of(battle.Lives, _runner.StartLives);
        }

        protected override void Update()
        {
            base.Update();
            _rays.Rotate(0f, 0f, -RaysTurn * Time.unscaledDeltaTime);
        }
    }
}
