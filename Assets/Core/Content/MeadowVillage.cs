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
        internal const int StartGold = 250;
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

        /// <summary>지금은 두 지도가 함께 쓰는 임시 웨이브.</summary>
        internal static WaveDef[] Waves() => new[]
        {
            new WaveDef(Minions(8, 1.3f)),
            new WaveDef(Minions(16, 0.9f)),
            new WaveDef(Rogues(12, 0.8f)),
            new WaveDef(Minions(30, 0.5f), Rogues(12, 0.7f, startDelay: 8f)),
            new WaveDef(Minions(65, 0.35f), Rogues(20, 0.6f, startDelay: 10f)),
        };

        static SpawnGroup Minions(int count, float interval, float startDelay = 0f) =>
            new SpawnGroup(EnemyKind.Minion, count, interval, startDelay);

        static SpawnGroup Rogues(int count, float interval, float startDelay = 0f) =>
            new SpawnGroup(EnemyKind.Rogue, count, interval, startDelay);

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
