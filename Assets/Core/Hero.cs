using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>순서는 저장 형식이 쓰므로 바꾸거나 중간에 끼워 넣지 않는다.</summary>
    public enum HeroKind { Knight, Barbarian, Mage }

    public enum HeroState { Walking, Standing, Dead }

    /// <summary>영웅 명령(부르기, 이동, 특수 공격)의 결과. Ok가 아니면 아무것도 바뀌지 않는다.</summary>
    public enum HeroResult { Ok, AlreadyHired, NoGold, NotOnPath, NotNow, Dead, OutOfRange, Cooling }

    /// <summary>길 위에 선 영웅 한 명. 상태는 Battle만 바꾼다.</summary>
    public class Hero
    {
        readonly List<int> _blocking = new List<int>();

        public HeroKind Kind { get; }
        public HeroStats Stats => HeroCatalog.Stats(Kind);
        public HeroState State { get; internal set; }
        public float Hp { get; internal set; }
        public float MaxHp => Stats.MaxHp;
        /// <summary>길을 따라 시작점부터 선 곳까지의 거리.</summary>
        public float PathDistance { get; internal set; }
        /// <summary>걸어가는 곳의 진행 거리. 서 있으면 PathDistance와 같다.</summary>
        public float Destination { get; internal set; }
        /// <summary>PathDistance의 길 위 점.</summary>
        public Vec2 Position { get; internal set; }
        /// <summary>쓰러진 뒤 다시 일어날 때까지 남은 시간. 살아 있으면 0.</summary>
        public float RespawnLeft { get; internal set; }
        /// <summary>특수 공격을 다시 쓸 수 있을 때까지 남은 시간.</summary>
        public float SpecialLeft { get; internal set; }
        /// <summary>기사의 도발이 남은 시간. 그동안 받는 피해가 SpecialPower 배로 준다.</summary>
        public float TauntLeft { get; internal set; }
        /// <summary>바바리안의 회오리 도끼가 남은 시간.</summary>
        public float SpinLeft { get; internal set; }
        /// <summary>막고 있는 적 Id. 막은 차례대로다.</summary>
        public IReadOnlyList<int> Blocking => _blocking;

        internal List<int> BlockingList => _blocking;
        internal float AttackCooldown; // 다음 통상 공격까지 남은 시간
        internal float SinceHurt;      // 마지막으로 맞은 뒤 지난 시간
        internal int SpinHits;         // 이번 회오리에서 이미 친 횟수

        internal Hero(HeroKind kind)
        {
            Kind = kind;
            Hp = Stats.MaxHp;
            State = HeroState.Standing;
        }
    }
}
