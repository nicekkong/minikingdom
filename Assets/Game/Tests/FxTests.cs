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
        // 시험용 병사가 막혔을 때 영웅을 치는 힘과 간격. 영웅이 쉽게 쓰러지지 않는 약한 값이다.
        const float MinionHeroDamage = 5f, MinionHeroInterval = 1f;

        BattleRunner _runner;
        BattleViews _views;
        FxDirector _fx;
        SoundDirector _sound;
        RewardPopups _rewards;
        WaveSign _sign;
        LeakFlash _flash;
        readonly List<int> _buzzes = new List<int>();
        readonly HashSet<Sfx> _heard = new HashSet<Sfx>();

        [SetUp]
        public void SetUp()
        {
            GameSettings.UseKeys("test.fx.");
            GameSettings.DeleteAll();
            _buzzes.Clear();
            _heard.Clear();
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
            var defs = new Dictionary<EnemyKind, EnemyDef> { { EnemyKind.Minion, new EnemyDef(EnemyKind.Minion, hp, 1.1f, reward, 1, heroDamage: MinionHeroDamage, heroInterval: MinionHeroInterval, soldierDamage: MinionHeroDamage, soldierInterval: MinionHeroInterval) } };
            var waves = new[] { new WaveDef(new SpawnGroup(EnemyKind.Minion, minions, interval, 0f)), new WaveDef(new SpawnGroup(EnemyKind.Minion, 1, 1f, 0f)) };
            _runner.Begin(new BattleConfig(MeadowVillage.Map, waves, defs, 5000, lives));
        }

        void Frame()
        {
            _runner.Step(BattleClock.Step);
            foreach (Sfx sfx in AllSfx) if (_sound.Playing(sfx) > 0) _heard.Add(sfx);
            _views.Refresh(BattleClock.Step);
            _fx.Refresh(BattleClock.Step);
            _sound.Step(BattleClock.Step);
        }

        static readonly Sfx[] AllSfx = (Sfx[])System.Enum.GetValues(typeof(Sfx));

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
            Build(TowerKind.Magic, Free(new Vec2(2.6f, 1.7f)), Tier.BranchA);
            Build(TowerKind.Magic, Free(new Vec2(-2.2f, 1.1f)), Tier.BranchB);
            Build(TowerKind.Frost, Free(new Vec2(4.0f, 1.7f)), Tier.BranchA);
            Build(TowerKind.Mine, Free(new Vec2(-4.4f, 2.3f)), Tier.BranchB);
            _runner.Battle.StartNextWave();
            RunUntil(() => _views.FireCount > 0 && _rewards.Count > 0 && _fx.ParticleCount > 0 && _views.BeamCount > 0);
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

        // ---- 새 타워와 적 ----

        // 놓을 수 있는 가장 가까운 자리
        Vec2 Free(Vec2 near)
        {
            for (float r = 0f; r < 2f; r += 0.1f)
            for (int i = 0; i < 24; i++)
            {
                var at = new Vec2(near.X + r * Mathf.Cos(i * Mathf.PI / 12f), near.Y + r * Mathf.Sin(i * Mathf.PI / 12f));
                if (_runner.Battle.CheckPlacement(at) == PlacementResult.Ok) return at;
            }
            throw new System.InvalidOperationException($"{near.X}, {near.Y} 근처에 자리가 없다");
        }

        Tower Build(TowerKind kind, Vec2 at, Tier tier)
        {
            Assert.That(_runner.Battle.TryPlace(kind, at, out Tower tower), Is.True, $"{kind} {at.X}, {at.Y}");
            foreach (Tier step in new[] { Tier.Reinforced, tier == Tier.FinalA || tier == Tier.BranchA ? Tier.BranchA : Tier.BranchB, tier })
                if (tower.Tier != tier) _runner.Battle.TryUpgrade(tower.Id, tower.Tier, step);
            return tower;
        }

        void BeginKinds(float hp, int reward, params (EnemyKind kind, int count, float interval)[] groups)
        {
            var defs = new Dictionary<EnemyKind, EnemyDef>();
            // 마법사와 왕이 부르는 병사의 정의도 있어야 한다.
            foreach (EnemyKind kind in groups.Select(g => g.kind).Append(EnemyKind.Minion))
            {
                EnemyDef d = EnemyCatalog.All[kind];
                defs[kind] = new EnemyDef(kind, kind == EnemyKind.Minion ? hp : d.Hp * 100f, d.Speed, reward, d.LeakDamage, d.HeroDamage, d.HeroInterval, d.SoldierDamage, d.SoldierInterval, d.Armor, d.ControlResist, d.ReviveEvery, d.ReviveRange, d.ReviveCount, d.SummonCount);
            }
            var wave = new WaveDef(groups.Select(g => new SpawnGroup(g.kind, g.count, g.interval, 0f)).ToArray());
            _runner.Begin(new BattleConfig(MeadowVillage.Map, new[] { wave, wave }, defs, 50000, 999));
        }

        // 되살아나거나 불려 나온 적은 금화를 주지 않으므로 "+0"을 띄우지 않는다.
        [Test]
        public void Death_without_reward_shows_no_number()
        {
            Begin(1, hp: 1f, reward: 0);
            _runner.Battle.StartNextWave();
            Frames(1f);
            _runner.Battle.Damage(_runner.Battle.Enemies[0], 5f);
            Frame();
            Assert.That(_rewards.Count, Is.Zero);
            Assert.That(_sound.Playing(Sfx.EnemyDie), Is.EqualTo(1), "쓰러지는 소리는 난다");
        }

        [Test]
        public void Bolts_and_chains_have_their_own_light_and_sound()
        {
            Begin(8, interval: 0.15f, hp: 1e6f);
            Build(TowerKind.Magic, NearRoad, Tier.BranchA);
            _runner.Battle.StartNextWave();
            int jumps = 0, mostZaps = 0;
            _runner.OnBattleEvent += e => { if (e.Type == BattleEventType.ChainJumped) jumps++; };
            for (int i = 0; i < 8 * 60; i++)
            {
                Frame();
                mostZaps = Mathf.Max(mostZaps, _fx.ZapCount);
            }
            Assert.That(jumps, Is.GreaterThan(3));
            Assert.That(mostZaps, Is.InRange(1, FxDirector.MaxZaps));
            Assert.That(_heard, Is.SupersetOf(new[] { Sfx.MagicFire, Sfx.MagicHit, Sfx.ChainZap }));
            Assert.That(_heard, Has.No.Member(Sfx.ArrowFire).And.No.Member(Sfx.ArrowHit));
            Frames(1f);
            _runner.Restart();
            Frame();
            Assert.That(_fx.ZapCount, Is.Zero);
        }

        // 파동의 고리는 사거리만큼 퍼진다. 얼리면 얼음 소리가 난다.
        [Test]
        public void Frost_pulse_ring_spreads_to_the_range()
        {
            Begin(3, hp: 1e6f);
            Tower frost = Build(TowerKind.Frost, NearRoad, Tier.BranchA);
            _runner.Battle.StartNextWave();
            var rings = _fx.transform.Find("Rings").GetComponent<ParticleSystem>();
            var particles = new ParticleSystem.Particle[64];
            float widest = 0f;
            _runner.OnBattleEvent += e =>
            {
                if (e.Type != BattleEventType.FrostPulse) return;
                int n = rings.GetParticles(particles);
                for (int i = 0; i < n; i++) widest = Mathf.Max(widest, particles[i].startSize);
            };
            RunUntil(() => _heard.Contains(Sfx.Freeze));
            Frames(1.1f);
            Assert.That(widest * FxDirector.RingReach * 0.5f, Is.EqualTo(frost.Stats.Range).Within(0.05f));
            Assert.That(_heard, Does.Contain(Sfx.FrostPulse));
        }

        [Test]
        public void Mine_pays_with_coins_and_a_number()
        {
            Begin(1, hp: 1f);
            Tower mine = Build(TowerKind.Mine, Free(new Vec2(-4.4f, 2.3f)), Tier.BranchA);
            _runner.Battle.StartNextWave();
            Frames(1f);
            _runner.Battle.Damage(_runner.Battle.Enemies[0], 5f);
            Frames(1f);
            Assert.That(_rewards.Count, Is.Zero);
            bool paid = false;
            _runner.OnBattleEvent += e => paid |= e.Type == BattleEventType.MinePaid;
            RunUntil(() => paid);
            Assert.That(_rewards.Total, Is.EqualTo(mine.Stats.Income));
            Assert.That(_sound.Playing(Sfx.MineCoins), Is.EqualTo(1));
            Assert.That(_fx.ParticleCount, Is.GreaterThan(5));
        }

        // 현상금은 쓰러진 자리의 숫자에 더해진다.
        [Test]
        public void Bounty_joins_the_number_of_the_death()
        {
            Begin(2, interval: 5f, hp: 1f, reward: 4); // 하나뿐이면 쓰러뜨릴 때 웨이브가 끝나 금광도 금화를 낸다
            Tower mine = Build(TowerKind.Mine, Free(new Vec2(-3f, 2.4f)), Tier.BranchB);
            _runner.Battle.StartNextWave();
            RunUntil(() => _runner.Battle.Enemies.Count > 0 && Vec2.Distance(mine.Position, MeadowVillage.Map.Path.PointAt(_runner.Battle.Enemies[0].Distance)) < 2f);
            _runner.Battle.Damage(_runner.Battle.Enemies[0], 5f);
            Frame();
            Assert.That((_rewards.Count, _rewards.Total), Is.EqualTo((1, 4 + mine.Stats.Bounty)));
        }

        [Test]
        public void King_roars_when_he_comes_and_when_he_summons()
        {
            BeginKinds(1e6f, 4, (EnemyKind.King, 1, 1f));
            _runner.Battle.StartNextWave();
            Frames(0.5f);
            Assert.That(_heard, Does.Contain(Sfx.KingRoar));
            Assert.That(_heard, Has.No.Member(Sfx.KingSummon));
            Enemy king = _runner.Battle.Enemies[0];
            _runner.Battle.Damage(king, king.Def.Hp * 0.3f, DamageType.Magic);
            Frames(0.2f);
            Assert.That(_heard, Does.Contain(Sfx.KingSummon));
            Assert.That(_fx.ParticleCount, Is.GreaterThan(10));
        }

        // 마법사가 되살린 병사는 연기 속에서 일어나고, 다시 쓰러져도 금화 숫자가 뜨지 않는다.
        [Test]
        public void Revived_minion_rises_in_smoke_and_pays_nothing()
        {
            BeginKinds(1f, 3, (EnemyKind.Minion, 1, 1f), (EnemyKind.Mage, 1, 1f));
            int risen = -1;
            _runner.OnBattleEvent += e => { if (e.Type == BattleEventType.EnemyRevived) risen = e.Id; };
            _runner.Battle.StartNextWave();
            // 마법사는 ReviveEvery마다 자기 가까이의 시체를 되살린다. 첫 번째 때 마법사가 있을 자리에서 쓰러뜨린다.
            EnemyDef mage = EnemyCatalog.All[EnemyKind.Mage];
            Enemy minion = null;
            RunUntil(() => (minion = _runner.Battle.Enemies.FirstOrDefault(e => e.Def.Kind == EnemyKind.Minion)) != null && minion.Distance >= mage.Speed * mage.ReviveEvery);
            _runner.Battle.Damage(minion, 5f);
            RunUntil(() => risen >= 0);
            _rewards.Clear();
            Assert.That(_heard, Does.Contain(Sfx.Revive));
            Assert.That(_fx.ParticleCount, Is.GreaterThan(5));
            Frame();
            _runner.Battle.Damage(_runner.Battle.Enemies.First(e => e.Id == risen), 5f);
            Frame();
            Assert.That(_rewards.Count, Is.Zero);
        }

        // 광선 소리는 광선마다 하나씩 이어지고, 멈추면 함께 멈추며, 대상이 없거나 전투가 끝나면 그친다.
        [Test]
        public void Beam_loop_follows_each_beam()
        {
            Begin(6, interval: 0.1f, hp: 1e6f);
            Tower[] beams = { Build(TowerKind.Magic, NearRoad, Tier.BranchB), Build(TowerKind.Magic, Free(new Vec2(-1f, 2.3f)), Tier.BranchB) };
            _runner.Battle.StartNextWave();
            RunUntil(() => beams.All(t => t.BeamTargetId.HasValue));
            Frames(0.2f);
            Assert.That(_sound.BeamLoops, Is.EqualTo(2));
            Assert.That(_sound.Playing(Sfx.BeamLoop), Is.Zero, "효과음 자리를 쓰지 않는다");
            _runner.Paused = true;
            Frames(1f);
            Assert.That(_sound.BeamLoops, Is.EqualTo(2));
            Assert.That(_sound.BeamLoopsHeld, Is.True);
            _runner.Paused = false;
            Frame();
            Assert.That(_sound.BeamLoopsHeld, Is.False);
            foreach (Enemy enemy in _runner.Battle.Enemies.ToArray()) _runner.Battle.Damage(enemy, 1e9f);
            Frames(0.3f);
            Assert.That(_sound.BeamLoops, Is.Zero, "대상이 없으면 그친다");

            Begin(6, interval: 0.1f, hp: 1e6f, lives: 1);
            Build(TowerKind.Magic, NearRoad, Tier.BranchB);
            _runner.Battle.StartNextWave();
            RunUntil(() => _sound.BeamLoops == 1);
            RunUntil(() => _runner.Finished);
            Frames(0.3f);
            Assert.That(_sound.BeamLoops, Is.Zero, "전투가 끝나면 그친다");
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
            int inStep = 0, inRefresh = 0, numbers = 0;
            // 금화 숫자를 띄우거나 고치는 알림: 처치, 현상금, 금광
            _runner.OnBattleEvent += e =>
            {
                if ((e.Type == BattleEventType.EnemyDied && e.Amount > 0f) || e.Type == BattleEventType.BountyPaid || e.Type == BattleEventType.MinePaid) numbers++;
            };
            void Wave()
            {
                inStep = inRefresh = numbers = 0;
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
            int withFx = inStep, shown = numbers;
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
            // TextMeshPro는 편집기에서만 SetText마다 인스펙터에 보일 문자열을 만든다(숫자를 고칠 때마다 두 번). 기기에서는 없다.
            Assert.That(withFx - without, Is.InRange(0, 2 * shown), "알림을 듣는 효과 쪽이 메모리를 잡으면 안 된다");
        }
    }
}
