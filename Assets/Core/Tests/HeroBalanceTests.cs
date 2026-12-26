using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace MiniKingdom.Core.Tests
{
    /// <summary>영웅을 넣은 밸런스. 영웅은 도움이 되지만 너무 적은 구성으로 판을 깨게 하지 않는다.</summary>
    public class HeroBalanceTests
    {
        const string Meadow = MeadowVillage.Id, River = RiverBridge.Id;

        static MapInfo Map(string id) => MapCatalog.Find(id);
        static Vec2 Spot(string map) => map == Meadow ? BalanceBuilds.MeadowHeroSpot : BalanceBuilds.RiverHeroSpot;
        static BotOrder[] Deepest(string map) =>
            map == Meadow ? BalanceBuilds.MeadowArchers("searched") : BalanceBuilds.RiverArchers("searched");

        static BattleResult Play(string map, BotOrder[] orders, bool early)
        {
            var all = new List<BotOrder>(orders);
            if (!early) all.Insert(0, BotOrder.KeepCountdown());
            return Bot.Play(Map(map).Create(), all);
        }

        // 웨이브마다 잃은 목숨. [0]은 첫 웨이브 전, [w]는 w웨이브가 시작된 뒤 다음 웨이브 전까지다.
        static int[] LivesLostPerWave(List<BattleEvent> events, int waves)
        {
            var lost = new int[waves + 1];
            int wave = 0;
            foreach (BattleEvent e in events)
            {
                if (e.Type == BattleEventType.WaveStarted) wave = e.Id;
                if (e.Type == BattleEventType.EnemyLeaked) lost[wave] += (int)e.Amount;
            }
            return lost;
        }

        // 고른 길목과, 길 시작부터 3마다 고른 자리들.
        static List<Vec2> SpotsAlongPath(string map)
        {
            MapPath path = Map(map).Create().Map.Path;
            var spots = new List<Vec2> { Spot(map) };
            for (float d = 1f; d < path.Length - 0.5f; d += 3f) spots.Add(path.PointAt(d));
            return spots;
        }

        // 궁수만으로 가장 깊이 간 순서(R14가 지키는 것) 맨 앞에 영웅을 부른다. 자리는 고른 길목과 길을 따라 3마다다.
        [Test]
        public void Archers_and_a_hero_cannot_win(
            [Values(Meadow, River)] string map, [Values] HeroKind hero, [Values] bool early)
        {
            var results = new ConcurrentBag<(Vec2 Spot, BattleResult Result)>();
            Parallel.ForEach(SpotsAlongPath(map), spot =>
                results.Add((spot, Play(map, BalanceBuilds.WithHero(Deepest(map), 0, hero, spot), early))));

            var best = results.OrderByDescending(r => r.Result.LivesLeft).ThenByDescending(r => r.Result.Seconds).First();
            TestContext.WriteLine($"{map} {hero} {(early ? "일찍 부름" : "기다림")}: 자리 {results.Count}곳, 가장 오래 버틴 곳 " +
                                  $"({best.Spot.X:0.0}, {best.Spot.Y:0.0}) {best.Result}");
            foreach (var r in results)
                Assert.AreNotEqual(BattleState.Won, r.Result.State, $"({r.Spot.X:0.0}, {r.Spot.Y:0.0})에 세우면 깬다: {r.Result}");
        }

        static (Vec2 First, Vec2 Second) TwoSpots(string map) =>
            map == Meadow ? BalanceBuilds.MeadowTwoSpots : BalanceBuilds.RiverTwoSpots;

        static BotOrder[] BeamAndFrost(string map) =>
            map == Meadow ? BalanceBuilds.MeadowBeamAndFrost : BalanceBuilds.RiverBeamAndFrost;

        // 이름과 지시마다 한 판씩 나란히 돌려, 이긴 판이 없는지 본다.
        static void NoneWin(string map, IEnumerable<(string Name, BotOrder[] Orders)> builds, bool early, string label)
        {
            var results = new ConcurrentBag<(string Name, BattleResult Result)>();
            Parallel.ForEach(builds, b => results.Add((b.Name, Play(map, b.Orders, early))));
            var best = results.OrderByDescending(r => r.Result.State == BattleState.Won)
                .ThenByDescending(r => r.Result.LivesLeft).ThenByDescending(r => r.Result.Seconds).First();
            TestContext.WriteLine($"{map} {label} {(early ? "일찍 부름" : "기다림")}: {results.Count}판, 가장 오래 버틴 것 {best.Name} {best.Result}");
            foreach (var r in results) Assert.AreNotEqual(BattleState.Won, r.Result.State, $"{r.Name}로 깬다: {r.Result}");
        }

        // 공격하는 타워 두 기를 끝까지 올린 64가지 모두, 영웅 없이는 끝까지 깨지 못한다.
        [Test]
        public void Two_towers_cannot_win([Values(Meadow, River)] string map, [Values] bool early) =>
            NoneWin(map, BalanceBuilds.AllTwoTowers(TwoSpots(map)), early, "두 타워");

        // 64가지 모두에 영웅을 더한다. 두 기를 세운 뒤에 길목에서 부르고, 웨이브는 일찍 부른다.
        [Test]
        public void Hero_and_two_towers_cannot_win([Values(Meadow, River)] string map, [Values] HeroKind hero) =>
            NoneWin(map, BalanceBuilds.AllTwoTowers(TwoSpots(map))
                .Select(b => (b.Name, BalanceBuilds.WithHero(b.Orders, 2, hero, Spot(map)))), true, $"두 타워+{hero}");

        // 예전에 두 기만으로 깼던 광선 + 서리에 영웅을 더한다. 맨 앞이나 두 기 뒤에 부르고, 두 방식으로 웨이브를 부른다.
        [Test]
        public void Hero_and_beam_and_frost_cannot_win(
            [Values(Meadow, River)] string map, [Values] HeroKind hero, [Values] bool early) =>
            NoneWin(map, new[] { 0, 2 }.Select(at => ($"{at}번째에 부름", BalanceBuilds.WithHero(BeamAndFrost(map), at, hero, Spot(map)))),
                early, $"광선+서리+{hero}");

        // 영웅 없이 목숨을 잃는 기준 배치(초원은 마법을 뺀 것)의 네 번째 지시 뒤에 영웅을 부른다. 웨이브는 기다린다.
        [Test]
        public void Hero_saves_lives_with_the_same_towers([Values(Meadow, River)] string map, [Values] HeroKind hero)
        {
            (string name, BotOrder[] orders) = map == Meadow
                ? ("no-magic", BalanceBuilds.MeadowNoMagic)
                : ("reference", BalanceBuilds.River);
            BattleResult without = BalanceRuns.Play(Map(map), name, orders).Result;
            Assert.AreEqual(BattleState.Won, without.State);
            Assert.Less(without.LivesLeft, Map(map).Create().StartLives, "영웅 없이도 목숨을 잃는 배치여야 한다");

            BattleResult with = BalanceRuns.Play(Map(map), $"{name}+{hero}", BalanceBuilds.WithHero(orders, 4, hero, Spot(map))).Result;
            Assert.AreEqual(BattleState.Won, with.State);
            Assert.Greater(with.LivesLeft, without.LivesLeft);
        }

        // 궁수만으로 가장 깊이 간 순서(일찍 부름)에 세 영웅을 같은 길목에서 맨 앞에 부르고, 웨이브마다 잃은 목숨을 견준다.
        // 결과는 고른 길목(Spot)에 달려 있고, 영웅마다 가장 나은 웨이브는 한두 개뿐인 좁은 차이다. 길목이나 값을 바꾸면 다시 본다.
        [Test]
        public void Each_hero_is_best_on_some_wave([Values(Meadow, River)] string map)
        {
            int waves = Map(map).Create().Waves.Count;
            var lost = new Dictionary<HeroKind, int[]>();
            foreach (HeroKind hero in HeroCatalog.Kinds)
            {
                BotOrder[] orders = BalanceBuilds.WithHero(Deepest(map), 0, hero, Spot(map));
                lost[hero] = LivesLostPerWave(BalanceRuns.Play(Map(map), $"archers-searched+{hero}", orders, early: true).Events, waves);
                TestContext.WriteLine($"{hero}: {string.Join(" ", lost[hero].Skip(1))}");
            }
            foreach (HeroKind hero in HeroCatalog.Kinds)
            {
                IEnumerable<int> best = Enumerable.Range(1, waves).Where(w =>
                    HeroCatalog.Kinds.All(other => other == hero || lost[hero][w] < lost[other][w]));
                TestContext.WriteLine($"{hero}가 가장 나은 웨이브: {string.Join(", ", best)}");
                Assert.IsTrue(best.Any(), $"{hero}가 셋 중 가장 나은 웨이브가 없다");
            }
        }
    }
}
