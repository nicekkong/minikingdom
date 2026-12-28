#if MK_STRESS || UNITY_EDITOR // 부하 버전과 편집기 테스트에서만 쓴다
using System;
using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 강과 다리에서 20웨이브(해골 왕)만큼의 적과 타워 25개, 영웅 하나가 끝없이 싸우는 전투. 규칙은 게임과 같고, 빠진 적만 바로 채운다.
    /// 영웅은 쿨타임이 찰 때마다 특수 공격을 쓴다. 쓰러지면 그 효과를 잴 수 없으므로 적은 영웅에게 피해를 주지 못한다.
    /// 훈련소 3채의 병사 9명은 길목에서 싸우며, 같은 까닭으로 적은 병사에게도 피해를 주지 못한다.
    /// </summary>
    public class StressBattle
    {
        public const int Towers = 25;
        /// <summary>빈자리를 채우는 사이에 잠깐 줄어도 되는 적의 수.</summary>
        public const int FewestAllowed = 85;
        const float SpawnGap = 0.06f;      // 같은 종류가 한꺼번에 겹쳐 나오지 않게 하는 틈(초)
        const float RunUpSeconds = 60f;
        // 유성의 파편, 기절 별, 번개 줄이 겹치니 그릴 것이 가장 많을 듯한 마법사를 길 가운데에 세운다(세 영웅을 재어 비교하지는 않았다).
        const HeroKind StressHero = HeroKind.Mage;
        const float HeroAlongPath = 0.5f;

        // 게임의 웨이브와 속도를 바꿔도 부하를 견줄 수 있게 정해 둔다. 처음 값은 강과 다리 20웨이브다.
        // 체력 배율은 적이 길을 거의 다 걷고 쓰러지게 하는 값이다. 갑옷, 저항, 되살리기, 부르기는 게임 그대로다.
        static readonly (EnemyKind kind, int wanted, float speed, float toughness)[] Crowd =
        {
            (EnemyKind.Minion, 55, 1.3f, 40f),
            (EnemyKind.Rogue, 27, 2.2f, 40f),
            (EnemyKind.Shield, 13, 0.9f, 15f),
            (EnemyKind.Mage, 6, 1.0f, 20f),
            (EnemyKind.King, 1, 0.6f, 4f),
        };

        // 여섯 종류 25기. 길 가까운 자리부터 차례로 세우므로 광선과 서리를 앞에 둔다. 훈련소는 지으면 병사가 가장 가까운 길에 서므로
        // 서로 다른 길목 세 곳의 자리(5, 11, 21번째)에 둔다. 한곳에 몰면 영웅의 유성이 떨어질 때 적이 흩어져 있는 일이 생긴다.
        static readonly (TowerKind kind, Tier tier)[] Plans =
        {
            (TowerKind.Magic, Tier.FinalB), (TowerKind.Frost, Tier.FinalA), (TowerKind.Magic, Tier.BranchB), (TowerKind.Frost, Tier.FinalB),
            (TowerKind.Magic, Tier.FinalB), (TowerKind.Barracks, Tier.FinalA), (TowerKind.Frost, Tier.BranchA), (TowerKind.Magic, Tier.BranchB),
            (TowerKind.Frost, Tier.BranchB), (TowerKind.Magic, Tier.FinalA), (TowerKind.Magic, Tier.BranchA), (TowerKind.Barracks, Tier.FinalB),
            (TowerKind.Magic, Tier.FinalA), (TowerKind.Archer, Tier.FinalA), (TowerKind.Catapult, Tier.FinalA), (TowerKind.Archer, Tier.FinalB),
            (TowerKind.Catapult, Tier.FinalB), (TowerKind.Archer, Tier.BranchA), (TowerKind.Catapult, Tier.BranchA), (TowerKind.Archer, Tier.BranchB),
            (TowerKind.Catapult, Tier.BranchB), (TowerKind.Barracks, Tier.BranchA),
            (TowerKind.Mine, Tier.FinalA), (TowerKind.Mine, Tier.FinalB), (TowerKind.Mine, Tier.BranchB),
        };

        // Plans와 같은 순서의 자리. 길에 가까운 것부터다. 강과 다리는 빈 곳이 좁아 차례로 채우면 25기가 다 들어가지 않으므로
        // 미리 찾아 둔 자리에 세운다. 지도가 바뀌어 놓을 수 없게 되면 Prepare가 알린다.
        static readonly Vec2[] Spots =
        {
            new Vec2(5.32f, -2.68f), new Vec2(-5.92f, -2.16f), new Vec2(-6.04f, 1.8f), new Vec2(3.96f, 1.8f), new Vec2(-7.28f, 2.52f),
            new Vec2(-5.24f, -3.56f), new Vec2(-1f, 0.08f), new Vec2(-0.8f, 2.68f), new Vec2(4.24f, -2.44f), new Vec2(-4.04f, 2.08f),
            new Vec2(-4.24f, 0.88f), new Vec2(-0.24f, -1.56f), new Vec2(6.24f, -1.84f), new Vec2(-4.92f, -0.08f), new Vec2(5.72f, 2.88f),
            new Vec2(-3.96f, -1.56f), new Vec2(-0.12f, 1.72f), new Vec2(-0.72f, -2.56f), new Vec2(5.12f, 3.84f), new Vec2(1.56f, -0.56f),
            new Vec2(1.56f, 0.56f), new Vec2(1.84f, 2.4f), new Vec2(-1.84f, -2.44f), new Vec2(-1.24f, -1f), new Vec2(-3.88f, -0.44f),
        };

        readonly SpawnGroup[] _groups; // 전투가 보고 있는 목록. 늘리면 적이 더 나온다
        readonly int[] _alive;
        readonly float[] _wait;
        readonly BattleClock _clock = new BattleClock(); // BattleRunner와 같은 시간을 받아 같은 횟수를 센다
        float _waveTime;

        public BattleConfig Config { get; }
        public int Enemies { get; }

        public StressBattle()
        {
            BattleConfig river = RiverBridge.CreateBattle();
            Enemies = Crowd.Sum(c => c.wanted);
            _alive = new int[Crowd.Length];
            _wait = new float[Crowd.Length];
            _groups = Crowd.Select(c => new SpawnGroup(c.kind, 0, 0f, 0f)).ToArray();
            var tough = Crowd.ToDictionary(c => c.kind, c =>
            {
                EnemyDef e = river.Enemies[c.kind];
                return new EnemyDef(c.kind, e.Hp * c.toughness, c.speed, e.Reward, e.LeakDamage, 0f, e.HeroInterval, 0f, e.SoldierInterval, e.Armor, e.ControlResist,
                    e.ReviveEvery, e.ReviveRange, e.ReviveCount, e.SummonCount);
            });
            int gold = Plans.Sum(p => Path(p.tier).Sum(t => TowerCatalog.Cost(p.kind, t))) + HeroCatalog.Cost(StressHero);
            Config = new BattleConfig(river.Map, new[] { new WaveDef(_groups) }, tough, gold, 9999);
        }

        static IEnumerable<Tier> Path(Tier last)
        {
            yield return Tier.Base;
            yield return Tier.Reinforced;
            if (last == Tier.Reinforced) yield break;
            bool a = last == Tier.BranchA || last == Tier.FinalA;
            yield return a ? Tier.BranchA : Tier.BranchB;
            if (last == Tier.FinalA || last == Tier.FinalB) yield return last;
        }

        /// <summary>타워와 영웅을 세우고, 길이 적으로 찰 때까지 화면 없이 미리 진행한다.</summary>
        public void Prepare(Battle battle)
        {
            for (int i = 0; i < Plans.Length; i++)
            {
                (TowerKind kind, Tier tier) = Plans[i];
                if (!battle.TryPlace(kind, Spots[i], out Tower tower))
                    throw new InvalidOperationException($"[MK] 부하 시험의 {i}번째 타워를 ({Spots[i].X}, {Spots[i].Y})에 세울 수 없다.");
                foreach (Tier step in Path(tier).Skip(1)) battle.TryUpgrade(tower.Id, tower.Tier, step);
            }
            MapPath path = Config.Map.Path;
            HeroResult hired = battle.TryHireHero(StressHero, path.PointAt(path.Length * HeroAlongPath));
            if (hired != HeroResult.Ok) throw new InvalidOperationException($"[MK] 부하 시험의 영웅을 부를 수 없다: {hired}");
            battle.StartNextWave();
            for (float t = 0f; t < RunUpSeconds; t += BattleClock.Step)
            {
                Feed(battle, BattleClock.Step, 1);
                battle.Tick(BattleClock.Step);
            }
            battle.DrainEvents(new List<BattleEvent>()); // 미리 진행한 동안의 알림은 화면에 보내지 않는다
        }

        /// <summary>빠진 적을 채우고 특수 공격을 쓴다. 전투가 나아가기 바로 전에, 전투가 받을 것과 같은 시간과 배속으로 부른다.</summary>
        public void Feed(Battle battle, float deltaTime, int speed)
        {
            int steps = _clock.Advance(deltaTime, speed);
            for (int i = 0; i < steps; i++) _waveTime += BattleClock.Step;
            Array.Clear(_alive, 0, _alive.Length);
            for (int i = 0; i < battle.Enemies.Count; i++)
                for (int g = 0; g < _groups.Length; g++)
                    if (_groups[g].Kind == battle.Enemies[i].Def.Kind) _alive[g]++;
            for (int g = 0; g < _groups.Length; g++)
            {
                _wait[g] -= steps * BattleClock.Step;
                if (steps == 0 || _alive[g] >= Crowd[g].wanted || _wait[g] > 0f) continue;
                _wait[g] = SpawnGap;
                _groups[g] = new SpawnGroup(_groups[g].Kind, _groups[g].Count + 1, 0f, _waveTime); // 지금 길 입구에 나온다
            }
            if (steps > 0) UseSpecial(battle);
        }

        // 쿨타임이 찼으면 사거리 안에서 적이 가장 몰린 곳에 유성을 떨어뜨린다.
        void UseSpecial(Battle battle)
        {
            Hero hero = battle.Hero;
            if (hero == null || hero.SpecialLeft > 0f) return;
            MapPath path = Config.Map.Path;
            float radius = hero.Stats.SpecialRadius;
            Vec2 densest = default;
            int most = 0;
            for (int i = 0; i < battle.Enemies.Count; i++)
            {
                Vec2 at = path.PointAt(battle.Enemies[i].Distance);
                if (Vec2.Distance(hero.Position, at) > battle.HeroSpecialRange) continue;
                int near = 0;
                for (int j = 0; j < battle.Enemies.Count; j++)
                    if (Vec2.Distance(at, path.PointAt(battle.Enemies[j].Distance)) <= radius) near++;
                if (near <= most) continue;
                most = near;
                densest = at;
            }
            if (most > 0) battle.TrySpecial(densest);
        }
    }
}
#endif
