using NUnit.Framework;

namespace MiniKingdom.Core.Tests
{
    public class PlacementTests
    {
        static MapDef Map() => new MapDef(
            "test",
            new MapPath(new[] { new Vec2(0, 0), new Vec2(10, 0) }),
            0.45f,
            new Vec2(0, -4),
            new Vec2(10, 4),
            new[] { new Circle(new Vec2(5, 3), 0.8f) });

        [TestCase(5f, 1.1f, PlacementResult.Ok)]
        [TestCase(5f, 0.9f, PlacementResult.OnPath)]
        [TestCase(5f, 2.0f, PlacementResult.Blocked)]
        [TestCase(5f, -3.8f, PlacementResult.OutOfBounds)]
        public void Check(float x, float y, PlacementResult expected) =>
            Assert.AreEqual(expected, Placement.Check(Map(), new Vec2(x, y), 0.55f, new Circle[0]));

        [Test]
        public void Towers_may_touch_but_not_overlap()
        {
            var t = new[] { new Circle(new Vec2(5, -2), 0.55f) };
            Assert.AreEqual(PlacementResult.OverlapsTower, Placement.Check(Map(), new Vec2(6.0f, -2), 0.55f, t));
            Assert.AreEqual(PlacementResult.Ok, Placement.Check(Map(), new Vec2(6.11f, -2), 0.55f, t));
        }

        [Test]
        public void Exact_contact_is_allowed()
        {
            // 길: 거리 1.0 = 0.45 + 0.55, 경계: y = -3.45, 타워끼리: 거리 1.1
            Assert.AreEqual(PlacementResult.Ok, Placement.Check(Map(), new Vec2(5, 1.0f), 0.55f, new Circle[0]));
            Assert.AreEqual(PlacementResult.Ok, Placement.Check(Map(), new Vec2(5, -3.45f), 0.55f, new Circle[0]));
            Assert.AreEqual(PlacementResult.Ok, Placement.Check(Map(), new Vec2(0.55f, -2), 0.55f, new Circle[0]));
            Assert.AreEqual(PlacementResult.Ok, Placement.Check(Map(), new Vec2(2, 1.0f + 1.1f), 0.55f,
                new[] { new Circle(new Vec2(2, 1.0f), 0.55f) }));
        }

        [Test]
        public void Checks_in_enum_order()
        {
            // 범위 밖이면서 길 위: OutOfBounds가 먼저
            Assert.AreEqual(PlacementResult.OutOfBounds, Placement.Check(Map(), new Vec2(-1, 0), 0.55f, new Circle[0]));
        }
    }
}
