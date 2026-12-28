using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>순서는 바꾸지 않고 새 값은 끝에 붙인다. MineLimit과 BarracksLimit은 자리가 아니라 채 수 때문에 거절한 것이다.</summary>
    public enum PlacementResult { Ok, OutOfBounds, OnPath, Blocked, OverlapsTower, MineLimit, InWater, BarracksLimit }

    /// <summary>타워 배치 규칙. 검사 순서는 enum 순서와 같고, 나중에 더한 InWater만 OnPath와 Blocked 사이에서 본다. 딱 맞닿는 것은 허용한다.</summary>
    public static class Placement
    {
        const float Epsilon = 1e-4f;

        public static PlacementResult Check(MapDef map, Vec2 pos, float radius, IEnumerable<Circle> towers)
        {
            if (pos.X - radius < map.Min.X - Epsilon || pos.X + radius > map.Max.X + Epsilon ||
                pos.Y - radius < map.Min.Y - Epsilon || pos.Y + radius > map.Max.Y + Epsilon)
                return PlacementResult.OutOfBounds;

            if (map.Path.DistanceTo(pos) < map.PathHalfWidth + radius - Epsilon)
                return PlacementResult.OnPath;

            foreach (var w in map.Water)
                if (Overlaps(pos, radius, w)) return PlacementResult.InWater;

            if (map.Obstacles != null)
            {
                foreach (var o in map.Obstacles)
                    if (Overlaps(pos, radius, o)) return PlacementResult.Blocked;
            }

            if (towers != null)
            {
                foreach (var t in towers)
                    if (Overlaps(pos, radius, t)) return PlacementResult.OverlapsTower;
            }

            return PlacementResult.Ok;
        }

        static bool Overlaps(Vec2 pos, float radius, Circle c) =>
            Vec2.Distance(pos, c.Center) < radius + c.Radius - Epsilon;
    }
}
