using System.Collections.Generic;
using NUnit.Framework;
using static MiniKingdom.Core.Tests.TestBattles;

namespace MiniKingdom.Core.Tests
{
    public class UpgradeTests
    {
        static readonly Vec2 Beside5 = new Vec2(5, 2);

        static Battle WithGold(int gold, int waves = 1) =>
            Make(waves == 1 ? new[] { new WaveDef(Minions(1)) } : new[] { new WaveDef(Minions(1)), new WaveDef(Minions(1)) },
                20, 1000f, gold);

        static Tower Place(Battle b, TowerKind kind = TowerKind.Archer)
        {
            Assert.IsTrue(b.TryPlace(kind, Beside5, out Tower t));
            return t;
        }

        static void Upgrade(Battle b, Tower t, Tier to)
        {
            Assert.IsTrue(b.TryUpgrade(t.Id, t.Tier, to), $"{t.Tier} -> {to}");
        }

        [Test]
        public void Path_is_base_reinforced_branch_final()
        {
            Assert.AreEqual(new[] { Tier.Reinforced }, TowerCatalog.NextTiers(Tier.Base));
            Assert.AreEqual(new[] { Tier.BranchA, Tier.BranchB }, TowerCatalog.NextTiers(Tier.Reinforced));
            Assert.AreEqual(new[] { Tier.FinalA }, TowerCatalog.NextTiers(Tier.BranchA));
            Assert.AreEqual(new[] { Tier.FinalB }, TowerCatalog.NextTiers(Tier.BranchB));
            Assert.AreEqual(0, TowerCatalog.NextTiers(Tier.FinalA).Count);
            Assert.AreEqual(0, TowerCatalog.NextTiers(Tier.FinalB).Count);
        }

        [Test]
        public void Cannot_skip_or_cross_branches()
        {
            var b = WithGold(5000);
            Tower t = Place(b);
            Upgrade(b, t, Tier.Reinforced);
            Upgrade(b, t, Tier.BranchA);
            int gold = b.Gold;

            Assert.IsFalse(b.TryUpgrade(t.Id, Tier.BranchA, Tier.FinalB));
            Assert.IsFalse(b.TryUpgrade(t.Id, Tier.BranchA, Tier.BranchB));
            Assert.AreEqual(Tier.BranchA, t.Tier);
            Assert.AreEqual(gold, b.Gold);

            var skip = WithGold(5000);
            Tower s = Place(skip);
            Assert.IsFalse(skip.TryUpgrade(s.Id, Tier.Base, Tier.BranchA));
            Assert.AreEqual(Tier.Base, s.Tier);
            Assert.AreEqual(5000 - 100, skip.Gold);
        }

        [Test]
        public void Double_tap_upgrades_once()
        {
            var b = WithGold(1000);
            Tower t = Place(b);
            Assert.IsTrue(b.TryUpgrade(t.Id, Tier.Base, Tier.Reinforced));
            Assert.IsFalse(b.TryUpgrade(t.Id, Tier.Base, Tier.Reinforced));
            Assert.AreEqual(1000 - 100 - 80, b.Gold);
            Assert.AreEqual(Tier.Reinforced, t.Tier);
            Assert.AreEqual(180, t.Invested);
        }

        [Test]
        public void Not_enough_gold_is_refused()
        {
            var b = WithGold(179);
            Tower t = Place(b);
            Assert.AreEqual(79, b.Gold);
            Assert.IsFalse(b.TryUpgrade(t.Id, Tier.Base, Tier.Reinforced));
            Assert.AreEqual(79, b.Gold);
            Assert.AreEqual(Tier.Base, t.Tier);
            Assert.AreEqual(100, t.Invested);
        }

        [Test]
        public void Unknown_id_is_refused()
        {
            var b = WithGold(1000);
            Assert.IsFalse(b.TryUpgrade(42, Tier.Base, Tier.Reinforced));
            Assert.IsFalse(b.TrySell(42, out int refund));
            Assert.AreEqual(0, refund);
            Assert.DoesNotThrow(() => b.SetPriority(42, TargetPriority.Closest));
            Assert.AreEqual(1000, b.Gold);
        }

        [Test]
        public void Sell_returns_seventy_percent()
        {
            var b = WithGold(1000);
            Tower t = Place(b);
            Upgrade(b, t, Tier.Reinforced);
            int gold = b.Gold;
            var ev = new List<BattleEvent>();
            b.DrainEvents(ev);
            ev.Clear();

            Assert.AreEqual(126, b.RefundFor(t));
            Assert.IsTrue(b.TrySell(t.Id, out int refund));
            Assert.AreEqual(126, refund);
            Assert.AreEqual(gold + 126, b.Gold);
            Assert.AreEqual(0, b.Towers.Count);

            b.DrainEvents(ev);
            var sold = ev.Find(e => e.Type == BattleEventType.TowerSold);
            Assert.AreEqual(t.Id, sold.Id);
            Assert.AreEqual(126f, sold.Amount);
            Assert.AreEqual(Beside5, sold.Position);
        }

        [Test]
        public void Selling_twice_pays_once()
        {
            var b = WithGold(1000);
            Tower t = Place(b);
            Assert.IsTrue(b.TrySell(t.Id, out int first));
            int gold = b.Gold;
            Assert.IsFalse(b.TrySell(t.Id, out int second));
            Assert.AreEqual(70, first);
            Assert.AreEqual(0, second);
            Assert.AreEqual(gold, b.Gold);
        }

        [Test]
        public void Selling_mid_shot_is_safe()
        {
            var b = WithGold(1000);
            b.StartNextWave();
            Tower t = Place(b);
            var ev = new List<BattleEvent>();
            for (int i = 0; i < 1200 && !ev.Exists(e => e.Type == BattleEventType.TowerFired); i++)
            {
                b.Tick(1f / 60f);
                b.DrainEvents(ev);
            }
            Assert.AreEqual(1, b.Projectiles.Count);

            Assert.IsTrue(b.TrySell(t.Id, out _));
            Assert.DoesNotThrow(() => Run(b, 0.5f, ev));
            Assert.AreEqual(1, Count(ev, BattleEventType.ProjectileImpact));
            Assert.AreEqual(1, Count(ev, BattleEventType.EnemyHit));
            Assert.AreEqual(0, b.Projectiles.Count);
        }

        [Test]
        public void Upgrade_and_sell_do_nothing_after_the_battle_ends()
        {
            var b = WithGold(1000);
            Tower t = Place(b);
            b.StartNextWave();
            Run(b, 0.1f);
            b.Damage(b.Enemies[0], 5000f);
            Run(b, 0.1f);
            Assert.AreEqual(BattleState.Won, b.State);

            int gold = b.Gold;
            Assert.IsFalse(b.TryUpgrade(t.Id, Tier.Base, Tier.Reinforced));
            Assert.IsFalse(b.TrySell(t.Id, out _));
            Assert.AreEqual(gold, b.Gold);
            Assert.AreEqual(Tier.Base, t.Tier);
            Assert.AreEqual(1, b.Towers.Count);

            var lost = Make(new[] { new WaveDef(Minions(1)) }, 1, 1000f, 1000);
            Tower lt = Place(lost);
            lost.StartNextWave();
            RunUntilState(lost, BattleState.Lost);
            Assert.IsFalse(lost.TryUpgrade(lt.Id, Tier.Base, Tier.Reinforced));
            Assert.IsFalse(lost.TrySell(lt.Id, out _));
            Assert.AreEqual(1, lost.Towers.Count);
        }

        static void RunUntilState(Battle b, BattleState state)
        {
            for (int i = 0; i < 3600 && b.State != state; i++) b.Tick(1f / 60f);
            Assert.AreEqual(state, b.State);
        }

        [Test]
        public void Upgrade_changes_stats_now_and_raises_event()
        {
            var b = WithGold(1000);
            Tower t = Place(b);
            var ev = new List<BattleEvent>();
            b.DrainEvents(ev);
            ev.Clear();

            Upgrade(b, t, Tier.Reinforced);
            Assert.AreSame(TowerCatalog.Stats(TowerKind.Archer, Tier.Reinforced), t.Stats);
            b.DrainEvents(ev);
            var up = ev.Find(e => e.Type == BattleEventType.TowerUpgraded);
            Assert.AreEqual(t.Id, up.Id);
            Assert.AreEqual(Beside5, up.Position);
            Assert.AreEqual((float)(int)Tier.Reinforced, up.Amount);
        }

        [Test]
        public void Upgrade_keeps_priority_and_clamps_cooldown_and_cancels_burst()
        {
            var b = WithGold(5000, 2);
            b.StartNextWave();
            Tower t = Place(b);
            Upgrade(b, t, Tier.Reinforced);
            Upgrade(b, t, Tier.BranchA); // 연발 3발, 간격 0.9
            b.SetPriority(t.Id, TargetPriority.Closest);
            Assert.AreEqual(TargetPriority.Closest, t.Priority);

            t.Cooldown = 5f;
            t.BurstLeft = 2;
            Upgrade(b, t, Tier.FinalA); // 간격 0.9
            Assert.AreEqual(TargetPriority.Closest, t.Priority);
            Assert.AreEqual(0.9f, t.Cooldown, 1e-5f);
            Assert.AreEqual(0, t.BurstLeft);

            var other = Place2(b);
            other.Cooldown = 0.3f;
            Upgrade(b, other, Tier.Reinforced);
            Assert.AreEqual(0.3f, other.Cooldown, 1e-5f); // 더 짧으면 그대로
        }

        static Tower Place2(Battle b)
        {
            Assert.IsTrue(b.TryPlace(TowerKind.Archer, new Vec2(2, 2), out Tower t));
            return t;
        }

        [Test]
        public void Flying_projectile_keeps_launch_stats()
        {
            var b = WithGold(1000);
            b.StartNextWave();
            Tower t = Place(b);
            var ev = new List<BattleEvent>();
            for (int i = 0; i < 1200 && !ev.Exists(e => e.Type == BattleEventType.TowerFired); i++)
            {
                b.Tick(1f / 60f);
                b.DrainEvents(ev);
            }
            Assert.AreEqual(1, b.Projectiles.Count);
            float launchDamage = t.Stats.Damage;
            Upgrade(b, t, Tier.Reinforced);
            Assert.AreNotEqual(launchDamage, t.Stats.Damage);
            Run(b, 0.5f, ev);
            var hit = ev.Find(e => e.Type == BattleEventType.EnemyHit);
            Assert.AreEqual(launchDamage, hit.Amount, 1e-4f);
        }
    }
}
