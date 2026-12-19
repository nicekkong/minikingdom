using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 화면에 그리는 길의 모양. 시작점(d = 0) 앞쪽은 동굴 입구까지 둥글게 휘어 있고, 나머지는 <see cref="MapPath"/>와 같다.
    /// 길 메시와 적의 겉모습이 함께 쓴다. 전투 계산에는 영향을 주지 않는다.
    /// </summary>
    public static class RoadShape
    {
        /// <summary>동굴 입구에서 길 시작점까지의 길이.</summary>
        public const float EntranceLength = 1f;
        const float EntranceRadius = 1.2f;
        /// <summary>적이 동굴에서 나와 원래 위치를 따라잡는 거리.</summary>
        const float CatchUp = 1.5f;

        /// <summary>d가 음수이면 동굴 쪽, 길 길이를 넘으면 끝 방향으로 곧게 늘린 점.</summary>
        public static Vector3 PointAt(MapPath path, float d)
        {
            Vec2 p = path.PointAt(d);
            if (d < 0f)
            {
                Vec2 t = path.DirectionAt(0f);
                float angle = -d / EntranceRadius;
                float back = Mathf.Sin(angle) * EntranceRadius, side = (1f - Mathf.Cos(angle)) * EntranceRadius;
                p += t * -back + new Vec2(-t.Y, t.X) * side;
            }
            else if (d > path.Length)
            {
                p += path.DirectionAt(d) * (d - path.Length);
            }
            return new Vector3(p.X, 0f, p.Y);
        }

        /// <summary>d 근처에서 길이 나아가는 방향. 꺾이는 곳에서도 부드럽게 변한다.</summary>
        public static Vector3 DirectionAt(MapPath path, float d, float reach = 0.25f) =>
            (PointAt(path, d + reach) - PointAt(path, d - reach)).normalized;

        /// <summary>적이 실제로 걸은 거리를 화면에서 보일 거리로 바꾼다. 처음에는 동굴 안에서 출발해 금방 따라잡는다.</summary>
        public static float VisualDistance(float distance) =>
            distance >= CatchUp ? distance : Mathf.Lerp(-EntranceLength, CatchUp, distance / CatchUp);

        /// <summary>그 지점에서 화면 속 걸음이 실제보다 빠른 배율.</summary>
        public static float VisualPace(float distance) => distance >= CatchUp ? 1f : (CatchUp + EntranceLength) / CatchUp;
    }
}
