using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MiniKingdom.Core
{
    /// <summary>저장에 적는 타워 한 기.</summary>
    public class SavedTower
    {
        public TowerKind Kind;
        public Tier Tier;
        public float X, Y;
        public TargetPriority Priority;
        public int Invested;
    }

    /// <summary>저장에 적는 영웅. 부르지 않았으면 저장에 없다(BattleSave.Hero가 null).</summary>
    public class SavedHero
    {
        public HeroKind Kind;
        public float PathDistance;
        public float Destination;
        public float Hp;
        /// <summary>0보다 크면 쓰러져 있다.</summary>
        public float RespawnLeft;
        public float SpecialLeft;
        /// <summary>이번 판에 영웅을 불렀는지. 저장에 줄이 있으면 늘 참이다.</summary>
        public bool Hired = true;
    }

    /// <summary>저장에 적는 훈련소 병사 한 명. 쓰러져 있으면 Hp는 0이고 RespawnLeft가 0보다 크다.</summary>
    public class SavedSoldier
    {
        public int Slot;
        public float Hp;
        public SoldierState State;
        public float RespawnLeft;
    }

    /// <summary>저장에 적는 훈련소 한 채의 집합 장소와 병사. TowerIndex는 BattleSave.Towers의 몇째(0부터)인지다.</summary>
    public class SavedBarracks
    {
        public int TowerIndex;
        public Vec2 Rally;
        public List<SavedSoldier> Soldiers = new List<SavedSoldier>();
    }

    /// <summary>
    /// 웨이브 사이의 전투를 글로 적은 것. 첫 줄은 형식의 판, 마지막 줄은 end라서 잘린 글을 알아본다.
    /// 읽을 때는 글의 모양만 본다. 지금 규칙으로 이어 할 수 있는지는 Battle.Resume이 정한다.
    /// </summary>
    public class BattleSave
    {
        const string Header = "mk-save 1";
        const string Footer = "end";
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        public string MapId;
        public int WavesCleared;
        public int Gold;
        public int Lives;
        public int Kills;
        public List<SavedTower> Towers = new List<SavedTower>();
        /// <summary>부른 영웅. 부르지 않았으면 null이고 줄을 쓰지 않는다(그래서 영웅 전의 저장도 그대로 읽힌다).</summary>
        public SavedHero Hero;
        /// <summary>훈련소마다 하나. 훈련소가 없으면 비어 있고 줄을 쓰지 않는다.</summary>
        public List<SavedBarracks> Barracks = new List<SavedBarracks>();

        public string Write()
        {
            var text = new StringBuilder();
            void Line(string line) => text.Append(line).Append('\n');
            string Number(int value) => value.ToString(Invariant);
            string Real(float value) => value.ToString("G9", Invariant);

            Line(Header);
            Line("map " + MapId);
            Line("wave " + Number(WavesCleared));
            Line("gold " + Number(Gold));
            Line("lives " + Number(Lives));
            Line("kills " + Number(Kills));
            Line("towers " + Number(Towers.Count));
            // tower 종류 단계 x y 우선순위 들인금화. G9는 float를 그대로 되살린다.
            foreach (SavedTower t in Towers)
                Line(string.Join(" ", "tower", Number((int)t.Kind), Number((int)t.Tier),
                    t.X.ToString("G9", Invariant), t.Y.ToString("G9", Invariant), Number((int)t.Priority), Number(t.Invested)));
            // barracks 탑순번 집합x 집합y, 뒤이어 그 병사마다 soldier 자리 체력 상태 남은부활
            foreach (SavedBarracks b in Barracks)
            {
                Line(string.Join(" ", "barracks", Number(b.TowerIndex), Real(b.Rally.X), Real(b.Rally.Y)));
                foreach (SavedSoldier s in b.Soldiers)
                    Line(string.Join(" ", "soldier", Number(s.Slot), Real(s.Hp), Number((int)s.State), Real(s.RespawnLeft)));
            }
            // hero 종류 진행거리 목적지 체력 남은부활 남은쿨타임
            if (Hero != null && Hero.Hired)
                Line(string.Join(" ", "hero", Number((int)Hero.Kind), Real(Hero.PathDistance), Real(Hero.Destination),
                    Real(Hero.Hp), Real(Hero.RespawnLeft), Real(Hero.SpecialLeft)));
            Line(Footer);
            return text.ToString();
        }

        /// <summary>망가졌거나 형식의 판이 다르면 false. 예외를 던지지 않는다.</summary>
        public static bool TryRead(string text, out BattleSave save)
        {
            save = null;
            if (text == null) return false;
            string[] lines = text.Split('\n');
            int next = 0;

            string Line() => next < lines.Length ? lines[next++] : null;
            bool Value(string key, out string value)
            {
                string line = Line();
                bool found = line != null && line.StartsWith(key + " ", StringComparison.Ordinal);
                value = found ? line.Substring(key.Length + 1) : null;
                return found;
            }
            bool Count(string key, out int value)
            {
                value = 0;
                return Value(key, out string written) && TryCount(written, out value);
            }

            if (Line() != Header) return false;
            var read = new BattleSave();
            if (!Value("map", out read.MapId) || !Count("wave", out read.WavesCleared) || !Count("gold", out read.Gold) ||
                !Count("lives", out read.Lives) || !Count("kills", out read.Kills) || !Count("towers", out int towers))
                return false;

            for (int i = 0; i < towers; i++)
            {
                if (!Value("tower", out string written) || !TryReadTower(written, out SavedTower tower)) return false;
                read.Towers.Add(tower);
            }

            string last = Line();
            bool Starts(string key) => last != null && last.StartsWith(key + " ", StringComparison.Ordinal);
            while (Starts("barracks"))
            {
                if (!TryReadBarracks(last.Substring("barracks ".Length), out SavedBarracks barracks)) return false;
                read.Barracks.Add(barracks);
                for (last = Line(); Starts("soldier"); last = Line())
                {
                    if (!TryReadSoldier(last.Substring("soldier ".Length), out SavedSoldier soldier)) return false;
                    barracks.Soldiers.Add(soldier);
                }
            }
            if (Starts("hero"))
            {
                if (!TryReadHero(last.Substring("hero ".Length), out read.Hero)) return false;
                last = Line();
            }
            if (last != Footer) return false;
            while (next < lines.Length)
                if (Line().Length > 0) return false;

            save = read;
            return true;
        }

        static bool TryReadTower(string written, out SavedTower tower)
        {
            tower = null;
            string[] parts = written.Split(' ');
            if (parts.Length != 6) return false;
            if (!TryEnum(parts[0], out TowerKind kind) || !TryEnum(parts[1], out Tier tier) ||
                !TryFinite(parts[2], out float x) || !TryFinite(parts[3], out float y) ||
                !TryEnum(parts[4], out TargetPriority priority) || !TryCount(parts[5], out int invested))
                return false;
            tower = new SavedTower { Kind = kind, Tier = tier, X = x, Y = y, Priority = priority, Invested = invested };
            return true;
        }

        static bool TryReadBarracks(string written, out SavedBarracks barracks)
        {
            barracks = null;
            string[] parts = written.Split(' ');
            if (parts.Length != 3) return false;
            if (!TryCount(parts[0], out int index) || !TryFinite(parts[1], out float x) || !TryFinite(parts[2], out float y))
                return false;
            barracks = new SavedBarracks { TowerIndex = index, Rally = new Vec2(x, y) };
            return true;
        }

        static bool TryReadSoldier(string written, out SavedSoldier soldier)
        {
            soldier = null;
            string[] parts = written.Split(' ');
            if (parts.Length != 4) return false;
            if (!TryCount(parts[0], out int slot) || !TryFinite(parts[1], out float hp) ||
                !TryEnum(parts[2], out SoldierState state) || !TryFinite(parts[3], out float respawn))
                return false;
            soldier = new SavedSoldier { Slot = slot, Hp = hp, State = state, RespawnLeft = respawn };
            return true;
        }

        static bool TryReadHero(string written, out SavedHero hero)
        {
            hero = null;
            string[] parts = written.Split(' ');
            if (parts.Length != 6) return false;
            if (!TryEnum(parts[0], out HeroKind kind) || !TryFinite(parts[1], out float distance) ||
                !TryFinite(parts[2], out float destination) || !TryFinite(parts[3], out float hp) ||
                !TryFinite(parts[4], out float respawn) || !TryFinite(parts[5], out float special))
                return false;
            hero = new SavedHero
            {
                Kind = kind, PathDistance = distance, Destination = destination, Hp = hp, RespawnLeft = respawn, SpecialLeft = special,
            };
            return true;
        }

        // 0 이상의 정수.
        static bool TryCount(string written, out int value) =>
            int.TryParse(written, NumberStyles.None, Invariant, out value);

        static bool TryFinite(string written, out float value) =>
            float.TryParse(written, NumberStyles.Float, Invariant, out value) && !float.IsNaN(value) && !float.IsInfinity(value);

        static bool TryEnum<T>(string written, out T value) where T : struct, Enum
        {
            value = default;
            if (!TryCount(written, out int number) || !Enum.IsDefined(typeof(T), number)) return false;
            value = (T)Enum.ToObject(typeof(T), number);
            return true;
        }
    }
}
