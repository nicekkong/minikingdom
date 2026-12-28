using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;

namespace MiniKingdom.Game.Tests
{
    public class TowerInfoTests
    {
        [Test]
        public void Every_kind_has_a_role_and_a_good_against(
            [ValueSource(typeof(TowerCatalog), nameof(TowerCatalog.Kinds))] TowerKind kind)
        {
            string role = Strings.TowerRole(kind);
            Assert.That(role, Is.Not.Empty);
            Assert.That(role.Length, Is.LessThanOrEqualTo(26));
            Assert.That(Strings.GoodAgainst(kind), Is.Not.Empty);
            Assert.That(TowerCatalog.Kinds.Select(Strings.TowerRole), Is.Unique);
        }

        [Test]
        public void Good_against_lines_are_exact()
        {
            Assert.AreEqual("빠른 도적", Strings.GoodAgainst(TowerKind.Archer));
            Assert.AreEqual("몰려오는 병사", Strings.GoodAgainst(TowerKind.Catapult));
            Assert.AreEqual("해골 방패병", Strings.GoodAgainst(TowerKind.Magic)); // 적은 '해골 방패병', 훈련소 갈래 A는 '방패병'
            Assert.AreEqual("달려오는 적을 붙잡아요", Strings.GoodAgainst(TowerKind.Barracks));
            Assert.AreEqual("해골 왕과 빠른 적", Strings.GoodAgainst(TowerKind.Frost));
            Assert.AreEqual("공격하지 않아요. 일찍 지을수록 이득", Strings.GoodAgainst(TowerKind.Mine));
            Assert.AreEqual("좋은 상대", Strings.GoodAgainstLabel);
            Assert.AreEqual("끌어서 판 위에 놓으세요", Strings.DragToPlace);
        }

        [Test]
        public void Rows_follow_the_catalog()
        {
            TowerStats archer = TowerCatalog.Stats(TowerKind.Archer, Tier.Base);
            var rows = TowerInfo.Rows(TowerKind.Archer);
            CollectionAssert.AreEqual(new[] { "공격력", "사거리", "공격 빠르기" }, rows.Select(r => r.Label));
            CollectionAssert.AreEqual(
                new[] { Strings.Stat(archer.Damage), Strings.Stat(archer.Range), Strings.PerSecond(1f / archer.Interval) },
                rows.Select(r => r.Value));
            Assert.AreEqual("1초에 1.4번", rows[2].Value);

            TowerStats frost = TowerCatalog.Stats(TowerKind.Frost, Tier.Base);
            rows = TowerInfo.Rows(TowerKind.Frost);
            CollectionAssert.AreEqual(new[] { "감속", "사거리" }, rows.Select(r => r.Label));
            CollectionAssert.AreEqual(new[] { Strings.Ratio(frost.Slow), Strings.Stat(frost.Range) }, rows.Select(r => r.Value));

            rows = TowerInfo.Rows(TowerKind.Mine);
            CollectionAssert.AreEqual(new[] { "웨이브 금화" }, rows.Select(r => r.Label));
            Assert.AreEqual(Strings.Stat(TowerCatalog.Stats(TowerKind.Mine, Tier.Base).Income), rows[0].Value);
        }

        [Test]
        public void Rows_never_divide_by_zero(
            [ValueSource(typeof(TowerCatalog), nameof(TowerCatalog.Kinds))] TowerKind kind)
        {
            foreach (var row in TowerInfo.Rows(kind))
            {
                Assert.That(row.Value, Does.Not.Contain("∞").And.Not.Contain("NaN").And.Not.Contain("Infinity"));
            }
        }
    }
}
