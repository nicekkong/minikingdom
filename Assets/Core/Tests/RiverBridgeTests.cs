using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace MiniKingdom.Core.Tests
{
    public class RiverBridgeTests
    {
        const float Step = 0.1f;

        static MapDef Map => RiverBridge.Map;

        static IEnumerable<Vec2> PathSamples()
        {
            for (float d = 0f; d <= Map.Path.Length; d += Step) yield return Map.Path.PointAt(d);
        }

        static bool InWater(Vec2 p) => Map.Water.Any(w => Vec2.Distance(p, w.Center) < w.Radius);

        [Test]
        public void River_path_length_is_32_to_42() =>
            Assert.That(Map.Path.Length, Is.InRange(32f, 42f));

        [Test]
        public void River_fits_16_to_22_towers()
        {
            List<Circle> towers = TestBattles.TowerSpots(Map);
            TestContext.WriteLine($"타워 {towers.Count}기");
            Assert.That(towers.Count, Is.InRange(16, 22));
        }

        [Test]
        public void River_shares_the_meadow_bounds()
        {
            Assert.AreEqual(MeadowVillage.Map.Min, Map.Min);
            Assert.AreEqual(MeadowVillage.Map.Max, Map.Max);
            Assert.Less(Map.Path.PointAt(0f).X, 0f, "입구는 왼쪽");
            Assert.Greater(Map.Path.PointAt(Map.Path.Length).X, 0f, "성은 오른쪽");
        }

        [Test]
        public void Water_is_refused_as_in_water()
        {
            // 길에서 멀고 판 안에 온전히 들어가는 물 자리를 모두 확인한다.
            List<Circle> open = Map.Water.Where(w =>
                Map.Path.DistanceTo(w.Center) >= Map.PathHalfWidth + TowerCatalog.Radius &&
                System.Math.Abs(w.Center.Y) <= Map.Max.Y - TowerCatalog.Radius).ToList();
            Assert.IsNotEmpty(open);
            foreach (Circle w in open)
                Assert.AreEqual(PlacementResult.InWater, Placement.Check(Map, w.Center, TowerCatalog.Radius, null),
                    $"물 ({w.Center.X}, {w.Center.Y})");
        }

        [Test]
        public void River_reaches_from_the_top_edge_to_the_bottom_edge()
        {
            Assert.IsTrue(Map.Water.Any(w => w.Center.Y + w.Radius >= Map.Max.Y));
            Assert.IsTrue(Map.Water.Any(w => w.Center.Y - w.Radius <= Map.Min.Y));
        }

        [Test]
        public void Path_crosses_water_exactly_at_the_two_bridges()
        {
            var runs = new List<List<Vec2>>();
            bool wet = false;
            foreach (Vec2 p in PathSamples())
            {
                bool now = InWater(p);
                if (now && !wet) runs.Add(new List<Vec2>());
                if (now) runs[runs.Count - 1].Add(p);
                wet = now;
            }

            Assert.AreEqual(2, Map.Bridges.Count);
            Assert.AreEqual(2, runs.Count);
            foreach (Vec2 bridge in Map.Bridges)
                Assert.AreEqual(1, runs.Count(run => run.Any(p => Vec2.Distance(p, bridge) <= 0.5f)),
                    $"다리 ({bridge.X}, {bridge.Y})");
        }

        [Test]
        public void Obstacles_and_water_stay_off_the_path_except_bridges()
        {
            foreach (Circle o in Map.Obstacles)
                Assert.GreaterOrEqual(Map.Path.DistanceTo(o.Center), Map.PathHalfWidth + o.Radius,
                    $"장애물 ({o.Center.X}, {o.Center.Y})이 길을 덮는다.");

            List<Vec2> dry = PathSamples().Where(p => Map.Bridges.All(b => Vec2.Distance(p, b) > 1.2f)).ToList();
            foreach (Circle w in Map.Water)
                Assert.GreaterOrEqual(dry.Min(p => Vec2.Distance(p, w.Center)), Map.PathHalfWidth + w.Radius,
                    $"물 ({w.Center.X}, {w.Center.Y})이 길을 덮는다.");
        }

        [Test]
        public void Catalog_lists_meadow_then_river()
        {
            CollectionAssert.AreEqual(new[] { "meadow-village", "river-bridge" }, MapCatalog.All.Select(m => m.Id));
            foreach (MapInfo info in MapCatalog.All)
            {
                Assert.IsNotEmpty(info.Name);
                Assert.AreEqual(info.Id, info.Create().Map.Id);
                Assert.AreSame(info, MapCatalog.Find(info.Id));
            }
        }

        [Test]
        public void Unknown_map_id_finds_nothing()
        {
            Assert.IsNull(MapCatalog.Find("lava-cave"));
            Assert.IsNull(MapCatalog.Find(null));
        }
    }
}
