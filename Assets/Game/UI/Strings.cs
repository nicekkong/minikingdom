using MiniKingdom.Core;

namespace MiniKingdom.Game
{
    /// <summary>화면에 나오는 모든 글. 수치는 여기에 적지 않고 TowerCatalog에서 읽는다.</summary>
    public static class Strings
    {
        public const string Start = "시작";
        public const string NextWave = "다음 웨이브";
        public const string DragHintTop = "카드를 끌어";
        public const string DragHintBottom = "판 위에 놓으세요";
        public const string Upgrade = "업그레이드";
        public const string MaxTier = "최고 단계";
        public const string Priority = "먼저 공격";
        public const string Sell = "판매";
        public const string Damage = "공격력";
        public const string Range = "사거리";
        public const string ReleaseToCancel = "놓으면 취소돼요";

        public static string Wave(int number, int total) => $"웨이브 {number}/{total}";
        public static string Seconds(int seconds) => $"{seconds}초";
        public static string Bonus(int gold) => $"+{gold}";
        public static string Speed(int speed) => $"{speed}배";
        public static string Number(int value) => value.ToString();
        public static string Stat(float value) => value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        // Tier enum 순서: Base, Reinforced, BranchA, BranchB, FinalA, FinalB
        static readonly string[] ArcherNames = { "궁수", "강화 궁수", "속사 궁수", "저격 궁수", "폭풍 궁수", "매의 눈" };
        static readonly string[] CatapultNames = { "투석기", "강화 투석기", "거석 투석기", "화염 투석기", "거인 투석기", "용불 투석기" };

        static readonly string[] ArcherLines =
        {
            "적을 하나씩 빠르게 쏜다", "더 멀리, 더 세게 쏜다", "화살을 연달아 쏜다",
            "아주 멀리 강하게 쏜다", "화살을 비처럼 퍼붓는다", "누구든 한 발로 꿰뚫는다",
        };
        static readonly string[] CatapultLines =
        {
            "돌을 던져 여럿을 친다", "더 큰 돌을 던진다", "맞은 적이 잠깐 멈춘다",
            "떨어진 곳에 불이 남는다", "넓게 치고 오래 멈춘다", "더 뜨겁게 오래 태운다",
        };

        public static string TowerName(TowerKind kind, Tier tier) => (kind == TowerKind.Archer ? ArcherNames : CatapultNames)[(int)tier];

        public static string TowerLine(TowerKind kind, Tier tier) => (kind == TowerKind.Archer ? ArcherLines : CatapultLines)[(int)tier];

        public static string PriorityName(TargetPriority priority)
        {
            switch (priority)
            {
                case TargetPriority.First: return "선두";
                case TargetPriority.Strongest: return "강한 적";
                default: return "가까운 적";
            }
        }

        public static string Problem(PlacementResult result)
        {
            switch (result)
            {
                case PlacementResult.OutOfBounds: return "판을 벗어났어요";
                case PlacementResult.OnPath: return "길 위예요";
                case PlacementResult.Blocked: return "자리가 막혔어요";
                default: return "타워와 겹쳐요";
            }
        }
    }
}
