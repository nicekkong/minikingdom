using MiniKingdom.Core;

namespace MiniKingdom.Game
{
    /// <summary>화면에 나오는 모든 글. 수치는 여기에 적지 않고 TowerCatalog에서 읽는다.</summary>
    public static class Strings
    {
        /// <summary>게임 이름(가제). 시작 화면의 제목은 UiBuilder.Build가 이 글로 만든다.</summary>
        public const string Title = "미니어처 왕국";
        /// <summary>시작 화면 오른쪽 아래의 만든 사람 표시.</summary>
        public const string Byline = "by nicekkong@gmail.com";
        /// <summary>시작 화면 제목 아래 리본의 한마디.</summary>
        public const string Tagline = "왕국을 지켜라";
        public const string Start = "시작";
        public const string Continue = "이어 하기";
        public const string ChooseMap = "지도 고르기";
        public const string Back = "돌아가기";
        public const string StartWave = "웨이브 시작";

        public const string Paused = "일시정지";
        public const string Resume = "계속하기";
        public const string Restart = "다시 하기";
        public const string Settings = "설정";
        public const string Home = "처음으로";

        public const string Music = "음악";
        public const string Sfx = "효과음";
        public const string Haptics = "진동";
        public const string QualityLabel = "화질";

        public const string Cancel = "취소";
        public const string AskRestart = "처음부터 다시 할까요?";
        public const string AskHome = "전투를 그만둘까요?";
        public const string ProgressIsLost = "지금까지의 진행은 사라져요";
        public const string Leave = "그만두기";
        public const string AskQuit = "게임을 끝낼까요?";
        public const string SeeYou = "왕국은 여기서 기다릴게요";
        public const string Quit = "끝내기";

        public const string Won = "승리!";
        public const string WonPerfectly = "한 마리도 놓치지 않았어요!";
        public const string Lost = "성이 무너졌어요";
        public const string WaveReached = "도달한 웨이브";
        public const string WavesHeld = "막아 낸 웨이브";
        public const string Kills = "쓰러뜨린 적";
        public const string LivesLeft = "남은 목숨";

        /// <summary>이긴 지도의 이름을 넣은 한마디. 이름 끝 글자에 받침이 있으면 '을', 없으면 '를'을 붙인다.</summary>
        public static string WonLine(string mapId)
        {
            string name = MapName(mapId);
            char last = name[name.Length - 1];
            bool batchim = last >= '가' && last <= '힣' && (last - '가') % 28 != 0;
            return name + (batchim ? "을" : "를") + " 지켜 냈어요";
        }

        /// <summary>waves: 이기려면 더 막아야 했던 웨이브 수(진 웨이브 포함).</summary>
        public static string LostLine(int waves) => waves <= 1 ? "마지막 웨이브였어요. 한 번만 더!" : $"웨이브 {waves}개만 더 막으면 이겨요!";
        public static string Of(int value, int total) => $"{value}/{total}";
        public static string Percent(float value) => $"{UnityEngine.Mathf.RoundToInt(value * 100f)}";
        public static string OnOff(bool on) => on ? "켬" : "끔";
        public static string Quality(bool high) => high ? "높음" : "낮음";

        public const string NextWave = "다음 웨이브";
        public const string DragHintTop = "카드를 끌어";
        public const string DragHintBottom = "판 위에 놓으세요";
        public const string Upgrade = "업그레이드";
        public const string MaxTier = "최고 단계";
        public const string Priority = "먼저 공격";
        public const string Sell = "판매";
        public const string Damage = "공격력";
        public const string Range = "사거리";
        public const string Arrows = "화살 수";
        public const string Burn = "불 피해";
        public const string Chain = "튀는 수";
        public const string Slow = "감속";
        public const string Freeze = "얼림";
        public const string Vulnerable = "추가 피해";
        public const string Income = "웨이브 금화";
        public const string Bounty = "현상금";
        public const string ReleaseToCancel = "놓으면 취소돼요";
        public const string SoldierHp = "병사 체력";
        public const string HoldCount = "막는 수";
        public const string ArmorPierce = "방패 뚫기";

        // ---- 훈련소 집합 장소 ----

        /// <summary>타워 메뉴의 집합 장소 버튼. 위 작은 줄과 아래 큰 줄.</summary>
        public const string RallyLabel = "병사";
        public const string Rally = "집합 장소";
        /// <summary>집합 장소를 고르는 동안 버튼에 바뀌어 나오는 글. 같은 버튼을 다시 누르면 그만둔다.</summary>
        public const string TapPathInRing = "원 안의 길을 눌러요";
        public const string StopRally = "그만두기";

        public const string GoodAgainstLabel = "좋은 상대";
        public const string DragToPlace = "끌어서 판 위에 놓으세요";
        public const string AttackRate = "공격 빠르기";

        public const string LastWave = "마지막 웨이브!";
        public const string WaveCleared = "웨이브 완료!";

        public static string WaveNumber(int number) => $"웨이브 {number}";
        public static string Wave(int number, int total) => $"웨이브 {number}/{total}";
        public static string Seconds(int seconds) => $"{seconds}초";
        public static string Bonus(int gold) => $"+{gold}";
        public static string Speed(int speed) => $"{speed}배";
        public static string Number(int value) => value.ToString();
        public static string Stat(float value) => value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        /// <summary>0~1의 비율을 "35%"처럼.</summary>
        public static string Ratio(float value) => $"{Percent(value)}%";
        public static string SecondsStat(float value) => $"{Stat(value)}초";
        public static string PerSecond(float times) => $"1초에 {Stat(times)}번";

        // Tier enum 순서: Base, Reinforced, BranchA, BranchB, FinalA, FinalB
        static readonly string[] ArcherNames = { "궁수", "강화 궁수", "속사 궁수", "저격 궁수", "폭풍 궁수", "매의 눈" };
        static readonly string[] CatapultNames = { "투석기", "강화 투석기", "거석 투석기", "화염 투석기", "거인 투석기", "용불 투석기" };
        static readonly string[] MagicNames = { "마법 탑", "강화 마법 탑", "연쇄 번개", "파멸 광선", "천둥 폭풍", "별빛 파멸" };
        static readonly string[] FrostNames = { "서리 탑", "강화 서리 탑", "빙결 탑", "한파 탑", "만년설 탑", "혹한 탑" };
        static readonly string[] MineNames = { "금광", "강화 금광", "깊은 갱도", "현상금 금광", "황금 광맥", "현상금 길드" };
        static readonly string[] BarracksNames = { "훈련소", "훈련소 강화", "방패병", "창병", "왕실 근위대", "장창 부대" };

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

        static readonly string[] MagicLines =
        {
            "방패를 꿰뚫는 번개", "더 세게, 더 멀리 쏜다", "번개가 적에게 튄다",
            "오래 쏠수록 강해진다", "번개가 더 멀리 튄다", "무엇이든 녹이는 광선",
        };
        static readonly string[] FrostLines =
        {
            "주위의 적을 늦춘다", "더 넓게, 더 느리게", "가끔 꽁꽁 얼린다",
            "느린 적이 더 아프다", "더 자주, 오래 얼린다", "느린 적이 훨씬 아프다",
        };
        static readonly string[] MineLines =
        {
            "웨이브마다 금화를 캔다", "금화를 더 캔다", "금화를 훨씬 많이 캔다",
            "근처 적이 금화를 더 준다", "금화가 쏟아진다", "현상금이 두 배가 된다",
        };
        static readonly string[] BarracksLines =
        {
            "병사 셋이 길을 막는다", "사슬 갑옷으로 더 버틴다", "방패로 둘을 막고 친다",
            "긴 창으로 방패를 뚫는다", "금빛 방패로 가장 질기다", "가장 길고 세게 찌른다",
        };

        // TowerKind 순서: Archer, Catapult, Magic, Frost, Mine, Barracks
        static readonly string[] Roles =
        {
            "적을 하나씩 빠르게 쏘아요", "돌을 던져 여럿을 한꺼번에 쳐요", "번개로 방패를 꿰뚫어요",
            "주위의 적을 모두 느리게 해요", "공격 대신 웨이브마다 금화를 캐요", "병사 셋이 길을 막고 싸워요",
        };
        static readonly string[] GoodTargets =
        {
            "빠른 도적", "몰려오는 병사", "해골 방패병", "해골 왕과 빠른 적", "공격하지 않아요. 일찍 지을수록 이득", "달려오는 적을 붙잡아요",
        };

        /// <summary>카드를 눌렀을 때 말풍선에 나오는, 하는 일 한 문장.</summary>
        public static string TowerRole(TowerKind kind) => Roles[(int)kind];

        public static string GoodAgainst(TowerKind kind) => GoodTargets[(int)kind];

        public static string TowerName(TowerKind kind, Tier tier) => Pick(kind, ArcherNames, CatapultNames, MagicNames, FrostNames, MineNames, BarracksNames)[(int)tier];

        public static string TowerLine(TowerKind kind, Tier tier) => Pick(kind, ArcherLines, CatapultLines, MagicLines, FrostLines, MineLines, BarracksLines)[(int)tier];

        static string[] Pick(TowerKind kind, string[] archer, string[] catapult, string[] magic, string[] frost, string[] mine, string[] barracks)
        {
            switch (kind)
            {
                case TowerKind.Archer: return archer;
                case TowerKind.Catapult: return catapult;
                case TowerKind.Magic: return magic;
                case TowerKind.Frost: return frost;
                case TowerKind.Barracks: return barracks;
                default: return mine;
            }
        }

        public static string PriorityName(TargetPriority priority)
        {
            switch (priority)
            {
                case TargetPriority.First: return "선두";
                case TargetPriority.Strongest: return "강한 적";
                default: return "가까운 적";
            }
        }

        // ---- 영웅 ----

        public const string Hero = "영웅";
        public const string HeroCardsTitle = "영웅 부르기";
        public const string HeroOnlyOne = "한 판에 한 명만 부를 수 있어요";
        public const string TapPathToHire = "길을 눌러 세워요";
        public const string TapToAimMeteor = "떨어질 곳을 눌러요";
        public const string TapPathToMove = "길을 눌러 옮겨요";

        // HeroKind 순서: Knight, Barbarian, Mage
        static readonly string[] HeroNames = { "방패 기사", "바바리안", "숲의 마법사" };
        static readonly string[] HeroLines = { "적을 셋까지 막고 버텨요", "도끼로 여럿을 함께 쳐요", "멀리서 쏘고 유성을 불러요" };

        public static string HeroName(HeroKind kind) => HeroNames[(int)kind];

        /// <summary>영웅 카드의 한 줄 설명.</summary>
        public static string HeroLine(HeroKind kind) => HeroLines[(int)kind];

        /// <summary>지도 id에 맞는 화면 이름. 모르는 id는 그대로 돌려준다.</summary>
        public static string MapName(string id)
        {
            switch (id)
            {
                case MeadowVillage.Id: return "초원 마을";
                case RiverBridge.Id: return "강과 다리";
                default: return id;
            }
        }

        /// <summary>지도 고르기 카드의 한 줄 설명.</summary>
        public static string MapLine(string id)
        {
            switch (id)
            {
                case MeadowVillage.Id: return "굽이진 길을 따라 성을 지켜요";
                case RiverBridge.Id: return "다리 두 곳을 건너는 적을 막아요";
                default: return "";
            }
        }

        public static string Problem(PlacementResult result)
        {
            switch (result)
            {
                case PlacementResult.OutOfBounds: return "판을 벗어났어요";
                case PlacementResult.OnPath: return "길 위예요";
                case PlacementResult.Blocked: return "자리가 막혔어요";
                case PlacementResult.InWater: return "물 위예요";
                case PlacementResult.MineLimit: return "금광은 3개까지예요";
                case PlacementResult.BarracksLimit: return "훈련소는 3개까지예요";
                default: return "타워와 겹쳐요";
            }
        }

#if MK_STRESS || UNITY_EDITOR
        /// <summary>부하 시험에만 나오는 글. 일반 버전에는 들어가지 않는다.</summary>
        public static class Stress
        {
            public const string Title = "부하 시험 결과";
            public const string High = "높음";
            public const string Low = "낮음";
            public const string NoEnemyShadows = "높음, 적 그림자 끔";
            public static readonly string[] Columns = { "화질", "평균 fps", "하위 1%", "최악 ms", "CPU 메인", "CPU 렌더", "GPU", "발열", "최소 적", "타워" };
            public static readonly string[] Notes =
            {
                "목표: 평균 58, 하위 1% 45 이상. 화면은 60fps로 묶여 있어요.",
                "CPU와 GPU는 한 프레임에 일한 시간(ms)이에요. 16.7보다 작을수록 여유가 있어요.",
                "이 화면을 캡처해 주세요. 앱을 닫을 때까지 그대로 있어요.",
            };

            public static string Version(string version) => $"버전 {version}";

            public static string WarmingUp(int index, int total, string name, int seconds) => $"부하 시험 {index}/{total}: {name}, 준비 중 {seconds}초";

            public static string Measuring(int index, int total, string name, int seconds) => $"부하 시험 {index}/{total}: {name}, {seconds}초 동안 재는 중";
        }
#endif
    }
}
