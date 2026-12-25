using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MiniKingdom.Game.Tests
{
    /// <summary>한 장면에 구운 두 지도의 판. 판마다 그 지도의 길, 장애물, 물, 다리가 맞는 자리에 있는지 본다.</summary>
    public class MeadowSceneTests
    {
        const float FlatHeight = 0.25f; // 이보다 낮으면 자리를 막아 보이지 않는 작은 장식이다

        static IEnumerable<string> MapIds => MapCatalog.All.Select(m => m.Id);

        BoardSet _boards;
        string _shownWhenOpened;

        [OneTimeSetUp]
        public void OpenScene()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Meadow.unity");
            _boards = Object.FindAnyObjectByType<BoardSet>();
            _shownWhenOpened = _boards.Shown; // 다른 시험이 판을 바꾸기 전
        }

        [OneTimeTearDown]
        public void CloseScene() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);

        static MapDef MapOf(string id) => MapCatalog.Find(id).Create().Map;

        Transform Show(string id)
        {
            _boards.Show(id);
            return _boards.Root(id).transform;
        }

        [Test]
        public void Scene_has_one_board_per_map_and_shows_only_one()
        {
            Assert.That(_shownWhenOpened, Is.EqualTo(MapCatalog.All[0].Id), "저장된 장면에서는 첫 지도가 보인다");
            foreach (string id in MapIds)
            {
                Transform board = Show(id);
                Assert.That(board.name, Is.EqualTo("Board " + id));
                Assert.That(board.parent, Is.Null);
                foreach (string other in MapIds) Assert.That(_boards.Root(other).activeSelf, Is.EqualTo(other == id), other);
                Assert.That(Camera.main.GetComponent<BattleCamera>().FramePoints, Is.EqualTo(_boards.Frame(id)), "판마다 카메라 틀이 따로 있다");
            }
            Assert.That(_boards.Frame(MeadowVillage.Id), Is.Not.EqualTo(_boards.Frame(RiverBridge.Id)));
            Show(MeadowVillage.Id);
        }

        [TestCaseSource(nameof(MapIds))]
        public void Each_obstacle_is_dressed_where_the_map_blocks(string id)
        {
            MapDef map = MapOf(id);
            Transform parent = Show(id).Find("Obstacles");
            Assert.That(parent.childCount, Is.EqualTo(map.Obstacles.Count));
            for (int i = 0; i < map.Obstacles.Count; i++)
            {
                Circle circle = map.Obstacles[i];
                Transform root = parent.GetChild(i);
                Assert.That(root.position.x, Is.EqualTo(circle.Center.X).Within(1e-3f));
                Assert.That(root.position.z, Is.EqualTo(circle.Center.Y).Within(1e-3f));

                var centre = new Vector3(circle.Center.X, 0f, circle.Center.Y);
                float reach = root.GetComponentsInChildren<MeshFilter>().SelectMany(WorldVertices)
                    .Max(v => Vector3.Distance(new Vector3(v.x, 0f, v.z), centre));
                Assert.That(reach, Is.InRange(circle.Radius * 0.75f, circle.Radius * 1.15f), root.name);
            }
        }

        // 물 위와 다리는 어차피 지을 수 없으므로 물풀과 다리 난간은 높아도 된다.
        [TestCaseSource(nameof(MapIds))]
        public void Nothing_else_tall_stands_inside_the_play_area(string id)
        {
            MapDef map = MapOf(id);
            Transform board = Show(id);
            Transform obstacles = board.Find("Obstacles");
            foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>())
            {
                if (renderer.transform.IsChildOf(obstacles) || renderer.bounds.max.y < FlatHeight) continue;
                foreach (Vector3 v in WorldVertices(renderer.GetComponent<MeshFilter>()))
                {
                    bool inside = v.x > map.Min.X && v.x < map.Max.X && v.z > map.Min.Y && v.z < map.Max.Y;
                    bool wet = map.Water.Any(w => Vec2.Distance(w.Center, new Vec2(v.x, v.z)) < w.Radius);
                    bool onPath = map.Path.DistanceTo(new Vec2(v.x, v.z)) < map.PathHalfWidth + TowerCatalog.Radius;
                    Assert.That(inside && v.y > FlatHeight && !wet && !onPath, Is.False, $"{renderer.name} {v}");
                }
            }
        }

        [Test]
        public void Scene_has_the_parents_the_battle_needs()
        {
            foreach (string name in new[] { "Enemies", "Towers", "Projectiles", "Fx" })
                Assert.That(GameObject.Find(name) != null, Is.True, name);
        }

        [TestCaseSource(nameof(MapIds))]
        public void Road_mesh_follows_the_path_enemies_walk(string id)
        {
            MapDef map = MapOf(id);
            var road = Show(id).Find("Ground/Road").GetComponent<MeshFilter>();
            Vector3[] v = road.sharedMesh.vertices;
            float covered = 0f;
            Vector3 previous = Vector3.zero;
            for (int i = 0; i < v.Length; i += 2)
            {
                Vector3 centre = road.transform.TransformPoint((v[i] + v[i + 1]) * 0.5f);
                // 끝점 바깥으로 늘린 부분은 건너뛴다. 길이 되돌아 굽는 지도도 있어 가장 가까운 길 위 점으로 가린다.
                float along = Nearest(map.Path, new Vec2(centre.x, centre.z));
                if (along <= 0.02f || along >= map.Path.Length - 0.02f) continue;
                Assert.That(map.Path.DistanceTo(new Vec2(centre.x, centre.z)), Is.LessThan(0.05f), centre.ToString());
                if (covered > 0f || previous != Vector3.zero) covered += Vector3.Distance(previous, centre);
                previous = centre;
            }
            Assert.That(covered, Is.EqualTo(map.Path.Length).Within(0.3f), "길 전체를 덮어야 한다");
        }

        // 물 원마다 그 가운데와 둘레 안쪽에 물이 그려져 있다.
        [Test]
        public void Water_shows_on_every_water_circle()
        {
            MapDef map = MapOf(RiverBridge.Id);
            var river = Show(RiverBridge.Id).Find("Ground/River").GetComponent<MeshFilter>();
            Mesh mesh = river.sharedMesh;
            Vector3[] v = mesh.vertices.Select(river.transform.TransformPoint).ToArray();
            int[] t = mesh.triangles;
            Assert.That(map.Water.Count, Is.GreaterThan(10));
            foreach (Circle water in map.Water)
            for (int k = 0; k < 9; k++)
            {
                float a = k * Mathf.PI / 4f, r = k == 8 ? 0f : water.Radius * 0.6f;
                var p = new Vector2(water.Center.X + Mathf.Cos(a) * r, water.Center.Y + Mathf.Sin(a) * r);
                Assert.That(Covered(v, t, p), Is.True, $"물 원 {water.Center.X}, {water.Center.Y}의 {p}");
            }
            Assert.That(river.GetComponent<MeshRenderer>().sharedMaterial.name, Is.EqualTo("River"), "기본 물이 아니다");
            Assert.That(Show(MeadowVillage.Id).Find("Ground/River"), Is.Null, "초원에는 강이 없다");
        }

        static bool Covered(Vector3[] v, int[] t, Vector2 p)
        {
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector2 a = new Vector2(v[t[i]].x, v[t[i]].z), b = new Vector2(v[t[i + 1]].x, v[t[i + 1]].z), c = new Vector2(v[t[i + 2]].x, v[t[i + 2]].z);
                float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
                bool negative = d1 < 0f || d2 < 0f || d3 < 0f, positive = d1 > 0f || d2 > 0f || d3 > 0f;
                if (!(negative && positive)) return true;
            }
            return false;
        }

        static float Cross(Vector2 p, Vector2 a, Vector2 b) => (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);

        // 다리는 길이 강을 건너는 점에 서고, 부드럽게 다듬은 길 위에서 그 자리의 방향으로 놓인다(M14).
        [Test]
        public void Bridges_stand_on_the_path_where_it_crosses_the_river()
        {
            MapDef map = MapOf(RiverBridge.Id);
            Transform bridges = Show(RiverBridge.Id).Find("Bridges");
            Assert.That(bridges.childCount, Is.EqualTo(map.Bridges.Count));
            for (int i = 0; i < map.Bridges.Count; i++)
            {
                Transform bridge = bridges.GetChild(i);
                var at = new Vec2(bridge.position.x, bridge.position.z);
                Assert.That(map.Path.DistanceTo(at), Is.LessThan(0.01f), bridge.name + ": 길 위");
                Assert.That(Vec2.Distance(at, map.Bridges[i]), Is.LessThan(0.2f), bridge.name + ": 지도의 다리 점 가까이");
                Assert.That(map.Water.Any(w => Vec2.Distance(w.Center, at) < w.Radius), Is.True, bridge.name + ": 물 위");
                float d = Nearest(map.Path, at);
                Vec2 along = map.Path.DirectionAt(d);
                Assert.That(Vector3.Dot(bridge.forward, new Vector3(along.X, 0f, along.Y)), Is.GreaterThan(0.995f), bridge.name + ": 길 방향");
                // 다리 바닥은 물 양쪽의 뭍까지 걸친다.
                float half = bridge.GetComponentsInChildren<MeshFilter>().SelectMany(WorldVertices).Max(p => Mathf.Abs(Vector3.Dot(p - bridge.position, bridge.forward)));
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 end = bridge.position + bridge.forward * side * half;
                    Assert.That(map.Water.All(w => Vec2.Distance(w.Center, new Vec2(end.x, end.z)) > w.Radius), Is.True, $"{bridge.name} 끝 {end}");
                }
            }
        }

        static float Nearest(MapPath path, Vec2 p)
        {
            float best = 0f, distance = float.MaxValue;
            for (float d = 0f; d <= path.Length; d += 0.005f)
            {
                float gap = Vec2.Distance(path.PointAt(d), p);
                if (gap < distance) (best, distance) = (d, gap);
            }
            return best;
        }

        [Test]
        public void River_board_has_lilies_plants_and_a_watermill()
        {
            Transform board = Show(RiverBridge.Id);
            string[] models = board.GetComponentsInChildren<Transform>().Select(t => t.name).ToArray();
            foreach (string prefix in new[] { "waterlily_", "waterplant_", "building_watermill_" })
                Assert.That(models.Count(n => n.StartsWith(prefix)), Is.GreaterThan(0), prefix);
            Assert.That(models.Count(n => n.StartsWith("waterlily_")), Is.GreaterThanOrEqualTo(8), "수련은 여럿이다");
        }

        [TestCaseSource(nameof(Framings))]
        public void Whole_road_and_castle_stay_between_hud_and_cards(string id, float aspect)
        {
            MapDef map = MapOf(id);
            Transform board = Show(id);
            Camera camera = Camera.main;
            camera.aspect = aspect;
            camera.GetComponent<BattleCamera>().Fit(aspect);
            foreach (Vector3 point in RoadAndCastle(map, board).Concat(Cave(board)))
            {
                Vector3 v = camera.WorldToViewportPoint(point);
                Assert.That(v.x, Is.InRange(0f, 1f), point.ToString());
                Assert.That(v.y, Is.InRange(0.18f, 0.88f), point.ToString());
            }
        }

        static IEnumerable<object[]> Framings() =>
            from id in MapIds from aspect in new[] { 16f / 9f, 20f / 9f, 4f / 3f, 2176f / 1812f } select new object[] { id, aspect };

        static Vector3 Ground(Vec2 p) => new Vector3(p.X, 0f, p.Y);

        static IEnumerable<Vector3> RoadAndCastle(MapDef map, Transform board)
        {
            for (float d = 0f; d <= map.Path.Length; d += 0.25f)
            {
                Vec2 p = map.Path.PointAt(d), t = map.Path.DirectionAt(d);
                var side = new Vector3(-t.Y, 0f, t.X) * map.PathHalfWidth;
                yield return new Vector3(p.X, 0f, p.Y) + side;
                yield return new Vector3(p.X, 0f, p.Y) - side;
            }
            Transform castle = board.Find("Obstacles").GetChild(0);
            foreach (Vector3 v in castle.GetComponentsInChildren<MeshFilter>().SelectMany(WorldVertices)) yield return v;
        }

        // 적이 나오는 동굴의 문. 둘레의 산과 바위는 잘려도 된다.
        static IEnumerable<Vector3> Cave(Transform board)
        {
            MeshFilter[] parts = board.Find("Entrance").GetComponentsInChildren<MeshFilter>()
                .Where(m => new[] { "Darkness", "Skull", "Flame", "wall_straight_gate" }.Any(n => m.GetComponentsInParent<Transform>().Any(t => t.name == n))).ToArray();
            Assert.That(parts.Length, Is.GreaterThanOrEqualTo(5));
            return parts.SelectMany(WorldVertices);
        }

        // 회전한 모델의 bounds는 실제보다 크므로 꼭짓점으로 잰다.
        static IEnumerable<Vector3> WorldVertices(MeshFilter filter) =>
            filter.sharedMesh.vertices.Select(filter.transform.TransformPoint);
    }
}
