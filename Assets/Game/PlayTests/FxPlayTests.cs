#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MiniKingdom.Game.PlayTests
{
    /// <summary>효과와 소리를 모두 켠 채 실제로 재생한다. 오류가 기록되면 실패한다.</summary>
    public class FxPlayTests : TouchPlayTests
    {
        static int Objects() => Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Length;

        IEnumerator Waves(int count)
        {
            for (int wave = 0; wave < count; wave++)
            {
                _runner.Battle.StartNextWave();
                _runner.Speed = 2;
                while (_runner.Battle.State == BattleState.Fighting) yield return null;
            }
        }

        void Build()
        {
            BattleConfig slice = MeadowVillage.CreateBattle();
            _runner.Begin(new BattleConfig(slice.Map, slice.Waves, slice.Enemies, 5000, 999));
            foreach (Vec2 at in new[] { new Vec2(-1.2f, 1.7f), new Vec2(2.2f, -1.0f) })
            {
                _runner.Battle.TryPlace(TowerKind.Catapult, at, out Tower tower);
                foreach (Tier tier in new[] { Tier.Reinforced, Tier.BranchB, Tier.FinalB }) _runner.Battle.TryUpgrade(tower.Id, tower.Tier, tier);
            }
            _runner.Battle.TryPlace(TowerKind.Archer, new Vec2(0.9f, 1.7f), out _);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Waves_at_double_speed_with_everything_on()
        {
            var fx = Object.FindAnyObjectByType<FxDirector>();
            var sound = Object.FindAnyObjectByType<SoundDirector>();
            var rewards = Object.FindAnyObjectByType<RewardPopups>();
            _flow.StartBattle();
            Time.timeScale = 3f;
            Build();
            int earned = 0, mostVoices = 0, mostParticles = 0;
            _runner.OnBattleEvent += e => { if (e.Type == BattleEventType.EnemyDied) earned += (int)e.Amount; };
            var probe = new GameObject("Probe").AddComponent<AfterViews>();
            probe.Check = () =>
            {
                mostVoices = Mathf.Max(mostVoices, sound.BattleVoices);
                mostParticles = Mathf.Max(mostParticles, fx.ParticleCount);
            };
            yield return Waves(2);
            Assert.That(earned, Is.GreaterThan(0));
            Assert.That(mostVoices, Is.InRange(2, SoundDirector.MaxVoices + 1));
            Assert.That(mostParticles, Is.InRange(10, 500));
            int warm = Objects(), sources = sound.GetComponents<AudioSource>().Length;

            _runner.Restart();
            Build();
            yield return Waves(2);
            Assert.That(Objects(), Is.LessThanOrEqualTo(warm), "한 번 데워진 뒤에는 새로 만들지 않는다");
            Assert.That(sound.GetComponents<AudioSource>().Length, Is.EqualTo(sources));
            Assert.That(rewards.Created, Is.EqualTo(RewardPopups.Max));

            // 한창 싸우는 중에 다시 시작한다.
            _runner.Battle.StartNextWave();
            while (sound.BattleVoices == 0 || fx.ParticleCount == 0) yield return null;
            _runner.Restart();
            yield return null;
            yield return null;
            Assert.That(sound.BattleVoices + fx.ParticleCount + rewards.Count, Is.Zero);
            AudioSource[] playing = sound.GetComponents<AudioSource>().Where(s => s.isPlaying && s.clip != sound.Bank.BattleMusic && s.clip != sound.Bank.MenuMusic).ToArray();
            Assert.That(playing, Is.Empty);
            Assert.That(Object.FindAnyObjectByType<WaveSign>(), Is.Null);
            Assert.That(Object.FindAnyObjectByType<LeakFlash>(), Is.Null);
            LogAssert.NoUnexpectedReceived();
        }

        // 새 타워 셋과 새 적 셋을 모두 켜고 두 번 싸운다. 두 번째에는 새로 만드는 것이 없고 오류도 없다.
        void BuildNew()
        {
            BattleConfig slice = MeadowVillage.CreateBattle();
            var groups = new[] { (EnemyKind.Minion, 24), (EnemyKind.Rogue, 8), (EnemyKind.Shield, 4), (EnemyKind.Mage, 3), (EnemyKind.King, 1) };
            var defs = groups.ToDictionary(g => g.Item1, g =>
            {
                EnemyDef d = EnemyCatalog.All[g.Item1];
                return new EnemyDef(g.Item1, g.Item1 == EnemyKind.King ? 900f : d.Hp, d.Speed * 1.5f, d.Reward, 0, d.HeroDamage, d.HeroInterval, d.SoldierDamage, d.SoldierInterval, d.Armor, d.ControlResist, d.ReviveEvery, d.ReviveRange, d.ReviveCount, d.SummonCount);
            });
            var wave = new WaveDef(groups.Select(g => new SpawnGroup(g.Item1, g.Item2, 0.25f, 0f)).ToArray());
            _runner.Begin(new BattleConfig(slice.Map, new[] { wave, wave }, defs, 50000, 999));
            var plan = new[]
            {
                (TowerKind.Magic, new Vec2(-1.2f, 1.7f), new[] { Tier.Reinforced, Tier.BranchA, Tier.FinalA }),
                (TowerKind.Magic, new Vec2(0.9f, 1.7f), new[] { Tier.Reinforced, Tier.BranchB, Tier.FinalB }),
                (TowerKind.Frost, new Vec2(2.2f, -1.0f), new[] { Tier.Reinforced, Tier.BranchA }),
                (TowerKind.Frost, new Vec2(-2.0f, -1.0f), new[] { Tier.Reinforced, Tier.BranchB }),
                (TowerKind.Mine, new Vec2(-3.4f, 1.7f), new[] { Tier.Reinforced, Tier.BranchB }),
            };
            foreach ((TowerKind kind, Vec2 at, Tier[] steps) in plan)
            {
                Assert.That(_runner.Battle.TryPlace(kind, at, out Tower tower), Is.True, $"{kind} {at.X}, {at.Y}");
                foreach (Tier tier in steps) _runner.Battle.TryUpgrade(tower.Id, tower.Tier, tier);
            }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator New_towers_and_enemies_play_without_new_objects()
        {
            var sound = Object.FindAnyObjectByType<SoundDirector>();
            _flow.StartBattle();
            Time.timeScale = 3f;
            BuildNew();
            var seen = new System.Collections.Generic.HashSet<BattleEventType>();
            _runner.OnBattleEvent += e => seen.Add(e.Type);
            yield return Waves(2);
            Assert.That(seen, Is.SupersetOf(new[]
            {
                BattleEventType.ChainJumped, BattleEventType.BeamTick, BattleEventType.FrostPulse, BattleEventType.Frozen,
                BattleEventType.MinePaid, BattleEventType.BountyPaid, BattleEventType.KingSummoned,
            }));
            int warm = Objects(), sources = sound.GetComponents<AudioSource>().Length;

            _runner.Restart();
            BuildNew();
            yield return Waves(2);
            yield return null; // 소리는 LateUpdate에서 전투가 끝난 것을 본다
            Assert.That(Objects(), Is.LessThanOrEqualTo(warm), "한 번 데워진 뒤에는 새로 만들지 않는다");
            Assert.That(sound.GetComponents<AudioSource>().Length, Is.EqualTo(sources));
            Assert.That(sound.BeamLoops, Is.Zero);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Buttons_click_and_unaffordable_cards_refuse()
        {
            var sound = Object.FindAnyObjectByType<SoundDirector>();
            yield return Wait(AfterFade);
            int clicks = 0;
            var probe = new GameObject("Probe").AddComponent<AfterViews>();
            probe.Check = () => clicks = Mathf.Max(clicks, sound.Playing(Sfx.Button));
            yield return Tap(Centre("Play"));
            Assert.That(clicks, Is.EqualTo(1));

            yield return Wait(AfterFade);
            yield return Tap(Centre("Map " + MeadowVillage.Id));
            yield return Wait(AfterFade);
            BattleConfig slice = MeadowVillage.CreateBattle();
            _runner.Begin(new BattleConfig(slice.Map, slice.Waves, slice.Enemies, 10, 20));
            yield return null;
            yield return Tap(Centre("Archer Card"));
            Assert.That(sound.Playing(Sfx.Denied), Is.EqualTo(1));
            Assert.That(sound.Playing(Sfx.Button), Is.Zero);
        }
    }
}
#endif
