using System;
using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>적이 따라가는 꺾은선 길.</summary>
    public class MapPath
    {
        readonly Vec2[] _points;
        readonly float[] _cumulative; // _cumulative[i] = 시작점부터 i번째 점까지의 거리

        public MapPath(IReadOnlyList<Vec2> points)
        {
            if (points == null || points.Count < 2)
                throw new ArgumentException("길에는 점이 2개 이상 필요하다.", nameof(points));

            _points = new Vec2[points.Count];
            _cumulative = new float[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                _points[i] = points[i];
                if (i > 0)
                    _cumulative[i] = _cumulative[i - 1] + Vec2.Distance(points[i - 1], points[i]);
            }
        }

        public float Length => _cumulative[_cumulative.Length - 1];

        public Vec2 PointAt(float d)
        {
            int i = SegmentAt(d);
            float segLen = _cumulative[i + 1] - _cumulative[i];
            if (segLen <= 1e-6f) return _points[i];
            float t = (Clamp(d) - _cumulative[i]) / segLen;
            return _points[i] + (_points[i + 1] - _points[i]) * t;
        }

        public Vec2 DirectionAt(float d)
        {
            int i = SegmentAt(d);
            return (_points[i + 1] - _points[i]).Normalized;
        }

        public float DistanceTo(Vec2 p)
        {
            Nearest(p, out float distance);
            return distance;
        }

        /// <summary>p에서 가장 가까운 길 위 지점의 진행 거리. 같은 거리면 앞쪽 구간을 고른다.</summary>
        public float Project(Vec2 p) => Nearest(p, out _);

        // 가장 가까운 길 위 지점의 진행 거리를 돌려주고, 그 점까지의 거리를 distance에 넣는다.
        float Nearest(Vec2 p, out float distance)
        {
            float best = float.MaxValue;
            float along = 0f;
            for (int i = 0; i + 1 < _points.Length; i++)
            {
                Vec2 a = _points[i];
                Vec2 ab = _points[i + 1] - a;
                float len2 = ab.X * ab.X + ab.Y * ab.Y;
                float t = 0f;
                if (len2 > 1e-12f)
                {
                    Vec2 ap = p - a;
                    t = (ap.X * ab.X + ap.Y * ab.Y) / len2;
                    t = t < 0f ? 0f : (t > 1f ? 1f : t);
                }
                float dist = Vec2.Distance(p, a + ab * t);
                if (dist < best)
                {
                    best = dist;
                    along = _cumulative[i] + (_cumulative[i + 1] - _cumulative[i]) * t;
                }
            }
            distance = best;
            return along;
        }

        float Clamp(float d) => d < 0f ? 0f : (d > Length ? Length : d);

        // d가 속한 구간의 시작 점 번호. 길이가 0인 구간은 건너뛴다.
        int SegmentAt(float d)
        {
            d = Clamp(d);
            int last = _points.Length - 2;
            for (int i = 0; i <= last; i++)
            {
                if (d <= _cumulative[i + 1] && _cumulative[i + 1] > _cumulative[i]) return i;
            }
            return last;
        }
    }
}
