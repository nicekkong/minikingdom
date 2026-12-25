using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>웨이브 사이에 저장한 판 하나. PlayerPrefs에 적는다.</summary>
    public static class SaveSlot
    {
        internal const string DefaultKeys = "";

        static string _keys = DefaultKeys;

        static string Key => _keys + "battle";

        /// <summary>이어 할 수 있는 판이 있는지.</summary>
        public static bool Has => TryLoad(out _);

        /// <summary>앱이 언제 꺼질지 모르므로 디스크에 바로 적는다.</summary>
        public static void Save(BattleSave save)
        {
            PlayerPrefs.SetString(Key, save.Write());
            PlayerPrefs.Save();
        }

        /// <summary>저장한 판을 읽는다. 망가졌거나 지금 게임에서 이어 할 수 없는 저장은 지우고 false.</summary>
        public static bool TryLoad(out BattleSave save)
        {
            save = null;
            if (!PlayerPrefs.HasKey(Key)) return false;
            if (BattleSave.TryRead(PlayerPrefs.GetString(Key), out BattleSave read))
            {
                MapInfo map = MapCatalog.Find(read.MapId);
                if (map != null && Battle.Resume(map.Create(), read) != null)
                {
                    save = read;
                    return true;
                }
            }
            Clear();
            return false;
        }

        public static void Clear()
        {
            if (!PlayerPrefs.HasKey(Key)) return;
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }

        // ---- 테스트용 ----

        /// <summary>저장할 때 쓰는 이름을 바꾼다. 테스트가 개발자의 저장을 지우지 않게 한다.</summary>
        internal static void UseKeys(string keys) => _keys = keys;
    }
}
