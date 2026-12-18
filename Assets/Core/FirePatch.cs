namespace MiniKingdom.Core
{
    /// <summary>땅에 남은 불. 안에 있는 적은 초당 Dps만큼 피해를 입는다.</summary>
    public class FirePatch
    {
        public Vec2 Position { get; }
        public float Radius { get; }
        public float Dps { get; }
        public float TimeLeft { get; internal set; }

        internal FirePatch(Vec2 position, float radius, float dps, float timeLeft)
        {
            Position = position;
            Radius = radius;
            Dps = dps;
            TimeLeft = timeLeft;
        }
    }
}
