using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MiniKingdom.Core;
using MiniKingdom.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MiniKingdom.EditorTools
{
    /// <summary>초원 마을 장면을 처음부터 만든다. 여러 번 실행해도 같은 장면이 나온다.</summary>
    public static class MeadowSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Meadow.unity";
        const string VolumePath = "Assets/Settings/MeadowVolume.asset";
        const string NoBloomPath = "Assets/Settings/NoBloomVolume.asset";

        const float CameraPitch = 54f;
        const float CameraFieldOfView = 32f;
        const float TableHeight = -0.75f;
        const float RoadHeight = 0.015f;
        const float RoadMeshHalfWidth = 0.60f; // 길 절반 폭 0.45에 부드러운 가장자리를 더한 값
        const int EntranceRow = 2;
        const float CastleScale = 1.06f;
        const float CastleHeight = 3.98f;
        const float CaveHalfWidth = 1.0f, CaveHeight = 1.9f;

        static MapDef Map => MeadowVillage.Map;

        [MenuItem("MiniKingdom/Build Meadow Scene")]
        public static void Build()
        {
            _models = null; // 지난 실행 뒤에 파일이 더해졌을 수 있다
            PrefabBuilder.Build();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildLight();
            BuildVolume();
            BuildBoard();
            BuildObstacles();
            BuildScenery();
            BuildEntrance();
            BuildDetails();
            BuildTableProps();
            BuildCamera();
            BuildBattle();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[MK] MeadowSceneBuilder.Build 완료");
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

        static void BuildCamera()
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
            go.AddComponent<BattleCamera>().SetFrame(FramePoints());
        }

        /// <summary>길 양쪽 가장자리와 성 전체, 적이 나오는 동굴의 문을 감싸는 점.</summary>
        static Vector3[] FramePoints()
        {
            var points = new List<Vector3>();
            for (float d = 0f; d < Map.Path.Length; d += 1f)
            {
                Vec2 p = Map.Path.PointAt(d), t = Map.Path.DirectionAt(d);
                var side = new Vector3(-t.Y, 0f, t.X) * (Map.PathHalfWidth + 0.15f);
                points.Add(new Vector3(p.X, 0f, p.Y) + side);
                points.Add(new Vector3(p.X, 0f, p.Y) - side);
            }
            Vec2 castle = Map.Obstacles[0].Center;
            float r = Map.Obstacles[0].Radius;
            foreach (float side in new[] { -0.35f, 0.35f })
                points.Add(new Vector3(castle.X + side, CastleHeight * CastleScale + 0.1f, castle.Y + 0.35f));
            points.Add(new Vector3(castle.X + r, 0f, castle.Y - r));
            points.Add(new Vector3(castle.X + r, 2f, castle.Y));
            Vector3 cave = RoadShape.PointAt(Map.Path, -RoadShape.EntranceLength), outward = RoadShape.DirectionAt(Map.Path, -RoadShape.EntranceLength, 0.05f);
            var across = new Vector3(-outward.z, 0f, outward.x) * CaveHalfWidth;
            foreach (Vector3 foot in new[] { cave + across, cave - across })
            {
                points.Add(foot);
                points.Add(foot + Vector3.up * CaveHeight);
            }
            return points.ToArray();
        }

        // ---- 전투 ----

        static void BuildBattle()
        {
            Transform Parent(string name) => new GameObject(name).transform;
            Transform enemies = Parent("Enemies"), towers = Parent("Towers"), projectiles = Parent("Projectiles"), fx = Parent("Fx");

            var bars = new GameObject("Health Bars", typeof(MeshFilter), typeof(MeshRenderer), typeof(HealthBars));
            bars.transform.SetParent(fx, false);
            var renderer = bars.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = ArtImport.LoadMaterial("HealthBar");
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            GlowLines beams = MeadowSceneBuilder.Glow(fx, "Beams");

            var battle = new GameObject("Battle", typeof(BattleRunner), typeof(BattleViews));
            PrefabBuilder.Assign(battle.GetComponent<BattleViews>(),
                ("_runner", battle.GetComponent<BattleRunner>()), ("_camera", Camera.main), ("_bars", bars.GetComponent<HealthBars>()), ("_beams", beams),
                ("_enemyParent", enemies), ("_towerParent", towers), ("_projectileParent", projectiles), ("_fxParent", fx),
                ("_enemyPrefabs", PrefabBuilder.Enemies()), ("_towerPrefabs", PrefabBuilder.Towers()),
                ("_projectilePrefabs", PrefabBuilder.Projectiles()),
                ("_firePrefab", PrefabBuilder.Load<FireView>("FirePatch")), ("_burstPrefab", PrefabBuilder.Load<BoneBurst>("BoneBurst")));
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

        // ---- 판, 길, 탁자 ----

        static void BuildBoard()
        {
            var board = new GameObject("Board").transform;
            var centres = new List<Vector2>();
            for (int row = -3; row <= 3; row++)
            {
                bool odd = row % 2 != 0;
                int first = odd || row == EntranceRow ? -5 : -4; // 적이 나오는 동굴이 설 자리로 한 칸을 더 둔다
                for (int column = first; column <= 4; column++)
                {
                    float x = column * MeadowVillage.TileWidth + (odd ? MeadowVillage.TileWidth * 0.5f : 0f);
                    float z = row * MeadowVillage.RowHeight;
                    centres.Add(new Vector2(x, z));
                    GrassTile(board, x, z, Math.Abs(column * 5 + row * 7 + column * row));
                }
            }

            Material caveDark = ArtImport.EnsureMaterial("CaveDark", "Universal Render Pipeline/Unlit");
            caveDark.SetColor("_BaseColor", new Color(.035f, .022f, .03f));

            string wood = GeneratedTextures.BuildWood();
            Material tableWood = ArtImport.EnsureLit("TableWood", wood, 0.28f);
            Material frameWood = ArtImport.EnsureLit("FrameWood", wood, 0.35f);
            frameWood.SetColor("_BaseColor", new Color(1f, .78f, .52f));

            List<Vector2> outline = BoardGeometry.Outline(centres);
            var profile = new[]
            {
                new Vector2(0.00f, -0.30f), new Vector2(0.02f, 0.06f), new Vector2(0.07f, 0.11f), new Vector2(0.27f, 0.11f),
                new Vector2(0.34f, 0.04f), new Vector2(0.36f, -0.50f), new Vector2(0.46f, -0.56f), new Vector2(0.48f, TableHeight),
            };
            Show(board, "Frame", BoardGeometry.Frame("board_frame", outline, profile, 1f / 8f), frameWood, 0f, castShadow: true);

            Material shadow = ArtImport.Transparent(ArtImport.EnsureMaterial("SoftShadow", "Universal Render Pipeline/Unlit"), 2510);
            shadow.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(GeneratedTextures.BuildSoftShadow()));
            Show(board, "Contact Shadow", BoardGeometry.Skirt("board_shadow", outline, 0.40f, 0.95f, 0f), shadow, TableHeight + 0.01f, castShadow: false);

            Material road = ArtImport.Transparent(ArtImport.EnsureLit("Road", GeneratedTextures.BuildRoad(Map.PathHalfWidth, RoadMeshHalfWidth)), 2520);
            Mesh roadMesh = BoardGeometry.Road("road", Map.Path, RoadMeshHalfWidth, extendStart: RoadShape.EntranceLength + 0.25f, extendEnd: 0.75f, height: 0f, uvLength: 4.8f);
            Show(board, "Road", roadMesh, road, RoadHeight, castShadow: false);

            Show(board, "Table", BoardGeometry.Table("table", 60f, 16f), tableWood, TableHeight, castShadow: false);
        }

        static void GrassTile(Transform board, float x, float z, int tint)
        {
            GameObject tile = Place(board, "hex_grass", x, z, 0f, 1f);
            foreach (Renderer r in tile.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = ArtImport.GrassMaterial(tint);
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static void Show(Transform parent, string name, Mesh mesh, Material material, float height, bool castShadow)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, height, 0f);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            MakeStatic(go);
        }

        // ---- 장애물: Map.Obstacles와 순서가 같다 ----

        static void BuildObstacles()
        {
            var parent = new GameObject("Obstacles").transform;
            var dressers = new Action<Transform, float>[]
            {
                Castle, HomeWithWell, HomeWithCrates,
                (t, r) => Grove(t, r, 11), (t, r) => Grove(t, r, 12), (t, r) => Grove(t, r, 13),
                (t, r) => Rocks(t, r, 0f), (t, r) => Rocks(t, r, 140f), (t, r) => Grove(t, r, 14),
            };
            if (dressers.Length != Map.Obstacles.Count)
                throw new InvalidOperationException("[MK] 장애물 장식 수가 Map.Obstacles와 다르다.");

            for (int i = 0; i < dressers.Length; i++)
            {
                Circle circle = Map.Obstacles[i];
                var root = new GameObject($"Obstacle_{i}").transform;
                root.SetParent(parent, false);
                root.position = new Vector3(circle.Center.X, 0f, circle.Center.Y);
                dressers[i](root, circle.Radius);
                MakeStatic(root.gameObject);
            }
        }

        // 성문이 길 끝을 바라본다.
        static void Castle(Transform root, float radius)
        {
            Vec2 end = Map.Path.PointAt(Map.Path.Length);
            float yaw = Mathf.Atan2(end.X - root.position.x, end.Y - root.position.z) * Mathf.Rad2Deg;
            Place(root, "building_castle_blue", 0f, 0f, yaw, CastleScale);
        }

        static void HomeWithWell(Transform root, float radius)
        {
            Place(root, "building_home_B_red", 0.10f, 0.12f, 150f, 1.15f);
            Place(root, "barrel", -0.62f, -0.18f, 0f, 1.5f);
            Place(root, "crate_A_big", -0.50f, -0.50f, 20f, 1.4f);
            Place(root, "sack", -0.22f, -0.66f, 70f, 1.8f);
        }

        static void HomeWithCrates(Transform root, float radius)
        {
            Place(root, "building_home_A_red", 0.05f, 0.08f, 205f, 1.25f);
            Place(root, "barrel", 0.58f, -0.32f, 0f, 1.4f);
            Place(root, "sack", -0.50f, -0.46f, 30f, 1.7f);
        }

        // 나무 세 그루(작은 원은 큰 나무 하나와 어린 나무 둘)를 원 안에 모은다.
        static void Grove(Transform root, float radius, int seed)
        {
            var random = new System.Random(seed);
            float turn = (float)random.NextDouble() * 360f;
            for (int i = 0; i < 3; i++)
            {
                Vector3 at = Quaternion.Euler(0f, turn + i * 120f, 0f) * Vector3.forward * radius * 0.50f;
                float scale = radius * (i == 0 ? 1.45f : 1.15f);
                Place(root, i == 1 ? "tree_single_A" : "tree_single_B", at.x, at.z, turn + i * 77f, scale);
            }
        }

        static void Rocks(Transform root, float radius, float turn)
        {
            var turned = Quaternion.Euler(0f, turn, 0f);
            void Rock(string name, float x, float z, float yaw, float scale)
            {
                Vector3 at = turned * new Vector3(x, 0f, z) * radius;
                Place(root, name, at.x, at.z, yaw + turn, scale * radius);
            }
            Rock("rock_single_E", -0.10f, 0.10f, 20f, 3.1f);
            Rock("rock_single_C", 0.48f, -0.32f, 80f, 2.3f);
            Rock("rock_single_D", -0.42f, -0.52f, 10f, 2.0f);
        }

        // ---- 놀이 범위 바깥의 풍경 ----

        static void BuildScenery()
        {
            var parent = new GameObject("Scenery").transform;

            // 뒤쪽: 산과 숲이 배경이 된다.
            Place(parent, "mountain_B_grass_trees", -9.0f, 5.45f, 0f, 1.0f);
            Place(parent, "mountain_A_grass_trees", -7.1f, 5.50f, 60f, 0.95f);
            Place(parent, "trees_A_large", -5.1f, 5.50f, 0f, 0.95f);
            Place(parent, "hills_B_trees", -3.1f, 5.40f, 180f, 1.0f);
            Place(parent, "trees_B_medium", -1.1f, 5.45f, 30f, 0.95f);
            Place(parent, "hills_A", 0.9f, 5.45f, 180f, 1.0f);
            Place(parent, "trees_A_medium", 2.9f, 5.50f, 0f, 0.95f);
            Place(parent, "building_windmill_red", 4.9f, 5.45f, 190f, 1.45f);
            Place(parent, "trees_B_large", 7.0f, 5.50f, 60f, 0.95f);
            Place(parent, "hills_C_trees", 9.0f, 5.45f, 200f, 1.0f);

            // 왼쪽
            Place(parent, "trees_B_small", -9.1f, 1.75f, 0f, 1.0f);
            Place(parent, "hills_C_trees", -9.1f, -1.75f, 90f, 0.95f);
            Place(parent, "rock_single_E", -8.5f, 0.2f, 40f, 1.5f);

            // 오른쪽
            Place(parent, "hills_A_trees", 9.15f, 1.75f, 200f, 0.9f);
            Place(parent, "trees_A_small", 9.1f, -1.75f, 0f, 1.0f);
            Place(parent, "rock_single_E", 8.5f, -0.1f, 120f, 1.5f);

            // 앞쪽: 낮은 것만 두어 길을 가리지 않는다.
            Place(parent, "trees_B_small", -9.0f, -5.45f, 0f, 1.0f);
            Place(parent, "building_grain", -5.0f, -5.35f, 0f, 0.88f);
            Place(parent, "building_grain", -3.0f, -5.35f, 60f, 0.88f);
            Place(parent, "building_grain", -1.0f, -5.35f, 120f, 0.88f);
            Place(parent, "fence_wood_straight", -5.0f, -5.35f, 0f, 1f);
            Place(parent, "fence_wood_straight", -1.0f, -5.35f, 180f, 1f);
            Place(parent, "wheelbarrow", 0.75f, -5.05f, 60f, 1.6f);
            Place(parent, "building_well_blue", 2.9f, -5.2f, 200f, 1.35f);
            Place(parent, "resource_lumber", 3.9f, -4.95f, 35f, 0.95f);
            Place(parent, "rock_single_E", 5.1f, -5.4f, 200f, 1.5f);
            Place(parent, "tree_single_B", 6.7f, -5.3f, 0f, 0.85f);
            Place(parent, "trees_A_small", 9.0f, -5.45f, 120f, 1.0f);
            MakeStatic(parent.gameObject);
        }

        // ---- 적이 나오는 동굴 ----

        /// <summary>바위산에 난 어두운 아치. 화면 쪽으로 비스듬히 돌려 세워 구멍이 보이고, 위에 큰 해골과 붉은 깃발, 횃불을 단다.</summary>
        static void BuildEntrance()
        {
            var parent = new GameObject("Entrance").transform;
            Vector3 mouth = RoadShape.PointAt(Map.Path, -RoadShape.EntranceLength);
            Vector3 outward = RoadShape.DirectionAt(Map.Path, -RoadShape.EntranceLength, 0.05f);
            parent.SetPositionAndRotation(mouth, Quaternion.LookRotation(outward));

            GameObject arch = Place(parent, "wall_straight_gate", 0f, -0.28f, 0f, 1.12f);
            PrefabUtility.UnpackPrefabInstance(arch, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (Transform door in arch.transform.Cast<Transform>().ToArray()) UnityEngine.Object.DestroyImmediate(door.gameObject);

            var dark = new BoardGeometry.MeshBuffer();
            dark.Quad(new Vector3(.62f, 0f, 0f), new Vector3(.62f, 1.06f, 0f), new Vector3(-.62f, 1.06f, 0f), new Vector3(-.62f, 0f, 0f), Black, Black, Black, Black);
            Attach(parent, "Darkness", dark.Save("cave_dark"), "CaveDark", new Vector3(0f, 0f, -0.30f), Quaternion.identity, Vector3.one);

            Attach(parent, "Skull", SkullMesh(), "Skeleton", new Vector3(0f, 1.12f, 0.16f), Quaternion.Euler(-28f, 0f, 0f), Vector3.one * 0.62f);

            Mesh flame = BoardGeometry.Flame("flame");
            foreach (float side in new[] { -1f, 1f })
            {
                Place(parent, "flag_red", side * 0.86f, 0.06f, 90f, 2.9f).transform.localPosition += Vector3.up * 1.02f;
                GameObject torch = Place(parent, "barrel", side * 0.77f, 0.25f, 0f, 1.3f);
                Attach(parent, "Flame", flame, "Flame", torch.transform.localPosition + Vector3.up * 0.24f, Quaternion.Euler(0f, side * 50f, 0f), new Vector3(.58f, .52f, .58f));
            }

            // 아치 뒤와 옆을 바위로 메워 산에 뚫린 굴처럼 보이게 한다.
            Place(parent, "mountain_A_grass_trees", -0.25f, -1.35f, 100f, 0.9f);
            Place(parent, "rock_single_E", 1.22f, -0.30f, 30f, 2.6f);
            Place(parent, "rock_single_E", -1.22f, -0.35f, 200f, 2.8f);
            MakeStatic(parent.gameObject);
        }

        static void Attach(Transform parent, string name, Mesh mesh, string material, Vector3 at, Quaternion rotation, Vector3 scale)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = ArtImport.LoadMaterial(material);
        }

        /// <summary>해골 병사의 머리만 떼어 낸 모양. 원점은 턱 아래다.</summary>
        static Mesh SkullMesh()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ArtImport.KayKitDir + "/Skeletons/Skeleton_Minion.fbx");
            GameObject model = UnityEngine.Object.Instantiate(asset);
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
                if (!part.name.EndsWith("_Head") && !part.name.EndsWith("_Jaw")) UnityEngine.Object.DestroyImmediate(part.gameObject);
            var root = new GameObject();
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = new Vector3(0f, -1.19f, 0f);
            Mesh mesh = MeshBaker.Combine(GeneratedTextures.Dir + "/skull.asset", root, out _);
            UnityEngine.Object.DestroyImmediate(root);
            return mesh;
        }

        // ---- 꽃, 풀잎, 조약돌 ----

        // 색표에서 쓰는 칸(UV)
        static readonly Vector2 LightGrass = new Vector2(.0625f, .47f);
        static readonly Vector2 DeepGrass = new Vector2(.0625f, .36f);
        static readonly Vector2 White = new Vector2(.1875f, .97f);
        static readonly Vector2 Yellow = new Vector2(.4375f, .73f);
        static readonly Vector2 Coral = new Vector2(.9375f, .46f);
        static readonly Vector2 Black = new Vector2(.0625f, .80f);
        static readonly Vector2 Stone = new Vector2(.3125f, .45f);

        static void BuildDetails()
        {
            var random = new System.Random(20);
            var mesh = new BoardGeometry.MeshBuffer();
            Vector2[] petals = { White, Yellow, Coral };
            for (int i = 0; i < 78; i++)
            {
                Vector2 patch = new Vector2(Between(random, -9.2f, 9.2f), Between(random, -5.9f, 4.7f));
                Vector2 petal = petals[random.Next(petals.Length)];
                int kind = random.Next(10);
                int count = kind < 7 ? random.Next(4, 8) : random.Next(2, 4);
                for (int k = 0; k < count; k++)
                {
                    Vector2 at = patch + new Vector2(Between(random, -.38f, .38f), Between(random, -.30f, .30f));
                    if (!IsOpenGrass(at)) continue;
                    if (kind >= 7) Pebble(mesh, random, at);
                    else if (k % 2 == 0) Flower(mesh, random, at, petal);
                    else Tuft(mesh, random, at);
                }
            }
            for (int i = 0; i < 150; i++)
            {
                Vector2 at = new Vector2(Between(random, -9.4f, 9.4f), Between(random, -5.9f, 4.9f));
                if (IsOpenGrass(at)) Tuft(mesh, random, at);
            }
            Show(null, "Meadow Details", mesh.Save("meadow_details"), ArtImport.LoadMaterial("Medieval"), 0f, castShadow: false);
        }

        static bool IsOpenGrass(Vector2 p)
        {
            var at = new Vec2(p.x, p.y);
            if (Mathf.Abs(p.x) > 9f - 0.2f && Mathf.Abs(Mathf.Repeat(p.y / MeadowVillage.RowHeight + 0.5f, 2f) - 1.5f) > 0.3f) return false;
            Vector3 mouth = RoadShape.PointAt(Map.Path, -RoadShape.EntranceLength);
            return Map.Path.DistanceTo(at) > RoadMeshHalfWidth + 0.06f
                   && Vector2.Distance(p, new Vector2(mouth.x, mouth.z)) > 1.3f
                   && Map.Obstacles.All(o => Vec2.Distance(o.Center, at) > o.Radius + 0.05f);
        }

        static float Between(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

        static Vector3 Around(Vector2 centre, float angle, float radius, float height) =>
            new Vector3(centre.x + Mathf.Cos(angle) * radius, height, centre.y + Mathf.Sin(angle) * radius);

        static void Flower(BoardGeometry.MeshBuffer mesh, System.Random random, Vector2 at, Vector2 petal)
        {
            float size = Between(random, .060f, .085f), turn = Between(random, 0f, 6f);
            Vector3 middle = new Vector3(at.x, .045f, at.y);
            for (int i = 0; i < 5; i++)
            {
                float a = turn + i * Mathf.PI * 0.4f;
                mesh.Quad(middle, Around(at, a + .45f, size * .75f, .055f), Around(at, a, size * 1.15f, .06f), Around(at, a - .45f, size * .75f, .055f),
                    petal, petal, petal, petal);
            }
            Vector2 heart = petal == Yellow ? White : Yellow;
            for (int i = 0; i < 5; i++)
            {
                float a = turn + i * Mathf.PI * 0.4f;
                mesh.Triangle(middle + Vector3.up * .03f, Around(at, a + Mathf.PI * 0.4f, size * .38f, .065f), Around(at, a, size * .38f, .065f), heart);
            }
        }

        static void Tuft(BoardGeometry.MeshBuffer mesh, System.Random random, Vector2 at)
        {
            Vector2 color = random.NextDouble() < 0.6 ? LightGrass : DeepGrass;
            int blades = random.Next(3, 6);
            for (int i = 0; i < blades; i++)
            {
                float lean = Between(random, -.06f, .06f), x = at.x + (i - blades * .5f) * .045f;
                float height = Between(random, .11f, .20f);
                mesh.Triangle(new Vector3(x - .024f, 0f, at.y), new Vector3(x + lean, height, at.y + .03f), new Vector3(x + .024f, 0f, at.y), color);
            }
        }

        static void Pebble(BoardGeometry.MeshBuffer mesh, System.Random random, Vector2 at)
        {
            float size = Between(random, .035f, .07f), turn = Between(random, 0f, 6f);
            for (int i = 0; i < 6; i++)
            {
                float a = turn + i * Mathf.PI / 3f, b = a + Mathf.PI / 3f;
                mesh.Quad(Around(at, a, size, 0f), Around(at, a, size * .6f, .035f), Around(at, b, size * .6f, .035f), Around(at, b, size, 0f), Stone, Stone, Stone, Stone);
                mesh.Triangle(Around(at, b, size * .6f, .035f), Around(at, a, size * .6f, .035f), new Vector3(at.x, .04f, at.y), Stone);
            }
        }

        // ---- 탁자 위 소품 ----

        static void BuildTableProps()
        {
            var parent = new GameObject("Table Props").transform;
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

        // ---- 공용 ----

        static Dictionary<string, string> _models;

        static GameObject Place(Transform parent, string model, float x, float z, float yaw, float scale)
        {
            if (_models == null) _models = ArtImport.ModelPaths(ArtImport.KayKitDir).ToDictionary(Path.GetFileNameWithoutExtension, p => p);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(_models[model]);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            go.transform.localPosition = new Vector3(x, 0f, z);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * asset.transform.localRotation;
            go.transform.localScale = asset.transform.localScale * scale;
            MakeStatic(go);
            return go;
        }

        static void MakeStatic(GameObject root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        }
    }
}
