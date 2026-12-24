#if MK_STRESS || UNITY_EDITOR // 부하 버전과 편집기 테스트에서만 쓴다
using System;
using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 병사와 도적 92마리와 타워 25개가 끝없이 싸우는 전투. 규칙은 게임과 같고, 빠진 적만 바로 채운다.
    /// </summary>
    public class StressBattle
    {
        public const int Towers = 25;
        /// <summary>빈자리를 채우는 사이에 잠깐 줄어도 되는 적의 수. 계산으로는 82까지 준다.</summary>
        public const int FewestAllowed = 82;
        const float Toughness = 44f;       // 적이 길을 거의 다 걷고 쓰러지게 하는 체력 배율
        const float MinionSpeed = 1.1f;    // 게임의 속도를 바꿔도 부하를 견줄 수 있게 정해 둔다
        const float RogueSpeed = 2f;
        const float SpawnGap = 0.06f;      // 같은 종류가 한꺼번에 겹쳐 나오지 않게 하는 틈(초)
        const float RunUpSeconds = 60f;
        static readonly Tier[] Tiers = { Tier.FinalA, Tier.FinalB, Tier.BranchA, Tier.BranchB, Tier.Reinforced };

        readonly SpawnGroup[] _groups; // 전투가 보고 있는 목록. 늘리면 적이 더 나온다
        readonly int[] _wanted;
        readonly int[] _alive;
        readonly float[] _wait;
        readonly BattleClock _clock = new BattleClock(); // BattleRunner와 같은 시간을 받아 같은 횟수를 센다
        float _waveTime;

        public BattleConfig Config { get; }
        public int Enemies { get; }

        public StressBattle()
        {
            BattleConfig slice = MeadowVillage.CreateBattle();
            // 게임의 웨이브를 바꿔도 부하는 그대로여야 견줄 수 있으므로, 게임 웨이브를 읽지 않고 정해 둔다.
            var kinds = new[] { EnemyKind.Minion, EnemyKind.Rogue };
            _wanted = new[] { 72, 20 };
            Enemies = _wanted.Sum();
            _alive = new int[_wanted.Length];
            _wait = new float[_wanted.Length];
            _groups = kinds.Select(k => new SpawnGroup(k, 0, 0f, 0f)).ToArray();
            var tough = slice.Enemies.ToDictionary(e => e.Key,
                e => new EnemyDef(e.Key, e.Value.Hp * Toughness,
                    e.Key == EnemyKind.Minion ? MinionSpeed : e.Key == EnemyKind.Rogue ? RogueSpeed : e.Value.Speed, e.Value.Reward, e.Value.LeakDamage));
            int gold = Plans().Sum(p => Path(p.tier).Sum(t => TowerCatalog.Cost(p.kind, t)));
            Config = new BattleConfig(slice.Map, new[] { new WaveDef(_groups) }, tough, gold, 999);
        }

        static IEnumerable<(TowerKind kind, Tier tier)> Plans()
        {
            for (int i = 0; i < Towers; i++) yield return (i % 2 == 0 ? TowerKind.Archer : TowerKind.Catapult, Tiers[i % Tiers.Length]);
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

        /// <summary>타워를 길가부터 세우고, 길이 적으로 찰 때까지 화면 없이 미리 진행한다.</summary>
        public void Prepare(Battle battle)
        {
            MapDef map = Config.Map;
            var spots = new List<Vec2>();
            for (float y = map.Min.Y; y <= map.Max.Y; y += 0.1f)
            for (float x = map.Min.X; x <= map.Max.X; x += 0.1f)
                if (battle.CheckPlacement(new Vec2(x, y)) == PlacementResult.Ok) spots.Add(new Vec2(x, y));
            var near = new Queue<Vec2>(spots.OrderBy(s => (int)(map.Path.DistanceTo(s) * 4f)).ThenBy(s => s.X));
            foreach ((TowerKind kind, Tier tier) in Plans())
            {
                Tower tower = null;
                while (tower == null)
                {
                    if (near.Count == 0) throw new InvalidOperationException("[MK] 부하 시험의 타워를 세울 자리가 모자란다.");
                    battle.TryPlace(kind, near.Dequeue(), out tower);
                }
                foreach (Tier step in Path(tier).Skip(1)) battle.TryUpgrade(tower.Id, tower.Tier, step);
            }
            battle.StartNextWave();
            for (float t = 0f; t < RunUpSeconds; t += BattleClock.Step)
            {
                Feed(battle, BattleClock.Step, 1);
                battle.Tick(BattleClock.Step);
            }
            battle.DrainEvents(new List<BattleEvent>()); // 미리 진행한 동안의 알림은 화면에 보내지 않는다
        }

        /// <summary>빠진 적을 채운다. 전투가 나아가기 바로 전에, 전투가 받을 것과 같은 시간과 배속으로 부른다.</summary>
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
                if (steps == 0 || _alive[g] >= _wanted[g] || _wait[g] > 0f) continue;
                _wait[g] = SpawnGap;
                _groups[g] = new SpawnGroup(_groups[g].Kind, _groups[g].Count + 1, 0f, _waveTime); // 지금 길 입구에 나온다
            }
        }
    }
}
#endif
