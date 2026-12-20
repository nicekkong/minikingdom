using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MiniKingdom.Game.Tests
{
    public class MeadowSceneTests
    {
        const float FlatHeight = 0.25f; // 이보다 낮으면 자리를 막아 보이지 않는 작은 장식이다

        static MapDef Map => MeadowVillage.Map;

        [OneTimeSetUp]
        public void OpenScene() => EditorSceneManager.OpenScene("Assets/Scenes/Meadow.unity");

        [OneTimeTearDown]
        public void CloseScene() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);

        [Test]
        public void Each_obstacle_is_dressed_where_the_map_blocks()
        {
            Transform parent = GameObject.Find("Obstacles").transform;
            Assert.That(parent.childCount, Is.EqualTo(Map.Obstacles.Count));
            for (int i = 0; i < Map.Obstacles.Count; i++)
            {
                Circle circle = Map.Obstacles[i];
                Transform root = parent.GetChild(i);
                Assert.That(root.position.x, Is.EqualTo(circle.Center.X).Within(1e-3f));
                Assert.That(root.position.z, Is.EqualTo(circle.Center.Y).Within(1e-3f));

                var centre = new Vector3(circle.Center.X, 0f, circle.Center.Y);
                float reach = root.GetComponentsInChildren<MeshFilter>().SelectMany(WorldVertices)
                    .Max(v => Vector3.Distance(new Vector3(v.x, 0f, v.z), centre));
                Assert.That(reach, Is.InRange(circle.Radius * 0.75f, circle.Radius * 1.15f), root.name);
            }
        }

        [Test]
        public void Nothing_else_tall_stands_inside_the_play_area()
        {
            Transform obstacles = GameObject.Find("Obstacles").transform;
            foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>())
            {
                if (renderer.transform.IsChildOf(obstacles) || renderer.bounds.max.y < FlatHeight) continue;
                foreach (Vector3 v in WorldVertices(renderer.GetComponent<MeshFilter>()))
                {
                    bool inside = v.x > Map.Min.X && v.x < Map.Max.X && v.z > Map.Min.Y && v.z < Map.Max.Y;
                    Assert.That(inside && v.y > FlatHeight, Is.False, $"{renderer.name} {v}");
                }
            }
        }

        [Test]
        public void Scene_has_the_parents_the_battle_needs()
        {
            foreach (string name in new[] { "Enemies", "Towers", "Projectiles", "Fx" })
                Assert.That(GameObject.Find(name) != null, Is.True, name);
        }

        [Test]
        public void Road_mesh_follows_the_path_enemies_walk()
        {
            var road = GameObject.Find("Board/Road").GetComponent<MeshFilter>();
            Vector3[] v = road.sharedMesh.vertices;
            float covered = 0f;
            Vector3 previous = Vector3.zero;
            for (int i = 0; i < v.Length; i += 2)
            {
                Vector3 centre = road.transform.TransformPoint((v[i] + v[i + 1]) * 0.5f);
                // 끝점 바깥으로 늘린 부분은 건너뛴다.
                bool beforeStart = Vector3.Dot(centre - Ground(Map.Path.PointAt(0f)), Ground(Map.Path.DirectionAt(0f))) < 0f && i < v.Length / 4;
                bool afterEnd = Vector3.Dot(centre - Ground(Map.Path.PointAt(Map.Path.Length)), Ground(Map.Path.DirectionAt(Map.Path.Length))) > 0f && i > v.Length * 3 / 4;
                if (beforeStart || afterEnd) continue;
                Assert.That(Map.Path.DistanceTo(new Vec2(centre.x, centre.z)), Is.LessThan(0.05f), centre.ToString());
                if (covered > 0f || previous != Vector3.zero) covered += Vector3.Distance(previous, centre);
                previous = centre;
            }
            Assert.That(covered, Is.EqualTo(Map.Path.Length).Within(0.3f), "길 전체를 덮어야 한다");
        }

        [TestCase(16f / 9f)]
        [TestCase(20f / 9f)]
        [TestCase(4f / 3f)]
        [TestCase(2176f / 1812f)]
        public void Whole_road_and_castle_stay_between_hud_and_cards(float aspect)
        {
            Camera camera = Camera.main;
            camera.aspect = aspect;
            camera.GetComponent<BattleCamera>().Fit(aspect);
            foreach (Vector3 point in RoadAndCastle().Concat(Cave()))
            {
                Vector3 v = camera.WorldToViewportPoint(point);
                Assert.That(v.x, Is.InRange(0f, 1f), point.ToString());
                Assert.That(v.y, Is.InRange(0.18f, 0.88f), point.ToString());
            }
        }

        static Vector3 Ground(Vec2 p) => new Vector3(p.X, 0f, p.Y);

        static IEnumerable<Vector3> RoadAndCastle()
        {
            for (float d = 0f; d <= Map.Path.Length; d += 0.25f)
            {
                Vec2 p = Map.Path.PointAt(d), t = Map.Path.DirectionAt(d);
                var side = new Vector3(-t.Y, 0f, t.X) * Map.PathHalfWidth;
                yield return new Vector3(p.X, 0f, p.Y) + side;
                yield return new Vector3(p.X, 0f, p.Y) - side;
            }
            Transform castle = GameObject.Find("Obstacles").transform.GetChild(0);
            foreach (Vector3 v in castle.GetComponentsInChildren<MeshFilter>().SelectMany(WorldVertices)) yield return v;
        }

        // 적이 나오는 동굴의 문. 둘레의 산과 바위는 잘려도 된다.
        static IEnumerable<Vector3> Cave()
        {
            MeshFilter[] parts = GameObject.Find("Entrance").GetComponentsInChildren<MeshFilter>()
                .Where(m => new[] { "Darkness", "Skull", "Flame", "wall_straight_gate" }.Any(n => m.GetComponentsInParent<Transform>().Any(t => t.name == n))).ToArray();
            Assert.That(parts.Length, Is.GreaterThanOrEqualTo(5));
            return parts.SelectMany(WorldVertices);
        }

        // 회전한 모델의 bounds는 실제보다 크므로 꼭짓점으로 잰다.
        static IEnumerable<Vector3> WorldVertices(MeshFilter filter) =>
            filter.sharedMesh.vertices.Select(filter.transform.TransformPoint);
    }
}
