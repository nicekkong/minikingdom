using System.Collections.Generic;

namespace MiniKingdom.Core.Tests
{
    /// <summary>밸런스 시험이 함께 쓰는 지도별 배치. 지시에서 타워 번호는 놓은 순서(0부터)다.</summary>
    public static class BalanceBuilds
    {
        static BotOrder Archer(float x, float y) => BotOrder.Place(TowerKind.Archer, x, y);
        static BotOrder Catapult(float x, float y) => BotOrder.Place(TowerKind.Catapult, x, y);
        static BotOrder Magic(float x, float y) => BotOrder.Place(TowerKind.Magic, x, y);
        static BotOrder Frost(float x, float y) => BotOrder.Place(TowerKind.Frost, x, y);
        static BotOrder Mine(float x, float y) => BotOrder.Place(TowerKind.Mine, x, y);
        static BotOrder Up(int tower, Tier tier) => BotOrder.Upgrade(tower, tier);
        const Tier R = Tier.Reinforced, A = Tier.BranchA, B = Tier.BranchB, FA = Tier.FinalA, FB = Tier.FinalB;

        /// <summary>
        /// 금광을 일찍 짓는 배치: 기준 배치의 타워를 towersBefore개까지 세우고 곧바로 mines를 지은 뒤 나머지를 잇는다.
        /// 기준 배치의 금광 지시는 빼고, 업그레이드의 타워 번호는 새 순서에 맞춘다.
        /// </summary>
        static BotOrder[] MinesEarly(BotOrder[] reference, int towersBefore, params BotOrder[] mines)
        {
            var orders = new List<BotOrder>();
            var moved = new List<int>(); // 기준 배치의 타워 번호 -> 새 번호(금광은 -1)
            int next = 0;
            foreach (BotOrder o in reference)
            {
                if (o.What == BotOrder.Action.Place)
                {
                    if (o.Kind == TowerKind.Mine)
                    {
                        moved.Add(-1);
                        continue;
                    }
                    moved.Add(next++);
                    orders.Add(o);
                    if (next == towersBefore)
                    {
                        orders.AddRange(mines);
                        next += mines.Length;
                    }
                }
                else if (moved[o.TowerIndex] >= 0) orders.Add(Up(moved[o.TowerIndex], o.Tier));
            }
            return orders.ToArray();
        }

        /// <summary>
        /// 궁수만 쓰는 배치. upgradeFirst면 두 기를 세울 때마다 하나를 끝까지 올리고,
        /// 아니면 자리를 모두 채운 뒤 한 단계씩 올린다.
        /// </summary>
        static BotOrder[] ArchersOnly(Vec2[] spots, Tier branch, bool upgradeFirst)
        {
            Tier final = branch == A ? FA : FB;
            var orders = new List<BotOrder>();
            for (int i = 0; i < spots.Length; i++)
            {
                orders.Add(Archer(spots[i].X, spots[i].Y));
                if (!upgradeFirst || i % 2 == 0) continue;
                orders.Add(Up(i / 2, R));
                orders.Add(Up(i / 2, branch));
                orders.Add(Up(i / 2, final));
            }
            if (upgradeFirst) return orders.ToArray();
            foreach (Tier tier in new[] { R, branch, final })
                for (int i = 0; i < spots.Length; i++) orders.Add(Up(i, tier));
            return orders.ToArray();
        }

        public static BotOrder[] MeadowArchers(Tier branch, bool upgradeFirst) => ArchersOnly(MeadowSpots, branch, upgradeFirst);

        public static BotOrder[] RiverArchers(Tier branch, bool upgradeFirst) => ArchersOnly(RiverSpots, branch, upgradeFirst);

        // 길을 많이 덮는 자리부터.
        static readonly Vec2[] MeadowSpots =
        {
            new Vec2(-0.2f, 2.0f), new Vec2(-2.0f, -1.0f), new Vec2(-2.1f, -2.4f), new Vec2(0.3f, 1.0f), new Vec2(2.2f, -1.0f),
            new Vec2(0.8f, 2.5f), new Vec2(-3.0f, -1.7f), new Vec2(3.3f, -0.6f), new Vec2(1.8f, -2.1f), new Vec2(3.0f, -1.8f),
            new Vec2(-2.5f, 1.2f), new Vec2(1.4f, 1.1f), new Vec2(-1.6f, 2.2f), new Vec2(0f, -1.4f), new Vec2(-0.8f, 1.0f),
            new Vec2(1.1f, -1.2f), new Vec2(-2.8f, 2.3f), new Vec2(-3.6f, 1.4f),
        };

        static readonly Vec2[] RiverSpots =
        {
            new Vec2(1.5f, 0.5f), new Vec2(-1.8f, -2.3f), new Vec2(-1.2f, -1.3f), new Vec2(-0.7f, -2.4f), new Vec2(-4.0f, -1.4f),
            new Vec2(-0.2f, 1.7f), new Vec2(-6.1f, 1.9f), new Vec2(-4.9f, -0.1f), new Vec2(-3.8f, -0.3f), new Vec2(-7.3f, 2.2f),
            new Vec2(-1.0f, 0f), new Vec2(-4.2f, 1.0f), new Vec2(-0.9f, 2.6f), new Vec2(-5.9f, -2.2f), new Vec2(5.7f, 2.9f),
            new Vec2(-5.3f, -3.5f), new Vec2(6.2f, -1.9f), new Vec2(4.3f, -2.5f),
        };

        // ---- 기준 배치: 다섯 타워를 모두 쓰고 금광을 둘 짓는다 ----

        public static readonly BotOrder[] Meadow =
        {
            Archer(-0.2f, 2.0f),
            Catapult(-2.0f, -1.0f),
            Frost(0.3f, 1.0f),
            Up(0, R),
            Mine(-7.1f, 1.5f),
            Magic(-2.1f, -2.4f),
            Up(1, R),
            Mine(-6.3f, -0.3f),
            Up(2, R),
            Up(4, R),
            Catapult(2.2f, -1.0f),
            Up(1, A),
            Up(0, B),
            Up(4, B),
            Magic(0.8f, 2.5f),
            Up(6, R),
            Up(2, A),
            Up(7, R),
            Up(1, FA),
            Up(0, FB),
            Up(4, FB),
            Up(7, A),
            Up(6, B),
            Up(6, FB),
            Up(7, FA),
            Up(2, FA),
            Archer(-3.0f, -1.7f),
            Up(8, R),
            Up(8, A),
            Up(8, FA),
            Magic(3.3f, -0.6f),
            Up(9, R),
            Up(9, A),
            Catapult(1.8f, -2.1f),
            Up(10, R),
            Up(10, B),
            Up(9, FA),
            Up(10, FB),
            Frost(1.4f, 1.1f),
            Up(11, R),
            Up(11, B),
            Magic(3.0f, -1.8f),
            Up(12, R),
            Up(12, B),
            Up(11, FB),
            Up(12, FB),
            Up(3, R),
            Up(5, R),
        };

        public static readonly BotOrder[] River =
        {
            Archer(1.5f, 0.5f),
            Catapult(-1.8f, -2.3f),
            Frost(-1.2f, -1.3f),
            Up(0, R),
            Mine(4.1f, -3.8f),
            Magic(-0.2f, 1.7f),
            Up(1, R),
            Mine(5.4f, -3.6f),
            Up(2, R),
            Up(4, R),
            Catapult(-4.0f, -1.4f),
            Up(1, A),
            Up(0, B),
            Up(4, B),
            Magic(-0.7f, -2.4f),
            Up(6, R),
            Up(2, A),
            Up(7, R),
            Up(1, FA),
            Up(0, FB),
            Up(4, FB),
            Up(7, A),
            Up(6, B),
            Up(6, FB),
            Up(7, FA),
            Up(2, FA),
            Archer(-4.9f, -0.1f),
            Up(8, R),
            Up(8, A),
            Up(8, FA),
            Magic(-3.8f, -0.3f),
            Up(9, R),
            Up(9, A),
            Catapult(-6.1f, 1.9f),
            Up(10, R),
            Up(10, B),
            Up(9, FA),
            Up(10, FB),
            Frost(-1.0f, 0.0f),
            Up(11, R),
            Up(11, B),
            Magic(-4.2f, 1.0f),
            Up(12, R),
            Up(12, B),
            Up(11, FB),
            Up(12, FB),
            Up(3, R),
            Up(5, R),
        };

        /// <summary>기준 배치의 마법 타워만 궁수와 투석기로 바꾼 것. 금화와 순서는 같다.</summary>
        public static readonly BotOrder[] MeadowNoMagic =
        {
            Archer(-0.2f, 2.0f),
            Catapult(-2.0f, -1.0f),
            Frost(0.3f, 1.0f),
            Up(0, R),
            Mine(-7.1f, 1.5f),
            Archer(-2.1f, -2.4f),
            Up(1, R),
            Mine(-6.3f, -0.3f),
            Up(2, R),
            Up(4, R),
            Catapult(2.2f, -1.0f),
            Up(1, A),
            Up(0, B),
            Up(4, B),
            Archer(0.8f, 2.5f),
            Up(6, R),
            Up(2, A),
            Up(7, R),
            Up(1, FA),
            Up(0, FB),
            Up(4, FB),
            Up(7, A),
            Up(6, B),
            Up(6, FB),
            Up(7, FA),
            Up(2, FA),
            Archer(-3.0f, -1.7f),
            Up(8, R),
            Up(8, A),
            Up(8, FA),
            Catapult(3.3f, -0.6f),
            Up(9, R),
            Up(9, A),
            Catapult(1.8f, -2.1f),
            Up(10, R),
            Up(10, B),
            Up(9, FA),
            Up(10, FB),
            Frost(1.4f, 1.1f),
            Up(11, R),
            Up(11, B),
            Archer(3.0f, -1.8f),
            Up(12, R),
            Up(12, B),
            Up(11, FB),
            Up(12, FB),
            Up(3, R),
            Up(5, R),
        };

        // ---- 기준 배치에서 만든 것 (위의 두 배치보다 뒤에 있어야 한다) ----

        public static readonly BotOrder[] MeadowOneMine = MinesEarly(Meadow, 1, Mine(-7.1f, 1.5f));
        public static readonly BotOrder[] RiverOneMine = MinesEarly(River, 1, Mine(4.1f, -3.8f));

        // 금광을 앞세우되 네 타워로 첫 웨이브들을 버틴다. 더 앞당기면 진다.
        public static readonly BotOrder[] MeadowThreeMines =
            MinesEarly(Meadow, 4, Mine(-7.1f, 1.5f), Mine(-6.3f, -0.3f), Mine(6.6f, -2.4f));
        public static readonly BotOrder[] RiverThreeMines =
            MinesEarly(River, 4, Mine(4.1f, -3.8f), Mine(5.4f, -3.6f), Mine(4.2f, -2.7f));
    }
}
