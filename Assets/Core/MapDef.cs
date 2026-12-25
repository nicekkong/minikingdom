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

    /// <summary>한 판의 지도: 길, 길 폭, 범위, 장애물, 물과 다리.</summary>
    public class MapDef
    {
        public readonly string Id;
        public readonly MapPath Path;
        public readonly float PathHalfWidth;
        public readonly Vec2 Min;
        public readonly Vec2 Max;
        public readonly IReadOnlyList<Circle> Obstacles;

        /// <summary>타워를 놓을 수 없는 물. 다리 구간에서만 길과 겹친다.</summary>
        public readonly IReadOnlyList<Circle> Water;
        /// <summary>다리가 설 길 위의 점(화면용).</summary>
        public readonly IReadOnlyList<Vec2> Bridges;

        public MapDef(string id, MapPath path, float pathHalfWidth, Vec2 min, Vec2 max, IReadOnlyList<Circle> obstacles,
            IReadOnlyList<Circle> water = null, IReadOnlyList<Vec2> bridges = null)
        {
            Id = id;
            Path = path;
            PathHalfWidth = pathHalfWidth;
            Min = min;
            Max = max;
            Obstacles = obstacles;
            Water = water ?? new Circle[0];
            Bridges = bridges ?? new Vec2[0];
        }
    }
}
