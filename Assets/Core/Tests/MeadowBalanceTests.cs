using System.Collections.Generic;
using NUnit.Framework;

namespace MiniKingdom.Core.Tests
{
    public class MeadowBalanceTests
    {
        static BotOrder Archer(float x, float y) => BotOrder.Place(TowerKind.Archer, x, y);
        static BotOrder Catapult(float x, float y) => BotOrder.Place(TowerKind.Catapult, x, y);
        static BotOrder Up(int tower, Tier tier) => BotOrder.Upgrade(tower, tier);

        static BotOrder[] MixedBuild(Tier archerBranch, Tier catapultBranch) => new[]
        {
            Archer(-0.5f, 1.6f),
            Catapult(-2.0f, -1.0f),
            Up(0, Tier.Reinforced),
            Up(1, Tier.Reinforced),
            Archer(-2.1f, -2.3f),
            Up(0, archerBranch),
            Up(1, catapultBranch),
            Up(2, Tier.Reinforced),
            Catapult(2.2f, -1.0f),
            Up(3, Tier.Reinforced),
        };

        // 기본 궁수만 늘리는 배치 세 가지. 모두 길 두 줄을 함께 덮는 자리를 쓴다.
        static readonly BotOrder[][] ArcherSpam =
        {
            // 0: 일찍 부를 때 가장 잘 버틴 배치(150가지 탐색)
            new[]
            {
                Archer(0f, 1.7f), Archer(-2.1f, -1.2f), Archer(-2.2f, -2.3f), Archer(0.8f, 2.5f), Archer(0.9f, 1.0f),
                Archer(2.3f, -1.2f), Archer(-3.2f, -1.5f), Archer(-0.1f, -1.8f), Archer(-1.2f, 1.7f), Archer(3.4f, -0.9f),
                Archer(1.6f, -2.1f), Archer(1.7f, 1.8f), Archer(-2.5f, 1.7f), Archer(0.9f, -1.2f), Archer(3.1f, -2.0f),
            },
            // 1: 카운트다운을 기다릴 때 가장 잘 버틴 배치(150가지 탐색)
            new[]
            {
                Archer(0f, 1.7f), Archer(-2.3f, -1.5f), Archer(1.0f, 1.1f), Archer(1.2f, 2.2f), Archer(2.0f, -1.4f),
                Archer(-0.1f, -1.8f), Archer(2.9f, -0.7f), Archer(-1.1f, 2.1f), Archer(-3.0f, -2.4f), Archer(0.9f, -1.2f),
                Archer(-2.2f, 1.7f), Archer(-0.9f, 1.0f), Archer(-3.4f, -1.2f), Archer(1.1f, -2.3f), Archer(3.2f, -1.8f),
            },
            // 2: 윗길과 가운뎃길 사이에 두 줄로 모은 배치
            new[]
            {
                Archer(1.4f, 1.15f), Archer(1.4f, 2.3f), Archer(0.2f, 1.15f), Archer(0.2f, 2.3f), Archer(-1.0f, 1.15f),
                Archer(-1.0f, 2.3f), Archer(-2.2f, 1.15f), Archer(-2.2f, 2.3f), Archer(-3.4f, 1.15f), Archer(-3.4f, 2.3f),
                Archer(3.8f, 2.8f), Archer(4.2f, 1.7f), Archer(3.6f, 0.4f), Archer(2.4f, -1.2f), Archer(1.2f, -1.2f),
            },
        };

        static BattleResult Play(IEnumerable<BotOrder> orders, bool callEarly = true)
        {
            var all = new List<BotOrder>(orders);
            if (!callEarly) all.Insert(0, BotOrder.KeepCountdown());
            BattleResult result = Bot.Play(MeadowVillage.CreateSlice(), all);
            TestContext.WriteLine(result);
            return result;
        }

        // ---- 지도 ----

        [Test]
        public void Path_length_is_30_to_40() =>
            Assert.That(MeadowVillage.Map.Path.Length, Is.InRange(30f, 40f));

        [Test]
        public void Obstacles_stay_off_the_path()
        {
            MapDef map = MeadowVillage.Map;
            foreach (Circle o in map.Obstacles)
                Assert.GreaterOrEqual(map.Path.DistanceTo(o.Center), map.PathHalfWidth + o.Radius,
                    $"장애물 ({o.Center.X}, {o.Center.Y})이 길을 덮는다.");
        }

        [Test]
        public void At_least_25_towers_fit()
        {
            MapDef map = MeadowVillage.Map;
            var towers = new List<Circle>();
            for (float y = map.Min.Y; y <= map.Max.Y; y += 0.1f)
                for (float x = map.Min.X; x <= map.Max.X; x += 0.1f)
                    if (Placement.Check(map, new Vec2(x, y), TowerCatalog.Radius, towers) == PlacementResult.Ok)
                        towers.Add(new Circle(new Vec2(x, y), TowerCatalog.Radius));
            TestContext.WriteLine($"타워 {towers.Count}기");
            Assert.GreaterOrEqual(towers.Count, 25);
        }

        // ---- 밸런스 ----

        [Test]
        public void Doing_nothing_loses_or_bleeds() =>
            Assert.AreEqual(BattleState.Lost, Play(new BotOrder[0]).State);

        // 첫 웨이브는 길가 어디든 궁수 두 기면 막는다. 길 한 줄만 닿는 나쁜 자리에서는 몇 마리 새는 것까지 봐준다.
        [TestCase(-7.2f, 2.2f, -4f, 2.2f)]
        [TestCase(-6f, -0.8f, -6f, -1.9f)]
        [TestCase(0f, 1.7f, 1.2f, 1.7f)]
        [TestCase(0f, -1.7f, 1.2f, -1.7f)]
        [TestCase(4.2f, 1.7f, 4.2f, 2.8f)]
        [TestCase(4f, -1.2f, 6f, -2f)]
        public void First_wave_falls_to_two_base_archers(float x1, float y1, float x2, float y2)
        {
            BattleConfig slice = MeadowVillage.CreateSlice();
            var firstWave = new BattleConfig(slice.Map, new[] { slice.Waves[0] }, slice.Enemies, slice.StartGold, slice.StartLives);
            BattleResult r = Bot.Play(firstWave, new[] { Archer(x1, y1), Archer(x2, y2) });
            TestContext.WriteLine(r);
            Assert.AreEqual(2, r.OrdersDone);
            Assert.AreEqual(BattleState.Won, r.State);
            Assert.GreaterOrEqual(r.LivesLeft, 15);
        }

        [Test]
        public void Mixed_build_wins(
            [Values(Tier.BranchA, Tier.BranchB)] Tier archerBranch,
            [Values(Tier.BranchA, Tier.BranchB)] Tier catapultBranch,
            [Values] bool callEarly)
        {
            BattleResult r = Play(MixedBuild(archerBranch, catapultBranch), callEarly);
            Assert.AreEqual(BattleState.Won, r.State);
            Assert.GreaterOrEqual(r.LivesLeft, callEarly ? 12 : 16);
        }

        [Test]
        public void Base_archers_only_is_not_flawless([Values(0, 1, 2)] int layout)
        {
            BattleResult r = PlaySpam(layout, callEarly: true);
            Assert.IsTrue(r.State == BattleState.Lost || r.LivesLeft < 20, r.ToString());
        }

        // 보통 플레이(카운트다운을 기다림)에서 섞어 짓기의 하한 16과 뚜렷이 벌어져야 한다.
        [Test]
        public void Base_archers_only_loses_or_keeps_at_most_8_lives_in_normal_play([Values(0, 1, 2)] int layout)
        {
            BattleResult r = PlaySpam(layout, callEarly: false);
            Assert.IsTrue(r.State == BattleState.Lost || r.LivesLeft <= 8, r.ToString());
        }

        static BattleResult PlaySpam(int layout, bool callEarly)
        {
            BotOrder[] orders = ArcherSpam[layout];
            BattleResult r = Play(orders, callEarly);
            // 지시가 남아 있으면 금화가 모이는 대로 모두 쓴 것이다.
            Assert.Less(r.OrdersDone, orders.Length, "지시가 모자라 금화를 놀렸다.");
            return r;
        }

        // 웨이브를 일찍 부르지 않는 보통 플레이어 기준이다.
        [Test]
        public void Slice_lasts_3_to_6_minutes(
            [Values(Tier.BranchA, Tier.BranchB)] Tier archerBranch,
            [Values(Tier.BranchA, Tier.BranchB)] Tier catapultBranch) =>
            Assert.That(Play(MixedBuild(archerBranch, catapultBranch), callEarly: false).Seconds, Is.InRange(180f, 360f));
    }
}
