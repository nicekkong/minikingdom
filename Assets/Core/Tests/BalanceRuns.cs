using System.Collections.Generic;
using NUnit.Framework;

namespace MiniKingdom.Core.Tests
{
    /// <summary>한 판의 결과와 그동안의 알림.</summary>
    public class BalanceRun
    {
        public readonly BattleResult Result;
        public readonly List<BattleEvent> Events;

        /// <summary>봇에게 준 지시 수. 결과의 OrdersDone이 이보다 작으면 금화가 지시보다 먼저 떨어진 것이다.</summary>
        public readonly int Orders;

        public BalanceRun(BattleResult result, List<BattleEvent> events, int orders)
        {
            Orders = orders;
            Result = result;
            Events = events;
        }
    }

    /// <summary>밸런스 시험이 같은 판을 두 번 돌리지 않도록 지도, 배치, 부르는 방식마다 한 번만 한다.</summary>
    public static class BalanceRuns
    {
        static readonly Dictionary<(string Map, string Build, bool Early), BalanceRun> Cache =
            new Dictionary<(string, string, bool), BalanceRun>();

        /// <summary>build는 orders를 구별하는 이름이다. early가 거짓이면 웨이브를 일찍 부르지 않는다.</summary>
        public static BalanceRun Play(MapInfo map, string build, BotOrder[] orders, bool early = false)
        {
            if (!Cache.TryGetValue((map.Id, build, early), out BalanceRun run))
            {
                var all = new List<BotOrder>(orders);
                if (!early) all.Insert(0, BotOrder.KeepCountdown());
                var events = new List<BattleEvent>();
                run = new BalanceRun(Bot.Play(map.Create(), all, events), events, all.Count);
                Cache.Add((map.Id, build, early), run);
            }
            TestContext.WriteLine($"{map.Id} {build} {(early ? "일찍 부름" : "기다림")}: {run.Result}");
            return run;
        }
    }
}
