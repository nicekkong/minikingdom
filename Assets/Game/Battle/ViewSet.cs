using System;
using System.Collections.Generic;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 전투 쪽 물건(번호나 참조)과 화면 오브젝트의 짝. 매 프레임 남아 있는 것에 표시하고,
    /// 표시되지 않은 것은 한꺼번에 치운다. 프레임마다 메모리를 새로 잡지 않는다.
    /// </summary>
    class ViewSet<TKey, TView>
    {
        struct Entry
        {
            public TKey Key;
            public TView View;
            public int Seen;
        }

        const int Capacity = 192; // 큰 웨이브(170명)에서도 목록이 다시 커지지 않을 만큼

        readonly Dictionary<TKey, int> _index = new Dictionary<TKey, int>(Capacity);
        readonly List<Entry> _entries = new List<Entry>(Capacity);
        readonly Action<TView> _release;
        int _round;

        public ViewSet(Action<TView> release) => _release = release;

        public int Count => _entries.Count;
        public TView this[int i] => _entries[i].View;

        public void Add(TKey key, TView view)
        {
            _index.Add(key, _entries.Count);
            _entries.Add(new Entry { Key = key, View = view, Seen = _round });
        }

        public bool TryGet(TKey key, out TView view)
        {
            bool found = _index.TryGetValue(key, out int i);
            view = found ? _entries[i].View : default;
            return found;
        }

        /// <summary>짝을 끊는다. 화면 오브젝트는 치우지 않고 돌려준다.</summary>
        public bool Detach(TKey key, out TView view)
        {
            if (!_index.TryGetValue(key, out int i))
            {
                view = default;
                return false;
            }
            view = _entries[i].View;
            RemoveAt(i);
            return true;
        }

        public void BeginRound() => _round++;

        /// <summary>이번에도 남아 있다고 표시하고 찾아 준다.</summary>
        public bool TryKeep(TKey key, out TView view)
        {
            if (!_index.TryGetValue(key, out int i))
            {
                view = default;
                return false;
            }
            Entry entry = _entries[i];
            entry.Seen = _round;
            _entries[i] = entry;
            view = entry.View;
            return true;
        }

        /// <summary>BeginRound 뒤에 표시되지 않은 것을 모두 치운다.</summary>
        public void EndRound()
        {
            for (int i = _entries.Count - 1; i >= 0; i--)
                if (_entries[i].Seen != _round) ReleaseAt(i);
        }

        public void Clear()
        {
            for (int i = _entries.Count - 1; i >= 0; i--) ReleaseAt(i);
        }

        /// <summary>i번째를 치운다. 마지막 것이 그 자리로 오므로 뒤에서부터 돌며 부른다.</summary>
        public void ReleaseAt(int i)
        {
            TView view = _entries[i].View;
            RemoveAt(i);
            _release(view);
        }

        // 마지막 것을 빈자리로 옮긴다.
        void RemoveAt(int i)
        {
            int last = _entries.Count - 1;
            _index.Remove(_entries[i].Key);
            if (i != last)
            {
                _entries[i] = _entries[last];
                _index[_entries[i].Key] = i;
            }
            _entries.RemoveAt(last);
        }
    }
}
