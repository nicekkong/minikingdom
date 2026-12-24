using NUnit.Framework;

namespace MiniKingdom.Core.Tests
{
    public class BattleSaveTests
    {
        // 초원 마을에 타워 몇 기를 세우고 첫 웨이브를 막은 전투.
        static Battle AfterFirstWave()
        {
            var battle = new Battle(Rich());
            Place(battle, TowerKind.Archer, -3f, 1.7f, Tier.Reinforced, Tier.BranchA);
            Place(battle, TowerKind.Catapult, 2.2f, -1.0f, Tier.Reinforced);
            Place(battle, TowerKind.Frost, 0f, 1.7f);
            Place(battle, TowerKind.Magic, -2f, -1.0f, Tier.Reinforced, Tier.BranchB);
            Place(battle, TowerKind.Mine, 5.4f, -3.85f);
            battle.SetPriority(battle.Towers[0].Id, TargetPriority.Strongest);
            battle.StartNextWave();
            RunToIntermission(battle, 1);
            return battle;
        }

        static BattleConfig Rich()
        {
            BattleConfig meadow = MeadowVillage.CreateBattle();
            return new BattleConfig(meadow.Map, meadow.Waves, meadow.Enemies, 2000, meadow.StartLives);
        }

        static void Place(Battle battle, TowerKind kind, float x, float y, params Tier[] upgrades)
        {
            Assert.IsTrue(battle.TryPlace(kind, new Vec2(x, y), out Tower tower), $"{kind} {x}, {y}");
            foreach (Tier tier in upgrades) Assert.IsTrue(battle.TryUpgrade(tower.Id, tower.Tier, tier));
        }

        // 카운트다운은 저절로 끝나게 두고, cleared번째 웨이브를 막을 때까지 진행한다.
        static void RunToIntermission(Battle battle, int cleared)
        {
            for (int i = 0; i < 60 * 600; i++)
            {
                if (battle.State == BattleState.Intermission && battle.WavesStarted == cleared) return;
                battle.Tick(BattleClock.Step);
            }
            Assert.Fail($"{cleared}번째 웨이브를 막지 못했다: {battle.State} {battle.WavesStarted}");
        }

        static BattleSave Reread(BattleSave save)
        {
            Assert.IsTrue(BattleSave.TryRead(save.Write(), out BattleSave read), save.Write());
            return read;
        }

        [Test]
        public void Round_trip_keeps_towers_gold_lives_wave()
        {
            Battle battle = AfterFirstWave();
            BattleSave save = battle.Snapshot(MeadowVillage.Id);
            save.Kills = 8;
            Assert.That(save.Write(), Does.StartWith("mk-save 1\n"));

            BattleSave read = Reread(save);
            Assert.That(read.MapId, Is.EqualTo(MeadowVillage.Id));
            Assert.That(read.Kills, Is.EqualTo(8));

            Battle resumed = Battle.Resume(Rich(), read);
            Assert.That(resumed, Is.Not.Null);
            Assert.That(resumed.State, Is.EqualTo(BattleState.Intermission));
            Assert.That(resumed.Countdown, Is.EqualTo(Battle.IntermissionSeconds));
            Assert.That(resumed.Gold, Is.EqualTo(battle.Gold));
            Assert.That(resumed.Lives, Is.EqualTo(battle.Lives));
            Assert.That(resumed.WavesStarted, Is.EqualTo(1));
            Assert.That(resumed.Towers.Count, Is.EqualTo(battle.Towers.Count));
            for (int i = 0; i < battle.Towers.Count; i++)
            {
                Tower was = battle.Towers[i], now = resumed.Towers[i];
                Assert.That(now.Kind, Is.EqualTo(was.Kind));
                Assert.That(now.Tier, Is.EqualTo(was.Tier));
                Assert.That(now.Position.X, Is.EqualTo(was.Position.X));
                Assert.That(now.Position.Y, Is.EqualTo(was.Position.Y));
                Assert.That(now.Priority, Is.EqualTo(was.Priority));
                Assert.That(now.Invested, Is.EqualTo(was.Invested));
            }
            var events = new System.Collections.Generic.List<BattleEvent>();
            resumed.DrainEvents(events);
            Assert.That(events, Is.Empty, "되살린 타워는 새로 놓은 것이 아니다");
        }

        [Test]
        public void Resumed_battle_plays_on_like_the_original()
        {
            Battle original = AfterFirstWave();
            Battle resumed = Battle.Resume(Rich(), Reread(original.Snapshot(MeadowVillage.Id)));

            RunToIntermission(original, 4);
            RunToIntermission(resumed, 4);

            Assert.That(resumed.Gold, Is.EqualTo(original.Gold));
            Assert.That(resumed.Lives, Is.EqualTo(original.Lives));
        }

        [Test]
        public void Snapshot_only_between_waves()
        {
            Battle battle = TestBattles.Make(waveCount: 2);
            Assert.That(battle.Snapshot("test"), Is.Null, "준비 중");
            battle.StartNextWave();
            Assert.That(battle.Snapshot("test"), Is.Null, "싸우는 중");
            RunToIntermission(battle, 1);
            Assert.That(battle.Snapshot("test"), Is.Not.Null);
            battle.StartNextWave();
            TestBattles.Run(battle, 30f);
            Assert.That(battle.State, Is.EqualTo(BattleState.Won));
            Assert.That(battle.Snapshot("test"), Is.Null, "끝난 뒤");
        }

        [Test]
        public void Garbage_and_old_versions_are_refused()
        {
            string good = AfterFirstWave().Snapshot(MeadowVillage.Id).Write();
            Refused(null);
            Refused("");
            Refused("hello");
            Refused(good.Replace("mk-save 1", "mk-save 0"));
            Refused(good.Replace("mk-save 1", "mk-save 2"));
            // 어디에서 잘려도 거절한다(마지막 줄바꿈 하나만 빠진 것은 온전하다).
            for (int length = 0; length < good.Length - 1; length++) Refused(good.Substring(0, length));
            Refused(good.Replace("gold ", "gold x"));
            Refused(good.Replace("lives ", "lives 1.5"));
            Refused(good.Replace("towers 5", "towers 999999999"));
            Refused(good.Replace("towers 5", "towers -1"));
            Refused(good.Replace("tower 0 ", "tower 99 "));
            Refused(good.Replace("tower 0 ", "tower Archer "));
            Refused(good.Replace("-3 ", "NaN "));
            Refused(good + "more\n");
        }

        static void Refused(string text)
        {
            Assert.IsFalse(BattleSave.TryRead(text, out BattleSave save), text);
            Assert.That(save, Is.Null);
        }

        [Test]
        public void Unknown_map_or_bad_tower_spot_is_refused()
        {
            BattleSave good = AfterFirstWave().Snapshot(MeadowVillage.Id);
            void Refuse(System.Action<BattleSave> spoil, string why)
            {
                BattleSave save = Reread(good);
                spoil(save);
                Assert.That(Battle.Resume(Rich(), save), Is.Null, why);
            }
            Assert.That(Battle.Resume(Rich(), Reread(good)), Is.Not.Null);
            Refuse(s => s.MapId = "nowhere", "모르는 지도");
            Refuse(s => s.WavesCleared = 0, "막은 웨이브가 없다");
            Refuse(s => s.WavesCleared = Rich().Waves.Count, "웨이브 수가 맞지 않는다");
            Refuse(s => s.Lives = 0, "진 판");
            Refuse(s => s.Towers[0].X = 100f, "판 밖");
            Refuse(s => { s.Towers[1].X = s.Towers[0].X; s.Towers[1].Y = s.Towers[0].Y; }, "겹친 타워");
            Refuse(s =>
            {
                Vec2 road = MeadowVillage.Map.Path.PointAt(3f);
                s.Towers[0].X = road.X;
                s.Towers[0].Y = road.Y;
            }, "길 위");
            Refuse(s => { foreach (SavedTower t in s.Towers) t.Kind = TowerKind.Mine; }, "금광이 너무 많다");
        }
    }
}
