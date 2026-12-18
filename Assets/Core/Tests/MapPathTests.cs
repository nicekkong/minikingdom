using NUnit.Framework;

namespace MiniKingdom.Core.Tests
{
    public class MapPathTests
    {
        static MapPath L() => new MapPath(new[] { new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 5) });

        [Test] public void Length_sums_segments() => Assert.AreEqual(15f, L().Length, 1e-4);

        [Test]
        public void PointAt_turns_the_corner()
        {
            var p = L().PointAt(12);
            Assert.AreEqual(10f, p.X, 1e-4);
            Assert.AreEqual(2f, p.Y, 1e-4);
        }

        [Test]
        public void PointAt_clamps()
        {
            Assert.AreEqual(0f, L().PointAt(-5).X, 1e-4);
            Assert.AreEqual(5f, L().PointAt(99).Y, 1e-4);
        }

        [Test] public void DistanceTo_uses_nearest_segment() => Assert.AreEqual(2f, L().DistanceTo(new Vec2(5, 2)), 1e-4);
    }
}
