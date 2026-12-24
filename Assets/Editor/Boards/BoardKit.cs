using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MiniKingdom.Core;
using MiniKingdom.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniKingdom.EditorTools
{
    /// <summary>
    /// 두 지도의 판이 함께 쓰는 조각: 잔디 타일과 테두리, 길, 적이 나오는 동굴, 장애물 장식, 꽃과 풀잎.
    /// 판은 모두 "Board {지도 id}" 아래에 만들고, 지도가 다른 부분만 MeadowBoard와 RiverBoard가 정한다.
    /// </summary>
    static class BoardKit
    {
        public const float TableHeight = -0.75f;
        const float RoadHeight = 0.015f;
        public const float RoadMeshHalfWidth = 0.60f; // 길 절반 폭 0.45에 부드러운 가장자리를 더한 값
        const int EntranceRow = 2;
        const float CastleScale = 1.06f;
        const float CastleHeight = 3.98f;
        const float CaveHalfWidth = 1.0f, CaveHeight = 1.9f;

        // 색표에서 쓰는 칸(UV)
        public static readonly Vector2 LightGrass = new Vector2(.0625f, .47f);
        public static readonly Vector2 DeepGrass = new Vector2(.0625f, .36f);
        public static readonly Vector2 White = new Vector2(.1875f, .97f);
        public static readonly Vector2 Yellow = new Vector2(.4375f, .73f);
        public static readonly Vector2 Coral = new Vector2(.9375f, .46f);
        public static readonly Vector2 Black = new Vector2(.0625f, .80f);
        public static readonly Vector2 Stone = new Vector2(.3125f, .45f);

        static Dictionary<string, string> _models;
        static Mesh _skull;

        /// <summary>판을 만들기 전에 부른다. 지난 실행 뒤에 파일이 더해졌을 수 있다.</summary>
        public static void Reset()
        {
            _models = null;
            _skull = null;
        }

        public static Transform Group(Transform parent, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        // ---- 판, 길 ----

        /// <summary>잔디 타일, 나무 테두리, 그림자, 길. 두 지도는 타일 배치가 같고 길만 다르다.</summary>
        public static Transform Ground(Transform board, MapDef map, string roadMesh, float roadSmoothing = 0.28f)
        {
            Transform ground = Group(board, "Ground");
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
                    GrassTile(ground, x, z, Math.Abs(column * 5 + row * 7 + column * row));
                }
            }

            string wood = GeneratedTextures.BuildWood();
            Material frameWood = ArtImport.EnsureLit("FrameWood", wood, 0.35f);
            frameWood.SetColor("_BaseColor", new Color(1f, .78f, .52f));

            List<Vector2> outline = BoardGeometry.Outline(centres);
            var profile = new[]
            {
                new Vector2(0.00f, -0.30f), new Vector2(0.02f, 0.06f), new Vector2(0.07f, 0.11f), new Vector2(0.27f, 0.11f),
                new Vector2(0.34f, 0.04f), new Vector2(0.36f, -0.50f), new Vector2(0.46f, -0.56f), new Vector2(0.48f, TableHeight),
            };
            Show(ground, "Frame", BoardGeometry.Frame("board_frame", outline, profile, 1f / 8f), frameWood, 0f, castShadow: true);

            Material shadow = ArtImport.Transparent(ArtImport.EnsureMaterial("SoftShadow", "Universal Render Pipeline/Unlit"), 2510);
            shadow.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(GeneratedTextures.BuildSoftShadow()));
            Show(ground, "Contact Shadow", BoardGeometry.Skirt("board_shadow", outline, 0.40f, 0.95f, 0f), shadow, TableHeight + 0.01f, castShadow: false);

            Material road = ArtImport.Transparent(ArtImport.EnsureLit("Road", GeneratedTextures.BuildRoad(map.PathHalfWidth, RoadMeshHalfWidth)), 2520);
            Mesh mesh = BoardGeometry.Road(roadMesh, map.Path, RoadMeshHalfWidth, extendStart: RoadShape.EntranceLength + 0.25f, extendEnd: 0.75f, height: 0f, uvLength: 4.8f, smoothing: roadSmoothing);
            Show(ground, "Road", mesh, road, RoadHeight, castShadow: false);
            return ground;
        }

        static void GrassTile(Transform parent, float x, float z, int tint)
        {
            GameObject tile = Place(parent, "hex_grass", x, z, 0f, 1f);
            foreach (Renderer r in tile.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = ArtImport.GrassMaterial(tint);
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // ---- 장애물: map.Obstacles와 순서가 같다 ----

        public static void Obstacles(Transform board, MapDef map, params Action<Transform, float>[] dressers)
        {
            if (dressers.Length != map.Obstacles.Count)
                throw new InvalidOperationException($"[MK] {map.Id}: 장애물 장식 수가 Map.Obstacles와 다르다.");
            Transform parent = Group(board, "Obstacles");
            for (int i = 0; i < dressers.Length; i++)
            {
                Circle circle = map.Obstacles[i];
                Transform root = Group(parent, $"Obstacle_{i}");
                root.position = new Vector3(circle.Center.X, 0f, circle.Center.Y);
                dressers[i](root, circle.Radius);
                MakeStatic(root.gameObject);
            }
        }

        /// <summary>성문이 길 끝을 바라본다.</summary>
        public static Action<Transform, float> Castle(MapDef map) => (root, radius) =>
        {
            Vec2 end = map.Path.PointAt(map.Path.Length);
            float yaw = Mathf.Atan2(end.X - root.position.x, end.Y - root.position.z) * Mathf.Rad2Deg;
            Place(root, "building_castle_blue", 0f, 0f, yaw, CastleScale);
        };

        /// <summary>우물 곁의 집. 반지름 0.9에 맞춘 배치를 원 크기대로 늘린다. turn은 집 전체를 돌리는 각도다.</summary>
        public static Action<Transform, float> HomeWithWell(float turn = 0f) => (root, radius) =>
        {
            float k = radius / 0.9f;
            Item(root, "building_home_B_red", 0.10f, 0.12f, 150f, 1.15f, k, turn);
            Item(root, "barrel", -0.62f, -0.18f, 0f, 1.5f, k, turn);
            Item(root, "crate_A_big", -0.50f, -0.50f, 20f, 1.4f, k, turn);
            Item(root, "sack", -0.22f, -0.66f, 70f, 1.8f, k, turn);
        };

        /// <summary>상자를 쌓아 둔 집. 반지름 0.8에 맞춘 배치를 원 크기대로 늘린다.</summary>
        public static Action<Transform, float> HomeWithCrates(float turn = 0f) => (root, radius) =>
        {
            float k = radius / 0.8f;
            Item(root, "building_home_A_red", 0.05f, 0.08f, 205f, 1.25f, k, turn);
            Item(root, "barrel", 0.58f, -0.32f, 0f, 1.4f, k, turn);
            Item(root, "sack", -0.50f, -0.46f, 30f, 1.7f, k, turn);
        };

        static void Item(Transform root, string model, float x, float z, float yaw, float scale, float k, float turn)
        {
            Vector3 at = Quaternion.Euler(0f, turn, 0f) * new Vector3(x, 0f, z) * k;
            Place(root, model, at.x, at.z, yaw + turn, scale * k);
        }

        /// <summary>나무 세 그루(작은 원은 큰 나무 하나와 어린 나무 둘)를 원 안에 모은다.</summary>
        public static Action<Transform, float> Grove(int seed) => (root, radius) =>
        {
            var random = new System.Random(seed);
            float turn = (float)random.NextDouble() * 360f;
            for (int i = 0; i < 3; i++)
            {
                Vector3 at = Quaternion.Euler(0f, turn + i * 120f, 0f) * Vector3.forward * radius * 0.50f;
                float scale = radius * (i == 0 ? 1.45f : 1.15f);
                Place(root, i == 1 ? "tree_single_A" : "tree_single_B", at.x, at.z, turn + i * 77f, scale);
            }
        };

        public static Action<Transform, float> Rocks(float turn) => (root, radius) =>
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
        };

        // ---- 적이 나오는 동굴 ----

        /// <summary>바위산에 난 어두운 아치. 화면 쪽으로 비스듬히 돌려 세워 구멍이 보이고, 위에 큰 해골과 붉은 깃발, 횃불을 단다.</summary>
        public static void Entrance(Transform board, MapDef map)
        {
            Transform parent = Group(board, "Entrance");
            Vector3 mouth = RoadShape.PointAt(map.Path, -RoadShape.EntranceLength);
            Vector3 outward = RoadShape.DirectionAt(map.Path, -RoadShape.EntranceLength, 0.05f);
            parent.SetPositionAndRotation(mouth, Quaternion.LookRotation(outward));

            GameObject arch = Place(parent, "wall_straight_gate", 0f, -0.28f, 0f, 1.12f);
            PrefabUtility.UnpackPrefabInstance(arch, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (Transform door in arch.transform.Cast<Transform>().ToArray()) UnityEngine.Object.DestroyImmediate(door.gameObject);

            Material caveDark = ArtImport.EnsureMaterial("CaveDark", "Universal Render Pipeline/Unlit");
            caveDark.SetColor("_BaseColor", new Color(.035f, .022f, .03f));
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

        /// <summary>해골 병사의 머리만 떼어 낸 모양. 원점은 턱 아래다. 한 번 만들어 두 판이 함께 쓴다.</summary>
        static Mesh SkullMesh()
        {
            if (_skull != null) return _skull;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ArtImport.KayKitDir + "/Skeletons/Skeleton_Minion.fbx");
            GameObject model = UnityEngine.Object.Instantiate(asset);
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
                if (!part.name.EndsWith("_Head") && !part.name.EndsWith("_Jaw")) UnityEngine.Object.DestroyImmediate(part.gameObject);
            var root = new GameObject();
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = new Vector3(0f, -1.19f, 0f);
            _skull = MeshBaker.Combine(GeneratedTextures.Dir + "/skull.asset", root, out _);
            UnityEngine.Object.DestroyImmediate(root);
            return _skull;
        }

        /// <summary>길 양쪽 가장자리와 성 전체, 적이 나오는 동굴의 문을 감싸는 점. 카메라가 이 점을 모두 담는다.</summary>
        public static Vector3[] FramePoints(MapDef map)
        {
            var points = new List<Vector3>();
            for (float d = 0f; d < map.Path.Length; d += 1f)
            {
                Vec2 p = map.Path.PointAt(d), t = map.Path.DirectionAt(d);
                var side = new Vector3(-t.Y, 0f, t.X) * (map.PathHalfWidth + 0.15f);
                points.Add(new Vector3(p.X, 0f, p.Y) + side);
                points.Add(new Vector3(p.X, 0f, p.Y) - side);
            }
            Vec2 castle = map.Obstacles[0].Center;
            float r = map.Obstacles[0].Radius;
            foreach (float side in new[] { -0.35f, 0.35f })
                points.Add(new Vector3(castle.X + side, CastleHeight * CastleScale + 0.1f, castle.Y + 0.35f));
            points.Add(new Vector3(castle.X + r, 0f, castle.Y - r));
            points.Add(new Vector3(castle.X + r, 2f, castle.Y));
            Vector3 cave = RoadShape.PointAt(map.Path, -RoadShape.EntranceLength), outward = RoadShape.DirectionAt(map.Path, -RoadShape.EntranceLength, 0.05f);
            var across = new Vector3(-outward.z, 0f, outward.x) * CaveHalfWidth;
            foreach (Vector3 foot in new[] { cave + across, cave - across })
            {
                points.Add(foot);
                points.Add(foot + Vector3.up * CaveHeight);
            }
            return points.ToArray();
        }

        // ---- 꽃, 풀잎, 조약돌 ----

        /// <summary>
        /// 판 위 빈 풀밭에 꽃 무리와 풀잎, 조약돌을 흩는다. open은 그 자리가 비었는지 알려 준다.
        /// 판 가장자리, 길, 동굴 앞, 장애물은 여기서 거르고, 지도마다 다른 것(물가 등)은 open이 거른다.
        /// </summary>
        public static void Details(Transform board, MapDef map, string mesh, int seed, Func<Vector2, bool> open, BoardGeometry.MeshBuffer extra = null)
        {
            var random = new System.Random(seed);
            var buffer = extra ?? new BoardGeometry.MeshBuffer();
            Vector2[] petals = { White, Yellow, Coral };
            bool Open(Vector2 p) => IsOpenGrass(map, p) && open(p);
            for (int i = 0; i < 78; i++)
            {
                Vector2 patch = new Vector2(Between(random, -9.2f, 9.2f), Between(random, -5.9f, 4.7f));
                Vector2 petal = petals[random.Next(petals.Length)];
                int kind = random.Next(10);
                int count = kind < 7 ? random.Next(4, 8) : random.Next(2, 4);
                for (int k = 0; k < count; k++)
                {
                    Vector2 at = patch + new Vector2(Between(random, -.38f, .38f), Between(random, -.30f, .30f));
                    if (!Open(at)) continue;
                    if (kind >= 7) Pebble(buffer, random, at);
                    else if (k % 2 == 0) Flower(buffer, random, at, petal);
                    else Tuft(buffer, random, at);
                }
            }
            for (int i = 0; i < 150; i++)
            {
                Vector2 at = new Vector2(Between(random, -9.4f, 9.4f), Between(random, -5.9f, 4.9f));
                if (Open(at)) Tuft(buffer, random, at);
            }
            Show(board, "Details", buffer.Save(mesh), ArtImport.LoadMaterial("Medieval"), 0f, castShadow: false);
        }

        static bool IsOpenGrass(MapDef map, Vector2 p)
        {
            var at = new Vec2(p.x, p.y);
            if (Mathf.Abs(p.x) > 9f - 0.2f && Mathf.Abs(Mathf.Repeat(p.y / MeadowVillage.RowHeight + 0.5f, 2f) - 1.5f) > 0.3f) return false;
            Vector3 mouth = RoadShape.PointAt(map.Path, -RoadShape.EntranceLength);
            return map.Path.DistanceTo(at) > RoadMeshHalfWidth + 0.06f
                   && Vector2.Distance(p, new Vector2(mouth.x, mouth.z)) > 1.3f
                   && map.Obstacles.All(o => Vec2.Distance(o.Center, at) > o.Radius + 0.05f);
        }

        public static float Between(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

        static Vector3 Around(Vector2 centre, float angle, float radius, float height) =>
            new Vector3(centre.x + Mathf.Cos(angle) * radius, height, centre.y + Mathf.Sin(angle) * radius);

        public static void Flower(BoardGeometry.MeshBuffer mesh, System.Random random, Vector2 at, Vector2 petal)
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

        public static void Tuft(BoardGeometry.MeshBuffer mesh, System.Random random, Vector2 at, float tall = 1f)
        {
            Vector2 color = random.NextDouble() < 0.6 ? LightGrass : DeepGrass;
            int blades = random.Next(3, 6);
            for (int i = 0; i < blades; i++)
            {
                float lean = Between(random, -.06f, .06f), x = at.x + (i - blades * .5f) * .045f;
                float height = Between(random, .11f, .20f) * tall;
                mesh.Triangle(new Vector3(x - .024f, 0f, at.y), new Vector3(x + lean, height, at.y + .03f), new Vector3(x + .024f, 0f, at.y), color);
            }
        }

        public static void Pebble(BoardGeometry.MeshBuffer mesh, System.Random random, Vector2 at, float scale = 1f)
        {
            float size = Between(random, .035f, .07f) * scale, turn = Between(random, 0f, 6f);
            for (int i = 0; i < 6; i++)
            {
                float a = turn + i * Mathf.PI / 3f, b = a + Mathf.PI / 3f;
                mesh.Quad(Around(at, a, size, 0f), Around(at, a, size * .6f, .035f * scale), Around(at, b, size * .6f, .035f * scale), Around(at, b, size, 0f), Stone, Stone, Stone, Stone);
                mesh.Triangle(Around(at, b, size * .6f, .035f * scale), Around(at, a, size * .6f, .035f * scale), new Vector3(at.x, .04f * scale, at.y), Stone);
            }
        }

        // ---- 공용 ----

        public static GameObject Place(Transform parent, string model, float x, float z, float yaw, float scale)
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

        public static GameObject Show(Transform parent, string name, Mesh mesh, Material material, float height, bool castShadow)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, height, 0f);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            MakeStatic(go);
            return go;
        }

        public static void Attach(Transform parent, string name, Mesh mesh, string material, Vector3 at, Quaternion rotation, Vector3 scale)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = ArtImport.LoadMaterial(material);
        }

        public static void MakeStatic(GameObject root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        }
    }
}
