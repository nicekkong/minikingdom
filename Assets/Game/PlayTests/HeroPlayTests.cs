#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using MiniKingdom.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MiniKingdom.Game.PlayTests
{
    /// <summary>영웅을 실제로 재생한다: 부르기, 걷기, 쓰러져 묘비, 부활, 세 특수 공격과 유성의 효과와 소리.</summary>
    public class HeroPlayTests : TouchPlayTests
    {
        const float Near = 6f, Far = 12f; // 길을 따라 영웅을 세울 거리

        BattleViews _views;
        FxDirector _fx;
        SoundDirector _sound;

        static Vec2 OnPath(float distance) => MeadowVillage.Map.Path.PointAt(distance);

        // heroDamage가 크면 막힌 적의 한 방에 영웅이 쓰러진다.
        void Begin(int minions, float heroDamage)
        {
            _views = Object.FindAnyObjectByType<BattleViews>();
            _fx = Object.FindAnyObjectByType<FxDirector>();
            _sound = Object.FindAnyObjectByType<SoundDirector>();
            var defs = new Dictionary<EnemyKind, EnemyDef>
            {
                { EnemyKind.Minion, new EnemyDef(EnemyKind.Minion, 100000f, 1.1f, 4, 1, heroDamage: heroDamage, heroInterval: 0.5f) },
            };
            var waves = new[] { new WaveDef(new SpawnGroup(EnemyKind.Minion, minions, 0.6f, 0f)), new WaveDef(new SpawnGroup(EnemyKind.Minion, 1, 1f, 0f)) };
            _runner.Begin(new BattleConfig(MeadowVillage.Map, waves, defs, 5000, 999));
        }

        IEnumerator Until(Func<bool> done, float seconds = 20f)
        {
            float waited = 0f;
            while (!done())
            {
                waited += Time.unscaledDeltaTime;
                Assert.That(waited, Is.LessThan(seconds), "시간 안에 조건이 이루어지지 않았다");
                yield return null;
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator HeroView_follows_battle_state()
        {
            _flow.StartBattle();
            Begin(minions: 1, heroDamage: 1000f);
            yield return null;
            Assert.That(_views.Hero, Is.Null, "부르기 전에는 영웅이 없다");

            Assert.That(_runner.Battle.TryHireHero(HeroKind.Knight, OnPath(Near)), Is.EqualTo(HeroResult.Ok));
            yield return null;
            HeroView hero = _views.Hero;
            Assert.That(hero != null && hero.gameObject.activeInHierarchy, Is.True, "부르면 보인다");
            Assert.That(hero.Kind, Is.EqualTo(HeroKind.Knight));
            Assert.That(hero.BodyShown && !hero.GraveShown, Is.True);
            Vec2 at = _runner.Battle.Hero.Position;
            Assert.That(Vector3.Distance(hero.transform.position, new Vector3(at.X, 0f, at.Y)), Is.LessThan(0.05f));

            Assert.That(_runner.Battle.TryMoveHero(OnPath(Far)), Is.EqualTo(HeroResult.Ok));
            yield return null;
            yield return null;
            Assert.That(hero.Pose, Is.EqualTo(HeroPose.Walk), "걸으면 걷기 동작을 한다");
            var animator = hero.GetComponentInChildren<Animator>();
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Move") || animator.GetNextAnimatorStateInfo(0).IsName("Move"), Is.True);
            Time.timeScale = 3f;
            _runner.Speed = 2;
            yield return Until(() => _runner.Battle.Hero.State == HeroState.Standing);
            yield return null;
            Assert.That(hero.Pose, Is.EqualTo(HeroPose.Idle), "다 걸으면 선다");

            // 막힌 적의 한 방에 쓰러진다. 조금 뒤 몸이 사라지고 묘비가 선다.
            _runner.Battle.StartNextWave();
            yield return Until(() => _runner.Battle.Hero.State == HeroState.Dead);
            yield return null;
            Assert.That(hero.Pose, Is.EqualTo(HeroPose.Dying));
            yield return Until(() => hero.GraveShown);
            Assert.That(hero.BodyShown, Is.False, "묘비만 남는다");
            Vector3 grave = hero.transform.position;

            // 쓰러진 자리에서 다시 선다.
            yield return Until(() => _runner.Battle.Hero.State != HeroState.Dead, 30f);
            yield return null;
            Assert.That(hero.GraveShown, Is.False);
            Assert.That(hero.BodyShown, Is.True);
            Assert.That(hero.Pose, Is.EqualTo(HeroPose.Rising));
            Assert.That(Vector3.Distance(hero.transform.position, grave), Is.LessThan(0.01f));
            yield return Until(() => hero.Pose == HeroPose.Idle);

            _runner.Restart();
            yield return null;
            Assert.That(_views.Hero, Is.Null, "다시 시작하면 영웅도 사라진다");
            Assert.That(hero.gameObject.activeSelf, Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        // 세 특수 공격과 유성 낙하마다 효과가 나고 그 소리가 한 번 난다.
        [UnityTest, Timeout(120000)]
        public IEnumerator Hero_specials_play_fx_and_sfx()
        {
            _flow.StartBattle();
            var cases = new[] { (HeroKind.Knight, Sfx.HeroTaunt), (HeroKind.Barbarian, Sfx.HeroWhirl), (HeroKind.Mage, Sfx.MeteorCall) };
            foreach ((HeroKind kind, Sfx sfx) in cases)
            {
                Begin(minions: 4, heroDamage: 1f);
                yield return null;
                yield return null;
                Assert.That(_runner.Battle.TryHireHero(kind, OnPath(Near)), Is.EqualTo(HeroResult.Ok), kind.ToString());
                yield return Wait(1.2f); // 부를 때의 효과와 소리가 사라진다
                int before = _fx.ParticleCount;
                Assert.That(_sound.Playing(sfx), Is.Zero);

                Vec2 target = kind == HeroKind.Mage ? OnPath(Near - 1.5f) : default;
                Assert.That(_runner.Battle.TrySpecial(target), Is.EqualTo(HeroResult.Ok), kind.ToString());
                yield return null;
                Assert.That(_fx.ParticleCount, Is.GreaterThan(before), kind + ": 효과가 난다");
                Assert.That(_sound.Playing(sfx), Is.EqualTo(1), kind + ": 소리가 한 번 난다");
                Assert.That(_views.Hero.Pose, Is.EqualTo(HeroPose.Special), kind.ToString());
                if (kind != HeroKind.Mage) continue;

                Assert.That(_fx.MeteorFalling, Is.True, "유성이 떨어진다");
                bool landed = false;
                void Look(BattleEvent e) => landed |= e.Type == BattleEventType.MeteorImpact;
                _runner.OnBattleEvent += Look;
                int falling = 0;
                for (float waited = 0f; !landed; waited += Time.unscaledDeltaTime)
                {
                    Assert.That(waited, Is.LessThan(5f), "유성이 떨어지지 않았다");
                    falling = _fx.ParticleCount; // 떨어지는 동안 흘리는 불똥
                    yield return null;
                }
                _runner.OnBattleEvent -= Look;
                Assert.That(_fx.MeteorFalling, Is.False);
                Assert.That(_fx.ParticleCount, Is.GreaterThan(falling + 10), "유성이 떨어진 자리에 효과가 난다");
                Assert.That(_sound.Playing(Sfx.MeteorImpact), Is.EqualTo(1));
            }
            LogAssert.NoUnexpectedReceived();
        }
    }
}
#endif
