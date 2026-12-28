using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace MiniKingdom.Core.Tests
{
    /// <summary>두 지도가 함께 지키는 웨이브 조건과 밸런스. 지도별 값은 하위 클래스가 준다.</summary>
    public abstract class MapBalanceTests
    {
        protected abstract MapInfo Map { get; }
        protected abstract BotOrder[] Reference { get; }
        protected abstract BotOrder[] OneMine { get; }
        protected abstract BotOrder[] ThreeMines { get; }
        protected abstract BotOrder[] Archers(string layout);
        protected abstract int FirstShieldWave { get; }
        protected abstract int FirstMageWave { get; }
        /// <summary>기준 배치에 남아야 하는 목숨: 웨이브를 기다릴 때와 일찍 부를 때.</summary>
        protected abstract (int Waiting, int Early) ReferenceLives { get; }
        /// <summary>궁수만으로 이기더라도 남을 수 있는 목숨의 상한.</summary>
        protected abstract int ArcherLivesAtMost { get; }
        /// <summary>탐색으로 찾은 궁수 전용 지시가 판이 끝나기 전에 바닥나는가.</summary>
        protected virtual bool SearchedOrdersRunOut => false;

        protected BattleResult Play(string build, BotOrder[] orders, bool early = false) =>
            BalanceRuns.Play(Map, build, orders, early).Result;

        // ---- 웨이브 ----

        int FirstWaveWith(EnemyKind kind)
        {
            IReadOnlyList<WaveDef> waves = Map.Create().Waves;
            for (int i = 0; i < waves.Count; i++)
                if (waves[i].Groups.Any(g => g.Kind == kind)) return i + 1;
            return 0;
        }

        [Test]
        public void Has_20_waves_and_one_king_in_the_last()
        {
            IReadOnlyList<WaveDef> waves = Map.Create().Waves;
            Assert.AreEqual(20, waves.Count);
            Assert.AreEqual(20, FirstWaveWith(EnemyKind.King));
            Assert.AreEqual(1, waves[19].Groups.Where(g => g.Kind == EnemyKind.King).Sum(g => g.Count));
        }

        [Test]
        public void Shields_and_mages_join_on_their_waves()
        {
            Assert.AreEqual(FirstShieldWave, FirstWaveWith(EnemyKind.Shield));
            Assert.AreEqual(FirstMageWave, FirstWaveWith(EnemyKind.Mage));
        }

        // 웨이브의 어려움은 적마다 체력 x 속도를 더한 값으로 잰다.
        [Test]
        public void Every_wave_is_at_least_as_hard_as_the_one_before()
        {
            BattleConfig config = Map.Create();
            List<float> hard = config.Waves
                .Select(w => w.Groups.Sum(g => g.Count * config.Enemies[g.Kind].Hp * config.Enemies[g.Kind].Speed))
                .ToList();
            TestContext.WriteLine(string.Join(" ", hard.Select(h => h.ToString("0"))));
            for (int i = 1; i < hard.Count; i++) Assert.GreaterOrEqual(hard[i], hard[i - 1], $"{i + 1}웨이브");
            Assert.Greater(hard[hard.Count - 1], hard.Take(hard.Count - 1).Max());
        }

        // ---- 밸런스 ----

        [Test]
        public void Doing_nothing_loses() =>
            Assert.AreEqual(BattleState.Lost, Play("nothing", new BotOrder[0]).State);

        // 그 판에서 orders의 자리에 실제로 세워진 타워의 종류. 알림에는 종류가 없어 자리로 맞춘다.
        static List<TowerKind> Built(BotOrder[] orders, List<BattleEvent> events) => orders
            .Where(o => o.What == BotOrder.Action.Place && events.Any(e =>
                e.Type == BattleEventType.TowerPlaced && Vec2.Distance(e.Position, o.Position) < 0.01f))
            .Select(o => o.Kind)
            .ToList();

        [Test]
        public void Reference_build_uses_every_tower_and_two_mines()
        {
            List<TowerKind> built = Built(Reference, BalanceRuns.Play(Map, "reference", Reference).Events);
            // 기준 구성은 v0.3의 다섯 탑 그대로다. 훈련소가 든 구성은 BarracksBalanceTests가 따로 지킨다.
            CollectionAssert.AreEquivalent(TowerCatalog.Kinds.Where(k => k != TowerKind.Barracks), built.Distinct());
            Assert.AreEqual(2, built.Count(k => k == TowerKind.Mine));
        }

        [Test]
        public void Reference_build_wins([Values] bool early)
        {
            BattleResult r = Play("reference", Reference, early);
            Assert.AreEqual(BattleState.Won, r.State);
            Assert.GreaterOrEqual(r.LivesLeft, early ? ReferenceLives.Early : ReferenceLives.Waiting);
        }

        [Test]
        public void Battle_lasts_10_to_15_minutes() =>
            Assert.That(Play("reference", Reference).Seconds, Is.InRange(600f, 900f));

        [Test]
        public void Archers_only_does_not_win(
            [Values("first-A", "first-B", "groups-A", "groups-B", "searched", "searched-before-armor")] string layout,
            [Values] bool early)
        {
            BalanceRun run = BalanceRuns.Play(Map, "archers-" + layout, Archers(layout), early);
            BattleResult r = run.Result;
            Assert.IsTrue(r.State == BattleState.Lost || r.LivesLeft <= ArcherLivesAtMost, r.ToString());
            TestContext.WriteLine($"{layout}: {run.Events.Count(e => e.Type == BattleEventType.WaveStarted)}웨이브까지");
            // 탐색으로 찾은 지시는 찾은 그대로 두므로, 지시를 다 쓰는 것이 있다.
            if (!(layout == "searched" && SearchedOrdersRunOut))
                Assert.Less(r.OrdersDone, run.Orders, "지시가 모자라 금화를 놀렸다.");
            // 갈래를 사는 배치가 갈래를 사기 전에 끝나면 A와 B가 같은 판이 된다.
            if (layout.StartsWith("groups"))
                Assert.IsTrue(run.Events.Any(e => e.Type == BattleEventType.TowerUpgraded && e.Amount >= (int)Tier.BranchA),
                    "갈래를 하나도 사지 못했다.");
        }

        [Test]
        public void Mines_pay_off_by_mid_game()
        {
            List<BattleEvent> events = BalanceRuns.Play(Map, "one-mine", OneMine).Events;
            BotOrder mine = OneMine.Single(o => o.What == BotOrder.Action.Place && o.Kind == TowerKind.Mine);

            int wave = 0, built = 0, earned = 0;
            foreach (BattleEvent e in events)
            {
                if (e.Type == BattleEventType.WaveStarted) wave = e.Id;
                if (wave > 10) break;
                if (e.Type == BattleEventType.MinePaid) earned += (int)e.Amount;
                if (e.Type == BattleEventType.TowerPlaced && Vec2.Distance(e.Position, mine.Position) < 0.01f)
                    built = Math.Max(1, wave);
            }
            Assert.AreEqual(1, built, "금광은 1웨이브에 짓는다");
            Assert.AreEqual(11, wave, "10웨이브를 끝냈다");
            Assert.Greater(earned, TowerCatalog.Cost(TowerKind.Mine, Tier.Base));
        }

        [Test]
        public void Three_mines_rush_is_not_flawless()
        {
            BalanceRun run = BalanceRuns.Play(Map, "three-mines", ThreeMines);
            Assert.AreEqual(3, Built(ThreeMines, run.Events).Count(k => k == TowerKind.Mine), "금광 셋을 지었다");
            Assert.AreEqual(BattleState.Won, run.Result.State);
            Assert.Less(run.Result.LivesLeft, Map.Create().StartLives);
            Assert.LessOrEqual(run.Result.LivesLeft, Play("reference", Reference).LivesLeft, "몰아 짓기가 기준 배치보다 낫지 않다");
        }
    }

    public class MeadowBalanceTests : MapBalanceTests
    {
        protected override MapInfo Map => MapCatalog.Find(MeadowVillage.Id);
        protected override BotOrder[] Reference => BalanceBuilds.Meadow;
        protected override BotOrder[] OneMine => BalanceBuilds.MeadowOneMine;
        protected override BotOrder[] ThreeMines => BalanceBuilds.MeadowThreeMines;
        protected override BotOrder[] Archers(string layout) => BalanceBuilds.MeadowArchers(layout);
        protected override int FirstShieldWave => 6;
        protected override int FirstMageWave => 10;
        protected override (int Waiting, int Early) ReferenceLives => (12, 8);
        protected override int ArcherLivesAtMost => 6;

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
            List<Circle> towers = TestBattles.TowerSpots(MeadowVillage.Map);
            TestContext.WriteLine($"타워 {towers.Count}기");
            Assert.GreaterOrEqual(towers.Count, 25);
        }

        // 첫 웨이브는 길가 어디든 궁수 두 기면 막는다. 길 한 줄만 닿는 나쁜 자리에서는 몇 마리 새는 것까지 봐준다.
        [TestCase(-7.2f, 2.2f, -4f, 2.2f)]
        [TestCase(-6f, -0.8f, -6f, -1.9f)]
        [TestCase(0f, 1.7f, 1.2f, 1.7f)]
        [TestCase(0f, -1.7f, 1.2f, -1.7f)]
        [TestCase(4.2f, 1.7f, 4.2f, 2.8f)]
        [TestCase(4f, -1.2f, 6f, -2f)]
        public void First_wave_falls_to_two_base_archers(float x1, float y1, float x2, float y2)
        {
            BattleConfig full = MeadowVillage.CreateBattle();
            var firstWave = new BattleConfig(full.Map, new[] { full.Waves[0] }, full.Enemies, full.StartGold, full.StartLives);
            BattleResult r = Bot.Play(firstWave, new[]
            {
                BotOrder.Place(TowerKind.Archer, x1, y1), BotOrder.Place(TowerKind.Archer, x2, y2),
            });
            TestContext.WriteLine(r);
            Assert.AreEqual(2, r.OrdersDone);
            Assert.AreEqual(BattleState.Won, r.State);
            Assert.GreaterOrEqual(r.LivesLeft, 15);
        }

        // 마법 없이 같은 금화를 쓰면 방패 전사에게 훨씬 많이 내준다.
        [Test]
        public void No_magic_struggles_with_shields()
        {
            Assert.IsFalse(BalanceBuilds.MeadowNoMagic.Any(o => o.What == BotOrder.Action.Place && o.Kind == TowerKind.Magic));
            BattleResult with = Play("reference", Reference);
            BattleResult without = Play("no-magic", BalanceBuilds.MeadowNoMagic);
            Assert.GreaterOrEqual(with.LivesLeft - without.LivesLeft, 4);
        }
    }
}
