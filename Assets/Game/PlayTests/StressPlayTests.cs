#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MiniKingdom.Game.PlayTests
{
    /// <summary>부하 시험을 짧게 처음부터 끝까지 돌린다.</summary>
    public class StressPlayTests : TouchPlayTests
    {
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
            bool sawShadowless = false;
            while (!stress.Done)
            {
                if (stress.Results.Count == 2 && Object.FindObjectsByType<EnemyView>().All(e => e.GetComponentInChildren<SkinnedMeshRenderer>().shadowCastingMode == ShadowCastingMode.Off)) sawShadowless = true;
                yield return null;
            }
            Assert.That(stress.Results.Select(r => r.LogName), Is.EqualTo(new[] { "high", "low", "high_no_enemy_shadows" }));
            Assert.That(sawShadowless, Is.True);
            foreach (StressMode.Result r in stress.Results)
            {
                Assert.That(r.Average, Is.GreaterThan(0f));
                Assert.That(r.FewestEnemies, Is.GreaterThanOrEqualTo(82));
            }
            for (int i = 0; i < 60; i++) yield return null;
            string[] shown = stress.GetComponentsInChildren<TMP_Text>().Select(t => t.text).ToArray();
            Assert.That(shown, Does.Contain(Strings.Stress.Title).And.Contain(Strings.Stress.NoEnemyShadows).And.Contain(SystemInfo.deviceModel + " / " + SystemInfo.graphicsDeviceName + " / " + SystemInfo.graphicsDeviceType).And.Contain(Strings.Stress.Version(Application.version)));
            Assert.That(_flow.enabled, Is.False, "뒤로 가기로 표가 사라지지 않는다");
        }
    }
}
#endif
