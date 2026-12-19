using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MiniKingdom.Game.Tests
{
    /// <summary>실제 장면에서 전투 알림이 소리, 효과, 진동으로 바뀌는지 본다.</summary>
    public class FxTests
    {
        static readonly Vec2 NearRoad = new Vec2(-3f, 2.4f);

        BattleRunner _runner;
        BattleViews _views;
        FxDirector _fx;
        SoundDirector _sound;
        RewardPopups _rewards;
        WaveSign _sign;
        LeakFlash _flash;
        readonly List<int> _buzzes = new List<int>();

        [SetUp]
        public void SetUp()
        {
            GameSettings.UseKeys("test.fx.");
            GameSettings.DeleteAll();
            _buzzes.Clear();
            Haptics.Motor = (milliseconds, _) => _buzzes.Add(milliseconds);
            EditorSceneManager.OpenScene("Assets/Scenes/Meadow.unity");
            _runner = Object.FindAnyObjectByType<BattleRunner>();
            _views = Object.FindAnyObjectByType<BattleViews>();
            _fx = Object.FindAnyObjectByType<FxDirector>();
            _sound = Object.FindAnyObjectByType<SoundDirector>();
            _rewards = Object.FindAnyObjectByType<RewardPopups>();
            _sign = Object.FindAnyObjectByType<WaveSign>(FindObjectsInactive.Include);
            _flash = Object.FindAnyObjectByType<LeakFlash>(FindObjectsInactive.Include);
            Camera.main.GetComponent<BattleCamera>().Fit(16f / 9f);
            _views.Connect();
            _fx.Connect();
        }

        [TearDown]
        public void TearDown()
        {
            _fx.Disconnect();
            _views.Disconnect();
            Haptics.Motor = (_, __) => { };
            GameSettings.DeleteAll();
            GameSettings.UseKeys(GameSettings.DefaultKeys);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        void Begin(int minions, float interval = 0.2f, float hp = 1000f, int reward = 4, int lives = 20)
        {
            var defs = new Dictionary<EnemyKind, EnemyDef> { { EnemyKind.Minion, new EnemyDef(EnemyKind.Minion, hp, 1.1f, reward, 1) } };
            var waves = new[] { new WaveDef(new SpawnGroup(EnemyKind.Minion, minions, interval, 0f)), new WaveDef(new SpawnGroup(EnemyKind.Minion, 1, 1f, 0f)) };
            _runner.Begin(new BattleConfig(MeadowVillage.Map, waves, defs, 5000, lives));
        }

        void Frame()
        {
            _runner.Step(BattleClock.Step);
            _views.Refresh(BattleClock.Step);
            _fx.Refresh(BattleClock.Step);
            _sound.Step(BattleClock.Step);
        }

        void Frames(float seconds)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds * 60f); i++) Frame();
        }

        void RunUntil(System.Func<bool> done)
        {
            for (int i = 0; i < 60 * 60; i++)
            {
                if (done()) return;
                Frame();
            }
            Assert.Fail("시간 안에 조건이 이루어지지 않았다");
        }

        // ---- 소리의 수 ----

        [Test]
        public void Same_sfx_waits_and_stacks_up_to_four()
        {
            Assert.That(_sound.Play(Sfx.WaveStart), Is.True);
            Assert.That(_sound.Play(Sfx.WaveStart), Is.False, "0.05초 안에는 다시 내지 않는다");
            Assert.That(_sound.Play(Sfx.Place), Is.True, "다른 효과음은 막지 않는다");
            int played = 1;
            for (int i = 0; i < 8; i++)
            {
                _sound.Step(0.051f);
                if (_sound.Play(Sfx.WaveStart)) played++;
            }
            Assert.That(played, Is.EqualTo(SoundDirector.VoicesPerSfx));
            Assert.That(_sound.Playing(Sfx.WaveStart), Is.EqualTo(4));
            _sound.Step(3f);
            Assert.That(_sound.Playing(Sfx.WaveStart), Is.Zero);
            Assert.That(_sound.Play(Sfx.WaveStart), Is.True);
        }

        [Test]
        public void Important_sounds_win_when_every_voice_is_busy()
        {
            Sfx[] ordinary = { Sfx.Upgrade, Sfx.Sell, Sfx.FireBurn, Sfx.WaveClear, Sfx.BoulderHit, Sfx.EnemyDie, Sfx.CatapultFire };
            for (int round = 0; round < 4; round++)
            {
                foreach (Sfx sfx in ordinary) _sound.Play(sfx);
                _sound.Step(0.0501f);
            }
            int total = System.Enum.GetValues(typeof(Sfx)).Cast<Sfx>().Sum(_sound.Playing);
            Assert.That(total, Is.EqualTo(SoundDirector.MaxVoices));
            Assert.That(_sound.Play(Sfx.Place), Is.False);
            foreach (Sfx sfx in new[] { Sfx.Leak, Sfx.WaveStart, Sfx.Win, Sfx.Lose }) Assert.That(_sound.Play(sfx), Is.True, sfx.ToString());
            Assert.That(System.Enum.GetValues(typeof(Sfx)).Cast<Sfx>().Sum(_sound.Playing), Is.EqualTo(SoundDirector.MaxVoices));
        }

        // ---- 설정 ----

        [Test]
        public void Volumes_follow_the_settings_at_once()
        {
            _sound.Play(Sfx.WaveStart);
            float full = _sound.SfxVolume(Sfx.WaveStart);
            Assert.That(full, Is.EqualTo(_sound.Bank.Volume(Sfx.WaveStart)).Within(1e-4f));
            GameSettings.Changed += Apply;
            GameSettings.Sfx = 0.5f;
            GameSettings.Changed -= Apply;
            Assert.That(_sound.SfxVolume(Sfx.WaveStart), Is.EqualTo(full * 0.5f).Within(1e-4f));
            GameSettings.Sfx = 0f;
            _sound.Step(1f);
            Assert.That(_sound.Play(Sfx.Leak), Is.False);

            _sound.Step(5f);
            Assert.That(_sound.MenuTrack.volume, Is.EqualTo(_sound.Bank.MenuVolume * GameSettings.Music).Within(1e-4f));
            GameSettings.Music = 0f;
            _sound.Step(0.01f);
            Assert.That(_sound.MenuTrack.volume, Is.Zero);

            void Apply() => _sound.ApplyVolumes(); // 편집 모드에서는 OnEnable이 불리지 않는다
        }

        [Test]
        public void Music_follows_the_screen()
        {
            var flow = Object.FindAnyObjectByType<GameFlow>();
            _sound.Step(5f);
            Assert.That(_sound.MenuTrack.volume, Is.GreaterThan(0f));
            Assert.That(_sound.BattleTrack.volume, Is.Zero);
            flow.StartBattle();
            _sound.Step(0.7f);
            Assert.That(_sound.MenuTrack.volume > 0f && _sound.BattleTrack.volume > 0f, Is.True, "겹치며 바뀐다");
            _sound.Step(5f);
            float normal = _sound.BattleTrack.volume;
            Assert.That(_sound.MenuTrack.volume, Is.Zero);
            _runner.Paused = true;
            _sound.Step(2f);
            Assert.That(_sound.BattleTrack.volume, Is.InRange(normal * 0.2f, normal * 0.7f));
        }

        [Test]
        public void Haptics_follow_the_setting()
        {
            Begin(1);
            _runner.Battle.TryPlace(TowerKind.Archer, NearRoad, out Tower tower);
            Frames(0.5f);
            Assert.That(_buzzes, Is.EqualTo(new[] { Haptics.TickMilliseconds }));
            Assert.That(Haptics.TickMilliseconds, Is.InRange(15, 25));
            GameSettings.Haptics = false;
            _runner.Battle.TryUpgrade(tower.Id, Tier.Base, Tier.Reinforced);
            Frames(0.5f);
            Assert.That(_buzzes.Count, Is.EqualTo(1));
        }

        // ---- 배치와 업그레이드 ----

        [Test]
        public void Placed_tower_falls_squashes_and_settles()
        {
            Begin(1);
            _runner.Battle.TryPlace(TowerKind.Catapult, NearRoad, out Tower tower);
            Frame();
            _views.TryGetTower(tower.Id, out TowerView view);
            Assert.That(view.transform.position.y, Is.GreaterThan(0.5f));
            Assert.That(_sound.Playing(Sfx.Place), Is.Zero, "닿을 때 소리가 난다");
            Frames(TowerView.FallSeconds + 0.05f);
            Assert.That(view.transform.position.y, Is.Zero);
            Assert.That(view.transform.localScale.y, Is.LessThan(0.9f));
            Assert.That(_sound.Playing(Sfx.Place), Is.EqualTo(1));
            Assert.That(_fx.ParticleCount, Is.GreaterThan(5));
            Frames(0.5f);
            Assert.That(view.transform.localScale, Is.EqualTo(Vector3.one));
            Frames(1f);
            Assert.That(_fx.ParticleCount, Is.Zero);
        }

        [Test]
        public void Upgraded_parts_drop_into_place()
        {
            Begin(1);
            _runner.Battle.TryPlace(TowerKind.Archer, NearRoad, out Tower tower);
            Frames(1f);
            _runner.Battle.TryUpgrade(tower.Id, Tier.Base, Tier.Reinforced);
            Frame();
            _views.TryGetTower(tower.Id, out TowerView view);
            Transform archer = view.GetComponentsInChildren<Transform>().First(t => t.parent == view.transform && t.name.StartsWith("Archer"));
            float high = archer.localPosition.y;
            Frames(1f);
            Assert.That(high - archer.localPosition.y, Is.GreaterThan(0.6f));
            Assert.That(view.transform.localScale, Is.EqualTo(Vector3.one));
        }

        [Test]
        public void Low_quality_halves_the_particles()
        {
            int Landing(bool high)
            {
                GameSettings.HighQuality = high;
                Begin(1);
                _runner.Battle.TryPlace(TowerKind.Archer, NearRoad, out _);
                Frames(TowerView.FallSeconds + 0.04f);
                return _fx.ParticleCount;
            }
            int full = Landing(true), half = Landing(false);
            Assert.That(half, Is.InRange(1, full * 0.6f));
        }

        // ---- 금화 ----

        [Test]
        public void Reward_number_is_the_real_reward()
        {
            Begin(1, hp: 1f, reward: 7);
            _runner.Battle.StartNextWave();
            Frames(1f);
            _runner.Battle.Damage(_runner.Battle.Enemies[0], 5f);
            Frame();
            Assert.That(_rewards.Total, Is.EqualTo(7));
            Assert.That(_rewards.GetComponentInChildren<TMPro.TMP_Text>().text, Is.EqualTo("+7"));
            Frames(1f);
            Assert.That(_rewards.Count, Is.Zero);
        }

        [Test]
        public void Rewards_of_a_crowd_merge_and_none_is_lost()
        {
            Begin(40, interval: 0.1f, hp: 1f);
            _runner.Battle.StartNextWave();
            Frames(4f);
            Enemy[] crowd = _runner.Battle.Enemies.ToArray();
            Assert.That(crowd.Length, Is.GreaterThan(30));
            foreach (Enemy enemy in crowd) _runner.Battle.Damage(enemy, 5f);
            Frame();
            Assert.That(_rewards.Total, Is.EqualTo(crowd.Length * 4));
            Assert.That(_rewards.Count, Is.LessThanOrEqualTo(crowd.Length / 4));
            Assert.That(_sound.Playing(Sfx.EnemyDie), Is.EqualTo(1));
        }

        [Test]
        public void Popups_never_exceed_their_pool()
        {
            for (int i = 0; i < 60; i++) _rewards.Show(5, new Vector3(i * 3f, 0f, 0f));
            Assert.That(_rewards.Count, Is.EqualTo(RewardPopups.Max));
            Assert.That(_rewards.Total, Is.EqualTo(300));
            _rewards.Clear();
            for (int i = 0; i < 60; i++) _rewards.Show(5, new Vector3(i * 3f, 0f, 0f));
            Assert.That(_rewards.Created, Is.EqualTo(RewardPopups.Max));
        }

        [Test]
        public void Late_reward_joins_a_readable_number()
        {
            for (int i = 0; i < RewardPopups.Max - 1; i++) _rewards.Show(5, new Vector3(i * 3f, 0f, 0f));
            _rewards.Refresh(0.6f);
            _rewards.Show(5, new Vector3(100f, 0f, 0f));
            _rewards.Show(7, Vector3.zero);
            Assert.That(Texts(), Does.Contain("+12"), "바로 옆이라도 사라져 가는 것보다 새것에 더한다");

            _rewards.Refresh(0.2f);
            _rewards.Refresh(0.3f);
            _rewards.Clear();
            for (int i = 0; i < RewardPopups.Max; i++) _rewards.Show(5, new Vector3(i * 3f, 0f, 0f));
            _rewards.Refresh(0.8f);
            _rewards.Show(9, Vector3.zero);
            _rewards.Refresh(0.3f);
            Assert.That((_rewards.Count, _rewards.Total), Is.EqualTo((1, 14)), "모두 사라져 갈 때 더한 것은 조금 더 남는다");

            string[] Texts() => _rewards.GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text).ToArray();
        }

        // ---- 성에 닿음 ----

        [Test]
        public void Leaks_flash_once_and_shake_within_the_limit()
        {
            Begin(8, interval: 0.1f);
            _runner.Battle.StartNextWave();
            var camera = Camera.main.GetComponent<BattleCamera>();
            RunUntil(() => _runner.Battle.Lives < 20);
            Assert.That(_flash.Visible, Is.True);
            Assert.That(_sound.Playing(Sfx.Leak), Is.EqualTo(1));
            int flashes = 1;
            bool was = true;
            float farthest = 0f;
            for (int i = 0; i < 54; i++)
            {
                Frame();
                camera.Step(BattleClock.Step);
                farthest = Mathf.Max(farthest, Vector3.Distance(camera.transform.position, camera.RestPosition));
                if (_flash.Visible && !was) flashes++;
                was = _flash.Visible;
                if (i == 24) Assert.That(_flash.Visible, Is.False, "0.4초 안에 사라진다");
            }
            Assert.That(_runner.Battle.Lives, Is.LessThan(16));
            Assert.That(flashes, Is.EqualTo(1));
            Assert.That(farthest, Is.InRange(0.05f, BattleCamera.MaxShake + 1e-4f));
            Assert.That(_buzzes.Count(b => b == Haptics.LeakMilliseconds), Is.InRange(1, 3));
        }

        [Test]
        public void Boulders_shake_lightly_even_in_a_volley()
        {
            Begin(40, hp: 1e6f);
            foreach (float x in new[] { -5.4f, -3.9f, -2.4f, -0.9f, 0.6f }) _runner.Battle.TryPlace(TowerKind.Catapult, new Vec2(x, 1.7f), out _);
            Assert.That(_runner.Battle.Towers.Count, Is.GreaterThanOrEqualTo(3));
            _runner.Battle.StartNextWave();
            var camera = Camera.main.GetComponent<BattleCamera>();
            float farthest = 0f;
            int shaking = 0, hits = 0;
            _runner.OnBattleEvent += e => { if (e.Type == BattleEventType.ProjectileImpact) hits++; };
            for (int i = 0; i < 60 * 12; i++)
            {
                Frame();
                camera.Step(BattleClock.Step);
                farthest = Mathf.Max(farthest, Vector3.Distance(camera.transform.position, camera.RestPosition));
                if (camera.transform.position != camera.RestPosition) shaking++;
            }
            Assert.That(farthest, Is.InRange(0.02f, 0.0801f));
            Assert.That(hits, Is.GreaterThan(10));
            Assert.That(shaking / 720f, Is.LessThan(0.36f), "흔들림 사이에 쉬는 틈이 있다");
        }

        // ---- 팻말 ----

        [Test]
        public void Wave_sign_comes_and_goes()
        {
            Begin(1, hp: 1f);
            Assert.That(_sign.Visible, Is.False);
            _runner.Battle.StartNextWave();
            Frame();
            Assert.That(_sign.Visible, Is.True);
            Assert.That(_sign.Text, Is.EqualTo("웨이브 1"));
            Frames(WaveSign.Seconds + 0.05f);
            Assert.That(_sign.Visible, Is.False);

            _runner.Battle.Damage(_runner.Battle.Enemies[0], 5f);
            RunUntil(() => _sign.Visible);
            Assert.That(_sign.Text, Is.EqualTo(Strings.WaveCleared));
            Assert.That(_sign.BonusText, Is.EqualTo("+50"));
            _runner.Battle.StartNextWave();
            Frame();
            Assert.That(_sign.Text, Is.EqualTo(Strings.LastWave));
        }

        [Test]
        public void Sign_and_flash_never_block_touches()
        {
            foreach (Component part in new Component[] { _sign, _flash })
                foreach (var graphic in part.GetComponentsInChildren<UnityEngine.UI.Graphic>(true)) Assert.That(graphic.raycastTarget, Is.False, graphic.name);
            Assert.That(_sign.gameObject.activeSelf || _flash.gameObject.activeSelf, Is.False, "장면에는 꺼진 채로 저장한다");
        }

        // ---- 멈춤, 배속, 다시 시작 ----

        void Busy()
        {
            Begin(40, hp: 60f);
            foreach (float x in new[] { -1.2f, 0.9f })
            {
                _runner.Battle.TryPlace(TowerKind.Catapult, new Vec2(x, 1.7f), out Tower tower);
                foreach (Tier tier in new[] { Tier.Reinforced, Tier.BranchB, Tier.FinalB }) _runner.Battle.TryUpgrade(tower.Id, tower.Tier, tier);
            }
            _runner.Battle.TryPlace(TowerKind.Archer, NearRoad, out _);
            _runner.Battle.StartNextWave();
            RunUntil(() => _views.FireCount > 0 && _rewards.Count > 0 && _fx.ParticleCount > 0);
            Frames(0.1f);
        }

        [Test]
        public void Pause_holds_battle_effects_but_not_buttons()
        {
            Busy();
            Assert.That(_sound.BattleVoices, Is.GreaterThan(1));
            _runner.Paused = true;
            int voices = _sound.BattleVoices, particles = _fx.ParticleCount, numbers = _rewards.Count;
            Assert.That(_sound.Play(Sfx.Button), Is.True);
            Frames(3f);
            Assert.That((_sound.BattleVoices, _fx.ParticleCount, _rewards.Count), Is.EqualTo((voices, particles, numbers)));
            Assert.That(_sound.Playing(Sfx.Button), Is.Zero, "버튼 소리는 끝까지 난다");
        }

        [Test]
        public void Restart_leaves_nothing_playing_or_visible()
        {
            Busy();
            _runner.Restart();
            Frame();
            Assert.That(_sound.BattleVoices + _fx.ParticleCount + _rewards.Count, Is.Zero);
            Assert.That(_sound.FireTrack.isPlaying, Is.False);
            Assert.That(_sign.Visible || _flash.Visible, Is.False);
            Assert.That(Camera.main.transform.position, Is.EqualTo(Camera.main.GetComponent<BattleCamera>().RestPosition));
        }

        [Test]
        public void Double_speed_hurries_effects_but_not_the_sign()
        {
            Begin(1);
            _runner.Speed = 2;
            _runner.Battle.TryPlace(TowerKind.Archer, NearRoad, out Tower tower);
            Frame();
            _views.TryGetTower(tower.Id, out TowerView view);
            Frames(0.2f);
            Assert.That(view.transform.localScale, Is.EqualTo(Vector3.one));
            _runner.Battle.StartNextWave();
            Frames(WaveSign.Seconds - 0.1f);
            Assert.That(_sign.Visible, Is.True);
        }

        [Test]
        public void Winning_plays_the_theme_over_quiet_music()
        {
            Object.FindAnyObjectByType<GameFlow>().StartBattle();
            Begin(1, hp: 1f);
            for (int wave = 0; wave < 2; wave++)
            {
                _runner.Battle.StartNextWave();
                Frames(0.5f);
                _runner.Battle.Damage(_runner.Battle.Enemies[0], 5f);
                Frames(0.1f);
            }
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Won));
            Assert.That(_sound.Playing(Sfx.Win), Is.EqualTo(1));
            Assert.That(_sign.Text, Is.Not.EqualTo(Strings.WaveCleared));
            Frames(2f);
            Assert.That(_sound.MenuTrack.volume + _sound.BattleTrack.volume, Is.LessThan(0.15f));
            _sound.Frame(600f);
            Assert.That(_sound.Playing(Sfx.Win), Is.EqualTo(1), "앱이 뒤에 있던 시간이 승리 음악을 끊지 않는다");
        }

        [Test]
        public void Music_stopped_by_the_device_comes_back()
        {
            _sound.Step(5f);
            if (!_sound.MenuTrack.isPlaying) Assert.Ignore("소리 장치가 없는 환경");
            _sound.MenuTrack.Stop();
            for (int i = 0; i < 40; i++) _sound.Step(BattleClock.Step);
            Assert.That(_sound.MenuTrack.isPlaying, Is.True);
            Assert.That(_sound.BattleTrack.isPlaying, Is.False, "꺼 둔 음악까지 켜지는 않는다");
        }

        [Test]
        public void Android_manifest_asks_to_vibrate_and_refuses_the_internet()
        {
            var apply = System.Type.GetType("MiniKingdom.EditorTools.AndroidPermissions, Assembly-CSharp-Editor", true)
                .GetMethod("Apply", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var manifest = System.Xml.Linq.XDocument.Parse("<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\"><uses-permission android:name=\"android.permission.INTERNET\"/><application/></manifest>");
            for (int i = 0; i < 2; i++) apply.Invoke(null, new object[] { manifest });
            System.Xml.Linq.XNamespace android = "http://schemas.android.com/apk/res/android", tools = "http://schemas.android.com/tools";
            var permissions = manifest.Root.Elements("uses-permission").ToDictionary(e => (string)e.Attribute(android + "name"), e => (string)e.Attribute(tools + "node"));
            Assert.That(permissions, Is.EqualTo(new Dictionary<string, string>
            {
                { "android.permission.VIBRATE", null }, { "android.permission.INTERNET", "remove" }, { "android.permission.ACCESS_NETWORK_STATE", "remove" },
            }));
            Assert.That(UnityEditor.PlayerSettings.Android.forceInternetPermission, Is.False);
        }

        // ---- 메모리 ----

        [Test]
        public void Effects_allocate_nothing_once_warm()
        {
            System.Action step = () => _runner.Step(BattleClock.Step), refresh = () =>
            {
                _fx.Refresh(BattleClock.Step);
                _sound.Step(BattleClock.Step);
            };
            int inStep = 0, inRefresh = 0;
            void Wave()
            {
                inStep = inRefresh = 0;
                Busy();
                for (int i = 0; i < 600; i++)
                {
                    inStep += BattleViewsTests.Allocations(step);
                    _views.Refresh(BattleClock.Step);
                    inRefresh += BattleViewsTests.Allocations(refresh);
                }
            }
            Wave();
            Wave();
            int withFx = inStep, kills = _runner.Kills;
            TestContext.WriteLine($"10초 동안 메모리 할당 횟수: 효과와 소리 {inRefresh}, 계산과 알림 {withFx}");
            Assert.That(inRefresh, Is.Zero);

            // 효과를 떼고 같은 전투를 돌리면 규칙과 화면이 잡는 양만 남는다.
            Busy();
            _fx.Disconnect();
            int without = 0;
            for (int i = 0; i < 600; i++)
            {
                without += BattleViewsTests.Allocations(step);
                _views.Refresh(BattleClock.Step);
            }
            // TextMeshPro는 편집기에서만 SetText마다 인스펙터에 보일 문자열을 만든다(처치마다 두 번). 기기에서는 없다.
            Assert.That(withFx - without, Is.InRange(0, 2 * kills), "알림을 듣는 효과 쪽이 메모리를 잡으면 안 된다");
        }
    }
}
