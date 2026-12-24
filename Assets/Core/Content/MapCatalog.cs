using System;
using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>고를 수 있는 지도 하나.</summary>
    public class MapInfo
    {
        public readonly string Id;
        /// <summary>코드와 기록에서 알아보는 이름. 화면에 나오는 이름은 Strings.MapName(Id)이다.</summary>
        public readonly string Name;
        public readonly Func<BattleConfig> Create;

        public MapInfo(string id, string name, Func<BattleConfig> create)
        {
            Id = id;
            Name = name;
            Create = create;
        }
    }

    /// <summary>지도 목록. 화면에 나오는 순서대로다.</summary>
    public static class MapCatalog
    {
        public static readonly IReadOnlyList<MapInfo> All = new[]
        {
            new MapInfo(MeadowVillage.Id, "Meadow Village", MeadowVillage.CreateBattle),
            new MapInfo(RiverBridge.Id, "River Bridge", RiverBridge.CreateBattle),
        };

        public static MapInfo Find(string id)
        {
            foreach (MapInfo map in All)
                if (map.Id == id) return map;
            return null;
        }
    }
}
