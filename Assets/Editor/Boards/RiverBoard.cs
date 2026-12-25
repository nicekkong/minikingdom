using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;
using MiniKingdom.Game;
using UnityEngine;
using static MiniKingdom.EditorTools.BoardKit;

namespace MiniKingdom.EditorTools
{
    /// <summary>
    /// '강과 다리' 판. 강 두 줄기가 판을 위아래로 가로지르고(R13), 길은 나무 다리 두 개로 가운데 섬을 지난다.
    /// 물은 지도의 물 원을 잇는 띠로 그려 물 원이 있는 곳에는 늘 물이 보인다. 물가에는 수련, 물풀, 돌, 풀잎을 흩고 위쪽 물가에 물레방아를 둔다.
    /// </summary>
    static class RiverBoard
    {
        const float WaterHalfWidth = 0.56f; // 물 원 반지름 0.6 안쪽까지는 물이다
        const float BankWidth = 0.16f;
        const float MeshHalfWidth = 0.98f;  // 둑 바깥으로 풀밭에 스며드는 그늘까지
        const float RiverHeight = 0.008f;   // 길(0.015)보다 낮다
        const float BoardEdge = 6.4f;       // 강이 테두리 밑으로 들어가는 곳
        const float BridgeHalfLength = 0.98f, BridgeHalfWidth = 0.64f;

        static MapDef Map => RiverBridge.Map;

        /// <summary>판을 board 아래에 만들고 카메라가 담을 점을 돌려준다.</summary>
        public static Vector3[] Build(Transform board)
        {
            Transform ground = Ground(board, Map, "road_river", roadSmoothing: 0.08f); // 굽이가 좁아 덜 다듬는다
            List<MapPath> arms = Arms();
            Water(ground, arms);
            Bridges(board);
            Obstacles(board, Map,
                Castle(Map), HomeWithWell(25f), HomeWithCrates(-20f),
                Grove(21), Grove(22), Grove(23), Grove(24), Grove(25),
                Grove(26), Rocks(60f), Rocks(200f));
            var random = new System.Random(31);
            WaterLife(board, arms, random);
            Scenery(board);
            Entrance(board, Map);
            var details = new BoardGeometry.MeshBuffer();
            Banks(details, arms, random);
            Details(board, Map, "river_details", 37, p => arms.All(a => a.DistanceTo(new Vec2(p.x, p.y)) > MeshHalfWidth - 0.05f) && !NearBridge(p, 0.5f), details);
            return FramePoints(Map);
        }

        // ---- 물 ----

        /// <summary>물 원의 가운데를 잇고 위아래로 테두리 밑까지 늘인 두 줄기. 물 원은 줄기마다 아래에서 위로 놓여 있다.</summary>
        static List<MapPath> Arms()
        {
            var arms = new List<MapPath>();
            foreach (IGrouping<bool, Circle> arm in Map.Water.GroupBy(w => w.Center.X > 0f))
            {
                List<Vec2> centres = arm.Select(w => w.Center).OrderBy(c => c.Y).ToList();
                Vec2 bottom = centres[0], top = centres[centres.Count - 1];
                centres.Insert(0, new Vec2(bottom.X, -BoardEdge));
                centres.Add(new Vec2(top.X, BoardEdge));
                arms.Add(new MapPath(Smooth(centres, 6)));
            }
            return arms;
        }

        // Catmull-Rom: 모든 점을 지난다.
        static List<Vec2> Smooth(IReadOnlyList<Vec2> points, int steps)
        {
            var result = new List<Vec2>();
            for (int i = 0; i + 1 < points.Count; i++)
            {
                Vec2 b = points[i], c = points[i + 1];
                Vec2 a = i > 0 ? points[i - 1] : b * 2f - c;
                Vec2 d = i + 2 < points.Count ? points[i + 2] : c * 2f - b;
                for (int k = 0; k < steps; k++)
                {
                    float t = k / (float)steps;
                    result.Add(0.5f * (b * 2f + (c - a) * t + (a * 2f - b * 5f + c * 4f - d) * (t * t) + (b * 3f - a - c * 3f + d) * (t * t * t)));
                }
            }
            result.Add(points[points.Count - 1]);
            return result;
        }

        static void Water(Transform ground, List<MapPath> arms)
        {
            Material river = ArtImport.Transparent(ArtImport.EnsureLit("River", GeneratedTextures.BuildRiver(WaterHalfWidth, BankWidth, MeshHalfWidth), 0.55f), 2515);
            Show(ground, "River", BoardGeometry.Ribbons("river_water", arms, MeshHalfWidth, 0f, 3.4f), river, RiverHeight, castShadow: false);
        }

        // ---- 다리 ----

        // 지도의 다리 점은 다듬기 전 길 위의 점이라 실제 길에서 조금 비켜 있다(M14). 가장 가까운 길 위 점에 그 자리의 방향으로 놓는다.
        static void Bridges(Transform board)
        {
            Transform parent = Group(board, "Bridges");
            Mesh mesh = BridgeMesh();
            for (int i = 0; i < Map.Bridges.Count; i++)
            {
                float d = Nearest(Map.Path, Map.Bridges[i]);
                Vec2 at = Map.Path.PointAt(d), along = Map.Path.DirectionAt(d);
                Transform bridge = Group(parent, $"Bridge_{i}");
                bridge.SetPositionAndRotation(new Vector3(at.X, 0f, at.Y), Quaternion.LookRotation(new Vector3(along.X, 0f, along.Y)));
                Show(bridge, "Planks", mesh, ArtImport.LoadMaterial("Medieval"), 0f, castShadow: true);
                MakeStatic(bridge.gameObject);
            }
        }

        static float Nearest(MapPath path, Vec2 p)
        {
            float best = 0f, distance = float.MaxValue;
            for (float d = 0f; d <= path.Length; d += 0.002f)
            {
                float gap = Vec2.Distance(path.PointAt(d), p);
                if (gap < distance) (best, distance) = (d, gap);
            }
            return best;
        }

        static bool NearBridge(Vector2 p, float margin) =>
            Map.Bridges.Any(b => Vector2.Distance(p, new Vector2(b.X, b.Y)) < BridgeHalfLength + margin);

        static readonly Vector2 PlankLight = new Vector2(.6875f, .93f), PlankDark = new Vector2(.6875f, .83f);
        static readonly Vector2 Beam = new Vector2(.8125f, .80f), Post = new Vector2(.8125f, .76f);

        /// <summary>
        /// 낮게 휜 나무 다리. 적이 그대로 걸어 건너도 발이 묻히지 않을 만큼 바닥이 낮다(가운데 0.07).
        /// 앞쪽(+z)이 길이 나아가는 방향이고, 난간은 길 폭 바깥에 선다.
        /// </summary>
        static Mesh BridgeMesh()
        {
            var b = new BoardGeometry.MeshBuffer();
            var random = new System.Random(4);
            float Arch(float z) => 0.022f + 0.048f * (1f - z * z / (BridgeHalfLength * BridgeHalfLength));
            const int planks = 12;
            float pitch = BridgeHalfLength * 2f / planks;
            for (int i = 0; i < planks; i++)
            {
                float z = -BridgeHalfLength + pitch * (i + 0.5f);
                float jitter = Between(random, -0.03f, 0.03f), tilt = Between(random, -2.5f, 2.5f);
                float slope = Mathf.Atan2(Arch(z + 0.01f) - Arch(z - 0.01f), 0.02f) * Mathf.Rad2Deg;
                Box(b, new Vector3(jitter, Arch(z) - 0.016f, z), new Vector3(BridgeHalfWidth * 2f - 0.02f + jitter, 0.034f, pitch - 0.022f),
                    Quaternion.Euler(-slope, tilt, 0f), i % 3 == 1 ? PlankDark : PlankLight);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (BridgeHalfWidth + 0.02f);
                // 다리 바닥 옆을 받치는 들보
                for (int k = 0; k < 2; k++)
                {
                    float z0 = -BridgeHalfLength + k * BridgeHalfLength, z1 = z0 + BridgeHalfLength;
                    Beam3(b, new Vector3(x, Arch(z0) - 0.03f, z0), new Vector3(x, Arch(z1) - 0.03f, z1), 0.05f, 0.05f, Beam);
                }
                // 기둥 셋과 그 사이 난간
                float[] posts = { -BridgeHalfLength + 0.06f, 0f, BridgeHalfLength - 0.06f };
                foreach (float z in posts)
                    Box(b, new Vector3(x, Arch(z) + 0.09f, z), new Vector3(0.075f, 0.24f, 0.075f), Quaternion.Euler(0f, Between(random, -6f, 6f), 0f), Post);
                for (int k = 0; k + 1 < posts.Length; k++)
                    Beam3(b, new Vector3(x, Arch(posts[k]) + 0.17f, posts[k]), new Vector3(x, Arch(posts[k + 1]) + 0.17f, posts[k + 1]), 0.04f, 0.045f, Beam);
            }
            return b.Save("bridge");
        }

        // 두 점을 잇는 각진 막대
        static void Beam3(BoardGeometry.MeshBuffer b, Vector3 from, Vector3 to, float width, float height, Vector2 uv) =>
            Box(b, (from + to) * 0.5f, new Vector3(width, height, Vector3.Distance(from, to)), Quaternion.LookRotation(to - from), uv);

        /// <summary>밑면이 없는 상자. 면이 모두 바깥을 본다.</summary>
        static void Box(BoardGeometry.MeshBuffer b, Vector3 centre, Vector3 size, Quaternion rotation, Vector2 uv)
        {
            Vector3 P(float x, float y, float z) => centre + rotation * Vector3.Scale(new Vector3(x, y, z), size * 0.5f);
            var faces = new[]
            {
                (Vector3.up, new[] { P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1) }),
                (Vector3.right, new[] { P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1) }),
                (Vector3.left, new[] { P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1) }),
                (Vector3.forward, new[] { P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1) }),
                (Vector3.back, new[] { P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1) }),
            };
            foreach ((Vector3 normal, Vector3[] c) in faces)
            {
                bool facing = Vector3.Dot(Vector3.Cross(c[1] - c[0], c[2] - c[0]), rotation * normal) > 0f;
                if (facing) b.Quad(c[0], c[1], c[2], c[3], uv, uv, uv, uv);
                else b.Quad(c[3], c[2], c[1], c[0], uv, uv, uv, uv);
            }
        }

        // ---- 물풀, 수련, 물레방아 ----

        /// <summary>
        /// 수련은 물 원 안쪽의 잔잔한 곳에 두세 장씩, 키 큰 물풀은 물 원 가운데 가까이에만 둔다(물 위는 어차피 지을 수 없다).
        /// 다리 밑과 그 앞뒤는 비운다.
        /// </summary>
        static void WaterLife(Transform board, List<MapPath> arms, System.Random random)
        {
            Transform parent = Group(board, "Water Life");
            string[] lilies = { "waterlily_A", "waterlily_B" }, reeds = { "waterplant_B", "waterplant_C" };
            int index = 0;
            foreach (Circle water in Map.Water)
            {
                var centre = new Vector2(water.Center.X, water.Center.Y);
                index++;
                if (NearBridge(centre, 0.15f)) continue;
                int kind = random.Next(4);
                if (kind <= 1 || index % 4 == 0)
                {
                    // 수련 무리
                    float angle = Between(random, 0f, Mathf.PI * 2f), reach = Between(random, 0.08f, 0.28f);
                    Vector2 at = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach;
                    int count = random.Next(2, 4);
                    for (int k = 0; k < count; k++)
                    {
                        Vector2 leaf = at + new Vector2(Between(random, -0.16f, 0.16f), Between(random, -0.13f, 0.13f));
                        Place(parent, lilies[random.Next(2)], leaf.x, leaf.y, Between(random, 0f, 360f), Between(random, 1.5f, 2.3f)).transform.localPosition += Vector3.up * 0.012f;
                    }
                }
                if (kind == 2 || kind == 3 && index % 3 == 0)
                {
                    // 물가 쪽으로 치우친 물풀 한두 포기
                    float side = random.NextDouble() < 0.5 ? -1f : 1f;
                    Vector2 at = centre + new Vector2(side * Between(random, 0.16f, 0.26f), Between(random, -0.12f, 0.12f));
                    Place(parent, reeds[random.Next(2)], at.x, at.y, Between(random, 0f, 360f), Between(random, 1.7f, 2.3f));
                    if (random.NextDouble() < 0.6)
                        Place(parent, "waterplant_A", at.x + Between(random, -0.12f, 0.12f), at.y + Between(random, 0.05f, 0.15f), Between(random, 0f, 360f), Between(random, 1.8f, 2.4f));
                }
                if (kind == 3 && index % 3 != 0)
                    Place(parent, "rock_single_C", centre.x + Between(random, -0.2f, 0.2f), centre.y + Between(random, -0.15f, 0.15f), Between(random, 0f, 360f), Between(random, 0.55f, 0.8f));
            }

            // 판 위아래 끝, 놀이 범위 바깥의 물에는 더 마음껏 둔다.
            foreach (MapPath arm in arms)
            foreach (float end in new[] { 0.35f, arm.Length - 0.35f })
            {
                Vec2 p = arm.PointAt(end);
                for (int k = 0; k < 3; k++)
                    Place(parent, lilies[k % 2], p.X + Between(random, -0.3f, 0.3f), p.Y + Between(random, -0.25f, 0.25f), Between(random, 0f, 360f), Between(random, 1.6f, 2.4f)).transform.localPosition += Vector3.up * 0.012f;
                Place(parent, reeds[random.Next(2)], p.X + Between(random, 0.3f, 0.45f) * Side(random), p.Y, Between(random, 0f, 360f), 2.4f);
            }
            MakeStatic(parent.gameObject);
        }

        static float Side(System.Random random) => random.NextDouble() < 0.5 ? -1f : 1f;

        /// <summary>둑을 따라 풀잎과 조약돌을 촘촘히 흩어 물가와 풀밭의 경계를 흐린다.</summary>
        static void Banks(BoardGeometry.MeshBuffer details, List<MapPath> arms, System.Random random)
        {
            foreach (MapPath arm in arms)
            for (float d = 0.2f; d < arm.Length - 0.2f; d += Between(random, 0.10f, 0.22f))
            {
                Vec2 p = arm.PointAt(d), t = arm.DirectionAt(d);
                foreach (float side in new[] { -1f, 1f })
                {
                    float out_ = Between(random, WaterHalfWidth + BankWidth * 0.6f, MeshHalfWidth - 0.08f);
                    var at = new Vector2(p.X - t.Y * side * out_, p.Y + t.X * side * out_);
                    if (NearBridge(at, 0.1f) || Map.Path.DistanceTo(new Vec2(at.x, at.y)) < RoadMeshHalfWidth) continue;
                    if (Map.Obstacles.Any(o => Vec2.Distance(o.Center, new Vec2(at.x, at.y)) < o.Radius)) continue;
                    if (random.NextDouble() < 0.22) Pebble(details, random, at, Between(random, 1f, 1.6f));
                    else Tuft(details, random, at, Between(random, 1.0f, 1.2f)); // 0.25보다 낮아 자리를 막아 보이지 않는다
                }
            }
        }

        // ---- 놀이 범위 바깥의 풍경 ----

        static void Scenery(Transform board)
        {
            Transform parent = Group(board, "Scenery");

            // 뒤쪽: 강이 언덕 사이로 흘러나온다. 강 자리(x = ±3)는 비운다.
            Place(parent, "mountain_B_grass_trees", -9.0f, 5.45f, 30f, 1.0f);
            Place(parent, "trees_A_large", -7.0f, 5.50f, 40f, 0.95f);
            Place(parent, "hills_B_trees", -5.0f, 5.45f, 160f, 0.95f);
            Place(parent, "building_watermill_red", -2.75f, 5.35f, 90f, 1.3f); // 바퀴가 왼쪽 강물에 잠긴다
            Place(parent, "trees_B_medium", 0.4f, 5.55f, 10f, 0.9f);
            Place(parent, "hills_A", 1.2f, 5.95f, 200f, 0.8f);
            Place(parent, "mountain_A_grass_trees", 5.0f, 5.45f, 250f, 1.0f);
            Place(parent, "trees_B_large", 7.1f, 5.50f, 120f, 0.95f);
            Place(parent, "hills_C_trees", 9.0f, 5.45f, 20f, 1.0f);

            // 왼쪽
            Place(parent, "trees_A_small", -9.1f, 1.75f, 60f, 1.0f);
            Place(parent, "hills_A_trees", -9.1f, -1.75f, 120f, 0.9f);
            Place(parent, "rock_single_D", -8.5f, 0.3f, 40f, 1.8f);

            // 오른쪽
            Place(parent, "trees_B_small", 9.15f, 1.75f, 200f, 1.0f);
            Place(parent, "hills_B_trees", 9.1f, -1.75f, 300f, 0.85f);
            Place(parent, "rock_single_E", 8.5f, -0.1f, 220f, 1.4f);

            // 앞쪽: 낮은 것만 둔다. 강가에는 나루터처럼 상자와 통을 쌓는다.
            Place(parent, "trees_B_small", -9.0f, -5.45f, 40f, 1.0f);
            Place(parent, "building_grain", -6.4f, -5.35f, 30f, 0.88f);
            Place(parent, "fence_wood_straight", -6.4f, -5.35f, 0f, 1f);
            Place(parent, "wheelbarrow", -4.75f, -5.15f, 110f, 1.6f);
            Place(parent, "crate_A_big", -1.95f, -4.95f, 15f, 1.5f);
            Place(parent, "barrel", -1.6f, -5.3f, 0f, 1.5f);
            Place(parent, "sack", -2.15f, -5.4f, 80f, 1.8f);
            Place(parent, "building_grain", 0.4f, -5.35f, 90f, 0.88f);
            Place(parent, "resource_lumber", 1.65f, -5.05f, 70f, 0.95f);
            Place(parent, "building_well_blue", 4.6f, -5.2f, 160f, 1.35f);
            Place(parent, "tree_single_A", 6.0f, -5.4f, 0f, 0.9f);
            Place(parent, "rock_single_C", 7.2f, -5.1f, 50f, 1.6f);
            Place(parent, "trees_A_small", 9.0f, -5.45f, 300f, 1.0f);
            MakeStatic(parent.gameObject);
        }
    }
}
