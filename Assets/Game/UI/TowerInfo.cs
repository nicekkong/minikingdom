using System.Collections.Generic;
using MiniKingdom.Core;

namespace MiniKingdom.Game
{
    /// <summary>카드 말풍선에 나오는 기본 단계의 능력치 줄. 수치는 TowerCatalog에서 읽는다.</summary>
    public static class TowerInfo
    {
        public readonly struct Row
        {
            public readonly string Label;
            public readonly string Value;

            public Row(string label, string value)
            {
                Label = label;
                Value = value;
            }
        }

        public static IReadOnlyList<Row> Rows(TowerKind kind)
        {
            TowerStats stats = TowerCatalog.Stats(kind, Tier.Base);
            var rows = new List<Row>();
            switch (kind)
            {
                case TowerKind.Mine:
                    rows.Add(new Row(Strings.Income, Strings.Stat(stats.Income)));
                    break;
                case TowerKind.Barracks:
                    // 훈련소는 스스로 치지 않는다. 병사 한 명의 능력치를 보인다.
                    SoldierStats soldier = SoldierCatalog.Stats(Tier.Base);
                    rows.Add(new Row(Strings.SoldierHp, Strings.Stat(soldier.MaxHp)));
                    rows.Add(new Row(Strings.Damage, Strings.Stat(soldier.Damage)));
                    rows.Add(new Row(Strings.AttackRate, Strings.PerSecond(1f / soldier.Interval)));
                    break;
                case TowerKind.Frost:
                    rows.Add(new Row(Strings.Slow, Strings.Ratio(stats.Slow)));
                    rows.Add(new Row(Strings.Range, Strings.Stat(stats.Range)));
                    break;
                default:
                    rows.Add(new Row(Strings.Damage, Strings.Stat(stats.Damage)));
                    rows.Add(new Row(Strings.Range, Strings.Stat(stats.Range)));
                    // 간격이 0이면 끊김 없는 공격이라 횟수를 셀 수 없다.
                    if (stats.Interval > 0f) rows.Add(new Row(Strings.AttackRate, Strings.PerSecond(1f / stats.Interval)));
                    break;
            }
            return rows;
        }
    }
}
