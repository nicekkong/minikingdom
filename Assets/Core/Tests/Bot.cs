using System.Collections.Generic;
using NUnit.Framework;

namespace MiniKingdom.Core.Tests
{
    /// <summary>봇이 순서대로 하려는 일 하나.</summary>
    public class BotOrder
    {
        internal enum Action { Place, Upgrade, KeepCountdown, Hire, Rally }

        internal readonly Action What;
        internal readonly TowerKind Kind;
        internal readonly Vec2 Position;
        internal readonly int TowerIndex;
        internal readonly Tier Tier;
        internal readonly HeroKind Hero;

        BotOrder(Action what, TowerKind kind = default, Vec2 position = default, int towerIndex = 0, Tier tier = default,
            HeroKind hero = default)
        {
            What = what;
            Kind = kind;
            Position = position;
            TowerIndex = towerIndex;
            Tier = tier;
            Hero = hero;
        }

        public static BotOrder Place(TowerKind kind, float x, float y) =>
            new BotOrder(Action.Place, kind, new Vec2(x, y));

        /// <summary>towerIndex번째로 놓은 타워(0부터)를 tier로 한 단계 올린다.</summary>
        public static BotOrder Upgrade(int towerIndex, Tier tier) =>
            new BotOrder(Action.Upgrade, towerIndex: towerIndex, tier: tier);

        /// <summary>이 다음부터는 웨이브를 일찍 부르지 않고 카운트다운이 끝나기를 기다린다.</summary>
        public static BotOrder KeepCountdown() => new BotOrder(Action.KeepCountdown);

        /// <summary>금화가 모이면 (x, y)의 길 위에 영웅을 부른다.</summary>
        public static BotOrder Hire(HeroKind kind, float x, float y) =>
            new BotOrder(Action.Hire, position: new Vec2(x, y), hero: kind);

        /// <summary>towerIndex번째로 놓은 훈련소(0부터)의 집합 장소를 point로 옮긴다. 금화는 들지 않는다.</summary>
        public static BotOrder Rally(int towerIndex, Vec2 point) =>
            new BotOrder(Action.Rally, position: point, towerIndex: towerIndex);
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
    /// 영웅이 있으면 특수 공격은 쿨타임이 끝나는 대로 쓴다. 기사와 바바리안은 범위 안에 적이 SpecialCrowd마리 이상일 때,
    /// 마법사는 사거리 안에서 적이 가장 많이 모인 적 위치에 쓴다.
    /// </summary>
    public static class Bot
    {
        const float MaxSeconds = 1500f;
        /// <summary>기사와 바바리안이 특수 공격을 쓰는 범위 안 적 수.</summary>
        public const int SpecialCrowd = 3;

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

                UseSpecial(battle, config.Map.Path);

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

                case BotOrder.Action.Hire:
                    cost = HeroCatalog.Cost(order.Hero);
                    if (battle.Gold < cost) return false;
                    HeroResult hired = battle.TryHireHero(order.Hero, order.Position);
                    if (hired != HeroResult.Ok) Assert.Fail($"{index}번 지시: 영웅을 부를 수 없다: {hired}");
                    break;

                case BotOrder.Action.Rally:
                    Assert.Less(order.TowerIndex, placed.Count, $"{index}번 지시: 아직 놓지 않은 훈련소다.");
                    RallyResult rally = battle.TrySetRally(placed[order.TowerIndex].Id, order.Position);
                    if (rally != RallyResult.Ok)
                        Assert.Fail($"{index}번 지시: ({order.Position.X}, {order.Position.Y})를 집합 장소로 정할 수 없다: {rally}");
                    return true;

                default:
                    callEarly = false;
                    return true;
            }
            spent += cost;
            return true;
        }

        static void UseSpecial(Battle battle, MapPath path)
        {
            Hero h = battle.Hero;
            if (h == null || h.State == HeroState.Dead || h.SpecialLeft > 0f) return;
            HeroStats s = h.Stats;
            if (h.Kind == HeroKind.Mage)
            {
                // 사거리 안의 적 가운데 반경 안에 다른 적이 가장 많은 적 위치.
                Vec2 best = default;
                int most = 0;
                foreach (Enemy e in battle.Enemies)
                {
                    if (!e.Alive) continue;
                    Vec2 p = path.PointAt(e.Distance);
                    if (Vec2.Distance(h.Position, p) > battle.HeroSpecialRange) continue;
                    int near = Near(battle, path, p, s.SpecialRadius);
                    if (near > most)
                    {
                        most = near;
                        best = p;
                    }
                }
                if (most > 0) Assert.AreEqual(HeroResult.Ok, battle.TrySpecial(best), "유성 낙하");
                return;
            }
            if (Near(battle, path, h.Position, s.SpecialRadius) >= SpecialCrowd)
                Assert.AreEqual(HeroResult.Ok, battle.TrySpecial(h.Position), "특수 공격");
        }

        static int Near(Battle battle, MapPath path, Vec2 center, float radius)
        {
            int count = 0;
            foreach (Enemy e in battle.Enemies)
                if (e.Alive && Vec2.Distance(center, path.PointAt(e.Distance)) <= radius) count++;
            return count;
        }
    }
}
