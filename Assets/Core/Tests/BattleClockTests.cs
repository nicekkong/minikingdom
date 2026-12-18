using NUnit.Framework;

namespace MiniKingdom.Core.Tests
{
    public class BattleClockTests
    {
        [Test]
        public void Clock_accumulates()
        {
            var c = new BattleClock();
            Assert.AreEqual(0, c.Advance(0.01f, 1));
            Assert.AreEqual(1, c.Advance(0.01f, 1));
        }

        [Test] public void Clock_double_speed() => Assert.AreEqual(4, new BattleClock().Advance(2.01f / 60f, 2));

        [Test]
        public void Clock_drops_long_gap()
        {
            var c = new BattleClock();
            Assert.AreEqual(8, c.Advance(30f, 1));
            Assert.AreEqual(0, c.Advance(0f, 1));
        }
    }
}
