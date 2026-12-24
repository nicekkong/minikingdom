using System.Collections.Generic;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>지도 고르기. 지도마다 그림, 이름, 한 줄 설명이 있는 카드가 MapCatalog 순서대로 놓인다.</summary>
    public class MapSelectPanel : UiScreen
    {
        [SerializeField] UiButton[] _cards = new UiButton[0];
        [SerializeField] UiButton _back;

        /// <summary>MapCatalog.All과 같은 순서.</summary>
        public IReadOnlyList<UiButton> Cards => _cards;
        public UiButton Back => _back;
    }
}
