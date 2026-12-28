#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MiniKingdom.Game.PlayTests
{
    /// <summary>부하 시험을 짧게 처음부터 끝까지 돌린다.</summary>
    public class StressPlayTests : TouchPlayTests
    {
        // 부하 시험은 저장 이름을 바꿔 둔다. 다음 테스트를 위해 재생 테스트의 이름으로 되돌린다.
        [TearDown]
        public void RestoreSaveKeys() => SaveSlot.UseKeys("test.play.");

        [UnityTest, Timeout(60000)]
        public IEnumerator Stress_run_never_touches_the_players_save()
        {
            SaveSlot.Save(new BattleSave { MapId = MeadowVillage.Id, WavesCleared = 1, Gold = 7, Lives = 20 });
            new GameObject("Stress").AddComponent<StressMode>();
            yield return null;
            yield return null;
            Assert.That(SaveSlot.Has, Is.False, "부하 시험은 자기 이름의 저장만 본다");
            SaveSlot.UseKeys("test.play.");
            Assert.That(SaveSlot.TryLoad(out BattleSave kept), Is.True, "게임의 저장이 남아 있다");
            Assert.That(kept.Gold, Is.EqualTo(7));
            SaveSlot.Clear();
        }

        [UnityTest]
        public IEnumerator Game_asks_for_sixty_frames_in_both_qualities()
        {
            foreach (bool high in new[] { false, true })
            {
                GameSettings.HighQuality = high;
                yield return null;
                Assert.That((Application.targetFrameRate, QualitySettings.vSyncCount), Is.EqualTo((60, 0)));
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Stress_run_measures_every_setup_and_leaves_a_table()
        {
            var stress = new GameObject("Stress").AddComponent<StressMode>();
            stress.WarmUpSeconds = 0.5f;
            stress.MeasureSeconds = 1f;
            bool sawShadowless = false, sawHero = false;
            int mostSoldiers = 0, mostSwinging = 0;
            var views = Object.FindAnyObjectByType<BattleViews>();
            var progress = new[] { new HashSet<string>(), new HashSet<string>(), new HashSet<string>() };
            while (!stress.Done)
            {
                if (stress.Measuring) progress[stress.Results.Count].Add(stress.GetComponentInChildren<TMP_Text>().text);
                if (stress.Measuring && views.Hero != null && views.Hero.gameObject.activeInHierarchy && views.Hero.BodyShown) sawHero = true;
                if (stress.Measuring)
                {
                    SoldierView[] shownSoldiers = Object.FindObjectsByType<SoldierView>().Where(v => v.BodyShown).ToArray(); // 풀에서 쉬는 것은 꺼져 있어 빠진다
                    mostSoldiers = Mathf.Max(mostSoldiers, shownSoldiers.Length);
                    mostSwinging = Mathf.Max(mostSwinging, shownSoldiers.Count(v => v.Pose == SoldierPose.Attack));
                }
                if (stress.Results.Count == 2 && Object.FindObjectsByType<EnemyView>().All(e => e.GetComponentInChildren<SkinnedMeshRenderer>().shadowCastingMode == ShadowCastingMode.Off)) sawShadowless = true;
                yield return null;
            }
            Assert.That(stress.Results.Select(r => r.LogName), Is.EqualTo(new[] { "high", "low", "high_no_enemy_shadows" }));
            Assert.That(sawShadowless, Is.True);
            Assert.That(sawHero, Is.True, "재는 동안 영웅이 보인다");
            Assert.That(mostSoldiers, Is.EqualTo(TowerCatalog.MaxBarracks * SoldierCatalog.Count), "재는 동안 병사 아홉 명이 보인다");
            Assert.That(mostSwinging, Is.GreaterThan(0), "재는 동안 병사가 휘두른다");
            Assert.That(progress.Select(p => p.Count), Is.EqualTo(new[] { 1, 1, 1 }), "재는 동안 글이 바뀌지 않는다");
            foreach (StressMode.Result r in stress.Results)
            {
                Assert.That(r.Average, Is.GreaterThan(0f));
                Assert.That(r.FewestEnemies, Is.GreaterThanOrEqualTo(StressBattle.FewestAllowed));
                Assert.That(r.AverageEnemies, Is.GreaterThanOrEqualTo(StressBattle.FewestAllowed));
                Assert.That(r.FewestTowers, Is.EqualTo(StressBattle.Towers));
            }
            for (int i = 0; i < 60; i++) yield return null;
            string[] shown = stress.GetComponentsInChildren<TMP_Text>().Select(t => t.text).ToArray();
            Assert.That(shown, Does.Contain(Strings.Stress.Title).And.Contain(Strings.Stress.NoEnemyShadows).And.Contain(SystemInfo.deviceModel + " / " + SystemInfo.graphicsDeviceName + " / " + SystemInfo.graphicsDeviceType).And.Contain(Strings.Stress.Version(Application.version)));
            Assert.That(_flow.enabled, Is.False, "뒤로 가기로 표가 사라지지 않는다");
            // 좁은 화면에서는 기준 폭에 맞춰 줄어들므로, 그 폭 안에만 있으면 잘리지 않는다.
            Assert.That(stress.GetComponentInChildren<CanvasScaler>().screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
            foreach (TMP_Text text in stress.GetComponentsInChildren<TMP_Text>())
                Assert.That(Mathf.Abs(text.rectTransform.anchoredPosition.x) + text.rectTransform.sizeDelta.x * 0.5f, Is.LessThanOrEqualTo(960f), text.text);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Nothing_the_player_does_changes_the_stress_battle()
        {
            var stress = new GameObject("Stress").AddComponent<StressMode>();
            stress.WarmUpSeconds = 1f;
            stress.MeasureSeconds = 30f;
            yield return Wait(AfterGuard);
            yield return Tap(Centre("Speed"));
            Assert.That(_runner.Speed, Is.EqualTo(1));
            var at = _runner.Battle.Towers[0].Position;
            yield return Tap(Camera.main.WorldToScreenPoint(new Vector3(at.X, 0f, at.Y)));
            Assert.That(_menu.IsOpen, Is.False, "메뉴가 열리지 않으니 팔 수 없다");
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null;
                yield return null;
                Assert.That(_runner.Paused, Is.False);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
            }
            while (!stress.Measuring) yield return null;
            _runner.Paused = true; // 앱이 뒤로 갔다 온 것과 같다
            yield return null;
            yield return null;
            Assert.That((_runner.Paused, stress.Measuring), Is.EqualTo((false, false)), "저절로 이어 가며 처음부터 다시 잰다");
        }
    }
}
#endif
