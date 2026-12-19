using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>첫 지도 '초원 마을'. 길은 왼쪽 위로 들어와 두 번 크게 꺾이고 오른쪽 성 앞에서 끝난다.</summary>
    public static class MeadowVillage
    {
        public const float TileWidth = 2f;
        public const float RowHeight = 1.732f;

        const float PathHalfWidth = 0.45f;
        const int StartGold = 250;
        const int StartLives = 20;
        const int PointsPerBend = 4; // 굽은 구간 한 칸을 나누는 수

        // 성은 길 끝의 원(반지름 = 길 절반 폭)에 닿을 듯 선다.
        static readonly Circle Castle = new Circle(new Vec2(6.8f, 1.46f), 1.2f);

        static readonly Circle[] Obstacles =
        {
            Castle,
            new Circle(new Vec2(-7.0f, -3.4f), 0.9f),  // 집
            new Circle(new Vec2(5.4f, 3.5f), 0.8f),    // 집
            new Circle(new Vec2(-7.3f, -1.5f), 0.6f),  // 나무
            new Circle(new Vec2(7.2f, 3.7f), 0.6f),    // 나무
            new Circle(new Vec2(7.2f, -3.6f), 0.7f),   // 나무
            new Circle(new Vec2(-5.6f, 1.7f), 0.5f),   // 바위
            new Circle(new Vec2(-1.2f, -1.75f), 0.5f), // 바위
            new Circle(new Vec2(7.3f, -1.2f), 0.5f),   // 나무
        };

        public static readonly MapDef Map = new MapDef("meadow-village", new MapPath(Smooth(PathTiles())),
            PathHalfWidth, new Vec2(-8f, -4.4f), new Vec2(8f, 4.4f), Obstacles);

        public static BattleConfig CreateSlice()
        {
            var waves = new[]
            {
                new WaveDef(Minions(8, 1.3f)),
                new WaveDef(Minions(16, 0.9f)),
                new WaveDef(Rogues(12, 0.8f)),
                new WaveDef(Minions(30, 0.5f), Rogues(12, 0.7f, startDelay: 8f)),
                new WaveDef(Minions(65, 0.35f), Rogues(20, 0.6f, startDelay: 10f)),
            };
            return new BattleConfig(Map, waves, EnemyCatalog.All, StartGold, StartLives);
        }

        static SpawnGroup Minions(int count, float interval, float startDelay = 0f) =>
            new SpawnGroup(EnemyKind.Minion, count, interval, startDelay);

        static SpawnGroup Rogues(int count, float interval, float startDelay = 0f) =>
            new SpawnGroup(EnemyKind.Rogue, count, interval, startDelay);

        // ---- 길 ----

        /// <summary>육각 타일 중심. 홀수 줄은 반 칸 오른쪽으로 밀린다.</summary>
        static Vec2 Tile(int column, int row) =>
            new Vec2(column * TileWidth + (row % 2 != 0 ? TileWidth * 0.5f : 0f), row * RowHeight);

        static List<Vec2> PathTiles()
        {
            var tiles = new List<Vec2>();
            for (int c = -4; c <= 1; c++) tiles.Add(Tile(c, 2));  // 윗길, 오른쪽으로
            tiles.Add(Tile(1, 1));
            for (int c = 1; c >= -2; c--) tiles.Add(Tile(c, 0));  // 가운뎃길, 왼쪽으로
            tiles.Add(Tile(-3, -1));
            for (int c = -2; c <= 2; c++) tiles.Add(Tile(c, -2)); // 아랫길, 오른쪽으로
            tiles.Add(Tile(2, -1));
            tiles.Add(Tile(3, 0));                                // 성 앞
            return tiles;
        }

        /// <summary>모든 타일 중심을 지나는 부드러운 길(Catmull-Rom). 곧은 구간에는 점을 더하지 않는다.</summary>
        static List<Vec2> Smooth(List<Vec2> tiles)
        {
            var points = new List<Vec2> { tiles[0] };
            for (int i = 0; i + 1 < tiles.Count; i++)
            {
                Vec2 b = tiles[i];
                Vec2 c = tiles[i + 1];
                Vec2 a = i > 0 ? tiles[i - 1] : b * 2f - c;
                Vec2 d = i + 2 < tiles.Count ? tiles[i + 2] : c * 2f - b;
                bool straight = Vec2.Distance(b - a, c - b) < 1e-3f && Vec2.Distance(c - b, d - c) < 1e-3f;
                for (int k = 1; !straight && k < PointsPerBend; k++)
                {
                    float t = k / (float)PointsPerBend;
                    points.Add(0.5f * (b * 2f + (c - a) * t + (a * 2f - b * 5f + c * 4f - d) * (t * t)
                                       + (b * 3f - a - c * 3f + d) * (t * t * t)));
                }
                points.Add(c);
            }
            return points;
        }
    }
}
