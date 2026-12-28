using System.Collections.Generic;

namespace MiniKingdom.Core.Tests
{
    /// <summary>테스트용 전투 도우미: 길이 10인 직선 길, 병사(체력 minionHp=30, 속도 1, 보상 6, 피해 1), 도적(체력 20, 속도 2).</summary>
    public static class TestBattles
    {
        public const int StartGold = 100;
        /// <summary>시험 적이 영웅을 치는 피해와 간격.</summary>
        public const float HeroDamage = 5f, HeroInterval = 1f;
        /// <summary>시험 적이 병사를 치는 피해와 간격(영웅 값과 따로).</summary>
        public const float SoldierDamage = 2f, SoldierInterval = 1f;

        public static SpawnGroup Minions(int count, float interval = 1f, float startDelay = 0f) =>
            new SpawnGroup(EnemyKind.Minion, count, interval, startDelay);

        public static Battle Make(WaveDef[] waves, int lives = 20, float minionHp = 30f, int startGold = StartGold,
            float pathWidth = 1f, float minionArmor = 0f, float minionControlResist = 0f, float soldierDamage = SoldierDamage, float rogueHp = 20f) =>
            new Battle(Config(waves, lives, minionHp, startGold, pathWidth, minionArmor, minionControlResist, soldierDamage, rogueHp));

        /// <summary>Make와 같은 판의 설정. 지도 Id는 "test"다(저장을 이어 할 때 쓴다).</summary>
        public static BattleConfig Config(WaveDef[] waves, int lives = 20, float minionHp = 30f, int startGold = StartGold,
            float pathWidth = 1f, float minionArmor = 0f, float minionControlResist = 0f, float soldierDamage = SoldierDamage, float rogueHp = 20f)
        {
            var path = new MapPath(new[] { new Vec2(0, 0), new Vec2(10, 0) });
            var map = new MapDef("test", path, pathWidth, new Vec2(-5, -5), new Vec2(15, 5), new List<Circle>());
            var enemies = new Dictionary<EnemyKind, EnemyDef>
            {
                { EnemyKind.Minion, new EnemyDef(EnemyKind.Minion, minionHp, 1f, 6, 1, HeroDamage, HeroInterval, soldierDamage, SoldierInterval, armor: minionArmor, controlResist: minionControlResist) },
                { EnemyKind.Rogue, new EnemyDef(EnemyKind.Rogue, rogueHp, 2f, 8, 1, HeroDamage, HeroInterval, SoldierDamage, SoldierInterval) },
            };
            return new BattleConfig(map, waves, enemies, startGold, lives);
        }

        public static Battle Make(int waveCount = 2, int minionsPerWave = 1, int lives = 20)
        {
            var waves = new WaveDef[waveCount];
            for (int i = 0; i < waveCount; i++) waves[i] = new WaveDef(Minions(minionsPerWave));
            return Make(waves, lives);
        }

        /// <summary>1/60초 단위로 seconds만큼 진행하고, 그 사이 사건을 events에 모은다.</summary>
        public static void Run(Battle b, float seconds, List<BattleEvent> events = null)
        {
            int steps = (int)(seconds * 60f + 0.5f);
            for (int i = 0; i < steps; i++)
            {
                b.Tick(1f / 60f);
                if (events != null) b.DrainEvents(events);
            }
        }

        /// <summary>왼쪽 아래부터 0.1 간격으로 훑으며 놓이는 자리마다 타워를 하나씩 놓는다.</summary>
        public static List<Circle> TowerSpots(MapDef map)
        {
            var towers = new List<Circle>();
            for (float y = map.Min.Y; y <= map.Max.Y; y += 0.1f)
                for (float x = map.Min.X; x <= map.Max.X; x += 0.1f)
                    if (Placement.Check(map, new Vec2(x, y), TowerCatalog.Radius, towers) == PlacementResult.Ok)
                        towers.Add(new Circle(new Vec2(x, y), TowerCatalog.Radius));
            return towers;
        }

        public static int Count(List<BattleEvent> events, BattleEventType type)
        {
            int n = 0;
            foreach (var e in events) if (e.Type == type) n++;
            return n;
        }
    }
}
