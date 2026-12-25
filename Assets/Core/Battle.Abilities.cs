using System;
using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>적의 능력: 마법사의 되살리기와 왕의 소환.</summary>
    public partial class Battle
    {
        const float ReviveHpRatio = 0.5f;
        const float SummonSpacing = 0.3f;
        /// <summary>왕이 병사를 부르는 문턱의 수. 최대 체력을 이 수 + 1로 똑같이 나눈 자리(75, 50, 25%)다.</summary>
        public const int SummonThresholds = 3;

        // 되살릴 수 있는 병사의 시체. 되살리면 빠지므로 한 번만 되살아난다.
        readonly List<(float Distance, float Time)> _fallen = new List<(float Distance, float Time)>();

        void RememberFallen(Enemy e)
        {
            if (e.Def.Kind == EnemyKind.Minion && !e.Revived) _fallen.Add((e.Distance, _waveTime));
        }

        // 적 목록에 더하는 일은 Damage가 아니라 Tick에서만 한다.
        void UpdateAbilities(float dt)
        {
            int count = _enemies.Count; // 이번에 더한 적은 다음 Tick부터
            for (int i = 0; i < count; i++)
            {
                Enemy e = _enemies[i];
                if (!e.Alive) continue;
                if (e.Def.ReviveEvery > 0f) UpdateRevival(e, dt);
                if (e.Def.SummonCount > 0) UpdateSummons(e);
            }
        }

        // 기절하거나 얼어 있어도 시간은 간다.
        void UpdateRevival(Enemy mage, float dt)
        {
            EnemyDef def = mage.Def;
            mage.ReviveClock += dt;
            if (mage.ReviveClock < def.ReviveEvery - RangeEpsilon) return;
            mage.ReviveClock -= def.ReviveEvery;

            Vec2 center = PositionOf(mage);
            int left = def.ReviveCount;
            for (int i = 0; i < _fallen.Count && left > 0; i++)
            {
                (float distance, float time) = _fallen[i];
                if (_waveTime - time > def.ReviveEvery + RangeEpsilon) continue;
                if (Vec2.Distance(center, _config.Map.Path.PointAt(distance)) > def.ReviveRange + RangeEpsilon) continue;

                _fallen.RemoveAt(i--);
                left--;
                Enemy risen = AddEnemy(EnemyKind.Minion, distance);
                risen.Revived = true;
                risen.Hp = risen.Def.Hp * ReviveHpRatio;
                risen.Reward = 0;
                Raise(BattleEventType.EnemyRevived, risen.Id, PositionOf(risen), mage.Id);
            }
        }

        // 한 번에 여러 문턱을 넘으면 넘은 수만큼 부른다. 쓰러진 왕은 부르지 않는다.
        void UpdateSummons(Enemy king)
        {
            while (king.SummonsDone < SummonThresholds &&
                   king.Hp <= king.Def.Hp * (SummonThresholds - king.SummonsDone) / (SummonThresholds + 1))
            {
                king.SummonsDone++;
                for (int i = 1; i <= king.Def.SummonCount; i++)
                    AddEnemy(EnemyKind.Minion, Math.Max(0f, king.Distance - SummonSpacing * i)).Reward = 0;
                Raise(BattleEventType.KingSummoned, king.Id, PositionOf(king), king.Def.SummonCount);
            }
        }
    }
}
