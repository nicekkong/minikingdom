using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace MiniKingdom.Core.Tests
{
    /// <summary>
    /// 훈련소를 넣은 밸런스. 훈련소만으로도, 훈련소와 영웅만으로도, 훈련소가 든 두 기만으로도 깨지 못하지만
    /// 훈련소를 넣은 구성으로 이길 수 있다. SoldierCatalog, 훈련소 값, 적의 SoldierDamage/SoldierInterval이 이 시험을 지킨다.
    /// </summary>
    public class BarracksBalanceTests
    {
        const string Meadow = MeadowVillage.Id, River = RiverBridge.Id;
        const Tier FA = Tier.FinalA, FB = Tier.FinalB;
        /// <summary>길목 후보 사이의 거리(길을 따라).</summary>
        const float ChokeEvery = 3f;
        /// <summary>세 채의 집합 장소를 길을 따라 벌리는 간격. 0이면 한 점에 모은다.</summary>
        static readonly float[] Gaps = { 0f, 1.2f };

        static MapInfo Map(string id) => MapCatalog.Find(id);
        static Vec2 HeroSpot(string map) => map == Meadow ? BalanceBuilds.MeadowHeroSpot : BalanceBuilds.RiverHeroSpot;
        static (Vec2 First, Vec2 Second) TwoSpots(string map) =>
            map == Meadow ? BalanceBuilds.MeadowTwoSpots : BalanceBuilds.RiverTwoSpots;

        static BattleResult Play(string map, BotOrder[] orders, bool early)
        {
            var all = new List<BotOrder>(orders);
            if (!early) all.Insert(0, BotOrder.KeepCountdown());
            return Bot.Play(Map(map).Create(), all);
        }

        // 이름과 지시마다 한 판씩 나란히 돌려, 이긴 판이 없는지 본다. 가장 오래 걸린 판의 시간도 적는다(봇 시간 상한 여유).
        static void NoneWin(string map, IEnumerable<(string Name, BotOrder[] Orders)> builds, bool early, string label)
        {
            var results = new ConcurrentBag<(string Name, BattleResult Result)>();
            Parallel.ForEach(builds, b => results.Add((b.Name, Play(map, b.Orders, early))));
            var best = results.OrderByDescending(r => r.Result.State == BattleState.Won)
                .ThenByDescending(r => r.Result.LivesLeft).ThenByDescending(r => r.Result.Seconds).First();
            float longest = results.Max(r => r.Result.Seconds);
            TestContext.WriteLine($"{map} {label} {(early ? "일찍 부름" : "기다림")}: {results.Count}판, " +
                                  $"가장 오래 버틴 것 {best.Name} {best.Result}, 가장 긴 판 {longest:0}초");
            foreach (var r in results) Assert.AreNotEqual(BattleState.Won, r.Result.State, $"{r.Name}로 깬다: {r.Result}");
        }

        static string Name(BalanceBuilds.BarracksPost[] posts, float gap, Tier final, bool upgradeFirst) =>
            $"({posts[0].Rally.X:0.0}, {posts[0].Rally.Y:0.0}) 간격 {gap} {final} {(upgradeFirst ? "한 채씩" : "모두 지은 뒤")}";

        // 길목 후보마다 세 채(한 점에 모으거나 길을 따라 벌림), 끝 단계 A·B, 두 가지 짓는 순서.
        static IEnumerable<(string Name, BalanceBuilds.BarracksPost[] Posts, BotOrder[] Orders)> BarracksBuilds(string map)
        {
            foreach (float gap in Gaps)
            foreach (BalanceBuilds.BarracksPost[] posts in BalanceBuilds.BarracksPosts(Map(map), ChokeEvery, TowerCatalog.MaxBarracks, gap))
            foreach (Tier final in new[] { FA, FB })
            foreach (bool upgradeFirst in new[] { true, false })
                yield return (Name(posts, gap, final, upgradeFirst), posts, BalanceBuilds.BarracksOnly(posts, final, upgradeFirst));
        }

        [Test]
        public void Barracks_posts_cover_the_path([Values(Meadow, River)] string map)
        {
            foreach (float gap in Gaps)
            {
                int count = BalanceBuilds.BarracksPosts(Map(map), ChokeEvery, TowerCatalog.MaxBarracks, gap).Count;
                TestContext.WriteLine($"{map} 간격 {gap}: 길목 {count}곳");
                Assert.GreaterOrEqual(count, 6, "길목 후보가 너무 적다");
            }
        }

        // 훈련소 세 채를 끝까지 올려도 두 지도 모두 끝까지 깨지 못한다.
        [Test]
        public void Barracks_only_cannot_win([Values(Meadow, River)] string map, [Values] bool early) =>
            NoneWin(map, BarracksBuilds(map).Select(b => (b.Name, b.Orders)), early, "훈련소만");

        // 같은 지시의 맨 앞에 영웅을 부른다. 자리는 가운데 훈련소의 집합 장소와 영웅 시험의 길목 두 곳이다.
        [Test]
        public void Barracks_and_a_hero_cannot_win(
            [Values(Meadow, River)] string map, [Values] HeroKind hero, [Values] bool early) =>
            NoneWin(map, BarracksBuilds(map).SelectMany(b => new[]
            {
                (b.Name + " 영웅은 길목", BalanceBuilds.WithHero(b.Orders, 0, hero, b.Posts[1].Rally)),
                (b.Name + " 영웅은 영웅 자리", BalanceBuilds.WithHero(b.Orders, 0, hero, HeroSpot(map))),
            }), early, $"훈련소+{hero}");

        // 훈련소가 든 두 기 조합 36가지 모두, 영웅 없이는 끝까지 깨지 못한다(Two_towers_cannot_win에 훈련소를 더한 것).
        [Test]
        public void Two_towers_with_barracks_cannot_win([Values(Meadow, River)] string map, [Values] bool early) =>
            NoneWin(map, BalanceBuilds.AllTwoTowersWithBarracks(TwoSpots(map)), early, "훈련소가 든 두 기");

        // 36가지에 영웅을 더한다. 두 기를 세운 뒤에 길목에서 부르고, 웨이브는 일찍 부른다(Hero_and_two_towers_cannot_win과 같은 방식).
        [Test]
        public void Hero_and_two_towers_with_barracks_cannot_win([Values(Meadow, River)] string map, [Values] HeroKind hero) =>
            NoneWin(map, BalanceBuilds.AllTwoTowersWithBarracks(TwoSpots(map))
                .Select(b => (b.Name, BalanceBuilds.WithHero(b.Orders, 2, hero, HeroSpot(map)))), true, $"훈련소가 든 두 기+{hero}");

        // 훈련소를 넣은 구성으로 이기는 길이 두 지도에 하나씩 있다(훈련소가 쓸모없는 탑이 아니다).
        // 대조군: 같은 지시에서 병사가 아무것도 하지 않으면(붙잡지도 치지도 않음, 값은 그대로 냄) 지거나 목숨이 뚜렷이 적다.
        [Test]
        public void Some_build_with_barracks_wins([Values(Meadow, River)] string map, [Values] bool early)
        {
            BotOrder[] orders = map == Meadow ? BalanceBuilds.MeadowWithBarracks : BalanceBuilds.RiverWithBarracks;
            Assert.IsTrue(orders.Any(o => o.What == BotOrder.Action.Place && o.Kind == TowerKind.Barracks));
            BattleResult real = BalanceRuns.Play(Map(map), "with-barracks", orders, early).Result;
            Assert.AreEqual(BattleState.Won, real.State, real.ToString());

            BattleResult idle = WithIdleSoldiers(() => Play(map, orders, early));
            TestContext.WriteLine($"{map} 병사가 아무것도 하지 않으면: {idle}");
            Assert.IsTrue(idle.State == BattleState.Lost || idle.LivesLeft + ClearlyFewerLives <= real.LivesLeft,
                $"병사 없이도 거의 같다: 진짜 {real}, 대조군 {idle}");
        }

        /// <summary>대조군이 진짜보다 이만큼 이상 목숨이 적으면 훈련소가 판을 가른 것으로 본다.</summary>
        const int ClearlyFewerLives = 5;

        // 병사 수치표를 잠시 '붙잡지 않고(막는 수 0) 치지 않는(피해 0)' 병사로 바꿔 run을 돌리고 되돌린다.
        // 표는 SoldierCatalog의 비공개 배열이라 반사로 바꾼다. 이 어셈블리의 시험은 한 번에 하나씩 돌므로
        // 다른 시험에 새지 않지만, run 안의 나란한 판들은 모두 바뀐 표를 본다.
        static T WithIdleSoldiers<T>(System.Func<T> run)
        {
            var field = typeof(SoldierCatalog).GetField("All",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.IsNotNull(field, "SoldierCatalog.All을 찾을 수 없다");
            var table = (SoldierStats[])field.GetValue(null);
            var saved = (SoldierStats[])table.Clone();
            try
            {
                for (int i = 0; i < table.Length; i++)
                {
                    SoldierStats s = saved[i];
                    table[i] = new SoldierStats(s.MaxHp, 0f, s.Interval, 0, s.ArmorPierce, s.RespawnSeconds,
                        s.RegenPerSecond, s.MoveSpeed, s.HoldRange);
                }
                return run();
            }
            finally
            {
                saved.CopyTo(table, 0);
            }
        }
    }
}
