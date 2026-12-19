using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>시간의 비율(0~1)을 움직임으로 바꾸는 식 모음. 범위를 벗어난 값은 잘라 낸다.</summary>
    public static class Tween
    {
        /// <summary>떨어지는 물건처럼 점점 빨라진다.</summary>
        public static float In(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t;
        }

        /// <summary>빠르게 나섰다가 천천히 멈춘다.</summary>
        public static float Out(float t)
        {
            t = 1f - Mathf.Clamp01(t);
            return 1f - t * t * t;
        }

        /// <summary>끝을 조금 지나쳤다가 돌아온다.</summary>
        public static float OutBack(float t, float overshoot = 1.7f)
        {
            t = Mathf.Clamp01(t) - 1f;
            return 1f + t * t * ((overshoot + 1f) * t + overshoot);
        }

        /// <summary>0에서 1로 올라갔다가 0으로 돌아온다.</summary>
        public static float Bump(float t) => Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);

        /// <summary>부피를 지키며 세로로 늘이거나(양수) 누른다(음수).</summary>
        public static Vector3 Stretch(float amount) => new Vector3(1f - 0.6f * amount, 1f + amount, 1f - 0.6f * amount);
    }
}
