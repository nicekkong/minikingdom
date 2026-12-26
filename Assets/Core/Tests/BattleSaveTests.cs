using System.Linq;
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

        // ---- 영웅 ----

        static WaveDef[] TwoWaves => new[] { new WaveDef(TestBattles.Minions(1)), new WaveDef(TestBattles.Minions(1)) };

        static Battle ResumeTest(BattleSave save, float minionHp) =>
            Battle.Resume(TestBattles.Config(TwoWaves, 20, minionHp, 1000), Reread(save));

        static void AssertSameHero(Hero was, Hero now)
        {
            Assert.That(now, Is.Not.Null);
            Assert.That(now.Kind, Is.EqualTo(was.Kind));
            Assert.That(now.State, Is.EqualTo(was.State));
            Assert.That(now.Hp, Is.EqualTo(was.Hp));
            Assert.That(now.PathDistance, Is.EqualTo(was.PathDistance));
            Assert.That(now.Destination, Is.EqualTo(was.Destination));
            Assert.That(now.Position.X, Is.EqualTo(was.Position.X));
            Assert.That(now.Position.Y, Is.EqualTo(was.Position.Y));
            Assert.That(now.RespawnLeft, Is.EqualTo(was.RespawnLeft));
            Assert.That(now.SpecialLeft, Is.EqualTo(was.SpecialLeft));
            Assert.That(now.Blocking.Count, Is.EqualTo(0));
        }

        [Test]
        public void Save_round_trips_walking_and_dead_hero()
        {
            // 걷는 중: 바바리안이 첫 웨이브를 막고, 회오리를 쓴 뒤 걸어가는 동안 저장한다.
            Battle walking = TestBattles.Make(TwoWaves, 20, 5f, 1000);
            Assert.That(walking.TryHireHero(HeroKind.Barbarian, new Vec2(5, 0)), Is.EqualTo(HeroResult.Ok));
            walking.StartNextWave();
            RunToIntermission(walking, 1);
            Assert.That(walking.TrySpecial(default), Is.EqualTo(HeroResult.Ok));
            Assert.That(walking.TryMoveHero(new Vec2(1, 0)), Is.EqualTo(HeroResult.Ok));
            TestBattles.Run(walking, 0.5f);
            walking.Hero.Hp = 123.456f;
            Assert.That(walking.Hero.State, Is.EqualTo(HeroState.Walking));
            Assert.That(walking.Hero.SpecialLeft, Is.GreaterThan(0f));

            BattleSave save = walking.Snapshot("test");
            Assert.That(save.Write(), Does.Contain("\nhero 1 "));
            Battle resumed = ResumeTest(save, 5f);
            Assert.That(resumed, Is.Not.Null);
            Assert.That(resumed.HeroHired, Is.True);
            AssertSameHero(walking.Hero, resumed.Hero);

            // 쓰러진 중: 마법사가 튼튼한 병사에게 쓰러지고, 병사가 빠져나가 웨이브가 끝난 뒤 저장한다.
            Battle dead = TestBattles.Make(TwoWaves, 20, 1000f, 1000);
            Assert.That(dead.TryHireHero(HeroKind.Mage, new Vec2(5, 0)), Is.EqualTo(HeroResult.Ok));
            dead.StartNextWave();
            RunToIntermission(dead, 1);
            Assert.That(dead.Hero.State, Is.EqualTo(HeroState.Dead));
            Assert.That(dead.Hero.RespawnLeft, Is.GreaterThan(0f));

            Battle back = ResumeTest(dead.Snapshot("test"), 1000f);
            Assert.That(back, Is.Not.Null);
            AssertSameHero(dead.Hero, back.Hero);

            // 이어 한 영웅도 같은 때에 같은 자리에서 일어난다.
            float respawn = dead.Hero.RespawnLeft;
            TestBattles.Run(dead, respawn + 0.1f);
            TestBattles.Run(back, respawn + 0.1f);
            Assert.That(back.Hero.State, Is.EqualTo(HeroState.Standing));
            AssertSameHero(dead.Hero, back.Hero);
        }

        [Test]
        public void Save_without_hero_line_still_reads()
        {
            const string old = "mk-save 1\nmap test\nwave 1\ngold 300\nlives 20\nkills 3\ntowers 0\nend\n";
            Assert.IsTrue(BattleSave.TryRead(old, out BattleSave save));
            Assert.That(save.Hero, Is.Null);
            Assert.That(save.Write(), Is.EqualTo(old), "영웅이 없으면 줄을 쓰지 않는다");

            Battle resumed = Battle.Resume(TestBattles.Config(TwoWaves, 20, 30f, 1000), save);
            Assert.That(resumed, Is.Not.Null);
            Assert.That(resumed.HeroHired, Is.False);
            Assert.That(resumed.Hero, Is.Null);
            Assert.That(resumed.TryHireHero(HeroKind.Knight, new Vec2(5, 0)), Is.EqualTo(HeroResult.Ok), "아직 부를 수 있다");
        }

        [Test]
        public void Hired_hero_cannot_be_hired_again_after_resume()
        {
            Battle battle = TestBattles.Make(TwoWaves, 20, 5f, 1000);
            Assert.That(battle.TryHireHero(HeroKind.Knight, new Vec2(5, 0)), Is.EqualTo(HeroResult.Ok));
            battle.StartNextWave();
            RunToIntermission(battle, 1);

            Battle resumed = ResumeTest(battle.Snapshot("test"), 5f);
            Assert.That(resumed.HeroHired, Is.True);
            int gold = resumed.Gold;
            Assert.That(resumed.TryHireHero(HeroKind.Mage, new Vec2(3, 0)), Is.EqualTo(HeroResult.AlreadyHired));
            Assert.That(resumed.Gold, Is.EqualTo(gold));
            Assert.That(resumed.Hero.Kind, Is.EqualTo(HeroKind.Knight));
        }

        [Test]
        public void Bad_hero_line_is_refused()
        {
            Battle battle = TestBattles.Make(TwoWaves, 20, 5f, 1000);
            Assert.That(battle.TryHireHero(HeroKind.Knight, new Vec2(5, 0)), Is.EqualTo(HeroResult.Ok));
            battle.StartNextWave();
            RunToIntermission(battle, 1);
            BattleSave good = battle.Snapshot("test");
            string text = good.Write();
            Refused(text.Replace("\nhero 0 ", "\nhero 9 "));
            Refused(text.Replace("\nhero 0 ", "\nhero 0 NaN "));
            Refused(text.Replace("\nhero 0 ", "\nhero "));
            Refused(text.Replace("\nend", "\n" + text.Split('\n').First(l => l.StartsWith("hero ")) + "\nend"));

            void Refuse(System.Action<SavedHero> spoil, string why)
            {
                BattleSave save = Reread(good);
                spoil(save.Hero);
                Assert.That(Battle.Resume(TestBattles.Config(TwoWaves, 20, 5f, 1000), save), Is.Null, why);
            }
            Assert.That(ResumeTest(good, 5f), Is.Not.Null);
            Refuse(h => h.PathDistance = 50f, "길 밖");
            Refuse(h => h.Destination = -1f, "목적지가 길 밖");
            Refuse(h => h.Hp = 0f, "체력 없이 살아 있다");
            Refuse(h => h.RespawnLeft = 5f, "체력이 있는데 쓰러져 있다");
            Refuse(h => { h.Hp = 0f; h.RespawnLeft = 5f; h.Destination = h.PathDistance + 1f; }, "쓰러진 채로 걷는다");
            Refuse(h => h.SpecialLeft = -1f, "쿨타임이 음수");
            Refuse(h => { h.Hp = 0f; h.RespawnLeft = -1f; }, "부활 시간이 음수");
        }

        // 영웅 값을 줄인 뒤의 예전 저장처럼 최댓값을 넘는 체력, 쿨타임, 부활 시간은 버리지 않고 최댓값으로 자른다.
        [Test]
        public void Hero_values_over_the_limit_are_clamped()
        {
            Battle battle = TestBattles.Make(TwoWaves, 20, 5f, 1000);
            Assert.That(battle.TryHireHero(HeroKind.Knight, new Vec2(5, 0)), Is.EqualTo(HeroResult.Ok));
            battle.StartNextWave();
            RunToIntermission(battle, 1);
            BattleSave good = battle.Snapshot("test");
            HeroStats s = HeroCatalog.Stats(HeroKind.Knight);

            BattleSave living = Reread(good);
            living.Hero.Hp = 1e6f;
            living.Hero.SpecialLeft = 1e3f;
            Hero hero = Battle.Resume(TestBattles.Config(TwoWaves, 20, 5f, 1000), living).Hero;
            Assert.That(hero.Hp, Is.EqualTo(s.MaxHp));
            Assert.That(hero.SpecialLeft, Is.EqualTo(s.SpecialCooldown));

            BattleSave dead = Reread(good);
            dead.Hero.Hp = 0f;
            dead.Hero.Destination = dead.Hero.PathDistance;
            dead.Hero.RespawnLeft = 1e3f;
            Hero fallen = Battle.Resume(TestBattles.Config(TwoWaves, 20, 5f, 1000), dead).Hero;
            Assert.That(fallen.State, Is.EqualTo(HeroState.Dead));
            Assert.That(fallen.RespawnLeft, Is.EqualTo(s.RespawnSeconds));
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
