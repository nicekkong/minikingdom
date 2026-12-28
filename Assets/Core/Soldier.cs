using System.Collections.Generic;

namespace MiniKingdom.Core
{
    // append only — values are saved as numbers (저장 파일이 숫자로 쓴다. 새 값은 끝에만 붙인다).
    public enum SoldierState { Walking, Standing, Dead }

    /// <summary>집합 장소 명령(CheckRally, TrySetRally)의 결과. Ok가 아니면 아무것도 바뀌지 않는다.</summary>
    public enum RallyResult { Ok, NotBarracks, OutOfRange, NotOnPath, NotNow }

    /// <summary>
    /// 훈련소 병사 한 명. 영웅(Hero)과 규칙과 수치를 공유하지 않는다. 상태는 Battle만 바꾼다.
    /// 쓰러져도 같은 Id로 탑에서 다시 나온다.
    /// </summary>
    public class Soldier
    {
        readonly List<int> _holding = new List<int>();

        public int Id { get; }
        /// <summary>이 병사를 내보낸 훈련소.</summary>
        public int TowerId { get; }
        /// <summary>훈련소 안의 자리 0~2. 집합 장소 둘레에서 설 곳을 정한다.</summary>
        public int Slot { get; }
        /// <summary>무장 단계. 훈련소 단계와 같다.</summary>
        public Tier Tier { get; internal set; }
        public SoldierStats Stats => SoldierCatalog.Stats(Tier);
        public SoldierState State { get; internal set; }
        public float Hp { get; internal set; }
        public float MaxHp => Stats.MaxHp;
        /// <summary>지금 있는 곳. 탑에서 나와 걷는 동안은 길 밖일 수 있다.</summary>
        public Vec2 Position { get; internal set; }
        /// <summary>Position에서 가장 가까운 길 위 지점의 진행 거리. 서 있으면 Destination과 같다.</summary>
        public float PathDistance { get; internal set; }
        /// <summary>설 곳의 진행 거리(집합 장소 둘레).</summary>
        public float Destination { get; internal set; }
        /// <summary>쓰러진 뒤 다시 나올 때까지 남은 시간. 살아 있으면 0.</summary>
        public float RespawnLeft { get; internal set; }
        /// <summary>붙잡고 있는 적 Id. 붙잡은 차례대로다.</summary>
        public IReadOnlyList<int> Holding => _holding;
        /// <summary>지금 치고 있는 적(자기가 붙잡은 적, 없으면 같은 훈련소 병사가 붙잡은 적). 없으면 0.</summary>
        public int TargetId { get; internal set; }

        internal List<int> HoldingList => _holding;
        internal float AttackCooldown; // 다음 공격까지 남은 시간
        internal float SinceHurt;      // 마지막으로 맞은 뒤 지난 시간

        internal Soldier(int id, int towerId, int slot, Tier tier)
        {
            Id = id;
            TowerId = towerId;
            Slot = slot;
            Tier = tier;
            Hp = Stats.MaxHp;
            State = SoldierState.Walking;
            SinceHurt = SoldierCatalog.RegenDelay;
        }
    }
}
