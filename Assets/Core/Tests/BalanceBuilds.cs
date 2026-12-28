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
        /// 궁수만 쓰는 배치. 두 기를 세울 때마다 하나를 끝까지 올린다.
        /// </summary>
        static BotOrder[] UpgradeFirst(Vec2[] spots, Tier branch)
        {
            var orders = new List<BotOrder>();
            for (int i = 0; i < spots.Length; i++)
            {
                orders.Add(Archer(spots[i].X, spots[i].Y));
                if (i % 2 == 0) continue;
                orders.Add(Up(i / 2, R));
                orders.Add(Up(i / 2, branch));
                orders.Add(Up(i / 2, branch == A ? FA : FB));
            }
            return orders.ToArray();
        }

        /// <summary>궁수만 쓰는 배치. 세 기씩 세워 갈래까지 올린 뒤 다음 세 기를 세우고, 끝 단계는 마지막에 올린다.</summary>
        static BotOrder[] InGroups(Vec2[] spots, Tier branch)
        {
            const int Group = 3;
            var orders = new List<BotOrder>();
            for (int first = 0; first < spots.Length; first += Group)
            {
                int end = System.Math.Min(first + Group, spots.Length);
                for (int i = first; i < end; i++) orders.Add(Archer(spots[i].X, spots[i].Y));
                for (int i = first; i < end; i++) orders.Add(Up(i, R));
                for (int i = first; i < end; i++) orders.Add(Up(i, branch));
            }
            for (int i = 0; i < spots.Length; i++) orders.Add(Up(i, branch == A ? FA : FB));
            return orders.ToArray();
        }

        /// <summary>
        /// 탐색으로 찾은 궁수 전용 지시를 그대로 옮긴다. steps의 "+"는 다음 자리에 궁수를 세우고,
        /// 숫자는 그 번호의 궁수를 한 단계 올린다. branches의 i번째 글자(A, B)는 i번 궁수의 갈래다.
        /// </summary>
        static BotOrder[] Searched(Vec2[] spots, string branches, string steps)
        {
            var orders = new List<BotOrder>();
            var tiers = new List<Tier>();
            foreach (string step in steps.Split(' '))
            {
                if (step == "+")
                {
                    orders.Add(Archer(spots[tiers.Count].X, spots[tiers.Count].Y));
                    tiers.Add(Tier.Base);
                    continue;
                }
                int tower = int.Parse(step);
                bool a = branches[tower] == 'A';
                tiers[tower] = tiers[tower] == Tier.Base ? R : tiers[tower] == R ? (a ? A : B) : (a ? FA : FB);
                orders.Add(Up(tower, tiers[tower]));
            }
            return orders.ToArray();
        }

        public static BotOrder[] MeadowArchers(string layout) => ArchersOnly(layout, MeadowSpots, MeadowDeepest, MeadowOldWinner);

        public static BotOrder[] RiverArchers(string layout) => ArchersOnly(layout, RiverSpots, RiverDeepest, RiverOldDeepest);

        static BotOrder[] ArchersOnly(string layout, Vec2[] spots, BotOrder[] deepest, BotOrder[] old)
        {
            switch (layout)
            {
                case "first-A": return UpgradeFirst(spots, A);
                case "first-B": return UpgradeFirst(spots, B);
                case "groups-A": return InGroups(spots, A);
                case "groups-B": return InGroups(spots, B);
                case "searched": return deepest;
                case "searched-before-armor": return old;
                default: throw new System.ArgumentException(layout);
            }
        }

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

        /// <summary>두 지도가 함께 쓰는 기준 배치의 순서. p는 타워를 세우는 자리를 세우는 순서대로 담는다.</summary>
        static BotOrder[] ReferenceAt(params Vec2[] p) => new[]
        {
            Archer(p[0].X, p[0].Y),
            Catapult(p[1].X, p[1].Y),
            Frost(p[2].X, p[2].Y),
            Up(0, R),
            Mine(p[3].X, p[3].Y),
            Magic(p[4].X, p[4].Y),
            Up(1, R),
            Mine(p[5].X, p[5].Y),
            Up(2, R),
            Up(4, R),
            Catapult(p[6].X, p[6].Y),
            Up(1, A),
            Up(0, B),
            Up(4, B),
            Magic(p[7].X, p[7].Y),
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
            Archer(p[8].X, p[8].Y),
            Up(8, R),
            Up(8, A),
            Up(8, FA),
            Magic(p[9].X, p[9].Y),
            Up(9, R),
            Up(9, A),
            Catapult(p[10].X, p[10].Y),
            Up(10, R),
            Up(10, B),
            Up(9, FA),
            Up(10, FB),
            Frost(p[11].X, p[11].Y),
            Up(11, R),
            Up(11, B),
            Magic(p[12].X, p[12].Y),
            Up(12, R),
            Up(12, B),
            Up(11, FB),
            Up(12, FB),
            Up(3, R),
            Up(5, R),
        };

        public static readonly BotOrder[] Meadow = ReferenceAt(
                new Vec2(-0.2f, 2.0f), new Vec2(-2.0f, -1.0f), new Vec2(0.3f, 1.0f), new Vec2(-7.1f, 1.5f), new Vec2(-2.1f, -2.4f),
                new Vec2(-6.3f, -0.3f), new Vec2(2.2f, -1.0f), new Vec2(0.8f, 2.5f), new Vec2(-3.0f, -1.7f), new Vec2(3.3f, -0.6f),
                new Vec2(1.8f, -2.1f), new Vec2(1.4f, 1.1f), new Vec2(3.0f, -1.8f));

        public static readonly BotOrder[] River = ReferenceAt(
                new Vec2(1.5f, 0.5f), new Vec2(-1.8f, -2.3f), new Vec2(-1.2f, -1.3f), new Vec2(4.1f, -3.8f), new Vec2(-0.2f, 1.7f),
                new Vec2(5.4f, -3.6f), new Vec2(-4.0f, -1.4f), new Vec2(-0.7f, -2.4f), new Vec2(-4.9f, -0.1f), new Vec2(-3.8f, -0.3f),
                new Vec2(-6.1f, 1.9f), new Vec2(-1.0f, 0.0f), new Vec2(-4.2f, 1.0f));

        /// <summary>기준 배치에서 마법 타워만 차례대로 substitutes의 타워로 바꾼다. 자리와 순서는 그대로다.</summary>
        static BotOrder[] WithoutMagic(BotOrder[] reference, params TowerKind[] substitutes)
        {
            var orders = (BotOrder[])reference.Clone();
            int next = 0;
            for (int i = 0; i < orders.Length; i++)
            {
                BotOrder o = orders[i];
                if (o.What == BotOrder.Action.Place && o.Kind == TowerKind.Magic)
                    orders[i] = BotOrder.Place(substitutes[next++], o.Position.X, o.Position.Y);
            }
            return orders;
        }

        // ---- 탐색으로 찾은 궁수 전용 지시 ----
        // Deepest: 방패 갑옷 0.8과 지금 웨이브에서 언덕 오르기 탐색(시험에 넣지 않은 도구. 탐색 20개를 나란히 돌리고,
        // 절반은 일찍 부르고 절반은 기다린다)을 지도마다 씨앗 3, 11, 23으로 270초씩 돌려 가장 깊이 간 것. 둘 다 씨앗 3이다.
        //   초원: 일찍 부르면 12웨이브, 기다리면 8웨이브에서 진다.
        //   강: 일찍 부르면 17웨이브, 기다리면 7웨이브에서 진다. 일찍 부르는 판은 지시 30개를 다 쓰고 금화가 남는다.
        // Old: 방패 갑옷이 0.75일 때 한계를 넘었던 것(초원은 목숨 17로 이겼고, 강은 19웨이브까지 갔다).

        static readonly BotOrder[] MeadowDeepest = Searched(
            new[]
            {
                new Vec2(1.1f, -1.2f), new Vec2(2.2f, -1.0f), new Vec2(3.0f, -1.8f), new Vec2(0.0f, -1.4f), new Vec2(1.8f, -2.1f),
                new Vec2(-2.8f, 2.3f), new Vec2(-0.2f, 2.0f), new Vec2(0.8f, 2.5f), new Vec2(0.3f, 1.0f), new Vec2(-1.6f, 2.2f),
                new Vec2(-0.8f, 1.0f), new Vec2(-2.1f, -2.4f), new Vec2(-2.5f, 1.2f), new Vec2(1.4f, 1.1f), new Vec2(-2.0f, -1.0f),
                new Vec2(-3.6f, 1.4f), new Vec2(-3.0f, -1.7f), new Vec2(3.3f, -0.6f),
            },
            "AAAABBAABBABBABBAA",
            "+ 0 0 + 1 0 1 1 + + 3 3 3 2 2 + 2 4 4 4 + 5 5 5 + 6 6 6 + + 8 8 8 + 9 + 7 7 7 + 9 10 9 10 11 + 12 + 10 12 + 12 11 13 14 13 14 11 + + 14 13 16 16 15 + 15 15 17 16 17 17");

        static readonly BotOrder[] MeadowOldWinner = Searched(
            new[]
            {
                new Vec2(-2.1f, -2.4f), new Vec2(2.2f, -1.0f), new Vec2(1.8f, -2.1f), new Vec2(3.0f, -1.8f), new Vec2(3.3f, -0.6f),
                new Vec2(1.4f, 1.1f), new Vec2(-1.6f, 2.2f), new Vec2(-3.0f, -1.7f), new Vec2(-2.8f, 2.3f), new Vec2(-0.0f, -1.4f),
                new Vec2(0.3f, 1.0f), new Vec2(-2.0f, -1.0f), new Vec2(-0.8f, 1.0f), new Vec2(-2.5f, 1.2f), new Vec2(1.1f, -1.2f),
                new Vec2(0.8f, 2.5f), new Vec2(-0.2f, 2.0f), new Vec2(-3.6f, 1.4f),
            },
            "BAABABBABBABABABAA",
            "+ 0 0 + + 2 2 2 1 1 0 + 3 3 + 1 4 + 3 5 + + 4 4 6 7 + 8 + + + 10 9 + 10 12 + + 13 11 11 12 13 + 5 5 + 15 + 17 14 12 14 10 11 8 16 16 17 17");

        static readonly BotOrder[] RiverDeepest = Searched(
            new[]
            {
                new Vec2(-1.2f, -1.3f), new Vec2(-0.2f, 1.7f), new Vec2(1.5f, 0.5f), new Vec2(-0.9f, 2.6f), new Vec2(-3.8f, -0.3f),
                new Vec2(-6.1f, 1.9f), new Vec2(-1.0f, 0.0f), new Vec2(-4.2f, 1.0f),
            },
            "BBBBAABA",
            "+ 0 0 + + 1 1 2 2 2 0 1 + + 4 3 3 4 4 + 5 3 + + 5 7 6 6 6 5");

        static readonly BotOrder[] RiverOldDeepest = Searched(
            new[]
            {
                new Vec2(1.5f, 0.5f), new Vec2(-1.2f, -1.3f), new Vec2(-1.8f, -2.3f), new Vec2(6.2f, -1.9f), new Vec2(5.7f, 2.9f),
                new Vec2(-5.3f, -3.5f), new Vec2(4.3f, -2.5f), new Vec2(-1.0f, -0.0f), new Vec2(-0.9f, 2.6f), new Vec2(-4.0f, -1.4f),
                new Vec2(-6.1f, 1.9f), new Vec2(-4.9f, -0.1f), new Vec2(-3.8f, -0.3f), new Vec2(-7.3f, 2.2f),
            },
            "BBBBBBABBBBBAB",
            "+ + 1 1 0 0 0 + 2 2 1 2 + 3 3 + 3 4 4 4 + 5 5 5 + 6 + + 6 + 6 + 8 + + 7 11 +");

        // ---- 기준 배치에서 만든 것 (위의 두 배치보다 뒤에 있어야 한다) ----

        public static readonly BotOrder[] MeadowNoMagic = WithoutMagic(Meadow,
            TowerKind.Archer, TowerKind.Archer, TowerKind.Catapult, TowerKind.Archer);

        public static readonly BotOrder[] MeadowOneMine = MinesEarly(Meadow, 1, Mine(-7.1f, 1.5f));
        public static readonly BotOrder[] RiverOneMine = MinesEarly(River, 1, Mine(4.1f, -3.8f));

        // 금광을 앞세우되 네 타워로 첫 웨이브들을 버틴다. 더 앞당기면 진다.
        public static readonly BotOrder[] MeadowThreeMines =
            MinesEarly(Meadow, 4, Mine(-7.1f, 1.5f), Mine(-6.3f, -0.3f), Mine(6.6f, -2.4f));
        public static readonly BotOrder[] RiverThreeMines =
            MinesEarly(River, 4, Mine(4.1f, -3.8f), Mine(5.4f, -3.6f), Mine(4.2f, -2.7f));

        // ---- 영웅 ----

        /// <summary>
        /// 영웅 시험이 영웅을 세우는 길목. 초원은 아랫길의 왼쪽 반(가운뎃길 궁수도 닿는다),
        /// 강은 섬을 올라가는 길(두 다리 사이)이다.
        /// </summary>
        public static readonly Vec2 MeadowHeroSpot = new Vec2(-1.3f, -3.5f);
        public static readonly Vec2 RiverHeroSpot = new Vec2(0.3f, 0.6f);

        /// <summary>orders의 at번째 지시 앞에 영웅 부르기를 끼운다. 업그레이드의 타워 번호는 바뀌지 않는다.</summary>
        public static BotOrder[] WithHero(BotOrder[] orders, int at, HeroKind kind, Vec2 spot)
        {
            var all = new List<BotOrder>(orders);
            all.Insert(at, BotOrder.Hire(kind, spot.X, spot.Y));
            return all.ToArray();
        }

        /// <summary>두 타워 시험이 타워를 세우는 두 자리: 궁수 자리 0, 1번(길을 가장 많이 덮는 곳).</summary>
        public static readonly (Vec2 First, Vec2 Second) MeadowTwoSpots = (new Vec2(-0.2f, 2.0f), new Vec2(-2.0f, -1.0f));
        public static readonly (Vec2 First, Vec2 Second) RiverTwoSpots = (new Vec2(1.5f, 0.5f), new Vec2(-1.8f, -2.3f));

        /// <summary>
        /// 공격하는 네 타워(궁수, 투석기, 마법, 서리)와 끝 단계 A, B를 두 자리에 모두 짝지은 64가지.
        /// 이름은 "첫 자리 타워와 끝 단계+둘째 자리 타워와 끝 단계"다(예: FrostFinalB+MagicFinalB).
        /// </summary>
        public static IEnumerable<(string Name, BotOrder[] Orders)> AllTwoTowers((Vec2 First, Vec2 Second) spots)
        {
            var kinds = new[] { TowerKind.Archer, TowerKind.Catapult, TowerKind.Magic, TowerKind.Frost };
            var finals = new[] { FA, FB };
            foreach (TowerKind a in kinds)
            foreach (Tier af in finals)
            foreach (TowerKind b in kinds)
            foreach (Tier bf in finals)
                yield return ($"{a}{af}+{b}{bf}", TwoTowers(a, af, spots.First, b, bf, spots.Second));
        }

        // 광선(마법 B 끝)이 초당 34일 때 영웅 없이 두 기만으로 깼던 조합(초원은 일찍 불러도 기다려도 목숨 2, 강은 일찍 불러 목숨 2).
        // 광선을 24로 낮춘 뒤로는 64가지 모두 진다.
        public static readonly BotOrder[] MeadowBeamAndFrost =
            TwoTowers(TowerKind.Frost, FB, MeadowTwoSpots.First, TowerKind.Magic, FB, MeadowTwoSpots.Second);
        public static readonly BotOrder[] RiverBeamAndFrost =
            TwoTowers(TowerKind.Magic, FB, RiverTwoSpots.First, TowerKind.Frost, FB, RiverTwoSpots.Second);

        /// <summary>타워 두 기를 세우고 둘 다 끝 단계까지 올린다. 그 뒤로는 아무것도 하지 않는다.</summary>
        public static BotOrder[] TwoTowers(TowerKind first, Tier firstFinal, Vec2 firstSpot, TowerKind second, Tier secondFinal, Vec2 secondSpot)
        {
            Tier Branch(Tier final) => final == FA ? A : B;
            return new[]
            {
                BotOrder.Place(first, firstSpot.X, firstSpot.Y), BotOrder.Place(second, secondSpot.X, secondSpot.Y),
                Up(0, R), Up(1, R), Up(0, Branch(firstFinal)), Up(1, Branch(secondFinal)), Up(0, firstFinal), Up(1, secondFinal),
            };
        }

        // ---- 훈련소 ----

        /// <summary>훈련소 하나와 그 병사들의 집합 장소.</summary>
        public readonly struct BarracksPost
        {
            public readonly Vec2 Spot;
            public readonly Vec2 Rally;

            public BarracksPost(Vec2 spot, Vec2 rally)
            {
                Spot = spot;
                Rally = rally;
            }
        }

        /// <summary>
        /// 길 시작부터 every마다 고른 길목마다 훈련소 count채의 자리. k번째 훈련소의 집합 장소는 길목에서 길을 따라
        /// (k - (count-1)/2) * gap만큼 떨어진 점이고(gap이 0이면 모두 같은 점), 자리는 그 점에서 가장 가까운 놓을 수 있는 곳이다
        /// (0.1 간격 격자, 이미 고른 자리와 겹치지 않게). 집합 범위 안에 자리가 없는 길목은 뺀다.
        /// </summary>
        public static List<BarracksPost[]> BarracksPosts(MapInfo info, float every, int count, float gap)
        {
            BattleConfig config = info.Create();
            MapPath path = config.Map.Path;
            var battle = new Battle(config);
            var all = new List<BarracksPost[]>();
            for (float d = every / 2f; d < path.Length - 0.5f; d += every)
            {
                var posts = new List<BarracksPost>();
                for (int k = 0; k < count; k++)
                {
                    float along = d + (k - (count - 1) / 2f) * gap;
                    if (along < 0f || along > path.Length) break;
                    Vec2 rally = path.PointAt(along);
                    Vec2? spot = NearestFreeSpot(battle, rally, posts);
                    if (spot == null) break;
                    posts.Add(new BarracksPost(spot.Value, rally));
                }
                if (posts.Count == count) all.Add(posts.ToArray());
            }
            return all;
        }

        static Vec2? NearestFreeSpot(Battle battle, Vec2 rally, List<BarracksPost> taken)
        {
            const float Step = 0.1f;
            float reach = SoldierCatalog.RallyRange - 0.05f;
            Vec2? best = null;
            float bestDistance = float.MaxValue;
            for (float x = -reach; x <= reach; x += Step)
            for (float y = -reach; y <= reach; y += Step)
            {
                var p = new Vec2((float)System.Math.Round(rally.X + x, 1), (float)System.Math.Round(rally.Y + y, 1));
                float distance = Vec2.Distance(p, rally);
                if (distance > reach || distance >= bestDistance) continue;
                if (battle.CheckPlacement(TowerKind.Barracks, p) != PlacementResult.Ok) continue;
                bool overlaps = false;
                foreach (BarracksPost t in taken)
                    if (Vec2.Distance(t.Spot, p) < 2f * TowerCatalog.Radius) overlaps = true;
                if (overlaps) continue;
                best = p;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>
        /// 훈련소만 짓는 지시. 짓자마자 집합 장소를 정한다. upgradeFirst면 한 채를 final까지 올린 뒤 다음 채를 짓고,
        /// 아니면 모두 지은 뒤 단계마다 모두 올린다. 그 뒤로는 아무것도 하지 않는다(훈련소는 3채까지다).
        /// </summary>
        public static BotOrder[] BarracksOnly(BarracksPost[] posts, Tier final, bool upgradeFirst)
        {
            Tier branch = final == FA ? A : B;
            var orders = new List<BotOrder>();
            void Build(int i)
            {
                orders.Add(BotOrder.Place(TowerKind.Barracks, posts[i].Spot.X, posts[i].Spot.Y));
                orders.Add(BotOrder.Rally(i, posts[i].Rally));
            }
            if (upgradeFirst)
            {
                for (int i = 0; i < posts.Length; i++)
                {
                    Build(i);
                    orders.Add(Up(i, R));
                    orders.Add(Up(i, branch));
                    orders.Add(Up(i, final));
                }
                return orders.ToArray();
            }
            for (int i = 0; i < posts.Length; i++) Build(i);
            foreach (Tier tier in new[] { R, branch, final })
                for (int i = 0; i < posts.Length; i++) orders.Add(Up(i, tier));
            return orders.ToArray();
        }

        /// <summary>기준 배치에서 nth번째(0부터)로 놓는 kind 타워를 with로 바꾼다. 자리와 순서, 업그레이드는 그대로다.</summary>
        public static BotOrder[] Replaced(BotOrder[] reference, TowerKind kind, int nth, TowerKind with)
        {
            var orders = (BotOrder[])reference.Clone();
            int seen = 0;
            for (int i = 0; i < orders.Length; i++)
            {
                BotOrder o = orders[i];
                if (o.What != BotOrder.Action.Place || o.Kind != kind || seen++ != nth) continue;
                orders[i] = BotOrder.Place(with, o.Position.X, o.Position.Y);
                return orders;
            }
            throw new System.ArgumentException($"{kind} {nth}번째가 없다");
        }

        /// <summary>orders에서 towerIndex번째로 놓는 타워를 지은 바로 뒤에 집합 장소 지시를 끼운다.</summary>
        public static BotOrder[] WithRally(BotOrder[] orders, int towerIndex, Vec2 rally)
        {
            var all = new List<BotOrder>();
            int placed = 0;
            foreach (BotOrder o in orders)
            {
                all.Add(o);
                if (o.What == BotOrder.Action.Place && placed++ == towerIndex) all.Add(BotOrder.Rally(towerIndex, rally));
            }
            return all.ToArray();
        }

        /// <summary>
        /// 공격하는 네 타워와 훈련소 가운데 훈련소가 하나라도 든 두 기 조합 36가지(끝 단계 A, B). 이름은 AllTwoTowers와 같은 방식이다.
        /// 훈련소의 집합 장소는 지을 때 정해지는 가장 가까운 길 위다.
        /// </summary>
        public static IEnumerable<(string Name, BotOrder[] Orders)> AllTwoTowersWithBarracks((Vec2 First, Vec2 Second) spots)
        {
            var kinds = new[] { TowerKind.Archer, TowerKind.Catapult, TowerKind.Magic, TowerKind.Frost, TowerKind.Barracks };
            var finals = new[] { FA, FB };
            foreach (TowerKind a in kinds)
            foreach (Tier af in finals)
            foreach (TowerKind b in kinds)
            foreach (Tier bf in finals)
                if (a == TowerKind.Barracks || b == TowerKind.Barracks)
                    yield return ($"{a}{af}+{b}{bf}", TwoTowers(a, af, spots.First, b, bf, spots.Second));
        }

        // 기준 배치에서 첫 궁수를 훈련소로 바꾼 것. 훈련소로 이기는 길이 있음을 보인다(BarracksBalanceTests).
        // 초원은 집합 장소를 가운뎃길 왼쪽 굽이(-0.8, 0)로 옮긴다. 지을 때의 가까운 길에 두면 병사가 아무것도 하지 않아도 이겨서
        // 훈련소가 판을 가르지 않는다.
        public static readonly BotOrder[] MeadowWithBarracks =
            WithRally(Replaced(Meadow, TowerKind.Archer, 0, TowerKind.Barracks), 0, new Vec2(-0.8f, 0.0f));
        public static readonly BotOrder[] RiverWithBarracks = Replaced(River, TowerKind.Archer, 0, TowerKind.Barracks);
    }
}
