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

        public string Write()
        {
            var text = new StringBuilder();
            void Line(string line) => text.Append(line).Append('\n');
            string Number(int value) => value.ToString(Invariant);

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

            if (Line() != Footer) return false;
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
