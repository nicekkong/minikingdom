using MiniKingdom.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MiniKingdom.Game.Tests
{
    /// <summary>개발자가 저장해 둔 판을 건드리지 않도록 모든 편집 모드 테스트는 시험용 이름으로 저장한다.</summary>
    [SetUpFixture]
    public class TestSaveKeys
    {
        [OneTimeSetUp]
        public void Use()
        {
            SaveSlot.UseKeys("test.");
            SaveSlot.Clear();
        }

        [OneTimeTearDown]
        public void Restore()
        {
            SaveSlot.Clear();
            SaveSlot.UseKeys(SaveSlot.DefaultKeys);
        }
    }

    public class SaveSlotTests
    {
        BattleRunner _runner;
        GameFlow _flow;

        [SetUp]
        public void OpenScene()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Meadow.unity");
            _runner = Object.FindAnyObjectByType<BattleRunner>();
            _flow = Object.FindAnyObjectByType<GameFlow>();
            SaveSlot.Clear();
        }

        [TearDown]
        public void Clear() => SaveSlot.Clear();

        [OneTimeTearDown]
        public void CloseScene() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);

        // 병사 한 마리짜리 웨이브들. 타워가 닿지 않으면 성에 닿아 목숨을 1 줄이고 웨이브가 끝난다.
        void Begin(int waves, int lives)
        {
            BattleConfig meadow = MeadowVillage.CreateBattle();
            var list = new WaveDef[waves];
            for (int i = 0; i < waves; i++) list[i] = new WaveDef(new SpawnGroup(EnemyKind.Minion, 1, 1f, 0f));
            _runner.Begin(new BattleConfig(meadow.Map, list, meadow.Enemies, meadow.StartGold, lives));
        }

        void PlayWave()
        {
            Assert.That(_runner.Battle.StartNextWave(), Is.True);
            for (int i = 0; i < 2000 && _runner.Battle.State == BattleState.Fighting; i++) _runner.Step(0.1f);
            Assert.That(_runner.Battle.State, Is.Not.EqualTo(BattleState.Fighting));
        }

        [Test]
        public void Saves_on_wave_clear_and_clears_on_win_loss_and_home()
        {
            Begin(waves: 2, lives: 20);
            Assert.That(_runner.Battle.TryPlace(TowerKind.Archer, new Vec2(-3f, 1.7f), out _), Is.True);
            Assert.That(SaveSlot.Has, Is.False);
            PlayWave();
            Assert.That(SaveSlot.TryLoad(out BattleSave save), Is.True);
            Assert.That(save.MapId, Is.EqualTo(MeadowVillage.Id));
            Assert.That(save.WavesCleared, Is.EqualTo(1));
            Assert.That(save.Gold, Is.EqualTo(_runner.Battle.Gold));
            Assert.That(save.Lives, Is.EqualTo(_runner.Battle.Lives));
            Assert.That(save.Kills, Is.EqualTo(_runner.Kills));
            Assert.That(save.Towers.Count, Is.EqualTo(1));

            PlayWave();
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Won));
            Assert.That(SaveSlot.Has, Is.False, "이기면 지운다");

            Begin(waves: 3, lives: 2);
            PlayWave();
            Assert.That(SaveSlot.Has, Is.True);
            PlayWave();
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Lost));
            Assert.That(SaveSlot.Has, Is.False, "지면 지운다");

            Begin(waves: 3, lives: 20);
            PlayWave();
            _runner.Restart();
            Assert.That(SaveSlot.Has, Is.True, "앱을 켤 때의 Restart는 저장을 남긴다");
            _flow.StartBattle();
            Assert.That(SaveSlot.Has, Is.False, "새 판을 시작하면 지운다");

            Begin(waves: 3, lives: 20);
            PlayWave();
            _flow.GoHome();
            Assert.That(SaveSlot.Has, Is.False, "처음으로 나가면 지운다");

            Begin(waves: 3, lives: 20);
            PlayWave();
            _flow.PlayAgain();
            Assert.That(SaveSlot.Has, Is.False, "다시 하면 지운다");
        }

        [Test]
        public void Resume_brings_back_the_battle_and_kill_count()
        {
            Begin(waves: 3, lives: 20);
            PlayWave();
            Assert.That(SaveSlot.TryLoad(out BattleSave save), Is.True);
            save.Kills = 7;
            SaveSlot.Save(save);
            _runner.Restart();

            Assert.That(SaveSlot.TryLoad(out save), Is.True);
            Assert.That(_runner.Resume(MeadowVillage.CreateBattle(), save), Is.True);
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Intermission));
            Assert.That(_runner.Battle.WavesStarted, Is.EqualTo(1));
            Assert.That(_runner.Kills, Is.EqualTo(7));

            Battle before = _runner.Battle;
            save.Lives = 0;
            Assert.That(_runner.Resume(MeadowVillage.CreateBattle(), save), Is.False);
            Assert.That(_runner.Battle, Is.SameAs(before), "거절하면 아무것도 바뀌지 않는다");
        }

        [Test]
        public void Unusable_save_is_thrown_away()
        {
            Begin(waves: 3, lives: 20);
            PlayWave();
            Assert.That(SaveSlot.TryLoad(out BattleSave save), Is.True);
            save.MapId = "nowhere";
            SaveSlot.Save(save);
            Assert.That(SaveSlot.TryLoad(out save), Is.False);
            Assert.That(save, Is.Null);
            Assert.That(PlayerPrefs.HasKey("test.battle"), Is.False);
        }
    }
}
