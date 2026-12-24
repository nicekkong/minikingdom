using System.Collections.Generic;
using NUnit.Framework;

namespace MiniKingdom.Core.Tests
{
    /// <summary>봇이 순서대로 하려는 일 하나.</summary>
    public class BotOrder
    {
        internal enum Action { Place, Upgrade, KeepCountdown }

        internal readonly Action What;
        internal readonly TowerKind Kind;
        internal readonly Vec2 Position;
        internal readonly int TowerIndex;
        internal readonly Tier Tier;

        BotOrder(Action what, TowerKind kind = default, Vec2 position = default, int towerIndex = 0, Tier tier = default)
        {
            What = what;
            Kind = kind;
            Position = position;
            TowerIndex = towerIndex;
            Tier = tier;
        }

        public static BotOrder Place(TowerKind kind, float x, float y) =>
            new BotOrder(Action.Place, kind, new Vec2(x, y));

        /// <summary>towerIndex번째로 놓은 타워(0부터)를 tier로 한 단계 올린다.</summary>
        public static BotOrder Upgrade(int towerIndex, Tier tier) =>
            new BotOrder(Action.Upgrade, towerIndex: towerIndex, tier: tier);

        /// <summary>이 다음부터는 웨이브를 일찍 부르지 않고 카운트다운이 끝나기를 기다린다.</summary>
        public static BotOrder KeepCountdown() => new BotOrder(Action.KeepCountdown);
    }

    public class BattleResult
    {
        public readonly BattleState State;
        public readonly int LivesLeft;
        public readonly float Seconds;
        public readonly int GoldSpent;
        public readonly int GoldLeft;
        public readonly int OrdersDone;

        public BattleResult(BattleState state, int livesLeft, float seconds, int goldSpent, int goldLeft, int ordersDone)
        {
            State = state;
            LivesLeft = livesLeft;
            Seconds = seconds;
            GoldSpent = goldSpent;
            GoldLeft = goldLeft;
            OrdersDone = ordersDone;
        }

        public override string ToString() =>
            $"{State}, 목숨 {LivesLeft}, {Seconds:0}초, 쓴 금화 {GoldSpent}, 남은 금화 {GoldLeft}, 지시 {OrdersDone}개";
    }

    /// <summary>
    /// 공개 API만으로 한 판을 끝까지 하는 봇. 금화가 모이는 대로 다음 지시를 하고, 웨이브는 곧바로 부른다.
    /// 금화가 있는데도 지시가 거절되면 테스트 오류로 알린다.
    /// </summary>
    public static class Bot
    {
        const float MaxSeconds = 1500f;

        /// <summary>events를 주면 그 판의 알림을 모두 모은다.</summary>
        public static BattleResult Play(BattleConfig config, IReadOnlyList<BotOrder> orders, List<BattleEvent> events = null)
        {
            var battle = new Battle(config);
            var placed = new List<Tower>();
            int next = 0;
            int spent = 0;
            int ticks = 0;
            bool callEarly = true;

            while (battle.State != BattleState.Won && battle.State != BattleState.Lost)
            {
                while (next < orders.Count && TryDo(battle, orders[next], next, placed, ref spent, ref callEarly)) next++;

                if (battle.State == BattleState.Preparing || (callEarly && battle.State == BattleState.Intermission))
                    battle.StartNextWave();

                battle.Tick(BattleClock.Step);
                if (events != null) battle.DrainEvents(events);
                ticks++;
                if (ticks * BattleClock.Step > MaxSeconds)
                    Assert.Fail($"전투가 {MaxSeconds}초 안에 끝나지 않았다.");
            }

            return new BattleResult(battle.State, battle.Lives, ticks * BattleClock.Step, spent, battle.Gold, next);
        }

        // 금화가 모자라면 false. 그 밖의 이유로 못 하면 테스트 실패다.
        static bool TryDo(Battle battle, BotOrder order, int index, List<Tower> placed, ref int spent, ref bool callEarly)
        {
            int cost;
            switch (order.What)
            {
                case BotOrder.Action.Place:
                    PlacementResult spot = battle.CheckPlacement(order.Kind, order.Position);
                    if (spot != PlacementResult.Ok)
                        Assert.Fail($"{index}번 지시: ({order.Position.X}, {order.Position.Y})에 놓을 수 없다: {spot}");
                    cost = TowerCatalog.Cost(order.Kind, Tier.Base);
                    if (battle.Gold < cost) return false;
                    Assert.IsTrue(battle.TryPlace(order.Kind, order.Position, out Tower tower), $"{index}번 지시: 배치가 거절됐다.");
                    placed.Add(tower);
                    break;

                case BotOrder.Action.Upgrade:
                    Assert.Less(order.TowerIndex, placed.Count, $"{index}번 지시: 아직 놓지 않은 타워다.");
                    Tower target = placed[order.TowerIndex];
                    cost = TowerCatalog.Cost(target.Kind, order.Tier);
                    if (battle.Gold < cost) return false;
                    Assert.IsTrue(battle.TryUpgrade(target.Id, target.Tier, order.Tier),
                        $"{index}번 지시: {target.Tier}에서 {order.Tier}로 올릴 수 없다.");
                    break;

                default:
                    callEarly = false;
                    return true;
            }
            spent += cost;
            return true;
        }
    }
}
