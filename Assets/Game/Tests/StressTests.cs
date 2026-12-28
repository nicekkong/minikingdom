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
        public void Meter_counts_only_the_work_of_the_main_thread()
        {
            var meter = new FpsMeter();
            // Unity의 cpuMainThreadFrameTime에는 기다린 시간이 들어 있지 않다.
            meter.Add(new FrameTiming { cpuFrameTime = 16.7, cpuMainThreadFrameTime = 9.0, cpuMainThreadPresentWaitTime = 7.7, cpuRenderThreadFrameTime = 5.0, gpuFrameTime = 11.0 });
            Assert.That(meter.MainMilliseconds, Is.EqualTo(9f).Within(0.001f));
            Assert.That(meter.RenderMilliseconds, Is.EqualTo(5f).Within(0.001f));
            Assert.That(meter.GpuMilliseconds, Is.EqualTo(11f).Within(0.001f));
        }

        // 실제 빌드가 시작되지 않게 검사만 부른다.
        [Test]
        public void Build_refuses_an_app_id_left_by_a_broken_stress_build()
        {
            var check = System.Type.GetType("MiniKingdom.EditorTools.BuildAndroid, Assembly-CSharp-Editor", true)
                .GetMethod("RefuseLeftover", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.That(check, Is.Not.Null);
            Assert.DoesNotThrow(() => check.Invoke(null, new object[] { "com.example.minikingdom.dev" }));
            var error = Assert.Throws<System.Reflection.TargetInvocationException>(() => check.Invoke(null, new object[] { "com.example.minikingdom.dev.stress" }));
            Assert.That(error.InnerException, Is.TypeOf<BuildFailedException>());
        }

        // 게임 APK의 이름은 버전을 따라간다.
        [Test]
        public void Game_apk_is_named_after_the_version()
        {
            var name = System.Type.GetType("MiniKingdom.EditorTools.BuildAndroid, Assembly-CSharp-Editor", true)
                .GetMethod("GamePath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.That(name, Is.Not.Null);
            Assert.That(name.Invoke(null, new object[] { "0.2" }), Is.EqualTo("Builds/minikingdom-v0.2.apk"));
            Assert.That(name.Invoke(null, new object[] { "1.0" }), Is.EqualTo("Builds/minikingdom-v1.0.apk"));
        }

        [Test]
        public void Stress_battle_is_the_river_boss_wave_with_every_tower_kind()
        {
            var stress = new StressBattle();
            var battle = new Battle(stress.Config);
            stress.Prepare(battle);
            Assert.That(stress.Config.Map.Id, Is.EqualTo(RiverBridge.Id));
            Assert.That(stress.Enemies, Is.GreaterThanOrEqualTo(85));
            Assert.That(battle.Towers.Count, Is.EqualTo(25));
            TowerKind[] kinds = TowerCatalog.Kinds.ToArray();
            Assert.That(battle.Towers.Count(t => t.Kind == TowerKind.Barracks), Is.EqualTo(TowerCatalog.MaxBarracks));
            Assert.That(battle.Towers.Select(t => t.Kind).Distinct(), Is.EquivalentTo(kinds));
            Assert.That(battle.Towers.Count(t => TowerCatalog.Style(t.Kind, t.Tier) == AttackStyle.Beam), Is.EqualTo(4));
            Assert.That(battle.Towers.Count(t => t.Kind == TowerKind.Frost), Is.EqualTo(4));
            foreach (TowerKind kind in kinds)
                Assert.That(battle.Towers.Any(t => t.Kind == kind && (t.Tier == Tier.FinalA || t.Tier == Tier.FinalB)), Is.True, $"{kind} 끝 단계");
            Assert.That(battle.Enemies.Count(e => e.Def.Kind == EnemyKind.King), Is.EqualTo(1));
            // 체력만 늘리고 갑옷, 저항, 되살리기, 부르기는 게임 그대로여야 같은 일을 시킨다.
            foreach (EnemyDef game in EnemyCatalog.All.Values)
            {
                EnemyDef def = stress.Config.Enemies[game.Kind];
                Assert.That((def.Armor, def.ControlResist, def.ReviveEvery, def.ReviveCount, def.SummonCount),
                    Is.EqualTo((game.Armor, game.ControlResist, game.ReviveEvery, game.ReviveCount, game.SummonCount)), game.Kind.ToString());
            }
        }

        [Test]
        public void Stress_battle_stays_full_and_busy()
        {
            var stress = new StressBattle();
            var battle = new Battle(stress.Config);
            stress.Prepare(battle);

            int fewest = int.MaxValue, mostKings = 0, withKing = 0;
            var events = new List<BattleEvent>();
            const int seconds = 180;
            float burning = 0f, walked = 0f, enemies = 0f;
            for (int i = 0; i < seconds * 60; i++)
            {
                stress.Feed(battle, BattleClock.Step, 1);
                battle.Tick(BattleClock.Step);
                fewest = Mathf.Min(fewest, battle.Enemies.Count);
                enemies += battle.Enemies.Count;
                int kings = battle.Enemies.Count(e => e.Def.Kind == EnemyKind.King);
                mostKings = Mathf.Max(mostKings, kings);
                if (kings > 0) withKing++;
                burning += battle.Fires.Count;
                walked += battle.Enemies.Average(e => e.Distance);
            }
            battle.DrainEvents(events);
            int Count(BattleEventType type) => events.Count(e => e.Type == type);
            int died = Count(BattleEventType.EnemyDied), leaked = Count(BattleEventType.EnemyLeaked);
            TestContext.WriteLine($"{seconds}초: 가장 적을 때 {fewest}, 적 평균 {enemies / seconds / 60f:0.00}, 처치 {died}, 통과 {leaked}, 발사 {Count(BattleEventType.TowerFired)}, 파동 {Count(BattleEventType.FrostPulse)}, 왕의 부름 {Count(BattleEventType.KingSummoned)}, 불 평균 {burning / seconds / 60f:0.0}, 평균 거리 {walked / seconds / 60f:0.0}/{RiverBridge.Map.Path.Length:0.0}");
            Assert.That(fewest, Is.GreaterThanOrEqualTo(StressBattle.FewestAllowed));
            Assert.That(StressBattle.FewestAllowed, Is.GreaterThanOrEqualTo(85));
            Assert.That(mostKings, Is.EqualTo(1));
            Assert.That(withKing, Is.GreaterThanOrEqualTo(seconds * 60 * 99 / 100));
            Assert.That(died, Is.GreaterThan(seconds));
            Assert.That(leaked, Is.LessThan(seconds));
            Assert.That(burning, Is.GreaterThan(0f));
            Assert.That(Count(BattleEventType.FrostPulse), Is.GreaterThan(0));
            Assert.That(battle.State, Is.EqualTo(BattleState.Fighting));
        }

        // 가장 붐비는 판에서 훈련소 3채의 병사 9명이 쓰러지지 않고 계속 싸운다.
        [Test]
        public void Stress_battle_fields_nine_soldiers()
        {
            var stress = new StressBattle();
            var battle = new Battle(stress.Config);
            stress.Prepare(battle);
            Assert.That(battle.Soldiers.Count, Is.EqualTo(TowerCatalog.MaxBarracks * SoldierCatalog.Count));

            var fought = battle.Soldiers.ToDictionary(s => s.Id, s => 0);
            int fewest = int.MaxValue;
            const int ticks = 180 * 60;
            for (int i = 0; i < ticks; i++)
            {
                stress.Feed(battle, BattleClock.Step, 1);
                battle.Tick(BattleClock.Step);
                fewest = Mathf.Min(fewest, battle.Enemies.Count);
                foreach (Soldier s in battle.Soldiers)
                {
                    Assert.That(s.State, Is.Not.EqualTo(SoldierState.Dead), "병사가 쓰러지면 재는 동안 무게가 달라진다");
                    if (s.TargetId != 0) fought[s.Id]++;
                }
            }
            float average = fought.Values.Sum() / (float)ticks;
            TestContext.WriteLine($"병사가 싸운 시간 비율: {string.Join(", ", fought.Values.Select(v => (v / (float)ticks).ToString("0.00")))}, 평균 {average:0.0}명, 가장 적을 때 적 {fewest}");
            Assert.That(fought.Values.Min(), Is.GreaterThan(ticks / 4), "병사마다 시간의 4분의 1 넘게 싸운다");
            Assert.That(average, Is.GreaterThan(4.5f), "아홉 명 가운데 절반 넘게 늘 싸운다");
            Assert.That(fewest, Is.GreaterThanOrEqualTo(StressBattle.FewestAllowed));
        }

        // 부하 시험의 모든 재는 구간에 영웅의 특수 공격이 들어가야 한다.
        [Test]
        public void Stress_battle_uses_hero_specials()
        {
            var stress = new StressBattle();
            var battle = new Battle(stress.Config);
            stress.Prepare(battle);
            Assert.That(battle.Hero, Is.Not.Null, "부하 판에 영웅이 있다");

            float cooldown = battle.Hero.Stats.SpecialCooldown;
            const int seconds = 180;
            int casts = 0, impacts = 0, fewestCaught = int.MaxValue;
            float since = 0f, longest = 0f;
            var events = new List<BattleEvent>();
            for (int i = 0; i < seconds * 60; i++)
            {
                stress.Feed(battle, BattleClock.Step, 1);
                battle.Tick(BattleClock.Step);
                since += BattleClock.Step;
                events.Clear();
                battle.DrainEvents(events);
                foreach (BattleEvent e in events)
                {
                    if (e.Type == BattleEventType.HeroSpecial)
                    {
                        casts++;
                        longest = Mathf.Max(longest, since);
                        since = 0f;
                    }
                    else if (e.Type == BattleEventType.MeteorImpact)
                    {
                        impacts++;
                        fewestCaught = Mathf.Min(fewestCaught, battle.Enemies.Count(x => x.Alive && Vec2.Distance(e.Position, stress.Config.Map.Path.PointAt(x.Distance)) <= e.Amount));
                    }
                }
                Assert.That(battle.Hero.State, Is.Not.EqualTo(HeroState.Dead), "영웅이 쓰러지면 특수 공격이 끊긴다");
            }
            longest = Mathf.Max(longest, since);
            TestContext.WriteLine($"{seconds}초: 특수 공격 {casts}번, 낙하 {impacts}번, 가장 긴 간격 {longest:0.00}초, 낙하에 든 적 최소 {fewestCaught}");
            Assert.That(longest, Is.LessThanOrEqualTo(cooldown + 0.1f), "쿨타임마다 터진다");
            Assert.That(casts, Is.GreaterThanOrEqualTo((int)(seconds / cooldown) - 1));
            Assert.That(impacts, Is.GreaterThanOrEqualTo(casts - 1));
            Assert.That(fewestCaught, Is.GreaterThanOrEqualTo(5), "붐비는 곳에 떨어진다");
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
