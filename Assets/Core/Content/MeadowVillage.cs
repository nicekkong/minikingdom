using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>첫 지도 '초원 마을'. 길은 왼쪽 위로 들어와 두 번 크게 꺾이고 오른쪽 성 앞에서 끝난다.</summary>
    public static class MeadowVillage
    {
        public const string Id = "meadow-village";
        public const float TileWidth = HexGrid.TileWidth;
        public const float RowHeight = HexGrid.RowHeight;

        internal const float PathHalfWidth = 0.45f;
        internal const int StartGold = 325;
        internal const int StartLives = 20;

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

        public static readonly MapDef Map = new MapDef(Id, new MapPath(HexGrid.Smooth(PathTiles())),
            PathHalfWidth, new Vec2(-8f, -4.4f), new Vec2(8f, 4.4f), Obstacles);

        public static BattleConfig CreateBattle() =>
            new BattleConfig(Map, Waves(), EnemyCatalog.All, StartGold, StartLives);

        // 웨이브 표: 나오는 시간(초), 병사, 도적, 방패 전사, 마법사. 20번째에는 해골 왕이 더 온다.
        // 방패 전사는 6웨이브부터, 마법사는 10웨이브부터다.
        static WaveDef[] Waves() => WaveTable.Build(new (float, int, int, int, int)[]
        {
            (10.4f, 8, 0, 0, 0),
            (7.2f, 14, 0, 0, 0),
            (5.5f, 0, 15, 0, 0),
            (8.2f, 19, 6, 0, 0),
            (9.4f, 30, 12, 0, 0),
            (9.9f, 26, 8, 3, 0),
            (9.9f, 31, 13, 4, 0),
            (10.5f, 0, 40, 5, 0),
            (11.0f, 47, 13, 5, 0),
            (11.0f, 43, 14, 6, 3),
            (11.6f, 48, 18, 7, 3),
            (11.6f, 60, 18, 7, 4),
            (11.6f, 48, 36, 7, 3),
            (12.1f, 60, 18, 13, 4),
            (12.1f, 72, 27, 11, 6),
            (12.7f, 72, 36, 13, 6),
            (12.7f, 84, 27, 16, 6),
            (13.2f, 84, 45, 16, 8),
            (13.2f, 96, 45, 20, 9),
            (13.2f, 72, 36, 18, 8),
        });

        // ---- 길 ----

        static List<Vec2> PathTiles()
        {
            var tiles = new List<Vec2>();
            for (int c = -4; c <= 1; c++) tiles.Add(HexGrid.Tile(c, 2));  // 윗길, 오른쪽으로
            tiles.Add(HexGrid.Tile(1, 1));
            for (int c = 1; c >= -2; c--) tiles.Add(HexGrid.Tile(c, 0));  // 가운뎃길, 왼쪽으로
            tiles.Add(HexGrid.Tile(-3, -1));
            for (int c = -2; c <= 2; c++) tiles.Add(HexGrid.Tile(c, -2)); // 아랫길, 오른쪽으로
            tiles.Add(HexGrid.Tile(2, -1));
            tiles.Add(HexGrid.Tile(3, 0));                                // 성 앞
            return tiles;
        }
    }
}
