using System.IO;
using MiniKingdom.Core;
using MiniKingdom.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static MiniKingdom.EditorTools.BoardKit;

namespace MiniKingdom.EditorTools
{
    /// <summary>
    /// 전투 장면을 처음부터 만든다. 여러 번 실행해도 같은 장면이 나온다.
    /// 지도마다 판 하나("Board {지도 id}")를 굽고 BoardSet이 그중 하나만 켠다. 빛, 탁자, 카메라, 전투는 함께 쓴다.
    /// </summary>
    public static class SceneBuilder
    {
        /// <summary>시험과 빌드가 이 경로를 쓴다. 지도가 둘이 되어도 이름은 그대로 둔다.</summary>
        public const string ScenePath = "Assets/Scenes/Meadow.unity";
        const string VolumePath = "Assets/Settings/MeadowVolume.asset";
        const string NoBloomPath = "Assets/Settings/NoBloomVolume.asset";

        const float CameraPitch = 54f;
        const float CameraFieldOfView = 32f;

        [MenuItem("MiniKingdom/Build Scene")]
        public static void Build()
        {
            BoardKit.Reset();
            PrefabBuilder.Build();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildLight();
            BuildVolume();
            BuildTable();
            var boards = new[]
            {
                Board(MeadowVillage.Id, MeadowBoard.Build),
                Board(RiverBridge.Id, RiverBoard.Build),
            };
            BattleCamera camera = BuildCamera(boards[0].Frame);
            BattleRunner runner = BuildBattle();
            var set = new GameObject("Board Set").AddComponent<BoardSet>();
            set.Set(runner, camera, boards);
            foreach (BoardSet.Board board in boards) board.Root.SetActive(board == boards[0]);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[MK] SceneBuilder.Build 완료");
        }

        static BoardSet.Board Board(string mapId, System.Func<Transform, Vector3[]> build)
        {
            if (MapCatalog.Find(mapId) == null) throw new System.ArgumentException("[MK] 모르는 지도: " + mapId);
            var root = new GameObject("Board " + mapId);
            Vector3[] frame = build(root.transform);
            return new BoardSet.Board { MapId = mapId, Root = root, Frame = frame };
        }

        // ---- 빛과 화면 효과 ----

        static void BuildLight()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.5f;
            sun.color = new Color(1f, .88f, .72f);
            sun.transform.rotation = Quaternion.Euler(48f, -38f, 0f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .75f;
            RenderSettings.sun = sun;

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.50f, .60f, .78f);
            RenderSettings.ambientEquatorColor = new Color(.42f, .44f, .50f);
            RenderSettings.ambientGroundColor = new Color(.28f, .26f, .24f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 0f;
        }

        static void BuildVolume()
        {
            VolumeProfile profile = Profile(VolumePath);
            var bloom = Effect<Bloom>(profile);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.35f);
            bloom.scatter.Override(0.55f);
            Effect<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
            var color = Effect<ColorAdjustments>(profile);
            color.postExposure.Override(0.22f);
            color.contrast.Override(8f);
            color.saturation.Override(4f);
            var vignette = Effect<Vignette>(profile);
            vignette.intensity.Override(0.28f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(new Color(.10f, .05f, .02f));
            EditorUtility.SetDirty(profile);

            var volume = new GameObject("Post Processing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            // 낮은 화질에서만 켜져 Bloom을 덮어쓴다.
            VolumeProfile plain = Profile(NoBloomPath);
            Effect<Bloom>(plain).intensity.Override(0f);
            EditorUtility.SetDirty(plain);
            var noBloom = new GameObject("No Bloom").AddComponent<Volume>();
            noBloom.isGlobal = true;
            noBloom.priority = 1f;
            noBloom.sharedProfile = plain;
            noBloom.enabled = false;
            PrefabBuilder.Assign(volume.gameObject.AddComponent<GraphicsQuality>(), ("_noBloom", noBloom));
        }

        static VolumeProfile Profile(string path)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        static T Effect<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T effect)) return effect;
            effect = profile.Add<T>();
            effect.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(effect, profile);
            return effect;
        }

        static BattleCamera BuildCamera(Vector3[] frame)
        {
            var go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            go.transform.rotation = Quaternion.Euler(CameraPitch, 0f, 0f);
            var camera = go.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.16f, .09f, .05f);
            camera.fieldOfView = CameraFieldOfView;
            camera.nearClipPlane = 1f;
            camera.farClipPlane = 80f;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.renderShadows = true;
            var battleCamera = go.AddComponent<BattleCamera>();
            battleCamera.SetFrame(frame);
            return battleCamera;
        }

        // ---- 전투 ----

        static BattleRunner BuildBattle()
        {
            Transform Parent(string name) => new GameObject(name).transform;
            Transform enemies = Parent("Enemies"), towers = Parent("Towers"), projectiles = Parent("Projectiles"), fx = Parent("Fx"), heroes = Parent("Heroes"), soldiers = Parent("Soldiers");

            var bars = new GameObject("Health Bars", typeof(MeshFilter), typeof(MeshRenderer), typeof(HealthBars));
            bars.transform.SetParent(fx, false);
            var renderer = bars.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = ArtImport.LoadMaterial("HealthBar");
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            GlowLines beams = Glow(fx, "Beams");

            var battle = new GameObject("Battle", typeof(BattleRunner), typeof(BattleViews));
            PrefabBuilder.Assign(battle.GetComponent<BattleViews>(),
                ("_runner", battle.GetComponent<BattleRunner>()), ("_camera", Camera.main), ("_bars", bars.GetComponent<HealthBars>()), ("_beams", beams),
                ("_enemyParent", enemies), ("_towerParent", towers), ("_projectileParent", projectiles), ("_fxParent", fx), ("_heroParent", heroes), ("_soldierParent", soldiers),
                ("_enemyPrefabs", PrefabBuilder.Enemies()), ("_towerPrefabs", PrefabBuilder.Towers()),
                ("_projectilePrefabs", PrefabBuilder.Projectiles()),
                ("_firePrefab", PrefabBuilder.Load<FireView>("FirePatch")), ("_burstPrefab", PrefabBuilder.Load<BoneBurst>("BoneBurst")),
                ("_heroPrefabs", HeroPrefabs.Heroes()), ("_soldierPrefabs", BarracksPrefabs.Soldiers()));
            return battle.GetComponent<BattleRunner>();
        }

        /// <summary>번개 줄과 광선을 그리는 빛나는 띠 묶음.</summary>
        internal static GlowLines Glow(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(GlowLines));
            go.transform.SetParent(parent, false);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = ArtImport.LoadMaterial("FxBeam");
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go.GetComponent<GlowLines>();
        }

        // ---- 두 판이 함께 놓이는 탁자와 그 위 소품 ----

        static void BuildTable()
        {
            var parent = new GameObject("Table").transform;
            string wood = GeneratedTextures.BuildWood();
            Material tableWood = ArtImport.EnsureLit("TableWood", wood, 0.28f);
            Show(parent, "Table Top", BoardGeometry.Table("table", 60f, 16f), tableWood, TableHeight, castShadow: false);

            Mesh die = BoardGeometry.Die("die", White, new Vector2(.8125f, .40f));
            Material material = ArtImport.LoadMaterial("Medieval");
            Die(parent, die, material, new Vector2(-11.5f, 0.7f), 0.95f, Quaternion.Euler(0f, 24f, 0f));
            Die(parent, die, material, new Vector2(-12.7f, 2.2f), 0.95f, Quaternion.Euler(90f, -38f, 0f));

            // 아직 놓지 않은 여분 타일
            for (int i = 0; i < 3; i++)
            {
                GameObject tile = Place(parent, "hex_grass", 12.9f + i * .07f, 2.3f - i * .05f, 12f + i * 17f, 0.95f);
                tile.transform.localScale = Vector3.Scale(tile.transform.localScale, new Vector3(1f, .30f, 1f));
                tile.transform.localPosition += Vector3.up * (TableHeight + 0.29f * (i + 1));
                foreach (Renderer r in tile.GetComponentsInChildren<Renderer>()) r.sharedMaterial = ArtImport.GrassMaterial(i);
            }
            MakeStatic(parent.gameObject);
        }

        static void Die(Transform parent, Mesh mesh, Material material, Vector2 at, float size, Quaternion rotation)
        {
            var go = new GameObject("Die", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(at.x, TableHeight + size * 0.5f, at.y);
            go.transform.localRotation = rotation;
            go.transform.localScale = Vector3.one * size;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            MakeStatic(go);
        }
    }
}
