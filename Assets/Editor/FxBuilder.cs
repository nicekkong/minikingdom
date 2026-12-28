using System;
using System.IO;
using System.Linq;
using MiniKingdom.Game;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MiniKingdom.EditorTools
{
    /// <summary>소리 목록을 만들고, 초원 마을 장면에 효과와 소리를 붙인다. 있으면 지우고 다시 만든다.</summary>
    public static class FxBuilder
    {
        public const string RootName = "Battle Fx";
        public const string BankPath = "Assets/Audio/SoundBank.asset";
        const string SfxDir = "Assets/Audio/Sfx/";
        const string MusicDir = "Assets/Audio/Music/";

        /// <summary>장면을 처음부터 끝까지 만든다. 장면, 화면, 효과 순서여야 한다.</summary>
        [MenuItem("MiniKingdom/Build Everything")]
        public static void BuildAll()
        {
            SceneBuilder.Build();
            UiBuilder.Build();
            Build();
            Debug.Log("[MK] FxBuilder.BuildAll 완료");
        }

        [MenuItem("MiniKingdom/Build Fx")]
        public static void Build()
        {
            SoundBank bank = BuildBank();
            BuildRewardPopup();

            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SceneBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            foreach (GameObject old in scene.GetRootGameObjects())
                if (old.name == RootName) Object.DestroyImmediate(old);

            var runner = Object.FindAnyObjectByType<BattleRunner>();
            var root = new GameObject(RootName, typeof(FxDirector), typeof(SoundDirector), typeof(RewardPopups));
            var sound = root.GetComponent<SoundDirector>();
            var rewards = root.GetComponent<RewardPopups>();
            PrefabBuilder.Assign(sound, ("_bank", bank), ("_runner", runner), ("_flow", Object.FindAnyObjectByType<GameFlow>()), ("_hud", Object.FindAnyObjectByType<Hud>()),
                ("_placement", Object.FindAnyObjectByType<PlacementController>()), ("_camera", Camera.main));
            PrefabBuilder.Assign(rewards, ("_prefab", PrefabBuilder.Load<RewardPopup>("RewardPopup")), ("_camera", Camera.main));
            PrefabBuilder.Assign(root.GetComponent<FxDirector>(), ("_runner", runner), ("_views", Object.FindAnyObjectByType<BattleViews>()),
                ("_camera", Camera.main.GetComponent<BattleCamera>()), ("_sound", sound), ("_rewards", rewards),
                ("_sign", Object.FindAnyObjectByType<WaveSign>(FindObjectsInactive.Include)), ("_flash", Object.FindAnyObjectByType<LeakFlash>(FindObjectsInactive.Include)),
                ("_dust", Dust(root.transform)), ("_rings", Rings(root.transform)), ("_debris", Pieces(root.transform, "Debris", 2.2f, 120)),
                ("_shards", Pieces(root.transform, "Shards", 0.9f, 140)), ("_sparks", Sparks(root.transform)),
                ("_zaps", SceneBuilder.Glow(root.transform, "Zaps")), ("_meteor", Meteor(root.transform)));

            EditorSceneManager.SaveScene(scene, SceneBuilder.ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[MK] FxBuilder.Build 완료");
        }

        // 마법사가 부르는 유성. 떨어질 때만 켠다.
        static Transform Meteor(Transform root)
        {
            GameObject meteor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabBuilder.Dir}/Meteor.prefab"), root);
            meteor.name = "Meteor";
            meteor.SetActive(false);
            return meteor.transform;
        }

        // ---- 소리 ----

        static SoundBank BuildBank()
        {
            AssetDatabase.Refresh();
            foreach (string path in AudioFiles(SfxDir)) Import(path, AudioClipLoadType.DecompressOnLoad, 0.7f);
            foreach (string path in AudioFiles(MusicDir)) Import(path, AudioClipLoadType.Streaming, 0.5f);

            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
            if (bank == null)
            {
                bank = ScriptableObject.CreateInstance<SoundBank>();
                AssetDatabase.CreateAsset(bank, BankPath);
            }
            bank._entries = Enum.GetValues(typeof(Sfx)).Cast<Sfx>().Select(Entry).ToArray();
            bank._menuMusic = Clip(MusicDir + "Menu.flac");
            bank._battleMusic = Clip(MusicDir + "Battle.flac");
            bank._fireLoop = Clip(SfxDir + "FireLoop.wav");
            bank._menuVolume = 0.71f;
            bank._battleVolume = 0.68f;
            bank._fireVolume = 0.14f;
            EditorUtility.SetDirty(bank);
            return bank;
        }

        static SoundBank.Entry Entry(Sfx sfx) => new SoundBank.Entry
        {
            Sfx = sfx,
            Clips = sfx == Sfx.Win || sfx == Sfx.Lose
                ? new[] { Clip($"{MusicDir}{sfx}.flac") }
                : AudioFiles(SfxDir).Where(p => Path.GetFileName(p).StartsWith(sfx + "_", StringComparison.Ordinal)).Select(Clip).ToArray(),
            Volume = Volume(sfx),
            // 자주 나는 소리만 조금씩 다르게 낸다.
            PitchSpread = sfx == Sfx.ArrowFire || sfx == Sfx.ArrowHit ? 0.08f
                : sfx == Sfx.CatapultFire || sfx == Sfx.FireBurn || sfx == Sfx.MagicFire || sfx == Sfx.MagicHit || sfx == Sfx.SwordClash ? 0.05f : 0f,
        };

        // 파일은 낼 수 있는 만큼 크게 만들어 두었다. tools/audio/bake.py가 적어 준 크기에서 아래 목표(dB)까지 낮춘 배율이다.
        static float Volume(Sfx sfx)
        {
            switch (sfx)
            {
                case Sfx.ArrowFire: return 0.21f;    // -32
                case Sfx.ArrowHit: return 0.26f;     // -30
                case Sfx.CatapultFire: return 0.26f; // -26
                case Sfx.FireBurn: return 0.41f;     // -26
                case Sfx.EnemyDie: return 0.37f;     // -25
                case Sfx.Button: return 0.86f;       // -26
                case Sfx.Denied: return 0.47f;       // -25
                case Sfx.Sell: return 0.48f;         // -23
                case Sfx.Place: return 0.51f;        // -22
                case Sfx.Upgrade: return 0.38f;      // -21
                case Sfx.WaveClear: return 0.23f;    // -21
                case Sfx.BoulderHit: return 0.75f;   // -20
                case Sfx.WaveStart: return 0.58f;    // -18
                case Sfx.Leak: return 0.92f;         // -16
                case Sfx.Win: return 0.80f;
                case Sfx.MagicFire: return 0.16f;    // -31
                case Sfx.MagicHit: return 0.15f;     // -30
                case Sfx.ChainZap: return 0.26f;     // -30
                case Sfx.BeamLoop: return 0.24f;     // -32, 이어지는 소리라 작게
                case Sfx.FrostPulse: return 0.20f;   // -28
                case Sfx.Freeze: return 0.41f;       // -27
                case Sfx.MineCoins: return 0.66f;    // -23, 판매와 같은 금화 소리
                case Sfx.Revive: return 0.33f;       // -25
                case Sfx.KingRoar: return 0.92f;     // -18, 웨이브 시작만큼 크게
                case Sfx.KingSummon: return 0.39f;   // -18
                case Sfx.HeroTaunt: return 0.82f;    // tools/audio/hero_sfx.py가 적은 크기 기준. 해골 왕 울음보다 조금 작게
                case Sfx.HeroWhirl: return 0.53f;
                case Sfx.MeteorCall: return 0.49f;
                case Sfx.MeteorImpact: return 0.73f; // 돌이 떨어지는 소리보다 조금 크게
                case Sfx.SwordClash: return 0.15f;   // -30, 병사 아홉이 번갈아 쳐서 자주 난다. 화살 명중만큼 작게
                default: return 1f;                  // Lose: 낮은 음이라 작게 들린다
            }
        }

        static string[] AudioFiles(string dir) => Directory.GetFiles(dir).Where(p => p.EndsWith(".wav") || p.EndsWith(".flac")).OrderBy(p => p, StringComparer.Ordinal).ToArray();

        static AudioClip Clip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path) ?? throw new FileNotFoundException("[MK] 소리가 없다: " + path);

        static void Import(string path, AudioClipLoadType load, float quality)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            string before = EditorJsonUtility.ToJson(importer);
            importer.forceToMono = false; // 효과음은 파일이 이미 모노다. 여기서 바꾸면 크기까지 다시 맞춰진다
            importer.loadInBackground = load == AudioClipLoadType.Streaming;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = load;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = quality;
            settings.preloadAudioData = load != AudioClipLoadType.Streaming;
            importer.defaultSampleSettings = settings;
            if (EditorJsonUtility.ToJson(importer) != before) importer.SaveAndReimport();
            else EditorUtility.ClearDirty(importer);
        }

        // ---- 떠오르는 금화 ----

        static void BuildRewardPopup()
        {
            Material coin = ArtImport.Transparent(ArtImport.EnsureMaterial("FxCoin", "Universal Render Pipeline/Particles/Unlit"), 3150);
            coin.SetTexture("_BaseMap", UiArt.Coin().texture);
            var quad = new BoardGeometry.MeshBuffer();
            quad.Quad(new Vector3(-.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f), new Vector3(.5f, -.5f), Vector2.zero, Vector2.up, Vector2.one, Vector2.right);

            var root = new GameObject("RewardPopup");
            GameObject picture = PrefabBuilder.Show(root.transform, "Coin", quad.Save("fx_coin"), "FxCoin", Vector3.zero, Quaternion.identity, Vector3.one * 0.40f);
            picture.GetComponent<MeshRenderer>().receiveShadows = false;

            var text = new GameObject("Amount").AddComponent<TextMeshPro>();
            text.transform.SetParent(root.transform, false);
            text.font = UiFont.Build(out Material outlined, out _);
            text.fontSharedMaterial = outlined;
            text.text = "+0";
            text.fontSize = 4.2f;
            text.color = new Color(1f, .95f, .56f);
            text.alignment = TextAlignmentOptions.Left;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.pivot = new Vector2(0f, .5f);
            text.rectTransform.sizeDelta = new Vector2(1f, .5f);
            var renderer = text.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = 1;
            PrefabBuilder.Assign(root.AddComponent<RewardPopup>(), ("_text", text), ("_coin", picture.transform));
            PrefabBuilder.SavePrefab(root);
        }

        // ---- 입자 ----

        static ParticleSystem System(Transform root, string name, string material, int max, float gravity, out ParticleSystemRenderer renderer)
        {
            var go = new GameObject(name, typeof(ParticleSystem));
            go.transform.SetParent(root, false);
            var system = go.GetComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = max;
            main.startSpeed = 0f;
            main.gravityModifier = gravity;
            main.startRotation3D = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = system.emission; // 필요할 때만 FxDirector가 내보낸다
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = ArtImport.LoadMaterial(material);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return system;
        }

        static void Size(ParticleSystem system, params Keyframe[] keys)
        {
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(keys));
        }

        static void Fade(ParticleSystem system, params GradientAlphaKey[] alpha)
        {
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alpha);
            color.color = gradient;
        }

        static void Drag(ParticleSystem system, float drag)
        {
            ParticleSystem.LimitVelocityOverLifetimeModule limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 1000f;
            limit.drag = drag;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;
        }

        static ParticleSystem Dust(Transform root)
        {
            ParticleSystem system = System(root, "Dust", "FxDust", 220, 0f, out _);
            Size(system, new Keyframe(0f, .45f, 0f, 2.4f), new Keyframe(1f, 1.25f, .2f, 0f));
            Fade(system, new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.85f, .35f), new GradientAlphaKey(0f, 1f));
            Drag(system, 2.6f);
            return system;
        }

        static ParticleSystem Rings(Transform root)
        {
            ParticleSystem system = System(root, "Rings", "FxRing", 40, 0f, out ParticleSystemRenderer renderer);
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.maxParticleSize = 5f;
            Size(system, new Keyframe(0f, .35f, 0f, 2.2f), new Keyframe(1f, 1f, .1f, 0f));
            Fade(system, new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.7f, .4f), new GradientAlphaKey(0f, 1f));
            return system;
        }

        static ParticleSystem Sparks(Transform root)
        {
            ParticleSystem system = System(root, "Sparks", "FxSpark", 220, 0.3f, out _);
            Size(system, new Keyframe(0f, 1f), new Keyframe(1f, .15f));
            Fade(system, new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, .5f), new GradientAlphaKey(0f, 1f));
            return system;
        }

        // 각진 조각. 날아가며 구르고 끝에서 작아져 사라진다.
        static ParticleSystem Pieces(Transform root, string name, float gravity, int max)
        {
            var box = new BoardGeometry.MeshBuffer();
            Vector3[] faces = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            foreach (Vector3 n in faces)
            {
                var s = new Vector3(n.y, n.z, n.x);
                Vector3 t = Vector3.Cross(n, s);
                var size = new Vector3(.5f, .28f, .38f);
                box.Outward(Vector2.zero, Vector3.Scale(n + s + t, size), Vector3.Scale(n + s - t, size), Vector3.Scale(n - s - t, size), Vector3.Scale(n - s + t, size));
            }
            ParticleSystem system = System(root, name, "FxPiece", max, gravity, out ParticleSystemRenderer renderer);
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = box.Save("fx_piece");
            renderer.alignment = ParticleSystemRenderSpace.World;
            Size(system, new Keyframe(0f, 1f), new Keyframe(.7f, 1f), new Keyframe(1f, 0f));
            ParticleSystem.RotationOverLifetimeModule spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-9f, 9f);
            spin.y = new ParticleSystem.MinMaxCurve(-6f, 6f);
            spin.z = new ParticleSystem.MinMaxCurve(-9f, 9f);
            return system;
        }
    }
}
