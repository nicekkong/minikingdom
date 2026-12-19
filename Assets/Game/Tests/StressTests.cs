using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace MiniKingdom.Game.Tests
{
    /// <summary>부하 시험의 계산과 안드로이드 빌드 설정.</summary>
    public class StressTests
    {
        [Test]
        public void Meter_reports_average_low_and_worst()
        {
            var meter = new FpsMeter();
            for (int i = 0; i < 198; i++) meter.Add(0.010f);
            meter.Add(0.040f);
            meter.Add(0.060f);
            Assert.That(meter.AverageFps, Is.EqualTo(200f / 2.08f).Within(0.01f));
            Assert.That(meter.LowFps, Is.EqualTo(20f).Within(0.01f), "200프레임의 1%는 가장 느린 2개");
            Assert.That(meter.WorstMilliseconds, Is.EqualTo(60f).Within(0.01f));
            Assert.That(meter.GpuMilliseconds, Is.Null);
            meter.Clear();
            Assert.That((meter.Count, meter.AverageFps, meter.LowFps), Is.EqualTo((0, 0f, 0f)));
        }

        [Test]
        public void Stress_battle_stays_full_and_busy()
        {
            var stress = new StressBattle();
            var battle = new Battle(stress.Config);
            stress.Prepare(battle);
            Assert.That(stress.Enemies, Is.EqualTo(92));
            Assert.That(battle.Towers.Count, Is.EqualTo(25));
            foreach (TowerKind kind in new[] { TowerKind.Archer, TowerKind.Catapult })
                foreach (Tier tier in new[] { Tier.FinalA, Tier.FinalB })
                    Assert.That(battle.Towers.Any(t => t.Kind == kind && t.Tier == tier), Is.True, $"{kind} {tier}");

            int fewest = int.MaxValue;
            var events = new List<BattleEvent>();
            const int seconds = 90;
            float burning = 0f, walked = 0f;
            for (int i = 0; i < seconds * 60; i++)
            {
                stress.Feed(battle, BattleClock.Step, 1);
                battle.Tick(BattleClock.Step);
                fewest = Mathf.Min(fewest, battle.Enemies.Count);
                burning += battle.Fires.Count;
                walked += battle.Enemies.Average(e => e.Distance);
            }
            battle.DrainEvents(events);
            int Count(BattleEventType type) => events.Count(e => e.Type == type);
            int died = Count(BattleEventType.EnemyDied), leaked = Count(BattleEventType.EnemyLeaked);
            TestContext.WriteLine($"{seconds}초: 가장 적을 때 {fewest}, 처치 {died}, 통과 {leaked}, 발사 {Count(BattleEventType.TowerFired)}, 불 평균 {burning / seconds / 60f:0.0}, 평균 거리 {walked / seconds / 60f:0.0}/{MeadowVillage.Map.Path.Length:0.0}");
            Assert.That(fewest, Is.GreaterThanOrEqualTo(82));
            Assert.That(died, Is.GreaterThan(seconds));
            Assert.That(leaked, Is.LessThan(seconds / 2));
            Assert.That(burning, Is.GreaterThan(0f));
            Assert.That(battle.State, Is.EqualTo(BattleState.Fighting));
        }

        [Test]
        public void Android_player_settings_fit_the_release()
        {
            NamedBuildTarget android = NamedBuildTarget.Android;
            Assert.That(PlayerSettings.productName, Is.EqualTo(Strings.Title));
            Assert.That(PlayerSettings.GetApplicationIdentifier(android), Does.Not.Contain("stress"));
            Assert.That(PlayerSettings.GetScriptingBackend(android), Is.EqualTo(ScriptingImplementation.IL2CPP));
            Assert.That(PlayerSettings.Android.targetArchitectures, Is.EqualTo(AndroidArchitecture.ARM64));
            Assert.That(((int)PlayerSettings.Android.minSdkVersion, (int)PlayerSettings.Android.targetSdkVersion), Is.EqualTo((29, 36)));
            Assert.That(PlayerSettings.GetStaticBatchingForPlatform(BuildTarget.Android), Is.True);
            Assert.That(PlayerSettings.GetScriptingDefineSymbols(android), Does.Not.Contain("MK_STRESS"));
        }

        [Test]
        public void No_quality_level_waits_for_vsync()
        {
            int current = QualitySettings.GetQualityLevel();
            try
            {
                for (int i = 0; i < QualitySettings.count; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    Assert.That(QualitySettings.vSyncCount, Is.Zero, QualitySettings.names[i]);
                }
            }
            finally
            {
                QualitySettings.SetQualityLevel(current, false);
            }
        }
    }
}
