using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>같은 종류의 적을 일정 간격으로 내보내는 묶음.</summary>
    public class SpawnGroup
    {
        public readonly EnemyKind Kind;
        public readonly int Count;
        public readonly float Interval;
        public readonly float StartDelay;

        public SpawnGroup(EnemyKind kind, int count, float interval, float startDelay)
        {
            Kind = kind;
            Count = count;
            Interval = interval;
            StartDelay = startDelay;
        }

        /// <summary>i번째 적이 나오는 시각(웨이브 시작 기준 초).</summary>
        public float TimeOf(int index) => StartDelay + index * Interval;
    }

    public class WaveDef
    {
        public readonly IReadOnlyList<SpawnGroup> Groups;

        public WaveDef(params SpawnGroup[] groups)
        {
            Groups = groups;
        }
    }

    public class BattleConfig
    {
        public readonly MapDef Map;
        public readonly IReadOnlyList<WaveDef> Waves;
        public readonly IReadOnlyDictionary<EnemyKind, EnemyDef> Enemies;
        public readonly int StartGold;
        public readonly int StartLives;

        public BattleConfig(MapDef map, IReadOnlyList<WaveDef> waves,
            IReadOnlyDictionary<EnemyKind, EnemyDef> enemies, int startGold, int startLives)
        {
            Map = map;
            Waves = waves;
            Enemies = enemies;
            StartGold = startGold;
            StartLives = startLives;
        }
    }
}
