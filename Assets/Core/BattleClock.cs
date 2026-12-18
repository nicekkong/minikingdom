namespace MiniKingdom.Core
{
    /// <summary>실제 경과 시간을 고정 간격(1/60초) 계산 횟수로 바꾼다.</summary>
    public class BattleClock
    {
        public const float Step = 1f / 60f;
        public const int MaxSteps = 8;

        float _accumulated;

        /// <summary>이번 프레임에 계산할 횟수. MaxSteps를 넘는 시간은 버린다.</summary>
        public int Advance(float realDelta, int speed)
        {
            _accumulated += realDelta * speed;
            int steps = (int)(_accumulated / Step);
            if (steps > MaxSteps)
            {
                _accumulated = 0f;
                return MaxSteps;
            }
            _accumulated -= steps * Step;
            return steps;
        }
    }
}
