using System.Collections.Generic;
using NUnit.Framework;
using static MiniKingdom.Core.Tests.TestBattles;

namespace MiniKingdom.Core.Tests
{
    public class MineTests
    {
        const float Dt = 1f / 60f;

        // 길은 y=0 직선(x 0~10), 병사는 속도 1이라 나온 지 t초면 x=t.
        static readonly Vec2 Beside5 = new Vec2(5, 2);
        static readonly Vec2 Below5 = new Vec2(5, -2);

        static Battle Waves(int waveCount, int minions = 1)
        {
            var waves = new WaveDef[waveCount];
            for (int i = 0; i < waveCount; i++) waves[i] = new WaveDef(Minions(minions));
            return Make(waves, startGold: 5000);
        }

        static Tower Mine(Battle b, Tier tier, Vec2 pos)
        {
            Assert.IsTrue(b.TryPlace(TowerKind.Mine, pos, out Tower t));
            t.Tier = tier;
            return t;
        }

        static TowerStats Stats(Tier tier) => TowerCatalog.Stats(TowerKind.Mine, tier);

        static List<BattleEvent> Drain(Battle b)
        {
            var ev = new List<BattleEvent>();
            b.DrainEvents(ev);
            return ev;
        }

        [Test]
        public void Mine_pays_when_a_wave_is_cleared()
        {
            var b = Waves(2);
            Tower first = Mine(b, Tier.Base, Beside5);
            Tower second = Mine(b, Tier.FinalA, Below5);

            for (int wave = 1; wave <= 2; wave++) // 둘째가 마지막 웨이브
            {
                b.StartNextWave();
                Run(b, 0.1f);
                Enemy e = b.Enemies[0];
                b.Damage(e, e.Hp);
                Drain(b);
                int gold = b.Gold;
                b.Tick(Dt);
                List<BattleEvent> ev = Drain(b);

                int cleared = ev.FindIndex(x => x.Type == BattleEventType.WaveCleared);
                Assert.GreaterOrEqual(cleared, 0);
                List<BattleEvent> paid = ev.FindAll(x => x.Type == BattleEventType.MinePaid);
                Assert.AreEqual(2, paid.Count, "금광마다 한 번");
                Assert.Greater(ev.FindIndex(x => x.Type == BattleEventType.MinePaid), cleared);
                Assert.AreEqual(first.Id, paid[0].Id);
                Assert.AreEqual(first.Position.Y, paid[0].Position.Y, 1e-4f);
                Assert.AreEqual(Stats(Tier.Base).Income, paid[0].Amount, 1e-4f);
                Assert.AreEqual(second.Id, paid[1].Id);
                Assert.AreEqual(Stats(Tier.FinalA).Income, paid[1].Amount, 1e-4f);
                Assert.AreEqual(gold + (int)ev[cleared].Amount + Stats(Tier.Base).Income + Stats(Tier.FinalA).Income, b.Gold);

                if (wave == 2)
                {
                    Assert.AreEqual(BattleState.Won, b.State);
                    Assert.Less(ev.FindLastIndex(x => x.Type == BattleEventType.MinePaid),
                        ev.FindIndex(x => x.Type == BattleEventType.Won), "승리 직전");
                }
                Run(b, 0.1f);
                Assert.AreEqual(0, Count(Drain(b), BattleEventType.MinePaid), "다시 주지 않는다");
            }
        }

        [Test]
        public void Mine_does_not_attack()
        {
            foreach (Tier tier in (Tier[])System.Enum.GetValues(typeof(Tier)))
            {
                Assert.AreEqual(AttackStyle.None, TowerCatalog.Style(TowerKind.Mine, tier), tier.ToString());

                var b = Waves(1);
                Tower mine = Mine(b, tier, Beside5);
                b.StartNextWave();
                var ev = new List<BattleEvent>();
                Run(b, 6f, ev); // 병사가 금광 바로 옆을 지난다.

                Assert.AreEqual(0, Count(ev, BattleEventType.TowerFired), tier.ToString());
                Assert.AreEqual(0, Count(ev, BattleEventType.EnemyHit), tier.ToString());
                Assert.AreEqual(0, b.Projectiles.Count, tier.ToString());
                Assert.IsNull(mine.TargetId, tier.ToString());
            }
        }

        [Test]
        public void Fourth_mine_is_refused_until_one_is_sold()
        {
            var b = Waves(1);
            Assert.AreEqual(TowerCatalog.MaxMines, b.MinesLeft);
            var mines = new List<Tower>();
            for (int i = 0; i < TowerCatalog.MaxMines; i++) mines.Add(Mine(b, Tier.Base, new Vec2(1 + 2 * i, 2)));
            Assert.AreEqual(0, b.MinesLeft);

            var spot = new Vec2(5, -2);
            Assert.AreEqual(PlacementResult.MineLimit, b.CheckPlacement(TowerKind.Mine, spot));
            Assert.AreEqual(PlacementResult.Ok, b.CheckPlacement(spot), "자리 자체는 비어 있다");
            Assert.AreEqual(PlacementResult.Ok, b.CheckPlacement(TowerKind.Archer, spot));
            Assert.AreEqual(PlacementResult.OnPath, b.CheckPlacement(TowerKind.Mine, new Vec2(5, 0)), "자리 문제가 먼저");
            int gold = b.Gold;
            Assert.IsFalse(b.TryPlace(TowerKind.Mine, spot, out Tower refused));
            Assert.IsNull(refused);
            Assert.AreEqual(gold, b.Gold);

            Assert.IsTrue(b.TrySell(mines[0].Id, out _));
            Assert.AreEqual(1, b.MinesLeft);
            Assert.AreEqual(PlacementResult.Ok, b.CheckPlacement(TowerKind.Mine, spot));
            Assert.IsTrue(b.TryPlace(TowerKind.Mine, spot, out _));
        }

        // 놓는 순서와 상관없이 가장 큰 현상금 하나만 준다.
        [TestCase(Tier.FinalB, Tier.BranchB)]
        [TestCase(Tier.BranchB, Tier.FinalB)]
        public void Bounty_adds_gold_for_kills_in_range_once(Tier first, Tier second)
        {
            var b = Waves(1, minions: 2);
            Mine(b, first, Beside5);
            Mine(b, second, Below5);
            int bounty = System.Math.Max(Stats(Tier.BranchB).Bounty, Stats(Tier.FinalB).Bounty);
            b.StartNextWave();
            Run(b, 5f); // 첫 병사 x=5, 둘째 x=4

            Enemy e = b.Enemies[0];
            Drain(b);
            int gold = b.Gold;
            b.Damage(e, e.Hp);
            b.Damage(e, 1f); // 이미 쓰러진 적
            List<BattleEvent> ev = Drain(b);

            Assert.AreEqual(gold + e.Def.Reward + bounty, b.Gold);
            Assert.AreEqual(1, Count(ev, BattleEventType.BountyPaid));
            BattleEvent paid = ev.Find(x => x.Type == BattleEventType.BountyPaid);
            Assert.AreEqual(e.Id, paid.Id);
            Assert.AreEqual(e.Distance, paid.Position.X, 1e-3f);
            Assert.AreEqual(bounty, paid.Amount, 1e-4f);
        }

        [Test]
        public void No_bounty_out_of_range()
        {
            var b = Waves(1);
            Mine(b, Tier.FinalB, Beside5);
            b.StartNextWave();
            Run(b, 0.5f); // x=0.5

            Enemy e = b.Enemies[0];
            int gold = b.Gold;
            b.Damage(e, e.Hp);

            Assert.AreEqual(gold + e.Def.Reward, b.Gold);
            Assert.AreEqual(0, Count(Drain(b), BattleEventType.BountyPaid));
        }

        [Test]
        public void Zero_reward_enemies_pay_no_bounty()
        {
            var b = Waves(1);
            Mine(b, Tier.FinalB, Beside5);
            b.StartNextWave();
            Run(b, 5f);

            Enemy e = b.Enemies[0];
            Assert.AreEqual(e.Def.Reward, e.Reward);
            e.Reward = 0;
            Drain(b);
            int gold = b.Gold;
            b.Damage(e, e.Hp);
            List<BattleEvent> ev = Drain(b);

            Assert.AreEqual(gold, b.Gold);
            Assert.AreEqual(0f, ev.Find(x => x.Type == BattleEventType.EnemyDied).Amount);
            Assert.AreEqual(0, Count(ev, BattleEventType.BountyPaid));
        }
    }
}
