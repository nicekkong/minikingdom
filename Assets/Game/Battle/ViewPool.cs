using System;
using System.Collections.Generic;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>화면 오브젝트를 만들어 두고 돌려 쓴다. 돌려받은 것은 꺼 둔다.</summary>
    public class ViewPool<T> where T : Component
    {
        readonly Func<T> _create;
        readonly Stack<T> _free = new Stack<T>();

        public ViewPool(Func<T> create) => _create = create;

        /// <summary>지금까지 새로 만든 수.</summary>
        public int CreatedCount { get; private set; }

        public T Get()
        {
            T view;
            if (_free.Count > 0) view = _free.Pop();
            else
            {
                view = _create();
                CreatedCount++;
            }
            view.gameObject.SetActive(true);
            return view;
        }

        /// <summary>다 쓴 것을 돌려준다. 이미 돌려준 것을 또 주면 무시한다.</summary>
        public void Release(T view)
        {
            if (!view.gameObject.activeSelf) return;
            view.gameObject.SetActive(false);
            _free.Push(view);
        }
    }
}
