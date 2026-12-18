using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>원 모양 영역(타워, 장애물).</summary>
    public readonly struct Circle
    {
        public readonly Vec2 Center;
        public readonly float Radius;

        public Circle(Vec2 center, float radius)
        {
            Center = center;
            Radius = radius;
        }
    }

    /// <summary>한 판의 지도: 길, 길 폭, 범위, 장애물.</summary>
    public class MapDef
    {
        public readonly string Id;
        public readonly MapPath Path;
        public readonly float PathHalfWidth;
        public readonly Vec2 Min;
        public readonly Vec2 Max;
        public readonly IReadOnlyList<Circle> Obstacles;

        public MapDef(string id, MapPath path, float pathHalfWidth, Vec2 min, Vec2 max, IReadOnlyList<Circle> obstacles)
        {
            Id = id;
            Path = path;
            PathHalfWidth = pathHalfWidth;
            Min = min;
            Max = max;
            Obstacles = obstacles;
        }
    }
}
