using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>지도들이 함께 쓰는 육각 타일 격자와 길 다듬기.</summary>
    internal static class HexGrid
    {
        public const float TileWidth = 2f;
        public const float RowHeight = 1.732f;

        const int PointsPerBend = 4; // 굽은 구간 한 칸을 나누는 수

        /// <summary>육각 타일 중심. 홀수 줄은 반 칸 오른쪽으로 밀린다.</summary>
        public static Vec2 Tile(int column, int row) =>
            new Vec2(column * TileWidth + (row % 2 != 0 ? TileWidth * 0.5f : 0f), row * RowHeight);

        /// <summary>모든 타일 중심을 지나는 부드러운 길(Catmull-Rom). 곧은 구간에는 점을 더하지 않는다.</summary>
        public static List<Vec2> Smooth(IReadOnlyList<Vec2> tiles)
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
