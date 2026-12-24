using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>
    /// 둘째 지도 '강과 다리'. 강이 두 갈래로 판을 위아래로 가로지르고, 길은 다리 하나로 가운데 섬에 들어가
    /// 다른 다리 하나로 빠져나온다. 왼쪽에서 들어온 길이 성이 있는 오른쪽까지 다리 두 곳만 건너려면 물줄기가 둘이어야 한다.
    /// </summary>
    public static class RiverBridge
    {
        public const string Id = "river-bridge";

        const float WaterRadius = 0.6f;
        const int HalfRows = 5; // 물 원은 가운데에서 위아래로 이만큼, 반 줄 간격으로 놓인다

        // 물줄기의 x좌표. 아래(-4.33)에서 위(4.33)로.
        static readonly float[] LeftArm = { -3f, -3f, -3f, -2.8f, -2.7f, -2.6f, -2.7f, -2.8f, -3f, -3f, -3f };
        static readonly float[] RightArm = { 3f, 3f, 3f, 2.8f, 2.7f, 2.6f, 2.7f, 2.8f, 3f, 3f, 3f };

        // 왼쪽 다리는 아랫길, 오른쪽 다리는 윗길에 있다.
        static readonly Vec2[] Bridges =
        {
            new Vec2(-3f, -2 * HexGrid.RowHeight),
            new Vec2(3f, 2 * HexGrid.RowHeight),
        };

        // 성은 길 끝의 원(반지름 = 길 절반 폭)에 닿을 듯 선다.
        static readonly Circle Castle = new Circle(new Vec2(6.8f, 1.46f), 1.2f);

        static readonly Circle[] Obstacles =
        {
            Castle,
            new Circle(new Vec2(-7.0f, -3.3f), 1.0f), // 집
            new Circle(new Vec2(7.0f, -3.3f), 1.0f),  // 집
            new Circle(new Vec2(-7.2f, -1.2f), 0.8f), // 나무
            new Circle(new Vec2(-7.2f, 0.8f), 0.8f),  // 나무
            new Circle(new Vec2(-4.4f, 3.6f), 0.6f),  // 나무
            new Circle(new Vec2(7.2f, 3.6f), 0.7f),   // 나무
            new Circle(new Vec2(7.2f, -1.2f), 0.6f),  // 나무
            new Circle(new Vec2(-1.4f, 1.3f), 0.7f),  // 섬의 나무
            new Circle(new Vec2(-1.4f, 3.7f), 0.6f),  // 섬의 바위
            new Circle(new Vec2(1.6f, -3.5f), 0.7f),  // 섬의 바위
        };

        public static readonly MapDef Map = new MapDef(Id, new MapPath(HexGrid.Smooth(PathTiles())),
            MeadowVillage.PathHalfWidth, new Vec2(-8f, -4.4f), new Vec2(8f, 4.4f), Obstacles, Water(), Bridges);

        public static BattleConfig CreateBattle() =>
            new BattleConfig(Map, Waves(), EnemyCatalog.All, MeadowVillage.StartGold, MeadowVillage.StartLives);

        // 웨이브 표는 초원 마을과 같은 꼴이다. 방패 전사는 4웨이브부터, 마법사는 8웨이브부터다.
        static WaveDef[] Waves() => WaveTable.Build(new (float, int, int, int, int)[]
        {
            (10.4f, 8, 0, 0, 0),
            (7.2f, 14, 0, 0, 0),
            (5.5f, 0, 15, 0, 0),
            (8.2f, 19, 6, 2, 0),
            (9.4f, 25, 10, 2, 0),
            (9.9f, 24, 10, 3, 0),
            (9.9f, 29, 13, 4, 0),
            (10.5f, 27, 14, 4, 1),
            (11.0f, 37, 13, 5, 1),
            (11.0f, 38, 14, 4, 3),
            (11.6f, 41, 16, 5, 3),
            (11.6f, 48, 16, 5, 3),
            (11.6f, 41, 29, 5, 3),
            (12.1f, 48, 18, 9, 3),
            (12.1f, 55, 22, 8, 4),
            (12.7f, 55, 27, 9, 4),
            (12.7f, 62, 23, 11, 4),
            (13.2f, 65, 32, 11, 6),
            (13.2f, 72, 32, 14, 6),
            (13.2f, 55, 27, 13, 6),
        });

        static List<Vec2> PathTiles()
        {
            return new List<Vec2>
            {
                HexGrid.Tile(-4, 2), HexGrid.Tile(-3, 2),                          // 입구
                HexGrid.Tile(-3, 1), HexGrid.Tile(-3, 0), HexGrid.Tile(-3, -1),    // 왼쪽 뭍을 내려간다
                HexGrid.Tile(-2, -2), HexGrid.Tile(-1, -2), HexGrid.Tile(0, -2),   // 첫 다리
                HexGrid.Tile(0, -1), HexGrid.Tile(0, 0), HexGrid.Tile(0, 1),       // 섬을 올라간다
                HexGrid.Tile(0, 2), HexGrid.Tile(1, 2), HexGrid.Tile(2, 2),        // 둘째 다리
                HexGrid.Tile(2, 1), HexGrid.Tile(2, 0), HexGrid.Tile(2, -1),       // 오른쪽 뭍
                HexGrid.Tile(3, 0),                                                // 성 앞
            };
        }

        static List<Circle> Water()
        {
            var water = new List<Circle>();
            foreach (float[] arm in new[] { LeftArm, RightArm })
                for (int i = 0; i < arm.Length; i++)
                    water.Add(new Circle(new Vec2(arm[i], (i - HalfRows) * HexGrid.RowHeight * 0.5f), WaterRadius));
            return water;
        }
    }
}
